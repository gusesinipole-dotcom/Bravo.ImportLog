using System.Collections.ObjectModel;
using System.Globalization;
using Bravo.ImportLog.Models;
using Bravo.ImportLog.Storage;

namespace Bravo.ImportLog.ViewModels;

/// <summary>ViewModel экрана «Импортированные чеки» (п.6).</summary>
public sealed class ReceiptsViewModel : ObservableObject
{
    public const string AllFormatsLabel = "Все форматы";

    private static readonly CultureInfo RuCulture = CultureInfo.GetCultureInfo("ru-RU");

    private readonly IReceiptQueryRepository _receiptRepository;
    private readonly IImportLogReadStorage _logReadStorage;

    private CancellationTokenSource? _loadCts;
    private string _searchText = string.Empty;
    private string _selectedFormat = AllFormatsLabel;
    private SourceFilterOption _selectedSource = SourceFilterOption.All;
    private ImportedReceipt? _selectedReceipt;
    private bool _isLoading;
    private string? _errorMessage;
    private bool _suppressReload;

    public ReceiptsViewModel(
        IReceiptQueryRepository receiptRepository,
        IImportLogReadStorage logReadStorage)
    {
        _receiptRepository = receiptRepository ?? throw new ArgumentNullException(nameof(receiptRepository));
        _logReadStorage = logReadStorage ?? throw new ArgumentNullException(nameof(logReadStorage));

        RefreshCommand = new AsyncRelayCommand(() => RefreshAsync());
        SearchCommand = new AsyncRelayCommand(() => LoadReceiptsAsync());
        ResetCommand = new AsyncRelayCommand(ResetAsync);
    }

    public ObservableCollection<ImportedReceipt> Receipts { get; } = new();

    public ObservableCollection<string> FormatOptions { get; } = new()
    {
        AllFormatsLabel,
        "XLSX",
        "XML"
    };

    public ObservableCollection<SourceFilterOption> SourceOptions { get; } = new()
    {
        SourceFilterOption.All
    };

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand SearchCommand { get; }

    public AsyncRelayCommand ResetCommand { get; }

    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value ?? string.Empty);
    }

    public string SelectedFormat
    {
        get => _selectedFormat;
        set
        {
            string normalized = string.IsNullOrWhiteSpace(value) ? AllFormatsLabel : value;
            if (!SetProperty(ref _selectedFormat, normalized) || _suppressReload) return;
            _ = LoadReceiptsAsync();
        }
    }

    public SourceFilterOption SelectedSource
    {
        get => _selectedSource;
        set
        {
            SourceFilterOption normalized = value ?? SourceFilterOption.All;
            if (!SetProperty(ref _selectedSource, normalized) || _suppressReload) return;
            _ = LoadReceiptsAsync();
        }
    }

    public ImportedReceipt? SelectedReceipt
    {
        get => _selectedReceipt;
        set
        {
            if (SetProperty(ref _selectedReceipt, value))
                OnPropertyChanged(nameof(HasSelectedReceipt));
        }
    }

    public bool HasSelectedReceipt => SelectedReceipt is not null;

    public bool HasReceipts => Receipts.Count > 0;

    public bool ShowEmptyState => !IsLoading && !HasError && Receipts.Count == 0;

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
                OnPropertyChanged(nameof(ShowEmptyState));
        }
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (!SetProperty(ref _errorMessage, value)) return;
            OnPropertyChanged(nameof(HasError));
            OnPropertyChanged(nameof(ShowEmptyState));
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public string SummaryText
    {
        get
        {
            if (Receipts.Count == 0)
                return "Найдено чеков: 0";

            decimal total = Receipts.Sum(r => r.TotalAmount);
            return $"Найдено чеков: {Receipts.Count} · Сумма: {total.ToString("N2", RuCulture)} ₽";
        }
    }

    /// <summary>
    /// Полное обновление: список источников для фильтра + список чеков.
    /// preferredSourceId — источник, чек из которого нужно выбрать (например, только что импортированный).
    /// </summary>
    public Task RefreshAsync(Guid? preferredSourceId = null)
        => LoadCoreAsync(reloadSources: true, preferredSourceId: preferredSourceId);

    private Task LoadReceiptsAsync(Guid? preferredSourceId = null)
        => LoadCoreAsync(reloadSources: false, preferredSourceId: preferredSourceId);

    private async Task ResetAsync()
    {
        _suppressReload = true;
        try
        {
            SearchText = string.Empty;
            SelectedFormat = AllFormatsLabel;
            SelectedSource = SourceFilterOption.All;
        }
        finally
        {
            _suppressReload = false;
        }

        await RefreshAsync();
    }

    private async Task LoadCoreAsync(bool reloadSources, Guid? preferredSourceId = null)
    {
        _loadCts?.Cancel();
        var cts = new CancellationTokenSource();
        _loadCts = cts;

        IsLoading = true;
        ErrorMessage = null;

        try
        {
            if (reloadSources)
                await ReloadSourceOptionsAsync(cts.Token);

            IReadOnlyList<ImportedReceipt> items =
                await _receiptRepository.GetReceiptsAsync(BuildFilter(), cts.Token);

            if (cts.IsCancellationRequested) return;

            string? previousUid = SelectedReceipt?.ReceiptUid;

            Receipts.Clear();
            foreach (ImportedReceipt item in items)
                Receipts.Add(item);

            SelectedReceipt =
                (preferredSourceId is Guid sourceId ? Receipts.FirstOrDefault(r => r.SourceId == sourceId) : null)
                ?? Receipts.FirstOrDefault(r => string.Equals(r.ReceiptUid, previousUid, StringComparison.OrdinalIgnoreCase))
                ?? Receipts.FirstOrDefault();

            NotifyListChanged();
        }
        catch (OperationCanceledException)
        {
            // Более свежий запрос отменил текущий — его результат уже не нужен.
        }
        catch (Exception ex)
        {
            if (cts.IsCancellationRequested) return;

            Receipts.Clear();
            SelectedReceipt = null;
            ErrorMessage = $"Не удалось загрузить список чеков: {ex.Message}";
            NotifyListChanged();
        }
        finally
        {
            if (ReferenceEquals(_loadCts, cts))
            {
                _loadCts = null;
                IsLoading = false;
            }

            cts.Dispose();
        }
    }

    private async Task ReloadSourceOptionsAsync(CancellationToken ct)
    {
        IReadOnlyList<ImportSourceLog> sources = await _logReadStorage.GetSourcesAsync(ct);
        if (ct.IsCancellationRequested) return;

        Guid? previouslySelectedId = SelectedSource?.SourceId;

        _suppressReload = true;
        try
        {
            SourceOptions.Clear();
            SourceOptions.Add(SourceFilterOption.All);

            foreach (ImportSourceLog source in sources.OrderByDescending(s => s.ImportedAt))
            {
                string display = $"{source.FileName} · {source.Format} · {source.ImportedAt:dd.MM.yyyy HH:mm}";
                SourceOptions.Add(new SourceFilterOption(source.Id, display));
            }

            SourceFilterOption selection =
                SourceOptions.FirstOrDefault(o => o.SourceId == previouslySelectedId)
                ?? SourceFilterOption.All;

            _selectedSource = selection;
            OnPropertyChanged(nameof(SelectedSource));
        }
        finally
        {
            _suppressReload = false;
        }
    }

    private ReceiptFilter BuildFilter() => new()
    {
        SearchText = SearchText,
        Format = SelectedFormat == AllFormatsLabel ? null : SelectedFormat,
        SourceId = SelectedSource?.SourceId
    };

    private void NotifyListChanged()
    {
        OnPropertyChanged(nameof(HasReceipts));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(SummaryText));
    }
}
