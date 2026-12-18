using Bravo.ImportLog.Models;

namespace Bravo.ImportLog.Storage;

/// <summary>
/// Репозиторий чеков в памяти для демонстрации и тестов.
/// В общем проекте заменяется реализацией IReceiptQueryRepository поверх локальной БД.
/// </summary>
public sealed class InMemoryReceiptRepository : IReceiptQueryRepository
{
    private readonly object _sync = new();
    private readonly List<ImportedReceipt> _items = new();

    public int Count
    {
        get { lock (_sync) return _items.Count; }
    }

    /// <summary>Добавить чек. Чек с тем же ReceiptUid заменяется (идемпотентность импорта).</summary>
    public void AddOrUpdate(ImportedReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);

        lock (_sync)
        {
            int index = _items.FindIndex(r =>
                string.Equals(r.ReceiptUid, receipt.ReceiptUid, StringComparison.OrdinalIgnoreCase));

            if (index >= 0)
                _items[index] = receipt;
            else
                _items.Add(receipt);
        }
    }

    public void AddRange(IEnumerable<ImportedReceipt> receipts)
    {
        ArgumentNullException.ThrowIfNull(receipts);

        foreach (var receipt in receipts)
            AddOrUpdate(receipt);
    }

    public void Clear()
    {
        lock (_sync) _items.Clear();
    }

    public Task<IReadOnlyList<ImportedReceipt>> GetReceiptsAsync(
        ReceiptFilter? filter = null,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        filter ??= new ReceiptFilter();
        string? search = string.IsNullOrWhiteSpace(filter.SearchText)
            ? null
            : filter.SearchText.Trim();

        List<ImportedReceipt> snapshot;
        lock (_sync) snapshot = _items.ToList();

        IEnumerable<ImportedReceipt> query = snapshot;

        if (search is not null)
        {
            query = query.Where(r =>
                Contains(r.ReceiptUid, search)
                || Contains(r.FnNumber, search)
                || Contains(r.FiscalDocNumber.ToString(), search)
                || Contains(r.FiscalSign, search)
                || Contains(r.SellerInn, search)
                || Contains(r.SourceFileName, search));
        }

        if (!string.IsNullOrWhiteSpace(filter.Format))
        {
            string format = filter.Format.Trim();
            query = query.Where(r => string.Equals(r.SourceFormat, format, StringComparison.OrdinalIgnoreCase));
        }

        if (filter.SourceId is Guid sourceId)
            query = query.Where(r => r.SourceId == sourceId);

        if (filter.IssuedFrom is DateTimeOffset from)
            query = query.Where(r => r.IssuedAt >= from);

        if (filter.IssuedTo is DateTimeOffset to)
            query = query.Where(r => r.IssuedAt <= to);

        IReadOnlyList<ImportedReceipt> result = query
            .OrderByDescending(r => r.IssuedAt)
            .ThenBy(r => r.FnNumber, StringComparer.Ordinal)
            .ThenBy(r => r.FiscalDocNumber)
            .ToList();

        return Task.FromResult(result);
    }

    private static bool Contains(string? value, string search)
        => !string.IsNullOrEmpty(value)
           && value.Contains(search, StringComparison.OrdinalIgnoreCase);
}
