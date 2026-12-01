using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SistemaDocumentos.Api.Data.PostgreSqlMigrations
{
    /// <inheritdoc />
    public partial class InitialPostgreSql : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "sistemadocs");

            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Institucion",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CreadoEn = table.Column<DateTime>(type: "timestamp(6) with time zone", nullable: false),
                    Activa = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Institucion", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Persona",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CreadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Persona", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Recurso",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    NombreOriginal = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Uri = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Mime = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Bytes = table.Column<long>(type: "bigint", nullable: false),
                    Sha256 = table.Column<string>(type: "char(64)", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamp(6) with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Recurso", x => x.Id);
                    table.CheckConstraint("CK_Recurso_Bytes", "\"Bytes\" >= 0");
                    table.CheckConstraint("CK_Recurso_NombreOriginal", "CHAR_LENGTH(TRIM(\"NombreOriginal\")) > 0");
                    table.CheckConstraint("CK_Recurso_Uri", "CHAR_LENGTH(TRIM(\"Uri\")) > 0 AND STRPOS(\"Uri\", '?') = 0 AND STRPOS(\"Uri\", '#') = 0");
                });

            migrationBuilder.CreateTable(
                name: "Variable",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Clave = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ConfiguracionJson = table.Column<string>(type: "json", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Variable", x => x.Id);
                    table.CheckConstraint("CK_Variable_ConfiguracionJson", "\"ConfiguracionJson\" IS NULL OR json_typeof(\"ConfiguracionJson\") = 'object'");
                    table.CheckConstraint("CK_Variable_Tipo", "\"Tipo\" IN ('TEXTO','NUMERO','FECHA','BOOLEANO','IMAGEN','FIRMA','QR')");
                });

            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoleId = table.Column<string>(type: "text", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    InstitucionId = table.Column<long>(type: "bigint", nullable: true),
                    AccesoGlobalInstitucional = table.Column<bool>(type: "boolean", nullable: false),
                    DebeCambiarPassword = table.Column<bool>(type: "boolean", nullable: false),
                    CreadoEnUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UltimoAccesoUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: true),
                    SecurityStamp = table.Column<string>(type: "text", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true),
                    PhoneNumber = table.Column<string>(type: "text", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUsers_Institucion_InstitucionId",
                        column: x => x.InstitucionId,
                        principalSchema: "sistemadocs",
                        principalTable: "Institucion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TipoDocumento",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Codigo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    InstitucionId = table.Column<long>(type: "bigint", nullable: true),
                    Activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipoDocumento", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TipoDocumento_Institucion_InstitucionId",
                        column: x => x.InstitucionId,
                        principalSchema: "sistemadocs",
                        principalTable: "Institucion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PersonaVersion",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PersonaId = table.Column<long>(type: "bigint", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ApellidoPaterno = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ApellidoMaterno = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Tratamiento = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PersonaVersion", x => x.Id);
                    table.CheckConstraint("CK_PersonaVersion_Numero", "\"Numero\" > 0");
                    table.ForeignKey(
                        name: "FK_PersonaVersion_Persona_PersonaId",
                        column: x => x.PersonaId,
                        principalSchema: "sistemadocs",
                        principalTable: "Persona",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InstitucionVersion",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InstitucionId = table.Column<long>(type: "bigint", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Siglas = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Direccion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Correo = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    Telefono = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: true),
                    LogoRecursoId = table.Column<long>(type: "bigint", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "timestamp(6) with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InstitucionVersion", x => x.Id);
                    table.CheckConstraint("CK_InstitucionVersion_Numero", "\"Numero\" > 0");
                    table.ForeignKey(
                        name: "FK_InstitucionVersion_Institucion_InstitucionId",
                        column: x => x.InstitucionId,
                        principalSchema: "sistemadocs",
                        principalTable: "Institucion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_InstitucionVersion_Recurso_LogoRecursoId",
                        column: x => x.LogoRecursoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Recurso",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                schema: "sistemadocs",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    ProviderKey = table.Column<string>(type: "text", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                    UserId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                schema: "sistemadocs",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    RoleId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                schema: "sistemadocs",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Bitacora",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Resultado = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, defaultValue: "Correcto"),
                    UsuarioIdentificador = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    UsuarioId = table.Column<string>(type: "text", nullable: true),
                    Accion = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Entidad = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    EntidadId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Detalle = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IP = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    DatosAnteriores = table.Column<string>(type: "json", nullable: true),
                    DatosNuevos = table.Column<string>(type: "json", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bitacora", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bitacora_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Plantilla",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreadoPorUsuarioId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamp(6) with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Plantilla", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Plantilla_AspNetUsers_CreadoPorUsuarioId",
                        column: x => x.CreadoPorUsuarioId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FolioSecuencia",
                schema: "sistemadocs",
                columns: table => new
                {
                    TipoDocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    Anio = table.Column<int>(type: "integer", nullable: false),
                    UltimoNumero = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FolioSecuencia", x => new { x.TipoDocumentoId, x.Anio });
                    table.CheckConstraint("CK_FolioSecuencia_Anio", "\"Anio\" >= 2000");
                    table.CheckConstraint("CK_FolioSecuencia_Numero", "\"UltimoNumero\" > 0");
                    table.ForeignKey(
                        name: "FK_FolioSecuencia_TipoDocumento_TipoDocumentoId",
                        column: x => x.TipoDocumentoId,
                        principalSchema: "sistemadocs",
                        principalTable: "TipoDocumento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TipoDocumentoVersion",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TipoDocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    Nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Descripcion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Prefijo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Formato = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TipoDocumentoVersion", x => x.Id);
                    table.CheckConstraint("CK_TipoVersion_Numero", "\"Numero\" > 0");
                    table.ForeignKey(
                        name: "FK_TipoDocumentoVersion_TipoDocumento_TipoDocumentoId",
                        column: x => x.TipoDocumentoId,
                        principalSchema: "sistemadocs",
                        principalTable: "TipoDocumento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Firmante",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PersonaVersionId = table.Column<long>(type: "bigint", nullable: false),
                    InstitucionVersionId = table.Column<long>(type: "bigint", nullable: false),
                    Cargo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    Fin = table.Column<DateOnly>(type: "date", nullable: true),
                    Activo = table.Column<bool>(type: "boolean", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Firmante", x => x.Id);
                    table.CheckConstraint("CK_Firmante_Vigencia", "\"Fin\" IS NULL OR \"Fin\" >= \"Inicio\"");
                    table.ForeignKey(
                        name: "FK_Firmante_InstitucionVersion_InstitucionVersionId",
                        column: x => x.InstitucionVersionId,
                        principalSchema: "sistemadocs",
                        principalTable: "InstitucionVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Firmante_PersonaVersion_PersonaVersionId",
                        column: x => x.PersonaVersionId,
                        principalSchema: "sistemadocs",
                        principalTable: "PersonaVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlantillaVersion",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PlantillaId = table.Column<long>(type: "bigint", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    TipoDocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    InstitucionVersionId = table.Column<long>(type: "bigint", nullable: false),
                    DisenoRecursoId = table.Column<long>(type: "bigint", nullable: false),
                    AnchoPt = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    AltoPt = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    CreadoPorUsuarioId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamp(6) with time zone", nullable: false),
                    NotasCambio = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlantillaVersion", x => x.Id);
                    table.CheckConstraint("CK_PlantillaVersion_Dimensiones", "\"AnchoPt\" > 0 AND \"AltoPt\" > 0");
                    table.CheckConstraint("CK_PlantillaVersion_Numero", "\"Numero\" > 0");
                    table.ForeignKey(
                        name: "FK_PlantillaVersion_AspNetUsers_CreadoPorUsuarioId",
                        column: x => x.CreadoPorUsuarioId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantillaVersion_InstitucionVersion_InstitucionVersionId",
                        column: x => x.InstitucionVersionId,
                        principalSchema: "sistemadocs",
                        principalTable: "InstitucionVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantillaVersion_Plantilla_PlantillaId",
                        column: x => x.PlantillaId,
                        principalSchema: "sistemadocs",
                        principalTable: "Plantilla",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantillaVersion_Recurso_DisenoRecursoId",
                        column: x => x.DisenoRecursoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Recurso",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantillaVersion_TipoDocumento_TipoDocumentoId",
                        column: x => x.TipoDocumentoId,
                        principalSchema: "sistemadocs",
                        principalTable: "TipoDocumento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Firma",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FirmanteId = table.Column<long>(type: "bigint", nullable: false),
                    Numero = table.Column<int>(type: "integer", nullable: false),
                    RecursoId = table.Column<long>(type: "bigint", nullable: false),
                    SelloRecursoId = table.Column<long>(type: "bigint", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Firma", x => x.Id);
                    table.CheckConstraint("CK_Firma_Numero", "\"Numero\" > 0");
                    table.ForeignKey(
                        name: "FK_Firma_Firmante_FirmanteId",
                        column: x => x.FirmanteId,
                        principalSchema: "sistemadocs",
                        principalTable: "Firmante",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Firma_Recurso_RecursoId",
                        column: x => x.RecursoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Recurso",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Firma_Recurso_SelloRecursoId",
                        column: x => x.SelloRecursoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Recurso",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlantillaVariable",
                schema: "sistemadocs",
                columns: table => new
                {
                    PlantillaVersionId = table.Column<long>(type: "bigint", nullable: false),
                    VariableId = table.Column<long>(type: "bigint", nullable: false),
                    Obligatoria = table.Column<bool>(type: "boolean", nullable: false),
                    ValorPredeterminado = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlantillaVariable", x => new { x.PlantillaVersionId, x.VariableId });
                    table.ForeignKey(
                        name: "FK_PlantillaVariable_PlantillaVersion_PlantillaVersionId",
                        column: x => x.PlantillaVersionId,
                        principalSchema: "sistemadocs",
                        principalTable: "PlantillaVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantillaVariable_Variable_VariableId",
                        column: x => x.VariableId,
                        principalSchema: "sistemadocs",
                        principalTable: "Variable",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PublicacionPlantilla",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TipoDocumentoVersionId = table.Column<long>(type: "bigint", nullable: false),
                    PlantillaVersionId = table.Column<long>(type: "bigint", nullable: false),
                    PublicadoPorUsuarioId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    PublicadaEn = table.Column<DateTime>(type: "timestamp(6) with time zone", nullable: false),
                    Activa = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PublicacionPlantilla", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PublicacionPlantilla_AspNetUsers_PublicadoPorUsuarioId",
                        column: x => x.PublicadoPorUsuarioId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PublicacionPlantilla_PlantillaVersion_PlantillaVersionId",
                        column: x => x.PlantillaVersionId,
                        principalSchema: "sistemadocs",
                        principalTable: "PlantillaVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PublicacionPlantilla_TipoDocumentoVersion_TipoDocumentoVers~",
                        column: x => x.TipoDocumentoVersionId,
                        principalSchema: "sistemadocs",
                        principalTable: "TipoDocumentoVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PlantillaFirmante",
                schema: "sistemadocs",
                columns: table => new
                {
                    PlantillaVersionId = table.Column<long>(type: "bigint", nullable: false),
                    Marcador = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    FirmaId = table.Column<long>(type: "bigint", nullable: false),
                    Orden = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlantillaFirmante", x => new { x.PlantillaVersionId, x.Marcador });
                    table.ForeignKey(
                        name: "FK_PlantillaFirmante_Firma_FirmaId",
                        column: x => x.FirmaId,
                        principalSchema: "sistemadocs",
                        principalTable: "Firma",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PlantillaFirmante_PlantillaVersion_PlantillaVersionId",
                        column: x => x.PlantillaVersionId,
                        principalSchema: "sistemadocs",
                        principalTable: "PlantillaVersion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Documento",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    InstitucionId = table.Column<long>(type: "bigint", nullable: true),
                    PublicacionPlantillaId = table.Column<long>(type: "bigint", nullable: false),
                    CreadoPorUsuarioId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamp(6) with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Documento", x => x.Id);
                    table.CheckConstraint("CK_Documento_Estado", "\"Estado\" IN ('VIGENTE','VENCIDO','CANCELADO','REVOCADO')");
                    table.ForeignKey(
                        name: "FK_Documento_AspNetUsers_CreadoPorUsuarioId",
                        column: x => x.CreadoPorUsuarioId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Documento_Institucion_InstitucionId",
                        column: x => x.InstitucionId,
                        principalSchema: "sistemadocs",
                        principalTable: "Institucion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Documento_PublicacionPlantilla_PublicacionPlantillaId",
                        column: x => x.PublicacionPlantillaId,
                        principalSchema: "sistemadocs",
                        principalTable: "PublicacionPlantilla",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Lote",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PublicacionPlantillaId = table.Column<long>(type: "bigint", nullable: false),
                    CreadoPorUsuarioId = table.Column<string>(type: "text", nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IniciadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FinalizadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Estado = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    SolicitudHash = table.Column<string>(type: "char(64)", nullable: false),
                    UltimaAsignacionEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ArchivoNombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ArchivoSha256 = table.Column<string>(type: "char(64)", nullable: true),
                    ArchivoBytes = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lote", x => x.Id);
                    table.CheckConstraint("CK_Lote_Estado", "\"Estado\" IN ('Preparado','Procesando','Pausado','Cancelado','Completado','CompletadoConErrores','Fallido')");
                    table.ForeignKey(
                        name: "FK_Lote_AspNetUsers_CreadoPorUsuarioId",
                        column: x => x.CreadoPorUsuarioId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Lote_PublicacionPlantilla_PublicacionPlantillaId",
                        column: x => x.PublicacionPlantillaId,
                        principalSchema: "sistemadocs",
                        principalTable: "PublicacionPlantilla",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentoDato",
                schema: "sistemadocs",
                columns: table => new
                {
                    DocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    VariableId = table.Column<long>(type: "bigint", nullable: false),
                    Valor = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentoDato", x => new { x.DocumentoId, x.VariableId });
                    table.ForeignKey(
                        name: "FK_DocumentoDato_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DocumentoDato_Variable_VariableId",
                        column: x => x.VariableId,
                        principalSchema: "sistemadocs",
                        principalTable: "Variable",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentoEstadoHistorial",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    EstadoAnterior = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EstadoNuevo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Motivo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Observacion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CambiadoPorUsuarioId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    CambiadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentoEstadoHistorial", x => x.Id);
                    table.CheckConstraint("CK_Historial_Transicion", "\"EstadoAnterior\" = 'Vigente' AND \"EstadoNuevo\" IN ('Cancelado','Revocado')");
                    table.ForeignKey(
                        name: "FK_DocumentoEstadoHistorial_AspNetUsers_CambiadoPorUsuarioId",
                        column: x => x.CambiadoPorUsuarioId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentoEstadoHistorial_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentoFirma",
                schema: "sistemadocs",
                columns: table => new
                {
                    DocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    Marcador = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    FirmaId = table.Column<long>(type: "bigint", nullable: false),
                    Orden = table.Column<int>(type: "integer", nullable: false),
                    AplicadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentoFirma", x => new { x.DocumentoId, x.Marcador });
                    table.CheckConstraint("CK_DocumentoFirma_Orden", "\"Orden\" > 0");
                    table.ForeignKey(
                        name: "FK_DocumentoFirma_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentoFirma_Firma_FirmaId",
                        column: x => x.FirmaId,
                        principalSchema: "sistemadocs",
                        principalTable: "Firma",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentoOperacion",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InstitucionId = table.Column<long>(type: "bigint", nullable: true),
                    UsuarioId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    PreparacionProtegida = table.Column<string>(type: "text", nullable: false),
                    Huella = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamp(6) with time zone", nullable: false),
                    ExpiraEn = table.Column<DateTime>(type: "timestamp(6) with time zone", nullable: false),
                    Estado = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    DocumentoId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentoOperacion", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DocumentoOperacion_AspNetUsers_UsuarioId",
                        column: x => x.UsuarioId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentoOperacion_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentoOperacion_Institucion_InstitucionId",
                        column: x => x.InstitucionId,
                        principalSchema: "sistemadocs",
                        principalTable: "Institucion",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DocumentoRelacion",
                schema: "sistemadocs",
                columns: table => new
                {
                    DocumentoOrigenId = table.Column<long>(type: "bigint", nullable: false),
                    DocumentoDestinoId = table.Column<long>(type: "bigint", nullable: false),
                    TipoRelacion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreadoPorUsuarioId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentoRelacion", x => x.DocumentoOrigenId);
                    table.CheckConstraint("CK_Relacion_Distintos", "\"DocumentoOrigenId\" <> \"DocumentoDestinoId\"");
                    table.ForeignKey(
                        name: "FK_DocumentoRelacion_AspNetUsers_CreadoPorUsuarioId",
                        column: x => x.CreadoPorUsuarioId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentoRelacion_Documento_DocumentoDestinoId",
                        column: x => x.DocumentoDestinoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DocumentoRelacion_Documento_DocumentoOrigenId",
                        column: x => x.DocumentoOrigenId,
                        principalSchema: "sistemadocs",
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EmisionDocumento",
                schema: "sistemadocs",
                columns: table => new
                {
                    DocumentoId = table.Column<long>(type: "bigint", nullable: false),
                    Folio = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    CodigoValidacion = table.Column<string>(type: "char(48)", nullable: false),
                    TokenQr = table.Column<string>(type: "char(64)", nullable: false),
                    EmitidoEn = table.Column<DateTime>(type: "timestamp(6) with time zone", nullable: false),
                    VenceEl = table.Column<DateTime>(type: "timestamp(6) with time zone", nullable: true),
                    PdfRecursoId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmisionDocumento", x => x.DocumentoId);
                    table.ForeignKey(
                        name: "FK_EmisionDocumento_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EmisionDocumento_Recurso_PdfRecursoId",
                        column: x => x.PdfRecursoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Recurso",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReemisionSolicitud",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocumentoOrigenId = table.Column<long>(type: "bigint", nullable: false),
                    CreadoPorUsuarioId = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    SolicitudHash = table.Column<string>(type: "char(64)", nullable: false),
                    CancelarOriginal = table.Column<bool>(type: "boolean", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Observacion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    PreparacionJson = table.Column<string>(type: "json", nullable: true),
                    CreadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiraEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DocumentoDestinoId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReemisionSolicitud", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReemisionSolicitud_AspNetUsers_CreadoPorUsuarioId",
                        column: x => x.CreadoPorUsuarioId,
                        principalSchema: "sistemadocs",
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReemisionSolicitud_Documento_DocumentoDestinoId",
                        column: x => x.DocumentoDestinoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReemisionSolicitud_Documento_DocumentoOrigenId",
                        column: x => x.DocumentoOrigenId,
                        principalSchema: "sistemadocs",
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Validacion",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DocumentoId = table.Column<long>(type: "bigint", nullable: true),
                    ConsultadoEn = table.Column<DateTime>(type: "timestamp(6) with time zone", nullable: false),
                    Resultado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Metodo = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    IdentificadorHash = table.Column<string>(type: "char(64)", nullable: false),
                    Ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Validacion", x => x.Id);
                    table.CheckConstraint("CK_Validacion_Resultado", "\"Resultado\" IN ('VALIDO','VENCIDO','CANCELADO','REVOCADO','NOENCONTRADO')");
                    table.ForeignKey(
                        name: "FK_Validacion_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LoteDetalle",
                schema: "sistemadocs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LoteId = table.Column<Guid>(type: "uuid", nullable: false),
                    Fila = table.Column<int>(type: "integer", nullable: false),
                    Estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    DocumentoId = table.Column<long>(type: "bigint", nullable: true),
                    ValoresJson = table.Column<string>(type: "json", nullable: false),
                    PreparacionJson = table.Column<string>(type: "json", nullable: true),
                    ProcesamientoToken = table.Column<Guid>(type: "uuid", nullable: true),
                    LeaseHasta = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ProximoIntentoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IniciadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FinalizadoEn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Intentos = table.Column<int>(type: "integer", nullable: false),
                    Reintentable = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LoteDetalle", x => x.Id);
                    table.CheckConstraint("CK_LoteDetalle_Estado", "\"Estado\" IN ('Pendiente','Procesando','Exitoso','Invalido','Fallido','Cancelado')");
                    table.ForeignKey(
                        name: "FK_LoteDetalle_Documento_DocumentoId",
                        column: x => x.DocumentoId,
                        principalSchema: "sistemadocs",
                        principalTable: "Documento",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LoteDetalle_Lote_LoteId",
                        column: x => x.LoteId,
                        principalSchema: "sistemadocs",
                        principalTable: "Lote",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "sistemadocs",
                table: "AspNetUsers",
                columns: new[] { "Id", "AccesoGlobalInstitucional", "AccessFailedCount", "ConcurrencyStamp", "CreadoEnUtc", "DebeCambiarPassword", "Email", "EmailConfirmed", "InstitucionId", "LockoutEnabled", "LockoutEnd", "NormalizedEmail", "NormalizedUserName", "PasswordHash", "PhoneNumber", "PhoneNumberConfirmed", "SecurityStamp", "TwoFactorEnabled", "UltimoAccesoUtc", "UserName" },
                values: new object[] { "plantillas-integration-system", false, 0, "plantillas-integration-concurrency-stamp", null, false, null, false, null, true, null, null, "INTEGRACION.PLANTILLAS", null, null, false, "plantillas-integration-security-stamp", false, null, "integracion.plantillas" });

            migrationBuilder.InsertData(
                schema: "sistemadocs",
                table: "Institucion",
                columns: new[] { "Id", "Activa", "CreadoEn" },
                values: new object[] { 1L, true, new DateTime(2026, 9, 8, 0, 0, 0, 0, DateTimeKind.Utc) });

            migrationBuilder.InsertData(
                schema: "sistemadocs",
                table: "TipoDocumento",
                columns: new[] { "Id", "Activo", "Codigo", "InstitucionId" },
                values: new object[] { 1L, true, "CONSTANCIA", null });

            migrationBuilder.InsertData(
                schema: "sistemadocs",
                table: "Variable",
                columns: new[] { "Id", "Clave", "ConfiguracionJson", "Descripcion", "Tipo" },
                values: new object[,]
                {
                    { 1L, "NOMBRE", null, "Nombre de la persona.", "TEXTO" },
                    { 2L, "CURSO", null, "Nombre del curso.", "TEXTO" },
                    { 3L, "FECHA", null, "Fecha del documento.", "FECHA" },
                    { 4L, "FOLIO", null, "Folio del documento.", "TEXTO" },
                    { 5L, "NUMERO_DOCUMENTO", null, "Número institucional del documento.", "TEXTO" },
                    { 6L, "QR", null, "Contenido verificable del código QR.", "QR" },
                    { 7L, "INSTITUCION", null, "Nombre institucional histórico de la publicación (automático).", "TEXTO" },
                    { 8L, "SIGLAS_INSTITUCION", null, "Siglas institucionales de la publicación (automático).", "TEXTO" },
                    { 9L, "TIPO_DOCUMENTO", null, "Nombre del tipo fijado en la publicación (automático).", "TEXTO" }
                });

            migrationBuilder.InsertData(
                schema: "sistemadocs",
                table: "InstitucionVersion",
                columns: new[] { "Id", "Correo", "CreadoEn", "Direccion", "InstitucionId", "LogoRecursoId", "Nombre", "Numero", "Siglas", "Telefono" },
                values: new object[] { 1L, null, new DateTime(2026, 9, 8, 0, 0, 0, 0, DateTimeKind.Utc), null, 1L, null, "Institución por configurar", 1, "LOCAL", null });

            migrationBuilder.InsertData(
                schema: "sistemadocs",
                table: "TipoDocumentoVersion",
                columns: new[] { "Id", "CreadoEn", "Descripcion", "Formato", "Nombre", "Numero", "Prefijo", "TipoDocumentoId" },
                values: new object[] { 1L, new DateTime(2026, 9, 8, 0, 0, 0, 0, DateTimeKind.Utc), "Catálogo inicial para el editor de plantillas.", "{PREFIJO}-{AAAA}-{CONSECUTIVO:6}", "Constancia", 1, "CONSTANCIA", 1L });

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                schema: "sistemadocs",
                table: "AspNetRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                schema: "sistemadocs",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                schema: "sistemadocs",
                table: "AspNetUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                schema: "sistemadocs",
                table: "AspNetUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                schema: "sistemadocs",
                table: "AspNetUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                schema: "sistemadocs",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUsers_InstitucionId",
                schema: "sistemadocs",
                table: "AspNetUsers",
                column: "InstitucionId");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                schema: "sistemadocs",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bitacora_CreadoEn_Id",
                schema: "sistemadocs",
                table: "Bitacora",
                columns: new[] { "CreadoEn", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Bitacora_Entidad_EntidadId_CreadoEn",
                schema: "sistemadocs",
                table: "Bitacora",
                columns: new[] { "Entidad", "EntidadId", "CreadoEn" });

            migrationBuilder.CreateIndex(
                name: "IX_Bitacora_UsuarioId_CreadoEn_Id",
                schema: "sistemadocs",
                table: "Bitacora",
                columns: new[] { "UsuarioId", "CreadoEn", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_Documento_CreadoEn",
                schema: "sistemadocs",
                table: "Documento",
                column: "CreadoEn");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_CreadoPorUsuarioId",
                schema: "sistemadocs",
                table: "Documento",
                column: "CreadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_InstitucionId",
                schema: "sistemadocs",
                table: "Documento",
                column: "InstitucionId");

            migrationBuilder.CreateIndex(
                name: "IX_Documento_PublicacionPlantillaId",
                schema: "sistemadocs",
                table: "Documento",
                column: "PublicacionPlantillaId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoDato_VariableId",
                schema: "sistemadocs",
                table: "DocumentoDato",
                column: "VariableId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoEstadoHistorial_CambiadoPorUsuarioId",
                schema: "sistemadocs",
                table: "DocumentoEstadoHistorial",
                column: "CambiadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoEstadoHistorial_DocumentoId",
                schema: "sistemadocs",
                table: "DocumentoEstadoHistorial",
                column: "DocumentoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoFirma_DocumentoId_Orden",
                schema: "sistemadocs",
                table: "DocumentoFirma",
                columns: new[] { "DocumentoId", "Orden" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoFirma_FirmaId",
                schema: "sistemadocs",
                table: "DocumentoFirma",
                column: "FirmaId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoOperacion_DocumentoId",
                schema: "sistemadocs",
                table: "DocumentoOperacion",
                column: "DocumentoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoOperacion_InstitucionId",
                schema: "sistemadocs",
                table: "DocumentoOperacion",
                column: "InstitucionId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoOperacion_UsuarioId_Estado",
                schema: "sistemadocs",
                table: "DocumentoOperacion",
                columns: new[] { "UsuarioId", "Estado" });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoRelacion_CreadoPorUsuarioId",
                schema: "sistemadocs",
                table: "DocumentoRelacion",
                column: "CreadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_DocumentoRelacion_DocumentoDestinoId",
                schema: "sistemadocs",
                table: "DocumentoRelacion",
                column: "DocumentoDestinoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmisionDocumento_CodigoValidacion",
                schema: "sistemadocs",
                table: "EmisionDocumento",
                column: "CodigoValidacion",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmisionDocumento_EmitidoEn_DocumentoId",
                schema: "sistemadocs",
                table: "EmisionDocumento",
                columns: new[] { "EmitidoEn", "DocumentoId" });

            migrationBuilder.CreateIndex(
                name: "IX_EmisionDocumento_Folio",
                schema: "sistemadocs",
                table: "EmisionDocumento",
                column: "Folio",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmisionDocumento_PdfRecursoId",
                schema: "sistemadocs",
                table: "EmisionDocumento",
                column: "PdfRecursoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EmisionDocumento_TokenQr",
                schema: "sistemadocs",
                table: "EmisionDocumento",
                column: "TokenQr",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Firma_FirmanteId_Numero",
                schema: "sistemadocs",
                table: "Firma",
                columns: new[] { "FirmanteId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Firma_RecursoId",
                schema: "sistemadocs",
                table: "Firma",
                column: "RecursoId");

            migrationBuilder.CreateIndex(
                name: "IX_Firma_SelloRecursoId",
                schema: "sistemadocs",
                table: "Firma",
                column: "SelloRecursoId");

            migrationBuilder.CreateIndex(
                name: "IX_Firmante_InstitucionVersionId",
                schema: "sistemadocs",
                table: "Firmante",
                column: "InstitucionVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_Firmante_PersonaVersionId",
                schema: "sistemadocs",
                table: "Firmante",
                column: "PersonaVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_InstitucionVersion_InstitucionId_Numero",
                schema: "sistemadocs",
                table: "InstitucionVersion",
                columns: new[] { "InstitucionId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InstitucionVersion_LogoRecursoId",
                schema: "sistemadocs",
                table: "InstitucionVersion",
                column: "LogoRecursoId");

            migrationBuilder.CreateIndex(
                name: "IX_Lote_CreadoPorUsuarioId_CreadoEn",
                schema: "sistemadocs",
                table: "Lote",
                columns: new[] { "CreadoPorUsuarioId", "CreadoEn" });

            migrationBuilder.CreateIndex(
                name: "IX_Lote_Estado_UltimaAsignacionEn",
                schema: "sistemadocs",
                table: "Lote",
                columns: new[] { "Estado", "UltimaAsignacionEn" });

            migrationBuilder.CreateIndex(
                name: "IX_Lote_PublicacionPlantillaId",
                schema: "sistemadocs",
                table: "Lote",
                column: "PublicacionPlantillaId");

            migrationBuilder.CreateIndex(
                name: "IX_LoteDetalle_DocumentoId",
                schema: "sistemadocs",
                table: "LoteDetalle",
                column: "DocumentoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LoteDetalle_LoteId_Estado_LeaseHasta",
                schema: "sistemadocs",
                table: "LoteDetalle",
                columns: new[] { "LoteId", "Estado", "LeaseHasta" });

            migrationBuilder.CreateIndex(
                name: "IX_LoteDetalle_LoteId_Fila",
                schema: "sistemadocs",
                table: "LoteDetalle",
                columns: new[] { "LoteId", "Fila" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PersonaVersion_PersonaId_Numero",
                schema: "sistemadocs",
                table: "PersonaVersion",
                columns: new[] { "PersonaId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Plantilla_CreadoEn",
                schema: "sistemadocs",
                table: "Plantilla",
                column: "CreadoEn");

            migrationBuilder.CreateIndex(
                name: "IX_Plantilla_CreadoPorUsuarioId",
                schema: "sistemadocs",
                table: "Plantilla",
                column: "CreadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaFirmante_FirmaId",
                schema: "sistemadocs",
                table: "PlantillaFirmante",
                column: "FirmaId");

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaFirmante_PlantillaVersionId_Orden",
                schema: "sistemadocs",
                table: "PlantillaFirmante",
                columns: new[] { "PlantillaVersionId", "Orden" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaVariable_VariableId",
                schema: "sistemadocs",
                table: "PlantillaVariable",
                column: "VariableId");

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaVersion_CreadoPorUsuarioId",
                schema: "sistemadocs",
                table: "PlantillaVersion",
                column: "CreadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaVersion_DisenoRecursoId",
                schema: "sistemadocs",
                table: "PlantillaVersion",
                column: "DisenoRecursoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaVersion_InstitucionVersionId",
                schema: "sistemadocs",
                table: "PlantillaVersion",
                column: "InstitucionVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaVersion_PlantillaId_Numero",
                schema: "sistemadocs",
                table: "PlantillaVersion",
                columns: new[] { "PlantillaId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlantillaVersion_TipoDocumentoId",
                schema: "sistemadocs",
                table: "PlantillaVersion",
                column: "TipoDocumentoId");

            migrationBuilder.CreateIndex(
                name: "IX_PublicacionPlantilla_PlantillaVersionId",
                schema: "sistemadocs",
                table: "PublicacionPlantilla",
                column: "PlantillaVersionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PublicacionPlantilla_PublicadoPorUsuarioId",
                schema: "sistemadocs",
                table: "PublicacionPlantilla",
                column: "PublicadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_PublicacionPlantilla_TipoDocumentoVersionId",
                schema: "sistemadocs",
                table: "PublicacionPlantilla",
                column: "TipoDocumentoVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_Recurso_Uri",
                schema: "sistemadocs",
                table: "Recurso",
                column: "Uri",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReemisionSolicitud_CreadoPorUsuarioId",
                schema: "sistemadocs",
                table: "ReemisionSolicitud",
                column: "CreadoPorUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_ReemisionSolicitud_DocumentoDestinoId",
                schema: "sistemadocs",
                table: "ReemisionSolicitud",
                column: "DocumentoDestinoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReemisionSolicitud_DocumentoOrigenId",
                schema: "sistemadocs",
                table: "ReemisionSolicitud",
                column: "DocumentoOrigenId");

            migrationBuilder.CreateIndex(
                name: "IX_TipoDocumento_Codigo",
                schema: "sistemadocs",
                table: "TipoDocumento",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TipoDocumento_InstitucionId",
                schema: "sistemadocs",
                table: "TipoDocumento",
                column: "InstitucionId");

            migrationBuilder.CreateIndex(
                name: "IX_TipoDocumentoVersion_Prefijo",
                schema: "sistemadocs",
                table: "TipoDocumentoVersion",
                column: "Prefijo");

            migrationBuilder.CreateIndex(
                name: "IX_TipoDocumentoVersion_TipoDocumentoId_Numero",
                schema: "sistemadocs",
                table: "TipoDocumentoVersion",
                columns: new[] { "TipoDocumentoId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Validacion_ConsultadoEn",
                schema: "sistemadocs",
                table: "Validacion",
                column: "ConsultadoEn");

            migrationBuilder.CreateIndex(
                name: "IX_Validacion_DocumentoId",
                schema: "sistemadocs",
                table: "Validacion",
                column: "DocumentoId");

            migrationBuilder.CreateIndex(
                name: "IX_Validacion_IdentificadorHash",
                schema: "sistemadocs",
                table: "Validacion",
                column: "IdentificadorHash");

            migrationBuilder.CreateIndex(
                name: "IX_Variable_Clave",
                schema: "sistemadocs",
                table: "Variable",
                column: "Clave",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AspNetRoleClaims",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "AspNetUserClaims",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "AspNetUserLogins",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "AspNetUserRoles",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "AspNetUserTokens",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "Bitacora",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "DocumentoDato",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "DocumentoEstadoHistorial",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "DocumentoFirma",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "DocumentoOperacion",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "DocumentoRelacion",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "EmisionDocumento",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "FolioSecuencia",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "LoteDetalle",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "PlantillaFirmante",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "PlantillaVariable",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "ReemisionSolicitud",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "Validacion",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "AspNetRoles",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "Lote",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "Firma",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "Variable",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "Documento",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "Firmante",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "PublicacionPlantilla",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "PersonaVersion",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "PlantillaVersion",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "TipoDocumentoVersion",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "Persona",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "InstitucionVersion",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "Plantilla",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "TipoDocumento",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "Recurso",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "AspNetUsers",
                schema: "sistemadocs");

            migrationBuilder.DropTable(
                name: "Institucion",
                schema: "sistemadocs");
        }
    }
}
