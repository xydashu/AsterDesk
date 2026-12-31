using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace AsterDesk {
    internal sealed partial class Shell {
        static readonly string[] AppCategories={"Video","Audio","Images","Documents","Archives","Other"};
        static string AppCategory(string path){
            string ext=Path.GetExtension(path).ToLowerInvariant();
            if(new[]{".mp4",".mkv",".avi",".webm",".mov",".wmv",".m4v",".mpeg",".mpg"}.Contains(ext))return "Video";
            if(new[]{".mp3",".wav",".flac",".ogg",".m4a",".aac",".opus",".wma"}.Contains(ext))return "Audio";
            if(ImageFile(path)||new[]{".webp",".svg",".ico"}.Contains(ext))return "Images";
            if(new[]{".pdf",".txt",".doc",".docx",".odt",".rtf",".csv",".xlsx",".epub"}.Contains(ext))return "Documents";
            if(new[]{".zip",".rar",".7z",".tar",".gz"}.Contains(ext))return "Archives";
            return "Other";
        }
        string SandboxLogicalExecutable(string physical){
            Store.RequireInside(cfg.BoxRoot,physical);
            string relative=physical.Substring(cfg.BoxRoot.TrimEnd('\\').Length).TrimStart('\\');
            string[] parts=relative.Split('\\');
            if(!Path.GetExtension(physical).Equals(".exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Select an executable.");
            if(parts.Length>=3&&parts[0].Equals("user",StringComparison.OrdinalIgnoreCase)&&parts[1].Equals("current",StringComparison.OrdinalIgnoreCase))
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),String.Join(@"\",parts.Skip(2)));
            if(parts.Length<3||!parts[0].Equals("drive",StringComparison.OrdinalIgnoreCase)||parts[1].Length!=1||!Char.IsLetter(parts[1][0]))
                throw new IOException("This redirected file is not in a recognized sandbox drive or current-user folder. Use its original absolute executable path in Applications.");
            return parts[1].ToUpperInvariant()+@":\"+String.Join(@"\",parts.Skip(2));
        }
        string SelectApplication(string title,string existing){
            var w=new Window{Owner=this,Title=title,Width=540,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Dark,Foreground=Ink};
            ProtectDialog(w);
            var body=V();body.Margin=new Thickness(24);body.Children.Add(T("Choose a sandbox application",19,Ink,true));Gap(body,6);
            body.Children.Add(T("Pick a saved application or enter the absolute EXE path as seen inside Sandboxie. To find a sandbox-installed program, open Files → App data → drive, then right-click its EXE.",12,Muted));Gap(body);
            var known=prefs.Apps.Where(a=>a!=null&&!String.IsNullOrWhiteSpace(a.Executable)).Select(a=>a.Executable)
                .Concat(prefs.Shortcuts.Where(a=>a!=null).Select(a=>{try{return ParseProgramCommand(a.Command)[0];}catch{return null;}})).Where(a=>!String.IsNullOrEmpty(a)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var field=Field(existing??"");var picker=Select(new[]{"Choose a saved application…"}.Concat(known));body.Children.Add(picker);
            picker.SelectionChanged+=(s,e)=>{if(picker.SelectedIndex>0)field.Text=(string)picker.SelectedItem;};
            body.Children.Add(field);Gap(body);
            var controls=H();controls.HorizontalAlignment=HorizontalAlignment.Right;controls.Children.Add(B("Cancel",()=>w.DialogResult=false));
            controls.Children.Add(B("Browse host EXE…",()=>{var d=new Microsoft.Win32.OpenFileDialog{Filter="Windows application (*.exe)|*.exe",CheckFileExists=true};if(d.ShowDialog(w)==true)field.Text=d.FileName;}));
            controls.Children.Add(B("Choose",()=>{try{ValidateAppPath(field.Text.Trim());w.DialogResult=true;}catch(Exception ex){MessageBox.Show(w,ex.Message,"AsterDesk");}},true));body.Children.Add(controls);w.Content=body;
            return w.ShowDialog()==true?field.Text.Trim():null;
        }
        static void ValidateAppPath(string exe){
            if(String.IsNullOrWhiteSpace(exe)||exe.Length<4||exe[1]!=':'||exe[2]!='\\'||!Char.IsLetter(exe[0])||!Path.GetExtension(exe).Equals(".exe",StringComparison.OrdinalIgnoreCase)||Path.GetFileName(exe).Equals("Start.exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Choose an absolute local executable path, for example C:\\Program Files\\VideoLAN\\VLC\\vlc.exe.");
            Native.StartLaunchArguments("Aster_000000000000",exe);
        }
        void SetDefaultApp(string key,string exe){
            string old;bool had=prefs.DefaultApps.TryGetValue(key,out old);
            if(exe!=null)ValidateAppPath(exe);
            ShortFileWrite(()=>{
                if(exe==null)prefs.DefaultApps.Remove(key);else prefs.DefaultApps[key]=exe;
                try{Store.SavePrefs(cfg,prefs);}catch{if(had)prefs.DefaultApps[key]=old;else prefs.DefaultApps.Remove(key);throw;}
            });
        }
        async Task OpenFileWith(string path,bool choose){
            if(!opened||busy)return;
            try{
                Store.RequireInside(cfg.Files,path);if(!File.Exists(path))throw new IOException("The file no longer exists.");
                string ext=Path.GetExtension(path).ToLowerInvariant(),exe=null;
                if(!choose){if(!prefs.DefaultApps.TryGetValue(ext,out exe))prefs.DefaultApps.TryGetValue(AppCategory(path),out exe);}
                if(String.IsNullOrEmpty(exe)){
                    exe=SelectApplication("Open with",null);if(exe==null||!opened||busy)return;
                    if(!String.IsNullOrEmpty(ext)&&MessageBox.Show(this,"Use this app for all "+ext+" files in AsterDesk?","Default app",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)SetDefaultApp(ext,exe);
                }
                ValidateAppPath(exe);
                await ProtectedOperation(()=>{Store.RequireInside(cfg.Files,path);box.Launch(exe,new[]{path});});
                if(opened&&!busy)state.Text="File opened through sandbox";
            }catch(Exception ex){if(opened&&!busy)Notice(ex.Message);}
        }
        void SetDefaultFromExe(string exe){
            ValidateAppPath(exe);
            var w=new Window{Owner=this,Title="Set default application",Width=440,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Dark,Foreground=Ink};
            ProtectDialog(w);
            var body=V();body.Margin=new Thickness(20);body.Children.Add(T(Path.GetFileNameWithoutExtension(exe),20,Ink,true));Gap(body);
            body.Children.Add(T("Open which file category with this application?",14,Muted));var category=Select(AppCategories,"Video");body.Children.Add(category);Gap(body);
            var row=H();row.HorizontalAlignment=HorizontalAlignment.Right;row.Children.Add(B("Cancel",()=>w.DialogResult=false));row.Children.Add(B("Set default",()=>w.DialogResult=true,true));body.Children.Add(row);w.Content=body;
            if(w.ShowDialog()==true)SetDefaultApp((string)category.SelectedItem,exe);
        }
        void BuildDefaultApps(StackPanel body){
            body.Children.Add(T("Default applications",24,Ink,true));Gap(body,8);
            body.Children.Add(T("These preferences only apply inside AsterDesk. All launches use your verified sandbox. Windows file associations are unchanged.",13,Muted));Gap(body);
            var rows=V();body.Children.Add(rows);
            Action fill=null;fill=()=>{
                rows.Children.Clear();
                foreach(string key in AppCategories.Concat(prefs.DefaultApps.Keys.Where(k=>!AppCategories.Contains(k)).OrderBy(k=>k)).ToArray()){
                    string app;prefs.DefaultApps.TryGetValue(key,out app);
                    var row=new DockPanel();var buttons=H();DockPanel.SetDock(buttons,Dock.Right);row.Children.Add(buttons);
                    buttons.Children.Add(B("Choose…",()=>{string pick=SelectApplication("Default for "+key,app);if(pick!=null){SetDefaultApp(key,pick);fill();}}));
                    if(app!=null)buttons.Children.Add(B("Clear",()=>{SetDefaultApp(key,null);fill();}));
                    var labels=V();labels.Children.Add(T(key,14,Ink,true));var label=T(app??"Ask every time",12,Muted);label.TextTrimming=TextTrimming.CharacterEllipsis;labels.Children.Add(label);row.Children.Add(labels);rows.Children.Add(Card(row,new Thickness(10),12));Gap(rows,7);
                }
            };fill();
        }
    }
}
