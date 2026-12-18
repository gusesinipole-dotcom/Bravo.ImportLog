namespace Bravo.ImportLog.Models;

/// <summary>
/// Результат обработки одной строки импорта.
/// </summary>
public enum RowProcessingStatus
{
    /// <summary>Строка корректна и сохранена в БД.</summary>
    Success = 0,

    /// <summary>Строка сохранена в БД, но есть замечание (например, применено значение по умолчанию).</summary>
    Warning = 1,

    /// <summary>Строка отклонена: ошибка структуры/парсинга или обязательных полей.</summary>
    Error = 2,

    /// <summary>Строка пропущена: дубликат чека, повторно не сохраняется.</summary>
    Skipped = 3
}