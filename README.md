# TrueTick

[![CI & Release](https://github.com/karamaniarda/TrueTick/actions/workflows/ci-release.yml/badge.svg)](https://github.com/karamaniarda/TrueTick/actions/workflows/ci-release.yml)
[![Latest Release](https://img.shields.io/github/v/release/karamaniarda/TrueTick)](https://github.com/karamaniarda/TrueTick/releases/latest)
![.NET 10 / Windows 11](https://img.shields.io/badge/.NET_10-Windows_11_x64-512BD4)
[![GPLv3 License](https://img.shields.io/badge/License-GPLv3-10E593.svg)](LICENSE)

[English](README.md) · [Türkçe](README.tr.md)

TrueTick is a lightweight Windows 11 (`x64`) desktop and CLI tool that inspects your hardware topology read-only via native Win32 APIs and applies reversible, tiered low-latency system tweaks—with zero background services and zero third-party dependencies.

Built on `.NET 10` and `WPF` with **zero external NuGet packages**.

**[Download TrueTick.exe (`v1.2.1`)](https://github.com/karamaniarda/TrueTick/releases/download/v1.2.1/TrueTick.exe)** · [Release Notes & SHA-256](https://github.com/karamaniarda/TrueTick/releases/tag/v1.2.1)

![TrueTick Overview — hardware summary and reflexive advisor](docs/screenshots/overview.png)

---

## What's New in v1.2.1

* **v1.2.1 Surgical Fixes & Session Impact:** Fixed post-revert false `[DRIFT]` across single/bundle/`RestoreAll` restores with archive separation in `Backups` and module name/ID details in drift repair logs; honest ACL-skip reporting for `Win11AiWidgetsBrake`; `10s` `schtasks.exe` timeout with explicit warning & clarified read-only log wording; clean `Maintenance` category in diagnostic reports; net session change tracking with auto-hiding post-action bar, tooltip, and net-impact reboot reminder on close.

* **5-Tab Modular Architecture (`Overview · Optimizations · Game · Maintenance · Backups`):** Dedicated `UserControl` per tab, shared `AppSession`, unified `SafeAsync` error wrapper, and centralized bilingual `Strings` / `Loc` / `ModuleLocalization` tables.
* **Live TR ↔ EN Language Switch:** Instant Turkish/English switching from the top bar with atomic persistence (`%LOCALAPPDATA%\TrueTick\language.json`) covering UI, all 20 modules, activity logs, backups, and exported reports.
* **Reflexive Advisor (`AdvisorEngine`) & One-Click Display Hz Fix:** Personalized Overview briefing with up to 3 priority actions, collapsed *"Not needed for your system (N)"* section, and `CDS_TEST` + 15-second auto-reverting display refresh rate fix (hidden on battery).
* **Game Tab & Game Lab:** Local manifest scanner for Steam, Epic, Riot, EA, and Battle.net (~25 competitive titles catalog + folder/manual `.exe` add + hybrid GPU routing), ~200 ms read-only *"Game Ready?"* 7-point check (zero third-party `Process.Kill`), 5s Raw Input (`WM_INPUT`) mouse polling/jitter test, live `NtQueryTimerResolution`, and local gateway (modem) ping/jitter.
* **Maintenance Tab:** Backup-protected `StartupApproved` Startup Auditor (critical driver/security/OEM guards + read-only Scheduled Tasks), 2-tier System Health (`DISM /CheckHealth`, cancellable `sfc /verifyonly`, corruption-gated non-cancellable `DISM /RestoreHealth` → `sfc /scannow` with restore point attempt & close protection), and strictly read-only PCIe MSI Mode diagnostics.
* **Deterministic Proof & Anonymous Reports (`TT_YYMMDD_HHmm_LXXXX.md`):** `cfgmgr32.dll` PCIe BAR ReBAR/HPET/TRIM/Timer proof view, first-launch/upgrade welcome promise, deterministic anonymous hardware-code report filename (`LXXXX` / `DXXXX`), high-efficiency TR/EN summary & module tables, session history, and extended privacy masking (`%USERPROFILE%`, `<USER>`, `<PC>`, `<SID>`, 8.3 short paths, cross-account desktop user).
* **Cross-Account Elevation Hardening & `TaskbarDa` Machine Policy:** Official `HKLM\SOFTWARE\Policies\Microsoft\Dsh\AllowNewsAndInterests = 0` primary Widgets policy; cross-account elevated sessions lock all `HKCU` / user-profile (`SafeTempCleanup`, `games_config.json`, `JsonFileEntries`) mutations and restores.
* **70/70** isolated deterministic tests pass.

---

## Screenshots

![TrueTick Optimizations — tiered modules and status overview](docs/screenshots/optimizations.png)

![TrueTick Module Detail — 3-part technical inspection overlay](docs/screenshots/detail.png)

---

## Design Principles

* **Open, apply, close:** Leaves no background process, daemon, Windows service, scheduled task, or startup entry behind. Drift detection runs on-demand when you open the app.
* **No hooks or anti-cheat conflicts:** Never calls `OpenProcess`, loads kernel drivers, alters `HVCI/VBS`, edits game `.ini`/`.cfg` files, deletes shader caches (`DXCache`/`D3DSCache`), or writes `MSISupported=1` to PCI audio controllers. Audio settings (`DisableSysFx`) use `SeBackupPrivilege` / `SeRestorePrivilege` without altering `TrustedInstaller` ACLs.
* **Atomic, multi-type reversibility:** Captures all Registry value kinds (`DWord`, `QWord`, `String`, `ExpandString`, `MultiString`, `Binary`) plus `PowerCfg`, `ServiceStartType`, `ScheduledTask`, and `JsonFile` entries into `%LOCALAPPDATA%\TrueTick\Backups\`. Backups are committed atomically only after a verified mutation, and `RestoreAll` preserves your currently active power plan.
* **No telemetry:** Nothing leaves your machine. Exported Markdown reports (`TT_YYMMDD_HHmm_LXXXX.md` / `DXXXX`) use a one-way SHA-256 anonymous hardware code and strip `%USERPROFILE%`, path-bounded usernames, 8.3 short paths, Windows SIDs (`<SID>`), cross-account desktop usernames, and machine names without corrupting technical words like `Pro` or `AMD`.

---

## Hardware Inspection & Smart Bottleneck Finder

TrueTick reads system state directly via Win32 P/Invoke (`powrprof.dll`, `cfgmgr32.dll`, `IOCTL_STORAGE_QUERY_PROPERTY`, `QueryDisplayConfig`, `GetSystemCpuSetInformation`, SMBIOS Type 17):

* Hybrid CPU topology (`P/E` and 3+ tier layouts) and Windows 11 `ActiveOverlayAcPowerScheme` efficiency-lock detection
* Memory usage, installed capacity, populated slots, and `MT/s` speed (flags Single-Channel RAM, `>= 75%` idle usage, and `16 GB` APU/UMA pressure)
* Physical GPUs, driver versions/dates, VRAM capacity (`>= 6 GB` HAGS gate), AMD `8050S`/`8060S`/`R7` APU iGPU recognition, and `cfgmgr32.dll` PCIe link width drop (desktop `< MaxLinkWidth`; laptops ignore normal `x8` and flag `<= x4`)
* Direct `\\.\C:` `IOCTL_STORAGE_QUERY_PROPERTY` NVMe/SSD verification, TRIM (`DisableDeleteNotification`), and forced HPET (`useplatformclock`) checks
* Power source (`AC`/Battery & Energy Saver) awareness (`Battery 60 Hz` as info vs `AC 60 Hz` as warning), `eDP`/`LVDS` internal panel labeling, MPO-aware Mixed-Hz multi-monitor info, `Uptime > 5 days` Fast Startup warning, and Default-Gateway physical network selection filtering out VPN/virtual adapters (`WireGuard`, `TAP`, `Radmin`, `Tailscale`, `ZeroTier`, `VMware`, `VirtualBox`, `Npcap`, `vEthernet`)
* Fixed-size (`1020×640`) obsidian dark UI (`WindowChrome`, 5 top tabs, live TR ↔ EN toggle, scrollable tab content, and non-shifting `ⓘ` detail/log/proof overlays)

---

## Tiered Optimization Engine (20 Modules)

**"Apply Recommended"** executes **only** `Recommended` modules where `AutoRecommended == true`. `Optional` and `Maintenance` modules never enter the automated bundle.

### Recommended (10 Modules — 5×2)
1. `win_game_prio_net` — `Win32PrioritySeparation=38`, `SystemResponsiveness=10`, `NetworkThrottlingIndex=10`, and full MMCSS `Tasks\Games` (`GPU Priority=8`, `Priority=6`, `Scheduling/SFIO=High`, `Latency Sensitive="True"`).
2. `mouse_raw_precision` — Disables Enhance Pointer Precision (`0/0/0`) and applies live via `SystemParametersInfoW(SPI_SETMOUSE)`.
3. `nvme_apst_latency` — Sets AC NVMe Idle/Primary/Secondary latency tolerance to `0 ms` via `powrprof.dll`.
4. `usb_power_guard` — Disables AC USB Selective Suspend and USB 3 Link Power Management (`d4e98f31-...`).
5. `hybrid_cpu_epp` — Hybrid CPUs: `PERFEPP=60%`, `PERFEPP1=20%`, Class 1 P-Core only `LATENCYHINTEPP1=0%` & `LATENCYHINTPERF1=100%` + `ActiveOverlayAcPowerScheme` Balanced alignment (manual on 3+ tier CPUs).
6. `gpu_presentation_hygiene` — `HwSchMode=2` (HAGS — auto-recommended only on dGPU `>= 6 GB VRAM`), global FSO=0 (`GameDVR_FSEBehaviorMode=0`), and AMD `EnableUlps=0` (real AMD dGPU or laptop AMD GPU only); leaves NVIDIA ShadowPlay / Instant Replay (`DwmDvrEnabledV1`) untouched.
7. `game_mode_dvr` — `AutoGameModeEnabled=1`, `AppCaptureEnabled=0`, `GameDVR_Enabled=0` (HKCU only; auto-excluded on Dual-CCD Ryzen `7900X3D`/`7950X3D`/`9900X3D`/`9950X3D`).
8. `hybrid_gpu_routing` — Token-preserving `GpuPreference=1;` (preserves `AutoHDREnable`/`SwapEffectUpgradeEnable`), Self-Healing cleanup of dead `Discord\app-*` & `Opera GX\*` paths, and Spotify `prefs` hardware acceleration repair when Spotify is closed.
9. `ethernet_eee_guard` — Disables `*EEE`, `AdvancedEEE`, `PowerSavingMode`, `EnableGreenEthernet`, `GigaLite` on active physical Ethernet.
10. `audio_pure_stereo` — `DisableSysFx=1` on default audio render endpoint (auto-excluded if G HUB, Sonar, Synapse, Nahimic, Dolby Access, Equalizer APO, Realtek/DTS, Waves MaxxAudio, or FXSound is detected).

### Optional / Expert (8 Modules — 4×2, Never Auto-Applied)
11. `win_telemetry_edge_guard` — SKU-aware `AllowTelemetry` (`Home/Pro=1`, `Enterprise/Edu=0`), `DODownloadMode=0`, Edge `StartupBoostEnabled=0` & `BackgroundModeEnabled=0`.
12. `global_timer_res` — `GlobalTimerResolutionRequests = 1` (restart required; laptop idle power note).
13. `nvidia_fvsvc_dgpu_sleep` — Disables & stops `FvSvc` on NVIDIA hybrid laptops (never force-kills running `NVIDIA Overlay`; preserves Instant Replay).
14. `net_rsc_flowcontrol` — Disables `*RscIPv4`/`*RscIPv6` on active Wi-Fi/Ethernet.
15. `win11_ai_widgets_brake` — Official `HKLM` policies `DisableClickToDo=1`, `DisableAIDataAnalysis=1`, primary Widgets policy `HKLM\SOFTWARE\Policies\Microsoft\Dsh\AllowNewsAndInterests=0`, best-effort `HKCU\...\TaskbarDa=0` (safely skipped without drift on ACL/UCPD or cross-account elevation), and `WSAIFabricSvc=Manual` (preserves `Disabled`).
16. `dwm_mpo_toggle` — `OverlayTestMode = 5` (MPO toggle for mixed-Hz setups).
17. `desktop_core_parking_off` — AC `CPMINCORES=100%`, `CPMINCORES1=100%`, `PCIe ASPM=0` (laptop heat/fan warning).
18. `os_services_faststartup` — `HiberbootEnabled=0`, `NtfsDisableLastAccessUpdate`, `DiagTrack`/`WerSvc`/`InventorySvc`, and `SysMain` only when `IOCTL_STORAGE_QUERY_PROPERTY` confirms an SSD.

### Maintenance (2 Modules — Never Auto-Applied)
19. `broken_tweak_repair` — Repairs `IoPageLockLimit=1`, `<100` mouse/keyboard queue sizes, and stale `GameDVR_DXGIHonorFSEWindowsCompatible=1` with backups.
20. `safe_temp_cleanup` — Cleans `%LOCALAPPDATA%\Temp` and `%LOCALAPPDATA%\CrashDumps` while strictly excluding `NVIDIA\DXCache`, `AMD\DxCache`, `D3DSCache`, and locked files.

---

## Portable Profiles (`.truetick.json`) & CLI

Export and import privacy-clean `.truetick.json` profiles (module IDs + optional app names only, zero user paths) from the GUI or run headless via CLI:

```powershell
# Export a full Markdown diagnostic report without opening the GUI
.\TrueTick.exe --export-report C:\Temp\system_report.md

# Validate and apply a portable .truetick.json profile with full backups
.\TrueTick.exe --apply-profile .\my_gaming.truetick.json
```

---

## Build & Self-Test

Requirements: Windows 11 (`x64`) and the `.NET 10 SDK`.

```powershell
# Build solution (0 errors, 0 warnings) and run all 70 deterministic tests
dotnet build src/TrueTick/TrueTick.csproj -c Release /warnaserror
dotnet run --project tests/TrueTick.Tests/TrueTick.Tests.csproj -c Release

# Publish a self-contained single-file binary (compressed profile)
dotnet publish src/TrueTick/TrueTick.csproj -p:PublishProfile=PortableWinX64 -o dist/TrueTick_v1.2.1_Portable
```

---

## Download & Checksum

Grab `TrueTick.exe` and its matching `TrueTick.exe.sha256` checksum asset from the [GitHub Releases](https://github.com/karamaniarda/TrueTick/releases/latest) page. Since the open-source binary isn't signed with a commercial certificate, Windows SmartScreen may show a warning on first run; verify the file hash against the release's `TrueTick.exe.sha256` before launching or build from source above:

```powershell
Get-FileHash .\TrueTick.exe -Algorithm SHA256
```

---

## License

[GNU General Public License v3.0 (GPLv3)](LICENSE)
