"""Development sanity checks; NOT runtime or security tests. Requires Pygments."""
from pathlib import Path
from pygments import lex
from pygments.lexers.dotnet import CSharpLexer
from pygments.lexers.shell import PowerShellLexer
from pygments.token import Token
import xml.etree.ElementTree as ET
import re

root = Path(__file__).resolve().parents[1]
results = []
def check(name, condition):
    assert condition, name
    results.append("PASS  " + name)
for p in sorted((root / 'src').glob('*.cs')) + sorted(root.glob('*.ps1')):
    stack, errors = [], []
    pairs = {')':'(', ']':'[', '}':'{'}
    lexer = CSharpLexer() if p.suffix == '.cs' else PowerShellLexer()
    for token, value in lex(p.read_text(encoding='utf-8'), lexer):
        if token in Token.Error:
            errors.append(value)
        if token in Token.Comment or token in Token.Literal.String:
            continue
        if token in Token.Punctuation:
            for ch in value:
                if ch in '([{':
                    stack.append(ch)
                elif ch in ')]}':
                    assert stack and stack.pop() == pairs[ch], (p.name, ch)
    check(p.name + ' lexical structure and balanced punctuation', not stack and not errors)
    if p.suffix == '.cs':
        for xaml in re.findall(r'XamlReader\.Parse\(@"(.*?)"\)', p.read_text(), re.S):
            ET.fromstring(xaml.replace('""','"'))
            check(p.name + ' embedded XAML well-formed XML', True)
ET.parse(root/'app.manifest')
check('asInvoker manifest well-formed XML', 'level="asInvoker"' in (root/'app.manifest').read_text())
vault = (root/'Vault.ps1').read_text()
core = (root/'src/Core.cs').read_text()
shell = (root/'src/Shell.cs').read_text()
files = (root/'src/Explorer.cs').read_text()
check('v0.1 absent-drive regression removed', "$marker = [IO.Path]::Combine($root" in vault and 'Join-Path $root' not in vault)
check('preflight performs only checks', "'Preflight' {" in vault and "Assert-NewImage\n            Report 'Preflight passed'" in vault)
create = vault.split("'Create' {",1)[1].split("'Adopt' {",1)[0]
adopt = vault.split("'Adopt' {",1)[1].split("'Unlock' {",1)[0]
check('full-volume verified before marker', create.index('Assert-Ready') < create.index('Initialize-VaultFolders') and '[IO.FileMode]::CreateNew' in vault)
check('XTS-AES-256, protection and password checks remain', all(t in vault for t in ['EncryptionPercentage -ne 100','FullyEncrypted','XtsAes256','AutoUnlockEnabled','KeyProtectorType','Assert-Marker']))
check('native interactive encryption prompt, no plaintext password argument', "Invoke-Bde @('-on',$mount,'-em','xts_aes256','-password')" in create and '-Password "+' not in core)
check('recovery never creates, initializes, formats or encrypts', all(t not in adopt for t in ['Initialize-Disk','Format-Volume','New-Partition','Enable-BitLocker', "'-on'"]))
check('recovery verifies password and protection before registration', adopt.index('Assert-Ready') < adopt.index("Invoke-Bde @('-lock'") and adopt.index("Invoke-Bde @('-unlock'") < adopt.rindex('Assert-Ready') < adopt.index('Initialize-VaultFolders'))
check('append-only progress with concurrent readers', 'AppendAllText' in vault and 'status.jsonl' in core and 'FileShare.ReadWrite|FileShare.Delete' in core and '[IO.File]::Replace' not in vault)
check('recovery UI entry points', all(t in shell for t in ['Finish existing vault setup','Recover existing encrypted VHDX','RunStorage(cfg,"Adopt")']))
check('completion requires terminal status AND exit code', 'result.ExitCode==0&&result.Report.State=="Done"' in core)
check('helper startup exception path present', '-EncodedCommand' in core and "Phase='Helper startup'" in core and 'ReadStatus(status)' in core)
check('diagnostic phase and error available in UI', all(t in shell for t in ['View / copy storage report','RunStorage','progressPhase','result.Report.Message','Check prerequisites']))
check('lock waits for operations and requires detachment', all(t in shell for t in ['operationGate.WaitAsync','box.Stop()','!result.Success||Store.Marker(cfg)','Lock NOT verified']) and 'Dismount-DiskImage' in vault and vault.count('-ForceDismount')==1 and 'if ($Force)' in vault)
check('app isolation prerequisites retained', all(t in core for t in ['UsePrivacyMode','DropAdminRights','FileRootPath','/listpids','/terminate','AutoRecover','OpenFilePath']))
check('native window membership guard', 'WindowMatches' in core and 'ids.Contains(window.Pid)' in core)
check('file operations avoid host launch and preserve explicit export', all(t in files for t in ['DataFormats.FileDrop','RequireInside','ProtectedOperation','Export creates an unencrypted copy','await Launch(f.Path)','File.Move(tmp,target)']))
check('bounded previews stay in-app', 'BitmapCacheOption.OnLoad' in files and '32768L' in files and 'DecodePixelWidth' in files)
check('appearance changes persisted to vault', all(t in shell for t in ['ToggleFullscreen','SetAccent','ReflowPanels','WallpaperFile','Store.SavePrefs']))
check('audio session isolation retained', 'Audio.GetSessions(privatePids)' in shell and 'allowed.Contains((int)pid)' in (root/'src/Audio.cs').read_text())
check('Windows launcher performs actual PowerShell parse check', 'Verify-Source.ps1' in (root/'Build.cmd').read_text() and 'Parser]::ParseFile' in (root/'Verify-Source.ps1').read_text())
glass = (root/'src/Glass.cs').read_text()
lock = shell.split('async Task Lock(bool closeAfter',1)[1].split('async void ConfirmLock',1)[0]
broker = vault.split('function Complete-Open',1)[1].split("try {\n    Report 'Initializing'",1)[0]
check('immediate path hides before constructing busy UI or waiting', lock.index('Hide();') < lock.index('Busy(') < lock.index('await operationGate.WaitAsync()'))
check('failed hidden exit restores a warning window', 'Lock NOT verified' in lock and 'if(!IsVisible){Show();' in lock)
check('upper bar asks confirmation; corner and floating quick lock do not', 'MessageBoxResult.Yes)await Lock(true)' in shell and 'hotCorner.PreviewMouseLeftButtonDown' in shell and 'await Lock(true,true)' in shell)
check('foreground-driven floating widget and corner removed on lock', 'Native.AsterForeground()' in shell and 'lockStrip.Hide()' in shell and 'hotCorner.Close()' in shell and 'CloseStrip();' in lock)
check('drag handler installed for both top bars and excludes controls', shell.count('HookWindowDrag(top)')==2 and 'DragMove()' in glass and 'node is ButtonBase' in glass)
check('live session recognizes only an empty lock signal, checks owner identity', "'lock.request'" in broker and '[IO.File]::Exists($request)' in broker and '$owner.StartTime.ToUniversalTime().Ticks' in broker and 'Lock-Aster' in broker and 'Get-Content' not in broker and 'Invoke-Expression' not in broker)
check('lock uses live helper before runas fallback and still checks terminal status', core.index('if(action=="Lock"||action=="SafeLock"){var reused=LockWithSession') < core.index('Verb="runas"') and 'active.Helper.ExitCode' in core and 'result.Success=result.ExitCode==0&&result.Report.State=="Done"' in core)
check('no persistent privileged service or task', all(x not in vault+core for x in ['Register-ScheduledTask','New-Service','schtasks.exe']))
check('glass icon dock and category file icons', 'AppGlyph' in glass and 'Segoe MDL2 Assets' in glass and 'ScaleTransform' in glass and 'FileGlyph' in files and 'FileTint' in files)
check('Sandboxie Start.exe uses raw validated box switches and control verbs', 'StartControlArguments(args):String.Join(" ",args.Select(Quote))' in core and 'return StartBoxSwitch(args[0].Substring(5))+" "+args[1]' in core and '^Aster_[0-9a-f]{12}$' in core)
check('all sandbox control commands target the dedicated box', all('Command("Start.exe","/box:"+C.Box,"'+verb+'")' in core for verb in ['/reload','/listpids','/terminate']))
check('launch uses raw box switch and quotes only executable path', 'Native.StartLaunchArguments(C.Box,executable,parameters)' in core and 'target=Quote(executable)' in core and 'target=executable' in core and 'Native.Quote("/box:"+C.Box)' not in core)
check('free mode disables privacy preset; paid requires explicit mode selection', 'if(C.PrivacyEnhanced)Set("UsePrivacyMode","y");else Set("UsePrivacyMode","n")' in core and 'OnlyValue("UsePrivacyMode","n")' in core and 'OnlyValue("UsePrivacyMode","y")' in core)
check('free-mode launch still checks root, marker and reduced rights', all(t in core for t in ['var error=CheckSettings()','Store.RequireInside(C.Root,C.BoxRoot)','Store.Marker(C)','OnlyValue("DropAdminRights","y")','Query("FileRootPath",true)','C.BoxRoot.TrimEnd']))
check('automatic recovery/deletion and direct-write checks retained', all(t in core for t in ['OnlyValue("AutoRecover","n")','OnlyValue("AutoDelete","n")','OpenFilePath','OpenPipePath','OpenKeyPath','OpenIpcPath']))
check('configuration readback and new review confirmation mandatory', 'string error=CheckSettings();' in core and 'if(!C.StandardConfirmed)' in core and 'C.StandardConfirmed=false; C.SandboxCreated=true' in core and 'PrivacyConfirmed' not in core and 'cfg.StandardConfirmed' in shell)
check('user-facing free mode warning', 'Standard Sandbox (free)' in shell and 'Windows may retain traces' in shell and 'I reviewed the selected Sandboxie preset' in shell)
ops=(root/'src/FileOperations.cs').read_text()
shortcuts=(root/'src/Shortcuts.cs').read_text()
check('Explorer details/icon modes and multi-select', all(t in files for t in ['new ListView','new GridView','SelectionMode.Extended','Large icons','GridViewColumn','address.KeyDown']))
check('vault-only clipboard and drag token; no host file drag payload', all(t in files for t in ['privateClipboard=selected()','privateClipboardCut','DragDrop.DoDragDrop(list,new DataObject(dragFormat,dragToken)','DragDropKeyStates.ControlKey','own(e.Data)']) and 'ClearPrivateClipboard()' in shell and 'Clipboard.SetFileDropList' not in files)
check('transfer supports files and folders, rejects reparse and descendant moves, no overwrite', all(t in ops for t in ['CopyTree','Directory.Move','File.Move','FileAttributes.ReparsePoint','SameOrBelow(destination,source)','File.Exists(target)||Directory.Exists(target)','if(move&&!internalSource)']))
check('overwrite deletion performs four logical passes before delete, flushes, validates hardlinks and path', all(t in ops for t in ['pass<=4','rng.GetBytes(buffer)','stream.Flush(true)','FileShare.None','FileOptions.WriteThrough','info.Links!=1','Store.RequireInside(scope,path)']) and ops.index('stream.Flush(true)')<ops.rindex('File.Delete(path)'))
check('overwrite deletion explicit confirmation and no recursive user-folder deletion', 'OverwriteFourPasses(scope,f.Path' in files and 'NOT a guarantee against SSD' in files and 'Directory.Delete(f.Path,false)' in files)
check('desktop shortcut command is parsed and target always passed to dedicated sandbox', 'CommandLineToArgvW' in shortcuts and 'box.Launch(parts[0],parts.Skip(1).ToArray())' in shortcuts and 'StartBoxSwitch(box)+" "+target' in core and 'parameters.Select(Quote)' in core and 'Process.Start' not in shortcuts)
check('desktop shortcuts stored in encrypted preferences, editable and double-clickable', all(t in shortcuts for t in ['Store.SavePrefs(cfg,prefs)','MouseDoubleClick','Edit shortcut','Remove shortcut','New sandbox shortcut']) and 'List<DesktopShortcut> Shortcuts' in core)
check('Firefox launch uses dedicated encrypted profile', 'Path.Combine(cfg.Files,"FirefoxProfile")' in shortcuts and 'box.Launch(exe,new[]{"-new-instance","-profile",profile})' in shortcuts and 'LaunchFirefox()' in shell)
aurora=(root/'src/AuroraGlass.cs').read_text()
apps=(root/'src/AuroraApps.cs').read_text()
archives=(root/'src/Archives.cs').read_text()
check('preference revisions avoid replacing the legacy desktop.json and stay inside verified vault', 'desktop.json' in core and 'desktop-' in core and 'File.Move(temp,dest)' in core and 'f.Flush(true)' in core and 'RequireInside(c.Root,c.Shell)' in core)
check('desktop icon drag coordinates are persisted and clamped', all(t in shortcuts for t in ['PreviewMouseMove','PreviewMouseLeftButtonUp','prefs.IconPositions','Canvas.SetLeft','Canvas.SetTop','Store.SavePrefs(cfg,prefs)']))
check('shortcut mutations roll back on save errors', 'item.Name=oldName;item.Command=oldCommand' in shortcuts and 'prefs.Shortcuts.Remove(item)' in shortcuts)
check('EXE context shortcuts and sandbox drive path conversion', 'Create desktop shortcut' in files and 'CreateShortcutForExe(f.Path,readOnly)' in files and 'SandboxLogicalExecutable' in apps)
check('ZIP extraction validated before writes with bounded bytes and exclusive files', all(t in archives for t in ['pieces.Any(p=>!ValidLeaf(p))','MaxArchiveEntries','budget-total','FileMode.CreateNew','entry.Length-written','budget-actual','Store.RequireInside(stage,dest)','Directory.Move(stage,target)']))
check('ZIP compression refuses reparse and destination inside selected folder', 'FileAttributes.ReparsePoint' in archives and 'ArchiveAdd(zip' in archives and 'target.StartsWith(path.TrimEnd' in archives and 'File.Move(temp,target)' in archives)
check('both archive commands reachable via Explorer', all(t in files for t in ['Compress to ZIP','Extract ZIP','await ProtectedOperation(()=>CreateZip','await ProtectedOperation(()=>ExtractZip']))
check('file association preferences route to sandbox only', 'box.Launch(exe,new[]{path})' in apps and 'ProtectedOperation' in apps and 'Store.RequireInside(cfg.Files,path)' in apps and 'Process.Start' not in apps)
check('category defaults and per-extension overrides stay in preferences', 'prefs.DefaultApps.TryGetValue(ext' in apps and 'AppCategory(path)' in apps and 'SetDefaultApp(ext,exe)' in apps and 'BuildDefaultApps(page("Default apps"))' in shell)
check('capture allowed by default, persisted and applied with checked affinity', 'AllowCapture=true' in core and 'SetWindowDisplayAffinity' in aurora and 'GetWindowDisplayAffinity' in aurora and 'requested=allow?0u:1u' in aurora and 'SetCapturePreference' in shell)
check('rounded panel clips and actual in-memory wallpaper sampling', 'new RectangleGeometry(new Rect(0,0,b.ActualWidth,b.ActualHeight),radius,radius)' in aurora and 'BlurAxis(pixels,scratch' in aurora and 'bitmap.CopyPixels' in aurora and 'ClipRounded(dp.Border,18)' in shell and 'Frost(dockCard)' in shell)
check('settings categorized and capture scope explicitly limited', all(t in shell for t in ['page("Appearance")','page("Privacy & lock")','page("Applications")','page("Storage")','Native apps such as Firefox and VLC']))
check('dedicated Firefox profile writes managed encrypted download defaults', 'EnsureFirefoxDownloads(profile)' in shortcuts and 'Path.Combine(cfg.Files,"Downloads")' in shortcuts and 'browser.download.dir' in shortcuts and 'File.AppendAllText(userJs' in shortcuts)
check('release build includes built-in ZIP assembly and version marker', 'System.IO.Compression.dll' in (root/'Build.cmd').read_text() and 'v0.7.1' in (root/'Start-AsterDesk.cmd').read_text())
onboarding=(root/'src/AxysOnboarding.cs').read_text()
axys=(root/'src/AxysDesktop.cs').read_text()
discovery=(root/'src/AxysApps.cs').read_text()
check('mandatory versioned disclaimer before first setup', 'if(!DisclaimerAccepted())ShowDisclaimer();else ShowGate()' in onboarding and 'next.IsEnabled=false' in onboarding and 'accept.IsChecked==true' in onboarding)
check('existing vault tutorial is non-destructive and individually skippable', all(x in onboarding for x in ['existing vault configuration','Skip step','Replay guided tutorial','The guide does not change existing storage','No real storage action was performed']) and 'VaultAction' not in onboarding and 'File.Delete' not in onboarding)
check('lock uses single forced or safe attempt, then verifies detachment', 'attempt -le 6' not in vault.split('function Lock-Aster',1)[1].split('function Complete-Open',1)[0] and vault.count('-ForceDismount')==1 and 'if ($Force)' in vault)
check('failed locks do not pause for console input', "$Action -notin @('Lock','SafeLock') -and $failurePhase -notin" in vault and 'action=="Lock"||action=="SafeLock"?"":"Write-Host' in core)
check('UI hide precedes releasing private resources and lock request', lock.index('Hide();')<lock.index('ReleaseAxysViews()')<lock.index('RunStorage(cfg,"Lock")'))
check('sandbox process stop failures remain visible even after detached result', 'stopWarning' in lock and 'Vault detached, but private app termination could not be verified' in lock)
check('optional session/suspend lock', 'SessionSwitchReason.SessionLock' in axys and 'PowerModes.Suspend' in axys and 'prefs.AutoLockSystem' in axys)
check('taskbar actions verify box membership and never reparent', 'Native.WindowMatches(w,ids)' in axys and 'HostTaskbar.SetVisible' in axys and 'SetParent' not in axys and 'TaskbarList' in axys)
check('taskbar polling does not race lock operations', 'operationGate.WaitAsync(0)' in axys and 'epoch!=sessionEpoch' in axys and 'operationGate.Release()' in axys)
check('tamper detection requires repeated confirmed mismatch; no destruction path', 'integrityFaults>=2' in axys and 'mode=="Protective lock"' in axys and 'await Lock(true,true)' in axys and 'Experimental destruction simulation' in axys and 'File.Delete' not in axys)
check('app finder bounded to vault contents and explicit shortcut action', 'ScanExecutables(cfg.BoxRoot' in discovery and 'visited>=8000' in discovery and 'CreateShortcutForExe(f,true)' in discovery)
check('Tor and Mullvad executables not automatically treated as ordinary Firefox', 'IsOrdinaryFirefox' in shortcuts and 'EndsWith(@"\\Mozilla Firefox"' in shortcuts)
check('native PE resource icon loading avoids vault files', 'if(File.Exists(redirected))return;' in glass and 'exe.StartsWith(cfg.Root' in glass)
check('built-in editor writes a new private copy only', 'OpenInternalViewer' in discovery and 'FileMode.CreateNew' in discovery and 'Store.RequireInside(cfg.Files,dest)' in discovery)
zyren=(root/'src/ZyrenExperience.cs').read_text()
check('Zyren normal lock selects force after verified shutdown, safe route remains non-forced', vault.count("'-ForceDismount'")==1 and "if ($Force)" in vault and "'Lock' { Lock-Aster -Force }" in vault and "'SafeLock' { Lock-Aster }" in vault and 'if ([IO.File]::Exists($request) -and -not [IO.File]::Exists($safeRequest)) { Lock-Aster -Force } else { Lock-Aster }' in broker)
check('forced lock not requested when app termination unverified; no advanced detour', 'stopWarning==null?await RunStorage(cfg,"Lock"):await RunStorage(cfg,"SafeLock")' in lock and 'ConfirmForceLock' not in shell and 'Advanced: force lock' not in shell and 'Exit without verified lock' in shell)
check('live helper is signaled once, no competing lock on timeout', 'if(active.AwaitingRequest)' in core and 'active.AwaitingRequest=false' in core and 'force?"lock.request":"safe-lock.request"' in core and 'AwaitingRequest=true' in core)
check('graceful close and stable empty process list before storage lock', 'Native.RequestClose(window,ids)' in core and 'if(empty>=3)return' in core and 'Set-Location -LiteralPath $env:SystemRoot' in vault)
check('fullscreen uses taskbar marking and restores only verified native windows', 'ITaskbarList2' in axys and 'MarkFullscreenWindow' in axys and 'Native.WindowMatches(fullscreenMarked,lastPrivateIds)' in axys and 'ReleaseFullscreenMarks()' in shell and 'SetParent' not in axys)
check('workspace fit is scoped to verified resizable unowned private windows', 'FitWorkspace(w,ids,a,b)' in axys and 'ReadWindowStyle(w.Handle,-16)' in axys and 'GetWindow(w.Handle,4)!=IntPtr.Zero' in axys)
check('Zyren theme preserves nonstock previous preferences', '#9472DB' in core and 'prefs.Wallpaper=="Axys"' in shell and 'ZyrenThemeSeen' in shell)
check('staged reveal respects system reduced motion', 'SystemParameters.ClientAreaAnimation' in zyren and 'RevealZyren(topCard,desk,dockCard)' in shell)
check('login asset exists and playback only on verified open or preview', (root/'assets/zyren-login.wav').stat().st_size>1000 and 'PlayZyrenLogin();' in shell and 'if(!opened||busy||prefs==null' in zyren and 'StopZyrenLogin();' in lock)
check('new mandatory disclaimer and non-destructive lock rehearsal', 'zyren-disclaimer-v3.txt' in onboarding and 'accepted-v3' in onboarding and 'No real storage action was performed' in onboarding)
check('release packages audio asset in CI', 'assets/' in (root/'.github/workflows/windows-ci.yml').read_text())
check('fresh lock helper timeout retains in-flight helper and guards terminal detachment', 'directLock&&DateTime.UtcNow>lockDeadline' in core and 'retained=true' in core and '(!directLock||result.Report.Phase=="Detached")' in core)
check('glass samples only wallpaper and isolated icon canvas', 'new VisualBrush(shortcutGrid)' in aurora and 'InvalidateFrostScene()' in shortcuts and 'new VisualBrush(root)' not in aurora)
brand=(root/'src/AsterBrand.cs').read_text()
build=(root/'Build.cmd').read_text()
check('permanent executable icon, embedded WPF icon and stable taskbar identity', '/win32icon:' in build and '/resource:' in build and 'AsterDesk.BrandIcon.png' in build and 'ShowInTaskbar=true' in brand and 'Icon=AsterIdentity.Icon' in brand and 'SetCurrentProcessExplicitAppUserModelID("AsterDesk.Desktop")' in brand)
check('permanent brand displayed in startup and gate, release codename separate', 'AsterMark(100)' in onboarding and 'AsterMark(76)' in shell and 'BrandHeader("AsterDesk")' in shell)
check('opaque custom window frame removes DWM glass inset and updates resize hit borders', 'GlassFrameThickness=new Thickness(0)' in brand and 'WindowChrome.SetWindowChrome(this,asterChrome)' in brand and 'UseAeroCaptionButtons=false' in brand and 'UpdateAsterChrome()' in shell and 'ResizeMode.CanResizeWithGrip' not in shell)
check('wallpaper clipped to fixed scene bounds and gate uses a contrast surface', 'ClipGeometry=area' in shell and 'Viewbox=new Rect(0,0,1600,1000)' in shell and 'gateCard.Background=BrushOf("#EB1B1629")' in shell)
check('force risk in mandatory acknowledgement and privacy settings', 'forced BitLocker dismount' in onboarding and 'corrupt files' in onboarding and 'Default: forced lock' in shell)
check('release candidate icon assets are present', (root/'assets/asterdesk.ico').stat().st_size>1024 and (root/'assets/asterdesk.png').stat().st_size>1024)
print('\n'.join(results))
print(f'\n{len(results)} source checks passed.')
print('LIMIT: Linux static checks only. No actual C# compile, Windows PowerShell execution, WPF rendering, VHDX/BitLocker operations, Sandboxie, audio or forensic security test.')
