using System;
using System.IO;
using System.Windows.Media.Imaging;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace AsterDesk {
    internal sealed partial class Shell {
        static LinearGradientBrush GlassBrush(string a,string b) {
            return new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a),(Color)ColorConverter.ConvertFromString(b),115);
        }
        static TextBlock Symbol(string glyph,double size,Brush tint) {
            return new TextBlock{Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=size,Foreground=tint,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        }
        static string AppGlyph(string name) {
            switch(name) {
                case "Files":return "\uE8B7";
                case "Applications":case "Apps":return "\uE71D";
                case "Volume mixer":case "Mixer":return "\uE767";
                case "Settings":return "\uE713";
                case "Launcher":return "\uE700";
                case "Running":return "\uE7C4";
                case "Firefox":return "\uE774";
                case "+ Shortcut":return "\uE710";
                case "Lock":return "\uE72E";
                default:return "\uECAA";
            }
        }
        static Brush AppTint(string name) {
            switch(name) {
                case "Files":return GlassBrush("#4A91E0","#23528F");
                case "Apps":case "Applications":return GlassBrush("#B495F4","#6645A0");
                case "Volume mixer":case "Mixer":return GlassBrush("#50B9A0","#246E6A");
                case "Settings":return GlassBrush("#8699B4","#45566E");
                case "Running":return GlassBrush("#F2C8A2","#CD767C");
                case "Firefox":return GlassBrush("#FFB572","#E76B68");
                default:return GlassBrush("#96C2EF","#6580BD");
            }
        }
        Button IconButton(string name,Action click,bool dockItem=false,bool running=false) {
            var b=B("",click);b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;b.Padding=new Thickness(3,5,3,3);
            b.ToolTip=name;b.MinHeight=0;b.Margin=new Thickness(3);
            var stack=V();stack.HorizontalAlignment=HorizontalAlignment.Center;
            var tile=new Border{Width=dockItem?38:48,Height=dockItem?38:48,CornerRadius=new CornerRadius(15),BorderThickness=new Thickness(1),BorderBrush=BrushOf("#60FFFFFF"),Background=AppTint(name),Child=Symbol(AppGlyph(name),24,Brushes.White)};
            tile.Margin=new Thickness(4,3,4,3);stack.Children.Add(tile);var text=T(name=="Volume mixer"?"Mixer":name,11,Ink);text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;text.MaxWidth=dockItem?62:78;text.HorizontalAlignment=HorizontalAlignment.Center;text.Margin=new Thickness(0,4,0,1);stack.Children.Add(text);
            if(dockItem){var dot=new Border{Width=4,Height=4,CornerRadius=new CornerRadius(2),Background=running?Accent:Brushes.Transparent,HorizontalAlignment=HorizontalAlignment.Center};stack.Children.Add(dot);}
            b.Content=stack;b.Width=dockItem?68:94;
            var scale=new ScaleTransform(1,1);tile.RenderTransformOrigin=new Point(.5,.5);tile.RenderTransform=scale;
            b.MouseEnter+=(s,e)=>{if(prefs!=null&&prefs.Effects){scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(1.045,Motion(110)));scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(1.045,Motion(110)));}};
            b.MouseLeave+=(s,e)=>{scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(1,Motion(130)));scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(1,Motion(130)));};
            return b;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,EntryPoint="ExtractIconExW")]
        static extern uint ExtractIconEx(string file,int index,IntPtr[] large,IntPtr[] small,uint count);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
        void ApplyShortcutIcon(Button button,string command){
            IntPtr[] handles=new IntPtr[1];
            try{
                string exe=ParseProgramCommand(command)[0];
                if(exe.Length>3&&exe[1]==':'&&exe[2]=='\\'){
                    string redirected=Path.Combine(cfg.BoxRoot,"drive",exe.Substring(0,1),exe.Substring(3));
                    Store.RequireInside(cfg.BoxRoot,redirected);if(File.Exists(redirected))return;
                }
                if(!File.Exists(exe)||exe.StartsWith(cfg.Root,StringComparison.OrdinalIgnoreCase))return;
                if(!exe.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)+"\\",StringComparison.OrdinalIgnoreCase)&&!exe.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)+"\\",StringComparison.OrdinalIgnoreCase))return;
                if(ExtractIconEx(exe,0,handles,null,1)==0||handles[0]==IntPtr.Zero)return;
                var icon=Imaging.CreateBitmapSourceFromHIcon(handles[0],Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(32,32));icon.Freeze();
                var stack=button.Content as StackPanel;var tile=stack==null?null:stack.Children[0] as Border;
                if(tile!=null)tile.Child=new Image{Source=icon,Width=30,Height=30,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            }catch{}finally{if(handles[0]!=IntPtr.Zero)DestroyIcon(handles[0]);}
        }
        Button ActionIcon(string label,string glyph,Action action,bool important=false) {
            var b=B("",action,important);var row=H();row.Children.Add(Symbol(glyph,16,important?Contrast(Accent):Ink));
            if(!String.IsNullOrEmpty(label)){var text=T(label,12,important?Contrast(Accent):Ink,true);text.Margin=new Thickness(7,0,0,0);row.Children.Add(text);}
            b.Content=row;return b;
        }
        void HookWindowDrag(System.Windows.Controls.Panel bar) {
            if(bar.Background==null)bar.Background=Brushes.Transparent;
            bar.MouseLeftButtonDown+=(s,e)=>{
                if(fullscreen||busy)return;
                var node=e.OriginalSource as DependencyObject;
                while(node!=null&&node!=bar){
                    if(node is ButtonBase||node is TextBoxBase||node is Selector)return;
                    if(node is Visual||node is System.Windows.Media.Media3D.Visual3D)node=VisualTreeHelper.GetParent(node);
                    else node=LogicalTreeHelper.GetParent(node);
                }
                if(e.ClickCount==2){WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;e.Handled=true;return;}
                if(WindowState==WindowState.Normal&&e.LeftButton==MouseButtonState.Pressed){try{DragMove();}catch(InvalidOperationException){}e.Handled=true;}
            };
        }
        [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h,int index);
        [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h,int index,IntPtr value);
        static void NonActivating(Window w) {
            w.SourceInitialized+=(s,e)=>{var h=new WindowInteropHelper(w).Handle;long style=GetWindowLongPtr(h,-20).ToInt64();SetWindowLongPtr(h,-20,new IntPtr(style|0x08000000L|0x80L));};
        }
    }
}
