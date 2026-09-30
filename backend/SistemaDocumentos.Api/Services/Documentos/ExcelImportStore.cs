using System.Globalization;
using System.IO.Compression;
using ClosedXML.Excel;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

// El archivo original nunca se persiste. Solo se conserva una lectura acotada y temporal.
public sealed class ExcelImportStore : BackgroundService
{
    public const int MaxRows = SistemaDocumentos.Hosting.UploadOptions.ExcelRows;
    public const int MaxBytes = SistemaDocumentos.Hosting.UploadOptions.ExcelBytes;
    private readonly object gate = new();
    private readonly Dictionary<Guid, (string User, ExcelImportacion Data)> imports = [];

    public ExcelImportacion Add(string user, Stream stream, string fileName)
    {
        if (!Path.GetExtension(fileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
            throw PlantillasApiException.BadRequest("Solo se admite Excel .xlsx; convierte los archivos .xls antes de subirlos.");
        if (stream.Length > MaxBytes) throw PlantillasApiException.BadRequest("El Excel supera 5 MB.");
        var sheets = Read(stream);
        lock (gate)
        {
            Prune();
            if (imports.Count >= 30 || imports.Values.Count(x => x.User == user) >= 3)
                throw PlantillasApiException.Conflict("Hay demasiadas importaciones pendientes. Cancela una o espera a que expire.");
            var data = new ExcelImportacion(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(30), sheets);
            imports.Add(data.Id, (user, data));
            return data;
        }
    }

    public ExcelImportacion Get(Guid id, string user)
    {
        lock (gate)
        {
            Prune();
            if (!imports.TryGetValue(id, out var item) || item.User != user)
                throw PlantillasApiException.NotFound("La importación expiró o no pertenece a tu sesión. Vuelve a cargar el Excel.");
            return item.Data;
        }
    }

    public void Remove(Guid id, string user)
    {
        lock (gate)
            if (imports.TryGetValue(id, out var item) && item.User == user) imports.Remove(id);
    }

    private void Prune()
    {
        foreach (var id in imports.Where(x => x.Value.Data.ExpiraEn <= DateTime.UtcNow).Select(x => x.Key).ToArray()) imports.Remove(id);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        try { while (await timer.WaitForNextTickAsync(stoppingToken)) { lock (gate) Prune(); } }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    public static IReadOnlyList<ExcelHoja> Read(Stream stream)
    {
        try
        {
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
            {
                if (zip.Entries.Count > 2048 || zip.Entries.Sum(x => x.Length) > 32 * 1024 * 1024)
                    throw PlantillasApiException.BadRequest("El contenido descomprimido del Excel excede el límite de 32 MB.");
                if (zip.Entries.Any(x => x.FullName.Contains("vbaProject", StringComparison.OrdinalIgnoreCase) ||
                                        x.FullName.StartsWith("xl/externalLinks/", StringComparison.OrdinalIgnoreCase)))
                    throw PlantillasApiException.BadRequest("No se admiten macros ni vínculos externos en el Excel.");
            }
            stream.Position = 0;
            using var workbook = new XLWorkbook(stream);
            if (workbook.Worksheets.Count > 10) throw PlantillasApiException.BadRequest("El archivo admite hasta 10 hojas.");
            var sheets = new List<ExcelHoja>();
            var characters = 0;
            foreach (var sheet in workbook.Worksheets)
            {
                var lastRow = sheet.LastRowUsed(XLCellsUsedOptions.Contents)?.RowNumber() ?? 1;
                var lastColumn = sheet.LastColumnUsed(XLCellsUsedOptions.Contents)?.ColumnNumber() ?? 1;
                if (lastRow > MaxRows + 1 || lastColumn > 50)
                    throw PlantillasApiException.BadRequest($"La hoja {sheet.Name} supera 100 filas de datos o 50 columnas.");
                var headers = Enumerable.Range(1, lastColumn).Select(col =>
                {
                    var cell = sheet.Cell(1, col);
                    if (cell.HasFormula) throw PlantillasApiException.BadRequest("Los encabezados no pueden contener fórmulas.");
                    var name = cell.GetString().Trim();
                    if (name.Length > 128) throw PlantillasApiException.BadRequest("Un encabezado supera 128 caracteres.");
                    return string.IsNullOrEmpty(name) ? $"Columna {col}" : name;
                }).ToArray();
                var rows = new List<ExcelFila>();
                for (var row = 2; row <= lastRow; row++)
                {
                    var cells = new List<ExcelCelda>();
                    for (var col = 1; col <= lastColumn; col++)
                    {
                        var cell = sheet.Cell(row, col);
                        if (cell.HasFormula || cell.DataType == XLDataType.Error)
                        {
                            cells.Add(new ExcelCelda("", "La celda contiene una fórmula o error. Pega valores antes de importar."));
                            continue;
                        }
                        var text = cell.DataType switch
                        {
                            XLDataType.DateTime => cell.GetDateTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                            XLDataType.Number => cell.GetDouble().ToString("G17", CultureInfo.InvariantCulture),
                            XLDataType.Boolean => cell.GetBoolean() ? "true" : "false",
                            _ => cell.GetString().Trim()
                        };
                        characters += text.Length;
                        if (text.Length > 2000 || characters > 1_000_000)
                            throw PlantillasApiException.BadRequest("El archivo contiene celdas o contenido de texto demasiado grandes.");
                        cells.Add(new ExcelCelda(text));
                    }
                    rows.Add(new ExcelFila(row, cells));
                }
                sheets.Add(new ExcelHoja(sheet.Name, headers, rows));
            }
            return sheets;
        }
        catch (PlantillasApiException) { throw; }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw PlantillasApiException.BadRequest("No se pudo leer el Excel. Comprueba que sea .xlsx válido, sin contraseña y sin daños.");
        }
    }
}
