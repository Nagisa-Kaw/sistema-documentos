using System.Buffers.Binary;
using OpenMcdf;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Services.Documentos;

// ExcelDataReader expone el resultado almacenado, no la existencia de la fórmula.
// Inspeccionar registros BIFF del stream Workbook/Book, nunca buscar bytes en el OLE completo.
internal static class BiffImportValidation
{
    public static void RequireValuesOnly(Stream input)
    {
        if (!input.CanSeek || input.Length is < 512 or > ExcelImportStore.MaxBytes)
            throw PlantillasApiException.BadRequest("El .xls está dañado o supera 5 MB.");
        input.Position = 0;
        var bytes = new byte[checked((int)input.Length)];
        input.ReadExactly(bytes);
        using var readOnly = new MemoryStream(bytes, writable: false);
        using var root = RootStorage.Open(readOnly, StorageModeFlags.LeaveOpen);
        var entries = 0;
        InspectStorage(root, 0, ref entries);
        if (!root.TryOpenStream("Workbook", out var workbook) && !root.TryOpenStream("Book", out workbook))
            throw PlantillasApiException.BadRequest("El .xls no contiene un libro BIFF válido.");
        using (workbook)
        {
            if (workbook.Length is < 8 or > ExcelImportStore.MaxBytes)
                throw PlantillasApiException.BadRequest("El contenido BIFF excede los límites de importación.");
            Span<byte> header = stackalloc byte[4];
            Span<byte> prefix = stackalloc byte[8];
            var first = true;
            var ended = false;
            while (workbook.Position < workbook.Length)
            {
                // BIFF puede rellenar el stream OLE con ceros después del último EOF.
                if (workbook.Length - workbook.Position < 4)
                {
                    RequirePadding(workbook, ended);
                    break;
                }
                workbook.ReadExactly(header);
                var id = BinaryPrimitives.ReadUInt16LittleEndian(header);
                var length = BinaryPrimitives.ReadUInt16LittleEndian(header[2..]);
                if (id == 0 && length == 0)
                {
                    RequirePadding(workbook, ended);
                    break;
                }
                if (length > workbook.Length - workbook.Position)
                    throw PlantillasApiException.BadRequest("El .xls contiene un registro truncado.");
                var isBof = id is 0x0009 or 0x0209 or 0x0409 or 0x0809;
                if (first && !isBof) throw PlantillasApiException.BadRequest("El .xls no inicia con un libro BIFF válido.");
                first = false;
                ended = id == 0x000a;
                if (id is 0x0006 or 0x0206 or 0x0406)
                    throw PlantillasApiException.BadRequest("El .xls contiene fórmulas. Pega valores antes de importar; no se aceptan resultados almacenados.");
                if (id == 0x002f)
                    throw PlantillasApiException.BadRequest("No se admiten archivos Excel cifrados.");
                if (isBof || id == 0x01ae)
                {
                    if (length < 4) throw PlantillasApiException.BadRequest("El .xls contiene un registro inválido.");
                    workbook.ReadExactly(prefix[..4]);
                    var kind = BinaryPrimitives.ReadUInt16LittleEndian(prefix[2..4]);
                    if (isBof && kind is 0x0006 or 0x0040)
                        throw PlantillasApiException.BadRequest("No se admiten hojas de macros en el Excel.");
                    if (id == 0x01ae && kind != 0x0401)
                        throw PlantillasApiException.BadRequest("No se admiten vínculos externos ni complementos en el Excel.");
                    workbook.Seek(length - 4, SeekOrigin.Current);
                }
                else workbook.Seek(length, SeekOrigin.Current);
            }
        }
    }

    private static void RequirePadding(Stream workbook, bool ended)
    {
        if (!ended) throw PlantillasApiException.BadRequest("El .xls contiene un registro inválido.");
        while (workbook.Position < workbook.Length)
            if (workbook.ReadByte() != 0) throw PlantillasApiException.BadRequest("El .xls contiene datos después de su terminación.");
    }

    private static void InspectStorage(Storage storage, int depth, ref int count)
    {
        if (depth > 16) throw PlantillasApiException.BadRequest("Estructura .xls demasiado compleja.");
        foreach (var entry in storage.EnumerateEntries())
        {
            if (++count > 2048) throw PlantillasApiException.BadRequest("El .xls tiene demasiadas entradas internas.");
            if (entry.Name.Equals("VBA", StringComparison.OrdinalIgnoreCase) ||
                entry.Name.Equals("_VBA_PROJECT_CUR", StringComparison.OrdinalIgnoreCase) ||
                entry.Name.Equals("Macros", StringComparison.OrdinalIgnoreCase))
                throw PlantillasApiException.BadRequest("No se admiten macros en el Excel.");
            if (storage.TryOpenStorage(entry.Name, out var child)) InspectStorage(child, depth + 1, ref count);
        }
    }
}
