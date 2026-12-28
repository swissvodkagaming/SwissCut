# Assistant and Director

These settings apply to Windows. For the local Ollama dialog in the GTK version see [Linux AI](Linux.md).

Use **AI → AI settings & agent access**. Select Ollama, start your local server, then **Test & list models**. Select an installed model or type its ID. Save settings. For a first test with a short sequence, enable JSON mode if supported and ask Assistant to set Saturation to 0 on the first clip. Inspect the proposed operations, apply, then use Ctrl+Z to undo. A checkpoint is written to %LOCALAPPDATA%/SwissCut/Checkpoints before Apply.

## Network and model controls

The default endpoint is http://127.0.0.1:11434/v1. No server starts automatically. Install or remove models through your inference server. The interface can discover and select models or enter IDs manually. Use a local model with external routing disabled for offline work.

Presets use OpenAI-compatible [Chat Completions](https://platform.openai.com/docs/api-reference/chat/create) and a models listing. The adapter sends bearer authentication when configured. [Ollama](https://docs.ollama.com/api/openai-compatibility), LM Studio, llama.cpp, LocalAI, vLLM, Jan and KoboldCpp have editable local URL presets. Use Custom for another endpoint. For a remote server use HTTPS, enter the API key and press Test or Save. Windows Credential Manager keys are scoped to the exact endpoint. Forget key removes that entry. The provider, URL and model are saved locally outside projects. Keep secrets out of endpoint URLs.

Remote presets include OpenAI, [Anthropic compatibility](https://platform.claude.com/docs/en/api/openai-sdk), [Gemini compatibility](https://ai.google.dev/gemini-api/docs/openai), OpenRouter, NVIDIA NIM, DeepSeek, Mistral, Groq and Together AI. Presets are connection settings. Live validation for this alpha covered local Ollama only. Model lists and optional fields vary. Use a manual ID if discovery is unavailable. No account or cloud key is needed for local work. No fallback to another endpoint.

| Control | Behavior |
| --- | --- |
| Capability display | Shows advertised modalities, capabilities or parameters where available. Unknown features stay opt-in. Verify against the provider. |
| Streaming | Requests SSE with usage. Disable for servers without stream_options. |
| Function / JSON | One propose_edits tool, or JSON object mode, or plain JSON prompting. Commands are validated separately. No shell, file or export tool is offered to the model. |
| Reasoning | Optional reasoning_effort string. Leave empty unless supported. |
| Context and run budget | Preflight uses UTF-8 bytes plus a margin and an allowance per attachment. Output is capped at 4096 tokens per request. Reported usage supersedes estimates. Estimates are approximate, especially for media and tokenizers. |
| Cloud spend | Enter both USD per million token prices and a per-run cap. Zero disables the cap. With a cap, media requests are blocked. Billing, discounts, retries and additional provider charges can differ. Set account limits with the provider as well. |
| Timeout and cancellation | Request and total run limits. One retry for a short HTTP 429 delay. A cancelled or invalid plan leaves the live timeline unchanged. |

## What leaves the editor

Test contacts the selected endpoint. Generating a plan sends the instruction, supported command names, media IDs and technical properties, timeline timing, effect names and selected numeric settings. Title and subtitle text is opt-in. No source file paths or full project documents are included. For remote processing, a confirmation names the host, input type and maximum requests. Decline to keep everything local. An external MCP client has its own privacy policy and may send its tool results elsewhere.

Text-only mode is the default. Choose evenly spaced timeline PNGs, a WAV excerpt or an MP4 excerpt with audio if the provider supports image_url, input_audio or video_url. Excerpts use the first ten seconds at most. Files shorter than ten seconds can be represented in full. Image count and width are adjustable. Use the MCP analyze and frame tools for precise scene boundaries, waveform summaries and more samples. Model-generated descriptions depend on a vision-capable model.

## Director review

Director analyzes up to the first three minutes of six sources for cuts, brightness, motion, silence and beats. It proposes a batch on a copy, renders a local H.264 draft, then provides draft measurements to the next pass. It stops at the configured limit, when a later pass makes no changes, or on cancellation or error. Review the last draft and operations before applying. The final export goes through the ordinary export dialog. Automatic semantic quality, reliable dialogue selection and precise beat alignment are model dependent. For transcripts, first run local captions and opt into sharing their text if appropriate.

Drafts and excerpts remain under %LOCALAPPDATA%/SwissCut/Drafts. Activity log shows recent operation names without prompts or keys. Projects and checkpoints contain paths and may contain captions. Keep them private.
