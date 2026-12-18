namespace Bravo.ImportLog.Models;

/// <summary>
/// Отчёт об одном импорте (п.5).
/// Показатели вычисляются из строк журнала, поэтому отчёт всегда согласован с журналом импорта (п.4).
/// </summary>
public sealed class ImportReport
{
    public required ImportSourceLog Source { get; init; }

    /// <summary>Строки импорта в порядке номеров строк файла.</summary>
    public IReadOnlyList<RowProcessingLog> Rows { get; init; } = Array.Empty<RowProcessingLog>();

    /// <summary>Загружено в БД: успешные строки и строки, сохранённые с предупреждением.</summary>
    public int LoadedCount => Rows.Count(r => r.Status is RowProcessingStatus.Success or RowProcessingStatus.Warning);

    /// <summary>Пропущено: дубликаты, не сохранённые повторно.</summary>
    public int SkippedCount => Rows.Count(r => r.Status == RowProcessingStatus.Skipped);

    /// <summary>Отклонено: некорректные строки, не попавшие в БД.</summary>
    public int RejectedCount => Rows.Count(r => r.Status == RowProcessingStatus.Error);

    /// <summary>Сколько из загруженных записей сохранено с предупреждением.</summary>
    public int WarningCount => Rows.Count(r => r.Status == RowProcessingStatus.Warning);

    /// <summary>Всего обработанных строк файла: загружено + пропущено + отклонено.</summary>
    public int TotalCount => LoadedCount + SkippedCount + RejectedCount;

    public DateTime? CompletedAt => Rows.Count == 0 ? null : Rows.Max(r => r.ProcessedAt);

    public bool IsEmpty => Rows.Count == 0;

    /// <summary>Краткое представление импорта для списка выбора.</summary>
    public string DisplayName => $"{Source.FileName} · {Source.Format} · {Source.ImportedAt:dd.MM.yyyy HH:mm}";
}
