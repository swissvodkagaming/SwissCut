"""Run against the unpacked Linux distribution with a real GTK display or Xvfb."""
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import time
import traceback

here = Path(os.environ["SWISSCUT_CLI"]).resolve().parent
sys.path.insert(0,str(here))
from studio import Studio, Gtk, Gdk, GLib, Gst, theme

Gst.init(None)
theme()
root = Path(tempfile.mkdtemp(dir="work")).resolve()
media = root / "Test pattern.mp4"
subprocess.run(["ffmpeg","-v","error","-f","lavfi","-i","testsrc2=size=640x360:rate=30:duration=3",
                "-f","lavfi","-i","sine=frequency=520:duration=3","-c:v","libx264","-c:a","aac",media],check=True)
app = Studio()
app.player.props.audio_sink = Gst.ElementFactory.make("fakesink")
errors = []
def unexpected(*args):
    traceback.print_exception(*args)
    errors.append("unhandled GTK callback")
sys.excepthook=unexpected
def wait(condition):
    stop=time.monotonic()+30
    while not condition():
        if errors or time.monotonic()>stop:
            raise RuntimeError((app.status.get_text(),errors))
        GLib.MainContext.default().iteration(False)
        time.sleep(.005)

def idle():
    wait(lambda: not app.busy)

app.begin(root,files=[media])
wait(lambda: len(app.assets)==1 and not app.busy)
app.append(next(iter(app.assets.values())))
idle()
assert app.end==90,app.status.get_text()
app.clip_edit("style",fx={"HighPass":90,"Contrast":1.08,"Left":4,"Framing":"Fill"})
idle()
app.edit("title",text="SwissCut   •   Linux",start=0,length=60,fx={"Box":True,"In":.15})
idle()
app.seek(24)
wait(lambda:app.last_image is not None and app.waves)
assert len(app.seq["Clips"])==2
app.inspector.set_current_page(2)
app.timeline.set_zoom(0)
for _ in range(30):
    GLib.MainContext.default().iteration(False)
    time.sleep(.01)
image=Gdk.pixbuf_get_from_window(app.get_window(),0,0,app.get_allocated_width(),app.get_allocated_height())
image.savev("work/linux-desktop.png","png",[],[])
app.play()
wait(lambda:app.playing and app.head>24)
app.stop()
app.render(root/"cut.mp4",False,0,60)
wait(lambda:not app.job and not app.busy)
assert (root/"cut.mp4").is_file(),app.status.get_text()
app.call("save",path="cut.swisscut")
app.dirty=False
app.begin(root,root/"cut.swisscut")
idle()
assert app.end==90 and len(app.seq["Clips"])==2
assert not errors
print("PASS packaged GTK timeline, waveform, title, preview, GStreamer playback, export and editable reopen")
GLib.idle_add(app.destroy)
Gtk.main()
