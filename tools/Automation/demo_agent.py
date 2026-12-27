"""Run a local model through MCP with a generated fixture, never user footage."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import urllib.request

from swisscut import SwissCut

model = sys.argv[1]
folder = Path(tempfile.mkdtemp(prefix="agent-", dir=Path("work").resolve()))
print(folder)
subprocess.run(["ffmpeg", "-v", "error", "-f", "lavfi", "-i", "testsrc2=s=640x360:r=30:d=4",
                "-f", "lavfi", "-i", "sine=frequency=330:duration=4", "-c:v", "libx264",
                "-c:a", "aac", folder / "original.mp4"], check=True)
with SwissCut(folder, "edit,save,render") as agent:
    call = agent.call
    call("create", width=640, height=360)
    source = call("import_media", path="original.mp4")
    call("add_clip", asset=source["Id"], length=90)
    timeline = call("inspect")["Sequences"][0]
    clip = timeline["Clips"][0]["Id"]
    options = [name for name in call("schema")["effects"] if name in {"Vignette", "Monochrome", "Warm print"}]
    prompt = ("Choose one effect for a vintage game highlight. Return JSON with exactly one field "
              "'effect' set to an exact name from this list: " + json.dumps(options))
    data = {"model": model, "stream": False, "format": "json", "prompt": prompt}
    request = urllib.request.Request("http://127.0.0.1:11434/api/generate",
                                     data=json.dumps(data).encode(),
                                     headers={"Content-Type": "application/json"})
    with urllib.request.urlopen(request, timeout=120) as response:
        effect = json.loads(json.load(response)["response"])["effect"]
    if effect not in options:
        raise ValueError("Model chose an unsupported effect")
    call("batch", actions=[dict(op="effect", clip=clip, name=effect),
                           dict(op="title", text="SwissCut", start=0, length=45, fx={"In": .3})])
    call("save", path="highlights.swisscut")
    (folder / "preview.png").write_bytes(call("frame", frame=25)[0])
    agent.export("draft.mp4", draft=True)
    result = agent.export("highlights.mp4")
    assert result["Audio"] and result["Seconds"] == 3
    call("open", path="highlights.swisscut")
    assert call("inspect")["Sequences"][0]["Clips"][0]["Fx"]["Effects"] == [effect]
    print("PASS local model via external MCP agent:", effect, "preview, draft, export, editable reopen")
