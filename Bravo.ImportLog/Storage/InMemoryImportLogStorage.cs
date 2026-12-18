using Bravo.ImportLog.Models;

namespace Bravo.ImportLog.Storage;

/// <summary>
/// Хранилище в памяти — для тестов и демонстрации.
/// Реализует и запись (п.4), и чтение (п.5–6).
/// </summary>
public class InMemoryImportLogStorage : IImportLogStorage, IImportLogReadStorage
{
    private readonly object _sync = new();
    private readonly List<ImportSourceLog> _sources = new();
    private readonly List<RowProcessingLog> _rows = new();

    public IReadOnlyList<ImportSourceLog> Sources
    {
        get { lock (_sync) return _sources.ToList(); }
    }

    public IReadOnlyList<RowProcessingLog> Rows
    {
        get { lock (_sync) return _rows.ToList(); }
    }

    public Task SaveSourceAsync(ImportSourceLog source, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        lock (_sync)
        {
            int index = _sources.FindIndex(s => s.Id == source.Id);
            if (index >= 0)
                _sources[index] = source;
            else
                _sources.Add(source);
        }

        return Task.CompletedTask;
    }

    public Task SaveRowAsync(RowProcessingLog row, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(row);
        UpsertRow(row);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Идемпотентно сохраняет строки: повторный вызов (например, FlushAsync после SaveRowAsync)
    /// не создаёт дубликатов в хранилище.
    /// </summary>
    public Task SaveRowsAsync(IEnumerable<RowProcessingLog> rows, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(rows);

        lock (_sync)
        {
            foreach (var row in rows)
            {
                if (row == null) continue;

                int index = _rows.FindIndex(r => r.Id == row.Id);
                if (index >= 0)
                    _rows[index] = row;
                else
                    _rows.Add(row);
            }
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ImportSourceLog>> GetSourcesAsync(CancellationToken ct = default)
    {
        lock (_sync)
        {
            return Task.FromResult<IReadOnlyList<ImportSourceLog>>(_sources.ToList());
        }
    }

    public Task<IReadOnlyList<RowProcessingLog>> GetRowsAsync(Guid sourceId, CancellationToken ct = default)
    {
        lock (_sync)
        {
            return Task.FromResult<IReadOnlyList<RowProcessingLog>>(
                _rows.Where(r => r.SourceId == sourceId)
                     .OrderBy(r => r.RowNumber)
                     .ThenBy(r => r.ProcessedAt)
                     .ToList());
        }
    }

    private void UpsertRow(RowProcessingLog row)
    {
        lock (_sync)
        {
            int index = _rows.FindIndex(r => r.Id == row.Id);
            if (index >= 0)
                _rows[index] = row;
            else
                _rows.Add(row);
        }
    }
}
