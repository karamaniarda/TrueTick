# Security Policy

## Supported Versions

| Version | Supported |
| ------- | --------- |
| `v1.2.x` | Yes |
| `< v1.2.0` | No |

## Security Model

TrueTick is designed as a transparent, read-only-at-launch Windows 11 (`x64`) utility:

- **Zero background persistence:** Open, apply, close — no background daemon, Windows service, scheduled task, or startup entry is installed.
- **No kernel drivers or process interference:** Never loads kernel drivers, calls `OpenProcess`, hooks processes, terminates third-party processes (`Process.Kill`), or disables `HVCI`/`VBS`.
- **Reversible atomic backups:** Every Registry, `PowerCfg`, service start-type, scheduled task, or JSON mutation is captured atomically in `%LOCALAPPDATA%\TrueTick\Backups\` before being applied, and stricter user settings are never weakened.
- **Cross-account elevation guard:** When elevated under a different administrator account, all `HKCU` and user-profile mutations/restores are locked.
- **Zero telemetry & privacy-masked exports:** Nothing is sent over the network; exported diagnostic reports strip user paths, usernames, machine names, 8.3 short paths, and Windows SIDs.

## Reporting a Vulnerability

Please do **not** open a public GitHub issue for security vulnerabilities.

Report security issues privately via [GitHub Security Advisories](https://github.com/karamaniarda/TrueTick/security/advisories/new) with:

- Affected TrueTick version (`v1.2.x`) and Windows 11 build
- Clear reproduction steps or proof of concept
- Potential impact and any suggested mitigation

You will receive an acknowledgment and status update as soon as the report is reviewed.
