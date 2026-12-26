# 0.1.0 Alpha · 2026-12-24

First local Windows build. Added offline setup, WPF sessions, approval gates, Calculator and Notepad actions, browser handoff, Windows dictation and speech hooks, foreground window observation, optional streaming providers, encrypted key storage, local SQLite notes and offline checks. Corrected Calculator frame ownership and automation ID matching during live testing. See log/Codex for details.
## 0.2.0 beta · 2026-12-24
Added registered app launch, session context, encrypted chat opt-in, OCR, approved live Groq window summaries, and a 500 MB memory budget. See log/Codex/beta.md.
## 0.2.1 beta · 2026-12-24

Current executable is releases/0.2.1-beta/OneDive.exe. Supervised is the default. Enabling cloud chat allows routine typed chat with recent context without repeated prompts. Recognized routine installed apps open directly. Use Ask before acting to restore previews. Searches, unreviewed voice, uncertain apps, manually chosen files and sensitive operations retain prompts. Allow window grants five minutes of questions for that window and provider mode. Screen off revokes it. Background Live AI has separate approval.

Type "remember that I prefer short replies" and "what do you remember?" for encrypted local facts. Manage via Settings > Local memory > Show facts > View. Private notes are separate. Include saved facts in cloud chat is opt-in each session, limited to the latest 12 eligible facts and 2000 characters. Clear chat does not erase facts. Stop resets sharing. Provider answers may include facts in recent chat, so clear chat to remove that context too.
