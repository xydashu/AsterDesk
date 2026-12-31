using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AsterDesk {
    internal sealed partial class Shell {
        static void ScanExecutables(string scope,string dir,List<string> result,ref int visited,int depth){
            if(depth>7||result.Count>=300||visited>=8000||!Directory.Exists(dir))return;
            Store.RequireInside(scope,dir);if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return;
            try{
                foreach(var file in Directory.EnumerateFiles(dir,"*.exe")){
                    if(++visited>8000||result.Count>=300)break;
                    Store.RequireInside(scope,file);result.Add(file);
                }
                foreach(var folder in Directory.EnumerateDirectories(dir)){
                    if(++visited>8000||result.Count>=300)break;
                    try{ScanExecutables(scope,folder,result,ref visited,depth+1);}catch(IOException){}catch(UnauthorizedAccessException){}
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        async void OpenDiscoveredApps(){
            if(!opened||busy)return;
            if(panels.ContainsKey("Installed applications")){Restore("Installed applications");return;}
            var body=V();body.Children.Add(T("Installed applications",23,Ink,true));Gap(body,8);
            body.Children.Add(T("Find executables inside the sandbox. Choose a trusted app to add it to your desktop; scanning does not run anything.",13,Muted));Gap(body,10);
            var search=Field("");search.ToolTip="Search installed executable names";body.Children.Add(search);Gap(body,6);
            var status=T("Scanning encrypted app storage…",13,Muted);body.Children.Add(status);
            var rows=V();body.Children.Add(rows);AddPanel("Installed applications",Scroll(body),720,540);
            var found=new List<string>();
            try{
                await ProtectedOperation(()=>{
                    int visited=0;
                    foreach(var root in new[]{Path.Combine(cfg.BoxRoot,"drive","C","Program Files"),Path.Combine(cfg.BoxRoot,"drive","C","Program Files (x86)"),Path.Combine(cfg.BoxRoot,"user","current","AppData","Local","Programs")})
                        ScanExecutables(cfg.BoxRoot,root,found,ref visited,0);
                });
                if(!opened||busy||!panels.ContainsKey("Installed applications"))return;
                Action fill=()=>{
                    rows.Children.Clear();
                    foreach(var f in found.Where(x=>x.IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0).Take(100)){
                        var row=new DockPanel();var add=B("Add shortcut",()=>CreateShortcutForExe(f,true));DockPanel.SetDock(add,Dock.Right);row.Children.Add(add);
                        var details=V();details.Children.Add(T(Path.GetFileNameWithoutExtension(f),14,Ink,true));details.Children.Add(T(f.Substring(cfg.BoxRoot.Length).TrimStart('\\'),11,Muted));row.Children.Add(details);
                        rows.Children.Add(Card(row,new Thickness(8),10));Gap(rows,4);
                    }
                    if(rows.Children.Count==0)rows.Children.Add(T("No matching EXEs. Use Files → App data or Private files to find portable apps elsewhere.",13,Muted));
                };
                status.Text=found.Count+" executable(s) found in standard installation folders. Showing up to 100 matches.";search.TextChanged+=(s,e)=>fill();fill();
            }catch(Exception ex){status.Text=ex.Message;}
        }
        void OpenInternalViewer(string file){
            if(!opened||busy)return;
            Store.RequireInside(cfg.Files,file);
            if(!File.Exists(file))throw new IOException("The file no longer exists.");
            if(panels.ContainsKey("File viewer"))ClosePanel("File viewer");
            var body=V();body.Children.Add(T(Path.GetFileName(file),21,Ink,true));Gap(body,10);
            if(ImageFile(file)){
                var image=new Image{Source=ReadBitmap(file,1600),Stretch=Stretch.Uniform,MaxHeight=490};body.Children.Add(image);AddPanel("File viewer",Scroll(body),720,580);return;
            }
            string extension=Path.GetExtension(file).ToLowerInvariant();
            if(!new[]{".txt",".md",".csv",".json",".ini",".log",".xml"}.Contains(extension))throw new IOException("The built-in editor supports plain text and the viewer supports common image formats.");
            if(new FileInfo(file).Length>1024*1024)throw new IOException("Text preview is limited to 1 MiB.");
            var editor=Field(File.ReadAllText(file));editor.AcceptsReturn=true;editor.AcceptsTab=true;editor.TextWrapping=TextWrapping.Wrap;editor.MinHeight=300;editor.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            body.Children.Add(editor);Gap(body,8);
            body.Children.Add(B("Save a new copy…",()=>{
                string name=Ask("Save text copy","Choose a new filename; the original will not be overwritten.",Path.GetFileNameWithoutExtension(file)+" copy"+extension);
                if(name==null)return;if(!ValidLeaf(name))throw new IOException("Invalid filename.");
                string dest=Path.Combine(Path.GetDirectoryName(file),name);
                ShortFileWrite(()=>{Store.RequireInside(cfg.Files,dest);using(var fs=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){byte[] bytes=new UTF8Encoding(false).GetBytes(editor.Text);fs.Write(bytes,0,bytes.Length);fs.Flush(true);}});Notice("Saved a new copy inside Private files.");
            },true));AddPanel("File viewer",Scroll(body),720,560);
        }
    }
}
