"""Auditoría de solo lectura: relaciones MySQL e integridad contra respaldo previo."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import zipfile

repo = Path(__file__).resolve().parents[2]
out = Path(sys.argv[1])
backup = Path(sys.argv[2])
manifest = json.loads((out / "manifest.json").read_text(encoding="utf-8"))
raw = subprocess.check_output(["dotnet", "user-secrets", "list", "--project", str(repo / "backend/SistemaDocumentos.Api")], text=True, encoding="utf-8")
secrets = dict(line.split(" = ", 1) for line in raw.splitlines() if " = " in line)
cfg = dict((k.strip().lower(), v) for k, v in (part.split("=", 1) for part in secrets["ConnectionStrings:DefaultConnection"].split(";") if "=" in part))

def sql(query):
    return subprocess.check_output([r"C:\Program Files\MySQL\MySQL Server 8.0\bin\mysql.exe", "-h", "127.0.0.1", "-P", "3306", "-u", cfg.get("user id", cfg.get("uid", cfg.get("user"))), "-D", "sistema_documentos", "--batch", "--skip-column-names", "-e", query], env={**os.environ, "MYSQL_PWD": cfg["password"]}, text=True, encoding="utf-8").strip()

documents = [manifest["documentA"], manifest["documentB"], *manifest["batch"]]
for doc in documents:
    doc_id = int(doc["id"])
    assert sql(f"SELECT COUNT(*) FROM Documento d JOIN EmisionDocumento e ON e.DocumentoId=d.Id JOIN Recurso r ON r.Id=e.PdfRecursoId JOIN DocumentoFirma f ON f.DocumentoId=d.Id WHERE d.Id={doc_id};") == "1"
    assert int(sql(f"SELECT COUNT(*) FROM DocumentoDato WHERE DocumentoId={doc_id};")) > 0
    expected = manifest["firmaA"] if doc == manifest["documentA"] else manifest["firmaB"]
    assert int(sql(f"SELECT FirmaId FROM DocumentoFirma WHERE DocumentoId={doc_id};")) == expected
individual = json.loads((out / "sin-firmantes/individual.json").read_text(encoding="utf-8"))
assert sql(f"SELECT COUNT(*) FROM DocumentoFirma WHERE DocumentoId={int(individual['id'])};") == "0"
actions = set(sql("SELECT DISTINCT Accion FROM Bitacora WHERE Entidad='Firmante';").splitlines())
assert {"FirmanteCreado", "FirmanteNuevaVersion", "FirmaAgregada", "FirmanteReemplazado", "FirmanteActivado", "FirmanteDesactivado"} <= actions
assert sql("SELECT COUNT(*) FROM DocumentoFirma f LEFT JOIN Documento d ON d.Id=f.DocumentoId WHERE d.Id IS NULL;") == "0"
old = sql(f"SELECT r.Uri, r.Sha256 FROM EmisionDocumento e JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE e.DocumentoId<{int(manifest['documentA']['id'])};").splitlines()
with zipfile.ZipFile(backup) as archive:
    for row in old:
        uri, expected_hash = row.split("\t")
        matching = [name for name in archive.namelist() if name.replace('\\', '/').endswith('/recursos/' + uri) or name.replace('\\', '/') == 'recursos/' + uri]
        assert len(matching) == 1, uri
        previous = hashlib.sha256(archive.read(matching[0])).hexdigest()
        current = hashlib.sha256((repo / "backend/SistemaDocumentos.Api/App_Data/recursos" / uri).read_bytes()).hexdigest()
        assert previous == current == expected_hash.lower()
print(f"7 emisiones con todas sus relaciones y FirmaId exacta; una emisión sin firmas; 6 tipos de auditoría; sin huérfanos. {len(old)} PDF anteriores idénticos al respaldo previo.")
