# SwissCut development

See the [Linux build guide](docs/Linux.md) and [source recovery policy](docs/History.md). Both desktops use Core and Engine. Linux uses Pango/Cairo for titles and GStreamer for playback.

## Windows build

Build from the repository root on Windows x64 with .NET 8 SDK, current Windows Desktop runtime packs and a full FFmpeg build on PATH. The tested toolchain used SDK 8.0.428, runtime packs 8.0.34 and Inno Setup 6.7.3. Python 3.12 is used for the optional SDK and client tests.

```powershell
dotnet build SwissCut.csproj
dotnet build tools/Automation/SwissCut.Cli.csproj
dotnet run --project tests -- cpu
dotnet run --project tests -- formats
powershell -NoProfile -File tools/Package.ps1
$env:SWISSCUT_CLI = (Resolve-Path release/0.3.0-alpha.1/SwissCut/SwissCut.Cli.exe).Path
python tools/Automation/test_cli.py
python -m pip install mcp==1.28.1
python tools/Automation/test_mcp.py
```

Packaging creates a fresh staging folder under release/0.3.0-alpha.1 and refuses to replace an existing build. Use -Offline for cached runtime packs. The CLI and editor ship as separate self-contained executables. The Inno compiler is optional. Verify.ps1 tests an isolated installer and uninstall. Run tests without the cpu argument on a CUDA/NVENC system. Use the ollama or director test argument followed by an installed model ID for live local tests.

Test fixtures are generated under work. Place a short voice.wav and verified ggml-tiny.bin there to enable the optional transcription test. Set SWISSCUT_AUDIO_TEST=1 to include muted WinMM playback. GPU tests require an NVIDIA device. The installer accepts /VERIFY=1 for test runs with shortcuts redirected under the installation directory and no uninstall registration.

## Code map

- Core/Project.cs and Edits.cs hold frame positions, source seconds, independent tracks and sequence edits. Timeline intervals are half-open. Each .swisscut document is versioned JSON. A save creates a temporary sibling, flushes it, creates an optional previous version, then replaces the destination. The editor keeps up to 100 project snapshots for undo.
- Engine/Media.cs launches child processes without a shell. Graph.cs converts an immutable render request to a temporary FFmpeg filter script and title images. It clips inputs to the requested range, normalizes frame rate and stereo sound, composites bottom-to-top, and mixes layers. Playback and export both use this compiler. Project-provided strings must never be treated as shell or filter expressions.
- Playback.cs runs a BGRA stream and parallel PCM renderer. A short waveOut queue is synchronized at startup. Video is paced by elapsed time and may skip presentation of late frames. The editor holds a 144 MiB LRU of decoded preview frames keyed by sequence, revision, source and preview settings. Export.cs writes sibling temporary outputs and validates with ffprobe. CudaLayers chooses overlay_cuda for fixed-size 4:2:0 jobs. Use a CPU graph for alpha, variable scale and unsupported paths.
- Captions.cs parses timed text and transcribes a local mix. Model downloads only occur after an explicit request. Transcription stages a temporary model copy to avoid escaping user paths in a filter.
- UI/Editor.cs owns session state. Timeline.cs performs hit testing, scroll-aware painting, snapping and drags. Library, Inspector, Projects, MoreTools, Transcribe, Scopes and Exports implement the individual workspaces.

## Extension interface

Add a trusted filter entry to Effects.Filters in Engine/Effects.cs and rebuild. A key is a stable project identifier and UI label. Its value is a single-input, single-output FFmpeg video filter chain. For example, the built-in Mirror key uses hflip. The library enumerates the registry, the inspector stores the ordered keys and Graph resolves them. Keep identifiers stable for saved project compatibility. Keep geometry, timing and alpha compatible with downstream filters. A filter requiring extra inputs, model files or time history needs explicit integration in Graph. Never load arbitrary executable filter text from a project.

Style packs use the .scstyle JSON serialization of Style. They contain numbers, embedded .cube data, keyframes, font references and filter identifiers. Use Clip → Save style to create a canonical example. Unknown effects are rejected. The extension interface is source-level plus data presets. Binary plugin loading, shader compilation and VST hosting remain open.

## Test interpretation

Run on generated fixtures, then compare representative real projects before relying on a release. Frame comparison is against an FFV1 render using identical dimensions and source media. Callback counts measure delivery from the engine, not monitor refresh or WPF frame presentation. Working-set samples include the test process and visible FFmpeg processes. They are not isolated VRAM measurements. Timings depend on drivers and concurrent workstation activity.

## External agent demonstration

With the packaged CLI configured above and Ollama running locally, run `python tools/Automation/demo_agent.py MODEL_ID` from the repository root. The script creates a synthetic clip under work, asks a local model to choose a registered effect, applies it through MCP and saves an editable timeline, preview, draft and validated MP4.
