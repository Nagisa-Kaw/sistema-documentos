using SistemaDocumentos.Hosting;
using SistemaDocumentos.Api.Services.Plantillas;

namespace SistemaDocumentos.Api.Operations;

public sealed class StorageOptions { public string RootPath { get; set; } = ""; }

public sealed class ResourceStorage
{
    public string RootPath { get; }
    public ResourceStorage(IWebHostEnvironment env, Microsoft.Extensions.Options.IOptions<StorageOptions> options)
    {
        var path = options.Value.RootPath;
        HostingSetup.Require(!string.IsNullOrWhiteSpace(path), "Storage:RootPath");
        if (!env.IsDevelopment()) HostingSetup.ExternalDirectory(path, env, "Storage:RootPath");
        RootPath = Path.GetFullPath(Path.IsPathFullyQualified(path) ? path : Path.Combine(env.ContentRootPath, path));
        var publicRoot = Path.GetFullPath(Path.Combine(env.ContentRootPath, "wwwroot"));
        HostingSetup.Require(!HostingSetup.IsWithin(RootPath, publicRoot) && !RootPath.Equals(publicRoot, StringComparison.OrdinalIgnoreCase), "Storage:RootPath fuera de wwwroot");
        if (env.IsDevelopment()) Directory.CreateDirectory(RootPath);
        HostingSetup.ProbeDirectory(RootPath);
    }

    public string Resolve(string uri)
    {
        if (string.IsNullOrWhiteSpace(uri) || uri.Contains('\\') || uri.Contains(':') || uri.Split('/').Any(p => p is ".." or "." or ""))
            throw PlantillasApiException.BadRequest("Referencia de recurso no permitida.");
        var path = Path.GetFullPath(Path.Combine(RootPath, uri.Replace('/', Path.DirectorySeparatorChar)));
        if (!HostingSetup.IsWithin(path, RootPath)) throw PlantillasApiException.BadRequest("Referencia de recurso no permitida.");
        for (var dir = new DirectoryInfo(Path.GetDirectoryName(path)!); dir != null && HostingSetup.IsWithin(dir.FullName, RootPath); dir = dir.Parent)
            if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0) throw PlantillasApiException.BadRequest("Referencia de recurso no permitida.");
        if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) throw PlantillasApiException.BadRequest("Referencia de recurso no permitida.");
        return path;
    }
}
