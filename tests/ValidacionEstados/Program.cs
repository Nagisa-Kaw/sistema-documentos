using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Services.Documentos;

var now = new DateTime(2026, 9, 13, 12, 0, 0, DateTimeKind.Utc);
var cases = new (string Name, EstadoDocumento? State, DateTime? Expires, ResultadoValidacion Expected)[]
{
    ("inexistente", null, null, ResultadoValidacion.NoEncontrado),
    ("vigente", EstadoDocumento.Vigente, now.AddDays(1), ResultadoValidacion.Valido),
    ("sin-vencimiento", EstadoDocumento.Vigente, null, ResultadoValidacion.Valido),
    ("vencido-por-fecha", EstadoDocumento.Vigente, now.AddTicks(-1), ResultadoValidacion.Vencido),
    ("vence-ahora", EstadoDocumento.Vigente, now, ResultadoValidacion.Vencido),
    ("estado-vencido", EstadoDocumento.Vencido, now.AddDays(1), ResultadoValidacion.Vencido),
    ("cancelado", EstadoDocumento.Cancelado, now.AddDays(1), ResultadoValidacion.Cancelado),
    ("revocado", EstadoDocumento.Revocado, now.AddDays(1), ResultadoValidacion.Revocado)
};

foreach (var (name, state, expires, expected) in cases)
{
    var actual = ValidacionDocumentosService.ResolverResultado(state, expires, now);
    if (actual != expected) throw new InvalidOperationException($"{name}: esperado {expected}, obtenido {actual}.");
}

Console.WriteLine($"Estados de validación: {cases.Length} comprobaciones aisladas correctas; MySQL sin cambios.");
