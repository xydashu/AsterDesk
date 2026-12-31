# Zyren v0.7.1 Windows release gate

These are acceptance instructions, **not test results**. Use a disposable image and synthetic data first. Do not use actual private files to test tampering or lock failures.

1. Run Build.cmd and Test-Zyren.cmd. Confirm the C# compile and ZIP smoke test pass.
2. Start with an existing detached Aurora test vault. Verify splash, mandatory disclaimer, guided/manual choice, skip each step, exit tutorial and replay. Check the VHDX remains unchanged while browsing the tutorial. Unlock the same vault.
3. Confirm that the first launch and tutorial do not create another image, modify Sandboxie, or enable destructive actions.
4. Test both free mode and (only with a valid certificate) Privacy Enhanced. Verify actual preset and file root in SandMan. Test harmless apps and confirm correct box membership. Re-check after changes.
5. Launch two private apps, test taskbar refresh, restore, minimise, close and launcher search. In experimental host-taskbar mode, toggle on/off and verify native taskbar buttons restore. Test Explorer restart and document any app-specific issues. Native app containment is not claimed.
6. Test app discovery under standard installation directories, create shortcuts, and launch only trusted executables. Verify Tor/Mullvad native launch profiles are not replaced with FirefoxProfile.
7. Test image viewer, text save-as, archive operations, default-app selection, icon drag, tint and speed controls on test files.
8. Turn on Monitor only, then Protective lock; test simulated scenario. Ensure no real deletion, key change or destructive behavior occurs. Test changed configuration only on a disposable vault; report observed detection and false positives.
9. Test normal Lock, quick corner, Ctrl+Shift+L, Windows session lock, and sleep/resume. Save work first. Verify selected image is detached every time, and verify it is encrypted when reopened.
10. Hold a disposable file open independently and trigger Lock. Confirm forced lock after verified private app shutdown, visible failure if Windows refuses it, and no indefinite prompt. Close the file, use Verify / lock stored vault, and verify detachment. Confirm other drive letters remain unaffected.
11. Test crash and owner-exit with disposable vault; document any lock failure. Confirm the program never claims security based solely on hiding its window.
12. Before publishing, review licence, dependency documentation, threat model, compatibility, accessibility and CI results.

## Earlier acceptance tests (historical)

# Aurora v0.5 acceptance checklist

Use disposable test files only. These tests are instructions, not results.

- Extract in a new folder; log out of v0.4 with verified lock first. Run Start-AsterDesk.cmd normally. Confirm C# compilation and PowerShell parsing, then unlock the existing vault. No new vault or new sandbox should be required.
- Inspect Files, Settings and the dock at windowed and fullscreen sizes. Move windows by title bar, resize internal panels, drag icons and test positions after lock/unlock; check rounded clipping and animation margins. Use a high-contrast custom wallpaper to inspect blurred dock/panel sampling.
- Right-click a trusted EXE in Private files, create shortcut, launch from desktop and check SandMan process membership. Repeat with an EXE inside App data/drive/C. Edit/remove shortcut and check persistence. Run Settings → Storage → Test desktop preference storage if access is denied.
- Set video default through Settings or via right-click on VLC's EXE. Double-click a disposable video and verify VLC runs in only the Aster box. Test an extension-specific Open with choice, reopen after lock/unlock and confirm Windows associations unchanged.
- Create a ZIP containing files, Unicode names and nested folders; extract it to a new sibling directory and compare content. Confirm destination conflict does not overwrite. Run Test-Zyren.cmd (optional build/ZIP-only smoke test).
- Turn screenshot permission off. Test Snipping Tool and OBS on the AsterDesk window; confirm no window content for supported capture methods. Confirm native app windows are not protected by this setting. Turn it on, verify normal capture, then verify setting persistence after lock/unlock.
- Start built-in Firefox; inspect about:support profile path and make a harmless file download. Verify V:\Files\Downloads (substitute actual letter), and SandMan membership. Verify lock confirmation, quick lock, corner, and detached image after all operations finish.

## Earlier release acceptance tests (still applicable)

# Windows acceptance checklist — disposable test vault first

The development environment has no Windows WPF runtime/compiler, Windows PowerShell, BitLocker, Sandboxie driver or Core Audio endpoints. The source has been statically checked, but this checklist is intentionally NOT marked as passed.

## Critical setup regression (first test)

1. Extract v0.4 into a fresh directory. Close any v0.1 instance. Run Start-AsterDesk.cmd as a normal user.
2. The first build must show a successful Windows PowerShell parser result and C# compilation. If not, copy the exact output. Check-AsterDesk.cmd provides a non-destructive diagnostic.
3. Pick a **new** 4 GiB image on a local SSD/HDD and a currently unused drive letter (e.g. V:). Run Check prerequisites. It must not create a VHDX or resolve V: before it exists.
4. Verify free space and prerequisites appear. If a UAC prompt is cancelled, the app should report cancellation and retain setup fields.
5. Click Create encrypted disk. Verify visible phase changes, allocation, formatting, native password prompt, and encryption percentage. Confirm only the selected VHDX is initialized/formatted; inspect Disk Management while using only disposable data.
6. The desktop must not open until full 100% XTS-AES-256 encryption, protection, password-only protector, auto-unlock status and identity are verified.
7. Test a known bad path, insufficient space, occupied private letter and password mismatch. The app must remain responsive, give useful diagnostics, never overwrite an existing disk, and show phase + helper exit code. Deliberately close the helper while waiting for the password; confirm no success is shown. Do not cancel during actual disk modification.
8. If setup fails after VHDX creation, the image must be retained. Do not store private files. Inspect it in Disk Management; do not overwrite it on retry.

## Recovery regression (disposable image only)

- With a fully encrypted, password-only AsterVault VHDX that has no identity marker, choose Finish existing vault setup. Verify the exact image is reused; no allocation, format or encryption restart occurs.
- Close any Explorer windows accessing the private drive before running the non-forced lock. Verify the native password prompt and that a wrong password or cancellation never registers the vault.
- Test the file picker recovery with no saved configuration, correct capacity and letter; reject wrong size, wrong filesystem/label, occupied letter or a conflicting marker.
- Verify append-only progress reports remain visible through each stage; verify the final result requires successful status and exit code.

## v0.3 session and emergency lock checks (disposable files only)

- Unlock a known-good vault; accept UAC once, enter the password. The administrator helper should hide and remain running. There must be no second UAC prompt while that same helper is alive for ordinary or quick lock.
- Resize and restore AsterDesk. Drag empty upper title-bar space and brand; verify controls do not drag the window. Double-click empty bar to maximize/restore.
- With Aster foreground, verify floating button is absent; Alt+Tab to another ordinary app or minimize Aster, verify compact floating icon appears; return and confirm it hides within a fraction of a second.
- Click ordinary upper-bar Lock, cancel confirmation, verify session remains. Click again, confirm and verify main window immediately hides, sandbox stops, BitLocker locks and image detaches. Reopen and unlock with harmless file intact.
- Click floating quick lock and extreme primary-display top-right corner independently; verify no confirmation or white busy window and no UAC when the live helper is available. Test at 100% and changed display scaling, maximized and windowed. Verify corner is released once locked. Actual timing is a Windows manual check, not a measured guarantee.
- With a private app playing audio or unsaved work, quick lock; confirm all verified sandbox processes exit and no stale windows remain. If Windows refuses force-lock or sandbox termination cannot be verified and a single safe attempt fails, verify the persistent recovery screen returns and never claims secured.
- End the session helper in Task Manager using disposable data only; lock must fall back to normal elevation, and cancelling UAC must report failure. Never test this with real private files.
- Test apparent helper failure or app crash on a disposable vault, then inspect actual drive state. Never assume the hidden window proves encryption locked.

## v0.3.1 Sandboxie CLI regression

- With a disposable vault and the existing enabled Aster box, Configure private box should no longer show a popup naming /box and /listpids as a program. A list operation for an empty box must return a numeric zero count, not empty output.
- With the Standard Sandbox preset and storage location verified, launch Firefox and the run dialog, verify SandMan shows only the dedicated Aster box, test Running and the mixer, then lock. Verify process count zero and VHDX detachment. Never bypass storage or isolation checks merely to make a launch succeed.
- Repeat with an executable path containing spaces, and use a bad or absent box to verify failure is reported.

## v0.3.2 free-mode migration (disposable data)

- Install no supporter certificate. Upgrade an existing v0.3.1 config/box. Confirm vault image path, ID, drive letter and already-existing files are retained; previous PrivacyConfirmed does not automatically confirm Standard mode.
- Configure private box, verify only the Aster box settings change and confirm explicit UsePrivacyMode=n, DropAdminRights=y, AutoRecover=n, AutoDelete=n and FileRootPath on the encrypted volume. Confirm changing/reconfiguring the box clears the review checkbox.
- Attempt a launch before checking the review checkbox, then with a mismatching root or unexpected direct allow rule. Each must fail without launching any host process. Restore verified settings and confirm Standard mode.
- Close ordinary Firefox, launch Firefox from Applications, verify SandMan places Firefox in Aster rather than DefaultBox or the unboxed host. Download a harmless file, inspect its redirected storage on the vault, lock and verify detachment, then unlock and verify the test file remains.
- Confirm lock/quick lock behavior, process termination and helper return status remain unchanged; no actual Windows runtime test has been executed here.

## v0.4 file and shortcut regressions (disposable files only)

- Switch Details/Large icons; test column sorting/reordering, selection, search, back/forward/up and address rejection outside the section. Test at windowed and maximized sizes.
- Drag multiple host files and a folder onto Private files and directly onto a subfolder. Confirm originals are unchanged and names/content copied. Attempt import with duplicate names or a link and confirm it is refused. Drag within the vault for moves and Ctrl+drag for copies; test moving into a descendant is refused. Use Ctrl+C/Ctrl+X/Ctrl+V, Ctrl+A, F2 and Delete. Ensure ordinary app data remains read-only and private clipboard is cleared by locking. Dragging out must not export paths or contents; use explicit Export.
- Create disposable files of zero and nonzero length, including one larger than the buffer. Select multiple and open Delete confirmation. Cancel preserves them. Confirm overwrite and observe four progress passes; after completion verify file absent and neighbouring files untouched. Nonempty folders, hard-linked files, locked files and unsupported attributes must not be silently deleted. Do not confuse logical overwrite with physical sanitization. Test quick lock during a small transfer and verify detachment after the operation completes.
- Add a Firefox desktop shortcut with quoted path and the existing encrypted FirefoxProfile argument. Double-click, check SandMan membership, inspect about:support profile location, close Firefox and lock. Verify shortcut survives reopen; edit/removal does not delete files. Test invalid or multi-line command and full Start.exe wrapper rejected. Verify built-in Firefox automatically uses the same profile.
- No runtime results are claimed; these require actual Windows, Sandboxie, WPF and BitLocker.

## Workspace functionality

- Check normal, maximized and F11 borderless fullscreen; panel snapping, drag/resize, minimize/restore, and changing the outer window size. Test at 1920×1080 and a smaller size.
- Check wallpaper presets, custom vault image wallpaper, accent changes, effect toggle and persistence after a full lock/unlock.
- Import several harmless files by picker and drag/drop. Confirm host originals are not deleted. Reject duplicate names and copy folder drops while refusing links. Browse back/forward/up; verify sorting, search, thumbnails and safe text preview.
- Rename, duplicate, create a folder, and delete a test file. Nonempty directories must not be recursively deleted. App storage is read-only in the file manager.
- Export a harmless file and confirm the explicit unencrypted-copy warning. Try starting a file without configuring the sandbox; no direct host app must launch.

## Encryption and isolation

- Use Settings > Verify encryption now to verify the actual open volume, and inspect Manage BitLocker. Confirm no auto-unlock and correct protector.
- Lock, unlock with a wrong passphrase, ensure no desktop opens, then correctly unlock and find the test file.
- Confirm baseline app launch is blocked without Sandboxie, for a root outside the encrypted volume, a paid preset still enabled, missing reduced privilege flags, auto recovery, or unexpected direct access.
- With free Standard Sandbox properly configured, run a clean Firefox instance and a harmless test EXE. Inspect Sandboxie configuration and redirected storage; check no unsandboxed browser session is reused.
- Test a harmless host document/read request and host sentinel write from the sandbox; any unexpected access/writes are a blocker. Review templates and effective rules, not just app UI.
- Open two sandboxed apps and ordinary host audio. Refresh the private mixer; verify individual sandbox session controls and no unrelated host session. Try multiple windows that share an audio session; record grouping. Test individual visible native window switch/request close and stale-window rejection.
- Begin a large import or app launch then lock. The lock must wait for the operation or cancel queued launches, then stop the sandbox and verify detachment. No new sandbox app should start afterward.
- Lock while a synthetic file handle is busy. Verify success only if detached; cancel UAC on a direct-helper attempt and confirm AsterDesk does not display success. Close the handle, retry Verify / lock stored vault, and inspect Disk Management.
- End the app unexpectedly with disposable data; check the volume may remain attached. Restart and verify/lock before unlocking again.
- With a locked detached test vault and powered-off PC, attach a copy from a trusted Windows system and confirm its contents require the correct authorized password. This doesn't cover host traces.
- Reset on disposable data only: reject wrong confirmation; correct confirmation must lock & detach before ordinary image deletion; no unrelated file is touched.

No Windows test result, encryption certification, forensic wipe guarantee or isolation certification is implied by the static source checks.


## Zyren-specific release blockers

Use a disposable encrypted test vault with non-sensitive files first. Do not force-lock a production vault containing unsaved work.
- Repeat unlock/normal lock and quick lock with Firefox closed, then running, then writing a disposable file. Verify helper exit, VHDX Attached=False and inaccessible private drive. Repeat on Windows 10 and 11.
- On a disposable vault only, hold a test file open from a host application. Normal lock should request force-dismount directly after app stop is verified, and verify the result; if force is refused, return a warning and offer manual retry. Check test-file integrity after reopening. Verify safe fallback does not force when app shutdown is unverified.
- Verify locked/detached image remains password protected when reattached; confirm current vault never formatted or overwritten.
- With fullscreen enabled switch among verified sandbox windows using the Zyren dock. Check taskbar behaviour, window fit, Alt+Tab, F11, minimise, and external windows on multiple DPI settings. Confirm Windows taskbar returns normally outside Zyren and after exit.
- Verify 100%, 125%, 150% DPI gate/tutorial/settings layout. Desktop icons, dock and status appear progressively after unlock; reduced motion disables desktop reveal. Verify login sound after unlock, never on lock, adjustable and disabled in settings.
- Confirm existing vault opens without creation and custom wallpaper/colour/shortcuts/default apps are preserved.


## v0.7.1 Windows UI and recovery
- Launch from a fresh extracted folder. Check AsterDesk's original neutral blue/white mark in the running taskbar, Alt+Tab, Explorer executable and the welcome/splash. Test pin/unpin.
- Confirm the custom frame has no white top inset at normal size, maximized, restored and fullscreen at 100%, 125% and 150% DPI. Drag from the top bar, resize all edges and corners, test Snap and minimise/restore. Check wallpaper is full-bleed without rectangles or clipped margins.
- Verify text contrast, tutorial/control fit, login sound and persistent lock recovery. In a synthetic failure, click Exit without verified lock, reject the warning, then confirm only if safe; no loop or false success.
- Run Test-Zyren.cmd (Windows compile, mock route tests, synthetic ZIP). Record successful repeated real lock cycles separately. Do not release if any checklist item fails.
