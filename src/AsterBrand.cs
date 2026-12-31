using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace AsterDesk {
    internal static class AsterIdentity {
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
        public static void Register(){
            // Stable across all release codenames. This affects only AsterDesk.
            try{SetCurrentProcessExplicitAppUserModelID("AsterDesk.Desktop");}catch{}
        }
        static BitmapSource icon;
        public static BitmapSource Icon{
            get{
                if(icon!=null)return icon;
                using(Stream source=Assembly.GetExecutingAssembly().GetManifestResourceStream("AsterDesk.BrandIcon.png")){
                    if(source==null)throw new IOException("AsterDesk's embedded brand icon is missing.");
                    var bitmap=new BitmapImage();
                    bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;
                    bitmap.StreamSource=source;bitmap.EndInit();bitmap.Freeze();
                    icon=bitmap;
                }
                return icon;
            }
        }
    }
    internal sealed partial class Shell {
        WindowChrome asterChrome;
        void InitializeAsterWindow(){
            Icon=AsterIdentity.Icon;
            ShowInTaskbar=true;
            // Remove the DWM/Aero glass inset while retaining native resizing,
            // snap and taskbar behavior. No transparent or legacy resize-grip frame.
            asterChrome=new WindowChrome{
                GlassFrameThickness=new Thickness(0),
                CaptionHeight=0,
                ResizeBorderThickness=new Thickness(6),
                CornerRadius=new CornerRadius(0),
                UseAeroCaptionButtons=false
            };
            WindowChrome.SetWindowChrome(this,asterChrome);
            SourceInitialized+=(s,e)=>UpdateAsterChrome();
        }
        void UpdateAsterChrome(){
            if(asterChrome==null)return;
            asterChrome.ResizeBorderThickness=new Thickness(fullscreen||WindowState!=WindowState.Normal?0:6);
        }
        FrameworkElement AsterMark(double size){
            return new Image{Source=AsterIdentity.Icon,Width=size,Height=size,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        }
        StackPanel BrandHeader(string title){
            var row=H();row.VerticalAlignment=VerticalAlignment.Center;
            row.Children.Add(AsterMark(28));
            var label=T(title,14,Ink,true);label.Margin=new Thickness(9,0,0,0);row.Children.Add(label);
            return row;
        }
    }
}
