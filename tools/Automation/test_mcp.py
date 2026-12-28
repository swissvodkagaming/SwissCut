"""Run against SWISSCUT_CLI. Only synthetic media is generated."""
import asyncio
import json
import shutil
import hashlib
import os
from pathlib import Path
import subprocess
import tempfile
from swisscut import SwissCut

exe = Path(os.environ["SWISSCUT_CLI"]).resolve()
Path("work").mkdir(exist_ok=True)
folder = Path(tempfile.mkdtemp(dir="work")).resolve()
print(folder)


def media(path, *args):
    subprocess.run(["ffmpeg", "-v", "error", "-f", "lavfi", *args, folder / path], check=True)


def reject(tool, **kwargs):
    try:
        sc.call(tool, **kwargs)
    except ValueError:
        return
    raise AssertionError(tool)


def digest():
    return [hashlib.sha256((folder / f).read_bytes()).digest() for f in ("input.mp4", "audio.wav", "photo.png")]


media("input.mp4", "-i", "testsrc2=s=320x180:r=30:d=3", "-f", "lavfi", "-i", "sine=d=3", "-c:v", "libx264", "-c:a", "aac")
media("audio.wav", "-i", "sine=d=3", "-af", "volume=enable='between(t,1,2)':volume=0")
media("photo.png", "-i", "color=blue:s=320x180", "-frames:v", "1")
before = digest()
with SwissCut(folder) as sc:
    reject("save", path="bad.swisscut")
    reject("create")
    reject("probe", path="../input.mp4")
    if os.name != "nt":
        (folder / "link.mp4").symlink_to(folder / "input.mp4")
        reject("probe", path="link.mp4")
        reject("probe", path=str(folder).upper() + "/input.mp4")
    reject("probe", path="input.mp4:secret.wav")
    reject("probe", path="input.mp4", unknown=0)

with SwissCut(folder, "edit,save,render") as sc:
    print(len(sc.tools()), "tools")
    call = sc.call
    call("create", width=320, height=180)
    a = call("import_media", path="input.mp4")["Id"]
    call("add_clip", asset=a)
    assert len(call("analyze", asset=a, kind="motion")) > 0
    call("analyze", asset=a, kind="beats")
    call("analyze", asset=a, kind="scenes")
    clip = call("inspect")["Sequences"][0]["Clips"][0]["Id"]
    checkpoint = call("checkpoint")["checkpoint"]
    reject("batch", actions=[dict(op="split", clip=clip, frame=15), dict(op="style", clip=clip, fx={"Volume": -5})])
    assert len(call("inspect")["Sequences"][0]["Clips"]) == 1
    call("batch", actions=[dict(op="effect", clip=clip, name="Vignette"),
                           dict(op="style", clip=clip, fx={"Saturation": .6, "Pan": .25}),
                           dict(op="title", text="Test", start=0, length=35, fx={"In": .2})])
    call("undo")
    call("redo")
    call("save", path="edit.swisscut")
    portable = Path(call("collect", folder="Travel")["file"])
    assert portable.is_file() and not Path(json.loads(portable.read_bytes())["Media"][0]["Path"]).is_absolute()
    moved = folder / "Moved"
    shutil.copytree(portable.parent, moved)
    call("open", path="Moved/Project.swisscut")
    assert Path(call("inspect")["Media"][0]["Path"]).parent == moved
    reject("collect", folder="../elsewhere")
    reject("collect", folder="Travel")
    reject("save", path="edit.swisscut")
    reject("render", path="input.mp4")
    reject("render", path="../outside.mp4")
    call("open", path="edit.swisscut")
    (folder / "preview.png").write_bytes(call("frame", frame=10)[0])
    call("contact_sheet", frame=0, count=4, interval=20, path="sheet.png")
    assert sc.export("draft.mp4", draft=True, end=30)["Seconds"] == 1
    assert sc.export("finished.mp4")["Seconds"] == 3
    call("restore", checkpoint=checkpoint)
    for mode in ("mute","keep","extract","lift"):
        info = call("range_edit", first=15, end=45, mode=mode)
        assert info["frames"] == {"mute":90, "keep":30, "extract":60, "lift":90}[mode]
        if mode=="mute":
            assert call("inspect")["Sequences"][0]["Clips"][1]["Fx"]["Volume"]==0
        call("undo")
    call("speed_ramp", clip=clip, steps=3, **{"from": .5, "to": 2})
    call("adjustment", start=0, length=40, fx={"Brightness": .1})
    call("new_sequence", name="Parent")
    call("nest", sequence=call("inspect")["Sequences"][0]["Id"], start=0)
    sc.export("nested.mp4")
    call("create", width=320, height=180)
    audio = call("import_media", path="audio.wav")["Id"]
    call("add_clip", asset=audio, fx={"Volume": .7, "In": .25, "Normalize": True})
    clip = call("inspect")["Sequences"][0]["Clips"][0]["Id"]
    assert call("remove_silence", clip=clip)["frames"] < 90
    call("style",clip=clip,fx={"HighPass":85,"Mid":3,"MidQ":1.3,"MidHz":2700,"LowPass":15000,"DeEss":.3,"StereoWidth":1.25})
    reject("style",clip=clip,fx={"MidQ":-1})
    meter = call("mix_meter")
    assert -140 < meter["Left"]["RmsDb"] < 0 and len(meter["Right"]["Envelope"])==1024
    reject("mix_meter",first=20,end=10)
    assert sc.export("mix.wav")["Audio"]
    call("create", width=320, height=180)
    photo = call("import_media", path="photo.png")["Id"]
    call("add_clip", asset=photo, fx={"Rotate": 15, "Blend": "screen", "Left": 12, "Top": 8, "Framing":"Fill", "Detail": .5, "Softness": .4})
    for ext in ("png", "jpg", "webp"):
        assert sc.export("image." + ext)["W"] == 320
    clip=call("inspect")["Sequences"][0]["Clips"][0]["Id"]
    reject("style",clip=clip,fx={"Left":80,"Right":35})
    call("style",clip=clip,fx={"Framing":"Stretch"})
    call("copy_clip", clip=clip)
    assert call("frame",frame=1)[0].startswith(bytes([137])+b"PNG")
    assert before == digest()
    print("PASS transactional edits, rollback, permissions, renders and preserved originals")


async def protocol():
    from mcp import ClientSession, StdioServerParameters
    from mcp.client.stdio import stdio_client
    server = StdioServerParameters(command=str(exe), args=["mcp", str(folder), "edit,render,save"])
    async with stdio_client(server) as streams, ClientSession(*streams) as session:
        await session.initialize()
        tools = await session.list_tools()
        assert "render" in {tool.name for tool in tools.tools}
        result = await session.call_tool("open", {"path": "edit.swisscut"})
        assert not result.isError, result
        result = await session.call_tool("frame", {"frame": 0})
        assert result.content[-1].type == "image", result.content[0].text
        print("PASS official MCP client")


asyncio.run(protocol())
