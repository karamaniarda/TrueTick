# Security Policy

## Supported Versions

| Version | Supported |
| ------- | --------- |
| `v1.3.x` | Yes |
| `< v1.3.0` | No |

## Security Model

TrueTick is designed as a transparent, read-only-at-launch Windows 11 (`x64`) utility:

- **Zero background persistence:** Open, apply, close — no background daemon, Windows service, scheduled task, or startup entry is installed.
- **No kernel drivers or process interference:** Never loads kernel drivers, calls `OpenProcess`, hooks processes, terminates third-party processes (`Process.Kill`), or disables `HVCI`/`VBS`.
- **Reversible atomic backups:** Every reversible Registry, `PowerCfg`, service start-type, scheduled task, `DisplayMode` (`DisplayModeEntries`), or JSON mutation is captured atomically in `%LOCALAPPDATA%\TrueTick\Backups\` before being applied, and stricter user settings are never weakened. *(The opt-in `safe_temp_cleanup` maintenance tool permanently deletes unlocked files in `%LOCALAPPDATA%\Temp` and `CrashDumps` without a backup.)*
- **Cross-account elevation guard:** When elevated under a different administrator account, all `HKCU` and user-profile mutations/restores are locked.
- **Zero internet traffic & privacy-masked exports:** Zero network calls — nothing is sent to external servers or local sockets (not even a local ICMP ping); exported diagnostic reports strip user paths, usernames, machine names, 8.3 short paths, Windows/AzureAD SIDs (`<SID>`), and gateway/other IPv4/IPv6 addresses (`<GATEWAY>` / `<IP>`).

## Reporting a Vulnerability

Please do **not** open a public GitHub issue for security vulnerabilities.

Report security issues privately via [GitHub Security Advisories](https://github.com/karamaniarda/TrueTick/security/advisories/new) with:

- Affected TrueTick version (`v1.3.x`) and Windows 11 build
- Clear reproduction steps or proof of concept
- Potential impact and any suggested mitigation

You will receive an acknowledgment and status update as soon as the report is reviewed.
