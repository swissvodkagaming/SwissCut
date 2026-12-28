# Release notes

## 0.3.0-alpha.1

- Added a separate Linux x86-64 GTK desktop, headless renderer, Python client and local Ollama support.
- Preserved Windows WPF editing and added portable project collection for cross-platform transfers.
- Added independent crop edges, Fit, Fill and Stretch framing, adjustable sharpening and blur.
- Added voice clarity, mid-band parametric EQ, cutoff filters, de-essing, stereo width, and a stereo mix analyzer with peak, RMS and overload measurements.
- Added lift, ripple delete, isolate and mute range operations on unlocked tracks.
- Added verified local source snapshots with binary chunk deduplication, independent Git packs and stable release pointers.

## 0.2.0-alpha.1

- Added single PNG, JPEG and WebP export, audio-only WAV defaults and copy-first project saves.
- Added a local-first Assistant, Director draft review, provider settings and Windows Credential Manager integration.
- Added stdio MCP tools, a Python client, transactional timeline editing, checkpoint recovery and background export jobs.
- Added stepped speed ramps, basic motion analysis, linked sequences, adjustment layers, blend modes and automated audio edits.
- Built separate Windows x64 portable and per-user installer packages. Install FFmpeg separately. The alpha is unsigned.

The Windows desktop and CLI share the same project model. The first alpha is intended for evaluation with copies of projects. Review AI edits, provider capabilities and resource usage before committing to a long render. See [limitations](docs/AI.md).
