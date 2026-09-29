using Microsoft.AspNetCore.Identity;

namespace SistemaDocumentos.Api.Models;

public class ApplicationUser : IdentityUser
{
    public bool Activo { get; set; } = true;
    public bool DebeCambiarPassword { get; set; }
    public DateTime? CreadoEnUtc { get; set; }
    public DateTime? UltimoAccesoUtc { get; set; }
}
