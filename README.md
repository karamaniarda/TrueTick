# TrueTick

[![CI & Release](https://github.com/karamaniarda/TrueTick/actions/workflows/ci-release.yml/badge.svg)](https://github.com/karamaniarda/TrueTick/actions/workflows/ci-release.yml)
[![Latest Release](https://img.shields.io/github/v/release/karamaniarda/TrueTick)](https://github.com/karamaniarda/TrueTick/releases/latest)
![.NET 10 / Windows 11](https://img.shields.io/badge/.NET_10-Windows_11_x64-512BD4)
[![GPLv3 License](https://img.shields.io/badge/License-GPLv3-10E593.svg)](LICENSE)

[English](README.md) · [Türkçe](README.tr.md)

TrueTick is a single-file portable desktop and CLI tool for 64-bit Windows 11 (`x64`), built with `.NET 10` and `WPF` with zero third-party NuGet packages. It starts read-only without installation, leaves no background service behind, and makes zero network calls.

It is not a magic FPS booster. When a setting does not match your hardware or is already healthy, TrueTick marks it as not needed and leaves it alone. Before anything changes, every module shows a plain summary, honest tradeoffs, and the exact `Current -> Target` Registry, Service, or PowerCfg path — and bulk actions preview every change in a shared Dry-Run modal before writing.

**[Download TrueTick.exe (`v1.3 · Portable`)](https://github.com/karamaniarda/TrueTick/releases/download/v1.3.0/TrueTick.exe)** · [Release Notes & SHA-256](https://github.com/karamaniarda/TrueTick/releases/tag/v1.3.0) · [Full Changelog (`v1.3`)](CHANGELOG.md)

*Unsigned open-source binary: Windows SmartScreen may warn on first launch. Verify the SHA-256 hash and GitHub Build Provenance before running; see [File Verification and SmartScreen](#file-verification-and-smartscreen).*

![TrueTick Overview showing hardware summary, Core Tweaks bar, prioritized checks, and System Status strip](docs/screenshots/overview.png)

| Optimizations | Module Detail (`ⓘ`) |
| --- | --- |
| ![TrueTick Optimizations showing tiered modules and hardware-filtered Not needed section](docs/screenshots/optimizations.png) | ![TrueTick Module Detail showing plain summary, tradeoff note, and exact Current to Target path](docs/screenshots/detail.png) |

| Diagnostics | Maintenance |
| --- | --- |
| ![TrueTick Diagnostics showing 6-metric hardware strip and 5s Timer Jitter and Raw Input Mouse Polling tests](docs/screenshots/diagnostics.png) | ![TrueTick Maintenance showing Startup auditor, safe temp cleanup, and 3-step System Health](docs/screenshots/maintenance.png) |

---

## What It Does

TrueTick organizes its tools across five tabs in a fixed `1160×720` (`CanMinimize`, `PerMonitorV2` DPI-aware with small-screen/high-DPI fit guard) Neutral Graphite workspace:

* **Overview:** Locked `2+1` workbench with a unified 6-row hardware list (dual-GPU subrows, laptop battery health, 100 Mbps Ethernet bottleneck detection), a 10-tick Core Tweaks readiness bar, up to 3 prioritized actions, a full-width bottom `4×1` System Status strip (`ReBAR`, `HVCI`, `TRIM`, `HPET` -> Diagnostics), and one-click anonymous report export (`.md` or `.txt`).
* **Optimizations:** 22 hardware-aware modules across Core Tweaks, Optional, and Per-Game DirectX (`GpuPreference`, `SwapEffectUpgradeEnable`, `AutoHDREnable`) segments, shared Dry-Run diff preview for bulk actions and profile imports, and a three-part info (`ⓘ`) modal with one-click diff copy.
* **Diagnostics:** 100% read-only, on-demand measurements (zero startup impact, zero network calls): 6-metric hardware/audio/HDR strip, 5s high-resolution Waitable Timer Jitter (`p50/p95/p99` + sparkline) and 5s Raw Input mouse polling with Before/After baseline comparison, 30-day Windows System Event Log (`WHEA`, GPU TDR, `KP41`, `BugCheck`, `Minidump`) & active driver age scanner, and read-only PCIe MSI Mode table.
* **Maintenance:** Startup app auditor (`StartupApproved` including StartupFolder parity + read-only Scheduled Tasks), Cleanup & Repair (5-category on-demand temp cleanup with strict shader/Prefetch/Windows Update protection + Broken Tweak Repair), and 3-step System Health (`DISM` / `SFC` with read-only `CBS.log` summary).
* **Backups:** Resizable `GridSplitter` layout with atomic JSON backups, per-module revert inside multi-module bundles, and full `Restore All`.

Hardware-aware decisions in practice:

* **Dual-CCD Ryzen X3D protection:** On `7900X3D`, `7950X3D`, `9900X3D`, and `9950X3D` processors, Game Mode / DVR is excluded from auto-recommendations and Core Parking Off is marked not needed so 3D V-Cache core parking stays intact.
* **Laptop power and PCIe awareness:** Running at 60 Hz on battery is treated as informational rather than a warning, and laptop GPUs operating at normal `x8` PCIe link width are not flagged unless the link drops to `<= x4`.
* **Audio software and internal speaker guard:** Pure stereo audio (`DisableSysFx=1`) is excluded from auto-recommendations whenever third-party EQ/audio software or laptop internal speakers are detected.
* **OEM control suite detection:** When `MSI Center`, `OMEN Gaming Hub`, or `Armoury Crate` is detected, TrueTick warns that changing power modes inside OEM software can overwrite Windows power plan values.

---

## What It Does Not Do and Limits

* **No background service or startup agent:** Open, apply, close. No daemon, Windows service, scheduled task, or run-at-boot entry is installed. Settings drift is checked only when you open the app.
* **Zero internet traffic, sockets, or telemetry:** Nothing ever leaves your PC — not even a local ICMP ping. Exported `.md` / `.txt` reports stay local, use a one-way SHA-256 hardware code, and mask `%USERPROFILE%`, usernames (preserving OEM brand paths), 8.3 short paths, Windows/AzureAD SIDs (`<SID>`), computer names, and IPv4/IPv6 addresses (`<GATEWAY>` / `<IP>`).
* **No debloat or app removal:** TrueTick does not uninstall Windows Store apps, install third-party packages, or run debloat scripts. The only non-reversible action in the app is the opt-in `safe_temp_cleanup` maintenance tool.
* **User-mode only (no kernel drivers):** TrueTick never loads a kernel driver. It cannot read SMBus SPD tables directly, control hardware fan curves, or modify BIOS/UEFI firmware, and it targets 64-bit Windows 11 (`x64`) only.
* **Anti-cheat honesty:** TrueTick never calls `OpenProcess`, injects DLLs, loads kernel drivers, kills third-party processes (`Process.Kill`), edits game `.ini`/`.cfg` files, deletes GPU shader caches (`DXCache`/`D3DSCache`), or weakens `HVCI`/`VBS`. Even so, no tool can guarantee that every anti-cheat will accept every Windows setting; if a game or anti-cheat objects to a change, revert it in one click from the Backups tab.
* **No weakening stricter user choices:** Existing stricter settings (such as `AllowTelemetry=0` or a service already set to `Disabled`) are never loosened.

---

## Reversibility, Data, and Troubleshooting

* **Atomic backups and restore:** Every reversible system write saves an atomic JSON backup under `%LOCALAPPDATA%\TrueTick\Backups\*.json` (and tracks restore state in `restore_state.json`) before mutating, covering all Registry value types (`DWord`, `QWord`, `String`, `ExpandString`, `MultiString`, `Binary`) plus `PowerCfg`, `ServiceStartType`, `ScheduledTask`, `JsonFile`, and `DisplayMode` entries. Single-module reverts merge active backups oldest-to-newest per key to restore the original value, and `Restore All` preserves your active power plan. *(Exception: opt-in `safe_temp_cleanup` permanently deletes unlocked files in `%LOCALAPPDATA%\Temp` and `CrashDumps` without a backup. Optional modules using official `HKLM` policies, `win_telemetry_edge_guard` and `win11_ai_widgets_brake`, may show a "Managed by your organization" banner in Windows Settings or Edge until reverted.)*
* **Local data and logs:** Alongside backups, `%LOCALAPPDATA%\TrueTick\` stores `logs\truetick.log` (structured diagnostic log with 512 KB rotation), `crash.log` (unhandled exception log), `language.json` (TR/EN preference), and `games_config.json` (game library settings).
* **Clean removal:** Because TrueTick is portable, there is no uninstaller. If you want to undo your changes first, restore everything from the **Backups** tab, close the app, delete `TrueTick.exe`, and optionally remove `%LOCALAPPDATA%\TrueTick\`. If you keep any applied tweaks, leave `%LOCALAPPDATA%\TrueTick\` in place so you can revert them later.
* **Reporting issues:** If you see an incorrect hardware reading or hit a bug, export an anonymous `.md` or `.txt` diagnostic report from the **Overview** tab and attach it to a GitHub Issue (along with `logs\truetick.log` or `crash.log` if relevant).

---

## 22 Modules in Three Tiers

TrueTick groups 22 hardware-aware modules into three tiers:

* **Core Tweaks (10 modules):** Only modules with `AutoRecommended == true` for your detected hardware enter **"Apply Recommended"** (previewed first in the shared Dry-Run modal). Inapplicable modules stay collapsed under *"Not needed on this PC"*.
* **Optional (10 modules):** Never auto-applied. Includes Call Audio Ducking Off (`audio_comms_ducking`) and Bit-0-protected Accessibility Hotkeys Off (`accessibility_hotkeys_off`). Each requires explicit opt-in and documents its tradeoff.
* **Maintenance (2 modules):** Never auto-applied. Includes Broken Tweak Repair and 5-category on-demand Temp File Cleanup (never scans at startup; protects shaders, Prefetch, Windows Update, thumbcache, and `CBS.log`; Kernel Crash Dumps are unchecked by default).

<details>
<summary>Full 22-module and hardware inspection rule breakdown</summary>

### Hardware Inspection Rules (Win32 P/Invoke)
Reads system state directly via `powrprof.dll`, `gdi32.dll` (`D3DKMTQueryAdapterInfo`), `cfgmgr32.dll`, `IOCTL_STORAGE_QUERY_PROPERTY`, `QueryDisplayConfig`, `GetSystemCpuSetInformation`, and SMBIOS Type 3 / Type 17:

* Hybrid CPU topology (`P/E` and 3+ tier layouts) and Windows 11 `ActiveOverlayAcPowerScheme` efficiency-lock / Best Performance (`ded574b5`) detection
* Memory usage, installed capacity, populated slots, and `MT/s` speed (flags Single-Channel RAM excluding LPDDR/soldered modules, base JEDEC DDR4 `<= 2400 MT/s`, desktop DDR5 `4800 MT/s` EXPO/XMP info, `>= 75%` idle usage, and `16 GB` APU/UMA pressure)
* Physical GPUs, driver versions/dates, VRAM capacity (`>= 6 GB` HAGS gate), live WDDM 2.7 HAGS state (`HwSchSupported`/`HwSchEnabled`), AMD `8050S`/`8060S`/`R7` APU iGPU recognition, `cfgmgr32.dll` PCIe link width drop (desktop `< MaxLinkWidth`; laptops ignore normal `x8` and flag `<= x4`), and ReBAR BAR-size readout
* Direct `\\.\C:` `IOCTL_STORAGE_QUERY_PROPERTY` NVMe/SSD verification, TRIM (`DisableDeleteNotification`), and forced HPET (`useplatformclock`) checks
* SMBIOS Type 3 chassis classification (prevents USB UPS desktops from being misclassified as laptops on motherboards that report a valid desktop chassis type), power source (`AC`/Battery and Energy Saver) awareness (Battery 60 Hz as info, AC 60 Hz as warning), `eDP`/`LVDS` internal panel labeling, MPO-aware Mixed-Hz multi-monitor info, `Uptime > 5 days` Fast Startup warning, and Default-Gateway physical network selection filtering out VPN/virtual adapters (`WireGuard`, `TAP`, `Radmin`, `Tailscale`, `ZeroTier`, `VMware`, `VirtualBox`, `Npcap`, `vEthernet`)

### Recommended (10 Modules, 5x2)
1. `win_game_prio_net`: `Win32PrioritySeparation=38`, `SystemResponsiveness=10`, preserves Windows default `NetworkThrottlingIndex=10`, and sets MMCSS `Tasks\Games` (`GPU Priority=8`, `Priority=6`, `Scheduling/SFIO=High`).
2. `mouse_raw_precision`: Disables Enhance Pointer Precision (`0/0/0`) and applies live via `SystemParametersInfoW(SPI_SETMOUSE)` (including on backup restore); notes that modern games mostly use Raw Input (`WM_INPUT`).
3. `nvme_apst_latency`: Sets AC NVMe Idle/Primary/Secondary latency tolerance to `0 ms` via `powrprof.dll`.
4. `usb_power_guard`: Disables AC USB Selective Suspend and USB 3 Link Power Management (`d4e98f31-...`).
5. `hybrid_cpu_epp`: Hybrid CPUs: `PERFEPP=60%`, `PERFEPP1=20%`, Class 1 P-Core only `LATENCYHINTEPP1=0%` and `LATENCYHINTPERF1=100%`, plus AC-only `powrprof.dll!PowerSetActiveOverlayScheme` Balanced alignment without direct `PowerSchemes` registry writes (manual on 3+ tier CPUs).
6. `gpu_presentation_hygiene`: Verifies live WDDM 2.7 HAGS status (no false positive when already active by default), sets `HwSchMode=2` when needed (required for NVIDIA DLSS Frame Generation; auto-recommended only on dGPU `>= 6 GB VRAM`, left manual if user explicitly disabled `HwSchMode=1`, reboot required), keeps global FSO enabled (`GameDVR_FSEBehaviorMode=0` and `GameDVR_HonorUserFSEBehaviorMode=0`), and disables AMD `EnableUlps=0` (real AMD dGPU or laptop AMD GPU only); leaves NVIDIA ShadowPlay / Instant Replay (`DwmDvrEnabledV1`) untouched.
7. `game_mode_dvr`: `AutoGameModeEnabled=1`, `AppCaptureEnabled=0`, `GameDVR_Enabled=0` (HKCU only; auto-excluded on Dual-CCD Ryzen `7900X3D`/`7950X3D`/`9900X3D`/`9950X3D`).
8. `hybrid_gpu_routing`: Writes `GpuPreference=1;` while preserving existing flags (`AutoHDREnable`/`SwapEffectUpgradeEnable`), cleans stale `Discord\app-*` and `Opera GX\*` entries automatically, and repairs Spotify `prefs` hardware acceleration when Spotify is closed (left manual on desktops and laptops whose primary display is wired directly to the dGPU).
9. `ethernet_eee_guard`: Disables `*EEE`, `AdvancedEEE`, `PowerSavingMode`, `EnableGreenEthernet`, `GigaLite`, `EEELinkAdvertisement`, `ULPMode`, and `ReduceSpeedOnPowerDown` on active physical Ethernet.
10. `audio_pure_stereo`: `DisableSysFx=1` on default audio render endpoint (auto-excluded if third-party audio/EQ software or laptop internal speakers are detected; requires restart or Windows Audio service refresh).

### Optional (10 Modules, Never Auto-Applied)
11. `win_telemetry_edge_guard`: SKU-aware `AllowTelemetry` (`Home/Pro=1`, `Enterprise/Edu=0`), `DODownloadMode=0`, Edge `StartupBoostEnabled=0` and `BackgroundModeEnabled=0`. Official `HKLM` policies may show a "Managed by your organization" banner in Windows Settings or Edge until reverted.
12. `global_timer_res`: `GlobalTimerResolutionRequests = 1` on Windows 11 (restart required; laptop idle power note).
13. `nvidia_fvsvc_dgpu_sleep`: Disables and stops `FvSvc` on NVIDIA hybrid laptops (never force-kills running `NVIDIA Overlay`; preserves Instant Replay).
14. `net_rsc_flowcontrol`: Disables `*RscIPv4`/`*RscIPv6` on active Wi-Fi/Ethernet.
15. `win11_ai_widgets_brake`: Official `HKLM` policies `DisableClickToDo=1`, `DisableAIDataAnalysis=1`, primary Widgets policy `HKLM\SOFTWARE\Policies\Microsoft\Dsh\AllowNewsAndInterests=0`, secondary `HKCU\...\TaskbarDa=0` (skipped on cross-account elevation or access-denied errors), and `WSAIFabricSvc=Manual` (preserves `Disabled`). May show a "Managed by your organization" banner in Windows Settings until reverted.
16. `dwm_mpo_toggle`: `OverlayTestMode = 5` (Display Stutter Protection / MPO toggle for flicker or stutter troubleshooting).
17. `desktop_core_parking_off`: AC `CPMINCORES=100%`, `CPMINCORES1=100%`, `PCIe ASPM=0` (laptop heat/fan warning; automatically marked `Not Needed` on Dual-CCD Ryzen `7900X3D`/`7950X3D`/`9900X3D`/`9950X3D` CPUs to protect 3D V-Cache core parking).
18. `os_services_faststartup`: `HiberbootEnabled=0`, `NtfsDisableLastAccessUpdate`, `DiagTrack`/`WerSvc`/`InventorySvc`, and `SysMain` only when `IOCTL_STORAGE_QUERY_PROPERTY` confirms an SSD.
19. `audio_comms_ducking`: Sets `HKCU\Software\Microsoft\Multimedia\Audio\UserDuckingPreference = 3` so Windows stops lowering game/media volume when a call or voice app starts (no Admin required).
20. `accessibility_hotkeys_off`: Clears only the hotkey trigger bit (Bit 2) on Sticky, Toggle, and Filter Keys with live `SystemParametersInfoW` sync, while strictly protecting users who have accessibility features active (Bit-0 safety shield; no Admin required).

### Maintenance (2 Modules, Never Auto-Applied)
21. `broken_tweak_repair`: Cleans obsolete `IoPageLockLimit=1`, repairs `<100` mouse/keyboard queue sizes, restores `NetworkThrottlingIndex=0xFFFFFFFF` to Windows default `10`, and repairs stale `GameDVR_DXGIHonorFSEWindowsCompatible=1` with backups.
22. `safe_temp_cleanup`: On-demand 5-category cleanup (User Temp with strict root/reparse validation, Application Crash Dumps, User + ProgramData WER, Admin System Temp, and default-unchecked Admin Kernel Crash Dumps with BSOD evidence warning). Strictly excludes `Prefetch`, `SoftwareDistribution`, `Delivery Optimization`, `thumbcache`, `CBS.log`, GPU shader caches, and active NVIDIA capture folders.

</details>

---

## File Verification and SmartScreen

Download `TrueTick.exe` and its matching `TrueTick.exe.sha256` file from the [GitHub Releases](https://github.com/karamaniarda/TrueTick/releases/latest) page. Because this open-source binary is not signed with a commercial Authenticode certificate, Windows SmartScreen may warn on first launch. Verify the hash and GitHub Build Provenance attestation first, and choose **More info > Run anyway** only if they match (or build from source below):

```powershell
# Verify SHA-256 hash against TrueTick.exe.sha256
Get-FileHash .\TrueTick.exe -Algorithm SHA256

# Verify CI build provenance attestation via GitHub CLI
gh attestation verify TrueTick.exe -R karamaniarda/TrueTick
```

---

## Why Administrator?

* **Read-only by default:** TrueTick opens as a standard user without forcing a UAC prompt (selecting Turkish on Turkish Windows UI locales and English on all other locales on first launch, with instant in-app TR ↔ EN switching). Hardware inspection, the Diagnostics tab (timer jitter, raw input mouse polling, event log, driver age), PCIe MSI Mode diagnostics, and anonymous report exports work without elevation.
* **Elevation only when writing:** Administrator rights are requested via a themed UAC restart confirmation dialog only when you explicitly apply a system-level setting, adjust a Windows service or startup entry, run `DISM`/`SFC`, or restore a machine-level backup (`HKLM`, Service Control Manager, `powrprof.dll`).
* **Cross-account safety lock:** If you elevate with a different administrator account than the signed-in user, TrueTick automatically locks all per-user (`HKCU` and user-profile) mutations and restores so it never writes to the wrong profile.
* **Least-privilege audio writes:** Audio endpoint tweaks (`DisableSysFx`) use `SeBackupPrivilege` / `SeRestorePrivilege` without modifying `TrustedInstaller` ACL ownership.

---

## Portable Profiles (`.truetick.json`) and CLI

Export and import privacy-clean `.truetick.json` profiles (module IDs and optional app names only, zero user paths) from the GUI or run headless via CLI:

```powershell
# Export a full Markdown diagnostic report without opening the GUI
.\TrueTick.exe --export-report C:\Temp\system_report.md

# Validate and apply a portable .truetick.json profile with full backups
.\TrueTick.exe --apply-profile .\my_gaming.truetick.json
```

---

## Build and Self-Test

Requirements: Windows 11 (`x64`) and the `.NET 10 SDK`.

```powershell
# Build solution (0 errors, 0 warnings) and run all 121 deterministic tests (+ 1 isolated live HKCU test in CI via --ci-live-hkcu)
dotnet build src/TrueTick/TrueTick.csproj -c Release /warnaserror
dotnet run --project tests/TrueTick.Tests/TrueTick.Tests.csproj -c Release

# Publish a single-file portable build
dotnet publish src/TrueTick/TrueTick.csproj -p:PublishProfile=PortableWinX64 -o dist/TrueTick_v1.3.0_Portable
```

---

## How It Is Made

I build and maintain TrueTick on my own. I use AI coding tools during development, while architecture decisions, project guardrails ([AGENTS.md](AGENTS.md)), automated test reviews, and real-hardware testing stay under my direct control. TrueTick itself contains no AI features and connects to no AI or cloud services.

---

## License

[GNU General Public License v3.0 (GPLv3)](LICENSE)
