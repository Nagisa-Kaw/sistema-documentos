using SistemaDocumentos.Api.Operations;

namespace SistemaDocumentos.Api.Services.Exportaciones;

public sealed record ExportFile(FileStream Stream, string Mime, string Name, int Documents = 0, int Pages = 0);

// Artefactos efímeros, nunca Recurso. DeleteOnClose cubre éxito, fallo y cliente desconectado.
public sealed class ExportTemporaryStore(ResourceStorage storage)
{
    public FileStream Create()
    {
        var path = storage.Resolve(".temporary/exportaciones/" + Guid.NewGuid().ToString("N") + ".tmp");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Resolver otra vez después de crear el directorio: rechazar reparse points.
        path = storage.Resolve(".temporary/exportaciones/" + Path.GetFileName(path));
        return new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 65536,
            FileOptions.Asynchronous | FileOptions.SequentialScan | FileOptions.DeleteOnClose);
    }
}
