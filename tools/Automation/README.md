# SwissCut automation

The CLI and desktop app share the timeline, render graph, captions and encoders. Save open edits to a project before using the CLI. See [MCP and Python](../../docs/Automation.md) for live stdio sessions.

## Commands

In PowerShell set $sc to the absolute path of SwissCut.Cli.exe and run & $sc followed by the arguments below.

| Arguments | Result |
| --- | --- |
| probe MEDIA | Duration, dimensions, codec, audio flag and average frame rate |
| schema | Exact effect names, style properties, keyframe fields and encoding options |
| edit RECIPE.json | Builds an editable timeline and optionally exports it |
| render PROJECT.swisscut OUTPUT [CODEC] | Renders the project's active sequence, including any edits saved in the desktop app |
| frame PROJECT.swisscut NUMBER OUTPUT.png | Exports a full-resolution preview frame, counting from zero |
| transcribe PROJECT.swisscut MODEL.bin OUTPUT.srt | Transcribes the active sequence's audio mix using local Whisper on CPU |

Success returns JSON to standard output with exit code 0. Export status and errors use standard error. All destinations must be new paths. Cancellation with Ctrl+C stops associated FFmpeg work. If rendering fails after the project is saved, retry the render command using that saved project and a fresh output path.

## Recipe

Use a UTF-8 JSON file. Paths resolve relative to the recipe's parent directory. The following joins two excerpts, overlays a title and mixes sound from an additional recording.

```json
{
  "Project": "Sequence.swisscut",
  "Output": "Sequence.mp4",
  "Name": "Sequence",
  "Clips": [
    {"File": "camera.mp4", "From": 1.25, "Duration": 4},
    {"File": "camera.mp4", "From": 9, "Duration": 3, "Fx": {"Effects": ["Warm print"], "Out": 0.4}},
    {"Text": "Opening", "Track": "V2", "At": 0, "Duration": 2, "Fx": {"Y": 30, "Box": true, "In": 0.15}},
    {"File": "voice.wav", "At": 0, "Duration": 5, "Fx": {"Volume": 0.8, "Compress": true}}
  ]
}
```

Project and Clips are required. Omit Output for an editable project only. Optional Width, Height and Fps default to the first moving source's oriented dimensions rounded up to even values and its nearest integer rate. The fallback is 1920×1080 at 30 fps. A still image can also set the canvas size. Use Subtitles to add a local SRT, VTT or ASS file as editable cues. Subtitles and overlays can extend the timeline.

Use Codec to select a specific encoder for Output, such as libx264 or h264_nvenc for MP4. Quality defaults to 18. For other formats the first matching file extension wins unless the requested codec or pixel format further identifies it. Use yuva444p10le for ProRes 4444. For a single PNG, JPEG (.jpg) or WebP, render the project to that extension. Use frame to select a specific PNG frame. Use the desktop export dialog for PNG sequences.

Each clip accepts File or Text. From is a source offset in seconds. At and Duration are timeline seconds. Timing is rounded to sequence frames. Omitted At appends to that track. Omitted Duration plays the remaining media at Speed or gives titles, stills and freezes three seconds. Speed ranges from 0.1 to 8. Reverse and Freeze are booleans. V1 is the default picture track. Higher V tracks overlay lower ones. V2 is the default text track. Audio-only files default to A1. Use an A track for sound from a video. Picture clips include their own audio unless muted with Fx.Volume equal to 0.

Fx accepts native Style properties. X and Y use percentages from the center. Scale is percent, Opacity is 0 to 1, In and Out are fades in seconds, Volume is a linear gain. Keys is an array of Frame, X, Y, Scale and Volume values. Keyframe numbers are local to the clip. Effects is an ordered array of registered names. Unknown fields and unknown effect names are rejected. Inspect schema for exact spelling.
