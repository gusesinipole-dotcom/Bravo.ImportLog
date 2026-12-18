using System.Windows.Controls;
using Bravo.ImportLog.ViewModels;

namespace Bravo.ImportLog.Views;

/// <summary>Экран просмотра импортированных чеков и исходных реквизитов (п.6).</summary>
public partial class ReceiptsControl : UserControl
{
    private ReceiptsViewModel? _viewModel;

    public ReceiptsControl()
    {
        InitializeComponent();
    }

    public ReceiptsControl(ReceiptsViewModel viewModel) : this()
    {
        ViewModel = viewModel;
    }

    /// <summary>Установка ViewModel из главного окна общего проекта.</summary>
    public ReceiptsViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            _viewModel = value;
            DataContext = value;
        }
    }
}
