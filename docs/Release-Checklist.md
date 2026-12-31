# AsterDesk 0.7.1 Zyren — public release gate

Status: **candidate only**. Linux source checks are not Windows runtime verification. Do not publish as verified production security software until the tests below pass.

## Runtime acceptance (record actual results)
- [ ] Build from clean extracted source on Windows 10 and Windows 11; run Test-Zyren.cmd.
- [ ] Normal lock, quick corner, hotkey, existing-vault verification, configured auto-lock: repeat at least ten cycles using a disposable vault with synthetic files. Verify detachment and password-protected reopen.
- [ ] Exercise Firefox and another sandboxed app. Verify saved files, browser profile, downloads, ZIP and default apps inside the vault.
- [ ] Test failed/denied locks and the safe fallback, canceled UAC, recovery retry, warned exit, and no false-success state.
- [ ] Verify window frame, taskbar icon, resize/drag, snap, fullscreen and contrast at several DPI settings.
- [ ] Verify first-run disclaimer, tutorial, existing vault reuse, no new vault required.
- [ ] Check security guidance and privacy limitations against the actual configuration.

## Publishing checklist
- [ ] Confirm licence ownership and attribution; review proposed MIT licence.
- [ ] Configure private GitHub vulnerability reporting.
- [ ] CI Windows compile and synthetic tests pass.
- [ ] Capture genuine screenshots from the tested build with synthetic files and no private data in view. Add to README; no fabricated UI screenshots.
- [ ] Create the v0.7.1 tag and attach the tested source/release archive plus its SHA-256.
- [ ] Include the known limitations from SECURITY.md. Do not claim complete secrecy, infallible locks, forensic erasure or independent certification.
- [ ] Label unsigned Windows builds accurately. No automatic updater is included.
- [ ] Review the repository for accidental personal files, secrets, vault images, generated local configs or user-specific paths.

No GitHub publication is performed by this source archive.
