using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace AsterDesk {
    internal static class Program {
        [STAThread] static void Main() {
            AsterIdentity.Register();
            bool first;
            using(var instance=new System.Threading.Mutex(true,@"Local\AsterDesk.PrivateDesktop",out first)){
            if(!first){MessageBox.Show("AsterDesk is already open.","AsterDesk");return;}
            var app=new Application();
            app.ShutdownMode=ShutdownMode.OnMainWindowClose;
            app.DispatcherUnhandledException+=(s,e)=>{ MessageBox.Show("AsterDesk: "+e.Exception.Message+"\n\nIf the vault was open, verify its state in Disk Management.","AsterDesk",MessageBoxButton.OK,MessageBoxImage.Warning);e.Handled=true;};
            app.Run(new Shell());
            instance.ReleaseMutex();
            }
        }
    }
    internal sealed partial class Shell : Window {
        static readonly Brush Ink=BrushOf("#F1F6FC"), Muted=BrushOf("#C1B7D2"), Surface=BrushOf("#9B252039"), Edge=BrushOf("#45FFFFFF"), Dark=BrushOf("#14101F"), AccentDefault=BrushOf("#9472DB");
        static Brush BrushOf(string s){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(s));}
        Brush Accent=AccentDefault;
        VaultConfig cfg; DesktopPrefs prefs; Sandbox box;
        bool opened, busy, allowClose, lockVerified, lockFailed; string configError;
        string lastDiagnostic;
        TextBlock progressPhase,progressDetail; ProgressBar storageProgress;
        bool fullscreen; Rect beforeFullscreen; WindowState beforeFullscreenState;
        Grid root; Canvas desk; StackPanel dock; TextBlock clock, state;
        Window lockStrip, hotCorner; int zIndex=2;
        readonly DispatcherTimer visibilityTimer=new DispatcherTimer();
        readonly Dictionary<string,DeskPanel> panels=new Dictionary<string,DeskPanel>();
        readonly DispatcherTimer timer=new DispatcherTimer();
        readonly System.Threading.SemaphoreSlim operationGate=new System.Threading.SemaphoreSlim(1,1);
        List<AudioRow> audioRows=new List<AudioRow>();

        public Shell(){
            Title="AsterDesk v0.7.1 — Zyren";Width=1250;Height=820;MinWidth=820;MinHeight=560;WindowStartupLocation=WindowStartupLocation.CenterScreen;
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.CanResize;Background=Dark;FontFamily=new FontFamily("Segoe UI");FontSize=14;Foreground=Ink;
            InitializeAsterWindow();
            WindowState=WindowState.Maximized;
            PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F11&&opened&&!busy){ToggleFullscreen();e.Handled=true;}else if(e.Key==Key.L&&(Keyboard.Modifiers&(ModifierKeys.Control|ModifierKeys.Shift))==(ModifierKeys.Control|ModifierKeys.Shift)&&opened&&!busy){e.Handled=true;Lock(true,true);}};
            Resources["ButtonStyle"]=(Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Setter Property='Foreground' Value='#EAF2FA'/><Setter Property='Background' Value='#3CFFFFFF'/><Setter Property='BorderBrush' Value='#37FFFFFF'/><Setter Property='BorderThickness' Value='1'/><Setter Property='Padding' Value='13,8'/><Setter Property='HorizontalContentAlignment' Value='Center'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='11' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.82'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Opacity' Value='0.65'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.38'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");
            Resources[typeof(GridViewColumnHeader)]=(Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='GridViewColumnHeader'><Setter Property='Background' Value='#27384C'/><Setter Property='Foreground' Value='#E6EDF5'/><Setter Property='BorderBrush' Value='#465870'/><Setter Property='Padding' Value='8,6'/></Style>");
            Resources[typeof(ContextMenu)]=(Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ContextMenu'><Setter Property='Background' Value='#25354A'/><Setter Property='Foreground' Value='#F1F6FC'/><Setter Property='BorderBrush' Value='#64748B'/><Setter Property='Padding' Value='5'/></Style>");
            Resources[typeof(MenuItem)]=(Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='MenuItem'><Setter Property='Foreground' Value='#F1F6FC'/><Setter Property='Padding' Value='9,6'/></Style>");
            try {cfg=Store.Load();if(cfg!=null)box=new Sandbox(cfg);}catch(Exception e){configError=e.Message;}
            if(Native.Elevated())configError="AsterDesk must run as a normal Windows user; only the storage helper should be elevated. Relaunch without Run as administrator.";
            StartAxys();
            Closing+=OnClosing;
            timer.Interval=TimeSpan.FromSeconds(1);timer.Tick+=(s,e)=>{if(clock!=null)clock.Text=DateTime.Now.ToString(prefs!=null&&prefs.ShowSeconds?"ddd  HH:mm:ss":"ddd  HH:mm");if(opened&&!busy&&prefs.AutoLockMinutes>0&&Native.IdleMinutes()>=prefs.AutoLockMinutes)Lock(false);};timer.Start();
            visibilityTimer.Interval=TimeSpan.FromMilliseconds(120);visibilityTimer.Tick+=(s,e)=>UpdateLockAffordance();visibilityTimer.Start();
            Activated+=(s,e)=>UpdateLockAffordance();Deactivated+=(s,e)=>Dispatcher.BeginInvoke(new Action(UpdateLockAffordance),DispatcherPriority.Background);
            StateChanged+=(s,e)=>{UpdateAsterChrome();UpdateLockAffordance();};Closed+=(s,e)=>{StopZyrenLogin();visibilityTimer.Stop();timer.Stop();CloseStrip();StopAxysServices();};
            StartAxysServices();
        }
        void OnClosing(object s, CancelEventArgs e){
            if(allowClose)return;
            if(busy){e.Cancel=true;return;}
            if(lockFailed){
                if(MessageBox.Show(this,"The vault lock was not verified and it may still be accessible. Exit anyway? This does not confirm protection.","Exit with unverified vault",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes){allowClose=true;return;}
                e.Cancel=true;return;
            }
            if(opened || (cfg!=null&&Store.Marker(cfg))){e.Cancel=true;Dispatcher.BeginInvoke(new Action(async()=>await Lock(true)));}
        }
        TextBlock T(string text,double size=14,Brush brush=null,bool bold=false){return new TextBlock{Text=text,FontSize=size,Foreground=brush??Ink,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};}
        Button B(string text,Action click,bool primary=false){var b=new Button{Content=text,Style=(Style)Resources["ButtonStyle"],Margin=new Thickness(3),MinHeight=34};if(primary){b.Background=Accent;b.Foreground=Contrast(Accent);b.BorderBrush=Accent;}b.Click+=(s,e)=>{try{click();}catch(Exception ex){Notice(ex.Message);}};return b;}
        void Notice(string text){MessageBox.Show(this,text,"AsterDesk",MessageBoxButton.OK,MessageBoxImage.Information);}
        Border Card(UIElement child,Thickness padding,double radius=14){return new Border{Background=GlassBrush("#C13B4C67","#A11B2B42"),BorderBrush=Edge,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(radius),Padding=padding,Child=child};}
        StackPanel V(){return new StackPanel{Orientation=Orientation.Vertical};}
        StackPanel H(){return new StackPanel{Orientation=Orientation.Horizontal};}
        void Gap(Panel p,double h=12){p.Children.Add(new Border{Height=h});}
        TextBox Field(string value=""){return new TextBox{Text=value,Background=Dark,BorderBrush=Edge,Foreground=Ink,Padding=new Thickness(9),MinHeight=32};}
        ComboBox Select(IEnumerable<string> options,string current=null){var c=new ComboBox{ItemsSource=options,SelectedItem=current,MinHeight=34,Margin=new Thickness(0,5,0,5)};if(c.SelectedIndex<0)c.SelectedIndex=0;return c;}
        ScrollViewer Scroll(UIElement child){return new ScrollViewer{Content=child,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};}
        Brush Wallpaper(){
            string name=opened&&!busy&&prefs!=null?prefs.Wallpaper:"Zyren";
            if(name=="Custom"&&cfg!=null&&prefs!=null&&!String.IsNullOrEmpty(prefs.WallpaperFile)){
                try{string file=Path.Combine(cfg.Files,prefs.WallpaperFile);Store.RequireInside(cfg.Files,file);return new ImageBrush(ReadBitmap(file,1920)){Stretch=Stretch.UniformToFill};}catch{}
            }
            string[] shades=name=="Zyren"?new[]{"#151026","#514279","#22203E"}:name=="Slate"?new[]{"#101720","#33445B","#182539"}:name=="Ember"?new[]{"#1C1529","#694455","#32283B"}:name=="Forest"?new[]{"#0D232B","#285A52","#132D37"}:name=="Axys"?new[]{"#141625","#355362","#242841"}:new[]{"#17223A","#477D91","#303451"};
            var g=new LinearGradientBrush{StartPoint=new Point(.05,0),EndPoint=new Point(.95,1)};
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(shades[0]),0));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(shades[1]),.52));
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(shades[2]),1));
            var area=new RectangleGeometry(new Rect(0,0,1600,1000));var drawing=new DrawingGroup{ClipGeometry=area};
            drawing.Children.Add(new GeometryDrawing(g,null,area));
            var glow=new RadialGradientBrush((Color)ColorConverter.ConvertFromString(name=="Zyren"?"#B39472DB":"#9057C5CF"),Colors.Transparent){Center=new Point(.68,.26),GradientOrigin=new Point(.68,.26),RadiusX=.64,RadiusY=.58};
            drawing.Children.Add(new GeometryDrawing(glow,null,area));
            var night=new RadialGradientBrush((Color)ColorConverter.ConvertFromString("#DA100D21"),Colors.Transparent){Center=new Point(.08,.96),GradientOrigin=new Point(.08,.96),RadiusX=.9,RadiusY=.7};
            drawing.Children.Add(new GeometryDrawing(night,null,area));
            if(name=="Zyren"){
                var ribbon=Geometry.Parse("M -120,720 C 260,180 450,70 760,300 C 1020,498 1230,495 1720,-100 L 1720,200 C 1280,718 1010,770 710,535 C 440,322 210,400 -120,950 Z");
                drawing.Children.Add(new GeometryDrawing(GlassBrush("#ABAD8CF6","#102C194A"),null,ribbon));
                var edge=Geometry.Parse("M -120,720 C 260,180 450,70 760,300 C 1020,498 1230,495 1720,-100");
                drawing.Children.Add(new GeometryDrawing(null,new Pen(BrushOf("#62E2D4FF"),2),edge));
                var second=Geometry.Parse("M -50,1000 C 470,500 700,660 980,790 C 1230,905 1450,690 1670,480 L 1670,1000 Z");
                drawing.Children.Add(new GeometryDrawing(GlassBrush("#3C9472DB","#E016102D"),null,second));
            }
            if(name=="Axys"){
                var band=Geometry.Parse("M 0,140 C 420,65 610,270 780,420 C 970,600 1260,620 1600,350 L 1600,570 C 1210,850 905,730 690,520 C 460,300 260,275 0,350 Z");
                drawing.Children.Add(new GeometryDrawing(GlassBrush("#164CC7B7","#747BC5E4"),null,band));
                var lower=Geometry.Parse("M 0,760 C 360,500 690,530 920,735 C 1150,930 1400,825 1600,670 L 1600,1000 L 0,1000 Z");
                drawing.Children.Add(new GeometryDrawing(GlassBrush("#34456CA5","#C112182C"),null,lower));
            }
            if(name=="Aurora"){
                var ribbon=Geometry.Parse("M 0,690 C 390,315 645,280 940,375 C 1190,457 1390,370 1600,170 L 1600,340 C 1370,540 1200,590 920,492 C 640,395 395,440 0,845 Z");
                drawing.Children.Add(new GeometryDrawing(GlassBrush("#1657CBD0","#606D7CC6"),null,ribbon));
                var ribbon2=Geometry.Parse("M 0,730 C 400,420 646,410 930,520 C 1180,617 1400,535 1600,350 L 1600,1000 L 0,1000 Z");
                drawing.Children.Add(new GeometryDrawing(GlassBrush("#30192140","#B3131D39"),null,ribbon2));
                var edge=Geometry.Parse("M 0,690 C 390,315 645,280 940,375 C 1190,457 1390,370 1600,170");
                drawing.Children.Add(new GeometryDrawing(null,new Pen(BrushOf("#3D9DE7ED"),1.4),edge));
            }
            return new DrawingBrush(drawing){Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,1600,1000)};
        }
        void ToggleFullscreen(bool save=true){
            if(!fullscreen){
                beforeFullscreenState=WindowState;Rect bounds=RestoreBounds;
                beforeFullscreen=bounds.IsEmpty?new Rect(0,0,1250,820):bounds;
                WindowState=WindowState.Normal;Left=0;Top=0;Width=SystemParameters.PrimaryScreenWidth;Height=SystemParameters.PrimaryScreenHeight;ResizeMode=ResizeMode.NoResize;fullscreen=true;
            }else{
                fullscreen=false;ResizeMode=ResizeMode.CanResize;WindowState=WindowState.Normal;
                Left=beforeFullscreen.X;Top=beforeFullscreen.Y;Width=Math.Max(MinWidth,beforeFullscreen.Width);Height=Math.Max(MinHeight,beforeFullscreen.Height);
                WindowState=beforeFullscreenState==WindowState.Minimized?WindowState.Normal:beforeFullscreenState;
            }
            UpdateAsterChrome();
            if(!fullscreen){ReleaseFullscreenMarks();if(prefs==null||!prefs.HideHostTaskbar)RestoreHostTaskbar();}else UpdateFullscreenMarks();
            if(save&&opened&&prefs!=null){prefs.Fullscreen=fullscreen;Store.SavePrefs(cfg,prefs);}
        }
        void ApplyAccent(Brush old,DependencyObject obj){
            var text=obj as TextBlock;if(text!=null&&Object.ReferenceEquals(text.Foreground,old))text.Foreground=Accent;
            var button=obj as Button;if(button!=null&&Object.ReferenceEquals(button.Background,old)){button.Background=Accent;button.BorderBrush=Accent;button.Foreground=Contrast(Accent);}
            int count=VisualTreeHelper.GetChildrenCount(obj);for(int i=0;i<count;i++)ApplyAccent(old,VisualTreeHelper.GetChild(obj,i));
        }
        Brush Contrast(Brush b){var x=b as SolidColorBrush;if(x==null)return Ink;double lum=(x.Color.R*.299+x.Color.G*.587+x.Color.B*.114);return lum>125?Dark:Ink;}
        void SetAccent(string hex){
            if(!System.Text.RegularExpressions.Regex.IsMatch(hex??"","^#[0-9a-fA-F]{6}$"))throw new IOException("Use #RRGGBB, for example #9DE9E3.");
            Brush old=Accent;Accent=BrushOf(hex);prefs.Accent=hex;Store.SavePrefs(cfg,prefs);ApplyAccent(old,root);
            
        }
        void NewRoot(){ResetFrost();root=new Grid{Background=Wallpaper(),ClipToBounds=true};root.LayoutUpdated+=(s,e)=>UpdateFrost();Content=root;}
        void ShowGate(string message=null){
            if(fullscreen)ToggleFullscreen(false);
            ClearPanels();CloseStrip();NewRoot();clock=null;state=null;ApplyCapture(this,true);
            var top=new Grid{Height=48,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(18,10,18,0)};
            var brand=BrandHeader("AsterDesk");brand.HorizontalAlignment=HorizontalAlignment.Left;top.Children.Add(brand);
            var controls=H();controls.HorizontalAlignment=HorizontalAlignment.Right;controls.Children.Add(B("—",()=>WindowState=WindowState.Minimized));controls.Children.Add(B("□",()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized));controls.Children.Add(B("×",()=>Close()));
            top.Children.Add(controls);HookWindowDrag(top);root.Children.Add(top);
            var body=V();body.Width=500;body.HorizontalAlignment=HorizontalAlignment.Center;body.VerticalAlignment=VerticalAlignment.Center;
            body.Children.Add(AsterMark(76));Gap(body,8);
            var title=T(cfg==null?"Your private desktop":"AsterDesk",34,Ink,true);title.TextAlignment=TextAlignment.Center;body.Children.Add(title);Gap(body,12);
            if(message!=null&&message.Length>470)message=message.Substring(0,470)+"… (view report for details)";
            var line=T(configError??(message??(cfg==null?"Create a password-protected desktop on your PC.":(lockVerified?"Vault detached · "+(cfg.EncryptionVerified?"secure session closed":"encryption not verified"):"No verified active session. Unlock or check the stored vault."))),15,Ink);line.TextAlignment=TextAlignment.Center;body.Children.Add(line);Gap(body,20);
            if(configError==null){
                if(cfg==null){body.Children.Add(B("Set up encrypted storage",()=>ShowSetup(),true));body.Children.Add(B("Recover existing encrypted VHDX",async()=>await ChooseExisting()));}
                else{
                    bool accessible=Store.Marker(cfg);
                    if(accessible){body.Children.Add(T("Warning: the vault is currently accessible to Windows. Lock it before opening a new session.",13,BrushOf("#F4C99D")));Gap(body,8);}
                    if(!cfg.EncryptionVerified&&File.Exists(cfg.Image))body.Children.Add(B("Finish existing vault setup",async()=>await AdoptExisting(),true));
                    else {var unlockButton=B("Unlock desktop",async()=>await Unlock(),true);unlockButton.IsEnabled=!accessible;body.Children.Add(unlockButton);}
                    body.Children.Add(B(lockFailed?"Retry lock and verification":"Verify / lock stored vault",async()=>await Lock(false),accessible||lockFailed));
                    if(lockFailed){
                        body.Children.Add(T("Lock recovery · close host windows using "+cfg.Letter+":, then retry. Do not assume the vault is protected.",13,BrushOf("#F4C99D")));
                        body.Children.Add(B("Exit without verified lock…",()=>Close()));
                    }
                    if(!File.Exists(cfg.Image)&&Directory.Exists(Path.GetDirectoryName(cfg.Image)))body.Children.Add(B("Forget missing image",()=>{
                        if(MessageBox.Show(this,"Forget this missing image setup? No image or other file will be deleted.","Forget configuration",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
                        if(File.Exists(cfg.Image))throw new IOException("The image now exists. Refusing to forget it.");
                        File.Delete(Store.ConfigFile);cfg=null;box=null;lockVerified=false;ShowGate("Missing-image configuration removed.");
                    }));
                    if(!cfg.EncryptionVerified&&File.Exists(cfg.Image)){
                        body.Children.Add(T("This saved image has not completed AsterDesk registration. If Windows BitLocker has finished encrypting it, choose Finish existing vault setup.",12,BrushOf("#F4C99D")));
                        if(lockVerified)body.Children.Add(B("Forget incomplete setup (keep image)",()=>{
                            if(MessageBox.Show(this,"Forget only this detached, incomplete setup? The image file will be retained for inspection.","Forget setup",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
                            File.Delete(Store.ConfigFile);cfg=null;box=null;lockVerified=false;ShowGate("Incomplete image retained. Choose a new filename for your next setup.");
                        }));
                    }
                }
            }
            if(!String.IsNullOrEmpty(lastDiagnostic)){Gap(body,8);body.Children.Add(B("View / copy last storage report",ShowDiagnostic));}
            Gap(body,4);body.Children.Add(B("Replay guided tutorial",()=>ShowTutorial(false)));
            Gap(body,8);body.Children.Add(T("Windows BitLocker storage  ·  Sandboxie isolation (optional, separate setup)",12,Muted));
            var gateCard=Card(body,new Thickness(26,25,26,24),24);gateCard.Background=BrushOf("#EB1B1629");ClipRounded(gateCard,24);gateCard.HorizontalAlignment=HorizontalAlignment.Center;gateCard.VerticalAlignment=VerticalAlignment.Center;
            var gateScroll=Scroll(gateCard);gateScroll.Margin=new Thickness(12,70,12,16);gateScroll.VerticalAlignment=VerticalAlignment.Center;root.Children.Add(gateScroll);
        }
        async Task ChooseExisting(){
            if(busy||cfg!=null)return;
            try{
                var dialog=new OpenFileDialog{Filter="Existing virtual disk (*.vhdx)|*.vhdx",CheckFileExists=true,Multiselect=false};
                if(dialog.ShowDialog(this)!=true)return;
                string sizeText=Ask("Existing vault capacity","Enter the original vault capacity in GiB.","32");
                if(sizeText==null)return;int gb;
                if(!int.TryParse(sizeText,out gb)||gb<4||gb>256)throw new IOException("Capacity must be 4–256 GiB.");
                string letter=Ask("Private drive letter","Enter the original private drive letter (not the drive that stores the VHDX).","V");
                if(letter==null)return;letter=letter.Trim().TrimEnd(':').ToUpperInvariant();
                var candidate=new VaultConfig{Image=Path.GetFullPath(dialog.FileName),Letter=letter,VaultId=Guid.NewGuid().ToString("N"),SizeGB=gb};
                if(!candidate.Valid)throw new IOException("Check the VHDX location, original drive letter and capacity.");
                cfg=candidate;Store.Save(cfg);box=new Sandbox(cfg);
                await AdoptExisting();
            }catch(Exception ex){busy=false;ShowGate(ex.Message);}
        }
        async Task AdoptExisting(){
            if(busy||cfg==null||cfg.EncryptionVerified)return;
            if(!File.Exists(cfg.Image)){Notice("The stored image was not found. Do not create another image over it.");return;}
            if(MessageBox.Show(this,"Use the existing VHDX?\n"+cfg.Image+"\nPrivate drive "+cfg.Letter+": · "+cfg.SizeGB+" GiB\n\nAsterDesk will verify full encryption, briefly lock it and ask for the existing password. No disk will be formatted or recreated. Close any Explorer windows or apps using the private drive first.","Finish existing vault setup",MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes){ShowGate();return;}
            Busy("Recovering encrypted vault","Verifying your existing disk without allocating or formatting a new one.");
            try{
                var result=await RunStorage(cfg,"Adopt");busy=false;
                if(result.Success&&Store.Marker(cfg)){cfg.EncryptionVerified=true;Store.Save(cfg);OpenSession();return;}
                ShowGate("The existing vault was not registered. "+result.Report.Message);
            }catch(Exception ex){busy=false;ShowGate("Recovery was not verified: "+ex.Message);}
        }
        void ShowDiagnostic(){
            if(String.IsNullOrEmpty(lastDiagnostic)){Notice("No storage operation has run in this session.");return;}
            var w=new Window{Owner=this,Title="Storage diagnostic · AsterDesk",Width=620,Height=380,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Dark,Foreground=Ink};
            var p=new DockPanel{Margin=new Thickness(18)};var actions=H();actions.HorizontalAlignment=HorizontalAlignment.Right;
            actions.Children.Add(B("Copy report",()=>{Clipboard.SetText(lastDiagnostic);Notice("Diagnostic copied. It contains no vault password.");},true));actions.Children.Add(B("Close",()=>w.Close()));
            DockPanel.SetDock(actions,Dock.Bottom);p.Children.Add(actions);
            var text=Field(lastDiagnostic);text.IsReadOnly=true;text.AcceptsReturn=true;text.TextWrapping=TextWrapping.Wrap;text.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;p.Children.Add(text);w.Content=p;w.ShowDialog();
        }
        VaultConfig Candidate(string path,string size,string letter){
            if(String.IsNullOrEmpty(letter))throw new IOException("No private drive letter is available.");
            string full=Path.GetFullPath(path);
            if(File.Exists(full)||Directory.Exists(full))throw new IOException("Choose a new file, not an existing disk.");
            if(full.Length<4||full[1]!=':'||full[2]!='\\'||full.Substring(2).Contains(":")||!Directory.Exists(Path.GetDirectoryName(full))||!Path.GetExtension(full).Equals(".vhdx",StringComparison.OrdinalIgnoreCase))throw new IOException("Select a new .vhdx file inside an existing folder.");
            return new VaultConfig{Image=full,Letter=letter,VaultId=Guid.NewGuid().ToString("N"),SizeGB=int.Parse(size)};
        }
        void ShowSetup(string initialPath=null,string initialSize=null,string initialLetter=null,string message=null){
            NewRoot();
            var body=V();body.Width=610;body.Children.Add(T("Create encrypted storage",29,Ink,true));Gap(body,7);
            body.Children.Add(T("Your vault runs on Windows BitLocker. Choose where it lives, then create a password-protected virtual disk.",14,Muted));Gap(body,20);
            if(!String.IsNullOrEmpty(message)){if(message.Length>420)message=message.Substring(0,420)+"… (see report)";var info=T(message,13,BrushOf("#F3D0A3"));body.Children.Add(Card(info,new Thickness(12)));Gap(body,8);}
            body.Children.Add(T("Vault image location",13,Ink,true));
            var row=new DockPanel();var path=Field(initialPath??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"AsterVault.vhdx"));
            var browse=B("Browse…",()=>{var d=new SaveFileDialog{Filter="Virtual disk (*.vhdx)|*.vhdx",DefaultExt=".vhdx",AddExtension=true,FileName="AsterVault.vhdx",OverwritePrompt=false};if(d.ShowDialog(this)==true)path.Text=d.FileName;});
            DockPanel.SetDock(browse,Dock.Right);row.Children.Add(browse);row.Children.Add(path);body.Children.Add(row);
            Gap(body,8);var capacity=H();var cp=V();cp.Width=288;cp.Children.Add(T("Capacity (GiB)",13,Ink,true));var size=Select(new[]{"4","8","16","32","64","128","256"},initialSize??"16");cp.Children.Add(size);capacity.Children.Add(cp);
            var lp=V();lp.Width=295;lp.Margin=new Thickness(14,0,0,0);lp.Children.Add(T("Private drive letter",13,Ink,true));
            var free=Enumerable.Range('D',23).Select(n=>((char)n).ToString()).Where(x=>!DriveInfo.GetDrives().Any(y=>y.Name.StartsWith(x+":",StringComparison.OrdinalIgnoreCase))).ToList();
            var letter=Select(free,free.Contains(initialLetter??"V")?(initialLetter??"V"):null);lp.Children.Add(letter);capacity.Children.Add(lp);body.Children.Add(capacity);
            var local=T("",13,Muted);body.Children.Add(local);
            Action refreshFree=()=>{try{string full=Path.GetFullPath(path.Text);var d=new DriveInfo(Path.GetPathRoot(full));if(!d.IsReady){local.Text="Destination drive is not ready.";return;}long need=long.Parse((string)size.SelectedItem)*1024*1024*1024;local.Text=d.Name+"  ·  "+d.DriveFormat+"  ·  "+HumanBytes(d.AvailableFreeSpace)+" free   "+(d.AvailableFreeSpace>=need+256*1024*1024?"· capacity available":"· insufficient space");}catch{local.Text="Choose a valid local image path.";}};path.TextChanged+=(s,e)=>refreshFree();size.SelectionChanged+=(s,e)=>refreshFree();refreshFree();
            Gap(body,17);body.Children.Add(T("After allocation, Windows will prompt for a strong password twice. First creation encrypts the entire fixed-size image; do not use the vault until verification succeeds. Losing your password can permanently lose your files.",13,Muted));
            Gap(body,12);var actions=H();
            actions.Children.Add(B("Back",()=>ShowGate()));
            actions.Children.Add(B("Check prerequisites",async()=>{
                if(busy)return;
                try{
                    var c=Candidate(path.Text,(string)size.SelectedItem,(string)letter.SelectedItem);
                    Busy("Checking your system","This is read-only. Accept the Windows administrator prompt.");
                    var result=await RunStorage(c,"Preflight");busy=false;
                    ShowSetup(c.Image,c.SizeGB.ToString(),c.Letter,result.Success?result.Report.Message+" You can create the vault.":result.Report.Message);
                }catch(Exception ex){busy=false;ShowSetup(path.Text,size.SelectedItem as string,letter.SelectedItem as string,ex.Message);}
            }));
            actions.Children.Add(B("Create encrypted disk",async()=>{
                if(busy)return;
                try{
                    var c=Candidate(path.Text,(string)size.SelectedItem,(string)letter.SelectedItem);
                    cfg=c;Store.Save(cfg);box=new Sandbox(cfg);
                    Busy("Creating your vault","Complete the Windows password prompt. Disk allocation and full encryption can take some time.");
                    var result=await RunStorage(c,"Create");busy=false;
                    if(result.Success&&Store.Marker(cfg)){cfg.EncryptionVerified=true;Store.Save(cfg);OpenSession();return;}
                    if(!result.Report.ImageCreated&&!File.Exists(c.Image)&&Directory.Exists(Path.GetDirectoryName(c.Image))){
                        File.Delete(Store.ConfigFile);cfg=null;box=null;
                        ShowSetup(c.Image,c.SizeGB.ToString(),c.Letter,result.Report.Message+" — phase: "+result.Report.Phase);
                    }else ShowGate("Creation was not verified. The image/setup has been preserved for inspection. "+result.Report.Message);
                }catch(Exception ex){busy=false;if(cfg==null)ShowSetup(path.Text,size.SelectedItem as string,letter.SelectedItem as string,ex.Message);else ShowGate(ex.Message);}
            },true));body.Children.Add(actions);
            if(!String.IsNullOrEmpty(lastDiagnostic))body.Children.Add(B("View / copy storage report",ShowDiagnostic));
            var card=Card(Scroll(body),new Thickness(28),22);card.MaxHeight=Math.Max(410,ActualHeight-36);card.HorizontalAlignment=HorizontalAlignment.Center;card.VerticalAlignment=VerticalAlignment.Center;root.Children.Add(card);
        }
        async Task<StorageResult> RunStorage(VaultConfig c,string action){
            var phase=progressPhase;var detail=progressDetail;var bar=storageProgress;
            var progress=new Progress<StorageReport>(p=>{
                if(!busy)return;
                if(phase!=null)phase.Text=p.Phase;
                if(detail!=null)detail.Text=p.Message;
                if(bar!=null){bar.IsIndeterminate=p.Percent<0;if(p.Percent>=0)bar.Value=Math.Max(0,Math.Min(100,p.Percent));}
            });
            var result=await Native.VaultAction(c,action,progress);lastDiagnostic=result.Diagnostic(action);
            return result;
        }
        async Task Unlock(){
            if(busy||cfg==null)return;
            if(Store.Marker(cfg)){Notice("The drive is already accessible. Use Verify / lock stored vault first.");return;}
            Busy("Unlocking desktop","Enter your password in the administrator storage helper.");
            try{
                var result=await RunStorage(cfg,"Unlock");busy=false;
                if(result.Success&&Store.Marker(cfg)){cfg.EncryptionVerified=true;Store.Save(cfg);OpenSession();return;}
                ShowGate("Unlock was not verified. "+result.Report.Message);
            }catch(Exception ex){busy=false;ShowGate("Unlock failed: "+ex.Message);}
        }
        void Busy(string title,string detail){
            busy=true;ClearPanels();CloseStrip();NewRoot();
            var p=V();p.Width=540;p.VerticalAlignment=VerticalAlignment.Center;p.HorizontalAlignment=HorizontalAlignment.Center;
            p.Children.Add(T(title,29,Ink,true));Gap(p,11);progressPhase=T("Waiting for storage helper",16,Accent,true);p.Children.Add(progressPhase);Gap(p,4);
            progressDetail=T(detail,14,Muted);p.Children.Add(progressDetail);Gap(p,20);
            storageProgress=new ProgressBar{IsIndeterminate=true,Minimum=0,Maximum=100,Height=8,Foreground=Accent,Background=Dark};p.Children.Add(storageProgress);
            Gap(p,12);p.Children.Add(T("Keep this window open. If the administrator helper asks for input, finish it in that window.",12,Muted));
            var card=Card(p,new Thickness(28),22);card.HorizontalAlignment=HorizontalAlignment.Center;card.VerticalAlignment=VerticalAlignment.Center;root.Children.Add(card);
        }
        void OpenSession(){
            if(!Store.Marker(cfg))throw new IOException("The vault identity check failed.");
            try{prefs=Store.ReadPrefs(cfg);}catch(Exception ex){prefs=new DesktopPrefs();Notice("Existing desktop preferences could not be read. "+ex.Message);}
            if(!prefs.ZyrenThemeSeen){
                // Upgrade only previous stock defaults. Preserve custom choices and vault data.
                if(prefs.Wallpaper=="Axys")prefs.Wallpaper="Zyren";
                if(prefs.Accent=="#9DE9E3"||prefs.Accent=="#A7E9EA")prefs.Accent="#9472DB";
                prefs.ZyrenThemeSeen=true;
                try{Store.SavePrefs(cfg,prefs);}catch{}
            }
            try{Accent=BrushOf(prefs.Accent);}catch{Accent=AccentDefault;}
            opened=true;lockVerified=false;lockFailed=false;box=new Sandbox(cfg);
            if(pendingTamperMode!=null){string old=prefs.TamperMode;try{prefs.TamperMode=pendingTamperMode;Store.SavePrefs(cfg,prefs);}catch(Exception ex){prefs.TamperMode=old;Notice(ex.Message);}pendingTamperMode=null;}
            ShowDesktop();ApplySessionCapture();
            if(prefs.Fullscreen&&!fullscreen)ToggleFullscreen(false);
            PlayZyrenLogin();
        }
        async Task Lock(bool closeAfter,bool immediate=false){
            if(busy||cfg==null)return;
                        // Hide synchronously before building the busy view, awaiting a task, or prompting.
            // The vault is not claimed locked until the helper confirms detachment.
            try{
                if(closeAfter||immediate){busy=true;Hide();CloseStrip();}
                StopZyrenLogin();ReleaseFullscreenMarks();
                foreach(var tab in suppressedTabs.Values.ToArray())HostTaskbar.SetVisible(tab,lastPrivateIds,true);suppressedTabs.Clear();
                Busy("Locking your desktop…","Stopping private applications and verifying storage detachment. Do not switch off the PC until this finishes.");
                await operationGate.WaitAsync();
                StorageResult result;string stopWarning=null;
                try {
                    progressPhase.Text="Stopping private applications";
                    try{await Task.Run(()=>box.Stop());}catch(Exception ex){stopWarning=ex.Message;progressDetail.Text="Application stop not confirmed. Attempting non-forced storage lock.";}
                    // Release native icon handles, image views, audio objects and UI references before locking.
                    ReleaseAxysViews();await Task.Delay(250);
                    await Task.WhenAny(Task.Run(()=>{GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();}),Task.Delay(600));
                    progressDetail.Text=stopWarning==null?"Force-locking the verified encrypted vault…":"Application stop not confirmed. Attempting a single non-forced lock.";
                    result=stopWarning==null?await RunStorage(cfg,"Lock"):await RunStorage(cfg,"SafeLock");
                }
                finally { operationGate.Release(); }
                if(!result.Success||Store.Marker(cfg))throw new IOException(result.Report.Message+" The vault detachment was not confirmed.");
                busy=false;opened=false;lockVerified=true;lockFailed=false;prefs=null;suppressedTabs.Clear();
                if(stopWarning!=null){ShowGate("Vault detached, but private app termination could not be verified: "+stopWarning);if(!IsVisible){Show();Activate();}}
                else if(closeAfter){allowClose=true;Close();}else ShowGate(cfg.EncryptionVerified?"Locked · encrypted vault detached":"Image detached · encryption was not verified");
            }catch(Exception ex){
                busy=false;opened=false;lockVerified=false;lockFailed=true;prefs=null;RestoreHostTaskbar();
                ShowGate("Lock NOT verified. "+ex.Message+" Use Retry lock and verification to retry.");
                if(!IsVisible){Show();WindowState=WindowState.Normal;Activate();}
                // The persistent recovery screen reports the failure without a blocking modal loop.
            }
        }
        async void ConfirmLock(){
            if(!opened||busy)return;
            if(MessageBox.Show(this,"Lock and close AsterDesk? Private apps will stop and the vault will be forcibly locked. Unsaved writes may be lost or corrupted.","Lock desktop",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes)await Lock(true);
        }
        void ShowDesktop(){
            ClearPanels();NewRoot();
            var layout=new Grid();layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(58)});layout.RowDefinitions.Add(new RowDefinition());layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(96)});
            root.Children.Add(layout);
            var top=new DockPanel{LastChildFill=true,Background=Brushes.Transparent};
            var brand=BrandHeader("AsterDesk");brand.Margin=new Thickness(15,0,15,0);DockPanel.SetDock(brand,Dock.Left);top.Children.Add(brand);
            var controls=H();controls.Children.Add(B("—",()=>WindowState=WindowState.Minimized));controls.Children.Add(B("□",()=>{if(fullscreen)ToggleFullscreen();else WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}));controls.Children.Add(B("F11",()=>ToggleFullscreen()));controls.Children.Add(ActionIcon("Lock","\uE72E",ConfirmLock));DockPanel.SetDock(controls,Dock.Right);top.Children.Add(controls);
            clock=T(DateTime.Now.ToString("ddd  HH:mm"),13,Muted);clock.Margin=new Thickness(12,0,12,0);DockPanel.SetDock(clock,Dock.Right);top.Children.Add(clock);
            state=T("Vault open",12,Muted);state.HorizontalAlignment=HorizontalAlignment.Center;top.Children.Add(state);
            HookWindowDrag(top);
            var topCard=Card(top,new Thickness(7,3,7,3),15);ClipRounded(topCard,15);Frost(topCard);topCard.Margin=new Thickness(12,8,12,2);Grid.SetRow(topCard,0);layout.Children.Add(topCard);
            desk=new Canvas{ClipToBounds=true,Background=Brushes.Transparent};desk.SizeChanged+=(s,e)=>ReflowPanels();Grid.SetRow(desk,1);layout.Children.Add(desk);
            BuildDesktopShortcuts();
            var statusBox=V();statusBox.Children.Add(T("Private storage",13,Accent,true));statusBox.Children.Add(T("Encrypted virtual drive "+cfg.Letter+":",13,Ink));statusBox.Children.Add(T("Accessible while this session is open",12,Muted));try{var d=new DriveInfo(cfg.Root);statusBox.Children.Add(T(HumanBytes(d.AvailableFreeSpace)+" free / "+HumanBytes(d.TotalSize),12,Muted));var storage=new ProgressBar{Height=5,Width=180,Minimum=0,Maximum=100,Value=100.0*(d.TotalSize-d.AvailableFreeSpace)/d.TotalSize,Foreground=Accent};storage.Margin=new Thickness(0,8,0,0);statusBox.Children.Add(storage);}catch{}
            var card=Card(statusBox,new Thickness(15));Canvas.SetRight(card,27);Canvas.SetTop(card,28);desk.Children.Add(card);
            dock=H();dock.HorizontalAlignment=HorizontalAlignment.Center;var dockCard=Card(new ScrollViewer{Content=dock,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled},new Thickness(8,3,8,3),24);ClipRounded(dockCard,24);Frost(dockCard);dockCard.MaxWidth=Math.Max(360,ActualWidth-40);dockCard.HorizontalAlignment=HorizontalAlignment.Stretch;dockCard.Margin=new Thickness(12,4,12,8);dockCard.VerticalAlignment=VerticalAlignment.Center;
            layout.SizeChanged+=(s,e)=>dockCard.MaxWidth=Math.Max(360,layout.ActualWidth-40);Grid.SetRow(dockCard,2);layout.Children.Add(dockCard);UpdateDock();
            RevealZyren(topCard,desk,dockCard);
            ShowStrip();

        }
        void ShowStrip(){
            CloseStrip();
            // Separate topmost widget only appears when Aster is not foreground.
            lockStrip=new Window{Title="Aster quick lock",Width=56,Height=50,ResizeMode=ResizeMode.NoResize,WindowStyle=WindowStyle.None,ShowInTaskbar=false,Topmost=true,ShowActivated=false,AllowsTransparency=true,Background=Brushes.Transparent,WindowStartupLocation=WindowStartupLocation.Manual};
            lockStrip.Left=SystemParameters.WorkArea.Right-68;lockStrip.Top=SystemParameters.WorkArea.Top+12;
            var b=ActionIcon("","\uE72E",async()=>await Lock(true,true),true);b.Margin=new Thickness(3);b.ToolTip="Quick lock · hide and secure immediately";lockStrip.Content=b;NonActivating(lockStrip);
            // A tiny nearly transparent target at the physical primary screen corner.
            hotCorner=new Window{Title="Aster emergency corner",Width=5,Height=5,ResizeMode=ResizeMode.NoResize,WindowStyle=WindowStyle.None,ShowInTaskbar=false,Topmost=true,ShowActivated=false,AllowsTransparency=true,Background=BrushOf("#01000000"),WindowStartupLocation=WindowStartupLocation.Manual};
            hotCorner.Left=SystemParameters.PrimaryScreenWidth-5;hotCorner.Top=0;hotCorner.Content=new Border{Background=BrushOf("#01000000")};
            hotCorner.PreviewMouseLeftButtonDown+=async(s,e)=>{e.Handled=true;await Lock(true,true);};NonActivating(hotCorner);hotCorner.Show();
            UpdateLockAffordance();
        }
        void UpdateLockAffordance(){
            if(lockStrip==null||!opened||busy)return;
            bool outside=WindowState==WindowState.Minimized||!Native.AsterForeground();
            if(fullscreen)UpdateFullscreenMarks();
            if(outside&&!lockStrip.IsVisible)lockStrip.Show();
            else if(!outside&&lockStrip.IsVisible)lockStrip.Hide();
        }
        void CloseStrip(){if(lockStrip!=null){lockStrip.Close();lockStrip=null;}if(hotCorner!=null){hotCorner.Close();hotCorner=null;}}
        void UpdateDock(){BuildAxysTaskbar();}
        void Restore(string title){DeskPanel x;if(panels.TryGetValue(title,out x)){x.Minimized=false;x.Border.Visibility=Visibility.Visible;Panel.SetZIndex(x.Border,++zIndex);UpdateDock();}}
        void ClearPanels(){ReleaseAxysViews();DisposeAudio();panels.Clear();desk=null;dock=null;shortcutGrid=null;ClearPrivateClipboard();}
        class DeskPanel { public Border Border; public bool Minimized, Maximized; public int SnapSide; public Rect Saved; public Action Closed; }
        void AddPanel(string title,UIElement content,double width,double height,Action closed=null){
            if(!opened||desk==null)return;
            if(panels.ContainsKey(title)){Restore(title);return;}
            width=Math.Min(width,Math.Max(360,desk.ActualWidth-18));height=Math.Min(height,Math.Max(260,desk.ActualHeight-18));
            var dp=new DeskPanel{Closed=closed};
            var frame=new Grid();frame.RowDefinitions.Add(new RowDefinition{Height=new GridLength(42)});frame.RowDefinitions.Add(new RowDefinition());frame.RowDefinitions.Add(new RowDefinition{Height=new GridLength(13)});
            var header=new DockPanel{LastChildFill=true,Background=GlassBrush("#5A61758D","#402F405C")};var buttons=H();
            buttons.Children.Add(B("—",()=>{dp.Minimized=true;dp.Border.Visibility=Visibility.Collapsed;UpdateDock();}));
            buttons.Children.Add(B("□",()=>ToggleMax(dp)));
            buttons.Children.Add(B("×",()=>ClosePanel(title)));DockPanel.SetDock(buttons,Dock.Right);header.Children.Add(buttons);
            var caption=T(title,15,Ink,true);caption.Margin=new Thickness(14,0,0,0);header.Children.Add(caption);frame.Children.Add(header);
            var inner=new Border{Padding=new Thickness(15),Child=content,Background=BrushOf("#55152238")};Grid.SetRow(inner,1);frame.Children.Add(inner);
            var grip=new Border{Background=BrushOf("#33425B"),Width=22,Height=12,HorizontalAlignment=HorizontalAlignment.Right,Cursor=Cursors.SizeNWSE};Grid.SetRow(grip,2);frame.Children.Add(grip);
            dp.Border=new Border{Child=frame,Width=width,Height=height,CornerRadius=new CornerRadius(18),BorderBrush=Edge,BorderThickness=new Thickness(1),Background=GlassBrush("#D0304259","#BC14243C"),ClipToBounds=true};
            ClipRounded(dp.Border,18);Frost(dp.Border);
            if(prefs!=null&&prefs.Effects)dp.Border.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Colors.Black,Opacity=.42,BlurRadius=23,ShadowDepth=8};
            panels[title]=dp;desk.Children.Add(dp.Border);Canvas.SetLeft(dp.Border,Math.Max(10,Math.Min(135+panels.Count*13,desk.ActualWidth-width-15)));Canvas.SetTop(dp.Border,30+panels.Count*15);
            dp.Border.PreviewMouseDown+=(s,e)=>Panel.SetZIndex(dp.Border,++zIndex);Panel.SetZIndex(dp.Border,++zIndex);if(prefs!=null&&prefs.Effects){var fade=new DoubleAnimation(0,1,Motion(150));dp.Border.BeginAnimation(UIElement.OpacityProperty,fade);}
            bool dragging=false;Point start=new Point(),origin=new Point();
            caption.MouseLeftButtonDown+=(s,e)=>{if(e.ClickCount==2){ToggleMax(dp);return;}if(dp.Maximized)return;dp.SnapSide=0;dragging=true;start=e.GetPosition(desk);origin=new Point(Canvas.GetLeft(dp.Border),Canvas.GetTop(dp.Border));caption.CaptureMouse();};
            caption.MouseMove+=(s,e)=>{if(!dragging)return;Point p=e.GetPosition(desk);Canvas.SetLeft(dp.Border,Math.Max(0,Math.Min(desk.ActualWidth-90,origin.X+p.X-start.X)));Canvas.SetTop(dp.Border,Math.Max(0,Math.Min(desk.ActualHeight-42,origin.Y+p.Y-start.Y)));};
            caption.MouseLeftButtonUp+=(s,e)=>{if(!dragging)return;dragging=false;caption.ReleaseMouseCapture();Point p=e.GetPosition(desk);if(p.X<22)Snap(dp,false);else if(p.X>desk.ActualWidth-22)Snap(dp,true);else if(p.Y<12)ToggleMax(dp);};
            bool resize=false;Point rs=new Point();double sw=0,sh=0;
            grip.MouseLeftButtonDown+=(s,e)=>{if(dp.Maximized)return;dp.SnapSide=0;resize=true;rs=e.GetPosition(desk);sw=dp.Border.Width;sh=dp.Border.Height;grip.CaptureMouse();};
            grip.MouseMove+=(s,e)=>{if(!resize)return;Point p=e.GetPosition(desk);dp.Border.Width=Math.Max(360,sw+p.X-rs.X);dp.Border.Height=Math.Max(260,sh+p.Y-rs.Y);};
            grip.MouseLeftButtonUp+=(s,e)=>{resize=false;grip.ReleaseMouseCapture();};UpdateDock();
        }
        void ToggleMax(DeskPanel p){p.SnapSide=0;if(p.Maximized){Canvas.SetLeft(p.Border,p.Saved.X);Canvas.SetTop(p.Border,p.Saved.Y);p.Border.Width=p.Saved.Width;p.Border.Height=p.Saved.Height;p.Maximized=false;}else{p.Saved=new Rect(Canvas.GetLeft(p.Border),Canvas.GetTop(p.Border),p.Border.Width,p.Border.Height);Canvas.SetLeft(p.Border,4);Canvas.SetTop(p.Border,4);p.Border.Width=Math.Max(360,desk.ActualWidth-8);p.Border.Height=Math.Max(260,desk.ActualHeight-8);p.Maximized=true;}}
        void Snap(DeskPanel p,bool right){p.Maximized=false;p.SnapSide=right?1:-1;double half=desk.ActualWidth/2;Canvas.SetLeft(p.Border,right?half+3:3);Canvas.SetTop(p.Border,3);p.Border.Width=Math.Max(360,half-6);p.Border.Height=Math.Max(260,desk.ActualHeight-6);}
        void ReflowPanels(){
            if(desk==null||desk.ActualWidth<100||desk.ActualHeight<100)return;
            foreach(var p in panels.Values.ToList()){
                if(p.Maximized){Canvas.SetLeft(p.Border,4);Canvas.SetTop(p.Border,4);p.Border.Width=Math.Max(360,desk.ActualWidth-8);p.Border.Height=Math.Max(260,desk.ActualHeight-8);}
                else if(p.SnapSide!=0)Snap(p,p.SnapSide>0);
                else {p.Border.Width=Math.Min(p.Border.Width,Math.Max(360,desk.ActualWidth-10));p.Border.Height=Math.Min(p.Border.Height,Math.Max(260,desk.ActualHeight-10));Canvas.SetLeft(p.Border,Math.Max(0,Math.Min(Canvas.GetLeft(p.Border),desk.ActualWidth-p.Border.Width)));Canvas.SetTop(p.Border,Math.Max(0,Math.Min(Canvas.GetTop(p.Border),desk.ActualHeight-p.Border.Height)));}
            }
        }
        void ClosePanel(string title){DeskPanel p;if(!panels.TryGetValue(title,out p))return;desk.Children.Remove(p.Border);panels.Remove(title);if(p.Closed!=null)p.Closed();UpdateDock();}
        static string HumanBytes(long n){if(n>=1024L*1024*1024)return (n/(1024.0*1024*1024)).ToString("0.0")+" GB";if(n>=1024*1024)return (n/(1024.0*1024)).ToString("0.0")+" MB";if(n>=1024)return (n/1024.0).ToString("0.0")+" KB";return n+" B";}
        string Ask(string title,string prompt,string initial){
            var w=new Window{Owner=this,Title=title,Width=420,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,Background=Dark,Foreground=Ink};
            ProtectDialog(w);var p=V();p.Margin=new Thickness(18);p.Children.Add(T(prompt,14,Ink));Gap(p);var field=Field(initial);p.Children.Add(field);Gap(p);var b=H();b.HorizontalAlignment=HorizontalAlignment.Right;b.Children.Add(B("Cancel",()=>w.DialogResult=false));b.Children.Add(B("Continue",()=>w.DialogResult=true,true));p.Children.Add(b);w.Content=p;w.Loaded+=(s,e)=>field.Focus();field.KeyDown+=(s,e)=>{if(e.Key==Key.Enter){w.DialogResult=true;e.Handled=true;}};
            return w.ShowDialog()==true?field.Text:null;
        }
        async Task ProtectedOperation(Action action){
            await operationGate.WaitAsync();
            try {
                if(!opened||busy||!Store.Marker(cfg))throw new InvalidOperationException("The desktop is locking or not open.");
                await Task.Run(action);
            } finally {operationGate.Release();}
        }
        async Task Launch(string file){
            if(!opened||busy)return;
            try{
                state.Text="Checking application sandbox…";
                await ProtectedOperation(()=>box.Launch(file));
                if(opened&&!busy)state.Text="Sandbox launch requested  ·  vault open";
            }catch(Exception ex){if(opened&&!busy){state.Text="Application launch blocked";Notice(ex.Message);}}
        }
        void OpenApps(){
            if(panels.ContainsKey("Applications")){Restore("Applications");return;}
            var body=V();body.Children.Add(T("Applications",22,Ink,true));Gap(body,5);
            body.Children.Add(T("Launch trusted Windows apps through the dedicated Sandboxie box. They appear as native windows; no direct-launch fallback is used.",13,Muted));Gap(body,10);
            var actions=new WrapPanel();
            actions.Children.Add(IconButton("Firefox",async()=>await LaunchFirefox()));
            actions.Children.Add(B("Installed app menu",async()=>await Launch("start_menu")));
            actions.Children.Add(B("Run program…",async()=>await Launch("run_dialog")));
            actions.Children.Add(B("Import & run installer",async()=>{
                try{
                    var d=new OpenFileDialog{CheckFileExists=true,Filter="Windows executable (*.exe)|*.exe"};
                    if(d.ShowDialog(this)!=true)return;
                    if(MessageBox.Show(this,"Copy this installer to the encrypted vault and launch it through Sandboxie? Only use trusted installers.","Install",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
                    string src=d.FileName,dst=Path.Combine(cfg.Files,Path.GetFileName(src));
                    await ProtectedOperation(()=>{Store.RequireInside(cfg.Files,dst);string bad=box.Check();if(bad!=null)throw new IOException(bad);if(!src.Equals(dst,StringComparison.OrdinalIgnoreCase)){if(File.Exists(dst))throw new IOException("An installer with this filename already exists in Private files.");string tmp=Path.Combine(cfg.Files,".aster-"+Guid.NewGuid().ToString("N"));try{File.Copy(src,tmp,false);File.Move(tmp,dst);}finally{if(File.Exists(tmp))File.Delete(tmp);}}});
                    if(opened&&!busy)await Launch(dst);
                }catch(Exception ex){if(opened&&!busy)Notice(ex.Message);}
            }));
            body.Children.Add(actions);Gap(body,8);body.Children.Add(B("Find installed sandbox applications",OpenDiscoveredApps));body.Children.Add(T("Recommended privacy browsers: Tor Browser and Mullvad Browser. Install from their official websites and use their original profiles.",12,Muted));Gap(body,14);
            body.Children.Add(T("Pinned applications",16,Accent,true));Gap(body,7);
            var search=Field("");search.ToolTip="Filter pinned applications";body.Children.Add(search);Gap(body,6);
            var pinned=V();body.Children.Add(pinned);
            Action fill=()=>{
                pinned.Children.Clear();
                var visible=prefs.Apps.Where(a=>a!=null&&(a.Name??"").IndexOf(search.Text??"",StringComparison.OrdinalIgnoreCase)>=0).ToList();
                if(visible.Count==0){pinned.Children.Add(T("No matching pinned applications.",13,Muted));return;}
                foreach(var item in visible){
                    var row=new DockPanel{LastChildFill=true};
                    var buttons=H();buttons.Children.Add(B("Rename",()=>{string name=Ask("Rename application","Display name",item.Name);if(!String.IsNullOrWhiteSpace(name)){item.Name=name;Store.SavePrefs(cfg,prefs);ClosePanel("Applications");OpenApps();}}));buttons.Children.Add(B("Remove",()=>{prefs.Apps.Remove(item);Store.SavePrefs(cfg,prefs);ClosePanel("Applications");OpenApps();}));
                    DockPanel.SetDock(buttons,Dock.Right);row.Children.Add(buttons);var launch=ActionIcon(item.Name,"\uECAA",async()=>await Launch(item.Executable));launch.HorizontalContentAlignment=HorizontalAlignment.Left;row.Children.Add(launch);pinned.Children.Add(Card(row,new Thickness(5)));Gap(pinned,4);
                }
            };search.TextChanged+=(s,e)=>fill();fill();Gap(body);
            var pinActions=H();pinActions.Children.Add(B("Pin executable…",()=>{
                var d=new OpenFileDialog{Filter="Windows application (*.exe)|*.exe",CheckFileExists=true};if(d.ShowDialog(this)!=true)return;
                prefs.Apps.Add(new AppLink{Name=Path.GetFileNameWithoutExtension(d.FileName),Executable=d.FileName});Store.SavePrefs(cfg,prefs);fill();
            }));
            pinActions.Children.Add(B("Pin installed path…",()=>{
                string path=Ask("Pin app","Absolute EXE path shown inside the sandbox (e.g. C:\\Program Files\\App\\app.exe)","");
                if(path==null)return;if(!Path.IsPathRooted(path)||!Path.GetExtension(path).Equals(".exe",StringComparison.OrdinalIgnoreCase))throw new IOException("Enter an absolute EXE path.");
                prefs.Apps.Add(new AppLink{Name=Path.GetFileNameWithoutExtension(path),Executable=path});Store.SavePrefs(cfg,prefs);fill();
            }));pinActions.Children.Add(B("Isolation setup",OpenSettings));body.Children.Add(pinActions);AddPanel("Applications",Scroll(body),720,520);
        }
        void OpenRunning(){
            if(panels.ContainsKey("Running"))ClosePanel("Running");
            var body=V();body.Children.Add(T("Running private windows",20,Ink,true));Gap(body);var windows=V();
            Action refresh=async()=>{
                windows.Children.Clear();windows.Children.Add(T("Checking private processes…",13,Muted));
                if(!cfg.SandboxCreated){windows.Children.Clear();windows.Children.Add(T("No application sandbox configured.",13,Muted));return;}
                try{
                    var found=await Task.Run(()=>Native.PrivateWindows(box.Pids()));
                    if(!opened||busy)return;windows.Children.Clear();
                    if(found.Count==0)windows.Children.Add(T("No visible windows in this private box.",13,Muted));
                    foreach(var w in found){
                        var p=V();p.Children.Add(T(w.Title,14,Ink,true));p.Children.Add(T("PID "+w.Pid,12,Muted));var controls=H();
                        controls.Children.Add(B("Switch",()=>{if(!Native.WindowMatches(w,box.Pids()))throw new IOException("This window no longer belongs to the private box.");Native.ShowWindowAsync(w.Handle,9);Native.SetForegroundWindow(w.Handle);},true));
                        controls.Children.Add(B("Request close",()=>{if(!Native.RequestClose(w,box.Pids()))throw new IOException("The window could not be closed or is no longer private.");}));p.Children.Add(controls);windows.Children.Add(Card(p,new Thickness(10)));Gap(windows,5);
                    }
                }catch(Exception ex){if(opened&&!busy){windows.Children.Clear();windows.Children.Add(T(ex.Message,13,Muted));}}
            };
            body.Children.Add(B("Refresh windows",refresh));Gap(body);body.Children.Add(windows);AddPanel("Running",Scroll(body),540,460);refresh();
        }
        void DisposeAudio(){foreach(var row in audioRows)try{row.Dispose();}catch{}audioRows.Clear();}
        void OpenMixer(){
            if(panels.ContainsKey("Volume mixer")){Restore("Volume mixer");return;}
            var body=V();body.Children.Add(T("Private audio mixer",20,Ink,true));Gap(body,6);
            body.Children.Add(T("Independent Windows audio sessions on your default playback device. Windows may group multiple windows together.",13,Muted));Gap(body);
            var rows=V();Action refresh=()=>{
                rows.Children.Clear();DisposeAudio();
                try{
                    if(!cfg.SandboxCreated){rows.Children.Add(T("Configure the application sandbox to enable private audio sessions.",14,Muted));return;}
                    var privatePids=box.Pids();var privateWindows=Native.PrivateWindows(privatePids);audioRows=Audio.GetSessions(privatePids);
                    if(audioRows.Count==0){rows.Children.Add(T("No private application audio yet. Play audio in a sandboxed app and refresh.",14,Muted));return;}
                    foreach(var a in audioRows){
                        var p=V();var title=privateWindows.FirstOrDefault(w=>w.Pid==a.Pid);p.Children.Add(T(title!=null?title.Title:a.Name,14,Ink,true));p.Children.Add(T(a.Name+"  ·  PID "+a.Pid,11,Muted));
                        var row=H();var slider=new Slider{Minimum=0,Maximum=100,Value=a.Get()*100,Width=240,VerticalAlignment=VerticalAlignment.Center};
                        var label=T(Math.Round(slider.Value)+"%",12,Muted);label.Width=50;label.Margin=new Thickness(10,0,4,0);
                        var mute=B(a.Muted()?"Unmute":"Mute",()=>{if(!opened||busy||!box.Pids().Contains(a.Pid))return;a.Mute(!a.Muted());});
                        mute.Click+=(s,e)=>{try{mute.Content=a.Muted()?"Unmute":"Mute";}catch{}};
                        slider.ValueChanged+=(s,e)=>{try{if(opened&&!busy){a.Set((float)(slider.Value/100));label.Text=Math.Round(slider.Value)+"%";}}catch{label.Text="lost";}};
                        row.Children.Add(slider);row.Children.Add(label);row.Children.Add(mute);row.Children.Add(B("100%",()=>{slider.Value=100;}));p.Children.Add(row);rows.Children.Add(Card(p,new Thickness(10)));Gap(rows,7);
                    }
                }catch(Exception ex){rows.Children.Add(T("Audio sessions unavailable: "+ex.Message,13,Muted));}
            };
            body.Children.Add(B("Refresh audio sessions",refresh));Gap(body);body.Children.Add(rows);
            AddPanel("Volume mixer",Scroll(body),550,420,DisposeAudio);refresh();
        }
        void OpenSettings(){
            if(panels.ContainsKey("Settings")){Restore("Settings");return;}
            var shellSettings=new Grid();shellSettings.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(162)});shellSettings.ColumnDefinitions.Add(new ColumnDefinition());
            var nav=V();nav.Margin=new Thickness(0,8,12,0);nav.Children.Add(T("Settings",23,Ink,true));Gap(nav,18);
            var pages=new Grid();Grid.SetColumn(pages,1);shellSettings.Children.Add(nav);shellSettings.Children.Add(pages);
            var buttons=new List<Button>();var views=new List<ScrollViewer>();
            Func<string,StackPanel> page=label=>{
                var panel=V();panel.Margin=new Thickness(14,6,14,12);
                var view=Scroll(panel);view.Visibility=Visibility.Collapsed;pages.Children.Add(view);views.Add(view);
                var button=B(label,()=>{});button.HorizontalContentAlignment=HorizontalAlignment.Left;button.Background=Brushes.Transparent;button.BorderBrush=Brushes.Transparent;
                button.Click+=(s,e)=>{foreach(var v in views)v.Visibility=Visibility.Collapsed;foreach(var b in buttons)b.Background=Brushes.Transparent;view.Visibility=Visibility.Visible;button.Background=BrushOf("#35FFFFFF");};nav.Children.Add(button);buttons.Add(button);
                if(views.Count==1){view.Visibility=Visibility.Visible;button.Background=BrushOf("#35FFFFFF");}
                return panel;
            };
            var body=page("Appearance");body.Children.Add(T("Appearance",24,Ink,true));Gap(body,14);
            var colors=H();foreach(string hex in new[]{"#9472DB","#9DE9E3","#A6C8FF","#C4B0F5","#F4D5A3","#F6AFC2"}){
                var b=B("●",()=>SetAccent(hex));b.Foreground=BrushOf(hex);colors.Children.Add(b);}
            colors.Children.Add(B("Custom…",()=>{string hex=Ask("Accent colour","Hex colour (#RRGGBB)",prefs.Accent);if(hex!=null)SetAccent(hex);}));
            body.Children.Add(colors);Gap(body,6);
            body.Children.Add(T("Wallpaper",13,Muted));var wall=Select(new[]{"Zyren","Axys","Aurora","Slate","Ember","Forest","Custom"},prefs.Wallpaper??"Zyren");body.Children.Add(wall);
            wall.SelectionChanged+=(s,e)=>{if(wall.SelectedItem==null)return;var chosen=(string)wall.SelectedItem;if(chosen=="Custom"&&String.IsNullOrEmpty(prefs.WallpaperFile)){Notice("Right-click an image in Private files and select Set image as wallpaper.");wall.SelectedItem=prefs.Wallpaper??"Zyren";return;}prefs.Wallpaper=chosen;Store.SavePrefs(cfg,prefs);RefreshWallpaper();};
            var preview=new CheckBox{Content="Image thumbnails and file previews",IsChecked=prefs.PreviewFiles,Foreground=Ink,Margin=new Thickness(0,8,0,6)};preview.Click+=(s,e)=>{prefs.PreviewFiles=preview.IsChecked==true;Store.SavePrefs(cfg,prefs);if(panels.ContainsKey("Files")){ClosePanel("Files");OpenFiles();}};body.Children.Add(preview);
            var seconds=new CheckBox{Content="Show seconds on desktop clock",IsChecked=prefs.ShowSeconds,Foreground=Ink,Margin=new Thickness(0,8,0,6)};seconds.Click+=(s,e)=>{prefs.ShowSeconds=seconds.IsChecked==true;Store.SavePrefs(cfg,prefs);};body.Children.Add(seconds);
            body.Children.Add(T("Glass tint",13,Muted));var glass=Select(new[]{"Subtle","Balanced","Opaque"},prefs.GlassStrength??"Balanced");body.Children.Add(glass);
            glass.SelectionChanged+=(s,e)=>{if(glass.SelectedItem==null)return;prefs.GlassStrength=(string)glass.SelectedItem;Store.SavePrefs(cfg,prefs);InvalidateFrostTint();};
            body.Children.Add(T("Animation speed",13,Muted));var motion=Select(new[]{"Off","Fast","Normal","Slow"},prefs.AnimationSpeed==0?"Off":prefs.AnimationSpeed==150?"Fast":prefs.AnimationSpeed==70?"Slow":"Normal");body.Children.Add(motion);
            motion.SelectionChanged+=(s,e)=>{prefs.AnimationSpeed=motion.SelectedIndex==0?0:motion.SelectedIndex==1?150:motion.SelectedIndex==3?70:100;Store.SavePrefs(cfg,prefs);};
            AddZyrenSoundSettings(body);
            body.Children.Add(B("Toggle fullscreen (F11)",()=>ToggleFullscreen()));
            var taskbar=new CheckBox{Content="Also hide private app buttons from the Windows taskbar in windowed mode",IsChecked=prefs.HideHostTaskbar,Foreground=Ink,Margin=new Thickness(0,8,0,8)};
            taskbar.Click+=(s,e)=>{try{prefs.HideHostTaskbar=taskbar.IsChecked==true;Store.SavePrefs(cfg,prefs);if(!prefs.HideHostTaskbar&&!fullscreen)RestoreHostTaskbar();}catch(Exception ex){Notice(ex.Message);}};body.Children.Add(taskbar);
            body.Children.Add(T("Fullscreen requests Windows to lower the taskbar for the active private window. Native apps remain separate windows; Windows can still show its taskbar for system dialogs or other apps.",12,Muted));
            var effects=new CheckBox{Content="Window shadow effects",IsChecked=prefs.Effects,Foreground=Ink,Margin=new Thickness(0,8,0,10)};
            effects.Click+=(s,e)=>{prefs.Effects=effects.IsChecked==true;Store.SavePrefs(cfg,prefs);foreach(var p in panels.Values){p.Border.Effect=prefs.Effects?new System.Windows.Media.Effects.DropShadowEffect{Color=Colors.Black,Opacity=.42,BlurRadius=23,ShadowDepth=8}:null;}};body.Children.Add(effects);
            body=page("Privacy & lock");body.Children.Add(T("Privacy & lock",24,Ink,true));Gap(body,10);
            body.Children.Add(Card(T("Default: forced lock. After verified private-app shutdown, AsterDesk force-locks the specific vault and verifies detachment. Forced dismount can interrupt host writes and corrupt files. Save work and keep backups. A failed lock is never reported as protected.",13,Ink),new Thickness(14),14));Gap(body,10);
            var capture=new CheckBox{Content="Allow screenshots and video recording",IsChecked=prefs.AllowCapture,Foreground=Ink,Margin=new Thickness(0,8,0,8)};
            capture.Click+=(s,e)=>{try{SetCapturePreference(capture.IsChecked==true);}catch(Exception ex){capture.IsChecked=prefs.AllowCapture;Notice(ex.Message);}};body.Children.Add(capture);
            body.Children.Add(T("When turned off, supported Windows capture tools display the AsterDesk window without its contents. Native apps such as Firefox and VLC, some system dialogs, and other capture methods are not covered.",12,Muted));Gap(body,15);
            var systemLock=new CheckBox{Content="Lock on Windows session lock or sleep (best effort)",IsChecked=prefs.AutoLockSystem,Foreground=Ink,Margin=new Thickness(0,8,0,8)};systemLock.Click+=(s,e)=>{prefs.AutoLockSystem=systemLock.IsChecked==true;Store.SavePrefs(cfg,prefs);};body.Children.Add(systemLock);
            body.Children.Add(T("Automatic lock after PC inactivity",13,Muted));var idle=Select(new[]{"0","5","10","15","30","60"},prefs.AutoLockMinutes.ToString());body.Children.Add(idle);
            idle.SelectionChanged+=(s,e)=>{if(idle.SelectedItem!=null){prefs.AutoLockMinutes=int.Parse((string)idle.SelectedItem);Store.SavePrefs(cfg,prefs);}};
            body.Children.Add(T("0 disables auto-lock. Locks use forced BitLocker dismount after verified app shutdown. Open files and in-progress writes may be lost or corrupted; keep separate backups.",12,Muted));Gap(body);
            body=page("Applications");body.Children.Add(T("Application isolation",24,Ink,true));Gap(body,10);
            var status=T(box.Installed?"Sandboxie Plus tools detected.":"Sandboxie Plus was not found.",13,Muted);body.Children.Add(status);
            body.Children.Add(T("Standard Sandbox (free). Apps can read accessible host files while running. Redirected app data is intended to stay in the encrypted vault, but the unlocked host may read it and Windows may retain traces.",12,Muted));Gap(body,5);
            if(!box.Installed)body.Children.Add(B("Get Sandboxie Plus",()=>Process.Start(new ProcessStartInfo("https://sandboxie-plus.com/"){UseShellExecute=true})));
            var confirm=new CheckBox{Content="I reviewed the selected Sandboxie preset and understand its isolation limits",IsChecked=cfg.StandardConfirmed,Foreground=Ink,Margin=new Thickness(0,8,0,5)};
            body.Children.Add(T("Privacy Enhanced requires a valid paid supporter certificate. Free Standard mode remains supported; paid mode is not a guarantee against a compromised host.",12,Muted));
            var mode=Select(new[]{"Free Standard","Privacy Enhanced (supporter certificate)"},cfg.PrivacyEnhanced?"Privacy Enhanced (supporter certificate)":"Free Standard");body.Children.Add(mode);
            var sbuttons=new WrapPanel();
            sbuttons.Children.Add(B("Find install",()=>{var d=new OpenFileDialog{Filter="Sandboxie Start.exe|Start.exe",CheckFileExists=true};if(d.ShowDialog(this)==true){cfg.SandboxPath=Path.GetDirectoryName(d.FileName);cfg.StandardConfirmed=false;confirm.IsChecked=false;Store.Save(cfg);status.Text=box.Installed?"Sandboxie tools detected.":"Required Sandboxie executables not found.";}}));
            sbuttons.Children.Add(B("Configure private box",async()=>{
                try{status.Text="Applying selected isolation settings…";confirm.IsEnabled=false;
                    bool paid=mode.SelectedIndex==1;
                    await ProtectedOperation(()=>{if(cfg.SandboxCreated&&box.Pids().Length!=0)throw new IOException("Close private applications before changing isolation mode.");cfg.PrivacyEnhanced=paid;box.Configure();});
                    status.Text="Configuration readback passed. Verify the selected preset and any certificate warning in SandMan: "+cfg.Box+".";}catch(Exception ex){status.Text=ex.Message;}finally{confirm.IsChecked=cfg.StandardConfirmed;confirm.IsEnabled=true;}
            }));
            sbuttons.Children.Add(B("Open SandMan",()=>{var dir=box.Locate();if(dir==null)throw new IOException("Sandboxie Plus not found.");var p=Path.Combine(dir,"SandMan.exe");if(!File.Exists(p))throw new IOException("SandMan.exe not found.");Process.Start(new ProcessStartInfo(p){UseShellExecute=true});}));
            body.Children.Add(sbuttons);
            confirm.Click+=(s,e)=>{cfg.StandardConfirmed=confirm.IsChecked==true;Store.Save(cfg);};body.Children.Add(confirm);
            body.Children.Add(B("Validate isolation settings",async()=>{status.Text="Checking resident configuration…";string error=await Task.Run(()=>box.Check());status.Text=error??"Free-mode baseline checks passed. This is not an independent security audit.";return;}));
            BuildDefaultApps(page("Default apps"));
            BuildAxysPrivacy(page("Security"));
            BuildAxysHelp(page("Help & tutorials"));
            body=page("Storage");body.Children.Add(T("Encrypted image",24,Ink,true));Gap(body,10);if(!String.IsNullOrEmpty(lastDiagnostic))body.Children.Add(B("View last storage report",ShowDiagnostic));body.Children.Add(T(cfg.Image,12,Muted));Gap(body,5);
            body.Children.Add(B("Test desktop preference storage",()=>{try{ShortFileWrite(()=>Store.SavePrefs(cfg,prefs));Notice("Preferences saved successfully inside "+cfg.Shell);}catch(Exception ex){Notice(ex.Message+"\nCheck your normal Windows account has Modify permission on the vault Shell folder. Do not run AsterDesk as administrator.");}}));
            var verifyText=T("Vault verified when opened; host drive encryption is a separate setting.",12,Muted);body.Children.Add(verifyText);
            body.Children.Add(B("Verify encryption now",async()=>{
                if(busy||!opened)return;
                await operationGate.WaitAsync();
                try{
                    if(busy||!opened)return;
                    verifyText.Text="Waiting for Windows administrator helper…";
                    var result=await Native.VaultAction(cfg,"Verify",new Progress<StorageReport>(r=>{if(opened&&!busy)verifyText.Text=r.Phase+" · "+r.Message;}));
                    lastDiagnostic=result.Diagnostic("Verify");if(opened&&!busy)verifyText.Text=(result.Success?"Verified: ":"Not verified: ")+result.Report.Message;
                }catch(Exception ex){if(opened&&!busy)verifyText.Text=ex.Message;}finally{operationGate.Release();}
            }));
            body.Children.Add(ActionIcon("Lock and close","\uE72E",ConfirmLock,true));
            body.Children.Add(B("Reset desktop…",async()=>await Reset()));
            body.Children.Add(T("Reset deletes the encrypted image after the lock is verified. This is not certified secure erasure of SSDs, backups, or Windows artifacts.",12,Muted));Gap(body);
            body.Children.Add(T("Prototype limitations",16,Accent,true));body.Children.Add(T("The vault is accessible to the host while unlocked. Native application windows are not embedded. Sandboxie configuration and offline privacy need Windows testing; Windows may leave metadata outside the vault. Use full-drive encryption for host protection.",13,Muted));
            AddPanel("Settings",shellSettings,820,610);
        }
        async Task Reset(){
            if(busy||cfg==null)return;
            string confirm=Ask("Reset encrypted desktop","Type DELETE MY VAULT to permanently delete this encrypted vault file. This cannot be undone; recovered copies may remain decryptable.","");
            if(confirm!="DELETE MY VAULT")return;
            var old=cfg;
            await Lock(false);
            if(!lockVerified){Notice("Reset cancelled: secure lock was not confirmed.");return;}
            try{
                File.Delete(old.Image);
                if(File.Exists(old.Image))throw new IOException("The image still exists.");
                File.Delete(Store.ConfigFile);cfg=null;box=null;lockVerified=false;ShowGate("Vault image deleted. Backups and host traces are not erased.");
            }catch(Exception ex){Notice("Reset was incomplete: "+ex.Message);}
        }
    }
}
