"""Frame-based timeline. Drag previews are transient until the mouse is released."""
import math
from widgets import Gtk, Gdk, clock


class Timeline(Gtk.DrawingArea):
    gutter, ruler, lane = 116, 28, 62

    def __init__(self, editor):
        super().__init__()
        self.editor = editor
        self.zoom = 78.0
        self.drag = None
        self.scrub = False
        self.set_can_focus(True)
        self.add_events(Gdk.EventMask.BUTTON_PRESS_MASK | Gdk.EventMask.BUTTON_RELEASE_MASK |
                        Gdk.EventMask.POINTER_MOTION_MASK | Gdk.EventMask.SCROLL_MASK)
        self.connect("draw", self.draw_timeline)
        self.connect("button-press-event", self.press)
        self.connect("button-release-event", self.release)
        self.connect("motion-notify-event", self.move)
        self.connect("scroll-event", self.wheel)

    def resize(self):
        e = self.editor
        self.set_size_request(self.gutter + 200 + int(e.end * self.unit),
                              self.ruler + self.lane * len(e.seq["Tracks"]))
        self.queue_draw()

    @property
    def unit(self):
        return self.zoom / self.editor.seq["Fps"]

    def set_zoom(self, factor):
        width = max(100, self.get_parent().get_allocated_width() - self.gutter - 24)
        value = self.zoom * factor if factor else width * self.editor.seq["Fps"] / max(30, self.editor.end)
        self.zoom = max(2, min(1500, value))
        self.resize()

    def wheel(self, _, event):
        if event.state & Gdk.ModifierType.CONTROL_MASK:
            self.set_zoom(1.25 if event.direction == Gdk.ScrollDirection.UP else .8)
            return True
        return False

    def frame(self, x):
        return max(0, round((x - self.gutter) / self.unit))

    def lane_at(self, y):
        return int((y - self.ruler) // self.lane)

    def press(self, _, ev):
        if ev.button != 1:
            return
        self.grab_focus()
        e = self.editor
        e.stop()
        t, lane = self.frame(ev.x), self.lane_at(ev.y)
        tracks = e.seq["Tracks"]
        if ev.x < self.gutter:
            if 0 <= lane < len(tracks):
                e.active_lane = lane
                if ev.y - self.ruler - self.lane * lane > 29:
                    key = "Muted" if ev.x < 38 else "Hidden" if ev.x < 75 else "Locked"
                    e.edit("track", track=tracks[lane]["Id"], **{key.lower(): not tracks[lane][key]})
                self.queue_draw()
            return
        hit = next((c for c in reversed(e.seq["Clips"]) if c["Lane"] == lane
                    and c["Start"] <= t < c["Start"] + c["Length"]), None)
        if hit:
            e.select(hit["Id"])
            e.active_lane = lane
            if not tracks[lane]["Locked"]:
                mode = "move"
                if hit["Length"] * self.unit > 25:
                    if (t-hit["Start"]) * self.unit < 7:
                        mode = "first"
                    elif (hit["Start"]+hit["Length"]-t) * self.unit < 7:
                        mode = "end"
                self.drag = (hit, mode, t, hit["Start"], hit["Start"]+hit["Length"], lane)
        else:
            self.scrub = True
        e.seek(t)

    def move(self, _, ev):
        e = self.editor
        if self.scrub:
            e.seek(self.frame(ev.x))
        if not self.drag:
            return
        c, mode, origin, _, _, _ = self.drag
        delta = self.frame(ev.x) - origin
        start, end = c["Start"], c["Start"] + c["Length"]
        lane = c["Lane"]
        if mode == "move":
            lane = max(0, min(self.lane_at(ev.y), len(e.seq["Tracks"])-1))
            start = max(0, start + delta)
            if e.snap.get_active():
                edges = [0, e.head]
                for b in e.seq["Clips"]:
                    if b["Id"] != c["Id"] and b["Lane"] == lane:
                        edges.extend([b["Start"], b["Start"]+b["Length"]])
                snap = min((edge-shift for edge in edges for shift in (0, c["Length"])),
                           key=lambda at: abs(at-start))
                if abs(snap-start)*self.unit < 7:
                    start = max(0, snap)
            end = start + c["Length"]
        elif mode == "first":
            start = max(start, min(end-1, start+delta))
        else:
            end = max(start+1, min(end, end+delta))
        self.drag = c, mode, origin, start, end, lane
        self.queue_draw()

    def release(self, *_):
        self.scrub = False
        if not self.drag:
            return
        c, mode, _, start, end, lane = self.drag
        self.drag = None
        e = self.editor
        if lane == c["Lane"] and start == c["Start"] and end == start + c["Length"]:
            self.queue_draw()
            return
        if mode == "move":
            e.edit("move", clip=c["Id"], start=start, track=e.seq["Tracks"][lane]["Id"])
        else:
            e.edit("trim", clip=c["Id"], first=start, end=end, ripple=e.ripple.get_active())
        self.queue_draw()

    def draw_timeline(self, _, cr):
        e = self.editor
        width, height = self.get_allocated_width(), self.get_allocated_height()
        x0, _, x1, _ = cr.clip_extents()
        def color(rgb):
            cr.set_source_rgb(*(int(rgb[n:n+2], 16)/255 for n in (0,2,4)))
        def rect(x,y,w,h,rgb):
            color(rgb)
            cr.rectangle(x,y,w,h)
            cr.fill()
        def text(x,y,value,rgb="e1e7f2",size=12):
            color(rgb)
            cr.set_font_size(size)
            cr.move_to(x,y)
            cr.show_text(str(value).replace("\n"," ")[:100])
        def pos(t):
            return self.gutter + t * self.unit
        rect(0,0,width,height,"13161c")
        fps = e.seq["Fps"]
        step = next(k for k in (1,2,5,10,15,30,60,120) if k*self.zoom > 87)
        for i in range(max(0, int((x0-self.gutter)/self.zoom/step)), int(x1/self.zoom/step)+1):
            x = pos(i*step*fps)
            rect(x,20,1,height-20,"252a33")
            text(x+5,17,clock(i*step*fps,fps)[0:8],"939db1",11)
        for i, t in enumerate(e.seq["Tracks"]):
            y = self.ruler+i*self.lane
            rect(0,y,width,1,"313642")
            rect(0,y+1,self.gutter-1,self.lane-2,"2c3341" if i==e.active_lane else "1d2028")
            text(9,y+21,t["Name"][:12])
            for j,k in enumerate(("Muted","Hidden","Locked")):
                text(11+36*j,y+46,("M","H","L")[j],"ff647e" if t[k] else "8e98af")
        for c in e.seq["Clips"]:
            start, end, lane = c["Start"], c["Start"]+c["Length"], c["Lane"]
            if self.drag and self.drag[0]["Id"] == c["Id"]:
                start, end, lane = self.drag[3:]
            x,y,w = pos(start), self.ruler + lane*self.lane+3, max(3,(end-start)*self.unit-1)
            if x+w < x0 or x > x1:
                continue
            a = e.assets.get(c["AssetId"])
            tint = "24695f" if e.seq["Tracks"][lane]["Audio"] else "83558e" if not a else "885c32" if a["Still"] else "285985"
            rect(x,y,w,self.lane-5,tint)
            if c["Id"] == e.selected:
                color("f9fcff")
                cr.set_line_width(1.7)
                cr.rectangle(x+1,y+1,w-2,self.lane-7)
                cr.stroke()
            cr.save()
            cr.rectangle(x+2,y+2,w-4,self.lane-9)
            cr.clip()
            text(x+7,y+17,e.clip_name(c))
            peaks = e.waves.get(c["AssetId"])
            if peaks and a:
                color("93dfda")
                for px in range(max(3,int(x0-x)), min(int(w)-2,int(x1-x)),2):
                    offset = (w-px if c["Reverse"] else px)/self.zoom*c["Speed"]
                    k = int((c["Offset"]+offset)/a["Seconds"]*len(peaks))
                    level = min(14, math.sqrt(peaks[min(len(peaks)-1,k)])*18)
                    cr.rectangle(x+px,y+37-level,1,level*2)
                cr.fill()
            for key in c["Fx"]["Keys"]:
                rect(pos(start+key["Frame"])-2,y+24,5,5,"ffd47c")
            cr.restore()
        for m in e.seq["Marks"]:
            rect(pos(m["Frame"]),18,6,9,"ffcc64")
        for frame in (e.inpoint, e.outpoint):
            if frame is not None:
                rect(pos(frame),0,1,height,"7adfcc")
        rect(pos(e.head),0,1.5,height,"fc4866")
        rect(pos(e.head)-4,0,10,9,"fc4866")
