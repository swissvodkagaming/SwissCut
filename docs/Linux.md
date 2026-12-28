# SwissCut on Linux

The separate Linux x86-64 edition combines a native GTK 3 desktop and the shared .NET 8 editing engine. The tarball includes its .NET runtime, Python client and notices. It uses your system's Python, GTK, GStreamer, Pango, Cairo and FFmpeg. The tested distribution is Ubuntu 24.04. Other distributions, ARM, Wayland-specific behavior and hardware encoding require separate verification.

## Install

Download SwissCut-Linux-x64.tar.gz and SHA256SUMS-linux.txt from the [same prerelease](https://github.com/swissvodkagaming/SwissCut/releases). From the download directory on Ubuntu run the following. Use a new empty extraction directory.

```sh
sha256sum -c SHA256SUMS-linux.txt
sudo apt install ffmpeg libpangocairo-1.0-0 python3-gi python3-gi-cairo gir1.2-gtk-3.0 gir1.2-gstreamer-1.0 gstreamer1.0-gtk3 gstreamer1.0-plugins-base gstreamer1.0-plugins-good gstreamer1.0-libav fonts-dejavu-core
mkdir SwissCut-0.3
tar -xzf SwissCut-Linux-x64.tar.gz -C SwissCut-0.3
./SwissCut-0.3/SwissCut/swisscut
```

## Editing

1. Choose a dedicated writable folder for one project, or import media directly to start in its parent directory. Place all media, LUTs and captions under the chosen folder. Use Open to resume a saved project.
2. Choose **Append**, or select a track header and use **Insert** at the playhead. Drag to move between lanes, trim either edge or zoom with Ctrl+wheel. Track headers toggle mute, hide and lock. Use S to split, Ctrl+D to duplicate, Delete to remove, Ctrl+Z to undo and Ctrl+Y to redo.
3. Select a clip and adjust the Clip, Color, Sound and Motion tabs. Add titles, timed captions or adjustment layers. Use the Sequence dialog for horizontal, square, vertical and 4K canvases. Use I and O to mark a range, then Range to lift, ripple-delete, isolate or mute it. Inspect stereo envelopes, peak, RMS and overloads in Mix meter.
4. Space renders a temporary playback draft for the selected range or the remainder of the timeline before playing locally through GStreamer. Scrubbing renders still previews. Large compositions can take time to start. Set a short range for faster reviews. Temporary playback files are removed on close.
5. **Save copy** writes a new .swisscut file. Use **Collect** to copy media alongside a portable project for another machine. Always transfer the whole collected folder. Existing absolute-path projects need collection on the original platform first. Text layout may vary with installed fonts.
6. Ctrl+E offers CPU and optional hardware video codecs, audio-only mixes, or single PNG, JPEG and WebP images at the current frame. The default follows the timeline content. All output files must have unused names inside the project directory.

## AI and automation

The Linux AI dialog lists local Ollama models at 127.0.0.1:11434. Select a model accepting JSON mode. Use zero passes for Assistant or one to four for Director. Prompts and timeline summaries stay with the selected local server. Review before applying. The Linux interface currently has no remote-provider settings or credential storage. Enable only trusted offline models. No AI service is needed for ordinary editing.

For [agent clients](Automation.md) replace the Windows command with the absolute path to SwissCut.Cli and the folder with a Linux path. Use the CLI directly for headless workflows. No WPF, Wine or X server is required for CLI tools. The desktop has its own private stdio session. It supports a subset of the Windows interface. Save frequently. The Linux desktop does not yet provide Windows session recovery, all scopes or every inspector control.

## Build and test

Install the .NET 8 SDK and system packages above. Run `bash linux/package.sh` in a clean checkout. Output is under release/linux. The Ubuntu workflow builds the native runtime package and tests CLI recipes, audio, image and video exports, MCP access controls, project relocation and a real GTK session under Xvfb. The desktop smoke test uses generated media and a simulated audio sink. Physical audio devices and GPU drivers remain system dependent.
