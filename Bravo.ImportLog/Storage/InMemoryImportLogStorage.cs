using Bravo.ImportLog.Models;

namespace Bravo.ImportLog.Storage;

/// <summary>
/// Хранилище в памяти — для тестов и демонстрации.
/// </summary>
public class InMemoryImportLogStorage : IImportLogStorage
{
    public List<ImportSourceLog> Sources { get; } = new();
    public List<RowProcessingLog> Rows { get; } = new();

    public Task SaveSourceAsync(ImportSourceLog source, CancellationToken ct = default)
    {
        Sources.Add(source);
        return Task.CompletedTask;
    }

    public Task SaveRowAsync(RowProcessingLog row, CancellationToken ct = default)
    {
        Rows.Add(row);
        return Task.CompletedTask;
    }

    public Task SaveRowsAsync(IEnumerable<RowProcessingLog> rows, CancellationToken ct = default)
    {
        Rows.AddRange(rows);
        return Task.CompletedTask;
    }
}