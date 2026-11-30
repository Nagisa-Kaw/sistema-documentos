using System.Globalization;
using System.Text;
using ClosedXML.Excel;

namespace SistemaDocumentos.Api.Services.Exportaciones;

public static class LoteReportWriter
{
    // RFC 4180: entrecomillar SIEMPRE, duplicar comillas y proteger fórmulas al abrir en Excel.
    public static string CsvCell(string? value)
    {
        value ??= "";
        if (value.TrimStart().StartsWithAny('=', '+', '-', '@') || value.StartsWith('\t') || value.StartsWith('\r')) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
    private static bool StartsWithAny(this string value, params char[] chars) => value.Length > 0 && chars.Contains(value[0]);

    public static async Task CsvAsync(LoteExportSnapshot lot, Stream target, CancellationToken ct)
    {
        await using var writer = new StreamWriter(target, new UTF8Encoding(true), leaveOpen: true) { NewLine="\r\n" };
        await writer.WriteLineAsync("\"Fila\",\"Folio\",\"Nombre\",\"DocumentoId\",\"Estado documental\",\"Resultado de fila\"");
        foreach (var row in lot.Rows)
        {
            ct.ThrowIfCancellationRequested();
            string[] data = [row.Row.ToString(CultureInfo.InvariantCulture), row.Document?.Folio ?? "", Name(row), row.DocumentId?.ToString(CultureInfo.InvariantCulture) ?? "", row.Document?.Estado ?? "No emitido", row.Result];
            await writer.WriteLineAsync(string.Join(',', data.Select(CsvCell)).AsMemory(), ct);
        }
    }
    internal static string Name(ExportRow row) => row.Document?.Nombre ?? row.Values.FirstOrDefault(x => ConsultaKey(x.Key) is "NOMBRE" or "BENEFICIARIO" or "NOMBRECOMPLETO").Value ?? "";
    private static string ConsultaKey(string key) => key.Replace("_", "").Replace("-", "").Replace(" ", "").ToUpperInvariant();

    public static void Excel(LoteExportSnapshot lot, Stream target, CancellationToken ct)
    {
        using var book = new XLWorkbook();
        var summary = book.AddWorksheet("Resumen");
        summary.Cell(2, 1).Value = "Reporte documental del lote";
        summary.Cell(2, 1).Style.Font.SetBold().Font.SetFontSize(14);
        var summaryRows = new (string, object)[] {
            ("Lote", lot.Id.ToString()), ("Estado del lote", lot.State), ("Plantilla", lot.Template), ("Versión",lot.Version),
            ("Institución histórica",lot.Institution), ("Tipo histórico",lot.Type), ("Cuenta emisora",lot.User),
            ("Creado UTC",lot.CreatedUtc), ("Total de filas",lot.Rows.Count), ("Documentos emitidos",lot.Rows.Count(x=>x.Document!=null)),
            ("Filas con error",lot.Rows.Count(x=>x.Result is "Fallido" or "Invalido")), ("Filas canceladas",lot.Rows.Count(x=>x.Result=="Cancelado")),
            ("Alcance",lot.Partial ? "Parcial: solo documentos existentes; ver resultados de cada fila" : "Todos los documentos del lote")
        };
        for (var i=0;i<summaryRows.Length;i++) { Text(summary.Cell(i+4,1),summaryRows[i].Item1); Set(summary.Cell(i+4,2),summaryRows[i].Item2); }
        summary.Columns(1,1).Width=26; summary.Columns(2,2).Width=72;
        var docs = book.AddWorksheet("Documentos");
        string[] headers = ["Fila","Folio","Nombre / beneficiario","Tipo documental","Institución histórica","Firmantes históricos","Emisión UTC","Estado documental","Resultado de fila","Error","DocumentoId","Lote",..lot.Variables.Select(x=>"Dato: "+x)];
        for(var c=0;c<headers.Length;c++) Text(docs.Cell(1,c+1),headers[c]);
        var index=2;
        foreach(var row in lot.Rows)
        {
            ct.ThrowIfCancellationRequested();
            object?[] values=[row.Row,row.Document?.Folio,Name(row),row.Document?.Tipo??lot.Type,row.Document?.Institucion??lot.Institution,
                row.Document is null ? "" : string.Join("; ",row.Document.Firmantes.Select(x=>x.Nombre+" / "+x.Cargo)),row.Document?.FechaUtc,row.Document?.Estado??"No emitido",row.Result,
                SafeError(row.Error),row.DocumentId,lot.Id.ToString(),..lot.Variables.Select(k=>(object?)row.Values.GetValueOrDefault(k))];
            for(var c=0;c<values.Length;c++) Set(docs.Cell(index,c+1),values[c]);
            index++;
        }
        docs.Range(1,1,Math.Max(1,index-1),headers.Length).SetAutoFilter();
        docs.SheetView.FreezeRows(1); docs.SheetView.FreezeColumns(2);
        docs.Columns(1,headers.Length).Width=24; docs.Column(1).Width=10; docs.Column(3).Width=34; docs.Column(6).Width=40; docs.Column(10).Width=48; docs.Column(12).Width=40;
        docs.Row(1).Height=32; docs.Row(1).Style.Alignment.WrapText=true;
        docs.Range(1,1,1,headers.Length).Style.Fill.BackgroundColor=XLColor.FromHtml("#17375E");
        docs.Range(1,1,1,headers.Length).Style.Font.FontColor=XLColor.White;
        docs.Range(1,1,1,headers.Length).Style.Font.Bold=true;
        foreach(var sheet in book.Worksheets) { sheet.ShowGridLines=false; sheet.Style.Font.FontName="Arial"; sheet.Style.Font.FontSize=10; }
        book.SaveAs(target);
    }
    public static string SafeError(string? error) => string.IsNullOrWhiteSpace(error) ? "" : "La fila no se emitió. Consulta el error autorizado en los resultados del lote.";
    private static void Set(IXLCell cell, object? value)
    {
        switch(value) { case null: break; case int i: cell.Value=i; break; case long l: cell.Value=l; break;
            case DateTime date: cell.Value=date; cell.Style.DateFormat.Format="yyyy-mm-dd hh:mm:ss"; break; default: Text(cell,Convert.ToString(value,CultureInfo.InvariantCulture)??""); break; }
    }
    private static void Text(IXLCell cell, string value)
    {
        // Value string, no FormulaA1. QuotePrefix añade defensa para reabrir/copiar en Excel.
        cell.Value=value[..Math.Min(32767,value.Length)]; cell.Style.IncludeQuotePrefix=true;
    }
}
