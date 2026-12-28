"""Native GTK controls for the Linux editor."""
import gi
gi.require_version("Gdk", "3.0")
gi.require_version("Gtk", "3.0")
gi.require_version("Gst", "1.0")
from gi.repository import Gdk, GdkPixbuf, GLib, Gst, Gtk


def row(*children, gap=6):
    box = Gtk.Box(spacing=gap)
    for child in children:
        box.pack_start(child, False, False, 0)
    return box


def column(*children, gap=6):
    box = row(*children, gap=gap)
    box.set_orientation(Gtk.Orientation.VERTICAL)
    return box


def grow(box, widget):
    box.pack_start(widget, True, True, 0)
    return widget


def split(vertical, a, b, position, first=True):
    pane = Gtk.Paned(orientation=Gtk.Orientation.VERTICAL if vertical else Gtk.Orientation.HORIZONTAL)
    pane.pack1(a, first, False)
    pane.pack2(b, not first, False)
    pane.set_position(position)
    return pane


def scroll(widget, horizontal=False):
    scroller = Gtk.ScrolledWindow()
    scroller.set_policy(Gtk.PolicyType.AUTOMATIC if horizontal else Gtk.PolicyType.NEVER,
                        Gtk.PolicyType.AUTOMATIC)
    scroller.add(widget)
    return scroller


def label(text="", style=None):
    widget = Gtk.Label(label=text, xalign=0)
    if style:
        widget.set_name(style)
    return widget


def button(text, action, style=None, hint=None):
    widget = Gtk.Button(label=text)
    if style:
        widget.set_name(style)
    if hint:
        widget.set_tooltip_text(hint)
    widget.connect("clicked", lambda *_: action())
    widget.set_can_focus(False)
    return widget


def combo(options, selected=None, changed=None):
    widget = Gtk.ComboBoxText()
    for option in options:
        widget.append_text(option)
    widget.set_active(options.index(selected) if selected in options else 0)
    if changed:
        widget.connect("changed", lambda w: changed(w.get_active_text()))
    return widget


def check(text, state, callback=None):
    widget = Gtk.CheckButton(label=text)
    widget.set_active(state)
    if callback:
        widget.connect("toggled", lambda w: callback(w.get_active()))
    return widget


def field(value=""):
    entry = Gtk.Entry()
    entry.set_text(str(value))
    return entry


def number(value, low, high, step=1):
    widget = Gtk.SpinButton.new_with_range(low, max(low, high), step)
    widget.set_value(value)
    widget.set_numeric(True)
    widget.set_width_chars(7)
    return widget


def pixbuf(data):
    loader = GdkPixbuf.PixbufLoader.new_with_type("png")
    loader.write(data)
    loader.close()
    return loader.get_pixbuf()


def clock(frame, fps):
    s, f = divmod(int(frame), fps)
    return f"{s//3600:02}:{s//60%60:02}:{s%60:02}:{f:02}"


def theme():
    settings = Gtk.Settings.get_default()
    settings.set_property("gtk-application-prefer-dark-theme", True)
    style = Gtk.CssProvider()
    style.load_from_data(b"""
    window, dialog, viewport, notebook, list, stack { background-color:#181b22; color:#f3f4fa; }
    label { color:#e5e8ef; font-size:13px; }
    #brand { font-size:17px; font-weight:700; color:white; }
    #header { font-size:12px; font-weight:bold; color:#f4f7ff; margin:5px 0; }
    #muted { color:#aeb7ca; font-size:12px; }
    #clock { font-family:monospace; font-size:14px; color:#ff6680; font-weight:bold; }
    #welcome { font-size:20px; font-weight:bold; }
    #panel { padding:10px; }
    #rail { padding:8px; background-color:#121419; }
    #canvas, #canvas stack { background-color:#0a0b0e; }
    #accent { background:#e93655; color:white; font-weight:bold; }
    #accent:hover { background:#fb4866; }
    #flat { background:transparent; }
    button, entry, spinbutton, combobox button { background:#292e39; color:#fafaff;
       border:1px solid #343946; border-radius:5px; box-shadow:none; text-shadow:none;
       padding:4px 8px; min-height:21px; }
    spinbutton button { border:0; padding:0 3px; }
    button:hover { background:#394050; }
    button:disabled { opacity:.48; }
    button:focus, entry:focus { border-color:#fc4b67; }
    notebook > header { background:#181b22; border:0; }
    notebook > header > tabs > tab { padding:6px 4px; min-height:20px; }
    notebook > header > tabs > tab:checked { box-shadow:inset 0 -2px #fc4965; }
    paned > separator { background:#0c0e12; min-height:5px; min-width:5px; }
    progressbar progress, scale highlight { background:#f34360; }
    row:selected { background:#323849; }
    """)
    Gtk.StyleContext.add_provider_for_screen(Gdk.Screen.get_default(), style, Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION)
