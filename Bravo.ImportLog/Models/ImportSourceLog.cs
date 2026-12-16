namespace Bravo.ImportLog.Models;

/// <summary>
/// Источник импорта: файл XLSX/XML или пакет.
/// </summary>
public class ImportSourceLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FileName { get; set; } = string.Empty;
    public string? FilePath { get; set; }
    public string Format { get; set; } = string.Empty;
    public DateTime ImportedAt { get; set; } = DateTime.Now;
    public string? PackageKey { get; set; }
}