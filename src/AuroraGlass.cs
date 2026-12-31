using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;

namespace AsterDesk {
    internal sealed partial class Shell {
        readonly Dictionary<Border,Rect> frostLayers=new Dictionary<Border,Rect>();
        BitmapSource frostedWallpaper;
        Size frostSize;
        bool renderingFrost;
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool SetWindowDisplayAffinity(IntPtr window,uint affinity);
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool GetWindowDisplayAffinity(IntPtr window,out uint affinity);
        bool ApplyCapture(Window window,bool allow){
            var h=new WindowInteropHelper(window).Handle;
            if(h==IntPtr.Zero)return false;
            uint requested=allow?0u:1u,actual;
            return SetWindowDisplayAffinity(h,requested)&&GetWindowDisplayAffinity(h,out actual)&&actual==requested;
        }
        void ProtectDialog(Window w){
            if(opened&&prefs!=null&&!prefs.AllowCapture)w.SourceInitialized+=(s,e)=>{if(!ApplyCapture(w,false))w.Title+=" · capture protection unavailable";};
        }
        void ApplySessionCapture(){
            if(!ApplyCapture(this,prefs==null||prefs.AllowCapture)&&prefs!=null&&!prefs.AllowCapture)
                Notice("Windows could not verify capture protection. The desktop may be visible to screenshot and recording tools.");
        }
        void SetCapturePreference(bool allow){
            bool old=prefs.AllowCapture;
            if(!ApplyCapture(this,allow))throw new InvalidOperationException("Windows could not apply the requested capture setting.");
            prefs.AllowCapture=allow;
            try{ShortFileWrite(()=>Store.SavePrefs(cfg,prefs));}
            catch{prefs.AllowCapture=old;ApplyCapture(this,old);throw;}
        }
        static void ClipRounded(Border b,double radius){
            Action update=()=>{if(b.ActualWidth>0&&b.ActualHeight>0)b.Clip=new RectangleGeometry(new Rect(0,0,b.ActualWidth,b.ActualHeight),radius,radius);};
            b.SizeChanged+=(s,e)=>update();b.Loaded+=(s,e)=>update();
        }
        void Frost(Border b){
            frostLayers[b]=Rect.Empty;b.Unloaded+=(s,e)=>{frostLayers.Remove(b);};
        }
        void ResetFrost(){
            frostLayers.Clear();frostedWallpaper=null;frostSize=new Size();
        }
        void InvalidateFrostTint(){foreach(var layer in frostLayers.Keys.ToArray())frostLayers[layer]=Rect.Empty;UpdateFrost();}
        TimeSpan Motion(int milliseconds){int speed=prefs==null?100:prefs.AnimationSpeed;return TimeSpan.FromMilliseconds(speed<=0?0:milliseconds*100.0/Math.Max(20,speed));}
        void InvalidateFrostScene(){
            frostedWallpaper=null;
            foreach(var layer in frostLayers.Keys.ToArray())frostLayers[layer]=Rect.Empty;
        }
        void RefreshWallpaper(){
            if(root==null)return;
            root.Background=Wallpaper();InvalidateFrostScene();
        }
        static void BlurAxis(byte[] source,byte[] dest,int width,int height,int radius,bool horizontal){
            int length=horizontal?width:height,lines=horizontal?height:width,divisor=radius*2+1;
            int step=horizontal?4:width*4,lineStep=horizontal?width*4:4;
            for(int line=0;line<lines;line++){
                int origin=line*lineStep;
                for(int channel=0;channel<4;channel++){
                    int start=origin+channel,sum=0;
                    for(int k=-radius;k<=radius;k++)sum+=source[start+Math.Max(0,Math.Min(length-1,k))*step];
                    for(int x=0;x<length;x++){
                        dest[start+x*step]=(byte)(sum/divisor);
                        sum-=source[start+Math.Max(0,x-radius)*step];
                        sum+=source[start+Math.Min(length-1,x+radius+1)*step];
                    }
                }
            }
        }
        void UpdateFrost(){
            if(renderingFrost||root==null||root.ActualWidth<10||root.ActualHeight<10||frostLayers.Count==0)return;
            var size=new Size(root.ActualWidth,root.ActualHeight);
            if(frostedWallpaper==null||!size.Equals(frostSize)){
                try{
                    renderingFrost=true;
                    // Render the real desktop wallpaper and separate desktop icon layer.
                    // Never capture foreground native apps, private dialogs or file explorer content.
                    double scale=Math.Min(1,900.0/Math.Max(size.Width,size.Height));
                    int w=Math.Max(1,(int)Math.Ceiling(size.Width*scale)),h=Math.Max(1,(int)Math.Ceiling(size.Height*scale));
                    var visual=new DrawingVisual();
                    using(var dc=visual.RenderOpen()){
                        dc.DrawRectangle(root.Background,null,new Rect(0,0,w,h));
                        if(opened&&!busy&&shortcutGrid!=null&&shortcutGrid.IsLoaded&&shortcutGrid.ActualWidth>0&&shortcutGrid.ActualHeight>0){
                            var origin=shortcutGrid.TranslatePoint(new Point(0,0),root);
                            // Sample only the independent icon canvas to avoid recursive panel rendering.
                            var icons=new VisualBrush(shortcutGrid){Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.Absolute,
                                Viewbox=new Rect(0,0,shortcutGrid.ActualWidth,shortcutGrid.ActualHeight)};
                            dc.DrawRectangle(icons,null,new Rect(origin.X*scale,origin.Y*scale,shortcutGrid.ActualWidth*scale,shortcutGrid.ActualHeight*scale));
                        }
                    }
                    var bitmap=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);
                    // Three separable box passes approximate Gaussian blur, with clamped edges.
                    // CPU sampling is independent of optional GPU effects and DWM composition.
                    var pixels=new byte[w*h*4];bitmap.CopyPixels(pixels,w*4,0);
                    var scratch=new byte[pixels.Length];int radius=Math.Max(4,(int)Math.Round(18*scale));
                    for(int pass=0;pass<3;pass++){BlurAxis(pixels,scratch,w,h,radius,true);BlurAxis(scratch,pixels,w,h,radius,false);}
                    frostedWallpaper=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,pixels,w*4);frostedWallpaper.Freeze();frostSize=size;
                    foreach(var layer in frostLayers.Keys.ToArray())frostLayers[layer]=Rect.Empty;
                }catch{frostSize=size;return;}finally{renderingFrost=false;}
            }
            foreach(var layer in frostLayers.Keys.ToArray()){
                try{
                    if(!layer.IsLoaded||layer.ActualWidth<1||layer.ActualHeight<1)continue;
                    var pos=layer.TranslatePoint(new Point(0,0),root);
                    var rect=new Rect(pos.X,pos.Y,layer.ActualWidth,layer.ActualHeight);
                    if(rect.Equals(frostLayers[layer]))continue;
                    var local=new Rect(0,0,rect.Width,rect.Height);
                    var group=new DrawingGroup{ClipGeometry=new RectangleGeometry(local)};
                    group.Children.Add(new ImageDrawing(frostedWallpaper,new Rect(-pos.X,-pos.Y,size.Width,size.Height)));
                    string tint=prefs==null?"Balanced":prefs.GlassStrength;
                    var overlay=tint=="Subtle"?GlassBrush("#461D1530","#711C142B"):tint=="Opaque"?GlassBrush("#EA1D1530","#F01A1428"):GlassBrush("#861A132C","#A31B142D");
                    group.Children.Add(new GeometryDrawing(overlay,null,new RectangleGeometry(local)));
                    var highlight=new LinearGradientBrush{StartPoint=new Point(.5,0),EndPoint=new Point(.5,1)};
                    highlight.GradientStops.Add(new GradientStop(Color.FromArgb(42,255,255,255),0));
                    highlight.GradientStops.Add(new GradientStop(Color.FromArgb(9,255,255,255),.13));
                    highlight.GradientStops.Add(new GradientStop(Colors.Transparent,.70));
                    highlight.GradientStops.Add(new GradientStop(Color.FromArgb(18,190,164,255),1));
                    group.Children.Add(new GeometryDrawing(highlight,null,new RectangleGeometry(local)));
                    layer.Background=new DrawingBrush(group){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=local,Stretch=Stretch.Fill};
                    frostLayers[layer]=rect;
                }catch(InvalidOperationException){}
            }
        }
    }
}
