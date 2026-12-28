# SwissCut roadmap

SwissCut 0.3 is an experimental Windows and Linux alpha. See the change log for current automation features.

| Milestone | Available | Outstanding |
| --- | --- | --- |
| 1. Interface and media | WPF desktop, source/program monitor, library, asynchronous thumbnails, waveform and FFmpeg probe, themes and shortcuts | Detachable panel layouts, multiple simultaneous source monitors, customizable toolbars, media index database |
| 2. Timeline | Multiple sequences, tracks, lock/hide/mute, split, trim, drag, ripple, roll, slip, slide, linked movement, markers, freeze, reverse, undo | Full magnetic editing, full compound clip transforms, multicam, arbitrary adjustment filters, continuous speed ramps, fractional timebase |
| 3. Playback and delivery | Shared composition graph, frame stepping, audio output, quality and bitrate options, background queue, range, master, GIF, transparent and audio-only outputs | Audio-clock drift correction, arbitrary long-graph segmentation, format-by-format hardware qualification, image sequence ingest |
| 4. Effects | Ordered filter registry, preset files, fades, crossfade, animated entrances, optical flow, stabilization and transform/gain keyframes | Animated effect parameters, Bezier handles, camera paths, shake, particles, advanced transition catalog |
| 5. Sound and color | Track gain, pan, pitch, processing, audio alignment, beat markers, SDR controls, RGB midpoints, LUT import, four snapshot scopes | HDR and wide-gamut pipeline, interactive hue curves, wheels, LUT generation, shot matching, multiband dynamic EQ, integrated loudness metering, sidechain compression, instrument separation and VST3 |
| 6. Titles | System fonts, styled titles and subtitles, RTL, animated transforms, SRT, ASS and VTT timing and text | Full rich subtitle styling, per-character and word animation, karaoke, graphics and licensed sound libraries |
| 7. Local tools | Optional Tiny/Base Whisper downloads, local transcription and English translation, scene and beat detection | SAM 2 segmentation, tracking, reframing, inpainting, Real-ESRGAN, RIFE, Demucs and text-based editing remain candidates. Evaluate each checkpoint and runtime license, VRAM use and output quality before integration. |
| 8. Composition | Ordered overlays, crop, rotation, opacity, chroma and luma keys, feathered geometric masks, perspective preset, alpha rendering | More blend modes, animated mask paths, rotoscoping, nodes, shapes, 3D cameras and custom shaders |
| 9. Performance | Thread control, proxies, bounded preview cache, NVIDIA decode, optional CUDA overlays, hardware encoder tests, CPU fallback for graph errors | Adaptive memory budgets, shader caching, GPU effects coverage, sustained multitrack 4K60 and 8K validation |
| 10. Release | Windows x64 portable build and per-user installer, icons, atomic saves, recovery, version history, project collection, documentation and integration tests | Signing, long-duration soak, multi-device tests, crash injection, broader file corpus, perceptual validation, Windows 10 and other GPU vendors |

## Priorities for the next session

1. Bound graph size and concurrent decoders. The current compiler uses a source input for each intersecting clip. Large numbers of clips and captions can exceed Windows command-line or memory limits. Reverse and temporal filters can consume significant RAM. Benchmark block rendering against an unsegmented reference before enabling it.
2. Make the audio device clock authoritative. Test prolonged scrubbing, seek boundaries, variable frame rate, fractional rates and high-latency hardware. Timeline precision currently uses integer fps. Temporal effects and retimed media may differ at a range boundary.
3. Expand native GPU and linear-light compositing while retaining current CPU reference tests. The current 8-bit display pipeline is unsuitable for critical HDR delivery.
4. Add a recovery journal with per-session locking. The current recovery path is single-session. Use one running instance, save projects regularly, and back up valuable media independently.
5. Add editing and AI features against actual fixtures and keep optional models outside the distribution. Track measured progress in PROGRESS.md in the source tree.
