---
name: truetick-publish-verify
description: >-
  Builds, tests, publishes, and verifies the TrueTick single-file Windows x64 executable
  using PortableWinX64.pubxml, checking exit codes, binary size, SHA-256, active Desktop
  path (including OneDrive), and user AppData preservation. Use when asked to build,
  publish, verify a release binary, or update the Desktop TrueTick.exe.
---

# TrueTick Publish & Verification Runbook

## Pre-Flight Guardrails
1. Record file count in `$env:LOCALAPPDATA\TrueTick` before running any command; it must remain identical afterward.
2. Never overwrite an existing stable `dist\TrueTick_v*\` folder when publishing a newer or `-dev` build.
3. Never run `git commit`, `git tag`, `git push`, or GitHub release commands unless explicitly requested.

## Steps
1. **Release Build & Isolated Tests:**
   - Run `dotnet build src/TrueTick/TrueTick.csproj -c Release /warnaserror` and verify `$LASTEXITCODE -eq 0`.
   - Run `dotnet run --project tests/TrueTick.Tests/TrueTick.Tests.csproj -c Release` and verify all tests pass (`$LASTEXITCODE -eq 0`).
2. **Single-File Compressed Publish:**
   - Read `<Version>` from `src/TrueTick/TrueTick.csproj`.
   - Publish via profile:
     `dotnet publish src/TrueTick/TrueTick.csproj -p:PublishProfile=PortableWinX64 -o "dist\TrueTick_v<Version>_Portable"`
   - Check `$LASTEXITCODE -eq 0` explicitly (Windows PowerShell 5.1 does not stop on native exit codes).
3. **Binary Verification:**
   - Verify `TrueTick.exe` exists, size is within `45–80 MB` (`~62 MB` expected), and compute `Get-FileHash -Algorithm SHA256`.
4. **Optional Desktop Update (only when requested):**
   - Resolve active Desktop via `[Environment]::GetFolderPath('Desktop')` (handles OneDrive redirection automatically).
   - Ensure no `TrueTick` process is running (`Get-Process TrueTick -ErrorAction SilentlyContinue`), copy the exe, and verify source vs. Desktop `SHA-256` match.
5. **Post-Flight Verification:**
   - Re-check `$env:LOCALAPPDATA\TrueTick` file count matches Step 1.
