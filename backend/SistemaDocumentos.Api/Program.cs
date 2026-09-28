using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;
using SistemaDocumentos.Api.Security;
using SistemaDocumentos.Api.Services.Firmantes;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);
// Las rutas de validación contienen tokens: no registrarlas en el log HTTP de Information.
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.AspNetCore.Routing.EndpointMiddleware", LogLevel.Warning);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddDataProtection().SetApplicationName("SistemaDocumentos");
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<PlantillasExceptionHandler>();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddRoles<IdentityRole>()
    .AddSignInManager()
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
builder.Services.Configure<CookieAuthenticationOptions>(IdentityConstants.ApplicationScheme, options =>
{
    options.Cookie.Name = ".SistemaDocumentos.Auth";
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(DocumentAuthorization.CanManageDocumentStatus, policy => policy.RequireRole(DocumentAuthorization.Administrador));
    options.AddPolicy(DocumentAuthorization.CanManageCatalogs, policy => policy.RequireRole(DocumentAuthorization.Administrador));
    options.AddPolicy(DocumentAuthorization.CanManageSigners, policy => policy.RequireRole(DocumentAuthorization.Administrador));
    options.AddPolicy(DocumentAuthorization.CanSelectSigners, policy => policy.RequireRole(DocumentAuthorization.Administrador, DocumentAuthorization.Disenador, DocumentAuthorization.Emisor));
    options.AddPolicy(DocumentAuthorization.AdminOnly,
        policy => policy.RequireRole(DocumentAuthorization.Administrador));
    options.AddPolicy(DocumentAuthorization.CanManageTemplates,
        policy => policy.RequireRole(DocumentAuthorization.Administrador, DocumentAuthorization.Disenador));
    options.AddPolicy(DocumentAuthorization.CanViewTemplates,
        policy => policy.RequireRole(DocumentAuthorization.Administrador, DocumentAuthorization.Disenador,
            DocumentAuthorization.Emisor, DocumentAuthorization.Consulta));
    options.AddPolicy(DocumentAuthorization.CanIssueDocuments,
        policy => policy.RequireRole(DocumentAuthorization.Administrador, DocumentAuthorization.Emisor));
    options.AddPolicy(DocumentAuthorization.CanViewDocuments,
        policy => policy.RequireRole(DocumentAuthorization.Administrador, DocumentAuthorization.Emisor,
            DocumentAuthorization.Consulta));
});
builder.Services.Configure<PlantillasOptions>(builder.Configuration.GetSection(PlantillasOptions.SectionName));
builder.Services.Configure<DocumentosOptions>(builder.Configuration.GetSection(DocumentosOptions.SectionName));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUserAccessor>();
builder.Services.AddScoped<PlantillasService>();
builder.Services.AddScoped<DocumentosService>();
builder.Services.AddScoped<DocumentoCicloVidaService>();
builder.Services.AddScoped<CatalogosService>();
builder.Services.AddScoped<InstitucionLogoStorage>();
builder.Services.AddScoped<LotesService>();
builder.Services.AddScoped<FirmantesService>();
builder.Services.AddScoped<FirmanteDesignResolver>();
builder.Services.AddSingleton<FirmaStorage>();
builder.Services.AddSingleton<ExcelImportStore>();
builder.Services.AddHostedService(provider => provider.GetRequiredService<ExcelImportStore>());
builder.Services.AddScoped<ValidacionDocumentosService>();
builder.Services.AddScoped<FolioGenerator>();
builder.Services.AddSingleton<DisenoStorage>();
builder.Services.AddSingleton<DocumentoStorage>();
builder.Services.AddSingleton<DocumentoPreparationStore>();
builder.Services.AddSingleton<DocumentoDesignResolver>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("validacion-publica", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            _ => new FixedWindowRateLimiterOptions
            {
                // La Web actúa como proxy local y aplica su propio límite por visitante.
                PermitLimit = context.Connection.RemoteIpAddress is { } address &&
                    System.Net.IPAddress.IsLoopback(address) ? 300 : 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    options.AddPolicy("auth-login", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = System.Net.IPAddress.IsLoopback(context.Connection.RemoteIpAddress ?? System.Net.IPAddress.None) ? 100 : 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy("SistemaDocumentosWeb", policy =>
{
    if (allowedOrigins.Length > 0)
    {
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials();
    }
}));

var app = builder.Build();
app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    await DevelopmentIdentitySeeder.SeedAsync(app.Services, app.Configuration);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().RequireAuthorization(DocumentAuthorization.AdminOnly);
}

app.UseHttpsRedirection();

app.UseRouting();
app.UseCors("SistemaDocumentosWeb");
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<CicloVidaAuditMiddleware>();
app.UseAuthorization();
// El encabezado personalizado + CORS impide POST de formularios externos con la cookie de Identity.
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    var isAdministrativeWrite = !HttpMethods.IsGet(context.Request.Method) &&
        !HttpMethods.IsHead(context.Request.Method) &&
        !HttpMethods.IsOptions(context.Request.Method) &&
        (path.StartsWithSegments("/api/instituciones") || path.StartsWithSegments("/api/tipos-documento") || path.StartsWithSegments("/api/firmantes") || path.StartsWithSegments("/api/plantillas") || path.StartsWithSegments("/api/documentos") ||
         path.Equals("/api/auth/logout", StringComparison.OrdinalIgnoreCase));
    if (isAdministrativeWrite && context.Request.Headers["X-SistemaDocs-Request"] != "1")
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    await next(context);
});

app.MapControllers();

app.Run();
