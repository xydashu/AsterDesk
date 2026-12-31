using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

namespace AsterDesk {
    internal static class HostTaskbar {
        [ComImport,Guid("56FDF342-FD6D-11D0-958A-006097C9A090"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITaskbarList {
            [PreserveSig] int HrInit();
            [PreserveSig] int AddTab(IntPtr h);
            [PreserveSig] int DeleteTab(IntPtr h);
            [PreserveSig] int ActivateTab(IntPtr h);
            [PreserveSig] int SetActiveAlt(IntPtr h);
        }
        [ComImport,Guid("602D4995-B13A-429b-A66E-1935E44F4317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITaskbarList2 {
            [PreserveSig] int HrInit();
            [PreserveSig] int AddTab(IntPtr h);
            [PreserveSig] int DeleteTab(IntPtr h);
            [PreserveSig] int ActivateTab(IntPtr h);
            [PreserveSig] int SetActiveAlt(IntPtr h);
            [PreserveSig] int MarkFullscreenWindow(IntPtr h,[MarshalAs(UnmanagedType.Bool)]bool fullscreen);
        }
        public static bool MarkFullscreen(IntPtr h,bool mark){
            if(h==IntPtr.Zero)return false;
            object obj=null;
            try{
                obj=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11D0-958A-006097C9A090")));
                var task=(ITaskbarList2)obj;
                return task.HrInit()>=0&&task.MarkFullscreenWindow(h,mark)>=0;
            }catch{return false;}finally{if(obj!=null&&Marshal.IsComObject(obj))Marshal.FinalReleaseComObject(obj);}
        }
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint command);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [StructLayout(LayoutKind.Sequential)] struct WindowRect {public int Left,Top,Right,Bottom;}
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out WindowRect rect);
        [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr ReadWindowStyle(IntPtr h,int index);
        [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
        public static bool FitWorkspace(Native.PrivateWindow w,int[] ids,Point a,Point b){
            if(!Native.WindowMatches(w,ids)||GetWindow(w.Handle,4)!=IntPtr.Zero)return false;
            // Do not resize owned dialogs, fixed-size utilities or unrelated windows.
            if((ReadWindowStyle(w.Handle,-16).ToInt64()&0x00040000L)==0)return false;
            WindowRect r;if(!GetWindowRect(w.Handle,out r))return false;
            int left=(int)Math.Ceiling(a.X),top=(int)Math.Ceiling(a.Y),right=(int)Math.Floor(b.X),bottom=(int)Math.Floor(b.Y);
            if(right-left<480||bottom-top<300)return false;
            if(r.Left>=left&&r.Top>=top&&r.Right<=right&&r.Bottom<=bottom)return true;
            int width=Math.Min(right-left,Math.Max(320,r.Right-r.Left)),height=Math.Min(bottom-top,Math.Max(200,r.Bottom-r.Top));
            int x=Math.Max(left,Math.Min(right-width,r.Left)),y=Math.Max(top,Math.Min(bottom-height,r.Top));
            return SetWindowPos(w.Handle,IntPtr.Zero,x,y,width,height,0x0004|0x0010|0x4000);
        }
        public static bool Minimized(IntPtr h){return IsIconic(h);}
        public static bool SetVisible(Native.PrivateWindow w,int[] ids,bool show){
            if(!Native.WindowMatches(w,ids)||GetWindow(w.Handle,4)!=IntPtr.Zero)return false; // never manipulate owned dialogs
            object obj=null;
            try{
                obj=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11D0-958A-006097C9A090")));
                var t=(ITaskbarList)obj;if(t.HrInit()<0)return false;
                return (show?t.AddTab(w.Handle):t.DeleteTab(w.Handle))>=0;
            }catch{return false;}finally{if(obj!=null&&Marshal.IsComObject(obj))Marshal.FinalReleaseComObject(obj);}
        }
    }
    internal sealed partial class Shell {
        DispatcherTimer axysTimer;
        bool refreshActive;
        int sessionEpoch,monitorTicks,integrityFaults;
        string monitorStatus="Monitoring disabled";
        string taskbarStatus="Private windows not queried";
        List<Native.PrivateWindow> liveWindows=new List<Native.PrivateWindow>();
        Dictionary<IntPtr,Native.PrivateWindow> suppressedTabs=new Dictionary<IntPtr,Native.PrivateWindow>();
        Native.PrivateWindow fullscreenMarked;
        bool shellFullscreenMarked;
        DateTime lastFullscreenCheck;
        int[] lastPrivateIds=new int[0];
        StackPanel taskButtons;
        string taskSignature="";
        TextBlock securityLabel;
        SessionSwitchEventHandler actualSessionHandler;
        PowerModeChangedEventHandler actualPowerHandler;
        void StartAxysServices(){
            axysTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};axysTimer.Tick+=async(s,e)=>await RefreshAxys();axysTimer.Start();
            actualSessionHandler=(s,e)=>{if(e.Reason==SessionSwitchReason.SessionLock||e.Reason==SessionSwitchReason.SessionLogoff)RequestSystemLock();};
            actualPowerHandler=(s,e)=>{if(e.Mode==PowerModes.Suspend||e.Mode==PowerModes.Resume)RequestSystemLock();};
            try{SystemEvents.SessionSwitch+=actualSessionHandler;SystemEvents.PowerModeChanged+=actualPowerHandler;}catch{}
        }
        void StopAxysServices(){
            if(axysTimer!=null)axysTimer.Stop();
            try{SystemEvents.SessionSwitch-=actualSessionHandler;SystemEvents.PowerModeChanged-=actualPowerHandler;}catch{}
            ReleaseFullscreenMarks();RestoreHostTaskbar();
        }
        void RequestSystemLock(){
            try{Dispatcher.BeginInvoke(new Action(()=>{if(opened&&!busy&&prefs!=null&&prefs.AutoLockSystem)Lock(true,true);}),DispatcherPriority.Send);}catch{}
        }
        void ReleaseAxysViews(){
            ReleaseFullscreenMarks();sessionEpoch++;taskButtons=null;securityLabel=null;liveWindows.Clear();lastPrivateIds=new int[0];taskSignature="";monitorTicks=0;integrityFaults=0;
        }
        void UpdateFullscreenMarks(){
            if(!opened||busy||!fullscreen||WindowState==WindowState.Minimized){ReleaseFullscreenMarks();return;}
            if(DateTime.UtcNow-lastFullscreenCheck<TimeSpan.FromMilliseconds(400))return;lastFullscreenCheck=DateTime.UtcNow;
            if(!shellFullscreenMarked)shellFullscreenMarked=HostTaskbar.MarkFullscreen(new WindowInteropHelper(this).Handle,true);
            var foreground=GetForegroundWindow();
            var selected=liveWindows.FirstOrDefault(w=>w.Handle==foreground&&Native.WindowMatches(w,lastPrivateIds));
            if(fullscreenMarked!=null&&(selected==null||selected.Handle!=fullscreenMarked.Handle||selected.Pid!=fullscreenMarked.Pid)){
                if(Native.WindowMatches(fullscreenMarked,lastPrivateIds))HostTaskbar.MarkFullscreen(fullscreenMarked.Handle,false);
                fullscreenMarked=null;
            }
            if(selected!=null&&fullscreenMarked==null&&HostTaskbar.MarkFullscreen(selected.Handle,true))fullscreenMarked=selected;
        }
        void ReleaseFullscreenMarks(){
            if(fullscreenMarked!=null){
                if(Native.WindowMatches(fullscreenMarked,lastPrivateIds))HostTaskbar.MarkFullscreen(fullscreenMarked.Handle,false);
                fullscreenMarked=null;
            }
            if(shellFullscreenMarked){HostTaskbar.MarkFullscreen(new WindowInteropHelper(this).Handle,false);shellFullscreenMarked=false;}
        }
        void RestoreHostTaskbar(){
            if(suppressedTabs.Count==0)return;
            try{
                if(box!=null&&cfg!=null&&cfg.SandboxCreated){
                    int[] current=box.Pids();
                    foreach(var item in suppressedTabs.Values.ToArray())HostTaskbar.SetVisible(item,current,true);
                }
            }catch{}
            suppressedTabs.Clear();
        }
        async Task RefreshAxys(){
            if(refreshActive||!opened||busy||prefs==null||box==null)return;
            if(!await operationGate.WaitAsync(0))return;
            refreshActive=true;int epoch=sessionEpoch;var local=box;
            bool lockRequested=false;
            try{
                bool configured=cfg.SandboxCreated&&box.Installed;
                string mode=prefs.TamperMode??"Disabled";bool sample=mode!="Disabled"&&++monitorTicks%8==0;
                var snapshot=await Task.Run(()=>{
                    var ids=configured?local.Pids():new int[0];
                    var windows=Native.PrivateWindows(ids);
                    string integrity=null;
                    if(sample){
                        try{
                            string mark=File.ReadAllText(Path.Combine(local.C.Root,".aster-vault-id")).Trim();
                            if(mark!=local.C.VaultId)integrity="Vault identity mismatch";
                            if(configured){
                                var roots=local.Query("FileRootPath",true);
                                if(roots.Length==1&&!roots[0].TrimEnd('\\').Equals(local.C.BoxRoot.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))integrity="Sandbox root mismatch";
                                var values=local.Query("UsePrivacyMode");
                                if(values.Length==1&&!values[0].Equals(local.C.PrivacyEnhanced?"y":"n",StringComparison.OrdinalIgnoreCase))integrity="Sandbox preset mismatch";
                            }
                            if(integrity==null)integrity="No confirmed mismatch in sampled settings";
                        }catch{integrity="Sample unavailable; integrity not verified";}
                    }
                    return Tuple.Create(ids,windows,integrity);
                });
                if(epoch!=sessionEpoch||!opened||busy||prefs==null)return;
                lastPrivateIds=snapshot.Item1;liveWindows=snapshot.Item2;taskbarStatus=liveWindows.Count+" private window(s)";
                foreach(var key in suppressedTabs.Keys.ToArray())if(!Native.WindowMatches(suppressedTabs[key],lastPrivateIds))suppressedTabs.Remove(key);
                if(prefs.HideHostTaskbar||(fullscreen&&WindowState!=WindowState.Minimized&&(Native.AsterForeground()||liveWindows.Any(w=>w.Handle==GetForegroundWindow())))){
                    foreach(var w in liveWindows)if(!suppressedTabs.ContainsKey(w.Handle)&&HostTaskbar.SetVisible(w,lastPrivateIds,false))suppressedTabs[w.Handle]=w;
                }else if(suppressedTabs.Count>0)RestoreHostTaskbar();
                if(sample){
                    monitorStatus=snapshot.Item3??"No sample";
                    bool confirmed=monitorStatus.EndsWith("mismatch",StringComparison.OrdinalIgnoreCase);
                    integrityFaults=confirmed?integrityFaults+1:0;
                    if(confirmed&&state!=null)state.Text="Security: "+monitorStatus;
                    if(integrityFaults>=2&&mode=="Protective lock"){lockRequested=true;monitorStatus="Repeated confirmed mismatch; requesting protective lock";}
                }else if(mode=="Disabled"){monitorStatus="Monitoring disabled";integrityFaults=0;}
                UpdateFullscreenMarks();RefreshTaskButtons();
                if(securityLabel!=null)securityLabel.Text="Session open · "+taskbarStatus+"\nTamper monitor: "+monitorStatus;
            }catch(Exception){
                if(epoch==sessionEpoch&&opened&&!busy){taskbarStatus="Private window list unavailable";liveWindows.Clear();taskSignature="";RefreshTaskButtons();if(securityLabel!=null)securityLabel.Text=taskbarStatus;}
            }finally{refreshActive=false;operationGate.Release();}
            if(lockRequested&&opened&&!busy&&epoch==sessionEpoch){if(state!=null)state.Text="Repeated integrity mismatch · protective lock";await Lock(true,true);}
        }
        void RefreshTaskButtons(){
            if(taskButtons==null)return;
            string sig=taskbarStatus+"#"+String.Join("|",liveWindows.Select(w=>w.Handle.ToInt64()+":"+w.Pid+":"+w.Title+":"+HostTaskbar.Minimized(w.Handle)))+"#"+String.Join("|",panels.Keys.OrderBy(x=>x));
            if(sig==taskSignature)return;taskSignature=sig;taskButtons.Children.Clear();
            foreach(var w in liveWindows){
                var label=w.Title.Length>25?w.Title.Substring(0,25)+"…":w.Title;
                var btn=ActionIcon(label,"\uE7F4",async()=>await ManagePrivateWindow(w,"toggle"));
                btn.ToolTip=w.Title;btn.MaxWidth=220;btn.Height=42;btn.Background=BrushOf("#57607889");
                var menu=new ContextMenu();
                foreach(var option in new[]{"Restore","Minimise","Close"}){
                    var item=new MenuItem{Header=option};item.Click+=async(s,e)=>await ManagePrivateWindow(w,option.ToLowerInvariant());menu.Items.Add(item);
                }
                btn.ContextMenu=menu;taskButtons.Children.Add(btn);
            }
            if(liveWindows.Count==0)taskButtons.Children.Add(T(taskbarStatus,12,Muted));
        }
        async Task ManagePrivateWindow(Native.PrivateWindow w,string action){
            if(!opened||busy)return;
            if(!await operationGate.WaitAsync(0))return;
            try{
                int[] ids=await Task.Run(()=>box.Pids());
                if(!opened||busy||!Native.WindowMatches(w,ids))throw new IOException("This window no longer belongs to the private sandbox.");
                if(action=="close"){if(!Native.RequestClose(w,ids))throw new IOException("The application did not accept the close request.");return;}
                if(action=="minimise"||(action=="toggle"&&!HostTaskbar.Minimized(w.Handle)&&NativeWindowForeground(w.Handle))){Native.ShowWindowAsync(w.Handle,6);return;}
                if(fullscreen){
                    if(fullscreenMarked!=null&&Native.WindowMatches(fullscreenMarked,ids))HostTaskbar.MarkFullscreen(fullscreenMarked.Handle,false);
                    fullscreenMarked=null;
                    if(HostTaskbar.MarkFullscreen(w.Handle,true))fullscreenMarked=w;
                    if(!suppressedTabs.ContainsKey(w.Handle)&&HostTaskbar.SetVisible(w,ids,false))suppressedTabs[w.Handle]=w;
                }
                Native.ShowWindowAsync(w.Handle,9);
                if(fullscreen&&desk!=null){
                    await Task.Delay(100);
                    if(!opened||busy||desk==null||!Native.WindowMatches(w,ids))return;
                    var a=desk.PointToScreen(new Point(8,8));
                    var b=desk.PointToScreen(new Point(Math.Max(8,desk.ActualWidth-8),Math.Max(8,desk.ActualHeight-8)));
                    HostTaskbar.FitWorkspace(w,ids,a,b);
                }
                Native.SetForegroundWindow(w.Handle);
            }catch(Exception e){if(opened&&!busy)Notice(e.Message);}finally{operationGate.Release();}
        }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        static bool NativeWindowForeground(IntPtr h){return GetForegroundWindow()==h;}
        void BuildAxysTaskbar(){
            if(dock==null)return;
            dock.Children.Clear();
            var start=IconButton("Launcher",OpenLauncher,true);dock.Children.Add(start);
            dock.Children.Add(IconButton("Files",OpenFiles,true,panels.ContainsKey("Files")));
            dock.Children.Add(IconButton("Apps",OpenApps,true,panels.ContainsKey("Applications")));
            dock.Children.Add(IconButton("Mixer",OpenMixer,true,panels.ContainsKey("Volume mixer")));
            dock.Children.Add(IconButton("Settings",OpenSettings,true,panels.ContainsKey("Settings")));
            dock.Children.Add(new Border{Width=1,Height=38,Background=Edge,Margin=new Thickness(8,0,8,0)});
            taskButtons=H();dock.Children.Add(taskButtons);taskSignature="";RefreshTaskButtons();
            dock.Children.Add(IconButton("Running",OpenRunning,true,panels.ContainsKey("Running")));
        }
        void OpenLauncher(){
            if(panels.ContainsKey("Launcher")){Restore("Launcher");return;}
            var body=V();body.Children.Add(T("Applications",24,Ink,true));Gap(body,8);var search=Field("");search.ToolTip="Search Zyren and private applications";body.Children.Add(search);Gap(body,10);
            var rows=V();body.Children.Add(rows);
            Action fill=()=>{
                rows.Children.Clear();
                var actions=new List<Tuple<string,Action>>{Tuple.Create("Files",new Action(OpenFiles)),Tuple.Create("Applications",new Action(OpenApps)),Tuple.Create("Settings",new Action(OpenSettings)),Tuple.Create("Audio mixer",new Action(OpenMixer)),Tuple.Create("Firefox",new Action(async()=>await LaunchFirefox())),Tuple.Create("Add shortcut",new Action(()=>EditShortcut(null)))};
                actions.AddRange(prefs.Shortcuts.Where(x=>x!=null).Select(x=>Tuple.Create(x.Name,new Action(async()=>await LaunchCommand(x.Command)))));
                actions.AddRange(prefs.Apps.Where(x=>x!=null).Select(x=>Tuple.Create(x.Name,new Action(async()=>await Launch(x.Executable)))));
                foreach(var a in actions.Where(x=>(x.Item1??"").IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0)){
                    var button=ActionIcon(a.Item1,AppGlyph(a.Item1),()=>{ClosePanel("Launcher");a.Item2();});button.HorizontalContentAlignment=HorizontalAlignment.Left;rows.Children.Add(button);
                }
                if(rows.Children.Count==0)rows.Children.Add(T("No matching applications",13,Muted));
            };
            search.TextChanged+=(s,e)=>fill();fill();AddPanel("Launcher",Scroll(body),480,520);search.Focus();
        }
        void BuildAxysPrivacy(StackPanel body){
            body.Children.Add(T("Security overview",24,Ink,true));Gap(body,8);
            body.Children.Add(T("Storage was verified during unlock; the current session is accessible to Windows. A successful lock must verify detachment.",13,Muted));Gap(body);
            securityLabel=T("Session open · "+taskbarStatus+"\nTamper monitor: "+monitorStatus,14,Ink,true);body.Children.Add(Card(securityLabel,new Thickness(15)));
            Gap(body,12);
            var validate=T("Configuration not checked in this panel yet.",13,Muted);body.Children.Add(validate);
            body.Children.Add(B("Check current sandbox settings",async()=>{try{validate.Text="Checking…";string outcome=null;await ProtectedOperation(()=>outcome=box.Check());if(opened&&!busy)validate.Text=outcome??"Configured baseline readback passed. Isolation is not independently audited.";}catch(Exception ex){validate.Text=ex.Message;}}));
            Gap(body,18);body.Children.Add(T("Experimental Tamper Protection",19,Ink,true));Gap(body,6);
            body.Children.Add(T("Checks defined vault and sandbox identity/configuration at intervals. It does not detect arbitrary reads, all malicious processes, physical attacks or privileged interference.",13,Muted));
            var mode=Select(new[]{"Disabled","Monitor only","Protective lock"},prefs.TamperMode??"Disabled");body.Children.Add(mode);
            mode.SelectionChanged+=(s,e)=>{
                var chosen=(string)mode.SelectedItem;if(chosen==null)return;
                string prev=prefs.TamperMode??"Disabled";
                if(chosen=="Protective lock"&&MessageBox.Show(this,"Experimental monitoring may trigger false positives, interrupt applications and lose unsaved work. It cannot guarantee detection. No automatic wipe is enabled. Continue?","Experimental protection",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes){mode.SelectedItem=prev;return;}
                try{prefs.TamperMode=chosen;ShortFileWrite(()=>Store.SavePrefs(cfg,prefs));integrityFaults=0;monitorStatus="Waiting for sample";}catch(Exception ex){prefs.TamperMode=prev;Notice(ex.Message);}
            };
            body.Children.Add(B("Experimental destruction simulation",()=>{
                string result=Ask("Experimental tamper simulation","False positives could permanently destroy a vault in a real destructive system. This version only simulates destruction. Type I ACCEPT THE RISK OF PERMANENT DATA LOSS to run a fictional scenario.","");
                if(result=="I ACCEPT THE RISK OF PERMANENT DATA LOSS")Notice("Simulation: two consecutive identity/configuration mismatches → protective lock → hypothetical destruction stage. No file, protector, key or vault was changed.");
            }));
            body.Children.Add(T("Unattended destruction is not implemented. It is not safe to rely on wiping or scrambling an SSD to remove all copies.",12,Muted));
        }
    }
}
