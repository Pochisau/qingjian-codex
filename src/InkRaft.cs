using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QingJian {
static partial class Art {
    // Ink values are deliberately independent of the UI palette.
    static SolidColorBrush Ink(byte tone,byte opacity=255){
        var brush=new SolidColorBrush(Color.FromArgb(opacity,tone,tone,tone));brush.Freeze();return brush;
    }
    static void Wash(DrawingContext c,byte tone,byte opacity,string path){
        c.DrawGeometry(Ink(tone,opacity),null,Geometry.Parse(path));
    }
    static void Stroke(DrawingContext c,Brush brush,Point start,Point end,double width){
        var pen=new Pen(brush,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        c.DrawLine(pen,start,end);
    }
    // t moves along the bamboo, u across the raft. A rising bow and a narrower
    // far end give the small silhouette a clear direction even without shading.
    static Point Cane(double u,double t){
        return new Point(10+31*u+(55-6*u)*t,53+25*u-(40+7*u)*t+29*t*(1-t));
    }
    static Point CaneEdge(double u,double t,double offset){
        return Cane(u,t)+new Vector(.60*offset,.80*offset);
    }
    static void Fiber(DrawingContext c,Brush color,double u,double radius,double from,double to,double top,double bottom,double drift){
        var geo=new StreamGeometry();
        const int samples=18;
        using(var g=geo.Open()){
            for(int j=0;j<=samples*2+1;j++){
                double f=(j<=samples?j:2*samples+1-j)/(double)samples;
                double t=from+(to-from)*f;
                double edge=(j<=samples?top:bottom);
                double wobble=.023*Math.Sin(33*t+u*17)+.018*Math.Sin(62*t+u*9);
                var p=CaneEdge(u,t,radius*(1-.27*t)*(edge+drift*Math.Sin(f*Math.PI)+wobble));
                if(j==0)g.BeginFigure(p,true,true);else g.LineTo(p,true,false);
            }
        }
        geo.Freeze();c.DrawGeometry(color,null,geo);
    }
    static void Bamboo(DrawingContext c,int count,bool detail){
        var rng=new Random(174);
        double r=15.8/(count-1);
        for(int i=0;i<count;i++){
            double u=(double)i/(count-1),end=1-.028*(i%2),start=.021*((i+1)%3);
            var near=Cane(u,start);
            c.DrawEllipse(Ink(32),null,Cane(u,end),r*.72,r*.66);
            if(detail)Fiber(c,Ink(9,30),u,r,start,end,-1.14,1.13,-.02);
            Fiber(c,Ink((byte)(22+(i*11)%35)),u,r,start,end,-1,1,.03);
            Fiber(c,Ink(255,detail?(byte)101:(byte)54),u,r,start,end-.024,-.81,-.32,.06);
            if(detail){
                Fiber(c,Ink(0,120),u,r,start,.97,.39,.92,-.08);
                for(int j=0;j<18;j++){
                    double t=.045+rng.NextDouble()*.83,off=-.87+rng.NextDouble()*1.55;
                    Fiber(c,Ink(j%2==0?(byte)255:(byte)0,(byte)rng.Next(45,192)),u,r,t,
                        Math.Min(end,t+.024+.23*rng.NextDouble()),off,off+.024+.083*rng.NextDouble(),.035);
                }
                for(double t=.1+.06*(i%3);t<.96;t+=.27){
                    double w=r*(1-.27*t);
                    Stroke(c,Ink(232,215),CaneEdge(u,t,-.92*w),CaneEdge(u,t-.014,.82*w),w*.22);
                    Stroke(c,Ink(15),CaneEdge(u,t+.014,-w),CaneEdge(u,t+.002,w),w*.23);
                }
            }
            c.DrawEllipse(Ink(14),null,near,r*1.06,r*.94);
            c.DrawEllipse(Ink(245),null,near,r*.82,r*.67);
            c.DrawEllipse(Ink(28),null,near+new Vector(.09*r,-.03*r),r*.51,r*.45);
        }
        foreach(double t in new[]{.245,.775}){
            var a=Cane(-.14,t);var b=Cane(1.125,t-.01);
            double w=(detail?4.4:5.4)*(1-.22*t);
            Stroke(c,Ink(255,238),a,b,w*1.55);
            Stroke(c,Ink(13),a,b,w);
            if(!detail)continue;
            Stroke(c,Ink(215,184),a+new Vector(.7,-.77),b+new Vector(.9,-.92),w*.24);
            for(int i=0;i<count;i++){
                double u=i/(double)(count-1);
                Point p=Cane(u,t-.005);
                Stroke(c,Ink(10),p+new Vector(-1.9,1.9),p+new Vector(2,-2.9),1.76);
                Stroke(c,Ink(236),p+new Vector(-1.4,2.2),p+new Vector(1.6,-1.6),.53);
            }
        }
    }
    static void Raft(DrawingContext c,int size){
        // Broken ripples and a diluted reflection under the near ends.
        if(size>=32){
            Wash(c,30,42,"M5,62 Q24,57 65,60 L52,62 79,63 Q47,67 24,65Z M23,70 L76,68 53,71 71,73 27,74Z M28,81 Q58,77 81,81 L57,82 55,85 38,84Z");
            Wash(c,20,116,"M53,50 Q65,47 96,49 L74,50 78,51Z M5,70 Q22,68 38,70 L33,71Z M23,86 Q38,83 64,86 L43,87Z M66,76 Q76,74 88,76Z");
            Wash(c,22,143,"M7,48 Q17,46 30,48 L23,49Z M55,66 Q71,62 94,64 L71,65Z M8,75 L26,74 18,76Z");
        }
        Bamboo(c,size<22?3:size<42?4:5,size>=46);
        if(size>=46){
            Wash(c,32,150,"M50,90 Q56,88 65,89Z M11,80 L21,78 27,79Z M62,57 Q75,55 88,56Z M76,71 L94,69 85,71Z");
            Wash(c,35,85,"M37,92 Q39,91 48,92 L45,93Z M5,66 L12,65 19,66Z");
        }
    }
    // Vary the deposited ink along the fibres of the paper, leaving the
    // unobstructed white space, transparency and small icon silhouettes clean.
    static BitmapSource InkDrawing(int w,int h,int units,Action<DrawingContext> paint){
        var bmp=Draw(w,h,units,paint);
        if(w<96)return bmp;
        var data=new byte[w*h*4];bmp.CopyPixels(data,w*4,0);
        var rng=new Random(29);
        for(int y=0;y<h;y++){
            double fibre=0;
            for(int x=0;x<w;x++){
                int i=4*(y*w+x),a=data[i+3],v=data[i];
                fibre=.79*fibre+.21*(rng.NextDouble()-.5);
                int density=a-v;
                if(density<3)continue;
                double noise=fibre*2.7+rng.NextDouble()-.5;
                int shift=(int)Math.Round(noise*Math.Min(30,density*.34));
                if(a<255){
                    int alpha=Math.Max(0,Math.Min(255,a-shift));
                    v=v*alpha/a;
                    data[i+3]=(byte)alpha;
                }else v=Math.Max(0,Math.Min(255,v+shift));
                data[i]=data[i+1]=data[i+2]=(byte)v;
            }
        }
        var result=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,data,w*4);
        result.Freeze();return result;
    }
    public static BitmapSource Logo(int size){
        return InkDrawing(size,size,100,delegate(DrawingContext c){
            var paper=new LinearGradientBrush(Colors.White,Color.FromRgb(243,243,243),72);
            c.DrawRoundedRectangle(paper,new Pen(Ink(0,32),1.1),new Rect(1,1,98,98),22,22);
            if(size>=46){
                var mist=new LinearGradientBrush(Color.FromArgb(38,24,24,24),Color.FromArgb(0,24,24,24),85);
                c.DrawEllipse(mist,null,new Point(47,45),34,34);
                Wash(c,255,195,"M13,32 Q42,27 58,31 L43,32 60,33 15,35Z M23,21 Q47,20 53,22Z");
            }
            Raft(c,size);
        });
    }
    static void Ridge(DrawingContext c,Random rng,double x,double width,double floor,byte strength,params double[] heights){
        // Overlap a few ragged, thinning washes. The lower edges disappear into mist.
        for(int k=0;k<4;k++){
            var shape=new StreamGeometry();
            using(var g=shape.Open()){
                g.BeginFigure(new Point(x,floor),true,true);
                for(int i=0;i<=210;i++){
                    double f=i*(heights.Length-1)/210.0;
                    int at=Math.Min(heights.Length-2,(int)f);
                    double h=heights[at]+(heights[at+1]-heights[at])*(f-at);
                    double noise=Math.Sin(i*.42)*1.12+Math.Sin(i*1.66)*.64+rng.NextDouble()*3-1.5;
                    g.LineTo(new Point(x+width*i/210,floor-Math.Max(0,h*(1-.063*k)+noise)),false,false);
                }
                g.LineTo(new Point(x+width,floor),false,false);
            }
            c.DrawGeometry(new LinearGradientBrush(Color.FromArgb(strength,34,34,34),Color.FromArgb(0,70,70,70),90),null,shape);
        }
    }
    public static BitmapSource Hero(){return InkDrawing(912,444,304,delegate(DrawingContext c){
        var rng=new Random(113);
        c.DrawEllipse(Ink(25,23),null,new Point(211,34),17,17);
        Ridge(c,rng,31,243,81,15,0,12,20,28,22,34,40,36,48,38,27,29,20,22,30,37,34,53,47,51,39,27,24,26,0);
        Ridge(c,rng,8,142,89,35,0,17,26,23,31,37,35,44,34,26,29,22,17,22,16,14,10,3,0);
        Ridge(c,rng,174,122,83,34,0,8,16,14,26,37,35,42,48,36,30,31,23,14,12,0);
        Wash(c,43,49,"M7,88 Q42,84 79,88 L51,89 96,90 43,91Z M197,80 Q236,78 293,81 L261,82Z");
        for(int i=0;i<86;i++){
            double x=24+rng.NextDouble()*254,y=84+rng.NextDouble()*48;
            double d=1-Math.Pow((x-150)/136,2)-Math.Pow((y-89)/54,2);
            if(d>0)c.DrawEllipse(Ink(18,(byte)rng.Next(10,51)),null,new Point(x,y),d*(3+24*rng.NextDouble()),rng.NextDouble()*.62+.14);
        }
        Wash(c,24,217,"M85,25 Q90,25 93,30 Q94,26 101,23 Q96,27 93,33 Q90,27 85,25Z M71,34 Q75,34 77,37 Q79,34 83,34 Q78,36 77,39 Q76,36 71,34Z");
        Wash(c,35,48,"M75,117 Q141,110 220,109 L179,113 197,114 155,116 174,118 111,119Z M92,122 Q156,119 207,122 L154,124 114,123Z M134,134 L172,133 141,136Z");
        // The landscape sees the same raft low over the river, from the bank.
        // Keep the raft's original proportions. The previous non-uniform
        // transform made the welcome illustration look stretched.
        c.PushTransform(new TranslateTransform(101,53));
        c.PushTransform(new ScaleTransform(1.0,1.0));
        Raft(c,256);
        c.Pop();c.Pop();
    });}
}
}
