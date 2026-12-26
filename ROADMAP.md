# Roadmap and known limitations

This is a list of work to consider, not a delivery schedule, promise of a future release, or description of current features. OneDive remains a 0.2.1 beta.

## Known limitations in the current source

- Local command parsing supports a narrow set of tasks; it is not a general-purpose computer-use agent ([`src/Planner.cs`](src/Planner.cs)).
- Notepad text entry requires a fresh, empty document. Existing Notepad processes are not reused for writing ([`src/Desktop.cs`](src/Desktop.cs)).
- Web search opens Bing in the default Windows browser but does not verify the page or results ([`src/Desktop.cs`](src/Desktop.cs)).
- Screen capture and OCR can miss content or expose private content. Filtering is incomplete and there is no user-controlled region masking ([`src/Context.cs`](src/Context.cs), [`src/Desktop.cs`](src/Desktop.cs)).
- Provider availability and model behavior depend on external services. NVIDIA image mode and audio/device behavior need further real-environment validation ([`src/Cloud.cs`](src/Cloud.cs), [`src/Speech.cs`](src/Speech.cs)).
- Stop cancels pending work but cannot undo completed local actions or recall a request already sent to a provider.

## Potential follow-up work

1. Validate the app on clean Windows x64 installations and test audio, screen capture, OCR, and both provider integrations with documented test conditions.
2. Improve target/result verification for browser and Notepad scenarios, including Notepad's current empty-document limitation.
3. Explore region masking, more user-directed screen context, and accessibility improvements before broadening automation.
4. Measure memory, capture/OCR cost, cancellation behavior, and fullscreen handling on representative hardware before making performance claims.
5. Reassess safety and validation criteria before changing beta status or describing any future package as a release.

No dates, performance targets, completed test results, or release commitments are implied by this list.
