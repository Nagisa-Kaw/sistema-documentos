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

var transitions = 0;
foreach (var source in Enum.GetValues<EstadoDocumento>())
foreach (var target in Enum.GetValues<EstadoDocumento>())
{
    var allowed = source == EstadoDocumento.Vigente && target is EstadoDocumento.Cancelado or EstadoDocumento.Revocado;
    var accepted = true;
    try { DocumentoEstados.ValidarTransicion(source, target); }
    catch (SistemaDocumentos.Api.Services.Plantillas.PlantillasApiException) { accepted = false; }
    if (accepted != allowed) throw new InvalidOperationException($"Transición incorrecta: {source} -> {target}");
    transitions++;
}
Console.WriteLine($"Máquina de estados: {transitions} transiciones comprobadas.");

var folios = 0;
foreach (var width in Enumerable.Range(1, 12))
{
    var actual = FolioFormato.Render("CQA", $"{{PREFIJO}}-{{AAAA}}-{{CONSECUTIVO:{width}}}", 2026, 12);
    if (actual != "CQA-2026-" + "12".PadLeft(width, '0')) throw new InvalidOperationException("Relleno de folio incorrecto.");
    folios++;
}
foreach (var (prefix, format) in new[] {
    ("CQA\n", FolioFormato.Default), ("cqa", FolioFormato.Default), ("ÁBC", FolioFormato.Default),
    ("CQA", FolioFormato.Default + "\n"), ("CQA", "{PREFIJO}-{AAAA}-{CONSECUTIVO:0}"),
    ("CQA", "{PREFIJO}-{AAAA}-{CONSECUTIVO:13}"), ("CQA", "{CONSECUTIVO:6}") })
{
    var accepted = true;
    try { FolioFormato.Validate(prefix, format); }
    catch (SistemaDocumentos.Api.Services.Plantillas.PlantillasApiException) { accepted = false; }
    if (accepted) throw new InvalidOperationException("Formato/prefijo inválido aceptado.");
    folios++;
}
Console.WriteLine($"Folios controlados: {folios} comprobaciones correctas.");
