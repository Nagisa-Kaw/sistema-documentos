using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore;

namespace SistemaDocumentos.Api.Data;

internal static class DatabaseSql
{
    // Las consultas fijas usan FROM seguido de un nombre entre acentos graves.
    // PostgreSQL califica las tablas sin depender de search_path del pooler.
    // Los argumentos siguen parametrizados por EF.
    public static FormattableString SelectSql(this ApplicationDbContext db, FormattableString sql) =>
        db.Database.IsNpgsql()
            ? FormattableStringFactory.Create(
                sql.Format.Replace("FROM `", $"FROM {PostgreSqlDbContext.Schema}.`", StringComparison.Ordinal).Replace('`', '"'),
                sql.GetArguments())
            : sql;
}
