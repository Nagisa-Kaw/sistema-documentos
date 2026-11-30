using System.Globalization;
using System.Text;
using System.Text.Json;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

public static class LoteValidator
{
    public static string NormalizeHeader(string value) => new(value.Normalize(NormalizationForm.FormD)
        .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(c))
        .Select(char.ToUpperInvariant).ToArray());

    public static LotePreview Preview(ExcelHoja sheet, PublicacionGeneracionDto publication, Dictionary<string, int?> mapping)
    {
        var variables = publication.Variables.Where(x => !x.Automatica).ToArray();
        if (mapping.Keys.Any(key => !variables.Any(x => x.Clave == key)) ||
            mapping.Values.Any(col => col.HasValue && (col < 0 || col >= sheet.Encabezados.Count)))
            throw PlantillasApiException.BadRequest("El mapeo incluye una variable automática, desconocida o una columna fuera de rango.");
        var rows = new List<FilaPrevia>();
        foreach (var row in sheet.Filas)
        {
            var errors = new List<FilaError>();
            var values = new Dictionary<string, string?>();
            if (row.Celdas.All(x => string.IsNullOrWhiteSpace(x.Valor) && x.Error is null))
                errors.Add(new(row.Fila, "—", "—", "La fila está completamente vacía."));
            for (var col = 0; col < row.Celdas.Count; col++)
                if (row.Celdas[col].Error is { } error)
                    errors.Add(new(row.Fila, sheet.Encabezados[col], string.Join(", ", mapping.Where(x => x.Value == col).Select(x => x.Key)), error));
            foreach (var variable in variables)
            {
                mapping.TryGetValue(variable.Clave, out var col);
                var raw = col.HasValue ? row.Celdas[col.Value].Valor : null;
                try
                {
                    values[variable.Clave] = DocumentosService.NormalizeValue(new Variable
                    { Id = variable.Id, Clave = variable.Clave, Tipo = Enum.Parse<TipoVariable>(variable.Tipo) },
                        JsonSerializer.SerializeToElement(raw), variable.ValorPredeterminado, variable.Obligatoria);
                }
                catch (PlantillasApiException ex)
                {
                    errors.Add(new(row.Fila, col.HasValue ? sheet.Encabezados[col.Value] : "Sin asignar", variable.Clave, ex.Message));
                }
            }
            rows.Add(new(row.Fila, row.Celdas.Select(x => x.Valor).ToArray(), values, errors));
        }
        return new(rows.Count, rows.Count(x => x.Errores.Count == 0), rows.Count(x => x.Errores.Count != 0), rows);
    }
}
