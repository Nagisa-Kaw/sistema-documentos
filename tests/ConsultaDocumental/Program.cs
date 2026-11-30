using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SistemaDocumentos.Api.Contracts;
using SistemaDocumentos.Api.Data;
using SistemaDocumentos.Api.Services.Documentos;
using SistemaDocumentos.Api.Models.Documentos;
using SistemaDocumentos.Api.Models.Plantillas;
using SistemaDocumentos.Api.Models.Firmantes;
using SistemaDocumentos.Api.Data.Configurations;

var output = Path.GetFullPath(args[0]);
var connection = Environment.GetEnvironmentVariable("QA_CONNECTION") ?? throw new Exception("Conexión QA requerida en entorno, no argumentos");
var commands = new List<string>();
using var db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseMySql(connection, new MySqlServerVersion(new Version(8,0,0)))
    .LogTo(line => commands.Add(line), [Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.CommandExecuted]).Options);
var options = Options.Create(new ConsultaDocumentalOptions { TiposConstancia = ["CONSTANCIA", "CONSTANCIA_QA_LOTES"] });
var search = new ConsultaDocumentalService(db, options); var dashboard = new DashboardService(db, search, options);
if (args.Contains("fixtures") || args.Contains("empty"))
{
    if (!db.Database.GetDbConnection().Database.StartsWith("sistema_documentos_consulta_qa_20261001", StringComparison.OrdinalIgnoreCase)) throw new Exception("Fixtures solo en base aislada de consultas");
    await db.Database.MigrateAsync();
    var existing = await db.Documentos.AnyAsync();
    if (!existing)
    {
        var empty = await dashboard.GetAsync(new(),true,default);
        if (empty.Generados != 0 || empty.PorTipo.Count != 0 || empty.DocumentosValidadosQr != 0) throw new Exception("Dashboard vacío incorrecto");
        File.WriteAllText(Path.Combine(output,"empty-db-result.json"),JsonSerializer.Serialize(new { database=db.Database.GetDbConnection().Database,zeroDocuments=true,zeroQr=true,emptyGroups=true }));
    }
    if (args.Contains("empty")) { if(existing) throw new Exception("Esta prueba requiere una base sin documentos"); Console.WriteLine("Dashboard en base migrada sin documentos: OK"); return; }
    var instant = new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
    Recurso Resource(string uri) => new() { NombreOriginal="Consulta QA sin archivo emitido",Uri=uri,Mime="application/json",Bytes=0,Sha256=new string('0',64),CreadoEn=instant };
    var institution = new Institucion { CreadoEn=instant };
    var iv = new InstitucionVersion { Institucion=institution,Numero=1,Nombre="Institución histórica Águila",CreadoEn=instant };
    var type = new TipoDocumento { Codigo="CONSTANCIA_FIXTURE",Institucion=institution };
    var tv = new TipoDocumentoVersion { TipoDocumento=type,Numero=1,Nombre="Constancia histórica",Prefijo="QCF",Formato="{PREFIJO}-{ANIO}-{NUMERO:6}",CreadoEn=instant };
    var template = new Plantilla { Nombre="Fixtures exclusivamente consultas",CreadoPorUsuarioId=PlantillasSeed.IntegrationUserId,CreadoEn=instant };
    var version = new PlantillaVersion { Plantilla=template,Numero=1,TipoDocumento=type,InstitucionVersion=iv,DisenoRecurso=Resource("fixture/design.json"),AnchoPt=612,AltoPt=792,CreadoPorUsuarioId=PlantillasSeed.IntegrationUserId,CreadoEn=instant };
    var publication = new PublicacionPlantilla { PlantillaVersion=version,TipoDocumentoVersion=tv,PublicadoPorUsuarioId=PlantillasSeed.IntegrationUserId,PublicadaEn=instant,Activa=true };
    var person = new Persona { CreadoEn=instant };
    var pv = new PersonaVersion { Persona=person,Numero=1,Nombre="María",ApellidoPaterno="Pérez",CreadoEn=instant };
    var signer = new Firmante { PersonaVersion=pv,InstitucionVersion=iv,Cargo="Dirección histórica",Inicio=new DateOnly(2024,1,1),CreadoEn=instant };
    var signature = new Firma { Firmante=signer,Numero=1,Recurso=Resource("fixture/signature.json"),CreadoEn=instant };
    var name = new Variable { Clave="Nombre beneficiario",Tipo=TipoVariable.Texto };
    var course = new Variable { Clave="NOMBRE-CURSO",Tipo=TipoVariable.Texto };
    var evt = new Variable { Clave="NOMBRE_EVENTO",Tipo=TipoVariable.Texto };
    var courseAlias = await db.Variables.SingleAsync(x => x.Clave == "CURSO");
    var lot = existing ? await db.Lotes.SingleAsync() : new Lote { Id=Guid.NewGuid(),PublicacionPlantilla=publication,CreadoPorUsuarioId=PlantillasSeed.IntegrationUserId,Estado="Completado",CreadoEn=instant,SolicitudHash=new string('0',64) };
    var fixtures = new List<Documento>();
    if (!existing)
    {
    for (var i=0;i<12;i++)
    {
        var emissionDate = i==0 ? instant.AddTicks(-10) : instant.AddMinutes(i);
        var doc = new Documento { PublicacionPlantilla=publication,CreadoPorUsuarioId=PlantillasSeed.IntegrationUserId,Estado=i==1?EstadoDocumento.Revocado:i==2?EstadoDocumento.Cancelado:EstadoDocumento.Vigente,CreadoEn=emissionDate };
        doc.Emision=new EmisionDocumento { Documento=doc,Folio=$"QCF-{i:000000}",TokenQr=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N"),CodigoValidacion=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N")[..16],EmitidoEn=emissionDate,PdfRecurso=Resource($"fixture/{i}.json") };
        doc.Datos=[new(){Documento=doc,Variable=name,Valor=i==3?"<img src=x onerror=alert(1)>":"  José   García "+i},new(){Documento=doc,Variable=course,Valor=$"  Curso {i}  "},new(){Documento=doc,Variable=courseAlias,Valor=$"Curso {i}"},new(){Documento=doc,Variable=evt,Valor=$"Evento {i}"}];
        db.DocumentoFirmas.Add(new(){Documento=doc,Firma=signature,Marcador="director",Orden=1,AplicadoEn=emissionDate});
        db.LoteDetalles.Add(new(){Lote=lot,Fila=i+1,ValoresJson="{}",Documento=doc,Estado="Exitoso"});
        fixtures.Add(doc);
    }
    db.AddRange(fixtures);await db.SaveChangesAsync();
    db.InstitucionVersiones.Add(new(){Institucion=institution,Numero=2,Nombre="Institución nueva NO histórica",CreadoEn=instant.AddDays(1)});
    db.TipoDocumentoVersiones.Add(new(){TipoDocumento=type,Numero=2,Nombre="Título nuevo NO histórico",Prefijo="NEW",Formato=tv.Formato,CreadoEn=instant.AddDays(1)});
    db.PersonaVersiones.Add(new(){Persona=person,Numero=2,Nombre="Titular nuevo",CreadoEn=instant.AddDays(1)});await db.SaveChangesAsync();
    }
    var checks=1;
    async Task Check(DocumentoBusquedaFiltro f,int count) { var found=(await search.SearchAsync(f,default)).Total; if (found != count) throw new Exception("Filtro fixture incorrecto: esperado "+count+" recibido "+found+" "+JsonSerializer.Serialize(f));checks++; }
    await Check(new(){Nombre="jose garcia"},11);await Check(new(){Nombre="  JOSÉ  GARCÍA 0 "},2);
    await Check(new(){Evento="evento 0",Lote=lot.Id},2);await Check(new(){Curso="curso 1",Fecha=new(2026,1,1)},3);
    await Check(new(){Evento="evento 0",EventoExacto=true,Lote=lot.Id},1);await Check(new(){Curso="curso 1",CursoExacto=true},1);
    await Check(new(){Institucion="aguila",Anio=2025},1);await Check(new(){Tipo="histórica",Firmante="maria perez"},12);
    await Check(new(){Nombre="garcia 0",Folio="QCF-000000"},1);await Check(new(){Fecha=new(2025,12,31)},1);
    await Check(new(){Desde=new(2025,12,31),Hasta=new(2026,1,1)},12);await Check(new(){Institucion="NO histórica"},0);
    options.Value.TiposConstancia=["CONSTANCIA_FIXTURE"];
    var stats=await dashboard.GetAsync(new(),true,default);
    if (stats.Generados!=12||stats.Constancias!=12||stats.Revocados!=1||stats.Cancelados!=1||stats.PorCurso.Sum(x=>x.Total)!=12||stats.PorCurso.Count!=11||stats.PorEvento.Sum(x=>x.Total)!=12||stats.PorEvento.Count!=11||stats.PorAnio.Count!=2||stats.PorFirmante.Single().Etiqueta!="María Pérez") throw new Exception("Métricas fixture incorrectas");checks++;
    var all = await search.SearchAsync(new(),default);
    if(all.Elementos.Any(x=>x.Tipo!="Constancia histórica"||x.Institucion!="Institución histórica Águila"||x.Firmantes.Single().Nombre!="María Pérez")) throw new Exception("Historia mal resuelta");checks++;
    File.WriteAllText(Path.Combine(output,"fixtures-result.json"),JsonSerializer.Serialize(new{checks,emptyDatabaseTested=true,aliases=true,events=true,topOthers=true,yearBoundary=true,historicalVersions=true,fixtureOnlyDatabase=db.Database.GetDbConnection().Database,noPdfGenerated=true}));
    Console.WriteLine("Base vacía, aliases, eventos, Top10, cambio de año y versiones históricas: OK");
    return;
}
commands.Clear();var watch = Stopwatch.StartNew();
try
{
    var result = await dashboard.GetAsync(new(), true, default); watch.Stop();
    File.WriteAllText(Path.Combine(output,"dashboard-sql.txt"),string.Join(Environment.NewLine,commands));
    var coldMs=watch.Elapsed.TotalMilliseconds;var queries=commands.Count;
    commands.Clear();watch.Restart();await dashboard.GetAsync(new(),true,default);watch.Stop();
    File.WriteAllText(Path.Combine(output,"dashboard-sql-result.json"),JsonSerializer.Serialize(new { queries,coldMs,warmMs=watch.Elapsed.TotalMilliseconds,result.Generados }));
    commands.Clear();watch.Restart();await search.SearchAsync(new(),default);watch.Stop();
    File.WriteAllText(Path.Combine(output,"search-sql.txt"),string.Join(Environment.NewLine,commands));
    File.WriteAllText(Path.Combine(output,"search-sql-result.json"),JsonSerializer.Serialize(new { queries=commands.Count,elapsedMs=watch.Elapsed.TotalMilliseconds }));
    Console.WriteLine("Consultas SQL verificadas en MySQL.");
}
catch(Exception ex) { Console.WriteLine(ex.Message); Environment.ExitCode=1; }
