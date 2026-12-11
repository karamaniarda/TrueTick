# Contributing to TrueTick

Thank you for your interest in improving TrueTick. Keep changes focused, deterministic, and aligned with the project's safety boundaries.

## Prerequisites

- Windows 11 (`x64`)
- `.NET 10 SDK`
- Zero external NuGet dependencies

## Build & Test

Every pull request must build cleanly with warnings treated as errors and pass all **70/70** isolated unit tests:

```powershell
dotnet build src/TrueTick/TrueTick.csproj -c Release /warnaserror
dotnet run --project tests/TrueTick.Tests/TrueTick.Tests.csproj -c Release
```

Tests must remain strictly isolated (using temporary directories and `DiagnosticLog.OverrideDirectory`) and must never modify live system settings or `%LOCALAPPDATA%\TrueTick`.

## Localization (TR / EN)

TrueTick supports live Turkish and English switching. Any user-facing text must be added to both languages in the centralized localization tables (`Strings`, `Loc`, and `ModuleLocalization`) without leaving hardcoded UI strings or technical keys on card surfaces.

## Safe Module Rules

When adding or modifying an optimization module:

- **No anti-cheat or process contact:** Never use `OpenProcess`, `Process.Kill`, kernel drivers, hooks, or `HVCI`/`VBS` changes.
- **No placebo or destructive tweaks:** Only apply verifiable, hardware-aware settings with clear thresholds inside `AdvisorEngine` / module evaluators.
- **Atomic reversibility:** Capture original state via `BackupManager` before mutating, never weaken stricter existing user settings (e.g., `AllowTelemetry 0 -> 1` or service `4 -> 3`), and respect cross-account `HKCU` locks.
- **Required tests:** Include both a rollback/revert test and a hardware-threshold or edge-case test.
