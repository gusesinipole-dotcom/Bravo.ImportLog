using Bravo.ImportLog.Models;
using Bravo.ImportLog.Storage;

namespace Bravo.ImportLog.Tests;

public class InMemoryReceiptRepositoryTests
{
    private static readonly Guid SourceA = Guid.NewGuid();
    private static readonly Guid SourceB = Guid.NewGuid();

    [Fact]
    public async Task GetReceiptsAsync_SortsByIssuedAtDescending_AndProjectsDictionaries()
    {
        var repo = new InMemoryReceiptRepository();
        repo.AddRange(new[]
        {
            TestData.Receipt("uid-1", "9960440300123456", 1001, "1111111111", "3906123456", SourceA, "a.xlsx", "XLSX", new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.FromHours(3)), 12345,
                operationType: 2, taxSystemCode: 4),
            TestData.Receipt("uid-2", "9960440300123456", 1002, "2222222222", "3906123456", SourceA, "a.xlsx", "XLSX", new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.FromHours(3)), 50000),
            TestData.Receipt("uid-3", "9960440300654321", 1003, "3333333333", "390612345678", SourceB, "b.xml", "XML", new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.FromHours(3)), 99900)
        });

        IReadOnlyList<ImportedReceipt> items = await repo.GetReceiptsAsync();

        Assert.Equal(new[] { "uid-2", "uid-3", "uid-1" }, items.Select(r => r.ReceiptUid));
        Assert.Equal(500m, items[0].TotalAmount);
        Assert.Equal(1, items[0].OperationType);
        Assert.Equal("Приход", items[0].OperationTypeName);
        Assert.Equal("ОСН", items[0].TaxSystemName);

        var third = items[2];
        Assert.Equal(123.45m, third.TotalAmount);
        Assert.Equal(2, third.OperationType);
        Assert.Equal("Возврат прихода", third.OperationTypeName);
        Assert.Equal(4, third.TaxSystemCode);
        Assert.Equal("УСН доход-расход", third.TaxSystemName);
    }

    [Theory]
    [InlineData("1002", 1)]          // ФД
    [InlineData("uid-3", 1)]         // UID
    [InlineData("390612345678", 3)]  // ИНН (у трёх чеков один и тот же ИНН)
    [InlineData("b.xml", 2)]         // имя файла (два чека из b.xml)
    [InlineData("3333333333", 1)]    // ФП (уникальный у uid-3)
    [InlineData("9960440300654321", 3)] // ФН (у трёх чеков один и тот же ФН)
    [InlineData("нет такого", 0)]
    public async Task GetReceiptsAsync_FiltersBySearchText(string search, int expectedCount)
    {
        var repo = CreatePopulatedRepository();

        IReadOnlyList<ImportedReceipt> items = await repo.GetReceiptsAsync(new ReceiptFilter { SearchText = search });

        Assert.Equal(expectedCount, items.Count);
    }

    [Fact]
    public async Task GetReceiptsAsync_FiltersByFormatAndSource()
    {
        var repo = CreatePopulatedRepository();

        IReadOnlyList<ImportedReceipt> xml = await repo.GetReceiptsAsync(new ReceiptFilter { Format = "xml" });
        IReadOnlyList<ImportedReceipt> sourceA = await repo.GetReceiptsAsync(new ReceiptFilter { SourceId = SourceA });
        IReadOnlyList<ImportedReceipt> combined = await repo.GetReceiptsAsync(new ReceiptFilter { Format = "XML", SourceId = SourceA, SearchText = "нет такого" });

        Assert.Equal(2, xml.Count);
        Assert.All(xml, r => Assert.Equal("XML", r.SourceFormat));
        Assert.Equal(3, sourceA.Count);
        Assert.All(sourceA, r => Assert.Equal(SourceA, r.SourceId));
        Assert.Empty(combined);
    }

    [Fact]
    public async Task AddOrUpdate_ReplacesReceiptWithSameUid()
    {
        var repo = new InMemoryReceiptRepository();
        var original = TestData.Receipt("same-uid", "9960440300123456", 1, "1111111111", "3906123456", SourceA, "a.xlsx", "XLSX", DateTimeOffset.UtcNow, 10000);
        var updated = TestData.Receipt("SAME-UID", "9960440300123456", 1, "1111111111", "3906123456", SourceA, "a.xlsx", "XLSX", original.IssuedAt, 25000);

        repo.AddOrUpdate(original);
        repo.AddOrUpdate(updated);

        IReadOnlyList<ImportedReceipt> items = await repo.GetReceiptsAsync();
        Assert.Single(items);
        Assert.Equal(250m, items[0].TotalAmount);
    }

    private static InMemoryReceiptRepository CreatePopulatedRepository()
    {
        var repo = new InMemoryReceiptRepository();
        repo.AddRange(new[]
        {
            TestData.Receipt("uid-1", "9960440300123456", 1001, "1111111111", "3906123456", SourceA, "a.xlsx", "XLSX", new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero), 10000),
            TestData.Receipt("uid-2", "9960440300123456", 1002, "2222222222", "3906123456", SourceA, "a.xlsx", "XLSX", new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero), 20000),
            TestData.Receipt("uid-3", "9960440300654321", 2001, "3333333333", "390612345678", SourceB, "b.xml", "XML", new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero), 30000),
            TestData.Receipt("uid-4", "9960440300654321", 2002, "4444444444", "390612345678", SourceA, "a.xlsx", "XLSX", new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero), 40000),
            TestData.Receipt("uid-5", "9960440300654321", 2003, "5555555555", "390612345678", SourceB, "b.xml", "XML", new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.Zero), 50000)
        });
        return repo;
    }
}

internal static class TestData
{
    public static ImportSourceLog Source(string fileName, string format, DateTime importedAt) => new()
    {
        Id = Guid.NewGuid(),
        FileName = fileName,
        FilePath = $@"C:\Import\{fileName}",
        Format = format,
        ImportedAt = importedAt,
        PackageKey = "PKG-TEST"
    };

    public static RowProcessingLog Row(ImportSourceLog source, int rowNumber, RowProcessingStatus status, DateTime processedAt) => new()
    {
        Id = Guid.NewGuid(),
        SourceId = source.Id,
        SourceFileName = source.FileName,
        SourceFormat = source.Format,
        RowNumber = rowNumber,
        ReceiptUniqueId = status is RowProcessingStatus.Success or RowProcessingStatus.Warning or RowProcessingStatus.Skipped
            ? $"uid-{rowNumber}"
            : null,
        RawRowPreview = $"{source.Format} | строка {rowNumber}",
        Status = status,
        Message = status.ToString(),
        ProcessedAt = processedAt
    };

    public static ImportedReceipt Receipt(
        string uid,
        string fn,
        long fd,
        string fp,
        string? inn,
        Guid? sourceId,
        string sourceFile,
        string sourceFormat,
        DateTimeOffset issuedAt,
        long amountKopecks,
        int operationType = 1,
        int taxSystemCode = 1) => new()
    {
        ReceiptUid = uid,
        FnNumber = fn,
        FiscalDocNumber = fd,
        FiscalSign = fp,
        SellerInn = inn,
        IssuedAt = issuedAt,
        OperationType = operationType,
        TaxSystemCode = taxSystemCode,
        TotalAmountKopecks = amountKopecks,
        TotalVatKopecks = 0,
        ImportedAt = issuedAt.AddMinutes(1),
        SourceId = sourceId,
        SourceFileName = sourceFile,
        SourceFormat = sourceFormat,
        SourceFilePath = $@"C:\Import\{sourceFile}",
        SourcePackageKey = "PKG-TEST",
        SourceImportedAt = issuedAt.AddMinutes(1),
        SourceRowNumber = 2,
        RawRowPreview = $"{sourceFormat} | строка 2 | ФН={fn}; ФД={fd}"
    };
}
