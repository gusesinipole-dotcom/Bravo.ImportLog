using Bravo.ImportLog.Models;
using Bravo.ImportLog.Services;
using Bravo.ImportLog.Storage;

namespace Bravo.ImportLog.Tests;

public class ImportReportTests
{
    [Fact]
    public void BuildReport_CountsLoadedSkippedRejected_AndOrdersRows()
    {
        var source = TestData.Source("file.xlsx", "XLSX", new DateTime(2026, 12, 18, 10, 0, 0));
        var baseTime = new DateTime(2026, 12, 18, 10, 0, 1);

        var rows = new[]
        {
            TestData.Row(source, 5, RowProcessingStatus.Error, baseTime.AddSeconds(4)),
            TestData.Row(source, 2, RowProcessingStatus.Success, baseTime),
            TestData.Row(source, 4, RowProcessingStatus.Skipped, baseTime.AddSeconds(3)),
            TestData.Row(source, 3, RowProcessingStatus.Warning, baseTime.AddSeconds(1)),
            TestData.Row(source, 7, RowProcessingStatus.Error, baseTime.AddSeconds(5)),
            TestData.Row(source, 6, RowProcessingStatus.Skipped, baseTime.AddSeconds(2))
        };

        ImportReport report = ImportReportService.BuildReport(source, rows);

        Assert.Equal(new[] { 2, 3, 4, 5, 6, 7 }, report.Rows.Select(r => r.RowNumber));
        Assert.Equal(6, report.TotalCount);
        Assert.Equal(2, report.LoadedCount);   // Success + Warning
        Assert.Equal(2, report.SkippedCount);
        Assert.Equal(2, report.RejectedCount);
        Assert.Equal(1, report.WarningCount);
        Assert.Equal(baseTime.AddSeconds(5), report.CompletedAt);
        Assert.Same(source, report.Source);
    }

    [Fact]
    public void BuildReport_EmptyRows_ReturnsZeroCounts()
    {
        var source = TestData.Source("empty.xml", "XML", new DateTime(2026, 12, 18, 10, 0, 0));

        ImportReport report = ImportReportService.BuildReport(source, Array.Empty<RowProcessingLog>());

        Assert.True(report.IsEmpty);
        Assert.Equal(0, report.TotalCount);
        Assert.Equal(0, report.LoadedCount);
        Assert.Equal(0, report.SkippedCount);
        Assert.Equal(0, report.RejectedCount);
        Assert.Null(report.CompletedAt);
    }

    [Fact]
    public async Task GetReportsAsync_ReturnsNewestFirst_AndReadsRowsPerSource()
    {
        var storage = new InMemoryImportLogStorage();
        var older = TestData.Source("older.xlsx", "XLSX", new DateTime(2026, 12, 17, 9, 0, 0));
        var newer = TestData.Source("newer.xml", "XML", new DateTime(2026, 12, 18, 9, 0, 0));

        await storage.SaveSourceAsync(older);
        await storage.SaveSourceAsync(newer);
        await storage.SaveRowsAsync(new[]
        {
            TestData.Row(older, 2, RowProcessingStatus.Success, new DateTime(2026, 12, 17, 9, 0, 1)),
            TestData.Row(older, 3, RowProcessingStatus.Error, new DateTime(2026, 12, 17, 9, 0, 2)),
            TestData.Row(newer, 2, RowProcessingStatus.Success, new DateTime(2026, 12, 18, 9, 0, 1)),
            TestData.Row(newer, 3, RowProcessingStatus.Warning, new DateTime(2026, 12, 18, 9, 0, 2)),
            TestData.Row(newer, 4, RowProcessingStatus.Skipped, new DateTime(2026, 12, 18, 9, 0, 3)),
            TestData.Row(newer, 5, RowProcessingStatus.Error, new DateTime(2026, 12, 18, 9, 0, 4))
        });

        var service = new ImportReportService(storage);

        IReadOnlyList<ImportReport> reports = await service.GetReportsAsync();

        Assert.Equal(2, reports.Count);
        Assert.Equal(newer.Id, reports[0].Source.Id);
        Assert.Equal(2, reports[0].LoadedCount);
        Assert.Equal(1, reports[0].SkippedCount);
        Assert.Equal(1, reports[0].RejectedCount);
        Assert.Equal(4, reports[0].TotalCount);

        Assert.Equal(older.Id, reports[1].Source.Id);
        Assert.Equal(1, reports[1].LoadedCount);
        Assert.Equal(1, reports[1].RejectedCount);

        ImportReport? latest = await service.GetLatestAsync();
        Assert.NotNull(latest);
        Assert.Equal(newer.Id, latest!.Source.Id);

        ImportReport? bySource = await service.GetBySourceAsync(older.Id);
        Assert.NotNull(bySource);
        Assert.Equal(older.Id, bySource!.Source.Id);

        Assert.Null(await service.GetBySourceAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task GetLatestAsync_WhenJournalIsEmpty_ReturnsNull()
    {
        var service = new ImportReportService(new InMemoryImportLogStorage());

        Assert.Null(await service.GetLatestAsync());
        Assert.Empty(await service.GetReportsAsync());
    }
}
