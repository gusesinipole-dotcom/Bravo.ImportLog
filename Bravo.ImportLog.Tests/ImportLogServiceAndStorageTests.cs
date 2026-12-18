using Bravo.ImportLog.Models;
using Bravo.ImportLog.Services;
using Bravo.ImportLog.Storage;

namespace Bravo.ImportLog.Tests;

public class ImportLogServiceAndStorageTests
{
    [Fact]
    public async Task SkippedAsync_RecordsSkippedStatus_AndReportCountsItSeparately()
    {
        var storage = new InMemoryImportLogStorage();
        var service = new ImportLogService(storage);

        await service.StartFileAsync(@"C:\Import\receipts.xml", "xml", "PKG-001");
        await service.SuccessAsync(2, "uid-1", "Чек сохранён");
        await service.WarningAsync(3, "Нет СНО", "uid-2");
        await service.SkippedAsync(4, "Дубликат", "uid-1");
        await service.ErrorAsync(5, "Пустая сумма");
        await service.FlushAsync();

        Assert.Equal(4, service.TotalCount);
        Assert.Equal(1, service.SuccessCount);
        Assert.Equal(1, service.WarningCount);
        Assert.Equal(1, service.SkippedCount);
        Assert.Equal(1, service.ErrorCount);
        Assert.Equal(RowProcessingStatus.Skipped, service.CurrentRows[2].Status);
        Assert.Equal("Пропущено (дубликат)", service.CurrentRows[2].StatusDisplay);

        // Flush не должен задваивать строки в хранилище.
        Assert.Equal(4, storage.Rows.Count);

        var reportService = new ImportReportService(storage);
        ImportReport? report = await reportService.GetLatestAsync();

        Assert.NotNull(report);
        Assert.Equal(4, report!.TotalCount);
        Assert.Equal(2, report.LoadedCount);
        Assert.Equal(1, report.SkippedCount);
        Assert.Equal(1, report.RejectedCount);
        Assert.Equal("XML", report.Source.Format);
        Assert.Equal("receipts.xml", report.Source.FileName);
    }

    [Fact]
    public async Task Storage_IsIdempotent_WhenSameRowOrSourceSavedTwice()
    {
        var storage = new InMemoryImportLogStorage();
        var source = TestData.Source("a.xlsx", "XLSX", new DateTime(2026, 12, 18, 10, 0, 0));
        var row = TestData.Row(source, 2, RowProcessingStatus.Success, new DateTime(2026, 12, 18, 10, 0, 1));

        await storage.SaveSourceAsync(source);
        await storage.SaveSourceAsync(source);
        await storage.SaveRowAsync(row);
        await storage.SaveRowsAsync(new[] { row });
        await storage.SaveRowAsync(row);

        Assert.Single(await storage.GetSourcesAsync());
        Assert.Single(await storage.GetRowsAsync(source.Id));
    }

    [Fact]
    public async Task GetRowsAsync_ReturnsOnlyRowsOfRequestedSource_OrderedByRowNumber()
    {
        var storage = new InMemoryImportLogStorage();
        var first = TestData.Source("first.xlsx", "XLSX", new DateTime(2026, 12, 18, 9, 0, 0));
        var second = TestData.Source("second.xml", "XML", new DateTime(2026, 12, 18, 10, 0, 0));

        await storage.SaveRowsAsync(new[]
        {
            TestData.Row(second, 5, RowProcessingStatus.Error, new DateTime(2026, 12, 18, 10, 0, 5)),
            TestData.Row(first, 4, RowProcessingStatus.Success, new DateTime(2026, 12, 18, 9, 0, 4)),
            TestData.Row(second, 2, RowProcessingStatus.Success, new DateTime(2026, 12, 18, 10, 0, 2)),
            TestData.Row(first, 2, RowProcessingStatus.Success, new DateTime(2026, 12, 18, 9, 0, 2))
        });

        IReadOnlyList<RowProcessingLog> firstRows = await storage.GetRowsAsync(first.Id);
        IReadOnlyList<RowProcessingLog> secondRows = await storage.GetRowsAsync(second.Id);

        Assert.Equal(new[] { 2, 4 }, firstRows.Select(r => r.RowNumber));
        Assert.All(firstRows, r => Assert.Equal(first.Id, r.SourceId));
        Assert.Equal(new[] { 2, 5 }, secondRows.Select(r => r.RowNumber));
        Assert.All(secondRows, r => Assert.Equal(second.Id, r.SourceId));
    }

    [Fact]
    public async Task StartFileAsync_ClearsCurrentRows_AndCreatesNewSource()
    {
        var storage = new InMemoryImportLogStorage();
        var service = new ImportLogService(storage);

        await service.StartFileAsync(@"C:\Import\one.xlsx", "xlsx", "PKG-001");
        Guid firstSourceId = service.CurrentSource!.Id;
        await service.SuccessAsync(2, "uid-1");
        await service.StartFileAsync(@"C:\Import\two.xml", "xml", "PKG-002");

        Assert.Empty(service.CurrentRows);
        Assert.NotEqual(firstSourceId, service.CurrentSource!.Id);
        Assert.Equal("two.xml", service.CurrentSource.FileName);
        Assert.Equal(2, (await storage.GetSourcesAsync()).Count);
    }
}
