using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MySqlConnector;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Models.Firmantes;

// QA aislado y migraciones locales. Nunca imprime secretos ni tokens.
var repo = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));
var config = new ConfigurationBuilder().AddUserSecrets<ApplicationDbContext>().Build();
var builder = new MySqlConnectionStringBuilder(config.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Falta conexión en User Secrets"));
var main = args.Contains("--main-migrate");
if (!main) builder.Database = "sistema_documentos_lotes_qa_20260929";
var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseMySql(builder.ConnectionString, new MySqlServerVersion(new Version(8, 0, 0))).Options;
await using var db = new ApplicationDbContext(options);
await db.Database.MigrateAsync();
if (main) { Console.WriteLine("Migraciones locales aplicadas, sin seed QA en la base principal."); return; }
var output = Path.GetFullPath(args[0]);
if (output.StartsWith(repo, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("QA fuera del repo");
Directory.CreateDirectory(output);
if (await db.PublicacionesPlantilla.AnyAsync())
{
    var fixture = await db.Recursos.SingleAsync(x => x.NombreOriginal == "firma-qa.png");
    if (fixture.Uri.EndsWith("firma-qa.png"))
    {
        var newUri = "firmas/" + Guid.NewGuid().ToString("N") + ".png";
        File.Copy(Path.Combine(output, "storage", fixture.Uri), Path.Combine(output, "storage", newUri), false); fixture.Uri = newUri;
        await db.SaveChangesAsync();
    }
    Console.WriteLine("QA existente conservado, referencias privadas verificadas."); return;
}
var now = DateTime.UtcNow;
var roles = new Dictionary<string, string> { ["Admin"] = "Administrador", ["Emisor"] = "Emisor", ["Disenador"] = "Diseñador", ["Consulta"] = "Consulta" };
foreach (var pair in roles)
{
    if (await db.Roles.AnyAsync(x => x.Name == pair.Value)) continue;
    var role = new IdentityRole(pair.Value) { Id = Guid.NewGuid().ToString(), NormalizedName = pair.Value.ToUpperInvariant() };
    var email = config[$"DevelopmentUsers:{pair.Key}:Email"] ?? throw new InvalidOperationException("Falta cuenta Development");
    var user = new ApplicationUser { Id = Guid.NewGuid().ToString(), UserName = email, Email = email, NormalizedEmail = email.ToUpperInvariant(), NormalizedUserName = email.ToUpperInvariant(),
        EmailConfirmed = true, SecurityStamp = Guid.NewGuid().ToString(), CreadoEnUtc = now };
    user.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(user, config[$"DevelopmentUsers:{pair.Key}:Password"]!);
    db.Roles.Add(role); db.Users.Add(user); db.UserRoles.Add(new IdentityUserRole<string> { UserId = user.Id, RoleId = role.Id });
}
await db.SaveChangesAsync();
var owner = await db.Users.Where(x => x.Email == config["DevelopmentUsers:Admin:Email"]).Select(x => x.Id).SingleAsync();
var iv = await db.InstitucionVersiones.Include(x => x.Institucion).SingleOrDefaultAsync(x => x.Nombre == "Institución QA aislada — lotes") ?? new InstitucionVersion { Institucion = new Institucion { CreadoEn = now }, Numero = 1, Nombre = "Institución QA aislada — lotes", Siglas = "QA", CreadoEn = now };
var type = await db.TiposDocumento.SingleOrDefaultAsync(x => x.Codigo == "CONSTANCIA_QA_LOTES") ?? new TipoDocumento { Codigo = "CONSTANCIA_QA_LOTES", Institucion = iv.Institucion };
var tv = await db.TipoDocumentoVersiones.SingleOrDefaultAsync(x => x.Nombre == "Constancia QA background") ?? new TipoDocumentoVersion { TipoDocumento = type, Numero = 1, Nombre = "Constancia QA background", Prefijo = "QALOTE", Formato = "{PREFIJO}-{AAAA}-{CONSECUTIVO:6}", CreadoEn = now };
if (iv.Id == 0) db.InstitucionVersiones.Add(iv); if (tv.Id == 0) db.TipoDocumentoVersiones.Add(tv); await db.SaveChangesAsync();
var storage = Path.Combine(output, "storage"); Directory.CreateDirectory(Path.Combine(storage, "firmas")); Directory.CreateDirectory(Path.Combine(storage, "plantillas"));
var signatureBytes = await File.ReadAllBytesAsync(Path.Combine(output, "firma-qa.png"));
var resource = new Recurso { NombreOriginal = "firma-qa.png", Uri = "firmas/" + Guid.NewGuid().ToString("N") + ".png", Mime = "image/png", Bytes = signatureBytes.Length,
    Sha256 = Convert.ToHexString(SHA256.HashData(signatureBytes)).ToLowerInvariant(), CreadoEn = now };
await File.WriteAllBytesAsync(Path.Combine(storage, resource.Uri), signatureBytes);
var person = new PersonaVersion { Persona = new Persona { CreadoEn = now }, Numero = 1, Nombre = "Responsable QA", CreadoEn = now };
var signer = new Firmante { PersonaVersion = person, InstitucionVersion = iv, Cargo = "Firmante de prueba", Inicio = DateOnly.FromDateTime(now.AddDays(-1)), CreadoEn = now };
var signature = await db.Firmas.SingleOrDefaultAsync() ?? new Firma { Firmante = signer, Numero = 1, Recurso = resource, CreadoEn = now };
if (signature.Id == 0) db.Firmas.Add(signature); await db.SaveChangesAsync();
object Text(string text, double top, int size = 18) => new { type = "Textbox", originX = "left", originY = "top", left = 40, top, width = 530, height = 40, text, fontFamily = "Arial", fontSize = size, fill = "#183653" };
var design = new
{
    schemaVersion = 3, pageFormat = "carta", pageOrientation = "portrait", pageWidth = 612, pageHeight = 792,
    canvas = new { version = "7.0.0", objects = new object[]
    {
        Text("{{INSTITUCION}}", 35), Text("{{TIPO_DOCUMENTO}}", 85, 24), Text("Nombre: {{NOMBRE}}", 160), Text("Curso: {{CURSO}}", 205),
        Text("Folio: {{FOLIO}}", 255, 14), Text("Fecha: {{FECHA}} · Horas: {{HORAS}} · Aprobado: {{APROBADO}}", 290, 12),
        new { type = "Image", originX = "left", originY = "top", left = 420, top = 560, width = 1, height = 1, scaleX = 140, scaleY = 140, src = "data:image/png;base64," + Convert.ToBase64String(signatureBytes), data = new { kind = "qr", qrContent = "{{QR}}", variable = "{{QR}}" } },
        new { type = "Group", originX = "left", originY = "top", left = 40, top = 560, width = 300, height = 160, data = new { kind = "firmante", marcador = "FIRMA_QA", modo = "fijo", firmaId = signature.Id, mostrarFirma = true, mostrarNombre = true, mostrarCargo = true, mostrarInstitucion = false }, objects = Array.Empty<object>() }
    } }
};
var bytes = JsonSerializer.SerializeToUtf8Bytes(design);
var designResource = new Recurso { NombreOriginal = "plantilla-qa.json", Uri = "plantillas/qa.json", Mime = "application/json", Bytes = bytes.Length,
    Sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), CreadoEn = now };
await File.WriteAllBytesAsync(Path.Combine(storage, designResource.Uri), bytes);
var template = new Plantilla { Nombre = "Constancia QA lotes background", CreadoPorUsuarioId = owner, CreadoEn = now };
var version = new PlantillaVersion { Plantilla = template, Numero = 1, TipoDocumento = type, InstitucionVersion = iv, DisenoRecurso = designResource,
    AnchoPt = 612, AltoPt = 792, CreadoPorUsuarioId = owner, CreadoEn = now };
foreach (var (key, variableType, required) in new[] { ("NOMBRE", TipoVariable.Texto, true), ("CURSO", TipoVariable.Texto, true), ("FECHA", TipoVariable.Fecha, true),
    ("HORAS", TipoVariable.Numero, true), ("APROBADO", TipoVariable.Booleano, true), ("FOLIO", TipoVariable.Texto, true), ("QR", TipoVariable.Qr, true) })
    version.Variables.Add(new PlantillaVariable { Variable = await db.Variables.SingleOrDefaultAsync(x => x.Clave == key) ?? new Variable { Clave = key, Tipo = variableType }, Obligatoria = required });
db.PlantillaVersiones.Add(version); await db.SaveChangesAsync();
db.PlantillaFirmantes.Add(new PlantillaFirmante { PlantillaVersionId = version.Id, Marcador = "FIRMA_QA", FirmaId = signature.Id, Orden = 1 });
db.PublicacionesPlantilla.Add(new PublicacionPlantilla { PlantillaVersion = version, TipoDocumentoVersion = tv, PublicadoPorUsuarioId = owner, PublicadaEn = now, Activa = true });
await db.SaveChangesAsync();
Console.WriteLine("QA mínimo: cuatro roles/cuentas, institución, tipo, firma sintética, publicación. Base creada con migraciones; storage aislado.");
