# Встраивание модуля (пункты 4–6) в общий проект

Модуль разделён на две части:

1. **Журнал импорта (п.4)** — `ImportLogService` + `ImportLogControl` + хранилище `IImportLogStorage` (уже было в проекте, расширено).
2. **Отчёт об импорте (п.5) и просмотр чеков (п.6)** — `ImportReportService`, `ImportReportViewModel`, `ReceiptsViewModel` и два `UserControl`: `ImportReportControl`, `ReceiptsControl`.

Новый код не зависит от демо-генератора и in-memory реализаций: экраны работают через интерфейсы `IImportLogReadStorage` и `IReceiptQueryRepository`, которые должна реализовать команда локальной БД (п.1). Парсер XLSX/XML и валидатор (п.2–3) лишь вызывают методы `ImportLogService`.

## 1. Какие файлы копировать в общий проект

**Нужно перенести:**

- `Models/`: `RowProcessingStatus.cs`, `RowProcessingLog.cs`, `ImportSourceLog.cs`, `ImportReport.cs`, `ImportedReceipt.cs`, `ReceiptDictionaries.cs`, `ReceiptFilter.cs`
- `Storage/`: `IImportLogStorage.cs`, `IImportLogReadStorage.cs`, `IReceiptQueryRepository.cs`
- `Services/`: `ImportLogService.cs`, `ImportReportService.cs`
- `ViewModels/`: `ObservableObject.cs`, `RelayCommand.cs`, `AsyncRelayCommand.cs`, `SourceFilterOption.cs`, `ImportReportViewModel.cs`, `ReceiptsViewModel.cs`
- `Views/`: `ImportLogControl.xaml(.cs)`, `ImportReportControl.xaml(.cs)`, `ReceiptsControl.xaml(.cs)`
- `Converters/CountToStarLengthConverter.cs`

**Для демо и тестов (в общем приложении не нужны):**

- `Demo/DemoImportSimulator.cs`
- `Storage/InMemoryImportLogStorage.cs`, `Storage/InMemoryReceiptRepository.cs` (могут остаться для unit-тестов)
- `MainWindow.xaml(.cs)` — демо-хост с тремя вкладками; в общем приложении используется только как пример компоновки
- проект `Bravo.ImportLog.Tests/` целиком

Все зависимости — только BCL и WPF, NuGet-пакеты не добавляются. Управляемые элементы (`UserControl`) имеют конструктор без параметров и свойство `ViewModel` (для отчёта и чеков) либо работают через `DataContext` (журнал импорта).

## 2. Что нужно реализовать командам п.1–3

### Команда локальной БД (п.1)

1. **Хранилище журнала импорта** — один класс (например, `SqlImportLogStorage`), реализующий одновременно:

```csharp
public interface IImportLogStorage
{
    Task SaveSourceAsync(ImportSourceLog source, CancellationToken ct = default);
    Task SaveRowAsync(RowProcessingLog row, CancellationToken ct = default);
    Task SaveRowsAsync(IEnumerable<RowProcessingLog> rows, CancellationToken ct = default);
}

public interface IImportLogReadStorage
{
    Task<IReadOnlyList<ImportSourceLog>> GetSourcesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<RowProcessingLog>> GetRowsAsync(Guid sourceId, CancellationToken ct = default);
}
```

`IImportLogReadStorage` специально вынесен отдельно, чтобы не менять существующий `IImportLogStorage` и не ломать уже написанные реализации. Требования к реализации:

- `SaveRowAsync` и `SaveRowsAsync` должны быть **идемпотентными** (upsert по `RowProcessingLog.Id`): `ImportLogService` сохраняет каждую строку сразу в `LogRowAsync/…Async`, а затем `FlushAsync()` повторно передаёт все строки текущей сессии в `SaveRowsAsync`. Иначе строки задвоятся.
- `SaveSourceAsync` также выполнять upsert по `ImportSourceLog.Id`.
- `GetRowsAsync(sourceId)` возвращает строки только указанного источника.
- Порядок `GetSourcesAsync` не важен — `ImportReportService` сам сортирует по `ImportedAt` (новые сверху).

2. **Репозиторий чеков для просмотра (п.6)** — реализация `IReceiptQueryRepository` поверх `dbo.Receipts` (и журнала импорта, см. п.4 ниже):

```csharp
public interface IReceiptQueryRepository
{
    Task<IReadOnlyList<ImportedReceipt>> GetReceiptsAsync(
        ReceiptFilter? filter = null,
        CancellationToken ct = default);
}
```

Поля `ImportedReceipt` уже соответствуют схеме `dbo.Receipts` из `DataBase/001_create_tables.sql` (суммы — в копейках, `IssuedAt`/`ImportedAt` — `DateTimeOffset`). Дополнительно заполняются поля источника: `SourceId`, `SourceFileName`, `SourceFormat`, `SourceFilePath`, `SourcePackageKey`, `SourceImportedAt`, `SourceRowNumber`, `RawRowPreview`.

`ReceiptsViewModel` получает список источников для выпадающего фильтра через `IImportLogReadStorage.GetSourcesAsync()` и формирует `SourceOptions` из `ImportSourceLog` (`Id`, `FileName`, `Format`, `ImportedAt`). Поэтому репозиторий чеков и хранилище журнала должны быть согласованы: `ImportedReceipt.SourceId` должен совпадать с `ImportSourceLog.Id`, а `SourceFormat` — с `ImportSourceLog.Format` (`XLSX`/`XML`).

#### Как хранить связь чека с источником

В схеме `dbo.Receipts` из `001_create_tables.sql` нет колонок источника. Два варианта:

**Вариант А (без изменения существующих таблиц):** хранить журнал импорта в БД (таблицы `dbo.ImportSources` и `dbo.ImportRows` по модели `ImportSourceLog` / `RowProcessingLog`) и соединять его с чеками по UID из журнала:

```sql
SELECT
    r.Id,
    r.CheckUid            AS ReceiptUid,
    r.FnNumber,
    r.FiscalDocNumber,
    r.FiscalSign,
    r.SellerInn,
    r.IssuedAt,
    r.OperationType,
    r.TaxSystemCode,
    r.TotalAmountKopecks,
    r.TotalVatKopecks,
    r.ImportedAt,
    s.Id                  AS SourceId,
    s.FileName            AS SourceFileName,
    s.Format              AS SourceFormat,
    s.FilePath            AS SourceFilePath,
    s.PackageKey          AS SourcePackageKey,
    s.ImportedAt          AS SourceImportedAt,
    l.RowNumber           AS SourceRowNumber,
    l.RawRowPreview
FROM dbo.Receipts r
LEFT JOIN dbo.ImportRows l    ON l.ReceiptUniqueId = r.CheckUid
LEFT JOIN dbo.ImportSources s ON s.Id = l.SourceId
WHERE (@format IS NULL OR s.Format = @format)
  AND (@sourceId IS NULL OR s.Id = @sourceId)
  AND (@search IS NULL
       OR r.CheckUid LIKE @search
       OR r.FnNumber LIKE @search
       OR CAST(r.FiscalDocNumber AS NVARCHAR(20)) LIKE @search
       OR r.FiscalSign LIKE @search
       OR r.SellerInn LIKE @search
       OR s.FileName LIKE @search)
ORDER BY r.IssuedAt DESC, r.FnNumber, r.FiscalDocNumber;
```

Если дубликаты не попадают в `ImportRows` (они туда попадают со статусом `Skipped`), строка чека соединится с первой успешной строкой. Если один чек встречался в нескольких импортах, `LEFT JOIN` может дать несколько строк на один чек — в этом случае берите строку с максимальным `ProcessedAt` (`ROW_NUMBER() OVER (PARTITION BY r.CheckUid ORDER BY l.ProcessedAt DESC)`).

**Вариант Б (миграция):** добавить в `dbo.Receipts` nullable-колонки источника отдельным скриптом `DataBase/003_add_receipt_source_fields.sql` (существующие скрипты по правилам команды не изменяются):

```sql
ALTER TABLE dbo.Receipts ADD
    SourceId         UNIQUEIDENTIFIER NULL,
    SourceFileName   NVARCHAR(260)    NULL,
    SourceFormat     NVARCHAR(16)     NULL,
    SourceFilePath   NVARCHAR(1000)   NULL,
    SourcePackageKey NVARCHAR(100)    NULL,
    SourceImportedAt DATETIMEOFFSET   NULL,
    SourceRowNumber  INT              NULL,
    RawRowPreview    NVARCHAR(MAX)    NULL;
```

Тогда `ImportLogService.SuccessAsync/WarningAsync` при сохранении чека в БД (или сам импортёр) записывает эти поля, а `IReceiptQueryRepository` читает их напрямую из `dbo.Receipts`. Вариант А предпочтительнее, если журнал импорта всё равно хранится в БД; вариант Б проще, если журнал остаётся в памяти.

Фильтры `ReceiptFilter`:

- `SearchText` — подстрока без учёта регистра (в SQL Server обычно `LIKE N'%' + @search + N'%'` c collation CI); в in-memory реализации ищет по UID, ФН, ФД, ФП, ИНН и имени файла;
- `Format` — `XLSX` или `XML` (сравнение без учёта регистра; пусто/`null` — без фильтра);
- `SourceId` — `ImportSourceLog.Id` или `null`;
- `IssuedFrom` / `IssuedTo` — необязательный диапазон даты чека (в UI пока не задействован, зарезервирован для расширения).

Сортировка результата: `IssuedAt` по убыванию, затем `FnNumber`, `FiscalDocNumber`.

### Команда импорта и валидации (п.2–3)

На каждый файл:

```csharp
await logService.StartFileAsync(filePath, format /* "XLSX" | "XML" */, packageKey, ct);

// для каждой строки файла:
await logService.SuccessAsync(rowNumber, receiptUid, "Чек сохранён в БД", rawRowPreview, ct);       // загружено
await logService.WarningAsync(rowNumber, "Предупреждение: …", receiptUid, rawRowPreview, ct);      // загружено с замечанием
await logService.SkippedAsync(rowNumber, "Дубликат чека", receiptUid, rawRowPreview, ct);          // пропущено (дубликат)
await logService.ErrorAsync(rowNumber, "Причина отклонения", rawRowPreview: rawRowPreview, ct);    // отклонено

await logService.FlushAsync(ct);
```

Важно:

- **Дубликаты** (повторно встретившийся чек) нужно фиксировать через `SkippedAsync`, а не `ErrorAsync`, иначе в отчёте они попадут в «Отклонено», а не в «Пропущено». В `receiptId` можно передать UID уже существующего чека — это удобно для перехода/подсветки.
- Для `Success`/`Warning` в `receiptId` передаётся `CheckUid` сохранённого чека — по нему в отчёте показывается ID и связь с чеком.
- `rowNumber` — номер строки исходного файла (отображается в отчёте и в карточке чека).
- `rawRowPreview` — текстовое представление исходной строки (показывается в отчёте и в блоке «Источник импорта»).
- После окончания файла можно построить отчёт сразу из памяти: `ImportReportService.BuildReport(logService.CurrentSource!, logService.CurrentRows)` — без чтения из хранилища.
- Если файл не выбран/отменён до старта, `StartFileAsync` не вызывается.

## 3. Подключение экранов в главном окне общего проекта

```csharp
// Хранилище журнала обычно реализует оба интерфейса.
var logStorage = new SqlImportLogStorage(connectionString);
var receiptRepository = new SqlReceiptQueryRepository(connectionString);

// П.4 — журнал импорта.
var importLogService = new ImportLogService(logStorage);
ImportLogControl.DataContext = importLogService;   // x:Name="ImportLogControl" в XAML

// П.5 — отчёт об импорте.
var reportService = new ImportReportService(logStorage);
var reportViewModel = new ImportReportViewModel(reportService);
ImportReportControl.ViewModel = reportViewModel;

// П.6 — импортированные чеки.
var receiptsViewModel = new ReceiptsViewModel(receiptRepository, logStorage);
ReceiptsControl.ViewModel = receiptsViewModel;
```

В XAML достаточно добавить пространство имён `xmlns:views="clr-namespace:Bravo.ImportLog.Views"` и разместить контролы:

```xml
<views:ImportLogControl x:Name="ImportLogControl"/>
<views:ImportReportControl x:Name="ImportReportControl"/>
<views:ReceiptsControl x:Name="ReceiptsControl"/>
```

Обновление после завершения импорта:

```csharp
Guid? sourceId = importLogService.CurrentSource?.Id;
await reportViewModel.RefreshAsync(sourceId);    // выберет только что завершённый импорт
await receiptsViewModel.RefreshAsync(sourceId);  // покажет чеки из него и выберет первый
```

Без параметра `RefreshAsync()` сохраняет ранее выбранный импорт/чек; кнопки «Обновить» внутри экранов вызывают именно такой вариант.

## 4. Поведение и контракты, которые нельзя менять при слиянии

- `RowProcessingStatus`: `Success = 0`, `Warning = 1`, `Error = 2`, **`Skipped = 3`** (добавлено; существующие числовые значения не менялись).
- `ImportReport`: `LoadedCount = Success + Warning`, `SkippedCount = Skipped`, `RejectedCount = Error`, `TotalCount = Loaded + Skipped + Rejected`.
- `ImportLogService.FlushAsync()` не очищает `CurrentRows` и `CurrentSource`; новую сессию начинает только `StartFileAsync()`.
- `InMemoryImportLogStorage` (для тестов) — эталон семантики: upsert по `Id`, потоко-безопасность, `GetSourcesAsync` возвращает копию списка.
- UI-поток: `ObservableCollection` в ViewModel обновляются на UI-потоке (используется захват `SynchronizationContext` при `await` в обработчиках команд), `ConfigureAwait(false)` в сервисах допустим.
- В `ImportReportControl` для диаграммы используется `CountToStarLengthConverter` — при переносе не забудьте `Converters/CountToStarLengthConverter.cs`.

## 5. Чек-лист приёмки п.5–6

- [ ] После импорта XLSX/XML в журнале появляется источник и строки со статусами `Success` / `Warning` / `Skipped` / `Error`.
- [ ] В «Отчёте об импорте» для этого импорта: «Всего» = сумме трёх показателей, «Загружено» включает предупреждения, дубликаты попадают в «Пропущено», ошибки — в «Отклонено».
- [ ] Фильтры отчёта показывают корректные подмножества строк, выбор строки открывает подробности и исходную строку файла.
- [ ] В «Импортированных чеках» отображаются только реально сохранённые чеки (без пропущенных дубликатов и отклонённых строк), у каждого заполнены реквизиты и сведения источника.
- [ ] Поиск (ФН/ФД/ФП/ИНН/UID/файл), фильтры по формату и источнику, «Сбросить» работают; при отсутствии результатов показывается пустое состояние.
