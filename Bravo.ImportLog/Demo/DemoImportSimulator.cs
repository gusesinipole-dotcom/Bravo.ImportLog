using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Bravo.ImportLog.Models;
using Bravo.ImportLog.Services;
using Bravo.ImportLog.Storage;

namespace Bravo.ImportLog.Demo;

/// <summary>
/// Демонстрационный генератор импортов для автономного запуска без реального парсера XLSX/XML и БД.
/// В общем проекте этот класс не используется: строки журнала создают модули п.1–3.
/// </summary>
public sealed class DemoImportSimulator
{
    private const string DefaultFn = "9960440300123456";
    private const string DefaultInn = "3906123456";

    private readonly ImportLogService _logService;
    private readonly InMemoryImportLogStorage _logStorage;
    private readonly InMemoryReceiptRepository _receipts;

    private int _nextFiscalDoc = 10450;
    private int _nextPackageNumber = 3;
    private int _simulationRun;
    private bool _seeded;

    public DemoImportSimulator(
        ImportLogService logService,
        InMemoryImportLogStorage logStorage,
        InMemoryReceiptRepository receipts)
    {
        _logService = logService;
        _logStorage = logStorage;
        _receipts = receipts;
    }

    /// <summary>Создаёт два демонстрационных импорта (XLSX и XML) для наполнения отчёта и списка чеков.</summary>
    public async Task SeedAsync(CancellationToken ct = default)
    {
        if (_seeded) return;
        _seeded = true;

        await SeedXlsxAsync(ct);
        await SeedXmlAsync(ct);
    }

    /// <summary>Имитирует очередной импорт из 20 строк и обновляет журнал и список чеков.</summary>
    public async Task RunSimulationAsync(string format, CancellationToken ct = default)
    {
        format = format.Trim().ToUpperInvariant();
        string extension = format.ToLowerInvariant();
        int packageNumber = _nextPackageNumber++;
        _simulationRun++;
        int indexOffset = _simulationRun * 5;

        string fileName = $"receipts_2026_{packageNumber:00}.{extension}";
        await _logService.StartFileAsync(
            filePath: $@"C:\Import\{fileName}",
            format: format,
            packageKey: $"PKG-{packageNumber:000}",
            ct: ct);

        ImportSourceLog source = _logService.CurrentSource
            ?? throw new InvalidOperationException("Не удалось создать источник импорта.");

        var loadedReceipts = new List<ImportedReceipt>();
        DateTimeOffset simulationStart = DateTimeOffset.Now;

        // 14 успешно загруженных строк (строки 2–15).
        for (int i = 0; i < 14; i++)
        {
            await Task.Delay(45, ct);
            int row = 2 + i;
            var receipt = NextReceipt(
                source,
                rowNumber: row,
                index: indexOffset + i,
                importedAt: DateTimeOffset.Now,
                issuedAt: simulationStart.AddMinutes(-(i + 1) * 17));

            loadedReceipts.Add(receipt);
            await _logService.SuccessAsync(
                row,
                receipt.ReceiptUid,
                "Чек успешно сохранён в локальной БД",
                receipt.RawRowPreview,
                ct);
            _receipts.AddOrUpdate(receipt);
        }

        // Строка 16: сохранена с предупреждением (отсутствует СНО).
        await Task.Delay(45, ct);
        var warningReceipt = NextReceipt(
            source,
            rowNumber: 16,
            index: indexOffset + 14,
            importedAt: DateTimeOffset.Now,
            missingTaxSystem: true,
            issuedAt: simulationStart.AddMinutes(-255));
        loadedReceipts.Add(warningReceipt);
        await _logService.WarningAsync(
            16,
            "Отсутствует СНО, применено значение по умолчанию (ОСН)",
            warningReceipt.ReceiptUid,
            warningReceipt.RawRowPreview,
            ct);
        _receipts.AddOrUpdate(warningReceipt);

        // Строки 17–19: дубликаты уже загруженных в этом же файле чеков.
        int[] duplicateSourceIndices = { 0, 3, 6 };
        for (int i = 0; i < duplicateSourceIndices.Length; i++)
        {
            await Task.Delay(45, ct);
            int row = 17 + i;
            ImportedReceipt duplicate = loadedReceipts[duplicateSourceIndices[i]];
            await _logService.SkippedAsync(
                row,
                $"Дубликат чека ФН {duplicate.FnNumber} / ФД {duplicate.FiscalDocNumber} — запись пропущена",
                duplicate.ReceiptUid,
                BuildRawRow(
                    source.Format,
                    row,
                    duplicate.FnNumber,
                    duplicate.FiscalDocNumber,
                    duplicate.FiscalSign,
                    duplicate.SellerInn ?? string.Empty,
                    duplicate.IssuedAt,
                    duplicate.TotalAmountKopecks,
                    duplicate.TaxSystemCode),
                ct);
        }

        // Строки 20–21: некорректные строки, отклонённые валидатором.
        var rejectedRows = new (string Message, string Raw)[]
        {
            ("Не заполнено обязательное поле «Дата чека»",
                $"{format} | строка 20 | ФН={DefaultFn}; ФД={_nextFiscalDoc++}; ФП=3849336500; ИНН={DefaultInn}; Дата=; Сумма=1240.00; СНО=1"),
            ("Ошибка парсинга: сумма чека не является числом",
                $"{format} | строка 21 | ФН={DefaultFn}; ФД={_nextFiscalDoc++}; ФП=3849336501; ИНН={DefaultInn}; Дата=18.12.2026 10:15; Сумма=12,4O; СНО=1")
        };

        for (int i = 0; i < rejectedRows.Length; i++)
        {
            await Task.Delay(45, ct);
            await _logService.ErrorAsync(
                20 + i,
                rejectedRows[i].Message,
                receiptId: null,
                raw: rejectedRows[i].Raw,
                ct: ct);
        }

        await _logService.FlushAsync(ct);
    }

    private async Task SeedXlsxAsync(CancellationToken ct)
    {
        var source = new ImportSourceLog
        {
            Id = Guid.NewGuid(),
            FileName = "receipts_2024_12.xlsx",
            FilePath = @"C:\Import\receipts_2024_12.xlsx",
            Format = "XLSX",
            ImportedAt = DateTime.Now.AddDays(-1).AddHours(-1),
            PackageKey = "PKG-001"
        };

        await _logStorage.SaveSourceAsync(source, ct);

        var rows = new List<RowProcessingLog>();
        var loadedReceipts = new List<ImportedReceipt>();
        DateTimeOffset baseTime = new(source.ImportedAt.AddSeconds(1));

        // Строки 2–8: успешно загружены.
        for (int i = 0; i < 7; i++)
        {
            int row = 2 + i;
            var receipt = NextReceipt(
                source,
                rowNumber: row,
                index: i,
                importedAt: baseTime.AddMilliseconds(i * 180));

            loadedReceipts.Add(receipt);
            rows.Add(CreateRow(
                source,
                row,
                RowProcessingStatus.Success,
                "Чек успешно сохранён в локальной БД",
                receipt.ReceiptUid,
                receipt.RawRowPreview,
                baseTime.AddMilliseconds(i * 180)));
        }

        // Строка 9: загружена с предупреждением.
        var warningReceipt = NextReceipt(
            source,
            rowNumber: 9,
            index: 7,
            importedAt: baseTime.AddSeconds(2),
            missingTaxSystem: true);
        loadedReceipts.Add(warningReceipt);
        rows.Add(CreateRow(
            source,
            9,
            RowProcessingStatus.Warning,
            "Отсутствует СНО, применено значение по умолчанию (ОСН)",
            warningReceipt.ReceiptUid,
            warningReceipt.RawRowPreview,
            baseTime.AddSeconds(2)));

        // Строка 10: дубликат строки 5.
        ImportedReceipt duplicate = loadedReceipts[3];
        rows.Add(CreateRow(
            source,
            10,
            RowProcessingStatus.Skipped,
            $"Дубликат чека ФН {duplicate.FnNumber} / ФД {duplicate.FiscalDocNumber} — запись пропущена",
            duplicate.ReceiptUid,
            BuildRawRow(
                source.Format,
                10,
                duplicate.FnNumber,
                duplicate.FiscalDocNumber,
                duplicate.FiscalSign,
                duplicate.SellerInn ?? string.Empty,
                duplicate.IssuedAt,
                duplicate.TotalAmountKopecks,
                duplicate.TaxSystemCode),
            baseTime.AddSeconds(3)));

        // Строка 11: отклонена из-за пустой суммы.
        rows.Add(CreateRow(
            source,
            11,
            RowProcessingStatus.Error,
            "Ошибка парсинга: пустая сумма чека",
            receiptId: null,
            raw: $"XLSX | строка 11 | ФН={DefaultFn}; ФД={_nextFiscalDoc++}; ФП=3849336111; ИНН={DefaultInn}; Дата=16.12.2026 12:40; Сумма=; СНО=1",
            processedAt: baseTime.AddSeconds(4)));

        await _logStorage.SaveRowsAsync(rows, ct);
        _receipts.AddRange(loadedReceipts);
    }

    private async Task SeedXmlAsync(CancellationToken ct)
    {
        await _logService.StartFileAsync(
            filePath: @"C:\Import\receipts_2025_01.xml",
            format: "XML",
            packageKey: "PKG-002",
            ct: ct);

        ImportSourceLog source = _logService.CurrentSource
            ?? throw new InvalidOperationException("Не удалось создать демонстрационный источник XML.");

        var loadedReceipts = new List<ImportedReceipt>();
        DateTimeOffset start = DateTimeOffset.Now;

        // Строки 2–16: успешно загружены (15 записей).
        for (int i = 0; i < 15; i++)
        {
            await Task.Delay(12, ct);
            int row = 2 + i;
            var receipt = NextReceipt(
                source,
                rowNumber: row,
                index: 20 + i,
                importedAt: DateTimeOffset.Now);

            loadedReceipts.Add(receipt);
            await _logService.SuccessAsync(
                row,
                receipt.ReceiptUid,
                "Чек успешно сохранён в локальной БД",
                receipt.RawRowPreview,
                ct);
            _receipts.AddOrUpdate(receipt);
        }

        // Строка 17: загружена с предупреждением.
        await Task.Delay(12, ct);
        var warningReceipt = NextReceipt(
            source,
            rowNumber: 17,
            index: 35,
            importedAt: DateTimeOffset.Now,
            missingTaxSystem: true);
        loadedReceipts.Add(warningReceipt);
        await _logService.WarningAsync(
            17,
            "Отсутствует СНО, применено значение по умолчанию (ОСН)",
            warningReceipt.ReceiptUid,
            warningReceipt.RawRowPreview,
            ct);
        _receipts.AddOrUpdate(warningReceipt);

        // Строки 18–19: дубликаты строк 3 и 8.
        int[] duplicateSourceIndices = { 1, 6 };
        for (int i = 0; i < duplicateSourceIndices.Length; i++)
        {
            await Task.Delay(12, ct);
            int row = 18 + i;
            ImportedReceipt duplicate = loadedReceipts[duplicateSourceIndices[i]];
            await _logService.SkippedAsync(
                row,
                $"Дубликат чека ФН {duplicate.FnNumber} / ФД {duplicate.FiscalDocNumber} — запись пропущена",
                duplicate.ReceiptUid,
                BuildRawRow(
                    source.Format,
                    row,
                    duplicate.FnNumber,
                    duplicate.FiscalDocNumber,
                    duplicate.FiscalSign,
                    duplicate.SellerInn ?? string.Empty,
                    duplicate.IssuedAt,
                    duplicate.TotalAmountKopecks,
                    duplicate.TaxSystemCode),
                ct);
        }

        // Строки 20–21: отклонены.
        await Task.Delay(12, ct);
        await _logService.ErrorAsync(
            20,
            "Не заполнено обязательное поле «Дата чека»",
            receiptId: null,
            raw: $"XML | строка 20 | ФН={DefaultFn}; ФД={_nextFiscalDoc++}; ФП=3849336220; ИНН={DefaultInn}; Дата=; Сумма=2150.00; СНО=1",
            ct: ct);

        await Task.Delay(12, ct);
        await _logService.ErrorAsync(
            21,
            "Ошибка парсинга: сумма чека не является числом",
            receiptId: null,
            raw: $"XML | строка 21 | ФН={DefaultFn}; ФД={_nextFiscalDoc++}; ФП=3849336221; ИНН={DefaultInn}; Дата={start:dd.MM.yyyy HH:mm}; Сумма=980.5X; СНО=1",
            ct: ct);

        await _logService.FlushAsync(ct);
    }

    private ImportedReceipt NextReceipt(
        ImportSourceLog source,
        int rowNumber,
        int index,
        DateTimeOffset importedAt,
        bool missingTaxSystem = false,
        DateTimeOffset? issuedAt = null,
        string? formatOverride = null)
    {
        long fiscalDoc = _nextFiscalDoc++;
        string fiscalSign = (3849200000L + fiscalDoc * 13L).ToString(CultureInfo.InvariantCulture);
        string inn = index % 4 == 3 ? "390612345678" : DefaultInn;
        string format = formatOverride ?? source.Format;

        DateTimeOffset issued = issuedAt ?? new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.FromHours(2))
            .AddMinutes(index * 19 + (int)(fiscalDoc % 17));

        long amountKopecks = 15000 + (fiscalDoc * 137L) % 450000L;
        int? taxSystemCode = missingTaxSystem ? null : (index % 5 == 2 ? 2 : 1);
        int operationType = fiscalDoc % 13 == 0 ? 2 : 1;

        // Ставка НДС: 22% (расчётная), 10% (расчётная) или без НДС.
        long vatKopecks = (index % 4) switch
        {
            1 => (long)Math.Round(amountKopecks * 22m / 122m, MidpointRounding.AwayFromZero),
            2 => (long)Math.Round(amountKopecks * 10m / 110m, MidpointRounding.AwayFromZero),
            _ => 0L
        };

        string receiptUid = ComputeReceiptUid(DefaultFn, fiscalDoc, fiscalSign, inn, issued, amountKopecks);
        string raw = BuildRawRow(format, rowNumber, DefaultFn, fiscalDoc, fiscalSign, inn, issued, amountKopecks, taxSystemCode);

        return new ImportedReceipt
        {
            ReceiptUid = receiptUid,
            FnNumber = DefaultFn,
            FiscalDocNumber = fiscalDoc,
            FiscalSign = fiscalSign,
            SellerInn = inn,
            IssuedAt = issued,
            OperationType = operationType,
            TaxSystemCode = taxSystemCode,
            TotalAmountKopecks = amountKopecks,
            TotalVatKopecks = vatKopecks,
            ImportedAt = importedAt,
            SourceId = source.Id,
            SourceFileName = source.FileName,
            SourceFormat = source.Format,
            SourceFilePath = source.FilePath,
            SourcePackageKey = source.PackageKey,
            SourceImportedAt = source.ImportedAt,
            SourceRowNumber = rowNumber,
            RawRowPreview = raw
        };
    }

    private static RowProcessingLog CreateRow(
        ImportSourceLog source,
        int rowNumber,
        RowProcessingStatus status,
        string message,
        string? receiptId,
        string? raw,
        DateTimeOffset processedAt) => new()
    {
        SourceId = source.Id,
        SourceFileName = source.FileName,
        SourceFormat = source.Format,
        RowNumber = rowNumber,
        ReceiptUniqueId = receiptId,
        RawRowPreview = raw,
        Status = status,
        Message = message,
        ProcessedAt = processedAt.LocalDateTime
    };

    private static string BuildRawRow(
        string format,
        int rowNumber,
        string fn,
        long fiscalDoc,
        string fiscalSign,
        string inn,
        DateTimeOffset issuedAt,
        long? amountKopecks,
        int? taxSystemCode)
    {
        string amount = amountKopecks.HasValue
            ? (amountKopecks.Value / 100m).ToString("0.00", CultureInfo.InvariantCulture)
            : string.Empty;

        return $"{format} | строка {rowNumber} | ФН={fn}; ФД={fiscalDoc}; ФП={fiscalSign}; ИНН={inn}; " +
               $"Дата={issuedAt:dd.MM.yyyy HH:mm}; Сумма={amount}; СНО={taxSystemCode?.ToString(CultureInfo.InvariantCulture) ?? string.Empty}";
    }

    /// <summary>Тот же алгоритм, что и в CheckRecord.GenerateId() из общей модели команды.</summary>
    private static string ComputeReceiptUid(
        string fn,
        long fiscalDoc,
        string fiscalSign,
        string inn,
        DateTimeOffset issuedAt,
        long amountKopecks)
    {
        string data = string.Join(
            "|",
            fn.Trim(),
            fiscalDoc.ToString(CultureInfo.InvariantCulture),
            fiscalSign.Trim(),
            inn.Trim(),
            issuedAt.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            (amountKopecks / 100m).ToString("0.00", CultureInfo.InvariantCulture));

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
