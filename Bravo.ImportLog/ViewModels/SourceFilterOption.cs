namespace Bravo.ImportLog.ViewModels;

/// <summary>Элемент выпадающего списка фильтра по источнику импорта.</summary>
public sealed class SourceFilterOption
{
    public static SourceFilterOption All { get; } = new(null, "Все источники");

    public SourceFilterOption(Guid? sourceId, string display)
    {
        SourceId = sourceId;
        Display = display;
    }

    public Guid? SourceId { get; }

    public string Display { get; }
}
