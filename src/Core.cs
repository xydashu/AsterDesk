using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Security.Principal;
using System.Runtime.InteropServices;

namespace AsterDesk {
    internal sealed class VaultConfig {
        public VaultConfig() {}
        public string Image { get; set; }
        public string Letter { get; set; }
        public string VaultId { get; set; }
        public int SizeGB { get; set; }
        public string SandboxPath { get; set; }
        public bool PrivacyEnhanced {get;set;}
        public bool StandardConfirmed { get; set; } // Older privacy-mode confirmation is deliberately not carried over.
        public bool SandboxCreated { get; set; }
        public bool EncryptionVerified { get; set; }
        [ScriptIgnore] public string Box { get { return "Aster_" + VaultId.Substring(0, 12); } }
        [ScriptIgnore] public string Root { get { return Letter + @":\"; } }
        [ScriptIgnore] public string Files { get { return Path.Combine(Root, "Files"); } }
        [ScriptIgnore] public string BoxRoot { get { return Path.Combine(Root, "Sandbox"); } }
        [ScriptIgnore] public string Shell { get { return Path.Combine(Root, "Shell"); } }
        [ScriptIgnore] public bool Valid { get { return !String.IsNullOrWhiteSpace(Image) && Path.IsPathRooted(Image) && Path.GetExtension(Image).Equals(".vhdx", StringComparison.OrdinalIgnoreCase) && Letter != null && Letter.Length==1 && Letter[0]>='D' && Letter[0]<='Z' && VaultId != null && System.Text.RegularExpressions.Regex.IsMatch(VaultId, "^[0-9a-f]{32}$") && SizeGB>=4 && SizeGB<=256; } }
    }
    internal sealed class AppLink {
        public AppLink() {}
        public string Name { get; set; }
        public string Executable { get; set; }
    }
    internal sealed class DesktopShortcut {
        public DesktopShortcut(){Id=Guid.NewGuid().ToString("N");}
        public string Id {get;set;}
        public string Name {get;set;}
        public string Command {get;set;}
    }
    internal sealed class DesktopPrefs {
        public string Accent { get; set; }
        public bool Effects { get; set; }
        public string Wallpaper {get;set;}
        public string WallpaperFile {get;set;}
        public bool Fullscreen {get;set;}
        public bool PreviewFiles {get;set;}
        public bool ShowSeconds {get;set;}
        public int AutoLockMinutes { get; set; }
        public List<AppLink> Apps { get; set; }
        public List<DesktopShortcut> Shortcuts {get;set;}
        public Dictionary<string,double[]> IconPositions {get;set;}
        public Dictionary<string,string> DefaultApps {get;set;}
        public bool AllowCapture {get;set;}
        public bool HideHostTaskbar {get;set;}
        public bool AutoLockSystem {get;set;}
        public string TamperMode {get;set;}
        public int AnimationSpeed {get;set;}
        public bool LoginSound {get;set;}
        public int LoginSoundVolume {get;set;}
        public bool ZyrenThemeSeen {get;set;}
        public string GlassStrength {get;set;}
        public DesktopPrefs() { Accent = "#9472DB"; Effects=true; Wallpaper="Zyren"; LoginSound=true; LoginSoundVolume=35; PreviewFiles=true; AutoLockMinutes=15; Apps=new List<AppLink>(); Shortcuts=new List<DesktopShortcut>(); IconPositions=new Dictionary<string,double[]>(); DefaultApps=new Dictionary<string,string>(); AllowCapture=true; AutoLockSystem=true; TamperMode="Disabled"; AnimationSpeed=100; GlassStrength="Balanced"; }
    }
    internal static class Store {
        static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AsterDesk");
        public static readonly string ConfigFile = Path.Combine(Folder, "vault.json");
        public static VaultConfig Load() {
            if (!File.Exists(ConfigFile)) return null;
            var c = Serializer.Deserialize<VaultConfig>(File.ReadAllText(ConfigFile));
            if (c==null || !c.Valid) throw new InvalidDataException("The saved vault configuration is invalid.");
            return c;
        }
        public static void Save(VaultConfig c) {
            if (!c.Valid) throw new InvalidDataException("Invalid vault configuration.");
            Directory.CreateDirectory(Folder); AtomicWrite(ConfigFile, Serializer.Serialize(c));
        }
        public static DesktopPrefs ReadPrefs(VaultConfig c) {
            string p=Path.Combine(c.Shell,"desktop.json");
            RequireInside(c.Root,c.Shell);
            if(Directory.Exists(c.Shell)){
                var versions=Directory.GetFiles(c.Shell,"desktop-*.json").Where(f=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f),@"^desktop-[0-9]{19}-[0-9a-f]{32}\.json$")).OrderByDescending(f=>f,StringComparer.Ordinal).ToArray();
                if(versions.Length>0)p=versions[0];
            }
            if (!File.Exists(p)) return new DesktopPrefs();
            RequireInside(c.Shell,p);
            var x=Serializer.Deserialize<DesktopPrefs>(File.ReadAllText(p));
            if(x==null) return new DesktopPrefs();
            if(x.Apps==null) x.Apps=new List<AppLink>();
            if(x.Shortcuts==null) x.Shortcuts=new List<DesktopShortcut>();
            if(x.IconPositions==null)x.IconPositions=new Dictionary<string,double[]>();
            if(x.DefaultApps==null)x.DefaultApps=new Dictionary<string,string>();
            return x;
        }
        public static void SavePrefs(VaultConfig c, DesktopPrefs prefs) {
            if(!Marker(c))throw new IOException("Vault is not verified as open.");
            RequireInside(c.Root,c.Shell);
            string temp=null;
            try{
                Directory.CreateDirectory(c.Shell);
                string id=Guid.NewGuid().ToString("N");
                temp=Path.Combine(c.Shell,".desktop-"+id+".tmp");
                long generation=DateTime.UtcNow.Ticks;
                foreach(var previous in Directory.GetFiles(c.Shell,"desktop-*.json")){
                    var n=Path.GetFileName(previous);long existing;
                    if(System.Text.RegularExpressions.Regex.IsMatch(n,@"^desktop-[0-9]{19}-[0-9a-f]{32}\.json$")&&Int64.TryParse(n.Substring(8,19),out existing)&&existing<Int64.MaxValue)generation=Math.Max(generation,existing+1);
                }
                string dest=Path.Combine(c.Shell,"desktop-"+generation.ToString("D19")+"-"+id+".json");
                string data=Serializer.Serialize(prefs);
                using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    var bytes=new UTF8Encoding(false).GetBytes(data);f.Write(bytes,0,bytes.Length);f.Flush(true);
                }
                // Publish a new revision without requiring replacement rights on an older file.
                File.Move(temp,dest);temp=null;
                try{
                    foreach(var old in Directory.GetFiles(c.Shell,"desktop-*.json").Where(f=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f),@"^desktop-[0-9]{19}-[0-9a-f]{32}\.json$")).OrderByDescending(f=>f,StringComparer.Ordinal).Skip(3)){
                        RequireInside(c.Shell,old);File.Delete(old);
                    }
                }catch{}
            }catch(Exception e){throw new IOException("Could not save encrypted desktop preferences in "+c.Shell+". Existing preferences were retained. "+e.Message,e);}
            finally{if(temp!=null)try{File.Delete(temp);}catch{}}

        }
        static void AtomicWrite(string path, string data) {
            string t=path+".tmp"; File.WriteAllText(t,data,new UTF8Encoding(false));
            if(File.Exists(path)) File.Replace(t,path,null); else File.Move(t,path);
        }
        public static bool Marker(VaultConfig c) {
            try { return c != null && File.ReadAllText(Path.Combine(c.Root,".aster-vault-id")).Trim()==c.VaultId; } catch { return false; }
        }
        public static void RequireInside(string root,string dest) {
            string r=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
            string d=Path.GetFullPath(dest);
            if(!(d.TrimEnd(Path.DirectorySeparatorChar).Equals(r.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase)||d.StartsWith(r,StringComparison.OrdinalIgnoreCase))) throw new IOException("This path is outside the selected vault folder.");
            // Refuse junctions/symlinks to prevent redirection out of the enclave.
            string cur=d;
            while(cur.Length>=r.TrimEnd(Path.DirectorySeparatorChar).Length) {
                if((File.Exists(cur)||Directory.Exists(cur))&&(File.GetAttributes(cur)&FileAttributes.ReparsePoint)!=0) throw new IOException("Reparse points cannot be used in AsterDesk.");
                string parent=Path.GetDirectoryName(cur.TrimEnd(Path.DirectorySeparatorChar));
                if(String.IsNullOrEmpty(parent)||parent==cur) break;
                cur=parent;
            }
        }
    }
    internal sealed class CommandResult {
        public int Code;
        public string Output, Error;
    }
    internal sealed class StorageReport {
        public StorageReport(){Percent=-1;}
        public string Phase {get;set;}
        public string Message {get;set;}
        public string State {get;set;}
        public int Percent {get;set;}
        public bool ImageCreated {get;set;}
    }
    internal sealed class StorageResult {
        public int ExitCode;
        public bool Success;
        public StorageReport Report;
        public string Diagnostic(string operation) { return "AsterDesk v0.7.1 Zyren / "+operation+"\nPhase: "+(Report==null?"Unknown":Report.Phase)+"\nDetails: "+(Report==null?"No report":Report.Message)+"\nHelper exit code: "+(Report!=null&&Report.State=="SessionReady"?"Still running (authorized lock session)":ExitCode.ToString()); }
    }
    internal static class Native {
        public static string Quote(string arg) {
            if(arg==null) arg="";
            // MSVCRT-style quoting for arguments, including a trailing backslash.
            var sb=new StringBuilder("\""); int n=0;
            foreach(char ch in arg) {
                if(ch=='\\') { n++; continue; }
                if(ch=='"') { sb.Append('\\',n*2+1); sb.Append('"'); n=0; continue; }
                sb.Append('\\',n); n=0; sb.Append(ch);
            }
            sb.Append('\\',n*2); sb.Append('"'); return sb.ToString();
        }
        // Start.exe parses the raw Windows command line itself. Quoting whole
        // slash switches makes it treat those switches as an executable name.
        static string StartBoxSwitch(string box) {
            if(!System.Text.RegularExpressions.Regex.IsMatch(box??"","^Aster_[0-9a-f]{12}$"))
                throw new IOException("Invalid AsterDesk sandbox name.");
            return "/box:"+box;
        }
        public static string StartControlArguments(string[] args) {
            if(args.Length!=2||!args[0].StartsWith("/box:",StringComparison.Ordinal)||!new[]{"/listpids","/terminate","/reload"}.Contains(args[1]))
                throw new IOException("Unknown Sandboxie control command.");
            return StartBoxSwitch(args[0].Substring(5))+" "+args[1];
        }
        public static string StartLaunchArguments(string box,string executable,string[] parameters=null) {
            string target;
            if(executable=="run_dialog"||executable=="start_menu")target=executable;
            else {
                if(String.IsNullOrEmpty(executable)||!Path.IsPathRooted(executable)||executable.IndexOfAny(new[]{'"','\r','\n','\0'})>=0||!Path.GetExtension(executable).Equals(".exe",StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Invalid Sandboxie executable path.");
                target=Quote(executable);
            }
            if(parameters!=null&&parameters.Length>0){
                if(executable=="run_dialog"||executable=="start_menu")throw new IOException("Launch helpers do not accept additional arguments.");
                if(parameters.Any(a=>a==null||a.IndexOfAny(new[]{'\r','\n','\0'})>=0))throw new IOException("Invalid program argument.");
                target+=" "+String.Join(" ",parameters.Select(Quote));
            }
            return StartBoxSwitch(box)+" "+target;
        }
        public static CommandResult Run(string exe, params string[] args) {
            string arguments=Path.GetFileName(exe).Equals("Start.exe",StringComparison.OrdinalIgnoreCase)
                ?StartControlArguments(args):String.Join(" ",args.Select(Quote));
            using(var p=new Process()) {
                p.StartInfo=new ProcessStartInfo(exe,arguments) { UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true };
                p.Start();
                var output=p.StandardOutput.ReadToEndAsync(); var error=p.StandardError.ReadToEndAsync();
                if(!p.WaitForExit(12000)){try{p.Kill();}catch{} throw new IOException("The integration command timed out.");}
                Task.WaitAll(output,error);
                return new CommandResult{Code=p.ExitCode,Output=output.Result,Error=error.Result};
            }
        }
        // The wrapper catches parser/binding failures before Vault.ps1's own try/catch.
        static string PsLiteral(string str) { return "'" + (str??"").Replace("'","''") + "'"; }
        static StorageReport ReadStatus(string file) {
            try {
                string data;
                using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                using(var reader=new StreamReader(stream,Encoding.UTF8,true))data=reader.ReadToEnd();
                var lines=data.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
                var serializer=new JavaScriptSerializer();
                // A concurrent append may be incomplete. Read the most recent complete JSON record.
                for(int i=lines.Length-1;i>=0;i--) {
                    try { var report=serializer.Deserialize<StorageReport>(lines[i]);if(report!=null&&!String.IsNullOrEmpty(report.State))return report; }catch{}
                }
            }catch{}
            return null;
        }
        sealed class LockSession {
            public Process Helper; public string Dir, Status, Image, Letter, Id; public bool AwaitingRequest;
            public bool Matches(VaultConfig c) {return String.Equals(Image,c.Image,StringComparison.OrdinalIgnoreCase)&&Letter==c.Letter&&Id==c.VaultId;}
        }
        static LockSession session;
        static void CleanOperation(string dir) {
            if(dir==null)return;
            try{File.Delete(Path.Combine(dir,"status.jsonl"));File.Delete(Path.Combine(dir,"lock.request"));File.Delete(Path.Combine(dir,"safe-lock.request"));Directory.Delete(dir,false);}catch{}
        }
        static StorageResult LockWithSession(VaultConfig c,IProgress<StorageReport> progress,bool force) {
            var active=session;
            if(active==null)return null;
            if(!active.Matches(c))throw new IOException("The live storage helper belongs to another vault.");
            if(active.Helper.HasExited){
                var terminal=ReadStatus(active.Status);int exit=active.Helper.ExitCode;
                active.Helper.Dispose();CleanOperation(active.Dir);session=null;
                if(exit==0&&terminal!=null&&terminal.State=="Done"&&terminal.Phase=="Detached"){
                    if(progress!=null)progress.Report(terminal);
                    return new StorageResult{ExitCode=exit,Report=terminal,Success=true};
                }
                return null;
            }
            var result=new StorageResult{ExitCode=-1,Report=new StorageReport{State="Working",Phase="Locking storage",Message="Using the currently authorized vault helper.",Percent=-1}};
            if(progress!=null)progress.Report(result.Report);
            // Empty, one-purpose signal. No executable, command, image path or credentials.
            if(active.AwaitingRequest){
                string request=Path.Combine(active.Dir,force?"lock.request":"safe-lock.request");
                using(var signal=new FileStream(request,FileMode.OpenOrCreate,FileAccess.Write,FileShare.ReadWrite)){}
                active.AwaitingRequest=false;
            }
            var deadline=DateTime.UtcNow.AddSeconds(90);
            while(!active.Helper.WaitForExit(300)){
                if(DateTime.UtcNow>deadline)throw new IOException("The authorized helper has not confirmed lock yet. Retry after checking storage state.");
                var update=ReadStatus(active.Status);
                if(update!=null&&update.State!="SessionReady"){result.Report=update;if(progress!=null)progress.Report(update);}
            }
            result.ExitCode=active.Helper.ExitCode;
            var final=ReadStatus(active.Status);
            if(final!=null&&(final.State=="Done"||final.State=="Failed"))result.Report=final;
            else result.Report=new StorageReport{Phase="Locking storage",State="Failed",Message="The authorized helper exited before confirming lock.",Percent=-1};
            result.Success=result.ExitCode==0&&result.Report.State=="Done"&&result.Report.Phase=="Detached";
            active.Helper.Dispose();CleanOperation(active.Dir);session=null;
            if(progress!=null)progress.Report(result.Report);
            return result;
        }
        public static async Task<StorageResult> VaultAction(VaultConfig c,string action,IProgress<StorageReport> progress) {
            var script=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Vault.ps1");
            var exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),@"WindowsPowerShell\v1.0\powershell.exe");
            return await Task.Run(delegate {
                var result=new StorageResult{ExitCode=-1,Report=new StorageReport{Phase="Starting helper",Message="Waiting for administrator permission.",State="Working",Percent=-1}};
                string dir=null;Process launched=null;bool retained=false;
                try {
                    if(action=="Lock"||action=="SafeLock"){var reused=LockWithSession(c,progress,action=="Lock");if(reused!=null)return reused;}
                    bool keepHelper=action=="Create"||action=="Unlock"||action=="Adopt";
                    if(keepHelper&&session!=null)throw new IOException("A previous authorized session is still registered. Lock the stored vault first.");
                    if(!File.Exists(script))throw new FileNotFoundException("Vault.ps1 is missing from the extracted AsterDesk folder.");
                    if(!File.Exists(exe))throw new FileNotFoundException("Windows PowerShell 5.1 could not be found.");
                    dir=Path.Combine(Store.Folder,"Operations",Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(dir);
                    string status=Path.Combine(dir,"status.jsonl");
                    string cmd="$ErrorActionPreference='Stop'; $status="+PsLiteral(status)+"; try { & "+PsLiteral(script)
                        +" -Action "+PsLiteral(action)+" -Image "+PsLiteral(c.Image)+" -Letter "+PsLiteral(c.Letter)+" -VaultId "+PsLiteral(c.VaultId)
                        +" -SizeGB "+c.SizeGB.ToString(System.Globalization.CultureInfo.InvariantCulture)+" -StatusPath $status"
                        +(keepHelper?" -SessionOwnerPid "+Process.GetCurrentProcess().Id+" -SessionOwnerStart "+Process.GetCurrentProcess().StartTime.ToUniversalTime().Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture):"")
                        +"; exit $LASTEXITCODE } catch { "
                        +"$msg=$_.Exception.Message; $json=@{Phase='Helper startup';Message=$msg;Percent=-1;State='Failed';ImageCreated=$false}|ConvertTo-Json -Compress; "
                        +"try {[IO.File]::AppendAllText($status,($json+[Environment]::NewLine),[Text.Encoding]::UTF8)}catch{}; Write-Host $msg -ForegroundColor Red; "
                        +(action=="Lock"||action=="SafeLock"?"":"Write-Host 'Press Enter to close this helper.'; try {Read-Host|Out-Null}catch{}; ")+"exit 1 }";
                    string encoded=Convert.ToBase64String(Encoding.Unicode.GetBytes(cmd));
                    string args="-NoLogo -NoProfile -ExecutionPolicy Bypass -EncodedCommand "+encoded;
                    if(progress!=null)progress.Report(result.Report);
                    launched=Process.Start(new ProcessStartInfo(exe,args){Verb="runas",UseShellExecute=true,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory,WindowStyle=ProcessWindowStyle.Normal});
                    var p=launched; {
                        if(p==null)throw new IOException("Windows did not return a helper process.");
                        string last="";
                        bool directLock=action=="Lock"||action=="SafeLock";
                        var lockDeadline=DateTime.UtcNow.AddSeconds(90);
                        while(!p.WaitForExit(400)){
                            if(directLock&&DateTime.UtcNow>lockDeadline){
                                // Preserve the live helper and operation record; a retry must await it.
                                // Do not kill an active BitLocker operation or launch a competing force request.
                                session=new LockSession{Helper=p,Dir=dir,Status=status,Image=c.Image,Letter=c.Letter,Id=c.VaultId};
                                retained=true;
                                throw new IOException("The lock helper has not returned within 90 seconds. Lock is NOT verified. Retry verification after the helper finishes.");
                            }
                            StorageReport update=ReadStatus(status);
                            if(update==null)continue;
                            result.Report=update;
                            if(keepHelper&&update.State=="SessionReady"&&!p.HasExited){
                                session=new LockSession{Helper=p,Dir=dir,Status=status,Image=c.Image,Letter=c.Letter,Id=c.VaultId,AwaitingRequest=true};retained=true;
                                result.Success=true;result.ExitCode=-1;
                                if(progress!=null)progress.Report(update);
                                return result;
                            }
                            string key=update.State+"|"+update.Phase+"|"+update.Message+"|"+update.Percent;
                            if(last!=key&&progress!=null){last=key;progress.Report(update);}
                        }
                        result.ExitCode=p.ExitCode;
                        StorageReport final=ReadStatus(status);
                        if(final!=null)result.Report=final;
                        // The helper must report its own terminal verification in addition to its exit code.
                        if(final==null || (final.State!="Done"&&final.State!="Failed")){
                            result.Report=new StorageReport{Phase=result.Report.Phase,State="Failed",Percent=-1,Message="The helper closed before reporting completion. Last message: "+result.Report.Message,ImageCreated=result.Report.ImageCreated};
                        }
                        result.Success=result.ExitCode==0&&result.Report.State=="Done"&&(!directLock||result.Report.Phase=="Detached");
                        if(progress!=null)progress.Report(result.Report);
                    }
                } catch(System.ComponentModel.Win32Exception ex) {
                    result.Report=new StorageReport{Phase="Administrator launch",State="Failed",Percent=-1,Message=ex.NativeErrorCode==1223?"Administrator permission was cancelled. Run AsterDesk normally and accept the storage helper prompt.":ex.Message+" (Windows error "+ex.NativeErrorCode+")"};
                } catch(Exception ex) {
                    result.Report=new StorageReport{Phase="Helper launch",State="Failed",Percent=-1,Message=ex.Message};
                } finally {
                    // Only our own ephemeral per-operation files, never Windows logs or the vault.
                    if(!retained){if(launched!=null)launched.Dispose();CleanOperation(dir);}
                }
                return result;
            });
        }
        public static bool Elevated() {
            using(var self=WindowsIdentity.GetCurrent()) return new WindowsPrincipal(self).IsInRole(WindowsBuiltInRole.Administrator);
        }
        internal sealed class PrivateWindow { public IntPtr Handle;public int Pid;public string Title; }
        delegate bool EnumWindowsProc(IntPtr handle,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc fn,IntPtr data);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder text,int max);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll",SetLastError=true)] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
        public static List<PrivateWindow> PrivateWindows(IEnumerable<int> ids){
            var allowed=new HashSet<int>(ids);var windows=new List<PrivateWindow>();
            EnumWindows((h,d)=>{uint pid;GetWindowThreadProcessId(h,out pid);if(!allowed.Contains((int)pid)||!IsWindowVisible(h))return true;
                int n=GetWindowTextLength(h);if(n<1)return true;
                var text=new StringBuilder(Math.Min(n+1,1024));GetWindowText(h,text,text.Capacity);if(text.Length>0)windows.Add(new PrivateWindow{Handle=h,Pid=(int)pid,Title=text.ToString()});return true;},IntPtr.Zero);
            return windows;
        }
        public static bool WindowMatches(PrivateWindow window,IEnumerable<int> ids){
            uint pid;GetWindowThreadProcessId(window.Handle,out pid);return pid==(uint)window.Pid&&ids.Contains(window.Pid);
        }
        public static bool RequestClose(PrivateWindow w,IEnumerable<int> ids){return WindowMatches(w,ids)&&PostMessage(w.Handle,0x0010,IntPtr.Zero,IntPtr.Zero);}
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        public static bool AsterForeground(){uint pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);return pid==(uint)Process.GetCurrentProcess().Id;}
        public static void HidePrivateWindows(int[] ids){
            foreach(var w in PrivateWindows(ids))if(WindowMatches(w,ids))ShowWindowAsync(w.Handle,0);
        }
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int n);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput li);
        [DllImport("kernel32.dll")] static extern uint GetTickCount();
        [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Tick; }
        public static double IdleMinutes() {
            LastInput li=new LastInput();li.Size=(uint)Marshal.SizeOf(typeof(LastInput));
            return GetLastInputInfo(ref li)?unchecked(GetTickCount()-li.Tick)/60000.0:0;
        }
    }
    internal sealed class Sandbox {
        public VaultConfig C;
        public Sandbox(VaultConfig c) { C=c; }
        public string Locate() {
            var dirs=new[]{C.SandboxPath,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Sandboxie-Plus"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Sandboxie"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Sandboxie-Plus")};
            return dirs.FirstOrDefault(d=>!String.IsNullOrEmpty(d)&&File.Exists(Path.Combine(d,"Start.exe"))&&File.Exists(Path.Combine(d,"SbieIni.exe")));
        }
        public bool Installed {get{return Locate()!=null;}}
        CommandResult Command(string tool,params string[] args){
            string dir=Locate(); if(dir==null) throw new InvalidOperationException("Sandboxie Plus with SbieIni.exe is required.");
            var r=Native.Run(Path.Combine(dir,tool),args);
            if(r.Code!=0) throw new IOException(tool+" did not complete (code "+r.Code+").");
            return r;
        }
        public string[] Query(string setting,bool expand=false) {
            string output=Command("SbieIni.exe",expand?"queryex":"query",C.Box,setting).Output;
            return output.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(s=>s.Trim()).Where(s=>s.Length>0).ToArray();
        }
        public string Set(string setting,string value) {
            Command("SbieIni.exe","set",C.Box,setting,value);
            return String.Join("\n",Query(setting));
        }
        bool OnlyValue(string setting,string expected){var values=Query(setting);return values.Length>0&&values.All(v=>v.Equals(expected,StringComparison.OrdinalIgnoreCase));}
        public string Check() {
            var error=CheckSettings();
            if(error!=null)return error;
            if(!C.StandardConfirmed)return "Review the chosen sandbox preset in SandMan and confirm the isolation checkbox in Settings.";
            return null;
        }
        public string CheckSettings() {
            if(!Installed)return "Sandboxie Plus is not available.";
            if(!C.SandboxCreated)return "Configure the dedicated Standard Sandbox first.";
            if(!Store.Marker(C))return "Unlock the verified vault first.";
            try {
                Store.RequireInside(C.Root,C.BoxRoot);
                Store.RequireInside(C.Root,C.Files);
                var root=Query("FileRootPath",true);
                if(root.Length!=1||!root[0].TrimEnd('\\').Equals(C.BoxRoot.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))return "Sandbox storage location is not the encrypted vault.";
                if(!OnlyValue("Enabled","y")||!OnlyValue("DropAdminRights","y"))return "The dedicated box must be enabled with reduced privileges.";
                // Explicitly disable the supporter-only preset. Standard isolation is not Privacy Enhanced.
                if(C.PrivacyEnhanced?!OnlyValue("UsePrivacyMode","y"):!OnlyValue("UsePrivacyMode","n"))return "The selected isolation mode does not match the configured Sandboxie preset.";
                if(!OnlyValue("AutoRecover","n"))return "Automatic recovery must be disabled.";
                if(!OnlyValue("AutoDelete","n"))return "Automatic deletion must be disabled.";
                // Direct allow rules outside this vault are never permitted by our baseline.
                foreach(string key in new[]{"OpenFilePath","OpenPipePath","OpenKeyPath","OpenIpcPath"}) {
                    var values=Query(key);
                    foreach(var value in values) {
                        if(key=="OpenFilePath" && (value.Equals(C.Files,StringComparison.OrdinalIgnoreCase)||value.Equals(C.Files+@"\*",StringComparison.OrdinalIgnoreCase)))continue;
                        return "A direct access rule needs review: "+key+".";
                    }
                }
                return null;
            } catch(Exception e){return "Sandbox verification failed: "+e.Message;}
        }
        public void Configure() {
            if(!Store.Marker(C))throw new InvalidOperationException("The vault is not open.");
            if(!Installed)throw new InvalidOperationException("Install Sandboxie Plus first.");
            if(C.SandboxCreated && Pids().Length!=0)throw new IOException("Close running private applications before changing sandbox settings.");
            // Dedicated box name derived from this vault; do not modify any other box.
            C.StandardConfirmed=false; C.SandboxCreated=true; Store.Save(C);
            Set("Enabled","y"); Set("FileRootPath",C.BoxRoot);
            if(C.PrivacyEnhanced)Set("UsePrivacyMode","y");else Set("UsePrivacyMode","n"); Set("DropAdminRights","y"); Set("AutoRecover","n"); Set("AutoDelete","n");
            Set("OpenFilePath",C.Files+@"\*");
            Command("Start.exe","/box:"+C.Box,"/reload");
            string error=CheckSettings();
            if(error!=null)throw new IOException("Configuration was requested but not verified: "+error);
        }
        public int[] Pids() {
            string output=Command("Start.exe","/box:"+C.Box,"/listpids").Output.Trim();
            var lines=output.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).ToArray();
            int count;
            if(lines.Length==0||!Int32.TryParse(lines[0],out count)||count<0||count!=lines.Length-1) throw new IOException("Could not validate Sandboxie process list.");
            var ids=new List<int>();for(int i=1;i<lines.Length;i++){int id;if(!Int32.TryParse(lines[i],out id)||id<=0)throw new IOException("Invalid Sandboxie process list.");ids.Add(id);}
            return ids.ToArray();
        }
        public void Stop() {
            if(!C.SandboxCreated)return;
            if(!Installed) { if(C.SandboxCreated)throw new IOException("Sandboxie is unavailable; cannot verify private applications stopped."); return; }
            // Flush applications normally before resorting to targeted termination.
            int[] ids=Pids();
            if(ids.Length!=0){
                foreach(var window in Native.PrivateWindows(ids))Native.RequestClose(window,ids);
                Native.HidePrivateWindows(ids);
                var gracefulDeadline=DateTime.UtcNow.AddSeconds(2);
                while(DateTime.UtcNow<gracefulDeadline){if(Pids().Length==0)break;System.Threading.Thread.Sleep(250);}
                if(Pids().Length!=0)Command("Start.exe","/box:"+C.Box,"/terminate");
            }
            // Consecutive empty snapshots help catch late child processes and hive cleanup.
            int empty=0;
            var stopDeadline=DateTime.UtcNow.AddSeconds(8);
            while(DateTime.UtcNow<stopDeadline){
                empty=Pids().Length==0?empty+1:0;
                if(empty>=3)return;
                System.Threading.Thread.Sleep(250);
            }
            throw new IOException("Some private processes are still running or restarting.");
        }
        public void Launch(string executable) { Launch(executable,null); }
        public void Launch(string executable,string[] parameters) {
            if(!Store.Marker(C))throw new InvalidOperationException("Unlock the vault first.");
            string bad=Check(); if(bad!=null)throw new InvalidOperationException(bad);
            if(executable!="run_dialog"&&executable!="start_menu"&&(!Path.IsPathRooted(executable)||!Path.GetExtension(executable).Equals(".exe",StringComparison.OrdinalIgnoreCase)))throw new IOException("Select a valid absolute Windows executable path.");
            string tool=Path.Combine(Locate(),"Start.exe");
            // No direct host launch if validation or Sandboxie fails.
            Process.Start(new ProcessStartInfo(tool,Native.StartLaunchArguments(C.Box,executable,parameters)){UseShellExecute=false,WorkingDirectory=Locate()});
        }
    }
}
