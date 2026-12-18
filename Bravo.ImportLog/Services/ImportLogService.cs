using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Data;
using Bravo.ImportLog.Models;
using Bravo.ImportLog.Storage;

namespace Bravo.ImportLog.Services;

/// <summary>
/// Сервис фиксации источника импорта и результатов обработки строк.
/// </summary>
public class ImportLogService : INotifyPropertyChanged
{
    private readonly IImportLogStorage _storage;
    private readonly object _sync = new();

    public ObservableCollection<RowProcessingLog> CurrentRows { get; } = new();

    private ImportSourceLog? _currentSource;
    public ImportSourceLog? CurrentSource
    {
        get => _currentSource;
        private set
        {
            _currentSource = value;
            OnPropertyChanged();
        }
    }

    public ImportLogService(IImportLogStorage? storage = null)
    {
        _storage = storage ?? new InMemoryImportLogStorage();

        // Разрешаем обновлять коллекцию из фоновых потоков
        BindingOperations.EnableCollectionSynchronization(CurrentRows, _sync);
    }

    /// <summary>
    /// Начать сессию импорта файла.
    /// </summary>
    public async Task StartFileAsync(
        string filePath,
        string format,
        string? packageKey = null,
        CancellationToken ct = default)
    {
        lock (_sync)
        {
            CurrentRows.Clear();
        }

        CurrentSource = new ImportSourceLog
        {
            FileName = Path.GetFileName(filePath),
            FilePath = filePath,
            Format = format.ToUpperInvariant(),
            ImportedAt = DateTime.Now,
            PackageKey = packageKey
        };

        await _storage.SaveSourceAsync(CurrentSource, ct);
        RaiseStatsChanged();
    }

    /// <summary>
    /// Универсальный метод фиксации результата строки.
    /// </summary>
    public async Task<RowProcessingLog> LogRowAsync(
        int rowNumber,
        RowProcessingStatus status,
        string message,
        string? receiptUniqueId = null,
        string? rawRowPreview = null,
        CancellationToken ct = default)
    {
        if (CurrentSource == null)
            throw new InvalidOperationException("Сначала вызовите StartFileAsync().");

        var log = new RowProcessingLog
        {
            SourceId = CurrentSource.Id,
            SourceFileName = CurrentSource.FileName,
            SourceFormat = CurrentSource.Format,
            RowNumber = rowNumber,
            ReceiptUniqueId = receiptUniqueId,
            RawRowPreview = rawRowPreview,
            Status = status,
            Message = message,
            ProcessedAt = DateTime.Now
        };

        lock (_sync)
        {
            CurrentRows.Add(log);
        }

        await _storage.SaveRowAsync(log, ct);
        RaiseStatsChanged();
        return log;
    }

    // Обёртки для команды (п.2–3 будут вызывать именно их)
    public Task<RowProcessingLog> SuccessAsync(
        int row,
        string? receiptId = null,
        string message = "Успешно",
        string? raw = null,
        CancellationToken ct = default)
        => LogRowAsync(row, RowProcessingStatus.Success, message, receiptId, raw, ct);

    public Task<RowProcessingLog> WarningAsync(
        int row,
        string message,
        string? receiptId = null,
        string? raw = null,
        CancellationToken ct = default)
        => LogRowAsync(row, RowProcessingStatus.Warning, message, receiptId, raw, ct);

    /// <summary>
    /// Строка пропущена без сохранения в БД (дубликат чека).
    /// Используется для корректного расчёта показателя «Пропущено» в отчёте (п.5).
    /// </summary>
    public Task<RowProcessingLog> SkippedAsync(
        int row,
        string message = "Дубликат чека — запись пропущена",
        string? receiptId = null,
        string? raw = null,
        CancellationToken ct = default)
        => LogRowAsync(row, RowProcessingStatus.Skipped, message, receiptId, raw, ct);

    public Task<RowProcessingLog> ErrorAsync(
        int row,
        string message,
        string? receiptId = null,
        string? raw = null,
        CancellationToken ct = default)
        => LogRowAsync(row, RowProcessingStatus.Error, message, receiptId, raw, ct);

    /// <summary>
    /// Финальный сброс накопленных строк в хранилище.
    /// </summary>
    public async Task FlushAsync(CancellationToken ct = default)
    {
        List<RowProcessingLog> snapshot;
        lock (_sync)
        {
            snapshot = CurrentRows.ToList();
        }

        await _storage.SaveRowsAsync(snapshot, ct);
    }

    public int TotalCount
    {
        get { lock (_sync) return CurrentRows.Count; }
    }

    public int SuccessCount
    {
        get { lock (_sync) return CurrentRows.Count(r => r.Status == RowProcessingStatus.Success); }
    }

    public int WarningCount
    {
        get { lock (_sync) return CurrentRows.Count(r => r.Status == RowProcessingStatus.Warning); }
    }

    public int SkippedCount
    {
        get { lock (_sync) return CurrentRows.Count(r => r.Status == RowProcessingStatus.Skipped); }
    }

    public int ErrorCount
    {
        get { lock (_sync) return CurrentRows.Count(r => r.Status == RowProcessingStatus.Error); }
    }

    private void RaiseStatsChanged()
    {
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(SuccessCount));
        OnPropertyChanged(nameof(WarningCount));
        OnPropertyChanged(nameof(SkippedCount));
        OnPropertyChanged(nameof(ErrorCount));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}