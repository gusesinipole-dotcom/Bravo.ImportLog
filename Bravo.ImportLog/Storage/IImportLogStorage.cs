using Bravo.ImportLog.Models;

namespace Bravo.ImportLog.Storage;

/// <summary>
/// Точка интеграции с БД (п.1).
/// Команда реализует этот интерфейс под свой DbContext/ADO.NET.
/// </summary>
public interface IImportLogStorage
{
    Task SaveSourceAsync(ImportSourceLog source, CancellationToken ct = default);
    Task SaveRowAsync(RowProcessingLog row, CancellationToken ct = default);
    Task SaveRowsAsync(IEnumerable<RowProcessingLog> rows, CancellationToken ct = default);
}