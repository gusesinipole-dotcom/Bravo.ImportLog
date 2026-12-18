using Bravo.ImportLog.Models;

namespace Bravo.ImportLog.Storage;

/// <summary>
/// Чтение журнала импорта для отчёта (п.5) и просмотра исходных реквизитов (п.6).
/// Выделено в отдельный интерфейс, чтобы не ломать уже реализованный IImportLogStorage (п.1).
/// </summary>
public interface IImportLogReadStorage
{
    /// <summary>Вернуть все источники импорта (в любом порядке).</summary>
    Task<IReadOnlyList<ImportSourceLog>> GetSourcesAsync(CancellationToken ct = default);

    /// <summary>Вернуть строки обработки указанного источника импорта.</summary>
    Task<IReadOnlyList<RowProcessingLog>> GetRowsAsync(Guid sourceId, CancellationToken ct = default);
}
