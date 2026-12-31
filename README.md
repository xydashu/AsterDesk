# AsterDesk

![AsterDesk logo](assets/asterdesk.png)

## Zyren · Amethyst
**v0.7.1 release candidate — local-first private desktop for Windows**

> [!WARNING]
> AsterDesk is experimental, is not independently security audited, and cannot guarantee complete security, privacy, anonymity, or irreversible removal of data. An unlocked vault is accessible according to the host's permissions; Windows and third-party applications may retain information outside it. Data loss, failed locks and configuration errors are possible. The software is provided as-is, without warranties, and liability is limited to the extent permitted by applicable law. Keep suitable backups and test with non-sensitive data. Forced locking is the default and can corrupt open files. The authors cannot guarantee protection against administrative or kernel-level compromise. Review the licence and security documentation before use.

Zyren combines a Windows BitLocker-encrypted virtual disk with a separate desktop interface and a dedicated Sandboxie box. It is not a virtual machine, a bootable operating system, or an independent security boundary. The aim is convenient, persistent private storage and applications in an original desktop environment.

## Get started

Requirements: Windows 10/11 editions that support BitLocker, local NTFS/ReFS storage, Windows PowerShell 5.1 and .NET Framework 4.x (4.8 recommended). Sandboxie Plus is needed to launch private Windows apps. Windows administrator consent is required for storage operations, but the main shell must run as a regular user.

1. **Upgrading from Zyren, Axys or Aurora:** save work in the old version. Lock and close it. Verify the existing VHDX is detached before proceeding.
2. Extract Zyren into a new folder. Keep the old application folder and VHDX; do not overwrite or reformat the image.
3. Run `Start-AsterDesk.cmd` normally. The first launch compiles against the Windows .NET Framework. If compilation fails, record the console output.
4. Read and acknowledge the security disclaimer. Choose guided or manual setup. Existing vault registration is automatically detected; the guide can be replayed without creating a new drive. Individual steps can be skipped.
5. Unlock the existing vault, or use the ordinary setup flow to create a new one. The BitLocker password is entered in the Windows storage helper, not saved by AsterDesk.
6. For app isolation, open **Settings → Applications**, select the intended preset, configure and review it in SandMan, then confirm and validate. Do not configure or terminate other Sandboxie boxes.

## Important: isolation and browsers

- **Free Standard Sandbox:** supported; it redirects many writes, but sandboxed apps may read accessible host data. It does not protect the entire host or hide all evidence of activity.
- **Privacy Enhanced Sandboxie Plus:** recommended when a valid supporter certificate is available. It adds protection against reads of user-space data. Certificate purchase is optional for AsterDesk. Select the paid preset in Settings only if the required certificate is valid; verify the actual status and any warnings in SandMan. Configuration readback is not an audit of enforcement.
- **Tor Browser** is recommended for anonymity-focused browsing. Tor protects appropriately configured traffic, not every program on your PC.
- **Mullvad Browser** is recommended for privacy and fingerprint resistance; it does not mask your IP address on its own. The browser is designed to be used with a trusted VPN. Neither browser guarantees anonymity.
- Use official downloads and preserve Tor/Mullvad's own profiles and launch configuration. AsterDesk does not bundle them or guarantee they are correctly isolated. External website links open the host browser after confirmation.

Official references: [Sandboxie Privacy Mode](https://sandboxie-plus.github.io/sandboxie-docs/PlusContent/privacy-mode/), [Sandboxie storage](https://sandboxie-plus.github.io/sandboxie-docs/Content/FileRootPath.html), [Tor Browser](https://www.torproject.org/download/), [Mullvad Browser](https://mullvad.net/en/browser).

## Desktop and applications

- **Launcher:** search built-in tools, shortcuts and pinned private applications.
- **Taskbar:** automatically discovers visible windows belonging to the configured box. Click to restore; context menu offers restore, minimise and close. Internal panels and app windows are separate. Native programs can still be visible on the host desktop and Alt+Tab.
- **Experimental Windows-taskbar suppression:** Settings → Appearance. Requests removal of verified private window buttons through Windows' taskbar interface. Automatic in fullscreen; optional in windowed mode (off by default). Explorer or applications can restore the buttons; a crash can leave the UI transiently inconsistent. This is a convenience feature, not a privacy boundary.
- **Installed apps:** Applications → Find installed sandbox applications scans standard redirected installation folders without launching executables. Add shortcuts directly, or use Files → App data and right-click a trusted EXE.
- **File manager:** import, move, copy, ZIP/extract, preview images, open with private defaults, right-click EXE to add shortcut, and built-in plain-text viewer/editor (Save creates a new copy).
- **Appearance:** Amethyst #9472DB Zyren wallpaper, permanent AsterDesk emblem and Windows taskbar icon, short startup animation, staggered desktop reveal, adjustable original login sound, sampled wallpaper blur, genuine rounded panel clipping, animation speed, glass tint and accent choices. Previous stock Axys wallpaper and accent migrate to Zyren; custom choices are preserved. Blur samples the wallpaper and the separate desktop icon layer, not live overlapping native windows or file contents.
- **Mixing:** independently control sandbox audio sessions; Windows may group multiple windows into one session.

## Locking and integrity

The top bar asks before locking. The emergency corner (or Ctrl+Shift+L) hides the desktop immediately. The desktop drains its own operations and stops private apps, then sends a one-shot force-lock request to the already-authorized helper. Forced dismount can lose unsaved work and corrupt files if host software is still writing. If app shutdown is not confirmed, AsterDesk attempts one non-forced lock instead. Success requires verified BitLocker lock and VHDX detachment. Failure returns a persistent recovery screen; no automatic retry loop. Do not assume protection until verified.

Lock-on-Windows-session-lock or sleep/resume is best effort. Sleep or a host crash can interrupt the sequence. On unexpected owner exit without a request, the already-authorized helper attempts one non-forced lock; a crash with other applications still accessing the vault may prevent detachment.

**Experimental Tamper Protection (ETP):** Disabled by default. Monitor only and Protective lock modes sample selected vault identity and sandbox settings. Repeated confirmed mismatches can request the same configured protective lock, including a force-dismount after verified private-app shutdown. Unavailable checks are not treated as proven tampering. This does not detect arbitrary file reads, every attack, physical access, or privileged interference. False positives can interrupt applications and cause unsaved work loss.

Experimental destruction is **simulation-only**. No automatic wiping, key removal, drive scrambling, or destructive tamper response is implemented. The extra risk acknowledgement opens a fictional test scenario that never writes to or deletes your vault. SSD overwriting cannot guarantee all prior physical copies are erased.

## Confirm the vault is detached

From administrator PowerShell, after saving work and closing the workspace:

```powershell
$cfg = Get-Content "$env:LOCALAPPDATA\AsterDesk\vault.json" | ConvertFrom-Json
Get-DiskImage -ImagePath $cfg.Image | Select-Object ImagePath, Attached
```

Expected: `Attached = False`. While unlocked, `manage-bde -status V:` (substitute your private letter) should show full encryption, XTS-AES 256, protection on and automatic unlocking disabled. This confirms the encryption and attachment state, not that the host contains no traces.

If a lock fails, close apps using the private drive and use Verify / lock stored vault. Save work before locking; forced dismount is now the normal verified lock path. See [security model](SECURITY.md), [Windows acceptance checklist](Windows-Acceptance-Tests.md), and [legacy Aurora reference](docs/Aurora-reference.md).

## Source, build and release

- `src/` — WPF desktop and integration code.
- `Vault.ps1` — narrowly scoped administrator helper.
- `Build.cmd` — Windows source build and PowerShell parse gate.
- `Test-Zyren.cmd` — Windows build, synthetic archive smoke test and mocked lock-route tests without any real vault access.
- `tests/check_source.py` — Python/Pygments structural checks.
- `.github/workflows/windows-ci.yml` — Windows build and smoke-test workflow.
- `Source-Verification.txt` — checks performed in the development environment.

This is a **release candidate, not a verified security product**. Source checks and archive integrity were verified on Linux; the Windows build, WPF rendering, Sandboxie behaviour and BitLocker workflows still need live testing. Do not publish as production-ready until these pass.

Licence: MIT (proposed for public release; review before publishing). No third-party binaries are redistributed.

## Zyren lock recovery and fullscreen

Windows API references: [BitLocker lock command](https://learn.microsoft.com/en-us/windows-server/administration/windows-commands/manage-bde-lock) and [fullscreen window marking](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-itaskbarlist2-markfullscreenwindow).

Normal and quick lock use forced locking after AsterDesk verifies that its private processes have stopped. A lost owner or unverified sandbox termination never automatically escalates to forced dismount: it uses the single non-forced route instead. The helper verifies the exact VHDX mapping, marker and encryption state. It verifies BitLocker reports Locked before detaching the VHDX and checks the image is detached afterward.

A live lock helper which exceeds 90 seconds is retained for later verification; a competing request is not started. If the lock fails, the recovery screen offers manual retry and a clearly warned exit without verified protection. Do not assume the vault is secure while a lock is unverified. Do not disable security software. The detached image is not independently re-audited for encryption while offline.

Fullscreen uses Windows' documented ITaskbarList2 fullscreen marking for AsterDesk and verified active sandbox windows; switching a resizable private window from the internal taskbar fits it within the desktop workspace when necessary. Native app windows remain native, not embedded. System dialogs, OS shortcuts, Explorer restarts and other apps can still surface the host taskbar. The shell does not hide or terminate Explorer. F11 exits fullscreen when AsterDesk has focus.

The permanent AsterDesk mark is independent of Zyren’s theme. If Windows still shows the prior generic icon for a pinned shortcut, unpin it and pin the new built executable.

The login sound is an original generated, bundled UI effect; it plays only after a verified unlock or explicit Settings preview. Change its volume or disable it under Appearance. Reduced-motion settings are respected for the desktop reveal. No automatic update system is included.

Development verification is Linux source-level only; Windows build, live BitLocker/Sandboxie locking, native window behaviour and UI/audio playback still require the acceptance tests before public release.

Public release gate: follow [Release checklist](docs/Release-Checklist.md). Real screenshots must be captured from the tested Windows build using synthetic content.
