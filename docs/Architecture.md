# Architecture and data flows

OneDive 0.2.1 beta is a Windows desktop application, not a hosted service. This page describes the checked-in implementation; it does not imply that every Windows device, provider account, or action has been validated.

## Components

| Component | Responsibility |
| --- | --- |
| WPF window | Session controls, settings, approvals, previews, and the conversation feed ([`src/MainWindow.xaml`](../src/MainWindow.xaml), [`src/MainWindow.xaml.cs`](../src/MainWindow.xaml.cs)) |
| Planner | Converts a bounded user request into a supported local plan; rejects unsupported or unsafe command patterns ([`src/Planner.cs`](../src/Planner.cs)) |
| Desktop integration | Uses Windows UI Automation and processes for supported Calculator/Notepad work; opens approved Bing searches through Windows ([`src/Desktop.cs`](../src/Desktop.cs)) |
| App discovery | Finds registered Windows apps and launches a selected entry; may present multiple matches for user selection ([`src/Apps.cs`](../src/Apps.cs)) |
| Screen context | Samples an eligible window, obtains local OCR text through Windows OCR, and manages separate window/live sharing consent ([`src/Context.cs`](../src/Context.cs), [`src/LocalReader.cs`](../src/LocalReader.cs), [`src/MainWindow.xaml.cs`](../src/MainWindow.xaml.cs)) |
| Providers | Sends text requests to Groq or image requests to NVIDIA when enabled and authorized; streams response text into the UI ([`src/Cloud.cs`](../src/Cloud.cs)) |
| Local persistence | Keeps bounded optional chat history, encrypted keys, facts, and notes on the Windows user profile ([`src/Conversation.cs`](../src/Conversation.cs), [`src/Notes.cs`](../src/Notes.cs), [`src/Facts.cs`](../src/Facts.cs), [`src/Cloud.cs`](../src/Cloud.cs)) |
| Speech | Uses Windows speech APIs for dictation and optional read-aloud ([`src/Speech.cs`](../src/Speech.cs)) |

## Request flow

```mermaid
flowchart TD
    U[User input] --> W[WPF session]
    W --> P[Local planner]
    P -->|Supported local action| A{Approval mode and confirmation}
    A -->|Allowed| D[Windows app or desktop action]
    D --> V[Result shown in session]
    P -->|Question or screen request| C{Cloud enabled, key present, consent satisfied}
    S[Optional screen sampling] --> O[Local Windows OCR]
    O --> C
    C -->|Text request| G[Groq API]
    C -->|Image request| N[NVIDIA API]
    G --> W
    N --> W
    W --> M[Optional encrypted local memory]
```

The planner and provider are separate. Provider text is displayed as a response; it is not dispatched as a tool call. Local commands are parsed and executed by the application. The parser supports only specific task types, not arbitrary shell commands ([`src/Planner.cs`](../src/Planner.cs), [`src/Desktop.cs`](../src/Desktop.cs), [`src/Cloud.cs`](../src/Cloud.cs)).

## Approval and screen sharing

The UI offers **Observe only**, **Ask before acting**, and **Supervised · routine apps and chat**. Observe only blocks local actions. Ask before acting requests approval before supported actions and cloud requests. Supervised mode can run routine local commands and eligible typed chat without a separate per-request approval; searches and other non-routine cases still request approval. User-entered sensitive patterns and sensitive recent context also cause requests to be blocked or gated ([`src/MainWindow.xaml`](../src/MainWindow.xaml), [`src/MainWindow.xaml.cs`](../src/MainWindow.xaml.cs)).

Screen observation is separately enabled. Captured window data is processed locally for OCR. Sharing recognized text or an image with a provider is subject to the active approval mode; a user can grant a matching window/provider combination for up to five minutes. Live AI has its own approval and shares changing content from one window for up to five minutes, at most 15 requests, with at least seven seconds between requests. Switching windows, stopping, or ending live sharing ends that scope ([`src/Context.cs`](../src/Context.cs), [`src/MainWindow.xaml.cs`](../src/MainWindow.xaml.cs)).

Consent does not make screen filtering comprehensive. The app excludes configured process names and checks some sensitive strings and password controls, but has no region masking. Stop cannot reverse completed desktop actions or recall data already transmitted.

## Provider and persistence boundaries

Cloud access starts disabled. Text requests use the configured Groq model; image requests use the configured NVIDIA model. Requests may contain the current prompt, recent conversation, and—when separately allowed—recognized window text or a captured image. Provider availability and pricing are controlled by the provider, not by this application. See [Provider notes](Providers.md) ([`src/Cloud.cs`](../src/Cloud.cs), [`src/MainWindow.xaml.cs`](../src/MainWindow.xaml.cs)).

Local saved data uses Windows current-user DPAPI protection. Recent chat is bounded to 12 turns and 6,500 total characters and is persisted only when its setting is enabled. Facts and private notes are separate; adding saved facts to a cloud request is a separate session opt-in. Current-user protection is not a boundary against other software running as the same Windows user ([`src/Conversation.cs`](../src/Conversation.cs), [`src/Facts.cs`](../src/Facts.cs), [`src/Notes.cs`](../src/Notes.cs), [`src/Cloud.cs`](../src/Cloud.cs)).

## Build and checks

The application targets `net10.0-windows` and `win-x64`, and uses WPF and Windows Forms. Build and default check commands, along with the Windows Desktop pack and offline NuGet-source requirements, are in the [README](../README.md). Automated checks use fake HTTP for provider protocol paths; live provider, screen, and microphone scenarios are separate ([`src/OneDive.csproj`](../src/OneDive.csproj), [`tests/Program.cs`](../tests/Program.cs), [`tests/Live.cs`](../tests/Live.cs)).
