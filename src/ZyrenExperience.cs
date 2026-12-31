using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AsterDesk {
    internal sealed partial class Shell {
        MediaPlayer loginPlayer;
        void StopZyrenLogin(){
            if(loginPlayer==null)return;
            try{loginPlayer.Stop();loginPlayer.Close();}catch{}
            loginPlayer=null;
        }
        void PlayZyrenLogin(bool preview=false){
            StopZyrenLogin();
            if(!opened||busy||prefs==null||(!preview&&!prefs.LoginSound)||prefs.LoginSoundVolume<=0)return;
            string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets","zyren-login.wav");
            if(!File.Exists(file))return;
            try{
                var player=new MediaPlayer();
                loginPlayer=player;
                player.Volume=Math.Max(0,Math.Min(1,prefs.LoginSoundVolume/100.0));
                player.MediaEnded+=(s,e)=>{if(loginPlayer==player)StopZyrenLogin();};
                player.MediaFailed+=(s,e)=>{if(loginPlayer==player)StopZyrenLogin();};
                player.Open(new Uri(file,UriKind.Absolute));player.Play();
            }catch{StopZyrenLogin();}
        }
        void AddZyrenSoundSettings(StackPanel body){
            var check=new CheckBox{Content="Play Zyren login sound",IsChecked=prefs.LoginSound,Foreground=Ink,Margin=new Thickness(0,8,0,6)};
            check.Click+=(s,e)=>{prefs.LoginSound=check.IsChecked==true;Store.SavePrefs(cfg,prefs);if(!prefs.LoginSound)StopZyrenLogin();};
            body.Children.Add(check);
            var row=new DockPanel{LastChildFill=true,Margin=new Thickness(0,3,0,8)};
            var preview=B("Preview",()=>PlayZyrenLogin(true));DockPanel.SetDock(preview,Dock.Right);row.Children.Add(preview);
            var label=T(prefs.LoginSoundVolume+"%",12,Muted);label.Width=45;DockPanel.SetDock(label,Dock.Right);row.Children.Add(label);
            var volume=new Slider{Minimum=0,Maximum=100,Value=prefs.LoginSoundVolume,TickFrequency=5,IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center};
            volume.ValueChanged+=(s,e)=>{label.Text=((int)volume.Value)+"%";prefs.LoginSoundVolume=(int)volume.Value;if(loginPlayer!=null)loginPlayer.Volume=volume.Value/100.0;};
            volume.LostMouseCapture+=(s,e)=>{if(opened&&!busy&&prefs!=null)Store.SavePrefs(cfg,prefs);};
            volume.LostKeyboardFocus+=(s,e)=>{if(opened&&!busy&&prefs!=null)Store.SavePrefs(cfg,prefs);};
            row.Children.Add(volume);body.Children.Add(row);
        }
        void EnterLayer(UIElement element,int delay,int duration,double offset){
            if(element==null)return;
            var translation=new TranslateTransform(0,offset);
            element.RenderTransform=translation;
            var time=Motion(duration);
            if(time.TotalMilliseconds<=0){element.Opacity=1;translation.Y=0;return;}
            element.Opacity=0;
            var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
            var fade=new DoubleAnimation(0,1,time){BeginTime=Motion(delay),EasingFunction=ease};
            var slide=new DoubleAnimation(offset,0,time){BeginTime=Motion(delay),EasingFunction=ease};
            element.BeginAnimation(UIElement.OpacityProperty,fade);
            translation.BeginAnimation(TranslateTransform.YProperty,slide);
        }
        void RevealZyren(Border top,Canvas desktop,Border bottom){
            if(prefs==null||!prefs.Effects||prefs.AnimationSpeed==0||!SystemParameters.ClientAreaAnimation)return;
            EnterLayer(top,30,340,-11);
            EnterLayer(bottom,110,440,17);
            if(shortcutGrid!=null){
                int i=0;
                foreach(UIElement icon in shortcutGrid.Children)EnterLayer(icon,140+Math.Min(i++,9)*35,300,8);
            }
            foreach(UIElement child in desktop.Children)if(child!=shortcutGrid)EnterLayer(child,230,380,9);
            var currentRoot=root;
            var dim=new Border{Background=Brushes.Black,Opacity=.42,IsHitTestVisible=false};
            currentRoot.Children.Add(dim);
            var fade=new DoubleAnimation(.42,0,Motion(280)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
            fade.Completed+=(s,e)=>currentRoot.Children.Remove(dim);
            dim.BeginAnimation(UIElement.OpacityProperty,fade);
            // Refresh the sampled icon layer once the reveal finishes.
            var update=new System.Windows.Threading.DispatcherTimer{Interval=Motion(800)};
            update.Tick+=(s,e)=>{update.Stop();if(opened&&!busy&&root==currentRoot)InvalidateFrostScene();};update.Start();
        }
    }
}
