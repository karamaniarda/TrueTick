# TrueTick

[English](README.md) · [Türkçe](README.tr.md)

TrueTick is a lightweight Windows 11 (`x64`) desktop tool that inspects your hardware topology read-only and applies reversible low-latency system tweaks—with zero background services and zero third-party dependencies.

Built on `.NET 10` and `WPF` with no external NuGet packages.

**[Download TrueTick.exe (`v1.0.0-beta`, 61.96 MB)](https://github.com/karamaniarda/TrueTick/releases/download/v1.0.0-beta/TrueTick.exe)** · [Release Notes & SHA-256](https://github.com/karamaniarda/TrueTick/releases/tag/v1.0.0-beta)

---

## Design Principles

* **Open, apply, close:** Leaves no background process, Windows service, scheduled task, or startup entry behind.
* **No hooks or anti-cheat conflicts:** Never calls `OpenProcess`, loads kernel drivers, or injects into games. Audio settings (`DisableSysFx`) are written using `SeBackupPrivilege` / `SeRestorePrivilege` without altering `TrustedInstaller` ACLs.
* **Everything is reversible:** Before changing anything, TrueTick records only the values it actually modifies to `%LOCALAPPDATA%\TrueTick\Backups\` as module-tagged JSON. On elevated changes, it also attempts a non-blocking Windows System Restore Point once per 24 hours (`SRSetRestorePointW`).
* **No telemetry:** Nothing leaves your machine. Exported Markdown reports automatically strip `%USERPROFILE%`, usernames, and hostnames.

---

## Hardware & System Inspection

TrueTick reads system state directly through Win32 APIs and the Windows Registry:

* CPU core topology via `GetSystemCpuSetInformation` (detects hybrid P/E and 3+ tier layouts)
* Memory usage (`GlobalMemoryStatusEx`) plus installed capacity, populated slots, and `MT/s` speed via SMBIOS Type 17
* Physical GPUs and driver versions/dates, filtering out stale PCI entries and virtual display adapters (`Parsec`, `spacedesk`, `OBS`, `VMware`, `VBox`, etc.)
* Real monitor EDID model names and active/max refresh rates (`QueryDisplayConfig`, `EnumDisplaySettingsW`)
* System drive (`C:`) interface (`NVMe` / `SATA`) and free space, active Ethernet/Wi-Fi link speed, Windows 11 build/uptime, and enabled startup entries

When issues show up—such as a monitor running below its max refresh rate, high disk usage, long uptime, crowded startup list, or single-channel RAM on desktops—they appear under **Smart Findings** with direct links to the relevant Windows settings.

---

## Optimization Modules

TrueTick ships 7 targeted modules and disables anything that doesn't fit your machine:

| # | Module | Elevation | Condition | What it changes |
|---|---|---|---|---|
| 1 | Game Responsiveness & Network Scheduler | Admin | All PCs | `Win32PrioritySeparation=38`, MMCSS `SystemResponsiveness=10`, `NetworkThrottlingIndex=10`, `Latency Sensitive="True"` |
| 2 | NVMe Latency Protection | Admin | Supported power plans | Active `AC` power plan NVMe Idle Timeout and Primary/Secondary Latency Tolerance set to `0 ms` |
| 3 | USB Power Protection | Admin | Supported power plans | Active `AC` power plan USB Selective Suspend disabled |
| 4 | Hybrid CPU EPP Balance | Admin | Hybrid CPUs with both `PERFEPP` & `PERFEPP1` | Sets `PERFEPP1=20%` (P-Core) and `PERFEPP=60%` (E-Core); excluded from auto-apply on 3+ tier CPUs |
| 5 | Dual GPU App Routing | Standard | Physical iGPU + dGPU | Sets `GpuPreference=1;` for installed background apps (Discord, browsers, Spotify, Steam WebHelper, Apple Music) |
| 6 | Game Mode & DVR Cleanup | Standard | All PCs | Enables Windows Game Mode and disables background `GameDVR` capture |
| 7 | Audio Pure Stereo (`DisableSysFx`) | Admin | Active render endpoint | Disables APO/SysFx DSP chain on the default output; excluded from auto-apply if G HUB, Sonar, Synapse, Nahimic, or Dolby Access is installed |

If OEM control software (`OMEN Gaming Hub`, `Armoury Crate`, `Lenovo Vantage`, `MSI Center`) is detected, TrueTick flags it so you know switching OEM power profiles can reset `powercfg` values.

---

## Build & Self-Test

Requirements: Windows 11 (`x64`) and the `.NET 10 SDK`.

```powershell
# Build solution and run the 9 edge-case tests
dotnet build TrueTick.sln -c Release
dotnet run --project tests/TrueTick.Tests/TrueTick.Tests.csproj -c Release

# Publish a self-contained single-file binary
dotnet publish src/TrueTick/TrueTick.csproj -c Release -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none `
  -p:DebugSymbols=false `
  -o dist/TrueTick_v1.0.0-beta_Portable
```

---

## Download & Checksum (`v1.0.0-beta`)

Grab `TrueTick.exe` from the [Releases](https://github.com/karamaniarda/TrueTick/releases/tag/v1.0.0-beta) page. Since the open-source binary isn't signed with a commercial certificate, Windows SmartScreen may show a warning on first run; you can verify the file hash before launching or build from source above.

* **File:** `TrueTick.exe` (`win-x64`, self-contained, `61.96 MB`)
* **SHA-256:** `EDD485F301AB25F9E88BE07F526D506A2BC83A00CCC50BD8B526FC71AE4F7D6D`

---

## License

[MIT](LICENSE)
