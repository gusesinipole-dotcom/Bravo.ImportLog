using System.Windows;
using Bravo.ImportLog.Services;

namespace Bravo.ImportLog;

public partial class MainWindow : Window
{
    public ImportLogService ImportLogService { get; } = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
    }

    private async void OnSimulateXlsx(object sender, RoutedEventArgs e)
        => await RunSimulation("receipts_2025_01.xlsx", "XLSX", "PKG-001");

    private async void OnSimulateXml(object sender, RoutedEventArgs e)
        => await RunSimulation("receipts_2025_01.xml", "XML", "PKG-002");

    private async void OnClear(object sender, RoutedEventArgs e)
    {
        await ImportLogService.StartFileAsync("—", "—");
    }

    private async Task RunSimulation(string fileName, string format, string packageKey)
    {
        await ImportLogService.StartFileAsync(
            filePath: $@"C:\Import\{fileName}",
            format: format,
            packageKey: packageKey);

        var rnd = new Random();

        for (int i = 1; i <= 20; i++)
        {
            await Task.Delay(100);

            int dice = rnd.Next(100);

            if (dice < 70)
            {
                await ImportLogService.SuccessAsync(
                    row: i + 1,
                    receiptId: $"FN-{100000 + i}",
                    message: "Чек успешно сохранён");
            }
            else if (dice < 88)
            {
                await ImportLogService.WarningAsync(
                    row: i + 1,
                    message: "Отсутствует СНО, применено значение по умолчанию",
                    receiptId: $"FN-{100000 + i}");
            }
            else
            {
                await ImportLogService.ErrorAsync(
                    row: i + 1,
                    message: "Ошибка парсинга: пустая сумма чека",
                    receiptId: null);
            }
        }

        await ImportLogService.FlushAsync();
    }
}