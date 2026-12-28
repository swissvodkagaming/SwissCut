#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
out="$PWD/release/linux"
mkdir -p "$out"
target="$out/SwissCut"
if [[ -e "$target" ]]; then
    echo "Use an empty release/linux directory to avoid including stale artifacts." >&2
    exit 1
fi
dotnet publish linux/SwissCut.Linux.csproj -c Release -r linux-x64 --self-contained true \
    -o "$target" -p:DebugType=None -p:DebugSymbols=false
cp linux/{studio,inspector,timeline,widgets}.py tools/Automation/{swisscut,examples}.py "$target/"
cp Assets/SwissCut.png LICENSE NOTICE README.md SECURITY.md THIRD_PARTY_LICENSES.md ASSET_LICENSES.md CHANGELOG.md "$target/"
cp -r docs "$target/"
install -m 755 linux/swisscut.sh "$target/swisscut"
python3 - <<'PY'
import json
from pathlib import Path
import shutil
data=json.loads(Path("linux/obj/project.assets.json").read_bytes())
name="Microsoft.NETCore.App.Runtime.linux-x64"
pack=next(p for f in data["project"]["frameworks"].values()
          for p in f.get("downloadDependencies",[]) if p["name"].lower()==name.lower())
version=pack["version"].lstrip("[").split(",")[0]
folders=[Path(d)/name.lower()/version for d in data["packageFolders"]]
folders.extend(Path(d)/"packs"/name/version for d in ["/usr/share/dotnet",str(Path(shutil.which("dotnet")).resolve().parent)])
source=next(d for d in folders if (d/"LICENSE.TXT").is_file())
dest=Path("release/linux/SwissCut/Licenses")
dest.mkdir(exist_ok=True)
for file in ("LICENSE.TXT","THIRD-PARTY-NOTICES.TXT"):
    shutil.copyfile(source/file,dest/file)
PY
cd "$out"
tar -czf SwissCut-Linux-x64.tar.gz SwissCut
sha256sum SwissCut-Linux-x64.tar.gz > SHA256SUMS-linux.txt
