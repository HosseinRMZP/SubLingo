# SubLingo

SubLingo is a Windows desktop companion for learning English while watching video in VLC. Press a global hotkey, and SubLingo reads VLC's current time, finds the active line in a selected SRT file, translates and analyzes it, then shows a small always-on-top overlay. Useful words and expressions can be starred into a persistent, context-rich library.

## Requirements

- Windows 10 or 11 (x64 recommended)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) to build; the .NET 10 Desktop Runtime to run a framework-dependent build
- VLC 3.x with its HTTP interface enabled
- Optional: an OpenAI API key. The built-in Mock provider works without internet or a key.

## Build, test, and run

```powershell
dotnet restore SubLingo.slnx
dotnet build SubLingo.slnx -c Release --no-restore
dotnet test SubLingo.slnx -c Release --no-build
dotnet run --project src/SubLingo.App/SubLingo.App.csproj -c Release
```

To produce a standalone Windows folder:

```powershell
dotnet publish src/SubLingo.App/SubLingo.App.csproj -c Release -r win-x64 --self-contained true
```

## Create a distributable release

The app project is configured as a compressed, self-contained Windows x64 executable, so end users do not need to install .NET. Run:

```powershell
.\scripts\Publish-Release.ps1
```

This builds and tests the solution, publishes the app, creates a portable ZIP in `artifacts\installer`, and—when Inno Setup 6 is installed—creates a Windows installer. The installer supports per-user installation, uninstall, optional desktop shortcut, and optional start-at-sign-in.

On first launch, the setup screen checks VLC connectivity, the local Ollama service, and the selected model. It can download the model through the installed Ollama command-line tool. VLC and Ollama remain separate prerequisites and are not silently installed or redistributed by SubLingo.

## VLC HTTP interface setup

1. Open VLC and select **Tools → Preferences**.
2. At the bottom, change **Show settings** to **All**.
3. Open **Interface → Main interfaces**, enable **Web**, and select **Save**.
4. Open **Interface → Main interfaces → Lua** and set **Lua HTTP password**. VLC requires a password for the HTTP interface.
5. Restart VLC.
6. In SubLingo Settings, use host `127.0.0.1`, port `8080`, and the same password.

The default loopback host keeps VLC's control interface local to the computer. Do not expose the VLC HTTP interface to untrusted networks.

## Using SubLingo

1. Start VLC and play a local video.
2. Choose its English `.srt` with **Select Subtitle**. When auto-detection finds exactly one strong match beside a local video, it loads it automatically.
3. Press `F1` (the default) while the desired subtitle is visible.
4. Click `☆` beside an item in the overlay to save it. It becomes `★` immediately after persistence succeeds.
5. Open **Library** to search, edit meanings, unstar, or delete cards.

The hotkey accepts values such as `F1` and `Ctrl+Alt+T`. If another application owns it, SubLingo reports the conflict. Closing the main window sends it to the system tray by default; use the tray's **Exit** command to stop it.

## Translation providers

### Smart Dictionary

This is the default lightweight mode and does not require Ollama. SubLingo identifies level-appropriate vocabulary locally, skips known lower-level words, resolves common words and expressions from its built-in Persian dictionary, and uses the existing SQLite cache. It sends the complete subtitle sentence—and only unknown selected terms—to MyMemory for an online fallback. Local meanings remain available if the service is offline; sentence translation then shows an offline notice.

### Ollama Local

For private offline translation, install Ollama for Windows, download `translategemma:4b`, then select `Ollama Local` in SubLingo Settings. The default endpoint is `http://127.0.0.1:11434`. SubLingo keeps the model warm for 15 minutes, uses a single batched request for the subtitle and selected vocabulary meanings, and sends no subtitle text outside the computer.

```powershell
ollama pull translategemma:4b
```

### Free

The `Free` provider translates English text to Persian through the public MyMemory API and also translates a small set of level-appropriate vocabulary candidates so they can be starred. Selecting this provider sends the current subtitle and extracted item text to MyMemory over the internet. It requires no API key, but availability and quotas are controlled by that external service.

### Mock

The default provider is deterministic and offline. It recognizes a small built-in set of sample terms, making installation and the complete overlay/star/library flow testable without credentials. Its Persian sentence output is intentionally not a general translation engine; select `Free` or `OpenAI` for real translation.

### OpenAI

Select **OpenAI** in Settings, enter an API key, and choose a Responses API-compatible model. The provider requests strict JSON containing the Persian translation and CEFR-appropriate vocabulary. The prompt lives in `TranslationPrompt.cs`, and its version participates in the cache key.

The key is encrypted with Windows DPAPI for the current Windows user before it is stored. It is never logged. For managed deployments, leave the UI field empty and inject configuration through a future custom provider; secrets are never embedded in source.

## Data locations

All persistent data lives under `%LOCALAPPDATA%\SubLingo`:

- `sublingo.db` — SQLite database
- `logs\sublingo-YYYYMMDD.log` — JSON-lines operational log (exception types only; no passwords, keys, or subtitle text)

No persistent data is expected beside the executable.

## Architecture

The solution contains:

- `src/SubLingo.Core` — domain models, parsers, VLC client, translation providers, caching, settings, and SQLite services
- `src/SubLingo.App` — WPF views, view models, Windows hotkey integration, overlay, and system tray
- `tests/SubLingo.Tests` — parser, lookup, cache, persistence, duplicate, and core-flow tests

The UI uses pragmatic MVVM: state and workflows are in view models/services; window code-behind is limited to native window lifecycle, dialogs, placement, and event wiring. Network and database operations are asynchronous. SRT files are parsed once and current cues are found with binary search.

## Database schema

SQLite foreign keys and WAL mode are enabled. Schema initialization is idempotent.

- `Media` — canonical movie/show identity and user-correctable metadata
- `Episodes` — unique `(MediaId, Season, Episode)` records
- `VocabularyItems` — normalized vocabulary and meaning; nullable review fields reserve future spaced-repetition state
- `VocabularyOccurrences` — context, Persian sentence, playback timestamp and favorite state, unique per vocabulary/media/episode
- `TranslationCache` — SHA-256 key over normalized subtitle, target language, level, and provider/prompt version
- `Settings` — application settings; API keys are DPAPI-protected inside the serialized value
- `SchemaVersion` — schema migration baseline

The occurrence uniqueness rule prevents blind duplicates in one episode while allowing the same vocabulary in different episodes. The first useful context is retained when a duplicate is starred again.

## Error handling and logs

Expected failures—VLC unavailable, authentication failure, missing subtitle, no active cue, invalid SRT blocks, network failure, provider error, invalid AI JSON, hotkey collision, and database startup failure—are converted to short UI messages or controlled startup failure. Sensitive settings and subtitle text are not written to logs.

## Known limitations

- Version 1 supports external SRT files only: no embedded subtitle extraction and no OCR.
- VLC sometimes exposes only a filename instead of a complete local path; in that case automatic SRT discovery cannot inspect the media folder, but manual selection works.
- When several subtitle candidates have similar scores, SubLingo asks the user to choose via **Select Subtitle** rather than guessing.
- Overlay positioning supports top/bottom and left/center/right on VLC's monitor. Exotic multi-window/video-wall layouts may still need additional offset controls later.
- The Mock provider is a functional test provider, not a full translator.
- Spaced-repetition columns are present, but scheduling/review UI is outside this MVP.
