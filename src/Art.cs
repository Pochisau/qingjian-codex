using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace QingJian {
static partial class Art {
    public static SolidColorBrush ColorOf(string s){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+s));b.Freeze();return b;}
    static LinearGradientBrush Blend(string a,string b){return new LinearGradientBrush(ColorOf(a).Color,ColorOf(b).Color,60);}
    static void Fill(DrawingContext c,string color,string path){c.DrawGeometry(ColorOf(color),null,Geometry.Parse(path));}
    static void Glow(DrawingContext c,string color,double x,double y,double r){c.DrawEllipse(ColorOf(color),null,new Point(x,y),r,r);}
    // A tall local illustration for the rail. The image is drawn once at double size.
    public static BitmapSource Hills(){return Draw(560,1760,280,delegate(DrawingContext c){
        var sky=new LinearGradientBrush{StartPoint=new Point(.18,0),EndPoint=new Point(.78,1)};
        sky.GradientStops.Add(new GradientStop(ColorOf("4AB8BC").Color,0));
        sky.GradientStops.Add(new GradientStop(ColorOf("B8E4D6").Color,.19));
        sky.GradientStops.Add(new GradientStop(ColorOf("FFCB8C").Color,.37));
        sky.GradientStops.Add(new GradientStop(ColorOf("FFF0C9").Color,.49));
        sky.GradientStops.Add(new GradientStop(ColorOf("50C0B6").Color,.78));
        sky.GradientStops.Add(new GradientStop(ColorOf("187E7F").Color,1));
        c.DrawRectangle(sky,null,new Rect(0,0,280,880));
        Glow(c,"54FFF1B8",210,282,68);Glow(c,"FFFFE5",210,282,39);
        Fill(c,"56FFFEF1","M0,154 Q56,143 99,186 T231,210 Q143,245 80,214 T0,205Z");
        Fill(c,"93F3B98C","M0,346 L65,301 L104,325 L123,319 L197,364 L280,337 L280,467 L0,467Z");
        Fill(c,"90A6B8B4","M0,310 L33,329 L89,382 L130,369 L181,386 L240,328 L280,315 L280,474 L0,474Z");
        c.DrawGeometry(Blend("439F9E","CAE5D1"),null,Geometry.Parse("M0,329 Q58,345 103,403 L128,398 Q191,447 280,448 L280,568 L0,580Z"));
        c.DrawGeometry(Blend("BCE5CE","137C81"),null,Geometry.Parse("M0,478 Q70,464 116,423 L141,428 Q205,403 247,371 L280,361 L280,565 L0,592Z"));
        Fill(c,"A2FFF8D7","M0,446 C111,520 167,431 280,482 L280,624 L0,624Z");
        c.DrawGeometry(Blend("228A82","86D6BE"),null,Geometry.Parse("M0,414 L44,433 L86,485 Q133,493 168,526 L280,556 L280,601 L0,601Z"));
        c.DrawRectangle(Blend("DFF2DA","38ACA8"),null,new Rect(0,539,280,341));
        Fill(c,"78FFF6C6","M23,577 L169,566 L266,576 L116,583 L57,616 L194,621 L0,640Z");
        c.DrawGeometry(Blend("40BAA2","04505C"),null,Geometry.Parse("M0,705 C112,660 77,557 192,542 L242,497 L280,484 L280,880 L0,880Z"));
        c.DrawGeometry(Blend("08746E","62CCA5"),null,Geometry.Parse("M0,596 C65,601 67,684 164,713 Q198,798 280,786 L280,880 L0,880Z"));
        Fill(c,"98004D57","M0,838 Q118,779 155,773 Q240,755 280,667 L280,880 L0,880Z");
    });}
    public static ImageBrush FrostTexture(){
        const int n=96;
        var pixels=new byte[n*n];new Random(2026).NextBytes(pixels);
        var tile=BitmapSource.Create(n,n,96,96,PixelFormats.Gray8,null,pixels,n);
        var brush=new ImageBrush(tile){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,n,n)};
        brush.Freeze();return brush;
    }
    public static BitmapSource Draw(int w,int h,double units,Action<DrawingContext> paint){
        var visual=new DrawingVisual();using(var c=visual.RenderOpen()){c.PushTransform(new ScaleTransform(w/units,w/units));paint(c);c.Pop();}
        var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(visual);bmp.Freeze();return bmp;
    }
    public static void Png(BitmapSource img,Stream output){var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(img));encoder.Save(output);}
#if MAKEICON
    [STAThread] public static void Main(){
        var sizes=new[]{16,20,24,32,40,48,64,96,128,256};var parts=new byte[sizes.Length][];
        using(var w=new BinaryWriter(File.Create("QingJian.ico"))){
            w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)sizes.Length);int offset=6+sizes.Length*16;
            for(int i=0;i<sizes.Length;i++){
                int n=sizes[i];using(var ms=new MemoryStream()){Png(Logo(n),ms);parts[i]=ms.ToArray();}
                w.Write((byte)n);w.Write((byte)n);w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)32);
                w.Write(parts[i].Length);w.Write(offset);offset+=parts[i].Length;
            }
            foreach(var p in parts)w.Write(p);
        }
    }
#endif
}
}

