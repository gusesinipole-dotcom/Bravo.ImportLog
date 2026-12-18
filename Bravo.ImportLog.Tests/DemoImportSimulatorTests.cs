using Bravo.ImportLog.Demo;
using Bravo.ImportLog.Models;
using Bravo.ImportLog.Services;
using Bravo.ImportLog.Storage;

namespace Bravo.ImportLog.Tests;

public class DemoImportSimulatorTests
{
    [Fact]
    public async Task SeedAsync_CreatesTwoConsistentImportsAndReceipts()
    {
        var storage = new InMemoryImportLogStorage();
        var receipts = new InMemoryReceiptRepository();
        var logService = new ImportLogService(storage);
        var simulator = new DemoImportSimulator(logService, storage, receipts);

        await simulator.SeedAsync();

        var reportService = new ImportReportService(storage);
        IReadOnlyList<ImportReport> reports = await reportService.GetReportsAsync();

        Assert.Equal(2, reports.Count);

        // Самый свежий — XML: 16 загружено (в т.ч. 1 предупреждение), 2 пропущено, 2 отклонено.
        ImportReport xml = reports[0];
        Assert.Equal("XML", xml.Source.Format);
        Assert.Equal("receipts_2025_01.xml", xml.Source.FileName);
        Assert.Equal(20, xml.TotalCount);
        Assert.Equal(16, xml.LoadedCount);
        Assert.Equal(1, xml.WarningCount);
        Assert.Equal(2, xml.SkippedCount);
        Assert.Equal(2, xml.RejectedCount);

        // Более старый — XLSX: 8 загружено (в т.ч. 1 предупреждение), 1 пропущено, 1 отклонено.
        ImportReport xlsx = reports[1];
        Assert.Equal("XLSX", xlsx.Source.Format);
        Assert.Equal(10, xlsx.TotalCount);
        Assert.Equal(8, xlsx.LoadedCount);
        Assert.Equal(1, xlsx.WarningCount);
        Assert.Equal(1, xlsx.SkippedCount);
        Assert.Equal(1, xlsx.RejectedCount);

        Assert.Equal(8 + 16, receipts.Count);

        IReadOnlyList<ImportedReceipt> stored = await receipts.GetReceiptsAsync();
        var receivedIds = stored.Select(r => r.ReceiptUid).ToHashSet();

        // Каждая загруженная строка ссылается на реально сохранённый чек,
        // а пропущенный дубликат ссылается на уже существующий чек.
        foreach (ImportReport report in reports)
        {
            foreach (RowProcessingLog row in report.Rows)
            {
                if (row.Status is RowProcessingStatus.Success or RowProcessingStatus.Warning or RowProcessingStatus.Skipped)
                {
                    Assert.NotNull(row.ReceiptUniqueId);
                    Assert.Contains(row.ReceiptUniqueId!, receivedIds);
                    Assert.False(string.IsNullOrWhiteSpace(row.RawRowPreview));
                }
                else
                {
                    Assert.Null(row.ReceiptUniqueId);
                    Assert.False(string.IsNullOrWhiteSpace(row.RawRowPreview));
                }
            }
        }

        // У каждого чека заполнены исходные реквизиты источника.
        Assert.All(stored, r =>
        {
            Assert.False(string.IsNullOrWhiteSpace(r.ReceiptUid));
            Assert.False(string.IsNullOrWhiteSpace(r.FnNumber));
            Assert.False(string.IsNullOrWhiteSpace(r.FiscalSign));
            Assert.True(r.TotalAmountKopecks > 0);
            Assert.NotNull(r.SourceId);
            Assert.False(string.IsNullOrWhiteSpace(r.SourceFileName));
            Assert.False(string.IsNullOrWhiteSpace(r.SourceFormat));
            Assert.NotNull(r.SourceRowNumber);
            Assert.False(string.IsNullOrWhiteSpace(r.RawRowPreview));
        });
    }

    [Fact]
    public async Task RunSimulationAsync_AddsReportWith15Loaded3Skipped2Rejected_And15NewReceipts()
    {
        var storage = new InMemoryImportLogStorage();
        var receipts = new InMemoryReceiptRepository();
        var logService = new ImportLogService(storage);
        var simulator = new DemoImportSimulator(logService, storage, receipts);

        await simulator.SeedAsync();
        int receiptsBefore = receipts.Count;

        await simulator.RunSimulationAsync("XLSX");

        var reportService = new ImportReportService(storage);
        ImportReport? latest = await reportService.GetLatestAsync();

        Assert.NotNull(latest);
        Assert.Equal("XLSX", latest!.Source.Format);
        Assert.Equal(receiptsBefore + 15, receipts.Count);
        Assert.Equal(20, latest.TotalCount);
        Assert.Equal(15, latest.LoadedCount);
        Assert.Equal(1, latest.WarningCount);
        Assert.Equal(3, latest.SkippedCount);
        Assert.Equal(2, latest.RejectedCount);

        var loadedIds = latest.Rows
            .Where(r => r.Status is RowProcessingStatus.Success or RowProcessingStatus.Warning)
            .Select(r => r.ReceiptUniqueId!)
            .ToHashSet();
        var skippedIds = latest.Rows
            .Where(r => r.Status == RowProcessingStatus.Skipped)
            .Select(r => r.ReceiptUniqueId!)
            .ToList();

        Assert.Equal(15, loadedIds.Count);
        Assert.All(skippedIds, id => Assert.Contains(id, loadedIds)); // дубликаты внутри того же импорта
        Assert.Equal(3, skippedIds.Count);
        Assert.All(latest.Rows.Where(r => r.Status == RowProcessingStatus.Error),
            r => Assert.Null(r.ReceiptUniqueId));

        IReadOnlyList<ImportedReceipt> newReceipts =
            await receipts.GetReceiptsAsync(new ReceiptFilter { SourceId = latest.Source.Id });
        Assert.Equal(15, newReceipts.Count);
    }
}
