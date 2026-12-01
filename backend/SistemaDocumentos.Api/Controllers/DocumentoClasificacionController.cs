using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Controllers;

public sealed record ClasificarDocumentoRequest(long InstitucionId, [Required, StringLength(500,MinimumLength=10)] string Motivo, bool Confirmado);

[ApiController,Route("api/documentos/{id:long}/clasificacion"),Authorize(Policy=DocumentAuthorization.AdminOnly)]
[ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public sealed class DocumentoClasificacionController(ApplicationDbContext db):ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Classify(long id,ClasificarDocumentoRequest request,CancellationToken ct)
    {
        if(!request.Confirmado)throw PlantillasApiException.BadRequest("Confirma la clasificación explícita del documento histórico.");
        await using var transaction=await db.Database.BeginTransactionAsync(ct);
        var document=(await db.Documentos.FromSqlInterpolated(db.SelectSql($"SELECT * FROM `Documento` WHERE `Id`={id} FOR UPDATE")).ToListAsync(ct)).SingleOrDefault()
            ?? throw PlantillasApiException.NotFound("El documento no existe.");
        if(document.InstitucionId is { } previous && previous!=request.InstitucionId)
            throw PlantillasApiException.Conflict("El documento ya está clasificado; esta operación no cambia su institución.");
        var bound=await db.PublicacionesPlantilla.Where(x=>x.Id==document.PublicacionPlantillaId).Select(x=>x.PlantillaVersion.InstitucionVersion.InstitucionId).SingleAsync(ct);
        if(bound!=request.InstitucionId)throw PlantillasApiException.Conflict("La institución elegida no coincide con el vínculo histórico de la publicación. Requiere revisión, sin reclasificación automática.");
        if(document.InstitucionId==null){
            document.InstitucionId=request.InstitucionId;
            db.Bitacoras.Add(new Bitacora{UsuarioId=User.FindFirstValue(ClaimTypes.NameIdentifier),Entidad="Documento",EntidadId=id.ToString(),Accion="DocumentoHistoricoClasificado",CreadoEn=DateTime.UtcNow,Detalle=$"Institución {request.InstitucionId}. Motivo: {request.Motivo.Trim()}"});
            await db.SaveChangesAsync(ct);
        }
        await transaction.CommitAsync(ct);return NoContent();
    }
}
