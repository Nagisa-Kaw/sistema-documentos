using Microsoft.AspNetCore.Identity;

namespace SistemaDocumentos.Api.Models;

public class ApplicationUser : IdentityUser
{
    public bool Activo { get; set; } = true;
    public long? InstitucionId { get; set; }
    public bool AccesoGlobalInstitucional { get; set; }
    public bool DebeCambiarPassword { get; set; }
    public DateTime? CreadoEnUtc { get; set; }
    public DateTime? UltimoAccesoUtc { get; set; }
}
