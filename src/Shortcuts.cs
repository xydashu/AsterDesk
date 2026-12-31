using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Text;
using System.Web.Script.Serialization;

namespace AsterDesk {
    internal sealed partial class Shell {
        Canvas shortcutGrid;
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern IntPtr CommandLineToArgvW(string command,out int argc);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr ptr);
        static string[] ParseProgramCommand(string raw) {
            if(String.IsNullOrWhiteSpace(raw)||raw.Length>12000||raw.IndexOfAny(new[]{'\r','\n','\0'})>=0)
                throw new IOException("Enter one executable command, including any arguments, on a single line.");
            int count;var memory=CommandLineToArgvW(raw.Trim(),out count);
            if(memory==IntPtr.Zero)throw new IOException("Couldn't parse the program command.");
            try {
                if(count<1||count>256)throw new IOException("Invalid number of program arguments.");
                var parts=new string[count];for(int i=0;i<count;i++)parts[i]=Marshal.PtrToStringUni(Marshal.ReadIntPtr(memory,i*IntPtr.Size));
                if(String.IsNullOrEmpty(parts[0])||!Path.IsPathRooted(parts[0])||!Path.GetExtension(parts[0]).Equals(".exe",StringComparison.OrdinalIgnoreCase)||Path.GetFileName(parts[0]).Equals("Start.exe",StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Paste the absolute program EXE path (quoted if it has spaces) and arguments, not a Sandboxie Start.exe wrapper or shell command.");
                Native.StartLaunchArguments("Aster_000000000000",parts[0],parts.Skip(1).ToArray());
                return parts;
            }finally{LocalFree(memory);}
        }
        static bool IsOrdinaryFirefox(string path){
            return Path.GetFileName(path).Equals("firefox.exe",StringComparison.OrdinalIgnoreCase)&&
                (Path.GetDirectoryName(path)??"").TrimEnd('\\').EndsWith(@"\Mozilla Firefox",StringComparison.OrdinalIgnoreCase);
        }
        async Task LaunchCommand(string command) {
            if(!opened||busy)return;
            try {
                var parts=ParseProgramCommand(command);
                if(parts.Length==1&&IsOrdinaryFirefox(parts[0]))parts=new[]{parts[0],"-new-instance","-profile",Path.Combine(cfg.Files,"FirefoxProfile")};
                state.Text="Checking application sandbox…";
                await ProtectedOperation(()=>{
                    if(IsOrdinaryFirefox(parts[0])){
                        int profileIndex=Array.FindIndex(parts,p=>p.Equals("-profile",StringComparison.OrdinalIgnoreCase));
                        if(profileIndex>=0&&profileIndex+1<parts.Length&&String.Equals(parts[profileIndex+1],Path.Combine(cfg.Files,"FirefoxProfile"),StringComparison.OrdinalIgnoreCase)){
                            string error=box.Check();if(error!=null)throw new IOException(error);
                            EnsureFirefoxDownloads(parts[profileIndex+1]);
                        }
                    }
                    box.Launch(parts[0],parts.Skip(1).ToArray());
                });
                if(opened&&!busy)state.Text="Sandbox launch requested · vault open";
            } catch(Exception e){if(opened&&!busy){state.Text="Application launch blocked";Notice(e.Message);}}
        }
        async Task LaunchFirefox(){
            if(!opened||busy)return;
            try {
                if(!box.Installed){Notice("Install and configure Sandboxie Plus first.");OpenSettings();return;}
                var candidates=new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Mozilla Firefox\firefox.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),@"Mozilla Firefox\firefox.exe")};
                var exe=candidates.FirstOrDefault(File.Exists);
                if(exe==null){Notice("Install Firefox on Windows or add a shortcut for a sandbox-installed Firefox executable.");return;}
                var profile=Path.Combine(cfg.Files,"FirefoxProfile");
                await ProtectedOperation(()=>{
                    string bad=box.Check();if(bad!=null)throw new IOException(bad);
                    Store.RequireInside(cfg.Files,profile);Directory.CreateDirectory(profile);EnsureFirefoxDownloads(profile);
                    box.Launch(exe,new[]{"-new-instance","-profile",profile});
                });
                if(opened&&!busy)state.Text="Firefox launch requested · encrypted profile";
            }catch(Exception e){if(opened&&!busy)Notice(e.Message);}
        }
        void EnsureFirefoxDownloads(string profile){
            string downloads=Path.Combine(cfg.Files,"Downloads"),userJs=Path.Combine(profile,"user.js");
            Store.RequireInside(cfg.Files,profile);Store.RequireInside(cfg.Files,downloads);Store.RequireInside(cfg.Files,userJs);
            Directory.CreateDirectory(profile);Directory.CreateDirectory(downloads);
            string block="// AsterDesk managed download defaults"+Environment.NewLine+
                "user_pref(\"browser.download.folderList\", 2);"+Environment.NewLine+
                "user_pref(\"browser.download.dir\", "+new JavaScriptSerializer().Serialize(downloads)+");"+Environment.NewLine+
                "user_pref(\"browser.download.useDownloadDir\", true);"+Environment.NewLine;
            if(File.Exists(userJs)&&new FileInfo(userJs).Length>1024*1024)throw new IOException("Firefox user.js is unusually large. Review it within Private files before continuing.");
            string existing=File.Exists(userJs)?File.ReadAllText(userJs):"";
            // Do not replace existing profile configuration. Append managed defaults if absent.
            if(!existing.Contains(block))File.AppendAllText(userJs,Environment.NewLine+block,new UTF8Encoding(false));
        }
        void BuildDesktopShortcuts(){
            if(desk==null)return;
            shortcutGrid=new Canvas();
            var surface=desk;var layer=shortcutGrid;surface.Children.Add(layer);
            surface.SizeChanged+=(s,e)=>{layer.Width=surface.ActualWidth;layer.Height=surface.ActualHeight;RepositionIcons();};
            var menu=new ContextMenu();var item=new MenuItem{Header="New sandbox shortcut…"};item.Click+=(s,e)=>EditShortcut(null);menu.Items.Add(item);
            var reset=new MenuItem{Header="Reset icon arrangement"};reset.Click+=(s,e)=>{try{var old=prefs.IconPositions;prefs.IconPositions=new System.Collections.Generic.Dictionary<string,double[]>();try{ShortFileWrite(()=>Store.SavePrefs(cfg,prefs));}catch{prefs.IconPositions=old;throw;}RepositionIcons();}catch(Exception ex){Notice(ex.Message);}};menu.Items.Add(reset);desk.ContextMenu=menu;
            RefreshDesktopShortcuts();
        }
        void RepositionIcons(){
            if(shortcutGrid==null||prefs==null||desk==null)return;
            int index=0;double w=desk.ActualWidth,h=desk.ActualHeight;
            int rows=Math.Max(1,(int)((h-20)/100));
            foreach(Button b in shortcutGrid.Children){
                string key=(string)b.Tag;double[] pos;
                if(!prefs.IconPositions.TryGetValue(key,out pos)||pos==null||pos.Length!=2||pos.Any(v=>Double.IsNaN(v)||Double.IsInfinity(v)))pos=new[]{16.0+index/rows*104,12.0+index%rows*100};
                Canvas.SetLeft(b,Math.Max(0,Math.Min(Math.Max(0,w-100),pos[0])));
                Canvas.SetTop(b,Math.Max(0,Math.Min(Math.Max(0,h-92),pos[1])));index++;
            }
            InvalidateFrostScene();
        }
        Button DesktopIcon(string key,string label,Action action,bool doubleClick){
            bool moved=false,armed=false;Point origin=new Point(),start=new Point();
            var b=IconButton(label,()=>{if(!moved&&!doubleClick)action();});b.Tag=key;
            b.PreviewMouseLeftButtonDown+=(s,e)=>{if(!opened||busy)return;armed=true;moved=false;start=e.GetPosition(desk);origin=new Point(Canvas.GetLeft(b),Canvas.GetTop(b));};
            b.PreviewMouseMove+=(s,e)=>{
                if(!armed||e.LeftButton!=MouseButtonState.Pressed||busy)return;
                var pt=e.GetPosition(desk);if(!moved&&Math.Abs(pt.X-start.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(pt.Y-start.Y)<SystemParameters.MinimumVerticalDragDistance)return;
                moved=true;b.CaptureMouse();Panel.SetZIndex(b,1);
                Canvas.SetLeft(b,Math.Max(0,Math.Min(Math.Max(0,desk.ActualWidth-100),origin.X+pt.X-start.X)));
                Canvas.SetTop(b,Math.Max(0,Math.Min(Math.Max(0,desk.ActualHeight-92),origin.Y+pt.Y-start.Y)));e.Handled=true;
            };
            b.PreviewMouseLeftButtonUp+=(s,e)=>{
                armed=false;if(!moved)return;Panel.SetZIndex(b,0);
                double[] old;bool had=prefs.IconPositions.TryGetValue(key,out old);
                try{prefs.IconPositions[key]=new[]{Canvas.GetLeft(b),Canvas.GetTop(b)};ShortFileWrite(()=>Store.SavePrefs(cfg,prefs));}
                catch(Exception ex){if(had)prefs.IconPositions[key]=old;else prefs.IconPositions.Remove(key);RepositionIcons();Notice(ex.Message);}
                InvalidateFrostScene();
                // Let Button release its own mouse capture; its click action ignores the drag.
            };
            if(doubleClick)b.MouseDoubleClick+=(s,e)=>{if(!moved){e.Handled=true;action();}};
            return b;
        }
        void RefreshDesktopShortcuts(){
            if(shortcutGrid==null||prefs==null)return;
            shortcutGrid.Children.Clear();
            shortcutGrid.Children.Add(DesktopIcon("builtin-files","Files",OpenFiles,false));
            shortcutGrid.Children.Add(DesktopIcon("builtin-apps","Applications",OpenApps,false));
            shortcutGrid.Children.Add(DesktopIcon("builtin-mixer","Volume mixer",OpenMixer,false));
            shortcutGrid.Children.Add(DesktopIcon("builtin-settings","Settings",OpenSettings,false));
            shortcutGrid.Children.Add(DesktopIcon("builtin-add","+ Shortcut",()=>EditShortcut(null),false));
            foreach(var shortcut in prefs.Shortcuts.Where(x=>x!=null&&!String.IsNullOrWhiteSpace(x.Name)).ToList()){
                if(String.IsNullOrEmpty(shortcut.Id))shortcut.Id=Guid.NewGuid().ToString("N");
                var b=DesktopIcon("shortcut-"+shortcut.Id,shortcut.Name,async()=>await LaunchCommand(shortcut.Command),true);b.ToolTip="Double-click to launch in the Aster sandbox. Drag to reposition.";
                ApplyShortcutIcon(b,shortcut.Command);
                var menu=new ContextMenu();
                var launch=new MenuItem{Header="Open"};launch.Click+=async(s,e)=>await LaunchCommand(shortcut.Command);menu.Items.Add(launch);
                var edit=new MenuItem{Header="Edit shortcut"};edit.Click+=(s,e)=>EditShortcut(shortcut);menu.Items.Add(edit);
                var remove=new MenuItem{Header="Remove shortcut"};remove.Click+=(s,e)=>{if(!opened||busy)return;try{int index=prefs.Shortcuts.IndexOf(shortcut);prefs.Shortcuts.Remove(shortcut);try{ShortFileWrite(()=>Store.SavePrefs(cfg,prefs));}catch{prefs.Shortcuts.Insert(index,shortcut);throw;}RefreshDesktopShortcuts();}catch(Exception ex){Notice(ex.Message);}};menu.Items.Add(remove);
                b.ContextMenu=menu;shortcutGrid.Children.Add(b);
            }
            RepositionIcons();
        }
        void CreateShortcutForExe(string exe,bool applicationData=false){
            if(!opened||busy)return;
            Store.RequireInside(applicationData?cfg.BoxRoot:cfg.Files,exe);
            if(applicationData)exe=SandboxLogicalExecutable(exe);
            string name=Path.GetFileNameWithoutExtension(exe);
            SaveShortcut(null,name.Length>45?name.Substring(0,45):name,Native.Quote(exe));
        }
        void SaveShortcut(DesktopShortcut existing,string name,string command){
            ParseProgramCommand(command);
            if(existing==null&&prefs.Shortcuts.Count>=60)throw new IOException("The desktop supports up to 60 shortcuts.");
            ShortFileWrite(()=>{
                var item=existing??new DesktopShortcut();string oldName=item.Name,oldCommand=item.Command;
                item.Name=name;item.Command=command.Trim();if(existing==null)prefs.Shortcuts.Add(item);
                try{Store.SavePrefs(cfg,prefs);}catch{if(existing==null)prefs.Shortcuts.Remove(item);else{item.Name=oldName;item.Command=oldCommand;}throw;}
            });
            RefreshDesktopShortcuts();
        }
        void EditShortcut(DesktopShortcut existing){
            if(!opened||busy||prefs==null)return;
            try {
                if(existing==null&&prefs.Shortcuts.Count>=60){Notice("The desktop supports up to 60 shortcuts.");return;}
                string name=Ask(existing==null?"New sandbox shortcut":"Edit sandbox shortcut","Display name (e.g. Firefox)",existing==null?"Firefox":existing.Name);
                if(name==null)return;name=name.Trim();if(name.Length<1||name.Length>45)throw new IOException("Shortcut name must contain 1–45 characters.");
                string sample=Native.Quote(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Mozilla Firefox\firefox.exe"))+" -new-instance -profile "+Native.Quote(Path.Combine(cfg.Files,"FirefoxProfile"));
                string command=Ask("Sandbox program command","Paste the executable path and arguments. AsterDesk adds the verified sandbox automatically.",existing==null?sample:existing.Command);
                if(command==null||!opened||busy)return;ParseProgramCommand(command);
                SaveShortcut(existing,name,command);
            }catch(Exception e){if(opened&&!busy)Notice(e.Message);}
        }
    }
}
