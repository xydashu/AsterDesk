# Security policy and threat model

**Experimental release candidate. No independent security audit.**

## What the design covers

- BitLocker XTS-AES-256 encrypted virtual disk, verified during open; password-only protector and automatic unlock disabled.
- A dedicated Sandboxie file container under the verified vault; validated configuration before application launch.
- Explicit import/export; encrypted preferences, app data and desktop layout.
- Normal, quick and configured automatic locks force-dismount the verified vault after successful app shutdown. If process shutdown is uncertain or the owner exits unexpectedly without a lock request, the helper attempts a single non-forced lock instead. Forced dismount can lose unsaved work or corrupt files; failure is never reported as protection.
- Best-effort display affinity for AsterDesk-owned windows only.

## What it does not cover

- An administrator, compromised kernel, malicious driver, screen camera or physical attacker can defeat protections, particularly while the vault is mounted.
- Host metadata, paging, hibernation, security/event logs, antivirus records, Explorer history, network traces, external process effects, recovered/exported files, or previous unencrypted copies may remain.
- Free Sandboxie does not prevent all reads of host data; Privacy Enhanced needs a valid certificate and independent preset review.
- Native apps are not automatically protected from screenshots or recording and are not embedded within a separate compositor.
- AsterDesk cannot certify overwriting files/SSD cells, deletion of backups, or complete data destruction.
- Tamper monitoring samples selected configuration and identity checks; it is experimental and cannot detect all access. It may be interrupted or produce false positives. No automated destructive path is present.
- Windows lock/sleep/crash handling is best effort, not a guarantee.
- Password-only configuration intentionally has no AsterDesk recovery method; losing the password or damaging the image may make data permanently inaccessible.

## Reporting problems

Before public release, configure the repository's private vulnerability-reporting channel. Report affected version, reproduction using synthetic files, Windows version, and whether the image is attached/protected. Never submit a password, recovery material, private filenames, full vault image, browsing history or other personal data. Do not publish security-sensitive logs or a real user's data in an issue.

Security tests must use disposable images and synthetic files. Do not simulate attacks or destruction against anyone's actual data.
