using System.Collections.ObjectModel;
using Bravo.ImportLog.Models;
using Bravo.ImportLog.Services;

namespace Bravo.ImportLog.ViewModels;

/// <summary>ViewModel экрана «Отчёт об импорте» (п.5).</summary>
public sealed class ImportReportViewModel : ObservableObject
{
    public const string AllFilter = "All";
    public const string LoadedFilter = "Loaded";
    public const string SkippedFilter = "Skipped";
    public const string RejectedFilter = "Rejected";

    private readonly ImportReportService _reportService;

    private ImportReport? _selectedReport;
    private RowProcessingLog? _selectedRow;
    private string _activeFilter = AllFilter;
    private bool _isLoading;
    private string? _errorMessage;

    public ImportReportViewModel(ImportReportService reportService)
    {
        _reportService = reportService ?? throw new ArgumentNullException(nameof(reportService));
        RefreshCommand = new AsyncRelayCommand(() => RefreshAsync());
        FilterCommand = new RelayCommand(ApplyFilterFromCommand);
    }

    public ObservableCollection<ImportReport> Reports { get; } = new();

    public ObservableCollection<RowProcessingLog> FilteredRows { get; } = new();

    public AsyncRelayCommand RefreshCommand { get; }

    public RelayCommand FilterCommand { get; }

    public ImportReport? SelectedReport
    {
        get => _selectedReport;
        set
        {
            if (!SetProperty(ref _selectedReport, value)) return;

            _activeFilter = AllFilter;
            OnPropertyChanged(nameof(ActiveFilter));
            OnPropertyChanged(nameof(HasReport));
            OnPropertyChanged(nameof(HasNoReport));
            ApplyFilter();
        }
    }

    public bool HasReport => SelectedReport is not null;

    public bool HasNoReport => SelectedReport is null;

    public RowProcessingLog? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (SetProperty(ref _selectedRow, value))
                OnPropertyChanged(nameof(HasSelectedRow));
        }
    }

    public bool HasSelectedRow => SelectedRow is not null;

    public string ActiveFilter
    {
        get => _activeFilter;
        private set => SetProperty(ref _activeFilter, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
                OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public string FilteredCountText =>
        SelectedReport is null
            ? string.Empty
            : $"Показано строк: {FilteredRows.Count} из {SelectedReport.TotalCount}";

    /// <summary>
    /// Загружает отчёты из журнала импорта.
    /// preferredSourceId — какой импорт выбрать (например, только что завершённый);
    /// при обычном обновлении сохраняется ранее выбранный импорт.
    /// </summary>
    public async Task RefreshAsync(Guid? preferredSourceId = null)
    {
        Guid? previousSourceId = SelectedReport?.Source.Id;
        IsLoading = true;
        ErrorMessage = null;

        try
        {
            IReadOnlyList<ImportReport> reports = await _reportService.GetReportsAsync();

            Reports.Clear();
            foreach (ImportReport report in reports)
                Reports.Add(report);

            ImportReport? selection =
                reports.FirstOrDefault(r => r.Source.Id == preferredSourceId)
                ?? reports.FirstOrDefault(r => r.Source.Id == previousSourceId)
                ?? reports.FirstOrDefault();

            _selectedReport = selection;
            _activeFilter = AllFilter;
            _selectedRow = null;

            OnPropertyChanged(nameof(SelectedReport));
            OnPropertyChanged(nameof(ActiveFilter));
            OnPropertyChanged(nameof(HasReport));
            OnPropertyChanged(nameof(HasNoReport));
            OnPropertyChanged(nameof(HasSelectedRow));

            ApplyFilter();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Не удалось загрузить отчёт об импорте: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplyFilterFromCommand(object? parameter)
    {
        if (parameter is not string filter) return;

        ActiveFilter = filter;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        FilteredRows.Clear();

        if (SelectedReport is not null)
        {
            IEnumerable<RowProcessingLog> rows = SelectedReport.Rows;

            rows = ActiveFilter switch
            {
                LoadedFilter => rows.Where(r => r.Status is RowProcessingStatus.Success or RowProcessingStatus.Warning),
                SkippedFilter => rows.Where(r => r.Status == RowProcessingStatus.Skipped),
                RejectedFilter => rows.Where(r => r.Status == RowProcessingStatus.Error),
                _ => rows
            };

            foreach (RowProcessingLog row in rows)
                FilteredRows.Add(row);
        }

        SelectedRow = FilteredRows.FirstOrDefault();
        OnPropertyChanged(nameof(FilteredCountText));
    }
}
