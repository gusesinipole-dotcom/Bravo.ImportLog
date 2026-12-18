using Bravo.ImportLog.Models;

namespace Bravo.ImportLog.Storage;

/// <summary>
/// Чтение сохранённых чеков вместе с исходными реквизитами источника для экрана просмотра (п.6).
/// Реализуется командой, отвечающей за локальную БД (п.1), поверх dbo.Receipts + журнала импорта.
/// </summary>
public interface IReceiptQueryRepository
{
    Task<IReadOnlyList<ImportedReceipt>> GetReceiptsAsync(
        ReceiptFilter? filter = null,
        CancellationToken ct = default);
}
