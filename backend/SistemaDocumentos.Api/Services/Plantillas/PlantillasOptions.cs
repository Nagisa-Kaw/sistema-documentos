namespace SistemaDocumentos.Api.Services.Plantillas;

public sealed class PlantillasOptions
{
    public const string SectionName = "Plantillas";
    public string StoragePath { get; set; } = "App_Data/recursos";
    public int MaxDesignBytes { get; set; } = 15 * 1024 * 1024;
    public bool AllowIntegrationUserFallback { get; set; }
    public string IntegrationUserId { get; set; } = Data.Configurations.PlantillasSeed.IntegrationUserId;
}
