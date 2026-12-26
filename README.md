# OneDive 0.2.1 beta

OneDive is a Windows desktop assistant implemented in C# with WPF. This repository contains source code, not a verified installer or packaged executable. It is an experimental beta, not a production-ready or independently security-audited application.

## Contents

- [What it does](#what-it-does)
- [Get started](#get-started)
- [Build and check](#build-and-check)
- [Privacy and limitations](#privacy-and-limitations)
- [Documentation](#documentation)

## What it does

OneDive separates a small set of local commands from optional cloud chat:

- **Desktop app:** a WPF window provides sessions, settings, approvals, screen and microphone controls, and local memory ([`MainWindow.xaml`](src/MainWindow.xaml), [`MainWindow.xaml.cs`](src/MainWindow.xaml.cs)).
- **Local commands:** the parser recognizes arithmetic, opening supported installed apps, opening Calculator or Notepad, searching the web, and highlighting the Settings control. `then` can combine supported actions. This is not a general-purpose shell or unrestricted computer-use agent ([`Planner.cs`](src/Planner.cs), [`Desktop.cs`](src/Desktop.cs), [`Apps.cs`](src/Apps.cs)).
- **Optional providers:** Groq handles text chat; NVIDIA is used for image requests. Cloud requests require cloud to be enabled and an API key. No direct OpenAI API integration is implemented ([`Cloud.cs`](src/Cloud.cs), [`Providers.md`](docs/Providers.md)).
- **Screen context:** when enabled, OneDive samples an eligible foreground window and runs local Windows OCR. Sharing its recognized text or image with a provider is a separate request subject to the approval mode and window-consent controls ([`Context.cs`](src/Context.cs), [`LocalReader.cs`](src/LocalReader.cs), [`MainWindow.xaml.cs`](src/MainWindow.xaml.cs)).
- **Optional voice and memory:** Windows speech APIs provide dictation and read-aloud. User facts, private notes, and optionally retained recent chat are stored locally with Windows current-user protection ([`Speech.cs`](src/Speech.cs), [`Facts.cs`](src/Facts.cs), [`Notes.cs`](src/Notes.cs), [`Conversation.cs`](src/Conversation.cs)).

The UI starts with cloud, microphone, screen observation, and read-aloud off, and selects **Supervised** approval mode. The checked-in example settings also show cloud and device features disabled ([`defaults.example.json`](config/defaults.example.json), [`MainWindow.xaml`](src/MainWindow.xaml)).

## Get started

### Prerequisites

- Windows x64. The project targets `net10.0-windows` and the `win-x64` runtime identifier.
- The .NET 10 SDK, including the Windows Desktop targeting pack required for WPF and Windows Forms.
- For running the app and checks, a Windows environment with the Windows APIs used by the application. The project uses Windows UI Automation, Windows speech, Windows OCR through Windows PowerShell, and `winsqlite3.dll`.
- The repository's [`NuGet.Config`](NuGet.Config) clears package sources. Restore therefore requires the necessary SDK/reference packs to be installed or cached locally; it does not configure a NuGet feed.

The project does not declare a minimum Windows release in its project file. The setup script checks for Windows x64, but does not install .NET or Windows components ([`OneDive.csproj`](src/OneDive.csproj), [`Setup-OneDive.ps1`](scripts/Setup-OneDive.ps1)).

### Build and run

From PowerShell in the repository root:

```powershell
dotnet restore .\OneDive.sln --configfile .\NuGet.Config
dotnet build .\OneDive.sln -c Release --no-restore
dotnet run --project .\src\OneDive.csproj -c Release
```

Alternatively, `.\scripts\Setup-OneDive.ps1` inventories the Windows environment, restores and builds the solution, runs the existing checks, and starts the app's smoke mode. It creates local folders and is intended for a Windows x64 host.

### Try local commands

Start a session, enter a command, and review any approval preview. Examples recognized by the parser include:

```text
calculate 245 times 38
open notepad
highlight settings
calculate 2 + 3 then open notepad
```

For the Notepad introduction action, OneDive requires a fresh, empty Notepad document and leaves the text unsaved. A browser search opens Bing through Windows; the page result is not verified. Installed-app matches can be ambiguous and require the user to choose an entry. These behaviors are implemented in [`Planner.cs`](src/Planner.cs), [`Desktop.cs`](src/Desktop.cs), and [`Apps.cs`](src/Apps.cs).

## Build and check

Run the existing automated checks on Windows:

```powershell
dotnet run --project .\tests\Checks.csproj -c Release
```

The checks cover command parsing, app matching, local persistence, UI consent flows, and simulated provider responses. They are not proof of live provider access, audio-device behavior, clean-machine installation, or production readiness ([`Program.cs`](tests/Program.cs), [`Live.cs`](tests/Live.cs)).

The `tests/Live.cs` scenarios interact with actual windows, OCR, audio devices, or provider accounts. They are not part of the default check command and may need a configured key, network access, and a suitable Windows desktop/device. Do not report them as passing unless run and verified in that environment.

## Privacy and limitations

- **Cloud is optional, not local-only by default once enabled.** Provider requests send the submitted prompt and recent conversation; screen text or an image is also sent when the corresponding screen flow is approved. A provider processes data sent to its service. Check provider terms and possible charges before enabling cloud ([`Cloud.cs`](src/Cloud.cs), [`MainWindow.xaml.cs`](src/MainWindow.xaml.cs)).
- **Approval modes differ.** Observe only blocks local actions. Ask before acting requests approval for actions and cloud requests. In Supervised mode, routine local commands and eligible typed cloud chat may proceed without a separate prompt; searches, non-routine actions, voice actions, sensitive context, and screen sharing retain approval checks. A matching window grant applies only to that window/provider mode and expires after five minutes. Live AI has separate approval, up to five minutes and 15 requests, with at least seven seconds between dispatches ([`MainWindow.xaml`](src/MainWindow.xaml), [`MainWindow.xaml.cs`](src/MainWindow.xaml.cs)).
- **Screen filtering is incomplete.** OneDive captures an eligible window and uses best-effort process exclusions and checks for some sensitive text/password controls. There is no region masking; avoid sensitive windows and stop observation before switching to private content. A screen capture may contain content not apparent in the OCR text ([`Desktop.cs`](src/Desktop.cs), [`Context.cs`](src/Context.cs)).
- **Local storage is not protection from the same Windows account.** Saved API keys, facts, notes, and opted-in chat use current-user Windows protection. Other software running as that user may still be able to access data ([`Cloud.cs`](src/Cloud.cs), [`Notes.cs`](src/Notes.cs), [`Conversation.cs`](src/Conversation.cs)).
- **Cancellation has limits.** Stop cancels pending work and sharing but cannot undo an action already completed or recall information already sent to a provider.
- **Some behavior remains unvalidated or experimental.** NVIDIA image analysis and audio/device reliability require real-environment validation. Local command support is intentionally narrow; application launch, browser results, OCR, and provider availability can fail. See the [roadmap](ROADMAP.md) and [provider notes](docs/Providers.md).

## Documentation

- [Architecture and data flows](docs/Architecture.md)
- [Provider setup and boundaries](docs/Providers.md)
- [Contributing and test instructions](CONTRIBUTING.md)
- [Known limitations and roadmap](ROADMAP.md)
- [Source version history](CHANGELOG.md)
- [Security reporting](SECURITY.md)
