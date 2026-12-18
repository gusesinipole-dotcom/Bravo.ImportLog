using Bravo.ImportLog.Models;
using Bravo.ImportLog.Storage;

namespace Bravo.ImportLog.Services;

/// <summary>
/// Формирует отчёты об импорте (п.5) по данным журнала импорта (п.4).
/// </summary>
public sealed class ImportReportService
{
    private readonly IImportLogReadStorage _readStorage;

    public ImportReportService(IImportLogReadStorage readStorage)
    {
        _readStorage = readStorage ?? throw new ArgumentNullException(nameof(readStorage));
    }

    /// <summary>Отчёты по всем импортам, начиная с самого свежего.</summary>
    public async Task<IReadOnlyList<ImportReport>> GetReportsAsync(CancellationToken ct = default)
    {
        var sources = await _readStorage.GetSourcesAsync(ct).ConfigureAwait(false);
        var reports = new List<ImportReport>(sources.Count);

        foreach (var source in sources.OrderByDescending(s => s.ImportedAt))
        {
            ct.ThrowIfCancellationRequested();
            var rows = await _readStorage.GetRowsAsync(source.Id, ct).ConfigureAwait(false);
            reports.Add(BuildReport(source, rows));
        }

        return reports;
    }

    public async Task<ImportReport?> GetLatestAsync(CancellationToken ct = default)
    {
        var reports = await GetReportsAsync(ct).ConfigureAwait(false);
        return reports.FirstOrDefault();
    }

    public async Task<ImportReport?> GetBySourceAsync(Guid sourceId, CancellationToken ct = default)
    {
        var sources = await _readStorage.GetSourcesAsync(ct).ConfigureAwait(false);
        var source = sources.FirstOrDefault(s => s.Id == sourceId);
        if (source is null) return null;

        var rows = await _readStorage.GetRowsAsync(sourceId, ct).ConfigureAwait(false);
        return BuildReport(source, rows);
    }

    /// <summary>
    /// Чистое построение отчёта из источника и его строк.
    /// Удобно для интеграции, когда источник и строки уже есть в памяти (например, сразу после импорта).
    /// </summary>
    public static ImportReport BuildReport(ImportSourceLog source, IEnumerable<RowProcessingLog> rows)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(rows);

        var orderedRows = rows
            .Where(r => r is not null)
            .OrderBy(r => r.RowNumber)
            .ThenBy(r => r.ProcessedAt)
            .ToList();

        return new ImportReport
        {
            Source = source,
            Rows = orderedRows
        };
    }
}
