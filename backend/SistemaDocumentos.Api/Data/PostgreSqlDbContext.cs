using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using SistemaDocumentos.Api.Data.Configurations;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Security;

namespace SistemaDocumentos.Api.Data;

public sealed class PostgreSqlDbContext(DbContextOptions<PostgreSqlDbContext> options,
    InstitutionAccessScope? institutionAccess = null) : ApplicationDbContext(options, institutionAccess)
{
    public const string Schema = "sistemadocs";

    internal static void Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString, postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", Schema));

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);

        foreach (var entity in builder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetDeclaredProperties())
            {
                var mysqlType = property.FindAnnotation("Relational:ColumnType")?.Value as string;
                switch (mysqlType)
                {
                    case "datetime(6)": property.SetColumnType("timestamp(6) with time zone"); break;
                    case "longtext": property.SetColumnType("text"); break;
                    case "char(36)" when property.ClrType == typeof(Guid): property.SetColumnType("uuid"); break;
                }
            }
            foreach (var check in entity.GetDeclaredCheckConstraints().ToArray())
            {
                var sql = check.Sql.Replace('`', '"')
                    .Replace("LOCATE('?', \"Uri\")", "STRPOS(\"Uri\", '?')")
                    .Replace("LOCATE('#', \"Uri\")", "STRPOS(\"Uri\", '#')")
                    .Replace("JSON_TYPE(\"ConfiguracionJson\") = 'OBJECT'", "json_typeof(\"ConfiguracionJson\") = 'object'");
                var name = check.ModelName;
                entity.RemoveCheckConstraint(name);
                entity.AddCheckConstraint(name, sql);
            }
        }

        // En MySQL esta fila de catálogo se creó mediante una migración histórica de datos.
        builder.Entity<TipoDocumentoVersion>().HasData(new TipoDocumentoVersion
        {
            Id = 1, TipoDocumentoId = 1, Numero = 1, Nombre = "Constancia",
            Descripcion = "Catálogo inicial para el editor de plantillas.", Prefijo = "CONSTANCIA",
            Formato = "{PREFIJO}-{AAAA}-{CONSECUTIVO:6}", CreadoEn = PlantillasSeed.SeedDate
        });
    }
}

public sealed class PostgreSqlDesignTimeFactory : IDesignTimeDbContextFactory<PostgreSqlDbContext>
{
    public PostgreSqlDbContext CreateDbContext(string[] args)
    {
        // El CLI genera/valida el modelo sin acceso a ninguna base. Para aplicarlo, usar la API.
        var options = new DbContextOptionsBuilder<PostgreSqlDbContext>();
        PostgreSqlDbContext.Configure(options, "Host=127.0.0.1;Port=1;Database=sistemadocs_model;Username=design");
        return new(options.Options);
    }
}
