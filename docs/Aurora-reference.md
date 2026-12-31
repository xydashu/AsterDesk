# AsterDesk v0.5 — Aurora

An original Windows desktop shell with a password-protected virtual disk, familiar movable desktop panels, and an optional Sandboxie Plus application environment. No virtual machine or separate Windows installation is required.

**This is a development prototype, not a security-certified product. Test with disposable files first.** The code was reviewed and structurally validated in Linux; WPF, the PowerShell helper, BitLocker, Sandboxie and Windows audio APIs still need Windows acceptance testing.

## Start Aurora

1. Save work in your old AsterDesk and use Lock and close. Wait for confirmed vault detachment.
2. Extract this ZIP into a new folder. Keep your old folder as a backup. **Do not delete or recreate the existing VHDX.**
3. Double-click **Start-AsterDesk.cmd** as your normal Windows user. It compiles the WPF application using Windows' .NET Framework compiler on the first launch. If compilation fails, keep the console open and copy its output.
4. Unlock your existing vault with the same passphrase. Your existing Firefox profile, private files, Sandboxie configuration, mixer and shortcuts remain in place. The Windows administrator confirmation for the initial storage unlock remains necessary; ordinary application actions do not require elevation.

### What's new

- **Aurora desktop:** redesigned wallpaper, restrained icon animations, rounded and clipped internal panels, and a dock and panel background sampled from an actual in-memory blurred wallpaper. This is in-app wallpaper blur, not a compositor that blurs other native Windows applications or overlapping internal windows.
- **Arrange icons:** drag desktop icons anywhere within the workspace. Positions are saved inside the vault. Right-click the background to reset arrangement.
- **Shortcuts:** in Files, right-click an EXE and choose Create desktop shortcut. For sandbox-installed EXEs in a recognized App data / drive folder, the original logical Windows path is calculated. Double-click the resulting desktop icon. Standard command shortcuts remain available through + Shortcut.
- **Default apps:** Settings → Default apps lets you choose apps for video, audio, images, documents, archives and other file types. Files → right-click → Open with can set an extension-specific default. Right-click an executable → Use as default application is another way to assign a category. ZIP files use built-in extraction on double-click; use Open with to choose another trusted sandbox app. Host Windows associations are not changed.
- **ZIP:** select files/folders in Private files, right-click Compress to ZIP, or select a ZIP and Extract ZIP. Output is written beside the selected files, inside the vault. Extraction creates a new folder, rejects unsafe paths and duplicate names, and refuses exceeding the available space or entry limits. No overwrite of an existing output. RAR/7z require an external sandbox application. Interrupted operations can leave staging data inside the vault.
- **Privacy:** Settings → Privacy & lock includes Allow screenshots and video recording, checked by default. Uncheck it to request Windows display-affinity protection for the main shell and supported custom dialogs. Supported capture methods should show no contents. It cannot reliably block native Firefox/VLC windows, Windows dialogs, cameras or every capture method. Windows documentation: https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity .
- **Preferences:** new versioned JSON saves are published without replacing the original desktop.json. Three recent Aurora revisions are retained when permissions permit. A failed shortcut edit rolls back in memory. The old file is preserved; v0.4 will not see newer Aurora-only revisions. If permission failures persist, Settings → Storage → Test desktop preference storage displays the failing path. Check that your normal Windows account has Modify permission on the private Shell directory; never run the entire shell as administrator.
- **Firefox:** the built-in launcher and shortcuts explicitly using the standard encrypted profile now set its download folder to Private files / Downloads. This appends managed settings to Firefox user.js without replacing existing profile preferences. Verify the actual download location and Sandboxie membership with a harmless test. Other native app launchers are not guaranteed to use this directory.

The storage helper (Vault.ps1) is unchanged from v0.4. This release is source-distributed: it has **not** been compiled or rendered on a Windows machine here. The included source check report documents the static validation. Screenshot protection, real Windows rendering, Sandboxie launching and encryption behaviour need live verification before relying on them.

## Upgrade to v0.4 — desktop shortcuts and file explorer

Lock and close the older version, extract this release into a new folder, launch Start-AsterDesk.cmd normally and unlock your existing vault. No vault recreation or Sandboxie reinstallation is necessary. Free Standard Sandbox settings and the BitLocker helper are unchanged.

### File explorer

- Familiar Explorer-style navigation, address field, Places sidebar, sortable detail columns and large-icon view with multi-select (Ctrl/Shift).
- Drag ordinary files and folders from Windows into Private files or onto an existing folder to import copies. Source originals remain on Windows. Within Private files, drag selected items onto folders to move; hold Ctrl to copy. A private drag token is used rather than publishing file paths in a Windows FileDrop object.
- Cut, copy, paste, select all, rename (F2), Delete, Backspace and Enter keyboard shortcuts. Cut/copy use an in-memory AsterDesk clipboard, cleared on locking. Copy in the same folder makes a unique copy name. Other name conflicts are skipped rather than overwritten. App data remains read-only. To export outside the vault, use the explicit Export action and read its warning.
- Double-click folders to navigate; trusted EXEs can be run through the checked sandbox. Ordinary files can now open using sandboxed default apps or Open with; no implicit unsandboxed host program opens them.

### Overwrite and delete

The Explorer Delete action explicitly asks for confirmation and then overwrites the main stream of selected ordinary files with random bytes four times, flushing each pass, before deleting. It refuses hard-linked, reparse-point, read-only, compressed, sparse and NTFS-encrypted files rather than risking another file or unreliable overwrite. Empty folders can be deleted; nonempty folders are refused. An interrupted or failed overwrite may partly damage the file without deleting it. The operation is serialized with vault locking: the quick-lock UI hides immediately, but the vault lock waits for an ongoing overwrite or transfer to complete.

**Not a forensic erasure guarantee:** this covers only files deleted through AsterDesk's file manager, not browser or other app deletions, alternate streams, metadata, backups, snapshots, SSD wear-levelled blocks or earlier VHDX mappings. Four logical overwrites do not guarantee old physical flash contents are erased and add SSD writes. NIST media sanitization guidance explains why flash overwriting is limited: https://csrc.nist.gov/pubs/sp/800/88/r2/final . At-rest protection is still provided by BitLocker.

### Desktop shortcuts

Click **+ Shortcut** on the desktop (or right-click the background and choose New sandbox shortcut). Give it a name, then paste the full absolute program path and arguments, for example:

    "C:\Program Files\Mozilla Firefox\firefox.exe" -new-instance -profile "V:\Files\FirefoxProfile"

Use the actual vault drive letter. AsterDesk adds the dedicated box automatically; do not paste Start.exe itself, /box options before the program or a shell pipeline. Double-click the new icon to launch. Right-click to edit, open or remove it. Removing a shortcut does not delete the program or its data. Shortcut names and commands are saved in the vault preferences and remain after locking.

The built-in Firefox icon now automatically creates/uses the separate FirefoxProfile folder in Private files, with the current vault's drive letter and the same profile arguments. It does not import personal Firefox data. Close normal Firefox before the first test and verify the sandbox membership and profile path (about:support). Free Sandboxie still does not hide all accessible host data or prevent all Windows traces.

## Upgrade from v0.3.1: free Sandboxie mode

No supporter certificate or Sandboxie reinstall is required. This release changes only the AsterDesk application integration from the supporter-only Data Protection preset to the free Standard Sandbox. It does not recreate, reformat, re-encrypt or delete your existing VHDX.

1. Save your work and lock/close the old AsterDesk. Extract this ZIP to a new directory and launch Start-AsterDesk.cmd normally. Unlock your existing vault.
2. Open Settings > Application isolation. Confirm the Sandboxie Plus tools are detected. Click Configure private box; this updates the existing dedicated Aster box, including explicitly setting UsePrivacyMode=n, not DefaultBox.
3. Click Open SandMan and review the Aster box. It should be Standard Sandbox (not Data Protection). Check that its file-container root is the vault's Sandbox directory (for example, V:\Sandbox), reduced admin rights are enabled, and auto-recovery and auto-deletion are disabled. Do not delete the box. If the preset or storage path is wrong, stop and report it; if you change the preset manually, rerun Configure private box and review again.
4. Confirm the free-mode checkbox in AsterDesk and click Validate isolation settings. Older Privacy Enhanced confirmation is not carried over; settings are read back before configuration can be reported as verified.
5. Close any normal Firefox windows first, then try Firefox from AsterDesk. Check that its processes appear inside the Aster box in SandMan; test a harmless download and confirm redirected files are actually on the encrypted volume. Lock and confirm the volume is detached, then unlock to check that the test data persists.

**Security boundary:** standard Sandboxie primarily contains application writes and does not provide the paid preset's host-read restrictions. The host can potentially access data while the vault is unlocked; the locked BitLocker image still provides encryption at rest. System metadata, memory dumps, paging, DNS caches and other host traces are possible in either mode. AsterDesk does not promise zero traces or independently audit Sandboxie templates. Do not store sensitive data until the Windows tests pass.

## v0.3.1 Sandboxie command fix

Sandboxie Start.exe interprets its slash switches directly from the raw command line. Quoting the whole switch in v0.3 could cause Start.exe to try to execute the quoted options instead, displaying "Could not invoke program" with system error 2. This hotfix sends unquoted, validated, dedicated-box control switches and quotes only actual executable paths; the special launch helper names remain unquoted. Reload, process listing, termination, Firefox and the Run/Start menu helpers all use the corrected syntax. SbieIni retains its separate argument encoding. The isolation checks, existing vault configuration and vault contents are unchanged.

If the previous version is already open, save your work, close private applications and attempt to lock it. If locking fails, dismiss the Sandboxie error, close/terminate only the Aster sandbox using SandMan, close the old AsterDesk instance, and verify the correct AsterVault is locked/detached before retrying. If uncertain, ask for help rather than deleting a box, VHDX, or configuration. Do not create a new vault to fix this error.

## Upgrade from v0.2.1

1. Close and successfully lock the previous release first. Extract this ZIP to a fresh directory.
2. Run Start-AsterDesk.cmd normally. The existing vault configuration and VHDX are reused; do not recreate or format them.
3. Unlock normally and accept the Windows administrator permission prompt once for the session. The existing helper now stays alive with permission to lock **only that vault**. Do not manually terminate the helper.
4. With disposable files only, test normal Lock, quick lock, corner lock, and re-unlock. Verify the drive is detached with Disk Management before relying on the feature.

### Lock behavior

- Upper bar **Lock**: asks for confirmation, then hides and closes the desktop after storage lock succeeds. Cancel leaves the session open.
- **Quick lock**: compact floating padlock appears when another process has the foreground or AsterDesk is minimized; it hides when AsterDesk regains focus.
- **Emergency corner**: click the extreme top-right five logical pixels of the primary display while a session is open (including when AsterDesk is behind another ordinary window). Ctrl+Shift+L with AsterDesk focused has the same immediate behavior. No confirmation. This small target intercepts that corner while the vault is open, including ordinary close-button clicks exactly at that corner. It is removed when locking or closing. Exclusive fullscreen apps, the Windows secure desktop, and other higher-privilege surfaces may obscure it.
- Immediate exit hides the main WPF window synchronously, before waiting on storage or sandbox termination. Native app windows are hidden when their verified sandbox membership can be enumerated; actual shutdown and the non-forced BitLocker lock can take time. A failed lock reopens a warning. Hiding is not encryption.
- The session helper accepts only the presence of an empty lock-request file, not arbitrary commands or paths. It is bound to the already verified image and attempts a non-forced lock if the original AsterDesk process exits unexpectedly. It stores no password and installs no service or scheduled task. Lock success still requires the helper to report full detachment and exit successfully. If the helper is absent, lock falls back to the usual UAC prompt; explicit Verify and recovery may also ask for elevation. UAC is never disabled or bypassed.

### Visual update

Original glass-inspired gradients, translucent panels, compact modern icon dock with hover animations, file-type icons, and a draggable top bar in windowed mode. This is WPF translucency, not a reproduction of a commercial interface or real backdrop refraction. Native application windows are still external and Sandboxie Plus must be installed/configured. The Applications and Settings panels provide an actionable setup path.

## Recover a manually encrypted v0.2 vault

1. Close old AsterDesk and Explorer windows or applications accessing the private drive. Extract this ZIP into a new directory, then start Start-AsterDesk.cmd normally.
2. If the setup screen has **Finish existing vault setup**, use it. Otherwise select **Recover existing encrypted VHDX** and choose the exact existing VHDX (for example on O:), original capacity (32 GiB) and private drive letter (V).
3. Confirm the path and accept the administrator prompt. The helper checks the actual virtual disk, partition, label and encryption; if already unlocked, it briefly locks it without forcing dismount, then prompts for its existing BitLocker password. It never formats or creates a disk during recovery.
4. If verified, the helper initializes the AsterDesk folder layout and identity marker and opens the desktop. An existing mismatched marker is never replaced. If anything fails, copy the storage report and do not add private data.
5. Test locking and unlocking with harmless test files before using it for sensitive files.

v0.2.1 uses the native manage-bde password prompt for creation and unlock, and newline-delimited status reports with retries to avoid the earlier File.Replace failure. No password is passed in arguments or recorded. The new password recommendation is 16+ characters; native BitLocker policy controls acceptance.

## Upgrading from v0.1 (including the silent setup failure)

1. Close the older AsterDesk instance. Extract this entire ZIP into a **new folder**.
2. Double-click **Start-AsterDesk.cmd** as a normal user. Do not use "Run as administrator" for the desktop itself. It compiles the v0.3 sources using Windows' installed .NET Framework compiler; the first build also parses the PowerShell helper with Windows PowerShell before launching.
3. If your v0.1 setup never created a VHDX, simply set up a new vault. If a missing-image configuration is shown, use **Forget missing image** only after confirming that the image path is actually missing. This removes the configuration, not any disk.
4. If an earlier incomplete VHDX exists, do not overwrite it. Inspect the image and Disk Management first. If it has already been fully encrypted manually, follow the recovery instructions above. Otherwise retain it for inspection; do not overwrite it.
5. Existing successful v0.1 configuration and vault contents use the same metadata and folder layout. v0.2 does not automatically delete or reformat existing images.

### Why v0.1 could close without a message

The original helper called PowerShell's Join-Path against the private drive letter before creating or mounting that drive, outside its error handler. PowerShell requires the specified drive to exist. This is consistent with the observed helper disappearing immediately and not creating any VHDX.

v0.2 replaces that early provider-dependent call with a filesystem-independent path combination, adds a startup exception wrapper and never treats the helper exit code alone as proof of a successful operation. The app displays the current phase, percent when available, completion, and the original error. The setup form keeps the selected path/capacity after a failed attempt that did not create an image.

If it still fails: click **View / copy storage report** and send the report. It may include the image path and Windows error text, but not the vault password. If the app cannot build or open, run **Check-AsterDesk.cmd**, which checks the helper's PowerShell syntax, Windows version, available Storage/BitLocker modules, and local volume capacity without changing storage.

## Requirements

- Windows 10/11 Pro, Enterprise or Education, x64. Windows PowerShell 5.1, Storage and BitLocker modules, .NET Framework 4.8 or later.
- Administrator permission for storage operations only. The desktop itself uses an as-invoker manifest and refuses to run elevated.
- A local HDD/SSD formatted NTFS or ReFS, with at least the fixed vault's selected capacity plus allowance free. The default is 16 GiB; 4–256 GiB supported.
- For Windows applications: Sandboxie Plus (Start.exe and SbieIni.exe) using the free Standard Sandbox preset (no certificate needed). The built-in desktop and file manager work without it.

## First setup

1. Click **Set up encrypted storage** and choose a new .vhdx file on your chosen HDD/SSD (for example, O:\AsterVault.vhdx).
2. Choose 4 GiB for a quick disposable test, or your desired size for actual use after testing. Choose a free private drive letter. The space check updates when the path or capacity changes.
3. Optional: click **Check prerequisites**, then accept the UAC prompt. This checks the Windows components, destination filesystem, available space and free drive letter **without creating or formatting a disk**. The report also checks the host Windows drive protection status if available.
4. Click **Create encrypted disk** and accept the Windows UAC prompt. After allocating and formatting the new image, the administrator PowerShell window uses the native BitLocker prompt to enter and confirm a strong, unique passphrase (at least 16 characters recommended). AsterDesk never saves it or passes it as a command-line argument.
5. Wait for the fixed disk allocation, partition creation, format, and complete encryption. AsterDesk tracks the current stage, with a progress bar during encryption. Do not interrupt setup or put private files into an incomplete image.
6. The vault opens only after the helper reports successful verification and the desktop independently checks the volume identity marker. The helper requires full 100% encryption, XTS-AES-256, BitLocker protection on, Password protector only, and no automatic unlock.

The proposed configuration has no recovery password. Use a strong random passphrase and keep it somewhere safe. Forgetting it can mean permanently losing all vault data. Some system policies may block password-only BitLocker; AsterDesk reports the failure instead of weakening encryption. Do not change Windows policy just to force the app to succeed.

## Desktop features

### Shell and appearance

- Compact status bar, floating dock with open-panel indicators, original glass-like dark panels, subtle fade-in and configurable window shadows.
- Movable, resizable, minimizable and maximizable built-in panels. Drag a title to the left/right edge to snap. Double-click the title to maximize/restore. Panel sizes reflow when the desktop resizes.
- Borderless primary-screen fullscreen toggle (F11). Normal maximized/windowed mode remains available. This is not a new Windows session; exclusive fullscreen behavior is not guaranteed.
- Four lightweight abstract wallpaper palettes: Aurora, Slate, Ember, Forest. Use a Private files image as a custom wallpaper through its context menu. It stays in the encrypted Files directory.
- Live accent presets and custom #RRGGBB input; clock seconds; toggle thumbnails/previews and effects. Preferences are saved inside the encrypted drive.
- Running-app switcher enumerates all visible titled native windows belonging to verified private sandbox PIDs; switch or request close for an individual identified window. Native program windows remain separate Windows windows.

### File manager

- Private Files and read-only redirected App data views.
- Back/forward/up, refresh, current-folder name search, sort by name/type/size/modified time.
- Multi-file import via picker or file drag-and-drop, duplicate-name safeguards, explicit export warnings.
- New folder, rename, duplicate files, delete, right-click context menu and run an EXE via Sandboxie. No recursive user-folder deletion; selected regular files use confirmed four-pass logical overwrite deletion.
- In-memory thumbnails for a limited number of common image files. In-app static previews for common images and bounded plain-text files; no active HTML/script execution, no unsandboxed viewer launch. Preview support intentionally does not include video, PDF or arbitrary office documents.
- Drag-and-drop imports regular files and folders. Reparse points are refused. Files are copied into the vault; the original host files are not removed.
- AsterDesk does not persist thumbnail files outside the vault. Rendering still uses ordinary Windows memory and system services while open.

### Applications

- Firefox shortcut if installed, Sandboxie app menu, run dialog, trusted installer import/launch workflow, pin existing executable or manually enter the absolute EXE path of a sandbox-installed app, search/rename/unpin shortcuts.
- No direct host app execution fallback if sandbox setup or baseline verification fails.
- Independent audio session controls: volume slider, mute, reset to 100%, and best-effort window title labels. Click Refresh audio sessions after playback begins. This filters to the box's reported PIDs and the default multimedia playback device. Windows may combine windows into a shared session; ambiguous cross-process sessions are excluded. This is not an exact one-slider-per-window audio guarantee.

### Security controls

- Secure lock: see the normal and emergency lock behavior above. Unsaved app work can be lost.
- If lock fails, the app shows **Lock NOT verified** and the last diagnostic. Do not assume the volume is protected until a successful lock. No forced dismount or silent "locked" state. The floating strip can be obscured by exclusive fullscreen apps.
- Configurable PC-wide inactivity auto-lock, plus **Verify encryption now** in Settings. Verification checks the unlocked volume's identity/encryption and reports host Windows drive protection as a separate fact.
- Reset: exact typed confirmation DELETE MY VAULT, verified detachment first, then normal deletion of only the selected encrypted image and setup record. **Not certified secure erasure or cryptographic key destruction.** Recovered backups or copies of the image may remain decryptable with the password.

## Application isolation setup

AsterDesk's encrypted vault and internal file manager work without Sandboxie. Native apps require the separate integration.

1. Obtain Sandboxie Plus from its official site, https://sandboxie-plus.com/ . Install x64 Sandboxie Plus; the free Standard Sandbox is sufficient for this release.
2. In AsterDesk while the vault is open, go to Settings > Application isolation. If detection fails, select Sandboxie's Start.exe; SbieIni.exe must be beside it.
3. Click **Configure private box**. The dedicated box name is derived from this particular vault. Its file root (redirected app files and registry hive) is placed within the encrypted Sandbox folder. The baseline explicitly disables UsePrivacyMode, enables DropAdminRights, disables automatic recovery/deletion, and permits direct file access only to the encrypted Files folder in its checked direct-access rules.
4. Open SandMan. Verify the actual box displays Standard Sandbox, is enabled, has its file root on the vault, and has no file/registry/IPC exceptions redirecting writes outside the image. Standard Sandbox does not prohibit all host reads. This is important because a template's effective rules are not fully represented in direct queries.
5. Confirm the checkbox in AsterDesk only after that review. Use **Validate isolation settings**. If SbieIni edits fail due to permissions, review and apply the appropriate settings in SandMan instead; never bypass the failing checks.
6. Test a harmless app and disposable files before trusting the integration. AsterDesk checks selected driver-resident settings on every launch; that is not an independent isolation audit.

## Privacy boundaries and remaining limits

- A correctly configured, locked and detached BitLocker vault protects its contents at rest. The existence, location and size of the image can be visible. No promise of "uncrackable" encryption is made.
- While open, Windows can access the mounted disk and memory. Native apps are sandboxed only insofar as the actual Sandboxie configuration/driver enforces its rules. A Windows administrator, malware, kernel software or debugger may potentially access unlocked data. This is not an Android Knox-equivalent hardware enclave or a separate VM.
- Windows may retain host-side metadata and artifacts: event logs, pagefile, hibernation file, crash dumps, file-dialog history, thumbnails, audio session metadata and application integration traces. Import does not delete the original host copy; export creates an ordinary host copy. The app does not delete Windows artifacts or guarantee invisibility.
- For host-side protection at rest, use full-system-drive encryption and good device credentials. AsterDesk does not enable host-wide encryption or change group policy.
- v0.3 uses a unique per-operation or live-session status file under %LOCALAPPDATA%\AsterDesk\Operations for each elevated operation. It records storage phase/result/error text only, never a password; its own temporary files are removed after the helper returns, but a crash may leave them. The final diagnostic is held in memory and only copied explicitly. Vault setup metadata remains under %LOCALAPPDATA%\AsterDesk\vault.json.
- A crash or forced termination may leave the drive accessible. Reopen AsterDesk, choose Verify / lock stored vault, and inspect Manage BitLocker/Disk Management if needed. Avoid hibernating with the vault open. A failed operation is not a successful lock.
- The source-based build and administrator helper are not code-signed; run the supplied files only from a location you trust. The user/host is trusted while open.
- Third-party programs are not embedded into the shell, and some installers, apps, audio routes or Sandboxie templates may be incompatible. The app does not provide a separate in-shell web browser, video player or media-decoding environment.
- There is intentionally no claim of zero forensic traces or reliable physical SSD wiping. A recovered image, backup or copy can remain decryptable.

## Technical references

- Join-Path: https://learn.microsoft.com/powershell/module/microsoft.powershell.management/join-path
- BitLocker: https://learn.microsoft.com/powershell/module/bitlocker/enable-bitlocker
- Mount-DiskImage: https://learn.microsoft.com/powershell/module/storage/mount-diskimage
- Sandboxie Start CLI: https://sandboxie-plus.github.io/sandboxie-docs/Content/StartCommandLine/
- Sandboxie privacy mode: https://sandboxie-plus.github.io/sandboxie-docs/PlusContent/privacy-mode/
- Sandboxie FileRootPath: https://sandboxie-plus.github.io/sandboxie-docs/Content/FileRootPath.html
- Core Audio PID: https://learn.microsoft.com/windows/win32/api/audiopolicy/nf-audiopolicy-iaudiosessioncontrol2-getprocessid

See Windows-Acceptance-Tests.md for actual runtime acceptance steps and Source-Verification.txt for the checks that were performed in this development environment.
