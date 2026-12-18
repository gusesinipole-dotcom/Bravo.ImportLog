using System.Windows.Controls;
using Bravo.ImportLog.ViewModels;

namespace Bravo.ImportLog.Views;

/// <summary>Экран отчёта об импорте (п.5).</summary>
public partial class ImportReportControl : UserControl
{
    private ImportReportViewModel? _viewModel;

    public ImportReportControl()
    {
        InitializeComponent();
    }

    public ImportReportControl(ImportReportViewModel viewModel) : this()
    {
        ViewModel = viewModel;
    }

    /// <summary>Установка ViewModel из главного окна общего проекта.</summary>
    public ImportReportViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            _viewModel = value;
            DataContext = value;
        }
    }
}
