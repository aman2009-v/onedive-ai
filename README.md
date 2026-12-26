# OneDive AI

**A supervised Windows desktop AI assistant built with C# and WPF.**

![Version](https://img.shields.io/badge/version-0.2.1--beta-blue)
![Platform](https://img.shields.io/badge/platform-Windows%2011%20x64-0078D4)
![Runtime](https://img.shields.io/badge/.NET-10-512BD4)

OneDive combines conversational interaction with native Windows automation and optional AI-assisted understanding of on-screen context. The current beta emphasizes explicit user consent, local processing where possible, and controlled rather than unrestricted agent actions.

## Project status

The existing 0.2.1 beta implementation is published here as source. It is not a production-ready release or an independently security-audited application. Packaged binaries, local state and personal development logs are intentionally excluded. Build from source using the instructions below.

## Capabilities

| Area | Current implementation |
| --- | --- |
| Desktop automation | Structured local command parsing, application discovery, approved actions, Calculator and Notepad tasks |
| Screen awareness | Foreground-window samples, Windows UI Automation, local OCR, consent-based analysis |
| Conversation | Bounded conversation context and optional Groq text chat |
| Voice | Windows dictation and optional read-aloud; device validation remains pending |
| Local memory | Opt-in encrypted facts and notes, with controls to manage and clear them |
| Safety | Supervised defaults, previews, cancel/stop, limited screen-sharing consent |
| NVIDIA vision | Experimental; live validation was unsuccessful |

## Architecture

```mermaid
flowchart TD
  U[User] --> W[WPF desktop UI]
  W --> P[Local command parser and planner]
  P --> G{Permission and confirmation}
  G -->|Approved| D[Windows desktop automation]
  W --> S[Screen and local OCR]
  S --> C{Cloud consent}
  C -->|Approved| A[Optional Groq or NVIDIA API]
  W --> M[Encrypted local memory]
```

The application keeps deterministic desktop commands separate from provider responses. Model-generated text cannot directly execute commands. The user can cancel the active task or end an observation session.

## Quick start

1. Install Windows 11 x64 and the .NET 10 SDK with the Windows desktop targeting/runtime packs.
2. Clone this repository and open PowerShell in its root.
3. Run the project's setup and smoke-check script:

```powershell
.\scripts\Setup-OneDive.ps1
```

4. Build and start the application:

```powershell
dotnet build OneDive.sln -c Release
dotnet run --project src/OneDive.csproj -c Release
```

The included NuGet configuration intentionally has no remote package sources. The required SDK and runtime packs must already be installed or cached. Do not enter provider credentials in configuration files or commit them to Git.

## Example local commands

- `calculate 245 times 38`
- `open notepad`
- `highlight settings`
- `calculate 2 + 3 then open notepad`

Start a session, submit a command and review any required preview. Stop ends the current session. Use only a test window while exploring screen features.

## Packaging

Build a standalone Windows x64 executable:

```powershell
dotnet publish src/OneDive.csproj -c Release --self-contained true -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:DebugType=None -p:EnableCompressionInSingleFile=true -o releases/0.2.1-beta
```

## Tests

```powershell
dotnet run --project tests/Checks.csproj -c Release
```

The source contains automated checks and an application smoke mode. Live provider, audio, capture and clean-machine validation are still needed. No new test execution is claimed by this publication.

## Privacy, consent and known limitations

- Cloud integration is off by default. API providers may charge for requests.
- Screen capture can include sensitive content; filtering is incomplete. Avoid private applications and stop observation before changing to a sensitive window.
- Screen data is shared only under the relevant consent controls. Review previews and end live sessions when finished.
- Local memory and keys use current-user Windows protection; other software running as the same user may still have access.
- Stop and Pause cannot undo already completed actions or recall transmitted requests.
- NVIDIA image mode and audio-device reliability remain experimental.

## Repository map

| Path | Purpose |
| --- | --- |
| `src/` | WPF application, planning, desktop integration, memory, speech and providers |
| `tests/` | Automated checks |
| `config/` | Example defaults; no secrets |
| `scripts/` | Setup and smoke-check script |
| `docs/Providers.md` | Provider integration notes |
| `ROADMAP.md` | Future development and validation milestones |
| `CHANGELOG.md` | Existing version history |
| `SECURITY.md` | Security reporting and safe usage |

## Contributing

Contributions are welcome for bug fixes, accessibility, test coverage, documentation and privacy improvements. See [CONTRIBUTING.md](CONTRIBUTING.md). Please do not commit credentials, personal screen captures, or local memory stores.

## Maintainer

Amanjeet — [aman2009-v](https://github.com/aman2009-v).

## Detailed beta usage notes

## 0.2.1 beta · 2026-12-24

Current executable is releases/0.2.1-beta/OneDive.exe. Supervised is the default. Enabling cloud chat allows routine typed chat with recent context without repeated prompts. Recognized routine installed apps open directly. Use Ask before acting to restore previews. Searches, unreviewed voice, uncertain apps, manually chosen files and sensitive operations retain prompts. Allow window grants five minutes of questions for that window and provider mode. Screen off revokes it. Background Live AI has separate approval.

Type "remember that I prefer short replies" and "what do you remember?" for encrypted local facts. Manage via Settings > Local memory > Show facts > View. Private notes are separate. Include saved facts in cloud chat is opt-in each session, limited to the latest 12 eligible facts and 2000 characters. Clear chat does not erase facts. Stop resets sharing. Provider answers may include facts in recent chat, so clear chat to remove that context too.

# OneDive 0.2.1 Beta

Windows 11 x64 desktop assistant by Amanjeet. Open releases/0.2.1-beta/OneDive.exe, choose Start session, click an example and press Send. Review the proposed action before approving. Stop ends the session and clears the feed. Ctrl + Alt + Esc works when the footer confirms registration. Minimizing pauses the session and moves it to the tray.

## Updated controls

- Type "open WhatsApp", "launch Google Chrome" or the registered application name. Uncertain matches require approval. If discovery fails, choose its local executable.
- Follow-ups include up to 12 recent exchanges within 6,500 characters. Settings offers encrypted cross-session memory. Use Ask before acting for a preview of each request.
- Enable cloud prompts in Settings, choose Done, then start a session. Turn Screen on, switch to a harmless window for a few seconds, return and ask a question. Groq receives recognized screen text after approval. Local OCR uses a hidden Windows PowerShell process while Screen is on.
- Live AI asks permission once to analyze that window for up to five minutes and 15 requests with at least ten seconds between completed requests and the next dispatch. Changing content in that window may include personal data. Use End live or Stop before switching to anything private. NVIDIA image mode is experimental and failed live validation. Default Groq text mode cannot interpret purely visual objects.
- Memory pressure can stop observation. The working budget is 500 MB. This is a sampled safeguard.

## What runs locally

The WPF shell uses a bounded conversation feed, structured command parser and a single active task. A new command cancels prior work. Try “calculate 245 times 38”, “highlight settings”, “open notepad”, or “calculate 2 + 3 then open notepad”. Windows UI Automation invokes calculator controls. Notepad receives text only in an empty document. Close existing instances yourself before testing. Searches launch Bing in the default browser after approval. Neither Stop nor Pause undoes a completed action or recalls a transmitted request.

Mic enables Windows dictation into a draft by default. Voice accuracy remains unverified. Use a quiet space. Confirmations require clicking. Read-aloud is optional and suppressed during listening. Screen samples foreground windows via PrintWindow and UI Automation. Switch to a non-sensitive app, wait, then return for Describe. The latest window can include covered content. Process exclusions are best effort. Avoid sensitive apps entirely. Common sensitive text and focused password controls are screened. This is incomplete and there is no region masking.

## Privacy

Cloud starts off. Keep it off for zero API spend. Settings permits local entry of keys, session-only model choices and cloud opt-in. Confirm the exact text or inspect the entire scrollable image before sending. Provider accounts can incur costs. Model replies cannot execute commands. See docs/Providers.md. No OpenAI API calls. The config example documents defaults only.

Keys and user-saved note bodies use Windows current-user DPAPI. Notes live in SQLite under %LOCALAPPDATA%/OneDive. Other software running as your Windows user may access them. Forget keys and Clear all notes are separate controls. Session messages are temporary unless Remember is selected. Clear deletes conversation content. Stop preserves opted-in saved turns. Rotating events.log stores UTC time, action category, outcome and duration. No screenshots or transcripts are intentionally logged. Stop clears active state, not saved notes, keys or event metadata.

## Build

Use PowerShell in the project root with the installed .NET 10 SDK and cached Windows x64 packs. Run ./scripts/Setup-OneDive.ps1 in a permitted host. NuGet.Config has no external sources. Run this command to package the standalone app, which extracts runtime files on first launch.

    dotnet publish src/OneDive.csproj -c Release --self-contained true -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:DebugType=None -p:EnableCompressionInSingleFile=true -o releases/0.2.1-beta

See ROADMAP.md for limitations and next steps.



