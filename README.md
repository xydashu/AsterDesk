
# AsterDesk

> [!WARNING]
> AsterDesk is experimental software and has not undergone an independent security audit. Complete security, privacy, anonymity and permanent data erasure cannot be guaranteed. Use at your own risk. The software is provided as-is, without warranties, subject to its licence and applicable law.

<div align="center">
  <img src="assets/asterdesk.png" width="112" alt="AsterDesk logo">

  <h2>Your desktop, within your desktop.</h2>

  A privacy-focused desktop environment for Windows.

  ![Build](https://github.com/xydashu/AsterDesk/actions/workflows/windows-ci.yml/badge.svg)
  ![Version](https://img.shields.io/badge/version-0.7.1-9472DB)
  ![Platform](https://img.shields.io/badge/platform-Windows-blue)
  ![Status](https://img.shields.io/badge/status-beta-orange)

  **Zyren · v0.7.1 · Amethyst**
</div>

---

## About

AsterDesk combines encrypted virtual storage, optional application isolation and a dedicated desktop experience into a lightweight Windows application.

Unlike a traditional virtual machine, AsterDesk runs within your existing Windows installation, providing a familiar workspace without requiring a separate operating system.

## The Zyren experience

![Zyren desktop](assets/desktop.PNG)

| Unlock screen | File explorer |
| :---: | :---: |
| ![Unlock](assets/unlock.PNG) | ![Explorer](assets/explorer.PNG) |

![Zyren settings](assets/settings.PNG)

## Features

- BitLocker XTS-AES-256 encrypted virtual storage.
- Dedicated Sandboxie application integration.
- Built-in file explorer with ZIP compression and extraction.
- Desktop shortcuts and application launcher.
- Individual application audio controls.
- Instant desktop hiding and verified vault locking.
- Customisable glass-inspired interface.
- Guided first-time setup.
- Experimental tamper monitoring.
- Optional screenshot protection for AsterDesk-owned windows.
- Fullscreen and windowed desktop modes.

## Getting started

### Requirements

- Windows 10 or 11 with BitLocker support.
- Windows PowerShell 5.1.
- .NET Framework 4.8 recommended.
- Sandboxie Plus for isolated applications.
- Administrator permission for storage operations.

### Installation

1. Download and extract the release package.
2. Run `Start-AsterDesk.cmd` as a normal Windows user.
3. Read and acknowledge the security disclaimer.
4. Follow the guided setup or configure your workspace manually.
5. Create or connect an existing encrypted vault.

## Privacy and application isolation

The free Sandboxie configuration is supported, but Privacy Enhanced isolation is recommended for users with a valid Sandboxie Plus supporter certificate.

Standard isolation does not prevent all access to host data.

Recommended privacy-focused browsers:

- [Tor Browser](https://www.torproject.org/download/) - anonymity-focused browsing.
- [Mullvad Browser](https://mullvad.net/en/browser) - fingerprint resistance, designed for use alongside a trusted VPN.

Neither browser guarantees anonymity.

## Security limitations

AsterDesk is not a virtual machine or an independent security boundary.

- Unlocked vaults may be accessible to the host operating system.
- Windows may retain activity logs and other metadata.
- Host administrators and compromised operating systems can defeat protections.
- Forced locking may cause unsaved work or file corruption.
- Screenshot protection does not cover every application.
- Tamper monitoring is experimental and may produce false positives.
- Automatic destructive tamper responses are simulation-only.
- Lost vault passwords or damaged vaults may cause permanent data loss.
- Internet traffic is not hidden or routed privately; use a trusted VPN separately if you need network privacy.

Read the full [security policy](SECURITY.md) before use.

## Development and verification

The Windows CI workflow compiles AsterDesk, validates the PowerShell storage helper, tests archive operations and verifies simulated vault-lock routing.

These tests do not constitute a security audit or full live-system validation.

See the [Windows acceptance tests](Windows-Acceptance-Tests.md) and [release checklist](docs/Release-Checklist.md).

## Project information

| | |
|---|---|
| Version | 0.7.1 |
| Codename | Zyren |
| Signature colour | Amethyst - #9472DB |
| Platform | Windows |
| Status | Experimental beta |

## Development transparency

AsterDesk is a collaborative build between me and AI, neither fully AI-generated nor written entirely by hand. I write code alongside AI and lead the vision, requirements, design choices, and hands-on testing, while AI helps draft code, troubleshoot bugs, structure documentation, and explore solutions.

Because this is a shared workflow, AI-generated code can still contain errors, and the software has not undergone an independent security audit. Ideally, if development continues, third-party testing and further security updates will be added in the future.

## Documentation

- [Security policy](SECURITY.md)
- [Changelog](CHANGELOG.md)
- [Licence](LICENSE)

---

<div align="center">
  <strong>AsterDesk</strong>

  Built around privacy, control and simplicity.
</div>
