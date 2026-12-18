using Bravo.ImportLog.Demo;
using Bravo.ImportLog.Models;
using Bravo.ImportLog.Services;
using Bravo.ImportLog.Storage;
using Bravo.ImportLog.ViewModels;

namespace Bravo.ImportLog.Tests;

public class ViewModelsTests
{
    [Fact]
    public async Task ImportReportViewModel_Refresh_Filter_AndPreferredSelection()
    {
        var storage = new InMemoryImportLogStorage();
        var receipts = new InMemoryReceiptRepository();
        var logService = new ImportLogService(storage);
        var simulator = new DemoImportSimulator(logService, storage, receipts);
        await simulator.SeedAsync();

        IReadOnlyList<ImportSourceLog> sources = await storage.GetSourcesAsync();
        ImportSourceLog xmlSource = sources.Single(s => s.Format == "XML");
        ImportSourceLog xlsxSource = sources.Single(s => s.Format == "XLSX");

        var vm = new ImportReportViewModel(new ImportReportService(storage));

        await vm.RefreshAsync();
        Assert.True(vm.HasReport);
        Assert.Equal(xmlSource.Id, vm.SelectedReport!.Source.Id); // по умолчанию самый свежий
        Assert.Equal(20, vm.FilteredRows.Count);
        Assert.Contains("20", vm.FilteredCountText);

        // Предпочтительный выбор (например, после нового импорта).
        await vm.RefreshAsync(preferredSourceId: xlsxSource.Id);
        Assert.Equal(xlsxSource.Id, vm.SelectedReport!.Source.Id);
        Assert.Equal(10, vm.FilteredRows.Count);

        // Фильтр «Пропущенные».
        vm.FilterCommand.Execute(ImportReportViewModel.SkippedFilter);
        Assert.Equal(ImportReportViewModel.SkippedFilter, vm.ActiveFilter);
        Assert.Single(vm.FilteredRows);
        Assert.All(vm.FilteredRows, r => Assert.Equal(RowProcessingStatus.Skipped, r.Status));
        Assert.Equal(vm.FilteredRows[0], vm.SelectedRow);
        Assert.Equal("Показано строк: 1 из 10", vm.FilteredCountText);

        // Фильтр «Отклонённые».
        vm.FilterCommand.Execute(ImportReportViewModel.RejectedFilter);
        Assert.Single(vm.FilteredRows);
        Assert.All(vm.FilteredRows, r => Assert.Equal(RowProcessingStatus.Error, r.Status));

        // Фильтр «Загруженные» включает Success + Warning.
        vm.FilterCommand.Execute(ImportReportViewModel.LoadedFilter);
        Assert.Equal(8, vm.FilteredRows.Count);
        Assert.Contains(vm.FilteredRows, r => r.Status == RowProcessingStatus.Warning);

        // Обычное обновление сохраняет выбранный импорт.
        await vm.RefreshAsync();
        Assert.Equal(xlsxSource.Id, vm.SelectedReport!.Source.Id);
        Assert.Equal(ImportReportViewModel.AllFilter, vm.ActiveFilter);
        Assert.Equal(10, vm.FilteredRows.Count);
    }

    [Fact]
    public async Task ReceiptsViewModel_Loads_Filters_AndSummarizes()
    {
        var storage = new InMemoryImportLogStorage();
        var receipts = new InMemoryReceiptRepository();
        var logService = new ImportLogService(storage);
        var simulator = new DemoImportSimulator(logService, storage, receipts);
        await simulator.SeedAsync();

        var vm = new ReceiptsViewModel(receipts, storage);

        await vm.RefreshAsync();

        Assert.Equal(24, vm.Receipts.Count);
        Assert.Equal(3, vm.SourceOptions.Count); // «Все источники» + 2 импорта
        Assert.True(vm.HasReceipts);
        Assert.False(vm.ShowEmptyState);
        Assert.NotNull(vm.SelectedReceipt);
        Assert.True(vm.HasSelectedReceipt);
        Assert.StartsWith("Найдено чеков: 24", vm.SummaryText);

        // Поиск по ФД.
        long fd = vm.Receipts[0].FiscalDocNumber;
        vm.SearchText = fd.ToString();
        await vm.RefreshAsync();
        Assert.Single(vm.Receipts);
        Assert.Equal(fd, vm.Receipts[0].FiscalDocNumber);
        Assert.Equal(vm.Receipts[0], vm.SelectedReceipt);

        // Сброс + фильтр по формату (XML = 16 загруженных чеков).
        vm.SearchText = string.Empty;
        vm.SelectedFormat = "XML";
        await vm.RefreshAsync();
        Assert.Equal(16, vm.Receipts.Count);
        Assert.All(vm.Receipts, r => Assert.Equal("XML", r.SourceFormat));

        // Фильтр по конкретному источнику (XLSX).
        SourceFilterOption xlsxOption = vm.SourceOptions.Single(o => o.Display.Contains("receipts_2024_12.xlsx"));
        vm.SelectedFormat = ReceiptsViewModel.AllFormatsLabel;
        vm.SelectedSource = xlsxOption;
        await vm.RefreshAsync();
        Assert.Equal(8, vm.Receipts.Count);
        Assert.All(vm.Receipts, r => Assert.Equal(xlsxOption.SourceId, r.SourceId));

        // Поиск без совпадений.
        vm.SearchText = "несуществующий-чек";
        await vm.RefreshAsync();
        Assert.Empty(vm.Receipts);
        Assert.False(vm.HasReceipts);
        Assert.True(vm.ShowEmptyState);
        Assert.Null(vm.SelectedReceipt);
        Assert.False(vm.HasSelectedReceipt);
        Assert.Equal("Найдено чеков: 0", vm.SummaryText);
    }
}
