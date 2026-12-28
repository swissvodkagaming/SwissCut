from widgets import Gtk, button, check, column, combo, field, grow, label, number, row, scroll


class Inspector(Gtk.Notebook):
    def __init__(self, editor):
        super().__init__()
        self.editor = editor
        self.set_size_request(294, 240)
        self.panels = []
        for name in ("Clip", "Color", "Sound", "Motion"):
            pane = column(gap=7)
            pane.set_name("panel")
            self.panels.append(pane)
            self.append_page(scroll(pane), label(name))

    def refresh(self):
        e = self.editor
        c = e.current_clip()
        for pane in self.panels:
            for child in pane.get_children():
                pane.remove(child)
        clip, grade, mix, motion = self.panels
        if not c:
            for pane in self.panels:
                pane.set_sensitive(True)
                pane.add(label("Sequence", "header"))
                s = e.seq
                pane.add(label(f"{s['Width']} × {s['Height']}   •   {s['Fps']} fps", "muted"))
                pane.add(button("Canvas and frame rate", e.sequence))
                pane.add(label("Select a clip to edit its properties.", "muted"))
            self.show_all()
            return
        fx = c["Fx"]
        track = e.seq["Tracks"][c["Lane"]]
        asset = e.assets.get(c["AssetId"])
        for pane in self.panels:
            pane.add(label(e.clip_name(c)[:31], "header"))
            pane.set_sensitive(not track["Locked"])

        def prop(pane, name, widget):
            line = row()
            grow(line, label(name))
            line.pack_end(widget, False, False, 0)
            pane.add(line)

        def adjust(**values):
            e.clip_edit("style", fx=values)

        def knobs(pane, specs):
            for name, key, low, high, step in specs:
                widget = number(fx[key], low, high, step)
                def save(w, k=key):
                    if w.get_value() != fx[k]:
                        adjust(**{k: w.get_value()})
                widget.connect("value-changed", save)
                prop(pane, name, widget)

        def toggle(pane, name, key):
            pane.add(check(name, fx[key], lambda enabled: adjust(**{key: enabled})))

        def select(pane, name, key, options):
            prop(pane, name, combo(options, fx[key], lambda value: adjust(**{key: value})))

        clip.add(label(f"{c['Start']} → {c['Start']+c['Length']}   •   {c['Length']} frames", "muted"))
        clip.add(row(button("Timing…", e.timing), button("Duplicate", lambda: e.clip_edit("copy_clip")),
                     button("Remove", e.remove_clip)))
        if asset and not asset["Still"]:
            clip.add(check("Reverse", c["Reverse"], lambda enabled: e.clip_edit("reverse", enabled=enabled)))
        if not asset and not c["Adjustment"] and not c["SequenceId"]:
            clip.add(button("Edit text…", lambda: e.title_clip(c)))
            font = field(fx["Font"])
            clip.add(font)
            font.connect("activate", lambda w: adjust(Font=w.get_text()))
            knobs(clip, [("Text size %", "Size", 1, 50, .5)])
            ink = Gtk.ColorButton()
            from widgets import Gdk
            color = Gdk.RGBA()
            color.parse(fx["Ink"])
            ink.set_rgba(color)
            def set_color(w):
                rgb = w.get_rgba()
                adjust(Ink="#" + "".join(f"{round(ch*255):02X}" for ch in (rgb.red, rgb.green, rgb.blue)))
            ink.connect("color-set", set_color)
            prop(clip, "Ink", ink)
            for key in ("Bold", "Box", "Outline", "Shadow"):
                toggle(clip, key, key)

        if not track["Audio"] and not c["Adjustment"] and not c["SequenceId"]:
            clip.add(label("Composition", "header"))
            select(clip, "Framing", "Framing", ["Fit","Fill","Stretch"])
            select(clip, "Blend", "Blend", ["normal","multiply","screen","difference","addition"])
            if not fx["Keys"]:
                knobs(clip,[("Scale %","Scale",1,400,1),("X %","X",-200,200,.5),("Y %","Y",-200,200,.5)])
            knobs(clip,[("Rotation","Rotate",-180,180,.5),("Opacity","Opacity",0,1,.01)])
            clip.add(label("Crop edges · percent", "header"))
            for key, other in (("Top","Bottom"),("Bottom","Top"),("Left","Right"),("Right","Left")):
                knobs(clip, [(key,key,0,98-fx[other],.5)])
            select(clip, "Mask", "Mask", ["None","Ellipse","Rectangle"])
            knobs(clip,[("Radius X","RadiusX",.01,1,.01),("Radius Y","RadiusY",.01,1,.01),
                        ("Feather","Feather",0,1,.01)])
            toggle(clip,"Invert mask","Invert")
            select(clip, "Entrance", "Transition", ["Fade","Slide left","Rise"])
            clip.add(button("Crossfade from previous", lambda: e.clip_edit("crossfade")))
            clip.add(label("Effects", "header"))
            effects = combo(e.effects)
            clip.add(effects)
            clip.add(button("Add effect", lambda: e.clip_edit("effect", name=effects.get_active_text())))
            for name, uid in zip(fx["Effects"], fx["EffectIds"]):
                prop(clip, name, button("Remove", lambda i=uid: e.clip_edit("remove_effect", effect=i)))
        knobs(clip,[("Fade in · s","In",0,3600,.05),("Fade out · s","Out",0,3600,.05)])
        if track["Audio"] or c["SequenceId"]:
            grade.add(label("Select a picture layer.", "muted"))
        else:
            knobs(grade,[("Brightness","Brightness",-1,1,.01),("Contrast","Contrast",0,3,.01),
                         ("Saturation","Saturation",0,3,.01),("Gamma","Gamma",.1,4,.01)])
            if not c["Adjustment"]:
                knobs(grade,[("Exposure","Exposure",-3,3,.05),("White balance · K","Temperature",1000,12000,50),
                             ("Tint","Tint",-1,1,.01),("Shadows","Shadows",-.24,.24,.01),
                             ("Highlights","Highlights",-.24,.24,.01),("Sharpen","Detail",0,3,.05),
                             ("Blur","Softness",0,30,.1)])
                grade.add(button("Load .cube LUT", e.lut))
            grade.add(button("Reset color", lambda: adjust(Brightness=0, Contrast=1, Saturation=1, Gamma=1,
                                                          Exposure=0, Temperature=6500, Tint=0, Shadows=0, Highlights=0)))
        if asset and asset["Audio"]:
            mix.add(button("Voice clarity", lambda: adjust(HighPass=85, MidHz=2800, Mid=2.5, MidQ=1,
                                                           DeEss=.3, Compress=True, Limit=True)))
            if not fx["Keys"]:
                knobs(mix, [("Gain ×","Volume",0,4,.05)])
            knobs(mix,[("Pan","Pan",-1,1,.05),("Stereo width","StereoWidth",0,2,.05),
                       ("Pitch · st","Pitch",-12,12,.5),("Bass · dB","Bass",-20,20,.5),
                       ("Mid · dB","Mid",-20,20,.5),("Mid · Hz","MidHz",20,20000,10),
                       ("Mid Q","MidQ",.1,10,.1),("Treble · dB","Treble",-20,20,.5),
                       ("High pass · Hz","HighPass",0,1000,5),("Low pass · Hz","LowPass",0,20000,100),
                       ("De-ess","DeEss",0,1,.05),("Tail fade · s","AudioOut",0,3600,.05)])
            for name in ("Denoise","Gate","Compress","Normalize","Limit","Echo"):
                toggle(mix,name,name)
            mix.add(button("Remove silence…", e.silence))
        else:
            mix.add(label("No audio on this clip.", "muted"))
        motion.add(label("Transform and gain", "header"))
        motion.add(button("Set keyframe at playhead", e.keyframe))
        motion.add(button("Clear keyframes", lambda: adjust(Keys=[])))
        for k in fx["Keys"]:
            motion.add(button(f"Frame {k['Frame']}   ·   {k['Scale']}%   ·   ×{k['Volume']}",
                              lambda f=k["Frame"]: e.seek(c["Start"]+f)))
        if asset and not asset["Still"]:
            motion.add(button("Stepped speed ramp…", e.ramp))
            if asset["W"]:
                motion.add(button("Track brightness center", lambda: e.clip_edit("track_motion", steps=16)))
        self.show_all()
