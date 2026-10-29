using System.Globalization;
using System.IO.Compression;
using ClosedXML.Excel;
using System.Security.Cryptography;
using System.Text;
using ExcelDataReader;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

// El archivo original nunca se persiste. Solo se conserva una lectura acotada y temporal.
public sealed class ExcelImportStore : BackgroundService
{
    private readonly int rowLimit;
    public ExcelImportStore(IOptions<LotesOptions> options) { rowLimit = options.Value.MaxRows; }
    public const int MaxRows = SistemaDocumentos.Hosting.UploadOptions.ExcelRows;
    public const int MaxBytes = SistemaDocumentos.Hosting.UploadOptions.ExcelBytes;
    private readonly object gate = new();
    private readonly Dictionary<Guid, (string User, ExcelImportacion Data)> imports = [];

    public ExcelImportacion Add(string user, Stream stream, string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        if (extension is not ".xlsx" and not ".xls")
            throw PlantillasApiException.BadRequest("Solo se admite Excel .xlsx o .xls real.");
        if (stream.Length > MaxBytes) throw PlantillasApiException.BadRequest("El Excel supera 5 MB.");
        var signature = new byte[8];
        _ = stream.Read(signature); stream.Position = 0;
        if ((extension == ".xlsx" && !signature.AsSpan(0, 4).SequenceEqual(new byte[] { 80, 75, 3, 4 })) ||
            (extension == ".xls" && !signature.SequenceEqual(new byte[] { 208, 207, 17, 224, 161, 177, 26, 225 })))
            throw PlantillasApiException.BadRequest("La estructura del archivo no corresponde a su extensión.");
        var sha = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant(); stream.Position = 0;
        var sheets = extension == ".xlsx" ? Read(stream, rowLimit) : ReadXls(stream, rowLimit);
        lock (gate)
        {
            Prune();
            if (imports.Count >= 30 || imports.Values.Count(x => x.User == user) >= 3)
                throw PlantillasApiException.Conflict("Hay demasiadas importaciones pendientes. Cancela una o espera a que expire.");
            var data = new ExcelImportacion(Guid.NewGuid(), DateTime.UtcNow.AddMinutes(30), sheets)
            {
                ArchivoNombre = new string(Path.GetFileName(fileName.Replace('\\', '/')).Where(c => !char.IsControl(c)).Take(200).ToArray()),
                ArchivoSha256 = sha, ArchivoBytes = stream.Length,
                TotalesHojas = sheets.ToDictionary(x => x.Nombre, x => x.Filas.Count)
            };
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

    public static IReadOnlyList<ExcelHoja> Read(Stream stream, int maxRows = MaxRows)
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
                if (lastRow > maxRows + 1 || lastColumn > 50)
                    throw PlantillasApiException.BadRequest($"La hoja {sheet.Name} supera {maxRows} filas de datos o 50 columnas.");
                var headers = Enumerable.Range(1, lastColumn).Select(col =>
                {
                    var cell = sheet.Cell(1, col);
                    if (cell.HasFormula) throw PlantillasApiException.BadRequest("Los encabezados no pueden contener fórmulas.");
                    var name = cell.GetString().Trim();
                    if (name.Length > 128) throw PlantillasApiException.BadRequest("Un encabezado supera 128 caracteres.");
                    return name;
                }).ToArray();
                ValidateHeaders(headers);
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
                            XLDataType.Number when IsPercentageFormat(cell.Style.NumberFormat.Format) || cell.Style.NumberFormat.NumberFormatId is 9 or 10
                                => PercentageText(cell.GetDouble()),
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
            if (sheets.Count == 0) throw PlantillasApiException.BadRequest("El archivo no contiene hojas.");
            return sheets;
        }
        catch (PlantillasApiException) { throw; }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            throw PlantillasApiException.BadRequest("No se pudo leer el Excel. Comprueba que sea .xlsx válido, sin contraseña y sin daños.");
        }
    }

    private static void ValidateHeaders(IReadOnlyList<string> headers)
    {
        if (headers.Count == 0 || headers.Any(string.IsNullOrWhiteSpace) ||
            headers.Any(x => x.Length > 128) || headers.Select(LoteValidator.NormalizeHeader).Distinct().Count() != headers.Count)
            throw PlantillasApiException.BadRequest("La primera fila debe contener encabezados no vacíos, únicos y de hasta 128 caracteres.");
    }

    // Un % entre comillas o escapado es un literal, no una escala porcentual de Excel.
    private static bool IsPercentageFormat(string? format)
    {
        var quoted = false;
        for (var i = 0; i < (format?.Length ?? 0); i++)
        {
            if (format![i] is '\\' or '_' or '*') { i++; continue; }
            if (format[i] == '"') { quoted = !quoted; continue; }
            if (!quoted && format[i] == '%') return true;
        }
        return false;
    }

    private static string PercentageText(double number) => ((decimal)number * 100m).ToString("G29", CultureInfo.InvariantCulture) + "%";

    public static IReadOnlyList<ExcelHoja> ReadXls(Stream stream, int maxRows = MaxRows)
    {
        try
        {
            BiffImportValidation.RequireValuesOnly(stream);
            stream.Position = 0;
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            using var reader = ExcelReaderFactory.CreateBinaryReader(stream, new ExcelReaderConfiguration { LeaveOpen = true });
            var sheets = new List<ExcelHoja>(); var chars = 0;
            do
            {
                if (sheets.Count >= 10 || reader.FieldCount > 50 || reader.RowCount > maxRows + 1)
                    throw PlantillasApiException.BadRequest($"El archivo supera 10 hojas, {maxRows} filas por hoja o 50 columnas.");
                if (!reader.Read()) throw PlantillasApiException.BadRequest("La hoja no contiene encabezados.");
                var headers = Enumerable.Range(0, reader.FieldCount).Select(i => Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture)?.Trim() ?? "").ToArray();
                ValidateHeaders(headers);
                var rows = new List<ExcelFila>();
                while (reader.Read())
                {
                    if (rows.Count >= maxRows) throw PlantillasApiException.BadRequest("Demasiadas filas en el archivo.");
                    var cells = new List<ExcelCelda>();
                    for (var i = 0; i < headers.Length; i++)
                    {
                        if (reader.GetCellError(i) is not null)
                        {
                            cells.Add(new ExcelCelda("", "La celda contiene un error. Corrige el valor antes de importar."));
                            continue;
                        }
                        var value = reader.GetValue(i);
                        var text = value is double number && IsPercentageFormat(reader.GetNumberFormatString(i)) ? PercentageText(number) :
                            value is DateTime date ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) :
                            value is bool boolean ? (boolean ? "true" : "false") : Convert.ToString(value, CultureInfo.InvariantCulture)?.Trim() ?? "";
                        chars += text.Length;
                        if (text.Length > 2000 || chars > 1_000_000) throw PlantillasApiException.BadRequest("Contenido de texto demasiado grande.");
                        cells.Add(new ExcelCelda(text));
                    }
                    rows.Add(new ExcelFila(rows.Count + 2, cells));
                }
                sheets.Add(new ExcelHoja(reader.Name, headers, rows));
            } while (reader.NextResult());
            return sheets;
        }
        catch (PlantillasApiException) { throw; }
        catch (Exception ex) when (ex is not OutOfMemoryException) { throw PlantillasApiException.BadRequest("No se pudo leer el .xls BIFF; comprueba que no esté cifrado ni dañado."); }
    }
}
