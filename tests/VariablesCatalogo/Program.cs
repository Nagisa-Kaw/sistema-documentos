using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Controllers;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Plantillas;

var checks = 0;
void Check(bool condition) { if (!condition) throw new Exception("Falló el contrato administrativo de variables."); checks++; }
bool Valid(string key, string type, string? description = null)
{
    var request = new CrearVariableCatalogoRequest { Clave = key, Tipo = type, Descripcion = description };
    return Validator.TryValidateObject(request, new ValidationContext(request), [], true);
}
foreach (var type in new[] { "TEXTO", "NUMERO", "FECHA", "BOOLEANO" }) Check(Valid("PERIODO_INICIO", type));
foreach (var key in new[] { "", "{{NOMBRE}}", "CON ESPACIOS", "minúscula", "1NUMERO", new string('A', 81) }) Check(!Valid(key, "TEXTO"));
foreach (var type in new[] { "", "QR", "FIRMA", "IMAGEN", "texto", "0", "DESCONOCIDO" }) Check(!Valid("MATRICULA", type));
Check(!Valid("MATRICULA", "TEXTO", new string('A', 501)));
Check(Valid("NSS", "TEXTO", "Identificador; no se convierte a número."));
var method = typeof(PlantillasCatalogosController).GetMethod("CreateVariable")!;
Check(method.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().Single().Policy == DocumentAuthorization.AdminOnly);
Check(method.GetCustomAttributes(typeof(AllowAnonymousAttribute), true).Length == 0);
Check(method.GetCustomAttributes(typeof(HttpPostAttribute), true).Cast<HttpPostAttribute>().Single().Template == "variables");
Check(Convert.ToInt64(method.GetCustomAttributesData().Single(x => x.AttributeType == typeof(RequestSizeLimitAttribute)).ConstructorArguments[0].Value) == 4096);
// Estas denegaciones deben ocurrir antes de abrir BD, incluso fuera del model binder MVC.
var service = new CatalogosService(null!, null!, null!);
foreach (var key in new[] { "FOLIO", "NUMERO_DOCUMENTO", "QR", "INSTITUCION", "SIGLAS_INSTITUCION", "TIPO_DOCUMENTO" })
{
    try { await service.CreateVariableAsync(new() { Clave = key, Tipo = "TEXTO" }, CancellationToken.None); Check(false); }
    catch (PlantillasApiException e) { Check(e.StatusCode == 400); }
}
try { await service.CreateVariableAsync(new() { Clave = "MATRICULA", Tipo = "FIRMA" }, CancellationToken.None); Check(false); }
catch (PlantillasApiException e) { Check(e.StatusCode == 400); }
Console.WriteLine($"Contrato y autorización declarativa: {checks} comprobaciones correctas. No conecta a ninguna base.");
