# osu-chatter 1.1.0

Improved chat rendering, more consistent settings, and new local translation options.

## New

- MADLAD-400 and PLaMo Translate local model presets.
- CPU/Vulkan engine selection with GPU offload status.
- Support for existing/custom GGUF models and model storage on any drive.

## Fixes and improvements

- Smoother chat updates that preserve text selection and reading position.
- Faster settings transitions and fixes for stale content after scrolling or switching sections.
- Shared settings controls during first-run setup, including complete Chat API configuration.
- Consistent message grouping, translation actions and text size across both chat renderers.
- Automatic fallback when WebView2 stops, preserving retained messages and reading position.
- Improved dropdowns, keyboard navigation, accessibility and display scaling.
- Updated documentation with translation setup, supported languages and in-game command examples.

## Updating

Close Chatter, extract the complete ZIP and run `chatter.exe`.
Keep `chatter.exe.config` beside it. Saved settings and downloaded models are preserved.

Requires Windows 10/11 x64, .NET Framework 4.8 and osu!stable.
Local translation models and engines are downloaded separately through Settings.

[Full changelog](https://github.com/osu-chatter/osu-chatter/compare/v1.0.0...v1.1.0)
