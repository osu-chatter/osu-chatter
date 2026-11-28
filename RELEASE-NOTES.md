# osu-chatter 1.1.0

This release improves chat rendering and settings responsiveness, and adds more local translation options.

## New

- MADLAD-400 and PLaMo Translate local model presets.
- CPU/Vulkan engine selection with GPU offload status shown in the app.
- Select existing/custom GGUF models from any drive and prepare their engine separately.

## Fixes and improvements

- Smoother chat updates with fewer redundant renders, preserving text selection and reading position as messages and translations arrive.
- Faster settings transitions and fixes for stale content left behind after scrolling or switching sections.
- Improved settings dropdowns, keyboard navigation and focus handling.
- Shared settings controls in first-run setup and the reply panel, including complete Chat API configuration during setup.
- Consistent message grouping, translation actions and text-size settings across both chat renderers.
- Retained chat history and reading position when a WebView2 process stops, with a built-in renderer available until WebView2 is re-enabled.
- Shorter documentation with setup guides, language codes and in-game command examples.

## Updating

Close Chatter, extract the complete ZIP and keep `chatter.exe.config` beside `chatter.exe`. Your saved settings and downloaded models remain in their existing folders.

Requires Windows 10/11 x64, .NET Framework 4.8 and osu!stable. See the [translation guide](https://github.com/osu-chatter/osu-chatter/blob/main/docs/translation.md) for model setup and provider limitations.

[Full changes since v1.0.0](https://github.com/osu-chatter/osu-chatter/compare/v1.0.0...v1.1.0)
