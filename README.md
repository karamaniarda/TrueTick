# TrueTick

[![CI & Release](https://github.com/karamaniarda/TrueTick/actions/workflows/ci-release.yml/badge.svg)](https://github.com/karamaniarda/TrueTick/actions/workflows/ci-release.yml)
[![Latest Release](https://img.shields.io/github/v/release/karamaniarda/TrueTick)](https://github.com/karamaniarda/TrueTick/releases/latest)
![.NET 10 / Windows 11](https://img.shields.io/badge/.NET_10-Windows_11_x64-512BD4)
[![GPLv3 License](https://img.shields.io/badge/License-GPLv3-10E593.svg)](LICENSE)

[English](README.md) · [Türkçe](README.tr.md)

TrueTick is a native Windows 11 (`x64`) desktop and CLI tool that inspects your hardware read-only via Win32 APIs and applies reversible, tiered system tweaks tailored to your machine—with zero background services, zero internet traffic (only an optional user-triggered local router ICMP ping in Game Lab), and zero third-party NuGet packages (`.NET 10` + `WPF`).

It is not a magic FPS booster. If a setting does not fit your hardware or is already healthy, TrueTick tells you it is not needed and leaves it alone. Every module shows its plain summary, honest tradeoff, and exact `Current → Target` Registry, Service, or PowerCfg path before anything changes.

**[Download TrueTick.exe (`v1.2.4`)](https://github.com/karamaniarda/TrueTick/releases/download/v1.2.4/TrueTick.exe)** · [Release Notes & SHA-256](https://github.com/karamaniarda/TrueTick/releases/tag/v1.2.4) · [Full Changelog (`v1.2.4`)](CHANGELOG.md)

![TrueTick Module Detail — plain summary, honest tradeoff, and exact Current to Target path before applying](docs/screenshots/detail.png)

---

## Screenshots

![TrueTick Overview — hardware summary and reflexive advisor](docs/screenshots/overview.png)

![TrueTick Optimizations — tiered modules and hardware-filtered Not needed section](docs/screenshots/optimizations.png)

---

## Why Administrator?

* **Read-only by default:** TrueTick opens as a standard user without forcing a UAC prompt (selecting Turkish on Turkish Windows UI locales and English on all other locales on first launch, with instant in-app TR ↔ EN switching). Hardware inspection, Game Ready checks, PCIe MSI Mode diagnostics, and anonymous report exports work without elevation.
* **Elevation only when writing:** Administrator rights are requested via a themed UAC restart confirmation dialog only when you explicitly apply a system-level setting, adjust a Windows service or startup entry, run `DISM`/`SFC`, or restore a machine-level backup (`HKLM`, Service Control Manager, `powrprof.dll`).
* **Cross-account safety lock:** If you elevate with a different administrator account than the signed-in user, TrueTick automatically locks all per-user (`HKCU` and user-profile) mutations and restores so it never writes to the wrong profile.
* **Least-privilege audio writes:** Audio endpoint tweaks (`DisableSysFx`) use `SeBackupPrivilege` / `SeRestorePrivilege` without modifying `TrustedInstaller` ACL ownership.

---

## What TrueTick Does Not Do

* **No background service or startup agent:** Open, apply, close. Leaves no daemon, Windows service, scheduled task, or "Run at boot" entry behind. Drift checks run on-demand only when you launch the app.
* **No internet traffic or telemetry:** Nothing leaves your local network; the only network action is the optional, user-triggered local gateway (router) ICMP ping in Game Lab. Exported Markdown/text reports (`TT_YYMMDD_HHmm_LXXXX.md` on laptops, `DXXXX` on desktops, or `.txt`) stay local, use a one-way SHA-256 anonymous hardware code, and strip `%USERPROFILE%`, usernames (preserving OEM brand paths), 8.3 short paths, SIDs (`<SID>` including AzureAD `S-1-12-1-*`), machine names, and gateway/other IPv4/IPv6 addresses (`<GATEWAY>` / `<IP>`).
* **No anti-cheat or process contact:** Never calls `OpenProcess`, loads kernel drivers, injects DLLs, kills third-party processes (`Process.Kill`), or weakens `HVCI`/`VBS`.
* **No game-file or cache damage:** Never edits game `.ini`/`.cfg` files, deletes GPU shader caches (`DXCache`/`D3DSCache`), or writes `MSISupported=1` to PCI audio controllers.
* **No weakening stricter user choices:** Existing stricter settings (such as `AllowTelemetry = 0` or a service already set to `Disabled`) are never loosened.

---

## Reversibility

Every reversible system write creates an atomic JSON backup in `%LOCALAPPDATA%\TrueTick\Backups\` before mutating, covering all Registry value types (`DWord`, `QWord`, `String`, `ExpandString`, `MultiString`, `Binary`) plus `PowerCfg`, `ServiceStartType`, `ScheduledTask`, `JsonFile`, and `DisplayMode` (`DisplayModeEntries`) entries. Single-module reverts merge active backups oldest-to-newest per key to restore the true original state, and `RestoreAll` preserves your active power plan and archives restored records cleanly. *(Exception: the opt-in `safe_temp_cleanup` maintenance tool permanently deletes unlocked files under `%LOCALAPPDATA%\Temp` and `CrashDumps` without creating a backup. Note: optional modules using official `HKLM` policies — `win_telemetry_edge_guard` and `win11_ai_widgets_brake` — may cause Windows Settings or Edge to display a "Managed by your organization" banner while active; reverting removes those policies and clears the banner.)*

---

## Tiered Optimization Engine (20 Modules)

TrueTick organizes 20 hardware-aware modules across three tiers alongside on-demand Game Lab diagnostics and Maintenance tools:

* **Recommended (10 modules):** Only modules with `AutoRecommended == true` for your detected hardware enter **"Apply Recommended"**. Inapplicable modules stay collapsed under *"Not needed for your system"*.
* **Optional / Expert (8 modules):** Never auto-applied. Each requires explicit opt-in and documents its tradeoff (for example, idle power draw on laptops or mixed-Hz MPO behavior).
* **Maintenance (2 modules):** Never auto-applied. Includes broken-tweak repair and shader-cache-safe temp cleanup.

<details>
<summary>Full 20-module & hardware inspection rule breakdown</summary>

### Hardware Inspection Rules (Win32 P/Invoke)
Reads system state directly via `powrprof.dll`, `gdi32.dll` (`D3DKMTQueryAdapterInfo`), `cfgmgr32.dll`, `IOCTL_STORAGE_QUERY_PROPERTY`, `QueryDisplayConfig`, `GetSystemCpuSetInformation`, and SMBIOS Type 3 / Type 17:

* Hybrid CPU topology (`P/E` and 3+ tier layouts) and Windows 11 `ActiveOverlayAcPowerScheme` efficiency-lock / Best Performance (`ded574b5`) detection
* Memory usage, installed capacity, populated slots, and `MT/s` speed (flags Single-Channel RAM excluding LPDDR/soldered modules, base JEDEC DDR4 `<= 2400 MT/s`, desktop DDR5 `4800 MT/s` EXPO/XMP info, `>= 75%` idle usage, and `16 GB` APU/UMA pressure)
* Physical GPUs, driver versions/dates, VRAM capacity (`>= 6 GB` HAGS gate), live WDDM 2.7 HAGS state (`HwSchSupported`/`HwSchEnabled`), AMD `8050S`/`8060S`/`R7` APU iGPU recognition, `cfgmgr32.dll` PCIe link width drop (desktop `< MaxLinkWidth`; laptops ignore normal `x8` and flag `<= x4`), and ReBAR BAR-size readout
* Direct `\\.\C:` `IOCTL_STORAGE_QUERY_PROPERTY` NVMe/SSD verification, TRIM (`DisableDeleteNotification`), and forced HPET (`useplatformclock`) checks
* SMBIOS Type 3 chassis classification (prevents USB UPS desktops from being misclassified as laptops), power source (`AC`/Battery & Energy Saver) awareness (`Battery 60 Hz` as info vs `AC 60 Hz` as warning), `eDP`/`LVDS` internal panel labeling, MPO-aware Mixed-Hz multi-monitor info, `Uptime > 5 days` Fast Startup warning, and Default-Gateway physical network selection filtering out VPN/virtual adapters (`WireGuard`, `TAP`, `Radmin`, `Tailscale`, `ZeroTier`, `VMware`, `VirtualBox`, `Npcap`, `vEthernet`)

### Recommended (10 Modules — 5×2)
1. `win_game_prio_net` — `Win32PrioritySeparation=38`, `SystemResponsiveness=10`, preserves Windows default `NetworkThrottlingIndex=10`, and sets MMCSS `Tasks\Games` (`GPU Priority=8`, `Priority=6`, `Scheduling/SFIO=High`).
2. `mouse_raw_precision` — Disables Enhance Pointer Precision (`0/0/0`) and applies live via `SystemParametersInfoW(SPI_SETMOUSE)` (including on backup restore); notes that modern games mostly use Raw Input (`WM_INPUT`).
3. `nvme_apst_latency` — Sets AC NVMe Idle/Primary/Secondary latency tolerance to `0 ms` via `powrprof.dll`.
4. `usb_power_guard` — Disables AC USB Selective Suspend and USB 3 Link Power Management (`d4e98f31-...`).
5. `hybrid_cpu_epp` — Hybrid CPUs: `PERFEPP=60%`, `PERFEPP1=20%`, Class 1 P-Core only `LATENCYHINTEPP1=0%` & `LATENCYHINTPERF1=100%` + best-effort AC-only `powrprof.dll!PowerSetActiveOverlayScheme` Balanced alignment without direct `PowerSchemes` registry writes or false drift on locked/battery systems (manual on 3+ tier CPUs).
6. `gpu_presentation_hygiene` — Verifies live WDDM 2.7 HAGS status (no false positive when already active by default), sets `HwSchMode=2` when needed (required for NVIDIA DLSS Frame Generation; auto-recommended only on dGPU `>= 6 GB VRAM`, left manual if user explicitly disabled `HwSchMode=1`, reboot required), keeps global FSO enabled (`GameDVR_FSEBehaviorMode=0` and `GameDVR_HonorUserFSEBehaviorMode=0`), and disables AMD `EnableUlps=0` (real AMD dGPU or laptop AMD GPU only); leaves NVIDIA ShadowPlay / Instant Replay (`DwmDvrEnabledV1`) untouched.
7. `game_mode_dvr` — `AutoGameModeEnabled=1`, `AppCaptureEnabled=0`, `GameDVR_Enabled=0` (HKCU only; auto-excluded on Dual-CCD Ryzen `7900X3D`/`7950X3D`/`9900X3D`/`9950X3D`).
8. `hybrid_gpu_routing` — Token-preserving `GpuPreference=1;` (preserves `AutoHDREnable`/`SwapEffectUpgradeEnable`), Self-Healing cleanup of dead `Discord\app-*` & `Opera GX\*` paths, and Spotify `prefs` hardware acceleration repair when Spotify is closed (left manual on desktops and laptops whose primary display is wired directly to the dGPU).
9. `ethernet_eee_guard` — Disables `*EEE`, `AdvancedEEE`, `PowerSavingMode`, `EnableGreenEthernet`, `GigaLite`, `EEELinkAdvertisement`, `ULPMode`, and `ReduceSpeedOnPowerDown` on active physical Ethernet.
10. `audio_pure_stereo` — `DisableSysFx=1` on default audio render endpoint (auto-excluded if third-party audio/EQ software or laptop internal speakers are detected; requires restart or Windows Audio service refresh).

### Optional / Expert (8 Modules — 4×2, Never Auto-Applied)
11. `win_telemetry_edge_guard` — SKU-aware `AllowTelemetry` (`Home/Pro=1`, `Enterprise/Edu=0`), `DODownloadMode=0`, Edge `StartupBoostEnabled=0` & `BackgroundModeEnabled=0`. Official `HKLM` policies may show a "Managed by your organization" banner in Windows Settings or Edge until reverted.
12. `global_timer_res` — `GlobalTimerResolutionRequests = 1` on Windows 11 (marked `Not Needed` on Windows 10; restart required; laptop idle power note).
13. `nvidia_fvsvc_dgpu_sleep` — Disables & stops `FvSvc` on NVIDIA hybrid laptops (never force-kills running `NVIDIA Overlay`; preserves Instant Replay).
14. `net_rsc_flowcontrol` — Disables `*RscIPv4`/`*RscIPv6` on active Wi-Fi/Ethernet.
15. `win11_ai_widgets_brake` — Official `HKLM` policies `DisableClickToDo=1`, `DisableAIDataAnalysis=1`, primary Widgets policy `HKLM\SOFTWARE\Policies\Microsoft\Dsh\AllowNewsAndInterests=0`, best-effort `HKCU\...\TaskbarDa=0` (safely skipped without drift on ACL/UCPD or cross-account elevation), and `WSAIFabricSvc=Manual` (preserves `Disabled`). May show a "Managed by your organization" banner in Windows Settings until reverted.
16. `dwm_mpo_toggle` — `OverlayTestMode = 5` (MPO toggle for mixed-Hz setups).
17. `desktop_core_parking_off` — AC `CPMINCORES=100%`, `CPMINCORES1=100%`, `PCIe ASPM=0` (laptop heat/fan warning; automatically marked `Not Needed` on Dual-CCD Ryzen `7900X3D`/`7950X3D`/`9900X3D`/`9950X3D` CPUs to protect 3D V-Cache core parking).
18. `os_services_faststartup` — `HiberbootEnabled=0`, `NtfsDisableLastAccessUpdate`, `DiagTrack`/`WerSvc`/`InventorySvc`, and `SysMain` only when `IOCTL_STORAGE_QUERY_PROPERTY` confirms an SSD.

### Maintenance (2 Modules — Never Auto-Applied)
19. `broken_tweak_repair` — Cleans obsolete `IoPageLockLimit=1`, repairs `<100` mouse/keyboard queue sizes, restores `NetworkThrottlingIndex=0xFFFFFFFF` to Windows default `10`, and repairs stale `GameDVR_DXGIHonorFSEWindowsCompatible=1` with backups.
20. `safe_temp_cleanup` — Permanently deletes unlocked files in `%LOCALAPPDATA%\Temp` and `%LOCALAPPDATA%\CrashDumps` (non-reversible maintenance tool) using root-pruned directory traversal (bounded `1200 ms` / `25,000`-file inspection budget + verification cache, uncapped cleanup) while strictly excluding `NVIDIA\DXCache`, `AMD\DxCache`, `D3DSCache`, active NVIDIA capture/Highlights temp folders, reparse points (symlinks/junctions), and locked files.

</details>

---

## Portable Profiles (`.truetick.json`) & CLI

Export and import privacy-clean `.truetick.json` profiles (module IDs and optional app names only, zero user paths) from the GUI or run headless via CLI:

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
# Build solution (0 errors, 0 warnings) and run all 104 deterministic tests
dotnet build src/TrueTick/TrueTick.csproj -c Release /warnaserror
dotnet run --project tests/TrueTick.Tests/TrueTick.Tests.csproj -c Release

# Publish a self-contained single-file binary (compressed profile)
dotnet publish src/TrueTick/TrueTick.csproj -p:PublishProfile=PortableWinX64 -o dist/TrueTick_v1.2.4_Portable
```

---

## Download & Checksum

Grab `TrueTick.exe` and its matching `TrueTick.exe.sha256` checksum asset from the [GitHub Releases](https://github.com/karamaniarda/TrueTick/releases/latest) page. Because this open-source binary is not signed with a commercial Authenticode certificate, Windows SmartScreen may warn on first launch. Verify the file hash and GitHub Build Provenance attestation before running—or build directly from source above:

```powershell
# Verify SHA-256 hash against TrueTick.exe.sha256
Get-FileHash .\TrueTick.exe -Algorithm SHA256

# Verify CI build provenance attestation via GitHub CLI
gh attestation verify TrueTick.exe -R karamaniarda/TrueTick
```

---

## License

[GNU General Public License v3.0 (GPLv3)](LICENSE)
