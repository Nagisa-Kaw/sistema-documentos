"""Read-only candidate checks. Never starts the app or connects to a database."""
import argparse
import hashlib
import json
import pathlib
import re
import subprocess

ROOT = pathlib.Path(__file__).resolve().parents[2]
PRIVATE = re.compile(r"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----")
TOKEN = re.compile(r"(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{50,}|AKIA[0-9A-Z]{16})")
FORBIDDEN = re.compile(r"(?i)(?:^|/)(?:bin|obj|App_Data|\.gradle|DataProtection-Keys)/|\.(?:sdc|pfx|p12|jks|keystore|apk|aab|sql)$|(?:^|/)(?:local\.properties|secrets\.json|\.env)$")


def inspect(path, data):
    findings = []
    if FORBIDDEN.search(path):
        findings.append("private/generated artifact")
    text = data.decode("utf-8", errors="ignore")
    if PRIVATE.search(text):
        findings.append("private key envelope")
    if TOKEN.search(text):
        findings.append("recognizable access credential")
    if path.startswith(".github/workflows/") and path.endswith((".yml", ".yaml")):
        for action in re.findall(r"(?m)^\s*-?\s*uses:\s*([^\s#]+)", text):
            if not action.startswith("./") and not re.fullmatch(r"[^@]+@[0-9a-f]{40}", action):
                findings.append("action is not pinned to a complete commit")
        if "pull_request_target:" in text:
            findings.append("privileged pull_request_target is prohibited")
        if "persist-credentials: false" not in text:
            findings.append("checkout credential persistence is not disabled")
    return findings


def self_test():
    assert inspect("local.pfx", b"example")
    assert inspect("example.txt", ("ghp_" + "a" * 36).encode())
    assert inspect("example.txt", ("-----BEGIN " + "PRIVATE KEY-----").encode())
    assert inspect(".github/workflows/example.yml", b"uses: actions/checkout@v4")
    assert not inspect("src/Example.cs", b"var password = environmentValue;")
    assert not inspect(".env.example", b"SERVER_PASSWORD=<external-secret>")
    print("Candidate checker: six positive/negative self-checks passed.")


def scan(output):
    command = ["git", "ls-files", "--cached", "--others", "--exclude-standard", "-z"]
    names = subprocess.run(command, cwd=ROOT, check=True, capture_output=True).stdout.decode().split("\0")
    findings, files = [], []
    for name in sorted(set(filter(None, names))):
        path = ROOT / name
        if not path.is_file():
            continue
        if path.is_symlink() or not path.resolve().is_relative_to(ROOT):
            findings.append(dict(path=name, rule="candidate link leaves source boundary"))
            continue
        data = path.read_bytes()
        findings.extend(dict(path=name, rule=rule) for rule in inspect(name, data))
        files.append(dict(path=name, sha256=hashlib.sha256(data).hexdigest(), bytes=len(data)))
    if not files:
        raise RuntimeError("Empty candidate must never pass")
    report = dict(files=files, findings=findings,
                  scope="Candidate paths, private-key/token patterns and workflow pins; not universal SAST or full history scanning")
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(f"Candidate files={len(files)}; findings={len(findings)}; values are withheld.")
    if findings:
        for item in findings:
            print(f"FAIL {item['path']}: {item['rule']}")
        raise SystemExit(1)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=pathlib.Path, required=True)
    args = parser.parse_args()
    self_test()
    scan(args.output)
