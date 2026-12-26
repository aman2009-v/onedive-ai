# Optional provider integrations

OneDive 0.2.1 beta supports optional remote requests to two providers. This page describes the implemented routes, not provider availability, pricing, account entitlements, or a guarantee that a model will work.

## Implemented routes

| Request | Provider endpoint | Default model identifier |
| --- | --- | --- |
| Text chat and recognized screen text | Groq chat completions API | `openai/gpt-oss-20b` |
| Image input | NVIDIA chat completions API | `nvidia/nemotron-3-nano-omni-30b-a3b-reasoning` |

The `openai/` prefix is part of the configured model identifier sent to Groq; this code sends that request to Groq and does not call the OpenAI API. Model identifiers can be changed in Settings. The default values and request endpoints are in [`src/Cloud.cs`](../src/Cloud.cs), and example settings are in [`config/defaults.example.json`](../config/defaults.example.json).

## Enable and review

1. Start with cloud disabled. Keeping it disabled prevents provider inference requests.
2. In Settings, enter a key obtained from the relevant provider and save it. Keys are protected with Windows current-user DPAPI in the local OneDive data directory. Do not place keys in configuration files, source, issue reports, or test fixtures ([`src/Cloud.cs`](../src/Cloud.cs)).
3. Enable cloud for the session and choose the request type. Groq receives text. NVIDIA image mode sends an image along with the text prompt.
4. Review the confirmation preview before approving. A request can include the prompt and recent conversation. Screen text or images are included only through screen flows and their approval/grant controls. Provider services receive and process submitted data; usage can incur charges.

Supervised mode may send eligible typed chat to Groq without a separate prompt after cloud is enabled. Screen sharing still has separate consent. Ask before acting prompts for cloud requests. See [Architecture and data flows](Architecture.md) for approval scope and privacy boundaries.

## Boundaries and validation

- Model output is streamed as text. The application does not send tool definitions or execute provider-generated actions ([`src/Cloud.cs`](../src/Cloud.cs)).
- The implementation does not document or promise provider rate limits, free-tier access, model availability, retries that succeed, or fallback to another provider. Provider errors and timeouts can occur.
- The default automated checks use a fake HTTP handler. They test request routing, simulated streaming, and error paths; they do not contact either provider ([`tests/Program.cs`](../tests/Program.cs)).
- Live provider scenarios are separate and require a Windows desktop, valid provider keys, and network access. NVIDIA image analysis is experimental and should not be relied on for critical work ([`tests/Live.cs`](../tests/Live.cs)).

Before enabling a provider, confirm the current terms, billing, data handling, and model access directly with that provider. This repository does not guarantee that a particular account is free or that a previously available model remains available.
