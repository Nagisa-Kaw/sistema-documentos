"""OSV check of resolved Android release coordinates and hash-identified browser vendors."""
import argparse
import datetime
import hashlib
import json
import pathlib
import re
import time
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parents[2]


def query(payload):
    request = urllib.request.Request("https://api.osv.dev/v1/querybatch",
        data=json.dumps(payload).encode(), headers={"Content-Type": "application/json"})
    for attempt in range(3):
        try:
            with urllib.request.urlopen(request, timeout=40) as response:
                return json.load(response)
        except Exception:
            if attempt == 2:
                raise RuntimeError("OSV unavailable: dependency check cannot pass without a result") from None
            time.sleep(2 ** attempt)


def run(graph, output):
    coordinates = {}
    for line in graph.read_text(encoding="utf-8-sig").splitlines():
        match = re.search(r"(?:---|\s)([\w.-]+):([\w.-]+):([\w.+-]+)(?: -> ([\w.+-]+))?", line)
        if match:
            name, version = match[1] + ":" + match[2], match[4] or match[3]
            if ":" not in version:
                coordinates[name] = dict(package=dict(name=name, ecosystem="Maven"), version=version)
    if len(coordinates) < 30 or "com.google.guava:guava" not in coordinates:
        raise RuntimeError("Resolved release graph is incomplete")
    vendors = json.loads((ROOT / "scripts/ci/browser-packages.json").read_text(encoding="utf-8"))
    queries = list(coordinates.values())
    for vendor in vendors:
        data = (ROOT / vendor["path"]).read_bytes()
        # Git checks out text with CRLF on Windows and LF on Linux. Hash the
        # declared LF representation; no other whitespace/content is ignored.
        if hashlib.sha256(data.replace(b"\r\n", b"\n")).hexdigest() != vendor["sha256Lf"]:
            raise RuntimeError("Vendor changed: review package version and security policy before updating the SBOM")
        queries.append(dict(package=dict(name=vendor["name"], ecosystem="npm"), version=vendor["version"]))
    result = query(dict(queries=queries))
    if len(result.get("results", [])) != len(queries):
        raise RuntimeError("Incomplete advisory response")
    records, blocked = [], []
    waiver_valid = datetime.date.today() <= datetime.date(2026, 12, 8)
    for package, response in zip(queries, result["results"]):
        ids = [item["id"] for item in response.get("vulns", [])]
        allowed = (package["package"]["name"] == "quill" and package["version"] == "2.0.3"
                   and waiver_valid)
        unexpected = [item for item in ids if not (allowed and item == "GHSA-v3m3-f69x-jf25")]
        if unexpected:
            blocked.append(dict(**package, advisories=unexpected))
        records.append(dict(**package, advisories=ids, waiverApplied=allowed and bool(ids)))
    report = dict(packages=records, blocked=blocked,
        limitedWaiver="Quill2.0.3 GHSA-v3m3-f69x-jf25 LOW: formula/video excluded, paste/link/HTML sanitized and tested; review by2026-12-08",
        scope="Android release runtime and four hash-identified browser vendors; not a universal native/frontend/transitive SBOM")
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(f"OSV packages={len(queries)}; blocked={len(blocked)}; Quill limited waiver is explicitly reported.")
    if blocked:
        raise SystemExit(1)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--graph", type=pathlib.Path, required=True)
    parser.add_argument("--output", type=pathlib.Path, required=True)
    args = parser.parse_args()
    run(args.graph, args.output)
