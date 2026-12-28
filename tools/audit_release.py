"""Audit tracked files only. Never print a matching value."""
import re
import subprocess
from pathlib import Path

tokens = re.compile(rb"gh[pousr]_[A-Za-z0-9]{25,}|github_pat_[A-Za-z0-9_]{30,}|sk-[A-Za-z0-9_-]{24,}|AKIA[A-Z0-9]{16}|-----BEGIN [A-Z ]*PRIVATE KEY-----|[A-Za-z]:[\\/]+Users[\\/]+[^\\/]+[\\/]|(?:api[_-]?key|password|token)\s*[:=]\s*['\"][^'\"]{12,}", re.I)
allowed = {".cs", ".csproj", ".md", ".ps1", ".iss", ".yaml", ".yml", ".py", ".xaml", ".manifest", ".svg", ".sh", ".desktop"}
special = {"LICENSE", "NOTICE", ".gitattributes", ".gitignore", ".editorconfig"}
binary = {"Assets/SwissCut.png", "Assets/SwissCut.ico", "docs/editor.png", "docs/linux-desktop.png"}
files = subprocess.check_output(["git", "ls-files", "-z"]).decode().strip("\0").split("\0")
failures = 0
for name in files:
    p = Path(name)
    if p.is_symlink() or p.stat().st_size > 2000000 or (p.suffix not in allowed and name not in special | binary):
        print("Review file type or size:", name)
        failures += 1
    elif tokens.search(p.read_bytes()):
        print("Review potential sensitive content:", name)
        failures += 1
print(len(files), "files reviewed,", failures, "findings")
raise SystemExit(bool(failures))
