"""Run with a dedicated folder containing gameplay.mp4 and optionally cues.srt."""
import sys
from pathlib import Path
from swisscut import SwissCut

root = Path(sys.argv[1]).resolve()
with SwissCut(root, "edit,save,render") as client:
    call = client.call
    call("create", width=1280, height=720, fps=30)
    source = call("import_media", path="gameplay.mp4")
    cuts = call("analyze", asset=source["Id"], kind="scenes")["seconds"]
    actions = []
    for time in [0, *cuts[:3]]:
        frames = min(90, int((source["Seconds"] - time) * 30))
        if frames > 0:
            actions.append(dict(op="add_clip", asset=source["Id"], offset=time, length=frames,
                                fx={"In": .1, "Out": .2, "Contrast": 1.1, "Effects": ["Vignette"]}))
    actions.append(dict(op="title", start=0, length=60, text="Highlights", fx={"In": .4, "Transition": "Rise"}))
    call("batch", actions=actions)
    if (root / "cues.srt").is_file():
        call("import_subtitles", path="cues.srt")
    call("save", path="trailer.swisscut")
    for filename in ("draft.mp4", "trailer.mp4", "mix.wav"):
        print(client.export(filename, draft=filename == "draft.mp4"))
    print(call("events"))
