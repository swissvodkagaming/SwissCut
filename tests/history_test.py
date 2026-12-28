"""Exercise version rotation and binary recovery in an isolated repository."""
import os
from pathlib import Path
import shutil
import subprocess
import sys
from tempfile import TemporaryDirectory

Path("work").mkdir(exist_ok=True)
with TemporaryDirectory(dir="work") as test:
    base = Path(test).resolve()
    source = base/"project"
    archive = base/"vault"
    env = {**os.environ,"SWISSCUT_HISTORY":str(archive)}
    (source/"tools").mkdir(parents=True)
    shutil.copy("tools/history.py",source/"tools/history.py")

    def run(*args, fails=False):
        result=subprocess.run(args,cwd=source,env=env,capture_output=True,text=True)
        if (result.returncode!=0)!=fails:
            raise AssertionError(result.stderr)
        return result.stdout

    def history(*args, **options):
        return run(sys.executable,"tools/history.py",*args,**options)

    run("git","init","-b","main")
    run("git","config","user.email","test@example.invalid")
    run("git","config","user.name","Test")
    (source/".gitignore").write_text("*.bin\nbin/\n")
    history("install")
    def release(n):
        (source/"source.md").write_text(f"release {n}")
        run("git","add",".gitignore","tools/history.py","source.md")
        run("git","commit","-m",str(n))
        run("git","tag",f"v{n}")
        history("promote",f"v{n}")

    payload=os.urandom(4*1024*1024)
    (source/"asset.bin").write_bytes(payload+b"one")
    (source/"mirror.bin").write_bytes(payload+b"one")
    (source/"bin").mkdir()
    (source/"bin/cache.bin").write_bytes(b"generated")
    release(1)
    original_count=len(list((archive/"chunks").glob("*/*")))
    assert sum(p.stat().st_size>4*1024*1024 for p in (archive/"chunks").glob("*/*"))==1
    first=next((archive/"snapshots").glob("*.gz")).name.split("-")[0]
    (source/"asset.bin").write_bytes(payload+b"two")
    release(2)
    assert len(list((archive/"chunks").glob("*/*")))==original_count+1
    pointers=(archive/"releases.json").read_bytes()
    (source/"source.md").write_text("unfinished update")
    history("promote","v2",fails=True)
    assert (archive/"releases.json").read_bytes()==pointers
    history("restore","stable",base/"second")
    assert (base/"second/asset.bin").read_bytes()==payload+b"two"
    history("restore","previous",base/"first")
    assert (base/"first/asset.bin").read_bytes()==payload+b"one"
    assert not (base/"first/bin/cache.bin").exists()
    history("restore","previous",base/"first",fails=True)
    release(3)
    history("restore",first,base/"old")
    assert (base/"old/source.md").read_text()=="release 1"
    history("verify")
    chunk=next((archive/"chunks").glob("*/*"))
    chunk.write_bytes(b"invalid")
    history("verify",fails=True)
    print("PASS archive deduplication, stable rollback, dirty promotion refusal, cold restore and corruption detection")
