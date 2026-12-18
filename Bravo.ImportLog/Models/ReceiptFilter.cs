namespace Bravo.ImportLog.Models;

/// <summary>
/// Параметры поиска и фильтрации списка импортированных чеков (п.6).
/// </summary>
public sealed class ReceiptFilter
{
    /// <summary>Поиск по ФН, ФД, ФП, ИНН, UID чека или имени файла источника.</summary>
    public string? SearchText { get; init; }

    /// <summary>Формат источника: XLSX или XML. Пусто — без фильтра.</summary>
    public string? Format { get; init; }

    /// <summary>Идентификатор источника импорта. Null — без фильтра.</summary>
    public Guid? SourceId { get; init; }

    public DateTimeOffset? IssuedFrom { get; init; }
    public DateTimeOffset? IssuedTo { get; init; }

    public bool IsEmpty =>
        string.IsNullOrWhiteSpace(SearchText)
        && string.IsNullOrWhiteSpace(Format)
        && SourceId is null
        && IssuedFrom is null
        && IssuedTo is null;
}
