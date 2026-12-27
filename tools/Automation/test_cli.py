"""Offline smoke test using the installed SwissCut CLI and synthetic sources."""
import hashlib
import os
import json
import subprocess
import tempfile
from pathlib import Path

root = Path(__file__).resolve().parents[2]
release = root / "release" / "SwissCut"
exe = Path(os.environ.get("SWISSCUT_CLI",release / "SwissCut.Cli.exe")).resolve()
work = root / "work"
work.mkdir(exist_ok=True)
folder = Path(tempfile.mkdtemp(prefix="command-line-",dir=work))
print(folder)

def cli(*args, fails=False):
    p = subprocess.run([exe,*args],capture_output=True,text=True,encoding="utf-8",errors="replace",timeout=90,cwd=root)
    assert (p.returncode != 0) == fails,(p.stdout,p.stderr)
    if not fails:
        return json.loads(p.stdout)
    return p.stderr

source = folder / "Zürich input.mp4"
subprocess.run(["ffmpeg","-v","error","-f","lavfi","-i",
                "testsrc2=size=640x360:rate=30:duration=3","-f","lavfi","-i",
                "sine=frequency=330:duration=3","-c:v","libx264","-c:a","aac",source],check=True)
original = hashlib.sha256(source.read_bytes()).digest()
assert cli("probe",source)["averageFps"]==30
assert "Monochrome" in cli("schema")["effects"]
recipe = folder / "make.json"
def save(plan):
    recipe.write_text(json.dumps(plan,ensure_ascii=False),encoding="utf-8-sig")

plan = {"Project":"Edit.swisscut","Output":"Edit.mp4","Clips":[
    {"File":source.name,"From":.25,"Duration":1,"Fx":{"Volume":.5}},
    {"File":source.name,"From":1.75,"Duration":1,"Fx":{"Effects":["Monochrome"]}},
    {"Text":"Zürich","At":.5,"Duration":1,"Fx":{"Box":True,"Y":22}},
    {"File":source.name,"At":0,"Track":"A2","Duration":.5,"Fx":{"Volume":.2}}]}
save(plan)
edited = cli("edit",recipe)
assert edited["frames"]==60 and edited["clips"]==4, edited
project = Path(edited["project"])
movie = Path(edited["output"])
probe = cli("probe",movie)["asset"]
assert probe["Audio"] and probe["W"]==640 and abs(probe["Seconds"]-2)<.05
assert json.loads(project.read_text())["Sequences"][0]["Clips"][1]["Start"]==30
png = folder / "check.png"
cli("frame",project,"36",png)
assert png.read_bytes().startswith(b"\x89PNG")
clip = folder / "second.mp4"
cli("render",project,clip)
assert cli("probe",clip)["asset"]["Seconds"]==probe["Seconds"]
assert "already exists" in cli("edit",recipe,fails=True)
assert "already exists" in cli("render",project,source,fails=True)
assert original==hashlib.sha256(source.read_bytes()).digest()
plan.update(Project="bad.swisscut",Output="bad.mp4")
plan["Clips"][0]["Duration"]=12
save(plan)
assert "exceeds source" in cli("edit",recipe,fails=True)
assert not (folder/"bad.swisscut").exists()
print("PASS probe, schema, edit, frame, render, Unicode, audio, duration, invalid timing, collision and source protection")
model=work/"ggml-tiny.bin"
voice=work/"voice.wav"
if model.exists() and voice.exists():
    save({"Project":"Voice.swisscut","Clips":[{"File":str(voice)}]})
    v = cli("edit",recipe)
    subtitles = folder / "voice.srt"
    assert cli("transcribe",v["project"],model,subtitles)["count"]>0
    save({"Project":"Captioned.swisscut","Clips":[{"File":str(voice)}],"Subtitles":subtitles.name})
    assert cli("edit",recipe)["clips"]>1
    print("PASS local transcription and subtitle import")
