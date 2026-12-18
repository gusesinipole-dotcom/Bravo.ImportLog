using System.Windows;
using Bravo.ImportLog.Demo;
using Bravo.ImportLog.Services;
using Bravo.ImportLog.Storage;
using Bravo.ImportLog.ViewModels;

namespace Bravo.ImportLog;

/// <summary>
/// Демонстрационное главное окно. В общем проекте отдельные экраны подключаются как UserControl:
/// ImportLogControl (п.4), ImportReportControl (п.5), ReceiptsControl (п.6).
/// </summary>
public partial class MainWindow : Window
{
    private readonly InMemoryImportLogStorage _logStorage = new();
    private readonly InMemoryReceiptRepository _receiptRepository = new();
    private readonly DemoImportSimulator _simulator;
    private readonly ImportReportViewModel _reportViewModel;
    private readonly ReceiptsViewModel _receiptsViewModel;

    private bool _initialized;
    private bool _isSimulating;

    public ImportLogService ImportLogService { get; }

    public MainWindow()
    {
        InitializeComponent();

        ImportLogService = new ImportLogService(_logStorage);
        var reportService = new ImportReportService(_logStorage);

        _simulator = new DemoImportSimulator(ImportLogService, _logStorage, _receiptRepository);
        _reportViewModel = new ImportReportViewModel(reportService);
        _receiptsViewModel = new ReceiptsViewModel(_receiptRepository, _logStorage);

        LogControl.DataContext = ImportLogService;
        ReportControl.ViewModel = _reportViewModel;
        ReceiptsControl.ViewModel = _receiptsViewModel;

        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_initialized) return;
        _initialized = true;

        SetBusy(true);
        try
        {
            // Наполняем демо-данными, чтобы все три вкладки сразу были содержательными.
            await _simulator.SeedAsync();
            await RefreshReportAndReceiptsAsync();
        }
        catch (Exception ex)
        {
            ShowError("Не удалось подготовить демонстрационные данные", ex);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnSimulateXlsx(object sender, RoutedEventArgs e)
        => await RunSimulationAsync("XLSX");

    private async void OnSimulateXml(object sender, RoutedEventArgs e)
        => await RunSimulationAsync("XML");

    private async Task RunSimulationAsync(string format)
    {
        if (_isSimulating) return;

        SetBusy(true);
        try
        {
            await _simulator.RunSimulationAsync(format);

            // После импорта обновляем отчёт (п.5) и список чеков (п.6).
            await RefreshReportAndReceiptsAsync();
        }
        catch (Exception ex)
        {
            ShowError($"Не удалось выполнить демонстрационный импорт {format}", ex);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task RefreshReportAndReceiptsAsync()
    {
        // Выбираем импорт, который только что завершился (или последний демо-импорт при старте).
        Guid? activeSourceId = ImportLogService.CurrentSource?.Id;
        await _reportViewModel.RefreshAsync(activeSourceId);
        await _receiptsViewModel.RefreshAsync(activeSourceId);
    }

    private void SetBusy(bool isBusy)
    {
        _isSimulating = isBusy;
        SimulateXlsxButton.IsEnabled = !isBusy;
        SimulateXmlButton.IsEnabled = !isBusy;
    }

    private void ShowError(string title, Exception ex)
    {
        MessageBox.Show(this, $"{title}: {ex.Message}", "Bravo — импорт чеков",
            MessageBoxButton.OK, MessageBoxImage.Error);
    }
}
