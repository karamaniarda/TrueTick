# Changelog

[English](CHANGELOG.md) · [Türkçe](CHANGELOG.tr.md)

All notable changes to this project will be documented in this file.
The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project adheres to [Semantic Versioning](https://semver.org/).

## [1.3.0] - 2026-12-23

### Added
* **Neutral Graphite Shell, Fixed `1160×720` (`CanMinimize`), `PerMonitorV2` DPI & Dynamic `60–240 Hz` Motion:** Added `app.manifest` (`PerMonitorV2`, `asInvoker`), `ApplyFixedWindowBounds()` small-screen/high-DPI fit guard, `OnDpiChanged` text formatting (`Display`/`Ideal`), pure XAML vector logo + 9-layer crisp `truetick.ico` (`16..256 px`), `180 px` Left Rail (`42 px` rows, `17 px` LED icons, one-click `Backup Folder` shortcut, `v1.3 · Portable` footer) with T-junction tab sync lines and a 2-piece `24 ms` directional liquid droplet (`Özet` `#34D399` | `Optimizasyon` `#8F85F8` | `Tanılama` `#F2C94C` | `Bakım` `#DF6482` | `Yedekler` `#5DA9F6`), borderless `36 px` right caption band (`Min/Close`), native `Segoe UI Variable Display` / `Text` + `Cascadia Mono` typography, frozen Direct3D `LinearGradientBrush` surfaces (`0 DrawingBrush`, `0 BlurEffect`, `0 BitmapCache`, `0%` idle GPU), dynamic Win32 monitor refresh rate sync (`60–240 Hz`), zero offscreen `Opacity` panel transitions, and a `900 ms` (`260/360/280 ms`) parallel vector logo intro (`0 ms` artificial scan delay).
* **`Overview` `2+1` Locked Grid & Unified Scan Checkmark Feedback:** Balanced `Hardware` + `Core Tweaks` + `Priority Actions` over a full-width `4×1 System Status` strip (`ReBAR`, `HVCI`, `TRIM`, `HPET` -> Diagnostics), with unified drawn-checkmark feedback (`ScanButtonFeedbackController`) across all 6 scan/refresh buttons.
* **Shared Dry-Run Diff Preview Modal:** `Apply Recommended`, `Repair Changed Settings`, and `Import Profile` all preview exact `Current -> Target` diffs and breakdown chips (`To Apply / Already Active / Not needed on this PC`) before mutating the system.
* **Two New Non-Admin Optional Modules (20 → 22):**
  * `audio_comms_ducking`: Disables Windows call audio attenuation (`HKCU UserDuckingPreference = 3`).
  * `accessibility_hotkeys_off`: Disables Sticky, Toggle, and Filter Keys hotkey triggers (`Bit 2`) with live `SystemParametersInfoW` sync and a strict `Bit 0` accessibility safety shield.
* **Dedicated Read-Only `Diagnostics` Tab (Zero Startup Cost, Zero Network):**
  * 6-metric hardware/audio/HDR strip (`ReBAR`, `HPET`, `SSD TRIM`, Audio Format, `DISPLAYCONFIG` HDR/Bit, `HVCI & BitLocker`) with classic emerald (`#34D399`) healthy values and neutral silver (`#D6D9E0`) category/role labels.
  * 5s high-resolution Waitable Timer Jitter (`CreateWaitableTimerExW`, `p50/p95/p99/max`, expanded `120+ px` WPF `Polyline` sparkline) and 5s Raw Input mouse polling (`EnsureCapacity(40_000)`), both with in-session Before/After baseline comparison (`0.05 ms` deadband).
  * Native `wevtapi.dll` on-demand 30-day Windows System Event Log scanner (`WHEA-Logger`, GPU TDR `4101`/`nvlddmkm`/`amdkmdag`, `Kernel-Power 41`, `BugCheck 1001`, optional Admin `Minidump`) + offline active GPU/Network/Audio driver age & conflicting suite summary.
  * Read-only PCIe MSI Mode table moved from Maintenance into Diagnostics.
* **Per-Game DirectX 3-Flag Manager & Simplified `.exe` Flow:** Moved into `Optimizations -> Per-Game DirectX` with token-preserving `GpuPreference`, `SwapEffectUpgradeEnable`, and `AutoHDREnable` controls and single-dialog confirmation (removed intrusive yellow `.exe` banner).
* **5-Category On-Demand Safe Temp Cleanup & `CBS.log` Summary:** Upgraded `safe_temp_cleanup` to 5 transparent on-demand categories (0 ms startup impact; strict `IsValidUserTempRoot` + `ReparsePoint` protection; User Temp, CrashDumps, User+ProgramData WER, Admin System Temp, and default-unchecked Admin Kernel Crash Dumps with BSOD evidence warning) and added 3-step visual stepper + read-only `CBS.log` file summary to System Health.
* **Per-Module Revert Inside Bundle Backups & `GridSplitter`:** `BackupDiffRow.SourceModuleId` groups bundle previews in `BackupsView` with one-click `Revert This Module`.
* **CI Live Isolated `HKCU` Test & 121-Test Suite:** Added `--ci-live-hkcu` isolated `HKCU\Software\TrueTick_CI_Test_<guid>` write/verify/backup/restore/cleanup job in `ci-release.yml` and expanded deterministic tests to `121/121 PASS`.

### Changed
* **100% Zero Network Calls & Removed Legacy Showcase:** Deleted `GameReadinessService`, `OverlayDetector`, `GameView`, `truetick-logo.png`, Gateway ICMP Ping, and the live timer resolution button.
* **Natural Bilingual TR/EN Vocabulary & Tone:** Unified all titles, 4-state badges (`Active`/`Available`/`Not Needed`/`Manual` + `Changed`), 2-sentence `ⓘ` impact notes with one-click Diff Copy, and report privacy summaries; moved `CopyReport` / `ExportReport` to `Task.Run` and virtualized heavy lists (`VirtualizingStackPanel` Recycling).
* **Profile Export Precision:** `ExportProfile` now exports only genuinely `Active` non-maintenance modules.

### Fixed
* **Field Report Fixes (`L83DC`, `LF435`, `yetkisizadmin`, `DE527`):** OEM vendor privacy allowlist (`L83DC`), OEM suite partial EPP drift calming (`L83DC`), single-iGPU / `< 6 GB` dGPU HAGS skip returning `Not Needed` (`L83DC`), consistent standard-user UAC prompts (`L83DC`), `StartupApproved\StartupFolder` count parity (`LF435`), `nvidia_fvsvc_dgpu_sleep` idle wording and `desktop_core_parking_off` ASPM summary (`LF435`), `win11_ai_widgets_brake` partial ACL calming (`LF435`), USB UPS `BATTERY_IS_SHORT_TERM` IOCTL + laptop battery health readout (`yetkisizadmin`), softened DDR5 `5200/5600` JEDEC info (`yetkisizadmin`), and 100 Mbps Ethernet bottleneck detection (`DE527`).

## [1.2.4] - 2026-12-15

### Fixed
* **`HybridCpuEppModule` `PowerSchemes` ACL Failure & Battery Overlay Safety (`P0-1`):** Removed direct `HKLM\...\Power\User\PowerSchemes` registry writes and `RegistryEntries` backups (which fail with `Access Denied` even for Administrators due to `SYSTEM`-owned `ReadKey` ACLs). Added native `powrprof.dll!PowerSetActiveOverlayScheme` alignment called best-effort strictly on AC power (`!IsOnBattery`) so battery DC overlays are never modified, and bound `optimal` evaluation to the four `powrprof` AC parameters so locked overlays surface an honest `ConflictWarning` instead of an infinite `Improvable` / `[DRIFT]` loop.
* **Bundle Fault Isolation & Partial-Mutation Backup Integrity (`P0-2`, `P1-2`):** Isolated every module call inside `ApplyRecommended`, `RepairDriftedModules`, `ApplyProfile`, `Apply`, and `Revert` with per-module `try/catch` blocks and `finally`-guaranteed `SaveBackup`, ensuring an exception in one module never aborts subsequent modules or drops backups for earlier mutations. Multi-key modules stage backups immediately per mutated entry and preserve partial standalone/bundle backups on mid-way errors, with full `try/catch` protection across fallback `Revert` paths.
* **False Admin UAC Loop & Per-Entry Restore Isolation (`P0-3`):** Added `ModuleHelpers.FromUnauthorizedAccess(isAdmin, ex)` (`RequiresElevation: !isAdmin`) across all modules, `StartupAuditorService`, and `BackupManager` so ACL/UCPD/GPO blocks inside an already-elevated Administrator session report an honest policy/ACL error instead of opening a false *"Restart as Administrator"* UAC prompt. `BackupManager.RestoreBackupCore` now isolates each registry and JSON file entry in its own `try/catch` so a single locked entry never aborts remaining `powercfg`, service, or file restores.
* **UI Busy-Lock Synchronization (`P0-4`):** Added `AppSession.IsOperationBusy` (`BusyModuleId != null || IsScanning || IsHealthBusy`), gated all module/rescan/action buttons uniformly, and moved `_session.SetBusy(null)` after post-mutation verification inside `RunExclusiveMutationAsync` (`try/finally` next to `_opLock.Release()`) so action buttons no longer re-enable prematurely while verification holds `_opLock`.

### Changed
* **Fast Directory-Pruned `SafeTempCleanupModule` & Verification Cache (`P0-5`):** Replaced recursive `Directory.EnumerateFiles` with an explicit stack-based `DirectoryInfo.EnumerateFileSystemInfos()` walk that prunes `ReparsePoint` and excluded shader/capture/runtime directories at their root, added a safe `1200 ms` / `25,000`-file inspection budget (`25,000+` display while `Apply` cleans uncapped), and added an in-memory verification cache invalidated only on startup, manual `Scan System`, and `safe_temp_cleanup.Apply` (eliminating 17–23s post-mutation verification stalls on 100k+ file `Temp` folders).
* **Native Power Error Short-Circuit & Fast Startup Toggle Refresh (`P1-1`, `P1-3`):** `ModuleHelpers.ReadPowerAc` and `ReadPowerCfgAcIndex` now check `PowerReadACValueIndex` Win32 error codes (`ERROR_FILE_NOT_FOUND = 2`, `ERROR_OBJECT_NOT_FOUND = 4312`) to skip spawning `powercfg.exe` on unsupported GUIDs, and toggling a startup item in `StartupAuditorService` refreshes registry/folder entries while preserving the read-only `ScheduledTasks` snapshot without re-running `schtasks.exe /v`.
* **Test Suite:** Expanded from `99` to `104` isolated deterministic tests (`104/104 PASS`).

## [1.2.3] - 2026-12-15

### Added
* **Live WDDM 2.7 HAGS Detection (`gdi32.dll`):** Queries active adapters via `D3DKMTEnumAdapters2` and `D3DKMTQueryAdapterInfo(KMTQAITYPE_WDDM_2_7_CAPS)` (closing every adapter handle in `finally` with full registry fallback). Eliminates false positives on clean Windows 11 RTX installs (`HwSchMode == null && HwSchEnabled == 1`), and respects explicit user opt-out (`HwSchMode == 1`) by keeping the module manual.
* **SMBIOS Type 3 Chassis Detection:** Parses SMBIOS Type 3 (`Chassis Type`) through the shared `ReadRawSmbiosTable()` reader so desktops attached to a USB UPS are no longer misclassified as laptops (retaining `GetSystemPowerStatus` fallback for unknown chassis codes).
* **Desktop DDR5 4800 MT/s EXPO/XMP `[Info]` Finding:** Flags desktop DDR5 systems running at base 4800 MT/s JEDEC speed (`!IsLaptop && !IsLpddrOrSoldered && SpeedMTs == 4800`) with a lightweight informational BIOS check suggestion (never triggers on laptops).

### Changed
* **OS-Culture First-Run Language:** When `language.json` does not exist yet, TrueTick now defaults to Turkish on Turkish Windows UI locales (`tr`) and English on all other locales, while preserving instant in-app TR ↔ EN switching.
* **Direct UAC Elevation Dialog for Standard Users:** Clicking any admin-requiring action (`Apply`, `Apply Recommended`, `Revert`, `Repair`, `Import Profile`, `Restore Backup`, `Startup`, `System Health`) as a standard user now opens a themed UAC restart confirmation dialog directly instead of logging a false error and running a full hardware rescan.
* **Honest Module Rules & Hardware Guards:**
  * Removed the placebo `Latency Sensitive = "True"` value from `win_game_prio_net`; added `NetworkThrottlingIndex = 0xFFFFFFFF → 10` repair and an honest obsolete-tweak description for `IoPageLockLimit` in `broken_tweak_repair`.
  * `global_timer_res` now reports `Not Needed` on Windows 10 (Windows 10 already applies timer resolution globally) with accurate Windows 11 22H2+ wording.
  * Removed `NVIDIA Overlay.exe` from `hybrid_gpu_routing` and added a manual guard for laptops whose primary display is wired directly to the discrete GPU (MUX dGPU mode or external monitor).
  * `audio_pure_stereo` inspects endpoint `FormFactor` and `EnumeratorName` to keep laptop internal speakers manual (preserving OEM SmartAmp/EQ tuning) and marks the module as requiring a restart or Windows Audio service refresh.
  * `mouse_raw_precision` considers pointer acceleration disabled whenever `MouseSpeed == "0"`, calls `SPI_SETMOUSE` live on `BackupsView` restores, and clearly explains the `WM_INPUT` (Raw Input) scope.
  * Made `AdvisorEngine` single-line caution notes dynamic (`hybrid_cpu_epp` 3-tier / Efficiency Lock / Best Performance `ded574b5` / OEM suite, `hybrid_gpu_routing`, `audio_pure_stereo`, `gpu_presentation_hygiene`) and wrote unique honest personal-impact descriptions for all 10 Recommended modules in `ⓘ` details.
* **English First-Impression Polish:** Fixed `"Read-Only Only"` → `"Read-Only"`, replaced unnatural `"Brake"` module titles with natural English (`Guard` / `Limiter` / `Disabler`), fixed `"Temizle"` / `"Cleanle"` replacement ordering, eliminated duplicate `(On Battery)` tags, standardized `InvariantCulture` decimal dots and trailing `%` formatting (`60%`) in EN mode, added singular/plural formatting, localized the 4 standard Windows power scheme GUIDs (`Balanced`, `High Performance`, `Power Saver`, `Ultimate Performance`), and added live localization for `schtasks` statuses, `StartupAuditorService` critical reasons, and `NativeAudioHelper` Win32 errors.
* **Test Suite:** Expanded from `83` to `99` isolated deterministic tests (`99/99 PASS`).

### Fixed
* **Single-Module Revert Consolidation & Target-Aware Drift:** Single-module `Revert` now merges all active backups oldest-to-newest per key (`BuildConsolidatedOldestForModule`) to restore the true original state; `audio_pure_stereo` and `net_rsc_flowcontrol` no longer report false `[DRIFT]` after switching active audio endpoints or network adapters.
* **Partial-ACL Drift & Service Write Integrity:** `win11_ai_widgets_brake` checks only keys/services actually recorded in active backups to prevent false `[DRIFT]` loops under `ucpd.sys` partial blocks; `os_services_faststartup` verifies `TrySetStartType` return codes and completes fallback reverts for `NtfsDisableLastAccessUpdate`, `WerSvc`, and `InventorySvc`.
* **OEM Username/Hostname Privacy Protection:** Added OEM brand tokens (`Lenovo`, `Asus`, `Dell`, `Acer`, `Razer`, `Omen`, `Legion`, etc.) to `SanitizeReportPrivacy` allowlists so paths like `C:\Program Files\Lenovo\...` are never corrupted; `StartupAuditorService.ClassifyCriticality` normalizes `%USERPROFILE%` to prevent username-triggered false positives.
* **English DISM Output & Report Tag Cleanup:** Added `/English` to `dism.exe` invocations in `SystemHealthService`; eliminated duplicate `Manual [Manual]` and `Not Needed [Manual]` tags in diagnostic reports; corrected `"FSR Frame Generation"` to `"NVIDIA DLSS Frame Generation"` in `gpu_presentation_hygiene`.
* **XAML Wrapping & Overflow Fixes:** Updated `OverviewView` (`LstPriorityActions`), `GameView` (`LstReadinessItems` and `LstInstalledGames` badge clipping), `OptimizationsView` (`BtnToggleNotNeeded` chevron alignment), `MainWindow` (`DetailModal` `DiffRows` and `TxtProofNoChanges`), `MaintenanceView` (`TxtHealthRestorePointNote` / `TxtHealthRepairLockedHint`), and `BackupsView` (`LstBackupDiff` column proportions).

## [1.2.2] - 2026-12-13

### Security
* **DLL Search Path & Full `System32` Paths:** Added assembly-level `[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]` and anchored `schtasks.exe`, `dism.exe`, `sfc.exe`, and `shutdown.exe` invocations to `Environment.SystemDirectory`.
* **`NativeAudioHelper` Hardening:** Revokes `SeBackupPrivilege` / `SeRestorePrivilege` in `finally` blocks after audio writes/deletes and enforces strict `{GUID}` and `MMDevices\Audio\Render\{GUID}` (`Properties`/`FxProperties`) allowlist validation (rejecting path traversal).
* **`safe_temp_cleanup` ReparsePoint & NVIDIA Capture Protection:** Skips `FileAttributes.ReparsePoint` (symlinks/junctions) across root and nested scans and excludes active NVIDIA capture/Highlights temp directories (`Highlights`, `NVIDIA`, `NVIDIA Corporation`, `NvCamera`, `NvContainer`, `NvApp`, `ShadowPlay`).

### Fixed
* **Field Accuracy & Hardware Gates:** Marked `desktop_core_parking_off` as `Not Needed` with apply protection on dual-CCD Ryzen X3D CPUs (shared `HardwareProbe.IsDualCcdRyzenX3D`); marked `win11_ai_widgets_brake` as `Not Needed` on Windows 10 (`Build < 22000`); aligned homogeneous CPU efficiency-lock hints to Windows Power Mode; excluded `LPDDR`/soldered memory (`Row of chips` / `Die`) and `Size=0` placeholders in SMBIOS Type 17 from false single-channel RAM warnings.
* **Privacy Masking & `.txt` Report Export:** Extended `SanitizeReportPrivacy` to mask AzureAD (`S-1-12-1-*`) SIDs (`<SID>`), router gateway IPs (`<GATEWAY>`), and other IPv4/IPv6 addresses (`<IP>`) while preserving timestamps, MACs, driver versions, and OS builds; exporting `.txt` reports strips Markdown syntax cleanly.
* **Performance, DISM/SFC Resilience & Restore Honesty:** Avoids background diff scans when `BackupsView` is hidden, coalesces `_session.Changed` dispatches via `Dispatcher.InvokeAsync`, keeps the `DISM /RestoreHealth` close lock while adding 62% pause and 180s stall notices, logs restore point creation status honestly, clarifies `DISM=0 / SFC=1` and `3010` outcomes, and fails honestly in `BackupManager` when file or service restores error.
* **UX, Logs, EN Leaks & CLI Exit Codes:** Tracks locked temp files per session in `safe_temp_cleanup`, adds timestamps to Game Lab Timer and collapses consecutive identical log lines `(xN)`, adds missing criteria to readiness logs and enabled counts to startup logs, flags disabled ReBAR (`<= 256 MB BAR`) on `>= 6 GB` dGPUs as `[Info]`, and returns exit code `2` on unknown/missing/conflicting CLI arguments.

### Changed
* **Honest Microcopy & Docs Alignment:** Clarified Game Lab scope notes, `ⓘ` details (`Managed by your organization` banner, HAGS low-VRAM warning, `NetworkThrottlingIndex=10`, single-display MPO), and aligned `README.md`, `README.tr.md`, `SECURITY.md`, `AGENTS.md`, and `ARCHITECTURE.md`.
* **Test Suite:** Expanded from `70` to `83` isolated deterministic tests (`83/83 PASS`).

## [1.2.1] - 2026-12-11

### Fixed
* **Revert → Repair False Drift & Archive Separation:** Single, partial bundle, and `RestoreAll` restores invalidate older active backup records only on success (keeping archive files on disk), prevent `RestoreAll` from re-applying archived backups, and clearly separate active vs. archived backups in the UI; drift repair logs now list repaired/failed module names and IDs.
* **`Win11AiWidgetsBrake` Honest Result Messaging:** Reports only written keys and skipped layers accurately when `AllowNewsAndInterests` is blocked by ACL.
* **Startup Auditor Timeout & Log Clarity:** Raised `schtasks.exe` timeout to `10s`, added explicit timeout/error banners instead of silent empty lists, and scoped `(read-only)` clearly to scheduled tasks.
* **Report Category Cleanup:** Removed duplicate `Maintenance (Maint)` labels in diagnostic reports.

### Changed
* **Session Net-Change Tracking & Close Summary:** `AppSession` tracks net non-maintenance changes per session, auto-dismissing the post-action bar when net changes return to zero and summarizing only active pending-reboot modules on close.
* **Test Suite:** Expanded from `65` to `70` isolated deterministic tests (`70/70 PASS`).

## [1.2.0] - 2026-12-11

### Added
* **5-Tab Modular Architecture (`Overview · Optimizations · Game · Maintenance · Backups`):** Dedicated `UserControl` per tab, shared `AppSession`, unified `SafeAsync` wrapper, and centralized `Strings` / `Loc` / `ModuleLocalization` tables.
* **Live TR ↔ EN Language Switching:** Restart-free language toggle in the title bar persisted atomically in `%LOCALAPPDATA%\TrueTick\language.json`.
* **Reflexive Advisor (`AdvisorEngine`) & One-Click Refresh Rate Fix:** Personal briefing with up to 3 priority actions on Overview, collapsible *"Not needed for your system (N)"* section, and `CDS_TEST` + 15-second auto-reverting refresh rate switcher (`DisplayRefreshService`, hidden on battery).
* **Game Tab & Game Lab:** Local manifest scanner for Steam, Epic, Riot, EA, and Battle.net (zero network, ~25 curated competitive game executables, folder/manual `.exe` picker, hybrid GPU preference), ~200 ms read-only 7-point *"Game Ready?"* check (zero `Process.Kill`), 5s Raw Input (`WM_INPUT`) mouse polling/jitter test, live `NtQueryTimerResolution`, and local gateway (router) ping/jitter test.
* **Maintenance Tab:** Backup-protected `StartupApproved` Startup Auditor (with critical driver/security/OEM guards and read-only Scheduled Tasks), 2-tier System Health (`DISM /CheckHealth`, cancellable `sfc /verifyonly`, and corruption-gated cancel-locked `DISM /RestoreHealth` → `sfc /scannow` with restore point attempt), and read-only PCIe MSI Mode diagnostics.
* **Deterministic Proof, Welcome Dialog & Anonymous Report Format:** `cfgmgr32.dll` PCIe BAR ReBAR, HPET, TRIM, and Timer proof modal; first-run / minor-upgrade welcome modal; chronological anonymous filenames (`TT_YYMMDD_HHmm_LXXXX.md` / `DXXXX`) and enriched session history sections.
* **Test Suite:** Expanded from `29` to `65` isolated deterministic tests (`65/65 PASS`).

### Changed
* **Refined `1020×640` Layout:** Added vertical scroll protection to `OverviewView`, removed duplicate banners, and unified module/backup title mappings in `ModuleLocalization`.
* **Hardened `TaskbarDa` & Cross-Account Protection:** Switched Widgets to primary official `HKLM` policy (`AllowNewsAndInterests=0`) with best-effort `TaskbarDa=0`, and locked all `HKCU`/user-profile mutations and restores under cross-account elevation.

### Fixed
* **System Health Live Streaming & Close Guards:** Added UTF-16LE and `\r`/`\n` stream parsing for `sfc.exe`, timestamped bilingual stage logs, close blocking during repair, and automatic `/verifyonly` cancellation on close.
* **Cross-Account Revert & EN Conflict Preservation:** Passed cross-account context through `TryRevertFromBackup` and prevented EN conflict notes from overwriting `IsHkcuLocked` warnings.
* **Scheduled Tasks OEM Code Page & Privacy Masking:** Decoded `schtasks.exe` output with the system OEM code page while reading stdout/stderr concurrently, and masked Windows SIDs (`<SID>`), 8.3 short paths, and cross-account interactive usernames.

## [1.1.1] - 2026-12-07

### Added
* **Single-Instance `Mutex`**, stricter-service preservation (`ServiceNative.EvaluateStartTypeTarget`), Intel NIC EEE keys, BitLocker statuses 5–8, Logitech G HUB (`lghub_agent`) detection, `In Package` / `Manual` stripe distinction, `Safe Baseline` progress bar, clickable bottleneck cards, 3-section `ⓘ` modal, and `29/29` deterministic tests.

### Changed
* Crisp `256×256` embedded logo and multi-layer `.ico`, `2 px` card stripe, plain-language module cards, and hover/`0.97` click feedback.

### Fixed
* Preserved NVIDIA Instant Replay (`DwmDvrEnabledV1`), desktop AMD iGPU `EnableUlps` guard, desktop hybrid GPU routing manual gate, `AllowTelemetry = 0` preservation, homogeneous CPU `CPMINCORES1` skip, `.NET` single-file extraction folder exclusion in temp cleanup, and clearer `FvSvc` status labels.

## [1.1.0] - 2026-12-05

### Added
* **Modular 20-Module Engine (`Services/Modules/`):** Symmetric `10 Recommended` + `8 Optional` + `2 Maintenance` layout, fixed `1020×640` obsidian dark UI, Win32 `powrprof.dll` P/Invoke, direct `\\.\C:` `IOCTL_STORAGE_QUERY_PROPERTY` NVMe/SSD detection, atomic multi-type `BackupManager`, token-preserving `UserGpuPreferences`, smart bottleneck findings, zero-daemon drift detection, portable `.truetick.json` profiles, CLI (`--export-report` / `--apply-profile`), and `17/17` deterministic tests.

---

## [1.0.0-beta] - 2026-12-05

### Added
* Initial zero-background ("open, apply, close") `.NET 10 / WPF (x64)` Windows 11 desktop utility with read-only hardware sensors, 7 reversible hardware-aware modules, and 9 deterministic edge-case tests.
