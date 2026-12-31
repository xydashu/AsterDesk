using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace AsterDesk {
    internal sealed partial class Shell {
        const string Disclaimer = "AsterDesk is experimental software, not a security-certified product. It cannot guarantee complete security, anonymity, isolation or data erasure. Windows and external applications may retain information outside the vault. An administrator or compromised host may access an unlocked session. Normal, quick and configured automatic locks use forced BitLocker dismount after verified private-app shutdown. This may interrupt host writes, lose unsaved work or corrupt files. Keep independent backups. The software is provided as-is, without warranties. To the extent permitted by applicable law, its authors and contributors are not liable for losses, damages, data exposure or data loss resulting from its use. Nothing in this disclaimer excludes liability that cannot legally be excluded. By continuing you acknowledge the risks, including permanent data loss, and accept responsibility for protecting passwords and backups.";
        string pendingTamperMode;
        static string AcceptancePath {get{return Path.Combine(Store.Folder,"zyren-disclaimer-v3.txt");}}
        bool DisclaimerAccepted(){try{return File.ReadAllText(AcceptancePath).Trim()=="accepted-v3";}catch{return false;}}
        void StartAxys(){
            NewRoot();
            var center=V();center.HorizontalAlignment=HorizontalAlignment.Center;center.VerticalAlignment=VerticalAlignment.Center;
            center.Children.Add(AsterMark(100));Gap(center,20);
            var title=T("Z Y R E N",37,Ink,true);title.TextAlignment=TextAlignment.Center;center.Children.Add(title);
            var sub=T("AsterDesk  /  0.7.1",14,Muted);sub.TextAlignment=TextAlignment.Center;center.Children.Add(sub);Gap(center,26);
            var track=new Border{Width=132,Height=3,CornerRadius=new CornerRadius(2),Background=BrushOf("#30FFFFFF")};
            var sweep=new Border{Width=132,Height=3,CornerRadius=new CornerRadius(2),Background=Accent,RenderTransformOrigin=new Point(0,.5)};
            var scale=new ScaleTransform(0,1);sweep.RenderTransform=scale;
            var line=new Grid{Width=132};line.Children.Add(track);line.Children.Add(sweep);center.Children.Add(line);root.Children.Add(center);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(700)));
            if(SystemParameters.ClientAreaAnimation)center.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(350)));
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?780:120)};
            timer.Tick+=(s,e)=>{if(!IsLoaded)return;timer.Stop();if(!DisclaimerAccepted())ShowDisclaimer();else ShowGate();};timer.Start();
        }
        void GateCard(UIElement content,double width){
            var outer=Card(Scroll(content),new Thickness(28),24);outer.Width=width;outer.MaxWidth=Math.Max(440,ActualWidth-60);outer.MaxHeight=Math.Max(320,ActualHeight-54);outer.HorizontalAlignment=HorizontalAlignment.Center;outer.VerticalAlignment=VerticalAlignment.Center;root.Children.Add(outer);
            var gateRoot=root;gateRoot.SizeChanged+=(s,e)=>{outer.MaxWidth=Math.Max(440,gateRoot.ActualWidth-60);outer.MaxHeight=Math.Max(320,gateRoot.ActualHeight-54);};
            ClipRounded(outer,24);Frost(outer);
            outer.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(190)));
        }
        void ShowDisclaimer(){
            NewRoot();var p=V();p.Children.Add(AsterMark(66));Gap(p,14);p.Children.Add(T("Before you continue",28,Ink,true));Gap(p,10);
            p.Children.Add(T(Disclaimer,15,Ink));Gap(p,16);
            p.Children.Add(T("Free Sandboxie provides limited isolation. Privacy Enhanced mode is recommended when a valid supporter certificate is available; purchase is not required.",13,Muted));Gap(p,10);
            var accept=new CheckBox{Content=T("I have read and understand the security and data-loss limitations.",13,Ink),Foreground=Ink,Margin=new Thickness(0,8,0,8)};p.Children.Add(accept);
            var row=H();row.HorizontalAlignment=HorizontalAlignment.Right;row.Children.Add(B("Exit",()=>Close()));
            var next=B("Accept and continue",()=>{if(accept.IsChecked!=true)return;Directory.CreateDirectory(Store.Folder);File.WriteAllText(AcceptancePath,"accepted-v3");ShowWelcome();},true);
            next.IsEnabled=false;accept.Click+=(s,e)=>next.IsEnabled=accept.IsChecked==true;row.Children.Add(next);p.Children.Add(row);GateCard(p,640);
        }
        void ShowWelcome(){
            NewRoot();var p=V();p.Children.Add(AsterMark(80));Gap(p,18);p.Children.Add(T("Welcome to Zyren",31,Ink,true));Gap(p,10);
            p.Children.Add(T(cfg!=null?"Your existing vault configuration was found. The guide can be replayed without creating another drive or changing your existing files.":"Create a private workspace, or explore the guided setup before choosing a vault.",15,Muted));Gap(p,20);
            p.Children.Add(T("Optional experimental tamper protection",14,Ink,true));
            p.Children.Add(InitialTamperSelector());Gap(p,10);
            p.Children.Add(B("Guided setup",()=>ShowTutorial(true),true));p.Children.Add(B(cfg!=null?"Continue with existing vault":"Manual setup",()=>ShowGate()));
            Gap(p,8);p.Children.Add(T("Mandatory encryption and identity checks run regardless of the tutorial choice.",12,Muted));GateCard(p,590);
        }
        ComboBox InitialTamperSelector(){
            var choice=Select(new[]{"Disabled","Monitor only","Protective lock"},pendingTamperMode??"Disabled");bool reverting=false;
            choice.SelectionChanged+=(s,e)=>{
                if(reverting||choice.SelectedItem==null)return;string selected=(string)choice.SelectedItem;
                if(selected=="Protective lock"&&MessageBox.Show(this,"Experimental protection may produce false positives, interrupt apps and lose unsaved work. It cannot guarantee detection. Destruction is simulation-only. Continue?","Experimental protection",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes){reverting=true;choice.SelectedItem=pendingTamperMode??"Disabled";reverting=false;return;}
                pendingTamperMode=selected;
            };return choice;
        }
        string[][] TourSteps(){
            return new[]{
                new[]{"01","Your private workspace","Zyren combines BitLocker-backed storage with Sandboxie. It runs on the Windows host, so unlocked data and host traces are not guaranteed hidden.","Desktop","Files","Applications","Settings"},
                new[]{"02","Choose encrypted storage",cfg!=null?"An existing "+cfg.SizeGB+" GiB vault configuration is detected. You can continue with it; this demo does not create, attach, format or modify any storage.":"Choose a local NTFS/ReFS drive with enough free space. The setup creates a VHDX; the private drive letter must be unused. AsterDesk never overwrites an existing image.","Storage","Local drive","Capacity","Drive letter"},
                new[]{"03","Protect your password","Use a long unique passphrase. Windows asks for the password in the elevated BitLocker helper. No password is stored by AsterDesk. Losing it can mean permanent data loss.","Encryption","XTS-AES 256","Password","Verify"},
                new[]{"04","Choose application isolation","Sandboxie Plus is required to launch private Windows apps. Free Standard mode remains supported but can read accessible host files. Privacy Enhanced requires a valid supporter certificate and is recommended. Review the preset in SandMan and validate its settings before launching.","Isolation","Standard","Privacy Enhanced","Review"},
                new[]{"05","Choose your browser","Tor Browser routes its own traffic through Tor. Mullvad Browser resists fingerprinting but does not hide your IP on its own. Both are privacy-focused; neither guarantees anonymity. Install from their official sites and preserve their original browser profiles.","Applications","Tor Browser","Mullvad Browser","Firefox"},
                new[]{"06","Organise your desktop","Use the searchable launcher and taskbar to open or switch between private windows. Drag desktop icons into position. Native Windows apps are not fully contained inside Zyren.","Taskbar","Search","Running apps","Minimise"},
                new[]{"07","Manage private files","Import files, create ZIPs and extract them directly into Private files. Right-click an EXE to create a shortcut or set a default app. Exporting creates a copy outside the vault.","Files","Import","ZIP / Extract","Shortcut"},
                new[]{"08","Emergency locking","Normal Lock asks for confirmation. The top-right emergency corner hides the desktop immediately, then requests a verified forced lock after private apps stop. If detachment fails, Zyren warns you. The example below is a simulation.","Security","Hide","Close apps","Verify"},
                new[]{"09","Experimental tamper monitoring","Monitoring can detect selected configuration or identity failures. It cannot reliably detect every read or physical attack. Automated destruction is restricted to simulation in this release. False positives can cause loss if a destructive system is ever enabled.","Tamper protection","Monitor","Protective lock","Simulation"},
                new[]{"10","Ready to begin","The guide does not change existing storage. Return to setup and complete the real verification, or unlock your existing vault. Replay this guide from Settings at any time.","Ready","Existing vault","Setup","Help"}
            };
        }
        void ShowTutorial(bool first){
            if(opened&&!busy){
                if(panels.ContainsKey("Guided tutorial"))ClosePanel("Guided tutorial");
                AddPanel("Guided tutorial",Scroll(BuildTutorial(()=>ClosePanel("Guided tutorial"),false)),790,590);return;
            }
            NewRoot();GateCard(BuildTutorial(()=>ShowGate(),first),740);
        }
        UIElement BuildTutorial(Action exit,bool first){
            var steps=TourSteps();int index=0;var body=V();var pages=V();body.Children.Add(pages);
            var progress=new ProgressBar{Height=5,Minimum=0,Maximum=steps.Length,Foreground=Accent,Margin=new Thickness(0,0,0,14)};
            body.Children.Insert(0,progress);
            var row=H();row.HorizontalAlignment=HorizontalAlignment.Right;body.Children.Add(row);
            var previous=B("Back",()=>{});var skip=B("Skip step",()=>{});var next=B("Next",()=>{},true);var finish=B("Exit tutorial",exit);
            row.Children.Add(finish);row.Children.Add(previous);row.Children.Add(skip);row.Children.Add(next);
            Action draw=()=>{
                pages.Children.Clear();var s=steps[index];progress.Value=index+1;previous.IsEnabled=index>0;skip.IsEnabled=index<steps.Length-1;next.Content=index==steps.Length-1?"Finish":"Next";
                pages.Children.Add(T("Guided setup  ·  "+(index+1)+" of "+steps.Length,12,Accent,true));Gap(pages,6);
                pages.Children.Add(T(s[1],27,Ink,true));Gap(pages,10);pages.Children.Add(T(s[2],15,Ink));Gap(pages,18);
                var demo=V();demo.Children.Add(T(s[3],13,Muted,true));Gap(demo,10);var items=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Rows=1};int tileIndex=0;
                foreach(string label in s.Skip(4)){
                    var tile=V();
                    string[] glyphs={"\uE8B7","\uE72E","\uE73E"};
                    tile.Children.Add(Symbol(glyphs[tileIndex++%3],24,Accent));Gap(tile,8);
                    var labelText=T(label,13,Ink,true);labelText.TextAlignment=TextAlignment.Center;tile.Children.Add(labelText);
                    var tileBox=Card(tile,new Thickness(10),12);tileBox.Margin=new Thickness(3);items.Children.Add(tileBox);
                }
                demo.Children.Add(items);var preview=Card(demo,new Thickness(18),18);preview.Background=GlassBrush("#73536D8C","#47303E5D");pages.Children.Add(preview);Gap(pages,15);
                if(index==7){
                    var simulate=T("Ready to simulate",13,Muted);pages.Children.Add(simulate);
                    var demoProgress=new ProgressBar{Height=5,Minimum=0,Maximum=3,Foreground=Accent};pages.Children.Add(demoProgress);
                    var practice=B("Practise emergency lock",async()=>{
                        simulate.Text="1 / 3 · Desktop hidden (simulated)";demoProgress.Value=1;
                        await System.Threading.Tasks.Task.Delay(240);simulate.Text="2 / 3 · Private apps stopped (simulated)";demoProgress.Value=2;
                        await System.Threading.Tasks.Task.Delay(240);simulate.Text="3 / 3 · No real storage action was performed";demoProgress.Value=3;
                    });pages.Children.Add(practice);
                    pages.Children.Add(T("Normal and quick locks force-dismount after verified application shutdown. This may interrupt writes or corrupt files. If the lock fails, use the recovery screen.",12,Muted));
                }
                if(index==8&&first){
                    pages.Children.Add(InitialTamperSelector());pages.Children.Add(T("This choice applies after the next verified unlock. No automatic wiping is enabled.",12,Muted));
                }
                if(index==8)pages.Children.Add(B("Run simulated tamper scenario",()=>Notice("Simulation only: unexpected identity + isolation failure → warning and protective lock. No files changed.")));
                Gap(pages,12);
                if(prefs==null||prefs.Effects)pages.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.35,1,TimeSpan.FromMilliseconds(180)));
            };
            previous.Click+=(s,e)=>{if(index>0){index--;draw();}};skip.Click+=(s,e)=>{if(index<steps.Length-1){index++;draw();}};
            next.Click+=(s,e)=>{if(index==steps.Length-1)exit();else{index++;draw();}};draw();return body;
        }
        void BuildAxysHelp(StackPanel body){
            body.Children.Add(T("Help & tutorials",24,Ink,true));Gap(body,12);body.Children.Add(B("Replay guided tutorial",()=>ShowTutorial(false),true));
            body.Children.Add(B("Read security disclaimer",()=>Notice(Disclaimer)));
            body.Children.Add(T("Official privacy-browser websites (open in your normal Windows browser):",13,Muted));Gap(body);
            body.Children.Add(B("Tor Browser — official website",()=>OpenOfficialSite("https://www.torproject.org/download/")));
            body.Children.Add(B("Mullvad Browser — official website",()=>OpenOfficialSite("https://mullvad.net/en/download/browser/windows")));
            body.Children.Add(B("Sandboxie Plus — official website",()=>OpenOfficialSite("https://sandboxie-plus.com/")));
        }
        void OpenOfficialSite(string url){
            if(MessageBox.Show(this,"Open the official website in your normal Windows browser, outside the private workspace?","External link",MessageBoxButton.YesNo)==MessageBoxResult.Yes)
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url){UseShellExecute=true});
        }
    }
}
