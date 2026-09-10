using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Models;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Services.Plantillas;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<PlantillasExceptionHandler>();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' was not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString)));

builder.Services.AddIdentityCore<ApplicationUser>()
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();
builder.Services.AddAuthorization();
builder.Services.Configure<PlantillasOptions>(builder.Configuration.GetSection(PlantillasOptions.SectionName));
builder.Services.Configure<DocumentosOptions>(builder.Configuration.GetSection(DocumentosOptions.SectionName));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUserAccessor>();
builder.Services.AddScoped<PlantillasService>();
builder.Services.AddScoped<DocumentosService>();
builder.Services.AddScoped<FolioGenerator>();
builder.Services.AddSingleton<DisenoStorage>();
builder.Services.AddSingleton<DocumentoStorage>();
builder.Services.AddSingleton<DocumentoPreparationStore>();
builder.Services.AddSingleton<DocumentoDesignResolver>();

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

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseCors("SistemaDocumentosWeb");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
