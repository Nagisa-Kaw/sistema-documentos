using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using SistemaDocumentos.Web.Security;

var builder = WebApplication.CreateBuilder(args);
// El HttpClient interno usa tokens en URL; no registrarlos a nivel Information.
builder.Logging.AddFilter("System.Net.Http.HttpClient.ValidacionPublica", LogLevel.Warning);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<AccountCookieEvents>();
builder.Services.AddDataProtection().SetApplicationName("SistemaDocumentos");
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddCookie(IdentityConstants.ApplicationScheme, options =>
    {
        options.Cookie.Name = ".SistemaDocumentos.Auth";
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.LoginPath = "/Cuenta/Login";
        options.AccessDeniedPath = "/Cuenta/Denegado";
        options.EventsType = typeof(AccountCookieEvents);
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(WebAuthorization.CanManageUsers, policy => policy.RequireRole("Administrador"));
    options.AddPolicy(WebAuthorization.CanViewAudit, policy => policy.RequireRole("Administrador"));
    options.AddPolicy(WebAuthorization.AdminOnly, policy => policy.RequireRole("Administrador"));
    options.AddPolicy(WebAuthorization.CanManageSigners, policy => policy.RequireRole("Administrador"));
    options.AddPolicy(WebAuthorization.CanManageCatalogs, policy => policy.RequireRole("Administrador"));
    options.AddPolicy(WebAuthorization.CanManageTemplates, policy => policy.RequireRole("Administrador", "Diseñador"));
    options.AddPolicy(WebAuthorization.CanViewTemplates, policy => policy.RequireRole("Administrador", "Diseñador", "Emisor", "Consulta"));
    options.AddPolicy(WebAuthorization.CanIssueDocuments, policy => policy.RequireRole("Administrador", "Emisor"));
    options.AddPolicy(WebAuthorization.CanViewDocuments, policy => policy.RequireRole("Administrador", "Emisor", "Consulta"));
});
builder.Services.AddHttpClient("ApiAuth", (provider, client) =>
{
    var configuration = provider.GetRequiredService<IConfiguration>();
    client.BaseAddress = new Uri((configuration["Api:BaseUrl"] ?? "http://localhost:5139").TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(10);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { UseCookies = false });
builder.Services.AddHttpClient("ValidacionPublica", (provider, client) =>
{
    var configuration = provider.GetRequiredService<IConfiguration>();
    client.BaseAddress = new Uri((configuration["Api:BaseUrl"] ?? "http://localhost:5139").TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(10);
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("validacion-web", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.Use(async (context, next) =>
{
    var isPublic = context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() != null;
    if (!isPublic && context.Items["AuthUnavailable"] is true) { context.Response.StatusCode = 503; await context.Response.WriteAsync("No se puede comprobar la sesión. Intenta nuevamente."); return; }
    var accountAction = context.Request.Path.Value?.ToLowerInvariant() is "/cuenta/cambiarpassword" or "/cuenta/logout";
    if (context.User.Identity?.IsAuthenticated == true && context.Items["DebeCambiarPassword"] is true && !accountAction && !isPublic)
    { context.Response.Redirect("/Cuenta/CambiarPassword"); return; }
    await next(context);
});
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
