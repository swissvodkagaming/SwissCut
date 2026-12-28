# SwissCut

<img src="Assets/SwissCut.png" width="64" alt="SwissCut icon">

SwissCut 0.3.0-alpha.1 is a local-first video, audio and still-image editor with separate Windows x64 (WPF) and Linux x86-64 (GTK) desktops. FFmpeg processes the media on your machine. Manual editing, saving and export need no account, AI service or network. There is no telemetry, watermark or subscription.

![SwissCut editing a generated test pattern](docs/editor.png)

## Linux x86-64

Download the separate **SwissCut-Linux-x64.tar.gz** package. Follow the [Linux installation and editing guide](docs/Linux.md) for dependencies, portable projects and local AI. Tested on Ubuntu 24.04 under Xvfb.

![Linux timeline and audio inspector](docs/linux-desktop.png)

## Windows x64

1. Use Windows 10 or 11 x64. CPU rendering is supported. NVIDIA, Intel and AMD encoding require compatible hardware and drivers. RAM, disk and decoding requirements depend on resolution, effects and track count. Start with proxies for large media.
2. Install a current full [FFmpeg build](https://ffmpeg.org/download.html) including ffprobe. Put both executables on PATH or beside SwissCut.exe and SwissCut.Cli.exe. Restart the app after changing PATH. Development used a Gyan full build with libx264 and FFmpeg's file-based filter graph option. Some features such as Whisper or pitch shifting require additional filters.
3. Extract the complete portable ZIP or run SwissCut-Setup.exe from [Releases](https://github.com/swissvodkagaming/SwissCut/releases). Start SwissCut.exe. The alpha is unsigned and includes its .NET runtime. For a source build see [development](DEVELOPER.md).

## Shared editing tools

Use In and Out to mark a section. Lift leaves a gap, ripple delete closes it, keep isolates the marked section and mute silences it. Open the stereo mix meter to spot overloads or jump to a peak. The picture inspector supports Fit, Fill, Stretch and separate edge crops. Sound includes parametric mid EQ, filters, de-essing and stereo width.

Choose Collect to move a project with its assets between systems. One asset copy per media entry is stored next to portable references. For application source recovery see [version history](docs/History.md).

## Windows workflows

- **Audio** — Import a recording, append it to an audio track, trim or split it and open Sound to adjust gain, balance, fades, EQ, dynamics and noise reduction. Audio-only timelines default to WAV. Select FLAC, MP3, AAC, Opus or Vorbis for other formats.
- **Images** — Add a photo on an empty default canvas to match its dimensions rounded up to even pixels. Stack layers and titles, crop, rotate, mask, blend or grade, then export the playhead frame as PNG, JPEG or WebP. A still-only composition defaults to PNG. This is a layer compositor without a brush or raw photo development tools.
- **Video** — Follow the timeline guide below. Ctrl+E queues an export to a new file. A PNG sequence is separate from a single still.
- **AI** — Open AI → AI settings, select a local server such as Ollama and test the connection. Select a model and save. Assistant proposes a change. Director can render and review drafts. Remote HTTPS providers require explicit setup and consent. See [AI setup and limits](docs/AI.md).
- **Codex and other agents** — Connect the local [MCP server and Python SDK](docs/Automation.md) or use [CLI recipes](tools/Automation/README.md). Each process edits its own project snapshot. Save a new project and open it in the editor to continue manually.

The alpha uses integer frame rates, an SDR pipeline and one active sequence. AI quality and optional API features vary by model. See [roadmap](ROADMAP.md) for open work.

## Windows preferences

Open the gear button to choose project, cache and model directories, keyboard shortcuts, preview proxies, CPU thread budget and the theme. Test hardware encoders there before selecting a GPU output. For a large source, try 540p and proxies. The preview setting never changes the export size or substitutes a proxy for the original at export.

## Make a cut

1. Open **Sequence → Sequence settings**. Choose the canvas and integer frame rate. The default is 1920 × 1080 at 30 fps. Use separate sequences for different aspect ratios.
2. Drop files onto the window or use **Import**. Click a source to preview it. Click its plus button or double-click to append. Drag its row to place it at a particular time. Drop a video with audio on an audio track to use only its sound.
3. Click the ruler to seek and return to Program. Use Space for playback, Left/Right for individual frames, Home/End to navigate and F11 for a full-screen preview. Click a clip to select it.
4. Press S to split at the playhead. Drag a clip to move it or an edge to trim. Alt-drag slips the source within its duration. Shift temporarily disables snapping. Ripple shifts later items on that track after a deletion or right-edge trim. Use Ctrl+wheel to zoom, Shift+wheel to scroll and F to fit. M adds or removes a marker.
5. Right-click a clip for roll, slide, freeze, crossfade, grouping and analysis tools. Rolling moves the cut on the left. Sliding changes both neighboring cuts. These require touching clips and enough unused source frames. Crossfade overlaps the incoming clip by up to half a second and pulls later clips on the same track earlier. Grouping links the horizontal movement of unlocked clips under the playhead.
6. Use the lock, speaker and eye in the track header. Upper tracks cover lower tracks. Same-track overlaps use clip list order. A hidden video's audio can remain audible. Muting the monitor affects playback alone. Use Mixer for track gains.
7. Use Ctrl+Z and Ctrl+Y for project history. Ctrl+D duplicates the selected item. Use Delete to remove it from the timeline. Removing an unused library entry leaves the source file in place.

## Picture and sound

Select a clip to adjust its speed, position, centered crop, rotation, opacity, chroma and luma keys, fades and entrance. Ellipse and rectangle masks have independent radii, feathering and inversion. Positions use percentages of the canvas, measured from its center. Color fields use #RRGGBB. Numeric fields apply on Enter or focus change. Use the Effects tab to append filters, then use Clip to reorder, remove, save or load the stack and other attributes as a .scstyle file.

For two recordings of the same event, right-click the clip you want to move and choose **Synchronize to audio**. Choose the fixed reference. The tool uses energy changes in up to three minutes of normal-speed sound and searches ±15 seconds around the reference start. Listen to the result. Repetitive or silent recordings can give ambiguous matches. Undo restores the earlier placement.

Use **Motion** to set position, scale and audio gain at the playhead. Set another key at a different frame to interpolate. Smooth easing uses a smoothstep curve. Click a saved key to load its values. When keys exist they take precedence over static transform and gain settings.

**Color** includes exposure, contrast, temperature, tint, shadows, highlights, RGB curve midpoints and embedded .cube LUTs. Scopes show an 8-bit snapshot of the current preview. **Sound** includes pan, gain, pitch in semitones, EQ and processing. Leave mix headroom. The master bus sums tracks without automatic normalization.

**Titles** inserts styled, editable text. Select a title, edit the text, then click Apply text. Drag the edges for timing. Import SRT, WebVTT or ASS as title clips. Subtitle export includes every title in the active sequence and preserves text and timing, with a default style. Original ASS formatting, tags and karaoke effects do not round-trip.

**Local captions** operates on the current audio mix. Select Tiny or Base and choose Download once, or supply the matching ggml-tiny.bin or ggml-base.bin file in your chosen model folder. Model files are separate from the installer. Download contacts Hugging Face and checks the published model checksum. Transcription works locally after installation. CPU is the tested path. The GPU request depends on the bundled Whisper backend. Review recognition and timings before delivery.

## Save, recover and move

Ctrl+S writes a .swisscut JSON project. The first save after opening a project asks for a fresh copy. Later saves update that working copy and retain history. Media exports always require unused names. A recovery file is written every 15 seconds while edits are pending. After an unclean exit, accept recovery on launch and Save As. Use File → Version history to open a previous save as a new project. Versions live beside the project in its .history directory. Save As duplicates the project without copying media.

Use **Collect project and media** to create a portable folder. Keep its contents together when moving it. If originals are unavailable, SwissCut checks beside the collected project. Right-click a library item to relink missing media. Source and cache paths are local. Default preferences, recovery and generated content live under %LOCALAPPDATA%\SwissCut. Cache cleanup targets generated previews, proxies and waveforms. Uninstalling leaves projects, user preferences and downloaded models intact.

## Deliver

Press I and O to mark the first and last included frames. The export dialog displays an exclusive end. Clear removes this selection. Ctrl+E opens the export dialog. Match the sequence or choose a preset. Changing the output aspect ratio recomposes layers in that canvas. Use a matching portrait sequence to preview vertical delivery.

Quality mode uses a lower number for higher quality. Bitrate modes target the requested rate where the encoder supports it. Container overhead and content affect final size. The dialog tests the selected GPU encoder with a short 720p frame before opening the destination picker. Choose a fresh output filename. Jobs use immutable project snapshots and run one at a time. Queue shows progress and cancellation. Existing outputs are protected. SwissCut checks duration, required streams and video size before publishing a single-file output.

Use H.264 CPU for compatibility, NVENC for supported NVIDIA hardware, or select another available codec. Output options include MP4, MOV, WebM, MKV, GIF, PNG frames and audio-only formats. Use ProRes 4444 or PNG frames for alpha. FFV1 is lossless with respect to the rendered 8-bit composition. The editor currently uses an SDR pipeline. A 10-bit output format cannot restore precision lost during processing.

For stuck playback, reduce preview resolution, try proxies or disable CUDA. If a GPU encoder fails, requeue with a software encoder. Reverse playback buffers the selected source segment. Split long reversed clips to reduce peak memory. See [Developer notes](DEVELOPER.md) and [Licenses](THIRD_PARTY_LICENSES.md).


Original source and artwork are licensed under [Apache-2.0](LICENSE). See [notices](NOTICE), [assets](ASSET_LICENSES.md) and [security](SECURITY.md).
