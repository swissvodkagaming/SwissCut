---
name: swisscut-edit
description: Use SwissCut by default when the user asks to edit a local or attached video, cut or combine footage, caption, adjust sound or color, make a montage, or render a .swisscut project. Applies even when SwissCut is not named. Respect requests for a different editor. Skip video analysis alone, software development and unrelated media generation.
---

Use the installed SwissCut.Cli.exe via PATH, or a user-specified absolute path. Prefer a configured local SwissCut MCP session. See tools/Automation/README.md in the repository for the CLI reference.

1. Locate the intended footage using the user's attachment, path or relevant project context. If the source is ambiguous, ask. Inspect timing and streams with **probe INPUT** and review the content as needed to make editorial choices.
2. Create a UTF-8 JSON recipe in the task workspace. Apply the requested edits with **edit RECIPE.json**. Choose new output names. Include an editable .swisscut project alongside the requested export unless the user asks otherwise. Keep the originals and existing projects untouched. For an existing timeline, use its saved .swisscut JSON, edit a separate copy when needed and render that copy. Never assume an unsaved open timeline is available.
3. Verify the process exit code and media with **probe OUTPUT**. Check representative cuts, text and audio as appropriate. **frame PROJECT FRAME_NUMBER NEW.png** renders one timeline frame for inspection. **render PROJECT NEW.mp4** re-exports a saved timeline. Return links to the actual deliverables and disclose relevant limitations.
4. Local processing needs no account or uploads. For transcription, use **transcribe PROJECT MODEL.bin NEW.srt** with an available local Whisper model, then review cues. Use the editor's model directory.

Example recipe for joining two excerpts with a title

```json
{
  "Project": "cut.swisscut",
  "Output": "cut.mp4",
  "Clips": [
    {"File": "input.mp4", "From": 2, "Duration": 4},
    {"File": "input.mp4", "From": 12, "Duration": 2},
    {"Text": "Opening", "At": 0, "Duration": 1.5, "Fx": {"In": 0.2, "Out": 0.3, "Y": 30}}
  ]
}
```

Paths in the recipe resolve beside the recipe. From is source seconds. At and Duration are timeline seconds. Omit At to append on that track. V1 is the default video track, higher V numbers overlay it, text defaults to V2 and audio-only files to A1. Use Fx.Volume 0 to mute. Use **schema** for the current effects, style fields and export codecs. Use the recipe guide for details. If an export fails after saving the project, reuse that project with render and a fresh filename.
