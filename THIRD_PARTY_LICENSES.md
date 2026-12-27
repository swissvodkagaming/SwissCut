# Dependency and model licenses

The source license covers original SwissCut code and [artwork](ASSET_LICENSES.md). Third-party rights remain with their holders.

| Component | Boundary and obligations |
| --- | --- |
| [Microsoft .NET](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT) and [Windows Desktop / WPF](https://github.com/dotnet/wpf/blob/main/LICENSE.TXT) | MIT runtime packs. The build copies their licenses and the runtime's third-party notices into Licenses. Retain them with redistributed binaries. The two C# projects and test harness use only framework references. No Qt, ONNX, FFmpeg bindings or external AI SDK is linked. |
| [FFmpeg and ffprobe](https://ffmpeg.org/legal.html) | Required separate programs on PATH. The tested Gyan full build reports GPL v3 or later, with GPL, version3 and static compilation enabled. Its compiled libraries include copyleft components. Neither executable nor their libraries ship with SwissCut. Bundling them requires independent review of the build, notices, the GPL and complete corresponding source including build material. An upstream link alone does not supply that source. Codec patents and export rules can vary by jurisdiction. |
| [Inno Setup](https://jrsoftware.org/files/is/license.txt) | Optional compiler, tested with 6.7.3. The installer retains its own engine notices and web addresses. The installer build copies the Inno license. Compiler excluded. |
| Windows, WinMM, display drivers, hardware encoders and system fonts | OS and hardware vendor terms apply. No driver, SDK, font file or OS image distributed. |
| Python and [MCP Python SDK](https://github.com/modelcontextprotocol/python-sdk) | The optional Python client uses the standard library. Protocol tests use the separately installed MIT SDK. No Python interpreter, third-party Python packages or downloaded test dependencies distributed. |
| [Whisper](https://github.com/openai/whisper#license) and [whisper.cpp](https://github.com/ggml-org/whisper.cpp) | MIT upstream projects. Optional local transcription uses the user's FFmpeg filter. Explicit downloads of [converted tiny/base models](https://huggingface.co/ggerganov/whisper.cpp) are hash checked. No runtime or model weights included. Check the specific model card and retain upstream notices when redistributing. |
| Local or hosted language and vision models | HTTP clients only. No inference server or weights included. A provider preset grants no model rights. Review each model license, service terms, data handling and fees before enabling. |

The Windows build uses native process arguments and a private per-render graph. The application's [license](LICENSE) does not change any upstream license. The original private 0.1 bundle included FFmpeg without source and must stay out of public releases.
