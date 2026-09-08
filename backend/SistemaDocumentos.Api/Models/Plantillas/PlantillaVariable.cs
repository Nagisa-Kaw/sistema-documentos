namespace SistemaDocumentos.Api.Models.Plantillas;

public sealed class PlantillaVariable
{
    public long PlantillaVersionId { get; set; }
    public long VariableId { get; set; }
    public bool Obligatoria { get; set; }
    public string? ValorPredeterminado { get; set; }

    public PlantillaVersion PlantillaVersion { get; set; } = null!;
    public Variable Variable { get; set; } = null!;
}
