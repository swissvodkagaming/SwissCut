# Local automation

SwissCut.Cli.exe provides [CLI recipes](../tools/Automation/README.md) and a stateful [MCP stdio](https://modelcontextprotocol.io/specification/2025-06-18/server/tools) interface. No network listener is needed. Launch one process per project. It never attaches to unsaved GUI state. Use save and open the new .swisscut document to continue manually. The server exits with the client and cancels remaining jobs.

## Connect an agent

Select a dedicated local directory containing the project and all its authorized assets. The example grants edit, save and render. Omit the last argument for read only. The AI settings panel can generate the client JSON with selected permissions. The external client controls process launch and shutdown. Restart it after changes.

[Codex](https://developers.openai.com/codex/mcp/) config.toml example

```toml
[mcp_servers.swisscut]
command = 'C:\Apps\SwissCut\SwissCut.Cli.exe'
args = ['mcp', 'C:\Media\Demo', 'edit,save,render']
tool_timeout_sec = 900
```

[Claude Code](https://code.claude.com/docs/en/mcp) .mcp.json, [Cursor](https://cursor.com/docs/context/mcp) .cursor/mcp.json or [Gemini CLI](https://geminicli.com/docs/tools/mcp-server/) settings.json

```json
{"mcpServers":{"swisscut":{"command":"C:/Apps/SwissCut/SwissCut.Cli.exe","args":["mcp","C:/Media/Demo","edit,save,render"]}}}
```

[OpenCode](https://opencode.ai/docs/mcp-servers/) opencode.json

```json
{"mcp":{"swisscut":{"type":"local","command":["C:/Apps/SwissCut/SwissCut.Cli.exe","mcp","C:/Media/Demo","edit,save,render"],"enabled":true}}}
```

## Protocol and SDK

Send one UTF-8 JSON-RPC request per line. Initialize with protocolVersion 2025-06-18, then notifications/initialized, tools/list and tools/call. A call's params contain name and arguments. Read result.structuredContent.data on success, or result.isError and content[0].text for an error. Frame calls also return MCP image content. See [all tool parameters](Tools.md). Operations use zero-based integer timeline frames with exclusive ends. Keyframes are relative to clips. Offsets, analysis timestamps and fade durations are in seconds. Read inspect after changes to obtain GUIDs. Effects and EffectIds are parallel ordered arrays per clip. Use schema for exact style names, defaults and codecs.

With Python 3.12 put tools/Automation on PYTHONPATH or run there. Set SWISSCUT_CLI to the absolute executable path if needed. No Python dependency is required for the SDK.

```python
from swisscut import SwissCut
with SwissCut("C:/Media/Demo", "edit,save,render") as sc:
    print(sc.tools())
    sc.call("create", width=1280, height=720)
    asset = sc.call("import_media", path="camera.mp4")
    sc.call("add_clip", asset=asset["Id"], fx={"Saturation": 0.8})
    sc.call("save", path="cut.swisscut")
    png_bytes = sc.call("frame", frame=0)[0]
    print(sc.export("cut.mp4"))
```

[Examples](../tools/Automation/examples.py) build a game trailer with scene detection, titles, grading, subtitles and batch exports. Use render for a background job, job to poll progress and metadata, cancel to interrupt it and events to consume the recent operation queue. SDK export waits for completion. Session checkpoints and undo are in memory. Save frequently to fresh names. No output overwrite or media deletion tool is available.

A batch takes an actions array of edit commands with an op key and the same arguments as the corresponding tool. For example, use the returned clip GUID instead of the placeholder below.

```json
{"actions":[{"op":"style","clip":"GUID","fx":{"Volume":0.8,"Normalize":true,"In":0.2}},{"op":"split","clip":"GUID","frame":45}]}
```

## Limits

On Linux use the SwissCut.Cli executable from the tarball. The optional ai permission enables local_models and local_plan on loopback Ollama. Applying the proposal requires both ai and edit. These tools are off by default. Collect copies assets into a new portable subdirectory. The mix_meter tool returns pre-encoder stereo sample peak and RMS in dBFS, over-full-scale sample counts and 1024 linear envelope peaks per channel. A silent channel is reported as −140 dBFS. The range_edit modes are lift, extract, keep and mute. Use first inclusive and end exclusive.

One MiB per request, 16 pending requests, 15 minutes per request, 256 edits per batch, 32 undo entries and 32 checkpoints, recent history of up to 128 jobs with two active renders, four hours per job. Maximum 2048 clips, 64 sequences, 128 tracks per sequence, 120 fps, 24 hours per sequence, 8192 pixels per side and 34 megapixels. The server rejects external media paths, directory traversal, named streams, reparse points and unsupported extensions. Use Collect inside the editor before moving a project into an authorized folder. For secure use see [security](../SECURITY.md).

Speed ramps split the clip into editable constant-speed segments. Linked sequences require the same fps and support timing and gain. Adjustment layers apply brightness, contrast, saturation and gamma. Tracking is approximate luminance-centroid stabilization. Ducking uses timeline overlap with editable gain keyframes. Silence removal works on normal-speed forward audio. Review frame rounding and downstream timing manually.
