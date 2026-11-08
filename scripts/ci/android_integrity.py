"""Check local runner artifacts; never uploads an APK or uses a signing secret."""
import hashlib
import json
import pathlib
import sys
import xml.etree.ElementTree as ET
import zipfile

root = pathlib.Path(__file__).resolve().parents[2]
build = root / "mobile/SistemaDocumentos.Android/app/build"
records = []
for name in ["debug/app-debug.apk", "release/app-release-unsigned.apk"]:
    path = build / "outputs/apk" / name
    if not path.is_file():
        raise RuntimeError("Missing Android build artifact")
    with zipfile.ZipFile(path) as archive:
        assert archive.testzip() is None
        names = archive.namelist()
        assert "AndroidManifest.xml" in names and any(n.startswith("classes") and n.endswith(".dex") for n in names)
        assert not any("qa-proof" in n or "sd_qa_ca" in n or n.endswith((".pfx", ".sdc", ".enc", ".keystore")) for n in names)
    records.append(dict(path=name, sha256=hashlib.sha256(path.read_bytes()).hexdigest(), bytes=path.stat().st_size))
suites = [ET.parse(path).getroot() for path in (build / "test-results/testDebugUnitTest").glob("TEST-*.xml")]
assert suites and sum(int(s.attrib["tests"]) for s in suites) > 0
assert all(int(s.attrib["failures"]) == 0 and int(s.attrib["errors"]) == 0 and int(s.attrib.get("skipped", 0)) == 0 for s in suites)
lint = ET.parse(build / "reports/lint-results-debug.xml").getroot()
assert not any(x.attrib.get("severity") in ("Error", "Fatal") for x in lint.findall("issue"))
result = dict(artifacts=records, unitTests=sum(int(s.attrib["tests"]) for s in suites), lintErrors=0, apkDistribution=False)
path = pathlib.Path(sys.argv[1]); path.parent.mkdir(parents=True, exist_ok=True)
path.write_text(json.dumps(result, indent=2), encoding="utf-8")
print(json.dumps(result))
