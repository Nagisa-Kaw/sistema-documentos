namespace SistemaDocumentos.Hosting;

public sealed class SecurityOptions
{
    public int CookieHours { get; set; } = 8;
    public bool SlidingExpiration { get; set; } = true;
}
public sealed class ProxyOptions
{
    public string[] KnownProxies { get; set; } = [];
    public string[] KnownNetworks { get; set; } = [];
    public int ForwardLimit { get; set; } = 1;
}
public sealed class KeyRingOptions
{
    public string KeysPath { get; set; } = "";
    public string ProtectionMode { get; set; } = "";
    public string CertificateThumbprint { get; set; } = "";
}
public sealed class TrafficOptions
{
    public int LoginPerMinute { get; set; } = 10;
    public int ValidationPerMinute { get; set; } = 30;
    // La API recibe las consultas públicas del proxy Web; no equivale a confiar en X-Forwarded-For.
    public int ApiValidationPerMinute { get; set; } = 300;
    public int HealthPerMinute { get; set; } = 60;
}
public sealed class ApiEndpointOptions
{
    public string BaseUrl { get; set; } = "";
}
public sealed class UploadOptions
{
    public const int ExcelBytes = 5 * 1024 * 1024;
    public const int PdfBytes = 25 * 1024 * 1024;
    public const int ImageBytes = 2 * 1024 * 1024;
    public const int EditorImageBytes = 5 * 1024 * 1024;
    public const int ExcelRows = 2000;
    public long RequestBytes { get; set; } = 36 * 1024 * 1024;
    public long MultipartBytes { get; set; } = 6 * 1024 * 1024;
}
