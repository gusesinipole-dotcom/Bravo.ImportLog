namespace Bravo.ImportLog.Models;

/// <summary>
/// Справочные подписи к кодам 54-ФЗ (согласованы с DataBase/002_seed_dictionaries.sql).
/// </summary>
public static class ReceiptDictionaries
{
    public static string GetTaxSystemName(int? code) => code switch
    {
        1 => "ОСН",
        2 => "УСН доход",
        4 => "УСН доход-расход",
        8 => "ЕНВД",
        16 => "ЕСХН",
        32 => "ПСН",
        null => "Не указана",
        _ => $"Код {code}"
    };

    public static string GetOperationTypeName(int operationType) => operationType switch
    {
        1 => "Приход",
        2 => "Возврат прихода",
        3 => "Расход",
        4 => "Возврат расхода",
        _ => $"Код {operationType}"
    };
}
