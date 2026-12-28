#!/usr/bin/python3
"""SwissCut Linux desktop. GTK handles input and display, SwissCut.Cli owns all editing state."""
import json
import os
from pathlib import Path
import shutil
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor

from widgets import Gtk, Gdk, Gst, GLib, button, check, clock, column, combo, field, grow, label, number, pixbuf, row, scroll, split, theme
from inspector import Inspector
from timeline import Timeline

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "tools" / "Automation"))
from swisscut import SwissCut


class Studio(Gtk.Window):
    def __init__(self, folder=None):
        super().__init__(title="SwissCut")
        self.set_default_size(1410, 870)
        self.set_icon_from_file(str(HERE / "SwissCut.png" if (HERE / "SwissCut.png").is_file()
                                    else HERE.parent / "Assets" / "SwissCut.png"))
        self.pool = ThreadPoolExecutor(max_workers=1)
        self.engine = self.root = self.temp = self.selected = None
        self.head = self.active_lane = self.end = self.generation = 0
        self.dirty = self.busy = self.playing = self.closing = False
        self.preview_timer = self.inpoint = self.outpoint = self.job = self.last_image = None
        self.waves = {}
        self.assets = {}
        self.effects = []
        self.seq = dict(Fps=30, Width=1920, Height=1080, Clips=[], Tracks=[], Marks=[])
        self.project = dict(Sequences=[self.seq])
        self.status = label("Choose a project folder or import media to begin.", "muted")
        self.status.set_ellipsize(3)
        self.progress = Gtk.ProgressBar()
        self.progress.set_size_request(145, -1)
        self.filename = label("Untitled", "muted")
        self.filename.set_ellipsize(3)
        self.name = "Untitled"
        self.inspector = Inspector(self)
        self.timeline = Timeline(self)
        self.library = column()
        self.library.set_name("panel")
        self.media_panel = column(label("PROJECT MEDIA", "header"), button("+  Import media", self.import_files, "accent"))
        self.media_panel.set_name("panel")
        self.media_panel.set_size_request(205, -1)
        grow(self.media_panel, scroll(self.library))
        self.media_panel.add(button("Add title", self.title_clip))
        self.media_panel.add(button("Import captions", self.subtitles))
        self.media_panel.add(button("Adjustment layer", self.adjustment))
        self.viewer = Gtk.Stack()
        self.viewer.set_name("canvas")
        self.viewer.set_size_request(320, 170)
        welcome = column(label("Start a new edit", "welcome"),
                         label("Video, audio and still images", "muted"),
                         button("Choose project folder", self.choose_root, "accent"),
                         button("Open .swisscut", self.open_dialog))
        welcome.set_halign(Gtk.Align.CENTER)
        welcome.set_valign(Gtk.Align.CENTER)
        self.viewer.add_named(welcome, "welcome")
        self.canvas = Gtk.DrawingArea()
        self.canvas.connect("draw", self.draw_preview)
        self.viewer.add_named(self.canvas, "picture")
        self.player = Gst.ElementFactory.make("playbin")
        sink = Gst.ElementFactory.make("gtksink")
        if not self.player or not sink:
            raise RuntimeError("Install gstreamer1.0-gtk3 and gstreamer1.0-plugins-base")
        self.player.props.video_sink = sink
        self.viewer.add_named(sink.props.widget, "play")
        bus = self.player.get_bus()
        bus.add_signal_watch()
        bus.connect("message", self.on_message)
        self.timecode = label(clock(0,30), "clock")
        self.info = label("", "muted")
        self.play_button = button("▶  Play", self.play)
        self.program = column(row(label("PROGRAM", "header"), self.info))
        self.program.set_name("panel")
        grow(self.program, self.viewer)
        transport = row(self.timecode, button("−1", lambda: self.seek(self.head-1)),
                        self.play_button, button("+1", lambda: self.seek(self.head+1)),
                        button("In", lambda: self.mark(True)), button("Out", lambda: self.mark(False)),
                        button("Clear", self.clear_range), button("Range…",self.range_edit))
        transport.set_halign(Gtk.Align.CENTER)
        self.program.add(transport)
        top = row(label("SwissCut", "brand"), button("Folder", self.choose_root), button("New", self.new),
                  button("Open", self.open_dialog), button("Save copy", self.save), button("Collect", self.collect),
                  button("Undo", lambda: self.edit("undo")), button("Redo", lambda: self.edit("redo")))
        top.set_name("rail")
        grow(top, self.filename)
        top.add(button("Sequence", self.sequence))
        top.add(button("AI", self.assist))
        top.add(button("Export  ↗", self.export, "accent"))
        self.snap = check("Snap", True)
        self.ripple = check("Ripple", False)
        bar = row(button("+ Video", lambda: self.edit("add_track", audio=False)),
                  button("+ Audio", lambda: self.edit("add_track", audio=True)),
                  button("Split", self.split_clip), button("Delete", self.remove_clip),
                  button("Marker", self.marker), self.snap, self.ripple, button("Analyze", self.analyze), button("Mix meter", self.measure_mix))
        bar.set_name("rail")
        grow(bar, label("M mute   H hide   L lock", "muted"))
        bar.add(button("−", lambda: self.timeline.set_zoom(.8)))
        bar.add(button("Fit", lambda: self.timeline.set_zoom(0)))
        bar.add(button("+", lambda: self.timeline.set_zoom(1.25)))
        lower = column(bar, gap=0)
        self.tracks = grow(lower, scroll(self.timeline, True))
        bottom = row()
        bottom.set_name("rail")
        grow(bottom, self.status)
        bottom.add(self.progress)
        self.cancel_button = button("Cancel", self.cancel)
        bottom.add(self.cancel_button)
        self.cancel_button.set_sensitive(False)
        content = column(top, gap=0)
        upper = split(False, split(False, self.media_panel, self.program, 228, False), self.inspector, 1075)
        grow(content, split(True, upper, lower, 555))
        content.add(bottom)
        self.add(content)
        self.connect("key-press-event", self.key)
        self.connect("delete-event", self.on_close)
        self.connect("destroy", self.shutdown)
        self.show_all()
        self.viewer.set_visible_child_name("welcome")
        self.inspector.refresh()
        if folder:
            path = Path(folder).resolve()
            self.begin(path.parent if path.is_file() else path, path if path.is_file() else None)

    def message(self, text, error=False):
        self.status.set_text(str(text).replace("\n", " ")[:350])
        self.status.set_tooltip_text(str(text)[:1800])
        if error:
            self.progress.set_fraction(0)

    def confirm(self, text):
        dialog = Gtk.MessageDialog(transient_for=self, modal=True, message_type=Gtk.MessageType.QUESTION,
                                   buttons=Gtk.ButtonsType.YES_NO, text=text)
        accepted = dialog.run() == Gtk.ResponseType.YES
        dialog.destroy()
        return accepted

    def form(self, title, fields, action="Apply"):
        dialog = Gtk.Dialog(title=title, transient_for=self, modal=True)
        dialog.add_buttons("Cancel", Gtk.ResponseType.CANCEL, action, Gtk.ResponseType.OK)
        dialog.set_default_response(Gtk.ResponseType.OK)
        pane = dialog.get_content_area()
        pane.set_border_width(16)
        pane.set_spacing(8)
        pane.set_size_request(385,-1)
        for key, widget in fields:
            line = row()
            if key:
                grow(line, label(key))
                line.add(widget)
            else:
                grow(line, widget)
            if isinstance(widget, Gtk.Entry):
                widget.set_activates_default(True)
            pane.add(line)
        dialog.show_all()
        accepted = dialog.run() == Gtk.ResponseType.OK
        for _, widget in fields:
            widget.get_parent().remove(widget)
        dialog.destroy()
        return accepted

    def choose(self, title, kind=Gtk.FileChooserAction.OPEN, multiple=False, extension=None, name=None):
        d = Gtk.FileChooserDialog(title=title, transient_for=self, action=kind)
        d.add_buttons("Cancel", Gtk.ResponseType.CANCEL, "Choose", Gtk.ResponseType.OK)
        d.set_select_multiple(multiple)
        if self.root:
            d.set_current_folder(str(self.root))
        if name:
            d.set_current_name(name)
        if extension:
            filt = Gtk.FileFilter()
            filt.set_name(extension)
            filt.add_pattern("*."+extension)
            d.add_filter(filt)
        paths = d.get_filenames() if d.run()==Gtk.ResponseType.OK else []
        d.destroy()
        return [Path(p) for p in paths]

    def ready(self):
        if self.busy or self.job:
            self.message("Wait for the current operation.")
            return False
        if not self.engine:
            self.message("Choose a project folder first.")
            return False
        return True

    def can_leave(self):
        if self.busy or self.job:
            self.message("Wait for completion or cancel the active job first.")
            return False
        return not self.dirty or self.confirm("Discard unsaved changes to this working timeline?")

    def run(self, operation, done, status="", foreground=True):
        if foreground and self.busy:
            self.message("An operation is already in progress.")
            return
        if foreground:
            self.busy = True
            self.message(status)
        def finish(future):
            if self.closing:
                return False
            if foreground:
                self.busy = False
                if not self.job:
                    self.cancel_button.set_sensitive(False)
            try:
                done(future.result())
            except Exception as exc:
                self.message(exc, True)
            return False
        self.pool.submit(operation).add_done_callback(lambda f: GLib.idle_add(finish,f))

    def begin(self, folder, path=None, files=None):
        folder = folder.resolve()
        if not self.can_leave():
            return
        self.stop()
        self.generation += 1
        def create():
            session = SwissCut(folder, "read,edit,save,render,ai", HERE / "SwissCut.Cli" if (HERE/"SwissCut.Cli").exists() else None)
            try:
                if path:
                    session.call("open",path=str(path))
                schema = session.call("schema")
                return session, session.call("inspect"), schema
            except Exception:
                session.__exit__(None,None,None)
                raise
        def complete(result):
            if self.engine:
                self.engine.__exit__(None,None,None)
            if self.temp:
                self.temp.cleanup()
            self.engine, project, self.schema = result
            self.effects = self.schema["effects"]
            self.root, self.temp = folder, None
            self.name = path.stem if path else "Untitled"
            self.head, self.selected, self.dirty, self.active_lane = 0, None, False, 0
            self.clear_range()
            self.waves.clear()
            self.last_image = None
            self.update(project)
            self.message(f"Project folder   {folder}")
            if files:
                self.add_files(files)
            else:
                self.load_waves()
        self.run(create,complete,"Opening workspace…")

    def choose_root(self):
        paths = self.choose("Choose a dedicated project folder", Gtk.FileChooserAction.SELECT_FOLDER)
        if paths:
            self.begin(paths[0])

    def new(self):
        if self.root:
            self.begin(self.root)
        else:
            self.choose_root()

    def open_dialog(self):
        paths = self.choose("Open project",extension="swisscut")
        if paths:
            self.begin(paths[0].parent,paths[0])

    def call(self, tool, **args):
        return self.engine.call(tool,**args)

    def edit(self, tool, **kwargs):
        if not self.ready():
            return
        self.stop()
        def change():
            self.call(tool,**kwargs)
            return self.call("inspect")
        def done(project):
            self.dirty = True
            self.update(project)
            self.message(tool.replace("_"," ").capitalize()+"   ·   Ctrl+Z to undo")
        self.run(change,done,"Applying edit…")

    def clip_edit(self, tool, **kwargs):
        if self.current_clip():
            self.edit(tool,clip=self.selected,**kwargs)
        else:
            self.message("Select a clip on the timeline first.")

    def current_clip(self):
        return next((c for c in self.seq["Clips"] if c["Id"]==self.selected),None)

    def clip_name(self, c):
        a = self.assets.get(c["AssetId"])
        return Path(a["Path"]).name if a else c["Text"]

    def select(self, uid):
        self.selected = uid
        self.inspector.refresh()
        self.timeline.queue_draw()

    def update(self, project):
        self.project = project
        self.seq = project["Sequences"][project["Index"]]
        self.assets = {a["Id"]:a for a in project["Media"]}
        self.end = max((c["Start"]+c["Length"] for c in self.seq["Clips"]),default=0)
        self.active_lane = min(self.active_lane,len(self.seq["Tracks"])-1)
        if not self.current_clip() and self.seq["Clips"]:
            self.selected = self.seq["Clips"][-1]["Id"]
        self.filename.set_text(self.name+("  •" if self.dirty else "")+"   /   "+self.seq["Name"])
        self.filename.set_tooltip_text(str(self.root))
        self.info.set_text(f"{self.seq['Width']} × {self.seq['Height']}   {self.seq['Fps']} fps")
        self.timeline.resize()
        self.inspector.refresh()
        self.refresh_library()
        self.seek(self.head)

    def refresh_library(self):
        for item in self.library.get_children():
            self.library.remove(item)
        for asset in self.assets.values():
            name = Path(asset["Path"]).name
            kind = "Image" if asset["Still"] else "Video" if asset["W"] else "Audio"
            title = label(name)
            title.set_ellipsize(3)
            title.set_tooltip_text(asset["Path"])
            card = column(title,label(f"{kind}   ·   {asset['Seconds']:.2f} s","muted"),
                          row(button("Append",lambda a=asset:self.append(a)),
                              button("Insert",lambda a=asset:self.append(a,True),hint="Place on active track at playhead")),
                          gap=3)
            self.library.add(card)
            self.library.add(Gtk.Separator())
        self.library.show_all()

    def import_files(self):
        paths = self.choose("Import video, audio or images",multiple=True)
        if not paths:
            return
        if not self.root:
            self.begin(paths[0].parent,files=paths)
        else:
            self.add_files(paths)

    def add_files(self, paths):
        if not self.ready():
            return
        if any(not p.is_relative_to(self.root) for p in paths):
            self.message("Import files inside the project folder. Copy outside files into that folder first.", True)
            return
        def load():
            errors = []
            for path in paths:
                try:
                    self.call("import_media",path=str(path))
                except ValueError as exc:
                    errors.append(str(exc))
            return self.call("inspect"),errors
        def done(result):
            self.dirty = True
            self.update(result[0])
            self.message(result[1][0] if result[1] else "Append media or select a track header and insert at the playhead.")
            self.load_waves()
        self.run(load, done, "Inspecting media…")

    def load_waves(self):
        for uid, a in self.assets.items():
            if uid in self.waves or not a["Audio"] or a["Seconds"]>600:
                continue
            client = self.engine
            def done(levels, key=uid):
                self.waves[key]=levels["Peaks"]
                self.timeline.queue_draw()
            self.run(lambda k=uid:client.call("analyze",asset=k,kind="waveform"),done,foreground=False)

    def append(self,asset,insert=False):
        action = dict(op="add_clip",asset=asset["Id"])
        if insert:
            action.update(start=self.head,track=self.seq["Tracks"][self.active_lane]["Id"])
        actions = []
        if not self.end and asset["Still"] and (self.seq["Width"],self.seq["Height"])==(1920,1080):
            actions.append(dict(op="sequence",width=(asset["W"]+1)&~1,height=(asset["H"]+1)&~1))
        self.selected = None
        self.edit("batch", actions=actions+[action])

    def save(self):
        if not self.ready():
            return
        path = self.destination("swisscut")
        if path:
            def saved(_):
                self.dirty=False
                self.name=path.stem
                self.filename.set_text(self.name+"   /   "+self.seq["Name"])
                self.message("Saved   "+str(path))
            self.run(lambda:self.call("save",path=str(path)),saved,"Saving copy…")

    def collect(self):
        if self.ready():
            name = field("Portable project")
            if self.form("Copy project and media",[("New subfolder",name)],"Collect"):
                folder = name.get_text()
                self.run(lambda:self.call("collect",folder=folder),lambda r:self.message("Collected   "+r["file"]),"Copying media…")

    def destination(self, ext):
        stem = self.name if self.name!="Untitled" else next((Path(a["Path"]).stem for a in self.assets.values()),self.name)
        for i in range(1,10001):
            name=stem+" - edited"+(f" {i}" if i>1 else "")+"."+ext
            if not (self.root/name).exists():
                break
        paths = self.choose("Save a new file in the project folder",Gtk.FileChooserAction.SAVE,name=name)
        if paths:
            path = paths[0]
            if path.suffix.lower()!="."+ext:
                path = path.with_name(path.name+"."+ext)
            if path.exists() or not path.is_relative_to(self.root):
                self.message("Choose an unused filename inside the project folder.",True)
            else:
                return path

    def sequence(self):
        if not self.ready():
            return
        seqs = self.project["Sequences"]
        options = [f"{i+1}   {s['Name']}" for i,s in enumerate(seqs)]
        active = combo(options+["New sequence"],options[self.project["Index"]])
        name = field(self.seq["Name"])
        w, h = number(self.seq["Width"],2,8192,2), number(self.seq["Height"],2,8192,2)
        fps = number(self.seq["Fps"],1,120)
        presets={"Custom":None,"Full HD":(1920,1080),"Vertical":(1080,1920),"Square":(1080,1080),"4K UHD":(3840,2160)}
        def set_size(key):
            if presets[key]:
                w.set_value(presets[key][0])
                h.set_value(presets[key][1])
        def load(widget):
            i=widget.get_active()
            if i==len(seqs):
                name.set_text(f"Sequence {i+1}")
                return
            s=seqs[i]
            name.set_text(s["Name"])
            w.set_value(s["Width"])
            h.set_value(s["Height"])
            fps.set_value(s["Fps"])
        active.connect("changed",load)
        if self.form("Sequence settings",[("Active",active),("Name",name),("Preset",combo(list(presets),changed=set_size)),
                                           ("Width",w),("Height",h),("Frame rate",fps)]):
            i=active.get_active()
            actions=[dict(op="new_sequence",name=name.get_text())] if i==len(seqs) else [dict(op="select_sequence",sequence=seqs[i]["Id"])]
            actions.append(dict(op="sequence",name=name.get_text(),width=w.get_value_as_int(),
                                height=h.get_value_as_int(),fps=fps.get_value_as_int()))
            self.clear_range()
            self.edit("batch",actions=actions)

    def timing(self):
        c=self.current_clip()
        start=number(c["Start"],0,10000000)
        length=number(c["Length"],1,10000000)
        speed=number(c["Speed"],.1,8,.05)
        tracks=self.seq["Tracks"]
        names=[str(i+1)+"  "+t["Name"] for i,t in enumerate(tracks)]
        target=combo(names,names[c["Lane"]])
        if self.form("Clip timing",[("Track",target),("Start frame",start),("Length before retiming",length),("Speed ×",speed)]):
            actions=[dict(op="move",clip=c["Id"],start=start.get_value_as_int(),track=tracks[target.get_active()]["Id"]),
                     dict(op="duration",clip=c["Id"],length=length.get_value_as_int())]
            if speed.get_value()!=c["Speed"]:
                actions.append(dict(op="speed",clip=c["Id"],speed=speed.get_value()))
            self.edit("batch",actions=actions)

    def title_clip(self, clip=None):
        if not self.ready():
            return
        entry=field(clip["Text"] if clip else "Title")
        if self.form("Title",[("",entry)]) and entry.get_text():
            if clip:
                self.clip_edit("edit_title",text=entry.get_text())
            else:
                self.selected=None
                self.edit("title", text=entry.get_text(), start=self.head, length=3*self.seq["Fps"])

    def adjustment(self):
        if self.ready():
            self.selected=None
            self.edit("adjustment",start=self.head,length=max(1,self.end-self.head),fx={"Contrast":1.05})
            self.inspector.set_current_page(1)

    def subtitles(self):
        if self.ready():
            paths=self.choose("Open SRT, VTT or ASS captions")
            if paths:
                self.edit("import_subtitles",path=str(paths[0]))

    def lut(self):
        paths=self.choose("Choose a color LUT",extension="cube")
        if paths:
            self.clip_edit("lut",path=str(paths[0]))

    def keyframe(self):
        c=self.current_clip()
        frame=self.head-c["Start"]
        if not 0<=frame<c["Length"]:
            self.message("Place the playhead inside the selected clip.",True)
            return
        key=next((k for k in c["Fx"]["Keys"] if k["Frame"]==frame),c["Fx"])
        fields=[(k,number(key[k],lo,hi,step)) for k,lo,hi,step in
                [("X",-200,200,.5),("Y",-200,200,.5),("Scale",1,400,1),("Volume",0,4,.05)]]
        if self.form("Keyframe at "+str(frame), fields):
            self.clip_edit("keyframe",frame=frame,**{k.lower():w.get_value() for k,w in fields})

    def ramp(self):
        start,end,count=number(.5,.1,8,.1),number(2,.1,8,.1),number(8,2,64)
        if self.form("Stepped speed ramp",[("Start ×",start),("End ×",end),("Segments",count)]):
            self.clip_edit("speed_ramp",steps=count.get_value_as_int(),to=end.get_value(),**{"from":start.get_value()})

    def marker(self):
        name=field("Marker "+str(len(self.seq["Marks"])+1))
        if self.ready() and self.form("Add marker",[("Label",name)]):
            self.edit("marker",frame=self.head,text=name.get_text())

    def remove_clip(self):
        self.clip_edit("remove",ripple=self.ripple.get_active())

    def split_clip(self):
        self.clip_edit("split",frame=self.head)

    def silence(self):
        db, seconds = number(-40,-96,0), number(.4,.05,30,.05)
        if self.form("Remove silence on this lane",[("Threshold · dB",db),("Minimum seconds",seconds)],"Remove gaps"):
            self.clip_edit("remove_silence",threshold=db.get_value(),minimum=seconds.get_value())

    def analyze(self):
        c=self.current_clip()
        if not c or not c["AssetId"]:
            self.message("Choose a source clip first.")
            return
        a=self.assets[c["AssetId"]]
        options=(["Video cuts"] if a["W"] else [])+(["Beats","Waveform"] if a["Audio"] else [])
        mode=combo(options)
        if not self.form("Analyze media",[("Detect",mode)],"Analyze"):
            return
        kind={"Video cuts":"scenes","Beats":"beats","Waveform":"waveform"}[mode.get_active_text()]
        def done(result):
            if kind=="waveform":
                self.waves[a["Id"]]=result["Peaks"]
                self.timeline.queue_draw()
                self.message(f"Waveform loaded   ·   {len(result['Gaps'])} silent sections")
                return
            frames={round((t-c["Offset"])*self.seq["Fps"]/c["Speed"]) for t in result["seconds"]}
            frames=sorted(n for n in frames if 0<n<c["Length"])[:256]
            if not frames:
                self.message("No markers found inside this clip.")
                return
            if self.confirm(f"Place {len(frames)} markers on the timeline?"):
                self.edit("batch",actions=[dict(op="marker",frame=c["Start"]+(c["Length"]-n if c["Reverse"] else n),text=kind) for n in frames])
        self.run(lambda:self.call("analyze",asset=a["Id"],kind=kind),done,"Analyzing locally…")

    def measure_mix(self):
        if not self.ready() or not self.end:
            return
        first,end=self.inpoint or 0,self.outpoint or self.end
        self.run(lambda:self.call("mix_meter",first=first,end=end),self.show_mix,"Measuring the rendered stereo mix…")
        self.cancel_button.set_sensitive(True)

    def show_mix(self, meter):
        first,end=meter["First"],meter["End"]
        cursor=number(first,first,end-1)
        fields=[]
        def draw(view,cr,channel):
            w=view.get_allocated_width()
            cr.set_source_rgb(.05,.07,.09)
            cr.paint()
            data=channel["Envelope"]
            for i,peak in enumerate(data):
                amp=47*min(1,peak)
                cr.set_source_rgb(*((1,.27,.4) if peak>1 else (.37,.81,.73)))
                cr.rectangle(w*i/len(data),50-amp,1,amp*2)
                cr.fill()
            cr.set_source_rgb(1,1,1)
            cr.rectangle(w*(cursor.get_value()-first)/(end-first),0,2,100)
            cr.fill()
        def choose(view,event):
            cursor.set_value(first+int((end-first)*event.x/view.get_allocated_width()))
        for name in ("Left","Right"):
            c=meter[name]
            fields.append(("",label(f"{name}    Peak {c['PeakDb']} dBFS    RMS {c['RmsDb']} dBFS    {c['Overloads']} samples above full scale")))
            canvas=Gtk.DrawingArea()
            canvas.set_size_request(620,100)
            canvas.connect("draw",draw,c)
            canvas.add_events(Gdk.EventMask.BUTTON_PRESS_MASK)
            canvas.connect("button-press-event",choose)
            cursor.connect("value-changed",lambda w,area=canvas:area.queue_draw())
            fields.append(("",canvas))
        fields.append(("Click either waveform to select a frame",cursor))
        if self.form("Stereo mix before encoding",fields,"Jump to frame"):
            self.seek(cursor.get_value_as_int())

    def assist(self):
        if not self.ready():
            return
        def request(models):
            if not models:
                self.message("Load a local model in Ollama first.")
                return
            model=combo(list(models))
            prompt=field()
            prompt.set_placeholder_text("Describe your edit")
            passes=number(0,0,4)
            if not self.form("Local AI · Ollama",[("Model",model),("",prompt),("Director passes (0 for Assistant)",passes),
                ("",label("Sends timing and settings to localhost. No media attachments.","muted"))],"Plan"):
                return
            args=dict(model=model.get_active_text(),prompt=prompt.get_text(),passes=passes.get_value_as_int())
            def review(plan):
                text=Gtk.TextView(editable=False,wrap_mode=Gtk.WrapMode.WORD_CHAR)
                text.get_buffer().set_text(plan["Report"])
                box=scroll(text)
                box.set_size_request(580,360)
                fields=[("",box)]
                if plan["Draft"]:
                    fields.append(("",button("Open draft",lambda:Gtk.show_uri_on_window(self,Path(plan["Draft"]).as_uri(),Gdk.CURRENT_TIME))))
                if self.form("Review editable changes",fields,"Apply to timeline"):
                    self.edit("apply_plan")
            self.run(lambda:self.call("local_plan",**args),review,"Planning locally…")
            self.cancel_button.set_sensitive(True)
        self.run(lambda:self.call("local_models"),request,"Connecting to Ollama on this computer…")

    def draw_preview(self, _, cr):
        w,h=self.canvas.get_allocated_width(),self.canvas.get_allocated_height()
        cr.set_source_rgb(.04,.045,.055)
        cr.paint()
        if self.last_image:
            p=self.last_image
            scale=min(w/p.get_width(),h/p.get_height())
            cr.translate((w-scale*p.get_width())/2,(h-scale*p.get_height())/2)
            cr.scale(scale,scale)
            Gdk.cairo_set_source_pixbuf(cr,p,0,0)
            cr.paint()

    def seek(self, frame):
        self.stop()
        self.head=max(0,min(frame,self.end-1))
        self.timecode.set_text(clock(self.head,self.seq["Fps"]))
        self.timeline.queue_draw()
        self.generation+=1
        if self.preview_timer:
            GLib.source_remove(self.preview_timer)
            self.preview_timer=None
        if not self.end:
            self.viewer.set_visible_child_name("welcome")
            return
        self.viewer.set_visible_child_name("picture")
        version=self.generation
        frame=self.head
        client=self.engine
        def done(data):
            if version==self.generation and data:
                self.last_image=pixbuf(data[0])
                self.canvas.queue_draw()
        def sample():
            self.preview_timer=None
            self.run(lambda:client.call("frame",frame=frame,width=800) if version==self.generation else None,
                     done,foreground=False)
            return False
        self.preview_timer=GLib.timeout_add(110,sample)

    def mark(self, first):
        if first:
            self.inpoint=self.head
        else:
            self.outpoint=self.head+1
        self.timeline.queue_draw()

    def clear_range(self):
        self.inpoint=self.outpoint=None
        self.timeline.queue_draw()

    def range_edit(self):
        if not self.ready() or self.inpoint is None or self.outpoint is None:
            self.message("Set In and Out first with I and O.")
            return
        modes={"Ripple delete":"extract","Leave a gap":"lift","Keep only selection":"keep","Mute selection":"mute"}
        choice=combo(list(modes))
        if self.form("Edit all unlocked tracks",[("Range",choice)]):
            self.edit("range_edit",first=self.inpoint,end=self.outpoint,mode=modes[choice.get_active_text()])
            self.clear_range()

    def export(self):
        if not self.ready() or not self.end:
            return
        formats=[f for f in self.schema["formats"]]
        visible=[self.assets.get(c["AssetId"]) for c in self.seq["Clips"] if not self.seq["Tracks"][c["Lane"]]["Audio"]]
        photo=any(a and a["Still"] for a in visible) and all(not a or a["Still"] for a in visible) and not any(
            self.assets.get(c["AssetId"],{}).get("Audio") for c in self.seq["Clips"])
        default="png" if photo else "mp4" if visible else "wav"
        labels=[f["Title"]+"   ."+f["Ext"] for f in formats]
        fmt=combo(labels,next(name for f,name in zip(formats,labels) if f["Ext"]==default))
        quality=number(18,0,51)
        w,h=number(self.seq["Width"],2,8192,2), number(self.seq["Height"],2,8192,2)
        first,last=number(self.inpoint or 0,0,self.end-1),number(self.outpoint or self.end,1,self.end)
        if self.form("Export a new file",[("Format",fmt),("Width",w),("Height",h),("Quality · lower is better",quality),
                  ("First frame",first),("End · exclusive",last),("",label("Still images use the current playhead frame.","muted"))],"Choose file"):
            option=formats[fmt.get_active()]
            path=self.destination(option["Ext"])
            if not path:
                return
            start,end=first.get_value_as_int(),last.get_value_as_int()
            if option["Ext"] in ("png","jpg","webp"):
                start,end=self.head,self.head+1
            codec=option["Pixel"] if option["Video"]=="prores_ks" else option["Video"] or option["Audio"]
            self.render(path,False,start,end,width=w.get_value_as_int(),height=h.get_value_as_int(),
                        quality=quality.get_value_as_int(),codec=codec)

    def render(self,path,preview,start,end,**kwargs):
        if self.job:
            self.message("An export is already active.")
            return
        self.stop()
        self.job="pending"
        def started(response):
            self.job=response["job"]
            self.cancel_button.set_sensitive(True)
            def poll():
                if not self.job or self.closing:
                    return False
                self.run(lambda:self.call("job",job=response["job"]),progress,foreground=False)
                return False
            def progress(info):
                self.progress.set_fraction(info["progress"])
                if info["state"]=="rendering":
                    GLib.timeout_add(180,poll)
                    return
                self.job=None
                self.cancel_button.set_sensitive(False)
                if info["state"]!="complete":
                    self.message(info["error"] or info["state"],True)
                elif preview:
                    self.play_file(path,start)
                else:
                    self.message("Exported   "+str(path))
            progress(response)
        def launch():
            try:
                return self.call("render",path=str(path),draft=preview,start=start,end=end,**kwargs)
            except Exception:
                self.job=None
                raise
        self.run(launch,started,"Building playback preview…" if preview else "Exporting…")

    def cancel(self):
        if self.job and self.job!="pending":
            uid=self.job
            self.run(lambda:self.call("cancel",job=uid),lambda _:None,foreground=False)
        elif self.busy:
            self.engine.cancel_current()

    def play(self):
        if self.playing:
            self.seek(self.head)
        elif self.end and self.ready() and not self.job:
            if self.temp:
                self.temp.cleanup()
            self.temp=tempfile.TemporaryDirectory(prefix=".swisscut-preview-",dir=self.root)
            start=self.inpoint if self.inpoint is not None else self.head
            end=min(self.outpoint or self.end,self.end)
            if start>=end-1:
                start=0
            self.render(Path(self.temp.name)/"preview.mp4",True,start,end)

    def play_file(self,path,start):
        self.playing=True
        self.play_button.set_label("Ⅱ  Pause")
        self.viewer.set_visible_child_name("play")
        self.player.props.uri=path.as_uri()
        self.player.set_state(Gst.State.PLAYING)
        self.message("Playing a local draft")
        def tick():
            if not self.playing:
                return False
            ok,pos=self.player.query_position(Gst.Format.TIME)
            if ok:
                self.head=min(self.end-1,start+int(pos*self.seq["Fps"]/Gst.SECOND))
                self.timecode.set_text(clock(self.head,self.seq["Fps"]))
                self.timeline.queue_draw()
            return True
        GLib.timeout_add(40,tick)

    def on_message(self, bus, msg):
        if msg.type in (Gst.MessageType.EOS,Gst.MessageType.ERROR):
            self.stop()
            if msg.type==Gst.MessageType.ERROR:
                self.message(msg.parse_error()[0],True)
            else:
                self.seek(self.head)

    def stop(self):
        if self.playing:
            self.player.set_state(Gst.State.NULL)
            self.playing=False
            self.play_button.set_label("▶  Play")
            self.viewer.set_visible_child_name("picture")

    def key(self, _, ev):
        if isinstance(self.get_focus(),(Gtk.Entry,Gtk.TextView)):
            return False
        key=Gdk.keyval_name(ev.keyval)
        if ev.state & Gdk.ModifierType.CONTROL_MASK:
            actions={"s":self.save,"o":self.open_dialog,"n":self.new,"i":self.import_files,"e":self.export,
                     "z":lambda:self.edit("undo"),"y":lambda:self.edit("redo"),"d":lambda:self.clip_edit("copy_clip")}
        else:
            actions={"space":self.play,"Left":lambda:self.seek(self.head-1),"Right":lambda:self.seek(self.head+1),
                     "s":self.split_clip,"Delete":self.remove_clip,"m":self.marker,"f":lambda:self.timeline.set_zoom(0),
                     "i":lambda:self.mark(True),"o":lambda:self.mark(False),"Home":lambda:self.seek(0)}
        if key in actions:
            actions[key]()
            return True
        return False

    def on_close(self,*_):
        return not self.can_leave()

    def shutdown(self,*_):
        self.closing=True
        self.stop()
        self.pool.shutdown(wait=True,cancel_futures=True)
        if self.engine:
            self.engine.__exit__(None,None,None)
        if self.temp:
            self.temp.cleanup()
        Gtk.main_quit()


if __name__=="__main__":
    Gst.init(None)
    theme()
    window=Studio(sys.argv[1] if len(sys.argv)>1 else None)
    Gtk.main()
