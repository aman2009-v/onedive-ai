# Contributing

OneDive is a Windows-only 0.2.1 beta. Contributions that improve correctness, accessibility, privacy, documentation, or test coverage are welcome. Keep changes focused and describe user-visible behavior, permissions, and remaining limitations.

## Development setup

1. Use a Windows x64 machine with the .NET 10 SDK and Windows Desktop targeting pack installed.
2. Clone the repository and open PowerShell in its root directory.
3. Restore and build:

   ```powershell
   dotnet restore .\OneDive.sln --configfile .\NuGet.Config
   dotnet build .\OneDive.sln -c Release --no-restore
   ```

   `NuGet.Config` clears package sources. The required SDK and framework packs must therefore already be installed or cached.

4. Run the existing checks:

   ```powershell
   dotnet run --project .\tests\Checks.csproj -c Release
   ```

   The checks exercise local parsing, persistence, UI flows, and simulated provider responses. They require Windows/WPF and do not validate live provider accounts, audio devices, or clean-machine installation. Device- and provider-dependent scenarios are in `tests/Live.cs`; run them only when their required Windows desktop, device, network, and credentials are available, and report exactly what was tested.

## Changes and pull requests

- Start with an issue or explain the problem, expected behavior, and a minimal non-sensitive reproduction.
- Keep changes small. Do not include unrelated refactors or remove unrelated tests.
- For behavior changes, update the relevant documentation and tests. Cite the source of new documentation claims.
- Report the commands and environment used for validation, including checks that could not run.
- Never commit API credentials, personal data, local memory/database files, logs, build output, or sensitive screen captures. Do not include real provider keys in tests or examples.
- Do not present experimental features as supported or claim testing that was not performed.
