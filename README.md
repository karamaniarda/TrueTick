# TrueTick

[English](README.md) · [Türkçe](README.tr.md)

TrueTick is a lightweight Windows 11 (`x64`) desktop and CLI tool that inspects your hardware topology read-only via native Win32 APIs and applies reversible, tiered low-latency system tweaks—with zero background services and zero third-party dependencies.

Built on `.NET 10` and `WPF` with **zero external NuGet packages**.

**[Download TrueTick.exe (`v1.1.1`, 62.01 MB)](https://github.com/karamaniarda/TrueTick/releases/download/v1.1.1/TrueTick.exe)** · [Release Notes & SHA-256](https://github.com/karamaniarda/TrueTick/releases/tag/v1.1.1)

---

## What's New in v1.1.1

* **Field-safety fixes:** NVIDIA Instant Replay is no longer disrupted (`DwmDvrEnabledV1` untouched); desktop AMD iGPU `EnableUlps` guard; desktop PCs no longer auto-recommend background-app GPU routing.
* **Never loosens strict settings:** `AllowTelemetry = 0` stays `0`, and services already `Disabled (4)` are never relaxed to `Manual (3)`.
* **Hardware support:** Intel NIC EEE keys, BitLocker status codes 5–8, Logitech G HUB detection, homogeneous-CPU core-parking handling.
* **Single-instance lock** (`Mutex`) and safer temp cleanup (skips `.NET` extraction folders and the running app directory).
* **Simpler UI:** sharper logo, plain-language cards, `Pakette` / `Manuel` distinction, 3-section `ⓘ` details, "Safe Baseline" progress bar, clickable bottleneck cards and a post-action summary bar.
* **29/29** deterministic tests pass.

---

## Design Principles

* **Open, apply, close:** Leaves no background process, daemon, Windows service, scheduled task, or startup entry behind. Drift detection runs on-demand when you open the app.
* **No hooks or anti-cheat conflicts:** Never calls `OpenProcess`, loads kernel drivers, alters `HVCI/VBS`, edits game `.ini`/`.cfg` files, deletes shader caches (`DXCache`/`D3DSCache`), or writes `MSISupported=1` to PCI audio controllers. Audio settings (`DisableSysFx`) use `SeBackupPrivilege` / `SeRestorePrivilege` without altering `TrustedInstaller` ACLs.
* **Atomic, multi-type reversibility:** Captures all Registry value kinds (`DWord`, `QWord`, `String`, `ExpandString`, `MultiString`, `Binary`) plus `PowerCfg`, `ServiceStartType`, `ScheduledTask`, and `JsonFile` entries into `%LOCALAPPDATA%\TrueTick\Backups\`. Backups are committed atomically only after a verified mutation, and `RestoreAll` preserves your currently active power plan.
* **No telemetry:** Nothing leaves your machine. Exported Markdown reports (`TrueTick_Teshis_<Tag>_yyyyMMdd_HHmm.md`) strip `%USERPROFILE%`, path-bounded usernames, and machine names without corrupting technical words like `Pro` or `AMD`.

---

## Hardware Inspection & Smart Bottleneck Finder

TrueTick reads system state directly via Win32 P/Invoke (`powrprof.dll`, `cfgmgr32.dll`, `IOCTL_STORAGE_QUERY_PROPERTY`, `QueryDisplayConfig`, `GetSystemCpuSetInformation`, SMBIOS Type 17):

* Hybrid CPU topology (`P/E` and 3+ tier layouts) and Windows 11 `ActiveOverlayAcPowerScheme` efficiency-lock detection
* Memory usage, installed capacity, populated slots, and `MT/s` speed (flags Single-Channel RAM, `>= 75%` idle usage, and `16 GB` APU/UMA pressure)
* Physical GPUs, driver versions/dates, VRAM capacity (`>= 6 GB` HAGS gate), AMD `8050S`/`8060S`/`R7` APU iGPU recognition, and `cfgmgr32.dll` PCIe link width drop (desktop `< MaxLinkWidth`; laptops ignore normal `x8` and flag `<= x4`)
* Direct `\\.\C:` `IOCTL_STORAGE_QUERY_PROPERTY` NVMe/SSD verification, TRIM (`DisableDeleteNotification`), and forced HPET (`useplatformclock`) checks
* Power source (`AC`/Battery & Energy Saver) awareness (`Battery 60 Hz` as info vs `AC 60 Hz` as warning), `eDP`/`LVDS` internal panel labeling, MPO-aware Mixed-Hz multi-monitor info, `Uptime > 5 days` Fast Startup warning, and Default-Gateway physical network selection filtering out VPN/virtual adapters (`WireGuard`, `TAP`, `Radmin`, `Tailscale`, `ZeroTier`, `VMware`, `VirtualBox`, `Npcap`, `vEthernet`)
* Fixed-size (`1020×640`) obsidian dark UI (`WindowChrome`, top tabs, zero-scroll 2-column symmetric cards, and non-shifting `ⓘ` detail/log/proof overlays)

---

## Tiered Optimization Engine (20 Modules)

**"Apply Recommended"** executes **only** `Recommended` modules where `AutoRecommended == true`. `Optional` and `Maintenance` modules never enter the automated bundle.

### Recommended (10 Modules — 5×2)
1. `win_game_prio_net` — `Win32PrioritySeparation=38`, `SystemResponsiveness=10`, `NetworkThrottlingIndex=10`, and full MMCSS `Tasks\Games` (`GPU Priority=8`, `Priority=6`, `Scheduling/SFIO=High`, `Latency Sensitive="True"`).
2. `mouse_raw_precision` — Disables Enhance Pointer Precision (`0/0/0`) and applies live via `SystemParametersInfoW(SPI_SETMOUSE)`.
3. `nvme_apst_latency` — Sets AC NVMe Idle/Primary/Secondary latency tolerance to `0 ms` via `powrprof.dll`.
4. `usb_power_guard` — Disables AC USB Selective Suspend and USB 3 Link Power Management (`d4e98f31-...`).
5. `hybrid_cpu_epp` — Hybrid CPUs: `PERFEPP=60%`, `PERFEPP1=20%`, Class 1 P-Core only `LATENCYHINTEPP1=0%` & `LATENCYHINTPERF1=100%` + `ActiveOverlayAcPowerScheme` Balanced alignment (manual on 3+ tier CPUs).
6. `gpu_presentation_hygiene` — `HwSchMode=2` (HAGS — auto-recommended only on dGPU `>= 6 GB VRAM`), global FSO=0, NVIDIA `DwmDvrEnabledV1=0` (Instant Replay preserved), AMD iGPU `EnableUlps=0`.
7. `game_mode_dvr` — `AutoGameModeEnabled=1`, `AppCaptureEnabled=0`, `GameDVR_Enabled=0` (HKCU only; auto-excluded on Dual-CCD Ryzen `7900X3D`/`7950X3D`/`9900X3D`/`9950X3D`).
8. `hybrid_gpu_routing` — Token-preserving `GpuPreference=1;` (preserves `AutoHDREnable`/`SwapEffectUpgradeEnable`), Self-Healing cleanup of dead `Discord\app-*` & `Opera GX\*` paths, and Spotify `prefs` hardware acceleration repair when Spotify is closed.
9. `ethernet_eee_guard` — Disables `*EEE`, `AdvancedEEE`, `PowerSavingMode`, `EnableGreenEthernet`, `GigaLite` on active physical Ethernet.
10. `audio_pure_stereo` — `DisableSysFx=1` on default audio render endpoint (auto-excluded if G HUB, Sonar, Synapse, Nahimic, Dolby Access, Equalizer APO, Realtek/DTS, Waves MaxxAudio, or FXSound is detected).

### Optional / Expert (8 Modules — 4×2, Never Auto-Applied)
11. `win_telemetry_edge_guard` — SKU-aware `AllowTelemetry` (`Home/Pro=1`, `Enterprise/Edu=0`), `DODownloadMode=0`, Edge `StartupBoostEnabled=0` & `BackgroundModeEnabled=0`.
12. `global_timer_res` — `GlobalTimerResolutionRequests = 1` (restart required; laptop idle power note).
13. `nvidia_fvsvc_dgpu_sleep` — Disables & stops `FvSvc` on NVIDIA hybrid laptops (never force-kills running `NVIDIA Overlay`; preserves Instant Replay).
14. `net_rsc_flowcontrol` — Disables `*RscIPv4`/`*RscIPv6` on active Wi-Fi/Ethernet.
15. `win11_ai_widgets_brake` — Official policies `DisableClickToDo=1`, `DisableAIDataAnalysis=1`, `TaskbarDa=0`, `WSAIFabricSvc=Manual`.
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
# Build solution (0 errors, 0 warnings) and run all 29 deterministic tests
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
  -o dist/TrueTick_v1.1.1_Portable
```

---

## Download & Checksum (`v1.1.1`)

Grab `TrueTick.exe` from the [Releases](https://github.com/karamaniarda/TrueTick/releases/tag/v1.1.1) page. Since the open-source binary isn't signed with a commercial certificate, Windows SmartScreen may show a warning on first run; verify the file hash before launching or build from source above.

* **File:** `TrueTick.exe` (`win-x64`, self-contained, `62.01 MB`)
* **SHA-256:** `7E7F9EFC096AB165625E112D9099E538892EB9848D77F888CE029E154AF7BDC2`

---

## License

[MIT](LICENSE)
