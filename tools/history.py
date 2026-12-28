"""Local, additive history for SwissCut. Requires Python 3.10+ and Git."""
import argparse
from contextlib import contextmanager
from datetime import datetime, timezone
import gzip
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import stat
import subprocess
import sys
import tempfile
import zlib

ROOT = Path(__file__).resolve().parents[1]
DEFAULT = (Path("D:/AI-Skills/Backups/SwissCut") if os.name == "nt" and Path("D:/").exists()
           else Path.home() / ".local" / "share" / "SwissCut-history")
STORE = Path(os.environ.get("SWISSCUT_HISTORY", DEFAULT)).expanduser().resolve()
REPO = STORE / "history.git"
CHUNK = 4 * 1024 * 1024
EXCLUDED = {".git", "obj", "bin", ".venv", "venv", "__pycache__", "node_modules",
            "release", "dist", "build", ".cache", "packages", ".vs", ".aws", ".codex"}
# Hook processes inherit Git paths for the active checkout. Never apply those to the archive.
ENV = {k:v for k,v in os.environ.items() if k not in {
    "GIT_DIR","GIT_WORK_TREE","GIT_COMMON_DIR","GIT_INDEX_FILE","GIT_OBJECT_DIRECTORY",
    "GIT_ALTERNATE_OBJECT_DIRECTORIES","GIT_PREFIX","GIT_QUARANTINE_PATH"}}


def git(*args, repo=ROOT, data=None):
    return subprocess.run(["git","-C",str(repo),*args], input=data, stdout=subprocess.PIPE,
                          env=ENV,check=True).stdout


def archive(*args, data=None):
    return git(*args,repo=REPO,data=data)


def digest(data):
    return hashlib.sha256(data).hexdigest()


def atomic(path, data):
    path.parent.mkdir(mode=0o700,parents=True,exist_ok=True)
    fd, name = tempfile.mkstemp(dir=path.parent)
    try:
        with os.fdopen(fd,"wb") as f:
            f.write(data)
            f.flush()
            os.fsync(f.fileno())
        os.replace(name,path)
        if os.name != "nt":
            directory = os.open(path.parent, os.O_RDONLY)
            try:
                os.fsync(directory)
            finally:
                os.close(directory)
    finally:
        Path(name).unlink(missing_ok=True)


@contextmanager
def lock():
    if STORE.is_relative_to(ROOT) or ROOT.is_relative_to(STORE):
        raise RuntimeError("Keep the vault and working tree separate.")
    STORE.mkdir(mode=0o700,parents=True,exist_ok=True)
    with (STORE/"write.lock").open("a+b") as f:
        if os.name=="nt":
            import msvcrt
            f.seek(0)
            msvcrt.locking(f.fileno(),msvcrt.LK_NBLCK,1)
        else:
            import fcntl
            fcntl.flock(f,fcntl.LOCK_EX|fcntl.LOCK_NB)
        yield


def backup_git(head):
    if not REPO.exists():
        subprocess.run(["git","init","--bare","-q",str(REPO)],env=ENV,check=True)
    refs = git("for-each-ref","--format=%(objectname) %(refname)","refs/heads","refs/tags","refs/remotes").decode().splitlines()
    names = {name:oid for oid,name in (line.split(" ",1) for line in refs)}
    wanted = set(names.values()) | {head}
    existing = set(archive("for-each-ref","--format=%(objectname)","refs/retained").decode().split())
    missing = wanted-existing
    if missing:
        archive("fetch","-q","--no-auto-maintenance","--no-write-fetch-head","--no-tags",ROOT.as_uri(),
                *(f"{oid}:refs/retained/{oid}" for oid in sorted(missing)))
    # Repack a separate bare object store only. No pruning, expiration or changes to the user's Git.
    if missing or not any((REPO/"objects/pack").glob("*.pack")):
        archive("repack","-adq")
    archive("fsck","--full","--no-dangling","--no-progress")
    return names


def eligible(base):
    for directory, dirs, files in os.walk(base, followlinks=False,onerror=lambda error: (_ for _ in ()).throw(error)):
        parent=Path(directory)
        dirs[:]=[d for d in dirs if d not in EXCLUDED and not (parent==ROOT and d=="work")]
        for d in dirs:
            ensure_regular(parent/d, directory=True)
        for name in files:
            if name.endswith((".tmp",".log",".pyc",".pdb",".nupkg",".cache",".user~")):
                continue
            path=parent/name
            if path.name==".git":
                continue
            yield path


def ensure_regular(path,directory=False):
    info=path.lstat()
    if (path.is_symlink() or getattr(info,"st_file_attributes",0)&0x400 or
            not (stat.S_ISDIR if directory else stat.S_ISREG)(info.st_mode)):
        raise ValueError(f"Unexpected link or special file: {path}")
    return info


def selected():
    files=set(eligible(ROOT))
    config=STORE/"include.txt"
    if config.exists():
        for name in config.read_text(encoding="utf-8").splitlines():
            if not name or name.startswith("#"):
                continue
            relative=safe_relative(name)
            if EXCLUDED.intersection(relative.parts):
                raise ValueError("Do not include dependency or generated directories.")
            path=ROOT/relative
            for part in relative.parents:
                ensure_regular(ROOT/part,True)
            if path.is_dir():
                ensure_regular(path,True)
                files.update(eligible(path))
            else:
                files.add(path)
    return sorted(files)


def safe_relative(name):
    path=Path(name)
    if path.anchor or ".." in path.parts or not path.parts or ".git" in path.parts or ":" in name:
        raise ValueError("Invalid snapshot path")
    return path


def object_path(sha):
    if not re.fullmatch("[0-9a-f]{64}",sha):
        raise ValueError("Invalid chunk ID")
    return STORE/"chunks"/sha[:2]/sha[2:]


def unpack(sha):
    raw=object_path(sha).read_bytes()
    if raw[:1] not in (b"z",b"r"):
        raise ValueError("Unknown chunk format")
    block=zlib.decompress(raw[1:]) if raw[:1]==b"z" else raw[1:]
    if digest(block)!=sha:
        raise IOError("Damaged binary chunk "+sha)
    return block


def put(block):
    sha=digest(block)
    target=object_path(sha)
    if not target.exists():
        compressed=zlib.compress(block,4)
        atomic(target,b"z"+compressed if len(compressed)+64<len(block) else b"r"+block)
    if unpack(sha)!=block:
        raise IOError("Chunk verification failed")
    return sha


def read_objects(head):
    entries={}
    for row in archive("ls-tree","-rz",head).rstrip(b"\0").split(b"\0"):
        if row:
            attrs,raw=row.split(b"\t",1)
            mode,kind,oid=attrs.decode().split()
            if kind=="blob":
                entries[raw.decode()]=oid
    return entries


def snapshot():
    head=git("rev-parse","HEAD").decode().strip()
    refs=backup_git(head)
    tracked=read_objects(head)
    files={}
    for path in selected():
        start=ensure_regular(path)
        name=path.relative_to(ROOT).as_posix()
        entry={"size":start.st_size,"mode":stat.S_IMODE(start.st_mode)}
        with path.open("rb") as src:
            sha=hashlib.sha256()
            parts=[]
            while block:=src.read(CHUNK):
                sha.update(block)
                if start.st_size<=CHUNK and name in tracked:
                    header=f"blob {len(block)}\0".encode()
                    oid=hashlib.new("sha1" if len(tracked[name])==40 else "sha256",header+block).hexdigest()
                    if oid==tracked[name]:
                        entry["git"]=oid
                        continue
                parts.append(put(block))
            if "git" not in entry:
                entry["parts"]=parts
            entry["hash"]=sha.hexdigest()
        end=ensure_regular(path)
        if (start.st_size,start.st_mtime_ns)!=(end.st_size,end.st_mtime_ns):
            raise RuntimeError("Source changed. Save again when writes finish.")
        files[name]=entry
    if git("rev-parse","HEAD").decode().strip()!=head:
        raise RuntimeError("HEAD moved during snapshot.")
    record={"version":1,"head":head,"refs":refs,"files":files}
    return publish(record,latest=True)


def publish(record,latest=False):
    files,head=record["files"],record["head"]
    raw=json.dumps(record,sort_keys=True,separators=(",",":")).encode()
    key=digest(raw)
    matches=list((STORE/"snapshots").glob("*-"+key+".json.gz"))
    name=(matches[0].name[:-8] if matches else
          datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%S.%fZ")+"-"+key)
    if not matches:
        atomic(STORE/"snapshots"/(name+".json.gz"),gzip.compress(raw,mtime=0))
    verify(load(name))
    if not (STORE/"history.py").exists() or (STORE/"history.py").read_bytes()!=Path(__file__).read_bytes():
        atomic(STORE/"history.py",Path(__file__).read_bytes())
    if latest:
        atomic(STORE/"latest",name.encode())
    print("Verified",head[:10],name,len(files),"files")
    return name


def snapshots():
    return sorted(p.name[:-8] for p in (STORE/"snapshots").glob("*.json.gz"))


def load(name):
    if name in ("stable","previous"):
        name=json.loads((STORE/"releases.json").read_bytes())[name]
    elif name=="latest":
        name=(STORE/"latest").read_text().strip()
    if not name:
        raise ValueError("No earlier promoted version")
    found=[i for i in snapshots() if i.startswith(name)]
    if len(found)!=1:
        raise ValueError("Unknown or ambiguous snapshot ID")
    raw=gzip.decompress((STORE/"snapshots"/(found[0]+".json.gz")).read_bytes())
    if digest(raw)!=found[0].split("-")[-1]:
        raise IOError("Snapshot manifest mismatch")
    return json.loads(raw)


def verify(record, dest=None):
    archive("cat-file","-e",record["head"]+"^{commit}")
    batch=subprocess.Popen(["git","-C",str(REPO),"cat-file","--batch"],stdin=subprocess.PIPE,stdout=subprocess.PIPE,env=ENV)
    try:
        for name,entry in record["files"].items():
            relative=safe_relative(name)
            if "git" in entry:
                oid=entry["git"]
                batch.stdin.write(oid.encode()+b"\n")
                batch.stdin.flush()
                header=batch.stdout.readline().split()
                if len(header)!=3 or header[1]!=b"blob":
                    raise IOError("Missing Git blob")
                blocks=[batch.stdout.read(int(header[2]))]
                if batch.stdout.read(1)!=b"\n":
                    raise IOError("Invalid Git response")
            else:
                blocks=(unpack(sha) for sha in entry["parts"])
            sha=hashlib.sha256()
            length=0
            target=None
            if dest:
                path=dest/relative
                path.parent.mkdir(parents=True,exist_ok=True)
                target=path.open("xb")
            try:
                for block in blocks:
                    sha.update(block)
                    length+=len(block)
                    if target:
                        target.write(block)
            finally:
                if target:
                    target.close()
            if length!=entry["size"] or sha.hexdigest()!=entry["hash"]:
                raise IOError("File integrity failed for "+name)
            if dest:
                path.chmod(entry["mode"])
    finally:
        batch.stdin.close()
        batch.stdout.close()
        batch.wait()


def bootstrap(tag):
    """Register an existing published tag once, without checking it out over the current project."""
    path=STORE/"releases.json"
    if path.exists() or not re.fullmatch(r"v[0-9][A-Za-z0-9._-]*",tag):
        raise ValueError("Bootstrap requires a new vault and a verified version tag.")
    head=git("rev-parse","refs/tags/"+tag+"^{commit}").decode().strip()
    refs=backup_git(head)
    files={}
    for name,oid in read_objects(head).items():
        block=archive("cat-file","blob",oid)
        files[name]={"mode":0o644,"hash":digest(block),"size":len(block),"git":oid}
    name=publish({"version":1,"head":head,"refs":refs,"files":files})
    atomic(path,json.dumps(dict(tag=tag,stable=name,previous=None,previous_tag=None)).encode())


def promote(tag):
    if not re.fullmatch(r"v[0-9][A-Za-z0-9._-]*",tag):
        raise ValueError("Specify a verified version tag")
    if git("status","--porcelain"):
        raise RuntimeError("Promote only a clean working tree.")
    head=git("rev-parse","HEAD").strip()
    if git("rev-parse","refs/tags/"+tag+"^{commit}").strip()!=head:
        raise RuntimeError("Tag is not the checked-out commit")
    current=snapshot()
    path=STORE/"releases.json"
    old=json.loads(path.read_bytes()) if path.exists() else {}
    if old:
        verify(load("stable"))
        if old["tag"]==tag:
            return
    new=dict(tag=tag,stable=current,previous=old.get("stable"),previous_tag=old.get("tag"))
    atomic(path,json.dumps(new).encode())
    print("Promoted",tag,"previous",new["previous_tag"])


def restore(name, destination):
    dest=Path(destination).absolute()
    if dest.exists() or dest.is_symlink() or dest.resolve().is_relative_to(STORE):
        raise ValueError("Use a fresh destination outside the backup vault.")
    record=load(name)
    verify(record)
    dest.mkdir(parents=True,mode=0o700)
    verify(record,dest)
    subprocess.run(["git","init","-q",str(dest)],env=ENV,check=True)
    git("fetch","-q","--no-tags",REPO.as_uri(),record["head"],repo=dest)
    git("update-ref","HEAD",record["head"],repo=dest)
    git("read-tree","HEAD",repo=dest)
    print("Restored",record["head"],"to",dest)


def install():
    configured=git("rev-parse","--git-path","hooks").decode().strip()
    hooks=(ROOT/configured).resolve()
    if hooks!=(ROOT/".git/hooks").resolve():
        raise RuntimeError("Existing custom hooks path. Add the save command to it manually.")
    script=b'#!/bin/sh\n# SwissCut local history v1\ncd "$(git rev-parse --show-toplevel)" || exit 1\nif [ -f tools/history.py ]; then\n  if command -v python3 >/dev/null 2>&1 && python3 -V >/dev/null 2>&1; then py=python3; else py=python; fi\n  "$py" tools/history.py save || echo "SwissCut backup FAILED. Check history.py status." >&2\nfi\n'
    paths=[hooks/k for k in ("post-commit","post-merge")]
    for path in paths:
        if path.is_symlink() or path.exists() and path.read_bytes()!=script:
            raise RuntimeError(f"Existing hook at {path}, refusing replacement.")
    for path in paths:
        if not path.exists():
            with path.open("xb") as f:
                f.write(script)
            path.chmod(0o755)
    print("Installed local post-commit and post-merge hooks")


def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("command",choices=("status","save","verify","restore","promote","bootstrap","install"))
    parser.add_argument("args",nargs="*")
    opts=parser.parse_args()
    if opts.command=="status":
        print("Vault",STORE)
        for name in snapshots():
            print(name,load(name)["head"][:12])
        if (STORE/"releases.json").exists():
            print((STORE/"releases.json").read_text())
        print("Bytes",sum(p.stat().st_size for p in STORE.rglob("*") if p.is_file()))
    elif opts.command=="restore":
        restore(*opts.args)
    elif opts.command=="verify":
        archive("fsck","--full","--no-dangling","--no-progress")
        for key in snapshots():
            verify(load(key))
        print("Verified",len(snapshots()),"snapshots")
    else:
        with lock():
            {"install":install,"save":snapshot,"promote":promote,"bootstrap":bootstrap}[opts.command](*opts.args)


if __name__=="__main__":
    main()
