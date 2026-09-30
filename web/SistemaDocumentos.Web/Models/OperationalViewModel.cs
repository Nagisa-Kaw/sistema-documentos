namespace SistemaDocumentos.Web.Models;

public sealed class OperationalViewModel
{
    public string Environment { get; set; } = "No disponible";
    public string Version { get; set; } = "No disponible";
    public bool DatabaseAvailable { get; set; }
    public bool StorageAvailable { get; set; }
    public bool? PendingMigrations { get; set; }
    public string PublicBaseUrl { get; set; } = "No disponible";
    public bool DataProtectionExplicit { get; set; }
    public bool KeyRingAvailable { get; set; }
    public int MaxPdfBytes { get; set; }
    public int MaxDesignBytes { get; set; }
    public int MaxExcelBytes { get; set; }
    public int MaxExcelRows { get; set; }
    public int MaxImageBytes { get; set; }
}
