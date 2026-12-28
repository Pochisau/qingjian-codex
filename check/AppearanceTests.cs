using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QingJian {
partial class PanelApp {
    void Press(string name){
        var button=Btn(name);
        if(!button.IsEnabled)throw new Exception("Disabled button: "+name);
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
    }
    void CheckFoot(){
        win.UpdateLayout();
        var rail=W<Border>("Rail");
        var status=L("Connection");
        double end=status.TranslatePoint(new Point(status.ActualWidth,0),rail).X;
        Check(end<Btn("Appearance").TranslatePoint(new Point(0,0),rail).X
            &&status.ActualWidth>=status.DesiredSize.Width-.5&&Btn("Settings").ActualWidth>=31,
            "footer fits "+rail.ActualWidth+" wide, status width "+status.ActualWidth);
    }
    static BitmapSource BackdropTestImage(){
        return Art.Draw(3000,1500,600,delegate(DrawingContext dc){
            var sky=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(.3,1)};
            sky.GradientStops.Add(new GradientStop(C("304B99").Color,0));
            sky.GradientStops.Add(new GradientStop(C("8F8EE7").Color,.37));
            sky.GradientStops.Add(new GradientStop(C("FF9D87").Color,.67));
            sky.GradientStops.Add(new GradientStop(C("FFD897").Color,1));
            dc.DrawRectangle(sky,null,new Rect(0,0,600,300));
            dc.DrawEllipse(C("FFF0B9"),null,new Point(254,118),18,18);
            dc.DrawGeometry(C("7068B8"),null,Geometry.Parse("M0,191 L171,210 L235,162 L269,181 L342,131 L475,203 L600,90 L600,300 L0,300Z"));
            dc.DrawGeometry(C("424B88"),null,Geometry.Parse("M0,150 L145,162 L248,226 L300,188 L328,206 L392,154 L600,247 L600,300 L0,300Z"));
            dc.DrawGeometry(C("253162"),null,Geometry.Parse("M0,172 Q177,291 334,220 L600,276 L600,300 L0,300Z"));
            dc.DrawRectangle(Brushes.Black,null,new Rect(0,0,102,300));
            dc.DrawRectangle(Brushes.White,null,new Rect(498,0,102,300));
        });
    }
    Color RailSample(int x=175){
        var rail=W<Border>("Rail");win.UpdateLayout();
        var bmp=new RenderTargetBitmap((int)rail.ActualWidth,(int)rail.ActualHeight,96,96,PixelFormats.Pbgra32);
        bmp.Render(rail);
        var px=new byte[4];bmp.CopyPixels(new Int32Rect(x,260,1,1),px,4,0);
        return Color.FromRgb(px[2],px[1],px[0]);
    }
    async Task ExerciseAppearance(){
        Check(rpc==null&&!ready&&appearance.Photo==null&&appearance.Blur>0,"built-in frosted wallpaper without server access");
        threadId="demo1";DemoHistory();
        Lamp("已连接 · 独立配置","10A280");
        CheckFoot();
        Lamp("本机预览","10A280");
        L("Folder").Text="示例项目";
        await Snapshot("Sidebar");
        await ThemeChecks();
        input.Text="保留这条草稿";
        Press("Appearance");
        Check(editingAppearance!=appearance&&W<Grid>("AppearanceLayer").IsVisible,"open appearance editor");
        await Snapshot("Appearance");
        var fade=W<Slider>("BackgroundFade");var blur=W<Slider>("FrostRadius");var position=W<Slider>("CropPosition");
        var photo=W<Border>("RailPhoto");
        var track=(Track)fade.Template.FindName("PART_Track",fade);
        Check(track!=null&&track.Thumb.ActualWidth>=17&&track.Maximum==100&&track.Value==appearance.Fade,"live slider template");
        fade.Value=100;blur.Value=0;
        Check(photo.Opacity==0&&photo.Effect==null&&W<Border>("Rail").Opacity==1&&W<Grid>("MainPanel").Opacity==1,"100 percent hides only background and zero disables blur");
        Press("CancelAppearance");
        Check(photo.Opacity>0&&photo.Effect==frost&&appearance.Fade==18&&W<Border>("Rail").IsHitTestVisible,"cancel restores immediately");
        string camera=Path.Combine(Paths.Data,"相机.jpg");
        var jpg=new JpegBitmapEncoder();
        var metadata=new BitmapMetadata("jpg");
        metadata.SetQuery("/app1/ifd/{ushort=274}",(ushort)6);
        var strip=Art.Draw(600,100,600,c=>c.DrawRectangle(Brushes.Coral,null,new Rect(0,0,600,100)));
        jpg.Frames.Add(BitmapFrame.Create(strip,null,metadata,null));
        using(var stream=File.Create(camera))jpg.Save(stream);
        Press("Appearance");DropWallpaper(new[]{camera});
        await Wait(()=>Btn("PickWallpaper").IsEnabled,"EXIF image");
        Check(editingAppearance.Photo!=null&&editingAppearance.Photo.PixelWidth==100&&editingAppearance.Photo.PixelHeight==600
            &&L("CropTitle").Text=="上下取景","portrait EXIF rotation and vertical crop");
        Press("CancelAppearance");File.Delete(camera);
        string path=Path.Combine(Paths.Data,"晚霞 · 横图 #1.png");
        using(var file=File.Create(path))Art.Png(BackdropTestImage(),file);
        Press("Appearance");DropWallpaper(new[]{path});
        Press("CancelAppearance");Press("Appearance");
        await Task.Delay(350);
        Check(railBrush.ImageSource==hills&&editingAppearance.Photo==null,"cancelled decode does not replace reopened preview");
        DropWallpaper(new[]{path});
        await Wait(()=>Btn("PickWallpaper").IsEnabled,"read photo");
        Check(editingAppearance.Photo!=null&&editingAppearance.Photo.PixelWidth<3000&&editingAppearance.Photo.IsFrozen,
            "downsampled static photo preview "+L("AppearanceStatus").Text);
        DropHomeWallpaper(new[]{path});
        await Wait(()=>Btn("PickHomeWallpaper").IsEnabled,"read home photo");
        Check(editingAppearance.HomePhoto!=null&&W<StackPanel>("HomePage").IsVisible&&homeBrush.ImageSource==editingAppearance.HomePhoto,
            "independent home wallpaper preview");
        DropLogo(new[]{path});
        await Wait(()=>Btn("PickLogo").IsEnabled,"read custom logo");
        Check(editingAppearance.LogoPhoto!=null&&W<Image>("Hero").Source==editingAppearance.LogoPhoto&&W<Image>("Brand").Source==editingAppearance.LogoPhoto,
            "custom logo covers welcome and brand");
        Check(attachments.Count==0&&input.Text=="保留这条草稿"&&!W<ScrollViewer>("AttachmentScroll").IsVisible,"preview is separate from message and draft");
        File.Delete(path);
        fade.Value=0;blur.Value=0;position.Value=0;
        var dark=RailSample();
        position.Value=100;
        var light=RailSample();
        Check(light.R-dark.R>70&&dark.R>131&&photo.Opacity==1,"crop changes rendered pixels, contrast retained "+dark+" / "+light);
        position.Value=7;var sharp=RailSample(171);blur.Value=28;var frosted=RailSample(171);
        Check(Math.Abs(sharp.B-frosted.B)>8,"blur changes pixels near a hard edge "+sharp+" / "+frosted);
        fade.Value=100;var clear=RailSample();position.Value=0;
        Check(clear==RailSample(),"fully transparent background is independent of photo position");
        fade.Value=24;blur.Value=10;position.Value=45;
        Check(L("FadeReadout").Text=="24%"&&frost.Radius==10&&Math.Abs(photo.Opacity-.76)<.001,"preview tracks numeric settings");
        await Snapshot("Custom");
        win.Width=846;win.Height=590;
        await Snapshot("CustomCompact");
        Lamp("已连接 · 独立配置","10A280");
        CheckFoot();
        Lamp("本机预览","10A280");
        Check(W<Grid>("AppearanceCard").ActualHeight<win.ActualHeight-30&&Btn("SaveAppearance").IsVisible&&Btn("SaveAppearance").TranslatePoint(new Point(),win).Y<win.ActualHeight-36,"compact editor fits");
        string bad=Path.Combine(Paths.Data,"无法解码.png");
        File.WriteAllText(bad,"invalid image");
        var draft=editingAppearance.Photo;
        DropWallpaper(new[]{bad});await Wait(()=>Btn("PickWallpaper").IsEnabled,"bad file");
        Check(L("AppearanceStatus").IsVisible&&editingAppearance.Photo==draft,"malformed image retains preview");
        File.Delete(bad);
        Press("SaveAppearance");await Wait(()=>!savingAppearance,"save");
        string warning;
        var restored=SidebarAppearance.Load(out warning);
        Check(warning==""&&restored.Photo!=null&&restored.HomePhoto!=null&&restored.LogoPhoto!=null&&restored.Name==Path.GetFileName(path)&&restored.Fade==24&&restored.Blur==10&&restored.Position==45,"reload all appearance images from local copies after original was removed");
        string prefs=Path.Combine(Paths.Data,"sidebar.json");
        Check(!File.ReadAllText(prefs).Contains(Paths.Data)&&Directory.GetFiles(Paths.Data,"sidebar-*.png").Length==1,"no original path, one local copy");
        EditAppearance(true);
        ThemeField.Text="#90498E";
        Press("SaveAppearance");await Wait(()=>!savingAppearance,"save theme with image");
        var withTheme=SidebarAppearance.Load(out warning);
        Check(withTheme.ImageId==restored.ImageId&&withTheme.Blur==10&&withTheme.Accent=="90498E","theme changes preserve cached background");
        EditAppearance(true);Press("DefaultAppearance");
        Check(editingAppearance.Photo==draft&&editingAppearance.Accent==ThemePalette.Default,"reset theme only");
        Press("CancelAppearance");
        using(var held=File.Open(prefs,FileMode.Open,FileAccess.Read,FileShare.Read)){
            Press("Appearance");fade.Value=12;
            Press("SaveAppearance");await Wait(()=>!savingAppearance,"locked preference");
            Check(editingAppearance!=null&&L("AppearanceStatus").IsVisible&&appearance.Fade==24,"write failure leaves editor and previous settings intact");
            Press("CancelAppearance");
        }
        Check(SidebarAppearance.Load(out warning).Fade==24&&Directory.GetFiles(Paths.Data,"*.tmp").Length==0,"no partial writes");
        ToggleRail();win.UpdateLayout();ToggleRail();win.UpdateLayout();
        Check(railBrush.ImageSource==draft&&W<Border>("Rail").ActualWidth>200,"fold/unfold retains background");
        Press("Appearance");Press("DefaultAppearance");Press("CloseAppearance");
        Check(railBrush.ImageSource==draft&&input.Text=="保留这条草稿","cancel reset retains photo and draft");
        Press("Appearance");blur.Value=28;Press("SaveAppearance");await Wait(()=>!savingAppearance,"resave");
        var adjusted=SidebarAppearance.Load(out warning);
        Check(editingAppearance==null&&adjusted.ImageId==restored.ImageId&&adjusted.Blur==28&&frost.Radius==28,"slider-only save reuses photo");
        string cache=Directory.GetFiles(Paths.Data,"sidebar-*.png")[0];
        File.WriteAllText(cache,"invalid");
        Check(SidebarAppearance.Load(out warning).Photo==null&&warning!="","damaged cache falls back without crashing");
        Press("Appearance");Press("DefaultAppearance");Press("SaveAppearance");await Wait(()=>!savingAppearance,"reset");
        var reset=SidebarAppearance.Load(out warning);
        Check(reset.Photo==null&&reset.Blur==7&&reset.Fade==18&&!File.Exists(cache)&&reset.Accent=="90498E","reset background keeps the theme");
        File.WriteAllText(prefs,J.Json(new{transparency=121,blur=-1,position=300}));
        var bounded=SidebarAppearance.Load(out warning);
        Check(bounded.Accent==ThemePalette.Default,"read version 1.1 preferences");
        File.WriteAllText(prefs,J.Json(new{accent="not a colour",blur=24}));
        var valid=SidebarAppearance.Load(out warning);
        Check(valid.Accent==ThemePalette.Default&&valid.Blur==24,"bad colour leaves background controls intact");
        Check(bounded.Fade==100&&bounded.Blur==0&&bounded.Position==100,"invalid settings clamped");
        Press("Appearance");SelectAppearancePage(2);Press("DefaultAppearance");SelectAppearancePage(3);Press("DefaultAppearance");Press("SaveAppearance");await Wait(()=>!savingAppearance,"reset home and logo");
        File.Delete(prefs);
    }
}
}
