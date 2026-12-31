using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace AsterDesk {
    internal sealed partial class Shell {
        sealed class FileRow {
            public string Path {get;set;}
            public string Name {get;set;}
            public string Detail {get;set;}
            public string Glyph {get;set;}
            public string Tint {get;set;}
            public bool Directory {get;set;}
            public long Bytes {get;set;}
            public DateTime Modified {get;set;}
            public ImageSource Thumbnail {get;set;}
            public string TypeLabel {get{return Directory?"Folder":(String.IsNullOrEmpty(System.IO.Path.GetExtension(Path))?"File":System.IO.Path.GetExtension(Path).TrimStart('.').ToUpperInvariant()+" file");}}
            public string SizeLabel {get{return Directory?"":HumanBytes(Bytes);}}
            public string ModifiedLabel {get{return Modified.ToString("g");}}
        }
        static string FileGlyph(string path) {
            string ext=Path.GetExtension(path).ToLowerInvariant();
            if(ImageFile(path))return "\uEB9F";
            if(new[]{".mp4",".mkv",".avi",".webm",".mov"}.Contains(ext))return "\uE8B2";
            if(new[]{".mp3",".wav",".flac",".ogg",".m4a"}.Contains(ext))return "\uE8D6";
            if(new[]{".zip",".7z",".rar",".tar",".gz"}.Contains(ext))return "\uE7B8";
            if(ext==".exe"||ext==".msi")return "\uECAA";
            return "\uE8A5";
        }
        static string FileTint(string path) {
            string ext=Path.GetExtension(path).ToLowerInvariant();
            if(ImageFile(path))return "#85E1CF";
            if(new[]{".mp4",".mkv",".avi",".webm",".mov",".mp3",".wav",".flac",".ogg",".m4a"}.Contains(ext))return "#DBC0FF";
            if(new[]{".zip",".7z",".rar",".tar",".gz"}.Contains(ext))return "#F7CE96";
            return "#BBD8FB";
        }
        static bool ImageFile(string path) {
            string ext=System.IO.Path.GetExtension(path).ToLowerInvariant();
            return new[]{".png",".jpg",".jpeg",".bmp",".gif",".tif",".tiff"}.Contains(ext);
        }
        static BitmapImage ReadBitmap(string path,int width) {
            if(new FileInfo(path).Length>48L*1024*1024)throw new IOException("Image is too large for the in-app preview.");
            using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){
                var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.DecodePixelWidth=width;bmp.StreamSource=stream;bmp.EndInit();bmp.Freeze();return bmp;
            }
        }
        static bool ValidLeaf(string name) {
            if(String.IsNullOrWhiteSpace(name)||name=="."||name==".."||name.EndsWith(".")||name.EndsWith(" ")||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return false;
            return !System.Text.RegularExpressions.Regex.IsMatch(name.Split('.')[0].TrimEnd(),@"^(CON|PRN|AUX|NUL|CONIN\$|CONOUT\$|COM[1-9¹²³]|LPT[1-9¹²³])$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
        void ShortFileWrite(Action action) {
            if(!opened||busy||!Store.Marker(cfg))throw new IOException("The vault is not verified as open.");
            if(!operationGate.Wait(0))throw new IOException("Another vault operation is running. Wait for it to finish.");
            try{action();}finally{operationGate.Release();}
        }
        void OpenFiles(){
            if(panels.ContainsKey("Files")){Restore("Files");return;}
            var body=new DockPanel();
            var head=V();DockPanel.SetDock(head,Dock.Top);body.Children.Add(head);
            var breadcrumb=T("Private files",14,Accent,true);head.Children.Add(breadcrumb);
            var nav=new WrapPanel();head.Children.Add(nav);Gap(head,4);
            var addressBar=new DockPanel();var address=Field("");address.ToolTip="Enter a folder path inside the current vault section";head.Children.Add(addressBar);Gap(head,4);
            var actions=new WrapPanel{Orientation=Orientation.Horizontal};head.Children.Add(actions);Gap(head,6);
            var filter=new DockPanel();var search=Field("");search.ToolTip="Filter current folder by filename";search.MinWidth=160;
            var viewMode=Select(new[]{"Details","Large icons"},"Details");viewMode.Width=108;DockPanel.SetDock(viewMode,Dock.Right);filter.Children.Add(viewMode);
            var sort=Select(new[]{"Name","Type","Size","Modified"},"Name");sort.Width=110;DockPanel.SetDock(sort,Dock.Right);filter.Children.Add(sort);
            var sl=T("Search",12,Muted);sl.Margin=new Thickness(0,0,8,0);DockPanel.SetDock(sl,Dock.Left);filter.Children.Add(sl);filter.Children.Add(search);head.Children.Add(filter);Gap(head,6);
            var foot=T("",12,Muted);foot.Margin=new Thickness(2,7,2,0);DockPanel.SetDock(foot,Dock.Bottom);body.Children.Add(foot);
            var content=new Grid();content.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(145)});content.ColumnDefinitions.Add(new ColumnDefinition());content.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(225)});
            var places=V();places.Children.Add(T("Places",12,Muted,true));Gap(places,8);var placeCard=Card(Scroll(places),new Thickness(8),12);placeCard.Margin=new Thickness(0,0,8,0);content.Children.Add(placeCard);
            var list=new ListView{Background=BrushOf("#60111C2B"),Foreground=Ink,BorderBrush=Edge,SelectionMode=SelectionMode.Extended,Padding=new Thickness(2),AllowDrop=true,HorizontalContentAlignment=HorizontalAlignment.Stretch};
            ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Auto);
            VirtualizingStackPanel.SetIsVirtualizing(list,true);VirtualizingStackPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);
            var nameTemplate=(DataTemplate)XamlReader.Parse(@"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><StackPanel Orientation='Horizontal' Margin='4,3'><Grid Width='34' Height='30'><Border Background='#25FFFFFF' CornerRadius='7'/><TextBlock Text='{Binding Glyph}' FontFamily='Segoe MDL2 Assets' HorizontalAlignment='Center' VerticalAlignment='Center' FontSize='21' Foreground='{Binding Tint}'/><Image Source='{Binding Thumbnail}' Stretch='Uniform' Width='30' Height='28'/></Grid><TextBlock Text='{Binding Name}' Margin='9,0,0,0' VerticalAlignment='Center' Foreground='#F0F4F8' TextTrimming='CharacterEllipsis'/></StackPanel></DataTemplate>");
            var iconTemplate=(DataTemplate)XamlReader.Parse(@"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><StackPanel Width='112' Height='95' Margin='4' HorizontalAlignment='Center'><Grid Width='54' Height='51'><Border Background='#25FFFFFF' CornerRadius='10'/><TextBlock Text='{Binding Glyph}' FontFamily='Segoe MDL2 Assets' HorizontalAlignment='Center' VerticalAlignment='Center' FontSize='31' Foreground='{Binding Tint}'/><Image Source='{Binding Thumbnail}' Stretch='Uniform' Width='51' Height='49'/></Grid><TextBlock Text='{Binding Name}' TextAlignment='Center' TextWrapping='Wrap' TextTrimming='CharacterEllipsis' MaxHeight='36' Margin='3,5,3,0' Foreground='#F0F4F8'/></StackPanel></DataTemplate>");
            var details=new GridView{AllowsColumnReorder=true};
            var hs=new Style(typeof(GridViewColumnHeader));hs.Setters.Add(new Setter(Control.BackgroundProperty,BrushOf("#27394F")));hs.Setters.Add(new Setter(Control.ForegroundProperty,Ink));hs.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8,6,8,6)));details.ColumnHeaderContainerStyle=hs;
            details.Columns.Add(new GridViewColumn{Header="Name",Width=230,CellTemplate=nameTemplate});
            details.Columns.Add(new GridViewColumn{Header="Modified",Width=135,DisplayMemberBinding=new Binding("ModifiedLabel")});
            details.Columns.Add(new GridViewColumn{Header="Type",Width=100,DisplayMemberBinding=new Binding("TypeLabel")});
            details.Columns.Add(new GridViewColumn{Header="Size",Width=85,DisplayMemberBinding=new Binding("SizeLabel")});
            var rowsPanel=(ItemsPanelTemplate)XamlReader.Parse(@"<ItemsPanelTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><VirtualizingStackPanel/></ItemsPanelTemplate>");
            var tilePanel=(ItemsPanelTemplate)XamlReader.Parse(@"<ItemsPanelTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><WrapPanel Orientation='Horizontal'/></ItemsPanelTemplate>");
            list.View=details;list.ItemsPanel=rowsPanel;
            viewMode.SelectionChanged+=(s,e)=>{bool icons=(string)viewMode.SelectedItem=="Large icons";if(icons){list.View=null;list.ItemTemplate=iconTemplate;}else{list.ItemTemplate=null;list.View=details;}list.ItemsPanel=icons?tilePanel:rowsPanel;ScrollViewer.SetHorizontalScrollBarVisibility(list,icons?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto);};
            Grid.SetColumn(list,1);content.Children.Add(list);
            var preview=V();var previewBorder=Card(Scroll(preview),new Thickness(13),11);previewBorder.Margin=new Thickness(9,0,0,0);Grid.SetColumn(previewBorder,2);content.Children.Add(previewBorder);body.Children.Add(content);
            string baseDir=cfg.Files,cur=cfg.Files;bool readOnly=false;
            var all=new List<FileRow>();var backwards=new Stack<string>();var forwards=new Stack<string>();
            Action updatePreview=()=>{
                preview.Children.Clear();
                var f=list.SelectedItem as FileRow;
                if(list.SelectedItems.Count>1){preview.Children.Add(T(list.SelectedItems.Count+" items selected",14,Ink,true));return;}
                if(f==null){preview.Children.Add(T("Select a file",13,Muted));return;}
                preview.Children.Add(T(f.Name,15,Ink,true));Gap(preview,6);
                preview.Children.Add(T(f.Detail,12,Muted));Gap(preview,5);
                preview.Children.Add(T("Modified "+f.Modified.ToString("g"),12,Muted));Gap(preview,10);
                if(f.Directory||!prefs.PreviewFiles)return;
                try{
                    Store.RequireInside(baseDir,f.Path);
                    if(ImageFile(f.Path)){var img=new Image{Source=ReadBitmap(f.Path,450),MaxWidth=195,MaxHeight=250,Stretch=Stretch.Uniform};preview.Children.Add(img);}
                    else if(new[]{".txt",".md",".csv",".json",".ini",".log",".xml"}.Contains(Path.GetExtension(f.Path).ToLowerInvariant())){
                        byte[] bytes=new byte[(int)Math.Min(32768L,new FileInfo(f.Path).Length)];
                        int n;using(var fs=new FileStream(f.Path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){n=fs.Read(bytes,0,bytes.Length);}
                        string text=Encoding.UTF8.GetString(bytes,0,n).Replace("\0","");
                        preview.Children.Add(T(text,12,Ink));
                        if(new FileInfo(f.Path).Length>bytes.Length)preview.Children.Add(T("Preview truncated.",11,Muted));
                    }else preview.Children.Add(T("No built-in preview for this file type.",12,Muted));
                }catch(Exception ex){preview.Children.Add(T(ex.Message,12,Muted));}
            };
            Action applyFilter=()=>{
                IEnumerable<FileRow> q=all.Where(f=>f.Name.IndexOf(search.Text??"",StringComparison.OrdinalIgnoreCase)>=0);
                var mode=sort.SelectedItem as string;
                var order=q.OrderBy(f=>f.Directory?0:1);
                if(mode=="Size")q=order.ThenByDescending(f=>f.Bytes).ThenBy(f=>f.Name);
                else if(mode=="Modified")q=order.ThenByDescending(f=>f.Modified).ThenBy(f=>f.Name);
                else if(mode=="Type")q=order.ThenBy(f=>Path.GetExtension(f.Name)).ThenBy(f=>f.Name);
                else q=order.ThenBy(f=>f.Name,StringComparer.CurrentCultureIgnoreCase);
                list.ItemsSource=q.ToList();foot.Text=list.Items.Count+" of "+all.Count+" items";updatePreview();
            };
            Action refresh=()=>{
                try{
                    if(!Store.Marker(cfg))throw new IOException("Vault identity cannot be confirmed.");
                    Store.RequireInside(baseDir,cur);all.Clear();
                    address.Text=cur;
                    breadcrumb.Text=(readOnly?"App storage (read-only)":"Private files")+"  /  "+cur.Substring(baseDir.Length).TrimStart('\\').Replace('\\','/');
                    int thumbCount=0;var d=new DirectoryInfo(cur);
                    foreach(var item in d.GetDirectories().Where(x=>(x.Attributes&FileAttributes.ReparsePoint)==0)){
                        all.Add(new FileRow{Path=item.FullName,Name=item.Name,Directory=true,Detail="Folder",Modified=item.LastWriteTime,Glyph="\uE8B7",Tint="#80D5FF"});
                    }
                    foreach(var item in d.GetFiles().Where(x=>(x.Attributes&FileAttributes.ReparsePoint)==0)){
                        var f=new FileRow{Path=item.FullName,Name=item.Name,Bytes=item.Length,Modified=item.LastWriteTime,Detail=HumanBytes(item.Length)+"  ·  "+(item.Extension.Length==0?"File":item.Extension.TrimStart('.').ToUpperInvariant()),Glyph=FileGlyph(item.FullName),Tint=FileTint(item.FullName)};
                        if(prefs.PreviewFiles&&ImageFile(f.Path)&&thumbCount++<32)try{f.Thumbnail=ReadBitmap(f.Path,90);}catch{}
                        all.Add(f);
                    }
                    applyFilter();
                }catch(Exception ex){list.ItemsSource=null;all.Clear();foot.Text=ex.Message;updatePreview();}
            };
            Action<string> navigate=dest=>{
                Store.RequireInside(baseDir,dest);if(!Directory.Exists(dest))throw new IOException("Folder not found.");
                if(String.Equals(cur,dest,StringComparison.OrdinalIgnoreCase))return;
                backwards.Push(cur);forwards.Clear();cur=dest;search.Text="";refresh();
            };
            Action<bool> switchRoot=app=>{readOnly=app;baseDir=app?cfg.BoxRoot:cfg.Files;cur=baseDir;backwards.Clear();forwards.Clear();search.Text="";refresh();};
            nav.Children.Add(B("‹",()=>{if(backwards.Count>0){forwards.Push(cur);cur=backwards.Pop();search.Text="";refresh();}}));
            nav.Children.Add(B("›",()=>{if(forwards.Count>0){backwards.Push(cur);cur=forwards.Pop();search.Text="";refresh();}}));
            nav.Children.Add(B("↑",()=>{if(!String.Equals(cur,baseDir,StringComparison.OrdinalIgnoreCase))navigate(Path.GetDirectoryName(cur));}));
            nav.Children.Add(ActionIcon("Refresh","\uE72C",refresh));
            Func<string[],string,bool,bool,Task> transfer=async(sources,destination,move,internalSource)=>{
                if(readOnly){Notice("App storage is read-only.");return;}
                string scope=baseDir;var skipped=new List<string>();
                try{
                    foot.Text=move?"Moving…":"Copying…";
                    await ProtectedOperation(()=>{
                        foreach(string file in sources.Distinct(StringComparer.OrdinalIgnoreCase)){
                            try{TransferItem(file,destination,scope,move,internalSource);}
                            catch(Exception ex){skipped.Add(Path.GetFileName(file)+": "+ex.Message);}
                        }
                    });
                    if(opened&&!busy){refresh();if(skipped.Count>0)Notice("Skipped: "+String.Join("\n",skipped));}
                }catch(Exception ex){if(opened&&!busy){refresh();Notice(ex.Message);}}
            };
            Func<string[],Task> import=sources=>transfer(sources,cur,false,false);
            Func<string[]> selected=()=>list.SelectedItems.Cast<FileRow>().Select(x=>x.Path).ToArray();
            Action<bool> copySelection=cut=>{
                if(readOnly||selected().Length==0)return;
                privateClipboard=selected();privateClipboardCut=cut;foot.Text=privateClipboard.Length+(cut?" item(s) cut":" item(s) copied")+" · private clipboard";
            };
            Action paste=async()=>{if(readOnly||privateClipboard.Length==0)return;var paths=privateClipboard.ToArray();bool cut=privateClipboardCut;await transfer(paths,cur,cut,true);if(cut)ClearPrivateClipboard();};
            var back=B("Private files",()=>switchRoot(false));back.HorizontalContentAlignment=HorizontalAlignment.Left;places.Children.Add(back);
            var appData=B("App data",()=>switchRoot(true));appData.HorizontalContentAlignment=HorizontalAlignment.Left;places.Children.Add(appData);
            Gap(places,8);places.Children.Add(T("Drag files to a folder to move them. Hold Ctrl to copy.",11,Muted));
            var go=B("Go",()=>{try{navigate(address.Text.Trim());}catch(Exception ex){Notice(ex.Message);}});DockPanel.SetDock(go,Dock.Right);addressBar.Children.Add(go);addressBar.Children.Add(address);
            address.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){try{navigate(address.Text.Trim());}catch(Exception ex){Notice(ex.Message);}e.Handled=true;}};
            Action importPicker=async()=>{try{if(readOnly){Notice("Select Private files first.");return;}var d=new OpenFileDialog{Multiselect=true,CheckFileExists=true,Filter="All files|*.*"};if(d.ShowDialog(this)==true)await import(d.FileNames);}catch(Exception ex){Notice(ex.Message);}};
            Action export=async()=>{
                try{
                    var f=list.SelectedItem as FileRow;if(f==null||f.Directory||list.SelectedItems.Count!=1){Notice("Select one file.");return;}
                    Store.RequireInside(baseDir,f.Path);
                    if(MessageBox.Show(this,"Export creates an unencrypted copy outside this vault. Continue?","Export",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
                    var d=new SaveFileDialog{FileName=f.Name,OverwritePrompt=true,Filter="All files|*.*"};if(d.ShowDialog(this)!=true)return;
                    string destination=d.FileName,scope=baseDir;await ProtectedOperation(()=>{Store.RequireInside(scope,f.Path);File.Copy(f.Path,destination,true);});
                }catch(Exception ex){if(opened&&!busy)Notice(ex.Message);}
            };
            Action newFolder=()=>{
                if(readOnly){Notice("App storage is read-only.");return;}string name=Ask("New folder","Folder name","");
                if(name==null)return;if(!ValidLeaf(name))throw new IOException("Invalid folder name.");
                string dest=Path.Combine(cur,name);ShortFileWrite(()=>{Store.RequireInside(baseDir,dest);if(Directory.Exists(dest)||File.Exists(dest))throw new IOException("That name already exists.");Directory.CreateDirectory(dest);});refresh();
            };
            Action rename=()=>{
                if(readOnly)return;var f=list.SelectedItem as FileRow;if(f==null||list.SelectedItems.Count!=1){Notice("Select one item to rename.");return;}string name=Ask("Rename","New name",f.Name);
                if(name==null||name==f.Name)return;if(!ValidLeaf(name))throw new IOException("Invalid filename.");
                string target=Path.Combine(cur,name);ShortFileWrite(()=>{Store.RequireInside(baseDir,f.Path);Store.RequireInside(baseDir,target);if(File.Exists(target)||Directory.Exists(target))throw new IOException("That name already exists.");if(f.Directory)Directory.Move(f.Path,target);else File.Move(f.Path,target);});refresh();
            };
            Action duplicate=async()=>{
                if(readOnly)return;var f=list.SelectedItem as FileRow;if(f==null||f.Directory||list.SelectedItems.Count!=1)return;
                try{string name=Ask("Duplicate file","Name of the new copy",Path.GetFileNameWithoutExtension(f.Name)+" copy"+Path.GetExtension(f.Name));if(name==null)return;if(!ValidLeaf(name))throw new IOException("Invalid filename.");string target=Path.Combine(cur,name),scope=baseDir;
                    await ProtectedOperation(()=>{Store.RequireInside(scope,f.Path);Store.RequireInside(scope,target);if(File.Exists(target)||Directory.Exists(target))throw new IOException("That name already exists.");string tmp=Path.Combine(Path.GetDirectoryName(target),".aster-duplicate-"+Guid.NewGuid().ToString("N"));try{File.Copy(f.Path,tmp,false);File.Move(tmp,target);}finally{if(File.Exists(tmp))File.Delete(tmp);}});if(opened&&!busy)refresh();
                }catch(Exception ex){if(opened&&!busy)Notice(ex.Message);}
            };
            Action delete=async()=>{
                if(readOnly)return;var items=list.SelectedItems.Cast<FileRow>().ToArray();if(items.Length==0)return;
                if(MessageBox.Show(this,"Permanently overwrite selected regular files four times, then delete them? Empty folders will be removed; nonempty folders are refused. This is irreversible best-effort deletion, NOT a guarantee against SSD, VHDX, metadata or backups retaining data.","Overwrite & delete",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
                string scope=baseDir;var errors=new List<string>();var progress=new Progress<string>(m=>{if(opened&&!busy)foot.Text=m;});
                try{
                    foot.Text="Overwriting selected files…";
                    await ProtectedOperation(()=>{
                        foreach(var f in items){
                            try{
                                Store.RequireInside(scope,f.Path);
                                if(f.Directory)Directory.Delete(f.Path,false);
                                else OverwriteFourPasses(scope,f.Path,pass=>((IProgress<string>)progress).Report("Overwrite "+pass+"/4 · "+f.Name));
                            }catch(Exception ex){errors.Add(f.Name+": "+ex.Message+" (an attempted overwrite may have partially changed file contents)");}
                        }
                    });
                    if(opened&&!busy){refresh();if(errors.Count>0)Notice(String.Join("\n",errors));}
                }catch(Exception ex){if(opened&&!busy){refresh();Notice(ex.Message);}}
            };
            Action run=async()=>{
                try{var f=list.SelectedItem as FileRow;if(f==null||f.Directory||readOnly||!Path.GetExtension(f.Path).Equals(".exe",StringComparison.OrdinalIgnoreCase)){Notice("Select an EXE in Private files.");return;}
                    Store.RequireInside(baseDir,f.Path);
                    if(MessageBox.Show(this,"Launch this executable through the configured sandbox? Only run trusted installers.","Run application",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes)await Launch(f.Path);
                }catch(Exception ex){if(opened&&!busy)Notice(ex.Message);}
            };
            Action compress=async()=>{
                if(readOnly||selected().Length==0){Notice("Select files or folders in Private files.");return;}
                var paths=selected();string scope=baseDir,folder=cur;
                try{
                    string suggested=paths.Length==1?Path.GetFileNameWithoutExtension(paths[0])+".zip":"Archive.zip";
                    string name=Ask("Compress to ZIP","Archive filename",suggested);if(name==null)return;
                    if(!name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))name+=".zip";
                    if(!ValidLeaf(name))throw new IOException("Invalid ZIP filename.");
                    foot.Text="Creating ZIP inside encrypted storage…";
                    await ProtectedOperation(()=>CreateZip(scope,paths,Path.Combine(folder,name)));if(opened&&!busy)refresh();
                }catch(Exception ex){if(opened&&!busy){refresh();Notice(ex.Message);}}
            };
            Action extract=async()=>{
                var f=list.SelectedItem as FileRow;
                if(readOnly||f==null||f.Directory||list.SelectedItems.Count!=1||!Path.GetExtension(f.Path).Equals(".zip",StringComparison.OrdinalIgnoreCase)){Notice("Select one ZIP in Private files. Other archive formats need a trusted sandbox app.");return;}
                string scope=baseDir,folder=cur;
                try{
                    string name=Ask("Extract ZIP","Create a new folder for the extracted files",Path.GetFileNameWithoutExtension(f.Name));if(name==null)return;
                    if(!ValidLeaf(name))throw new IOException("Invalid folder name.");
                    foot.Text="Extracting to encrypted storage…";
                    await ProtectedOperation(()=>ExtractZip(scope,f.Path,Path.Combine(folder,name)));if(opened&&!busy)refresh();
                }catch(Exception ex){if(opened&&!busy){refresh();Notice(ex.Message);}}
            };
            Action shortcut=()=>{
                var f=list.SelectedItem as FileRow;if(f==null||f.Directory||list.SelectedItems.Count!=1||!Path.GetExtension(f.Path).Equals(".exe",StringComparison.OrdinalIgnoreCase)){Notice("Select one executable (.exe).");return;}
                CreateShortcutForExe(f.Path,readOnly);foot.Text="Shortcut added to desktop";
            };
            Action makeDefault=()=>{
                var f=list.SelectedItem as FileRow;if(f==null||f.Directory||list.SelectedItems.Count!=1||!Path.GetExtension(f.Path).Equals(".exe",StringComparison.OrdinalIgnoreCase)){Notice("Select one executable (.exe).");return;}
                Store.RequireInside(baseDir,f.Path);string app=readOnly?SandboxLogicalExecutable(f.Path):f.Path;
                SetDefaultFromExe(app);
            };
            Action open=async()=>{
                var f=list.SelectedItem as FileRow;if(f==null||list.SelectedItems.Count!=1)return;
                if(f.Directory){navigate(f.Path);return;}
                string ext=Path.GetExtension(f.Path);
                if(ext.Equals(".exe",StringComparison.OrdinalIgnoreCase)){if(readOnly){try{await Launch(SandboxLogicalExecutable(f.Path));}catch(Exception ex){Notice(ex.Message);}}else run();return;}
                if(readOnly){Notice("App data is read-only. Use the application's own file picker, or import the file into Private files.");return;}
                if(ext.Equals(".zip",StringComparison.OrdinalIgnoreCase)){extract();return;}
                await OpenFileWith(f.Path,false);
            };
            Action openWith=async()=>{var f=list.SelectedItem as FileRow;if(f==null||f.Directory||readOnly||list.SelectedItems.Count!=1){Notice("Select one file in Private files.");return;}await OpenFileWith(f.Path,true);};
            Action wallpaper=()=>{
                var f=list.SelectedItem as FileRow;if(f==null||f.Directory||readOnly||!ImageFile(f.Path)){Notice("Select an image in Private files.");return;}
                Store.RequireInside(cfg.Files,f.Path);ReadBitmap(f.Path,600);
                prefs.Wallpaper="Custom";prefs.WallpaperFile=f.Path.Substring(cfg.Files.Length).TrimStart('\\');Store.SavePrefs(cfg,prefs);RefreshWallpaper();
            };
            actions.Children.Add(ActionIcon("Import","\uE896",importPicker,true));actions.Children.Add(ActionIcon("Export","\uE898",export));actions.Children.Add(ActionIcon("Folder","\uE8F4",newFolder));actions.Children.Add(ActionIcon("Rename","\uE8AC",rename));actions.Children.Add(ActionIcon("Cut","\uE8C6",()=>copySelection(true)));actions.Children.Add(ActionIcon("Copy","\uE8C8",()=>copySelection(false)));actions.Children.Add(ActionIcon("Paste","\uE77F",paste));actions.Children.Add(ActionIcon("Delete","\uE74D",delete));actions.Children.Add(ActionIcon("Run EXE","\uE768",run));
            actions.Children.Add(ActionIcon("ZIP","\uE7B8",compress));actions.Children.Add(ActionIcon("Extract","\uE8B5",extract));
            var menu=new ContextMenu();Action<string,Action> add=(label,op)=>{var item=new MenuItem{Header=label};item.Click+=(s,e)=>{try{op();}catch(Exception ex){Notice(ex.Message);}};menu.Items.Add(item);};
            add("Open",open);add("Open with…",openWith);add("View / edit inside Zyren",()=>{var f=list.SelectedItem as FileRow;if(f==null||f.Directory||readOnly||list.SelectedItems.Count!=1){Notice("Select one file in Private files.");return;}OpenInternalViewer(f.Path);});add("Cut",()=>copySelection(true));add("Copy",()=>copySelection(false));add("Paste",paste);add("Rename",rename);add("Duplicate",duplicate);add("Export",export);add("Delete",delete);menu.Items.Add(new Separator());add("Create desktop shortcut",shortcut);add("Use as default application…",makeDefault);add("Compress to ZIP",compress);add("Extract ZIP…",extract);add("Run EXE in sandbox",run);add("Set image as wallpaper",wallpaper);
            list.ContextMenu=menu;list.PreviewMouseRightButtonDown+=(s,e)=>{var dep=e.OriginalSource as DependencyObject;if(dep!=null){var item=ItemsControl.ContainerFromElement(list,dep) as ListBoxItem;if(item!=null&&!item.IsSelected){list.UnselectAll();item.IsSelected=true;}}};
            list.MouseDoubleClick+=(s,e)=>open();
            list.SelectionChanged+=(s,e)=>{updatePreview();foot.Text=list.Items.Count+" items · "+list.SelectedItems.Count+" selected";};search.TextChanged+=(s,e)=>applyFilter();sort.SelectionChanged+=(s,e)=>applyFilter();
            list.AddHandler(GridViewColumnHeader.ClickEvent,new RoutedEventHandler((s,e)=>{var h=e.OriginalSource as GridViewColumnHeader;if(h!=null&&h.Content is string)sort.SelectedItem=(string)h.Content;}));
            list.PreviewKeyDown+=(s,e)=>{
                if((Keyboard.Modifiers&ModifierKeys.Control)!=0){
                    if(e.Key==Key.C){copySelection(false);e.Handled=true;}
                    else if(e.Key==Key.X){copySelection(true);e.Handled=true;}
                    else if(e.Key==Key.V){paste();e.Handled=true;}
                    else if(e.Key==Key.A){list.SelectAll();e.Handled=true;}
                }else if(e.Key==Key.Delete){delete();e.Handled=true;}
                else if(e.Key==Key.F2){rename();e.Handled=true;}
                else if(e.Key==Key.Back&&backwards.Count>0){forwards.Push(cur);cur=backwards.Pop();search.Text="";refresh();e.Handled=true;}
                else if(e.Key==Key.Enter&&list.SelectedItem is FileRow){open();e.Handled=true;}
            };
            // The drag object carries only a random token, never vault filenames to other applications.
            const string dragFormat="AsterDesk.PrivateDrag";string dragToken=null;string[] dragPaths=null;Point dragOrigin=new Point();bool dragArmed=false;string[] armedPaths=null;
            Func<DependencyObject,FileRow> rowAt=dep=>{var item=dep==null?null:ItemsControl.ContainerFromElement(list,dep) as ListBoxItem;return item==null?null:item.Content as FileRow;};
            list.PreviewMouseLeftButtonDown+=(s,e)=>{dragOrigin=e.GetPosition(list);var row=rowAt(e.OriginalSource as DependencyObject);dragArmed=!readOnly&&row!=null;armedPaths=dragArmed&&list.SelectedItems.Contains(row)&&Keyboard.Modifiers==ModifierKeys.None?selected():null;};
            list.PreviewMouseLeftButtonUp+=(s,e)=>dragArmed=false;
            list.PreviewMouseMove+=(s,e)=>{
                if(!dragArmed||e.LeftButton!=MouseButtonState.Pressed||busy)return;
                Point p=e.GetPosition(list);if(Math.Abs(p.X-dragOrigin.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(p.Y-dragOrigin.Y)<SystemParameters.MinimumVerticalDragDistance)return;
                dragArmed=false;dragPaths=armedPaths??selected();armedPaths=null;if(dragPaths.Length==0)return;dragToken=Guid.NewGuid().ToString("N");
                try{DragDrop.DoDragDrop(list,new DataObject(dragFormat,dragToken),DragDropEffects.Copy|DragDropEffects.Move);}
                finally{dragToken=null;dragPaths=null;}
            };
            Func<IDataObject,bool> own=data=>dragToken!=null&&dragPaths!=null&&data.GetDataPresent(dragFormat)&&String.Equals(data.GetData(dragFormat) as string,dragToken,StringComparison.Ordinal);
            Func<DragEventArgs,string> dropFolder=e=>{var row=rowAt(e.OriginalSource as DependencyObject);return row!=null&&row.Directory?row.Path:cur;};
            list.DragOver+=(s,e)=>{
                if(readOnly||busy)e.Effects=DragDropEffects.None;
                else if(own(e.Data))e.Effects=(e.KeyStates&DragDropKeyStates.ControlKey)!=0?DragDropEffects.Copy:DragDropEffects.Move;
                else e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
                e.Handled=true;
            };
            list.Drop+=async(s,e)=>{
                e.Handled=true;if(readOnly||busy)return;string target=dropFolder(e);
                if(own(e.Data)){var paths=dragPaths.ToArray();bool move=(e.KeyStates&DragDropKeyStates.ControlKey)==0;await transfer(paths,target,move,true);}
                else if(e.Data.GetDataPresent(DataFormats.FileDrop)){var sources=e.Data.GetData(DataFormats.FileDrop) as string[];if(sources!=null)await transfer(sources,target,false,false);}
            };
            back.AllowDrop=true;back.DragOver+=(s,e)=>{e.Effects=readOnly||busy?DragDropEffects.None:own(e.Data)?((e.KeyStates&DragDropKeyStates.ControlKey)!=0?DragDropEffects.Copy:DragDropEffects.Move):e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
            back.Drop+=async(s,e)=>{e.Handled=true;if(readOnly||busy)return;if(own(e.Data)){var paths=dragPaths.ToArray();await transfer(paths,cfg.Files,(e.KeyStates&DragDropKeyStates.ControlKey)==0,true);}else if(e.Data.GetDataPresent(DataFormats.FileDrop)){var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null)await transfer(paths,cfg.Files,false,false);}};
            content.SizeChanged+=(s,e)=>{bool show=content.ActualWidth>=850&&prefs!=null&&prefs.PreviewFiles;previewBorder.Visibility=show?Visibility.Visible:Visibility.Collapsed;content.ColumnDefinitions[2].Width=new GridLength(show?225:0);};
            AddPanel("Files",body,1100,650);refresh();
        }
    }
}
