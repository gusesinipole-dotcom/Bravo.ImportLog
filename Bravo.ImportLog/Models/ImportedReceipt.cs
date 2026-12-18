namespace Bravo.ImportLog.Models;

/// <summary>
/// Проекция импортированного чека для просмотра списка и исходных реквизитов (п.6).
/// Поля соответствуют схеме dbo.Receipts и дополнены сведениями об источнике импорта.
/// </summary>
public sealed class ImportedReceipt
{
    /// <summary>Идентификатор в таблице dbo.Receipts (если уже присвоен БД).</summary>
    public long Id { get; init; }

    /// <summary>Уникальный SHA-256 идентификатор чека (dbo.Receipts.CheckUid).</summary>
    public string ReceiptUid { get; init; } = string.Empty;

    public string FnNumber { get; init; } = string.Empty;
    public long FiscalDocNumber { get; init; }
    public string FiscalSign { get; init; } = string.Empty;
    public string? SellerInn { get; init; }

    /// <summary>Дата и время расчёта с часовым поясом (dbo.Receipts.IssuedAt).</summary>
    public DateTimeOffset IssuedAt { get; init; }

    /// <summary>Признак расчёта: 1 — приход, 2 — возврат прихода, 3 — расход, 4 — возврат расхода.</summary>
    public int OperationType { get; init; } = 1;

    /// <summary>Код системы налогообложения (1, 2, 4, 8, 16, 32) или null.</summary>
    public int? TaxSystemCode { get; init; }

    /// <summary>Итог чека в копейках (dbo.Receipts.TotalAmountKopecks).</summary>
    public long TotalAmountKopecks { get; init; }

    /// <summary>НДС чека в копейках (dbo.Receipts.TotalVatKopecks).</summary>
    public long TotalVatKopecks { get; init; }

    /// <summary>Момент сохранения чека в локальную БД.</summary>
    public DateTimeOffset ImportedAt { get; init; }

    // --- Исходные реквизиты источника импорта ---

    public Guid? SourceId { get; init; }
    public string SourceFileName { get; init; } = string.Empty;
    public string SourceFormat { get; init; } = string.Empty;
    public string? SourceFilePath { get; init; }
    public string? SourcePackageKey { get; init; }
    public DateTimeOffset? SourceImportedAt { get; init; }

    /// <summary>Номер строки исходного файла, из которой получен чек.</summary>
    public int? SourceRowNumber { get; init; }

    /// <summary>Текстовое представление исходной строки файла.</summary>
    public string? RawRowPreview { get; init; }

    // --- Вычисляемые значения для отображения ---

    public decimal TotalAmount => TotalAmountKopecks / 100m;
    public decimal TotalVat => TotalVatKopecks / 100m;

    public string OperationTypeName => ReceiptDictionaries.GetOperationTypeName(OperationType);

    public string TaxSystemName => ReceiptDictionaries.GetTaxSystemName(TaxSystemCode);

    public string SourceDisplay => string.IsNullOrWhiteSpace(SourceFormat)
        ? SourceFileName
        : $"{SourceFileName} ({SourceFormat})";
}
