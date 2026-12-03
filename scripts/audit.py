"""Scan the exact Git-tracked publication surface; never print matched secrets."""
import json
import pathlib
import re
import subprocess
import sys

root = pathlib.Path(__file__).resolve().parent.parent
paths = subprocess.check_output(["git", "ls-files", "-z"], cwd=root).decode().split("\0")
patterns = {
    "private key": re.compile(r"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----"),
    "GitHub token": re.compile(r"(?:gh[pousr]_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{30,})"),
    "AWS key": re.compile(r"AKIA[A-Z0-9]{16}"),
    "service secret": re.compile(r"sk-(?:proj-)?[A-Za-z0-9_-]{32,}"),
    "user-specific path": re.compile(r"(?:[A-Za-z]:[\\/]+Users[\\/]+|/Users/|/home/)[A-Za-z0-9_.-]+"),
    "email address": re.compile(r"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}"),
}
blocked_extensions = {".air", ".swf", ".exe", ".dll", ".bin", ".pdb", ".pfx", ".p12", ".pem", ".db", ".sqlite"}
issues = []
checked = 0
for name in filter(None, paths):
    file = root / name
    if not file.is_file():
        issues.append({"file": name, "rule": "missing tracked file"})
        continue
    checked += 1
    if file.suffix.lower() in blocked_extensions or any(p in {"bin", "obj", "test-profile", "artifacts"} for p in file.relative_to(root).parts):
        issues.append({"file": name, "rule": "private/runtime/original artifact"})
    if file.suffix.lower() == ".png":
        continue  # Only synthetic test captures are intentionally tracked.
    try:
        text = file.read_text(encoding="utf-8-sig")
    except (UnicodeError, OSError):
        issues.append({"file": name, "rule": "unexpected binary"})
        continue
    # Patterns in this scanner's own source are definitions, not credential values.
    if name == "scripts/audit.py":
        continue
    for label, pattern in patterns.items():
        if pattern.search(text):
            issues.append({"file": name, "rule": label})
report = {"tracked_files_checked": checked, "issues": issues, "result": "PASS" if not issues else "FAIL", "scope": "Pattern checks, not a full malware or legal audit"}
print(json.dumps(report, ensure_ascii=False, indent=2))
sys.exit(bool(issues))
