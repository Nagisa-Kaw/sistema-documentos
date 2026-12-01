using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SistemaDocumentos.Api.Data;

namespace SistemaDocumentos.Api.Services.Documentos;

public sealed class FolioGenerator(ApplicationDbContext dbContext)
{
    public async Task<string> NextAsync(long tipoDocumentoId, string prefix, string format, DateTime issuedAt, CancellationToken cancellationToken)
    {
        FolioFormato.Validate(prefix, format);
        var connection = dbContext.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose) await connection.OpenAsync(cancellationToken);

        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = dbContext.Database.IsNpgsql()
                ? """
                INSERT INTO sistemadocs."FolioSecuencia" ("TipoDocumentoId", "Anio", "UltimoNumero")
                VALUES (@tipoDocumentoId, @anio, 1)
                ON CONFLICT ("TipoDocumentoId", "Anio") DO UPDATE
                SET "UltimoNumero" = "FolioSecuencia"."UltimoNumero" + 1
                RETURNING "UltimoNumero";
                """
                : """
                INSERT INTO `FolioSecuencia` (`TipoDocumentoId`, `Anio`, `UltimoNumero`)
                VALUES (@tipoDocumentoId, @anio, LAST_INSERT_ID(1))
                ON DUPLICATE KEY UPDATE `UltimoNumero` = LAST_INSERT_ID(`UltimoNumero` + 1);
                SELECT LAST_INSERT_ID();
                """;
            AddParameter(command, "@tipoDocumentoId", tipoDocumentoId);
            AddParameter(command, "@anio", issuedAt.Year);
            var scalar = await command.ExecuteScalarAsync(cancellationToken)
                ?? throw new InvalidOperationException("La base de datos no devolvió el número de folio reservado.");
            var number = Convert.ToInt64(scalar);
            return FolioFormato.Render(prefix, format, issuedAt.Year, number);
        }
        finally
        {
            if (shouldClose) await connection.CloseAsync();
        }
    }

    private static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
