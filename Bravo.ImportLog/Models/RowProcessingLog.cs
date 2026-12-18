using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Bravo.ImportLog.Models;

/// <summary>
/// Запись о результате обработки одной строки.
/// </summary>
public class RowProcessingLog : INotifyPropertyChanged
{
    private RowProcessingStatus _status;
    private string _message = string.Empty;

    public Guid Id { get; set; } = Guid.NewGuid();

    // Связь с источником импорта
    public Guid SourceId { get; set; }
    public string SourceFileName { get; set; } = string.Empty;
    public string SourceFormat { get; set; } = string.Empty;

    // Номер строки в файле
    public int RowNumber { get; set; }

    // Уникальный ID чека (из п.2)
    public string? ReceiptUniqueId { get; set; }

    /// <summary>Сокращённый ID чека для компактного отображения в таблицах.</summary>
    public string ReceiptIdShort
    {
        get
        {
            if (string.IsNullOrWhiteSpace(ReceiptUniqueId)) return "—";
            return ReceiptUniqueId.Length <= 18 ? ReceiptUniqueId : ReceiptUniqueId[..12] + "…";
        }
    }

    // Превью исходной строки (для отладки)
    public string? RawRowPreview { get; set; }

    // Результат обработки (п.4)
    public RowProcessingStatus Status
    {
        get => _status;
        set
        {
            if (_status == value) return;
            _status = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StatusDisplay));
        }
    }

    /// <summary>
    /// Понятное пользователю представление статуса строки.
    /// </summary>
    public string StatusDisplay => Status switch
    {
        RowProcessingStatus.Success => "Загружено",
        RowProcessingStatus.Warning => "Загружено (предупреждение)",
        RowProcessingStatus.Skipped => "Пропущено (дубликат)",
        RowProcessingStatus.Error => "Отклонено",
        _ => Status.ToString()
    };

    public string Message
    {
        get => _message;
        set
        {
            if (_message == value) return;
            _message = value;
            OnPropertyChanged();
        }
    }

    public DateTime ProcessedAt { get; set; } = DateTime.Now;

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}