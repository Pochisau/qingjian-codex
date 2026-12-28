using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace QingJian {
partial class PanelApp {
    static string ColorCode(Brush b){return ThemePalette.Hex(((SolidColorBrush)b).Color);}
    static bool Monochrome(BitmapSource image){
        var bmp=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
        byte[] data=new byte[bmp.PixelWidth*bmp.PixelHeight*4];
        bmp.CopyPixels(data,bmp.PixelWidth*4,0);
        int dark=0;
        for(int i=0;i<data.Length;i+=4){
            if(data[i]!=data[i+1]||data[i]!=data[i+2])return false;
            if(data[i+3]>140&&data[i]<100)dark++;
        }
        return dark>data.Length/600;
    }
    async Task ThemeChecks(){
        var logo=(BitmapSource)W<Image>("Brand").Source;
        var hero=(BitmapSource)W<Image>("Hero").Source;
        Check(Monochrome(logo)&&Monochrome(hero)&&Monochrome((BitmapSource)win.Icon)&&Monochrome(avatar),"brand, full welcome art and message icon are ink only");
        foreach(int n in new[]{16,20,24,32,40,48,64,96,128,256})if(!Monochrome(Art.Logo(n)))throw new Exception("colour in icon "+n);
        using(var f=File.Create(Path.Combine(testDir,"InkRaft.png")))Art.Png(Art.Logo(768),f);
        using(var f=File.Create(Path.Combine(testDir,"InkLandscape.png")))Art.Png(hero,f);
        var original=((SolidColorBrush)Btn("NewChat").Background).Color;
        var bubble=(Grid)UserBubble("选一种喜欢的主题颜色。",new List<string>());
        var body=(Border)bubble.Children[0];
        var before=ColorCode(body.Background);
        var history=W<StackPanel>("History").Children.OfType<Button>().First(x=>x.Background==theme.Selected);
        var selected=ColorCode(history.Background);
        chat.Children.Add(bubble);
        var reply=new StreamNode(this,chat);
        reply.End("## 主题预览\n可以随时调整主题色，保留原来的侧栏背景。\n\n也可以直接输入色号，例如 `#7953AB`。");
        Show("Welcome",false);Show("ChatScroll",true);
        Press("Appearance");Press("ThemeTab");win.UpdateLayout();
        var swatches=W<UniformGrid>("ThemePresets").Children.OfType<Button>().ToArray();
        Check(swatches.Length==8&&W<StackPanel>("ThemePage").IsVisible&&!W<StackPanel>("WallpaperPage").IsVisible,"theme and wallpaper tabs");
        foreach(var b in swatches){
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
            if(editingAppearance.Accent!=(string)b.Tag||ColorCode(Btn("NewChat").Background)!=(string)b.Tag)throw new Exception("preset "+b.Tag+" displayed "+ColorCode(Btn("NewChat").Background));
        }
        Check(appearance.Accent==ThemePalette.Default&&ColorCode(body.Background)!=before&&ColorCode(history.Background)!=selected,"eight presets update existing bubbles and history without committing");
        ThemeField.Text="7953ab";
        Check(editingAppearance.Accent=="7953AB"&&ColorCode(Btn("Send").Background)=="7953AB"&&ColorCode(Btn("SaveAppearance").Background)=="7953AB","hex code updates static and dynamic controls");
        Check(W<ScrollViewer>("AppearanceScroll").ScrollableHeight<1,"theme picker fits");
        ThemeField.Text="#7953AB";
        await Snapshot("Theme");
        Press("CloseAppearance");
        Check(((SolidColorBrush)Btn("NewChat").Background).Color==original&&ColorCode(body.Background)==before&&ColorCode(history.Background)==selected,"exact rollback including existing controls");
        EditAppearance(true);win.UpdateLayout();
        var square=W<Grid>("ToneField");
        W<Slider>("HueSlider").Value=240;PickTone(new Point(square.ActualWidth,0));
        Check(ThemeField.Text=="#0000FF"&&editingAppearance.Accent=="0000FF","hue and saturation/brightness controls");
        PickTone(new Point(-1,0));
        Check(ColorCode(Btn("NewChat").Foreground)=="000000"&&editingAppearance.Accent=="FFFFFF","white keeps dark labels");
        PickTone(new Point(8,square.ActualHeight+5));
        Check(ColorCode(Btn("NewChat").Foreground)=="FFFFFF"&&editingAppearance.Accent=="000000","black keeps light labels");
        ThemeField.Text="#123xy6";
        Check(!Btn("SaveAppearance").IsEnabled&&L("ThemeError").IsVisible,"invalid colour blocked");
        ThemeField.Text="#AF4264";Press("WallpaperTab");
        W<Slider>("BackgroundFade").Value=35;Press("ThemeTab");
        Check(editingAppearance.Fade==35&&ThemeField.Text=="#AF4264"&&Btn("SaveAppearance").IsEnabled,"changes survive tab switches");
        Press("SaveAppearance");await Wait(()=>!savingAppearance,"save custom colour");
        string warning;
        var restored=SidebarAppearance.Load(out warning);
        Check(restored.Accent=="AF4264"&&restored.Fade==35&&warning=="","persist both settings");
        busy=true;UpdateUI();
        Check(ColorCode(Btn("Send").Background)=="C05340","stop colour protected");
        busy=false;UpdateUI();L("Folder").Text="示例项目";
        Check(ColorCode(Btn("Send").Background)==restored.Accent&&W<Image>("Brand").Source==logo&&W<Image>("Hero").Source==hero,"normal button restored and logo untouched");
        await Snapshot("ThemeChat");
        chat.Children.Clear();Show("Welcome",true);Show("ChatScroll",false);
        EditAppearance(true);ThemeField.Text="#385AB2";Press("SaveAppearance");await Wait(()=>!savingAppearance,"blue");
        await Snapshot("ThemeHome");
        win.Width=846;win.Height=590;EditAppearance(true);
        await Snapshot("ThemeCompact");
        Check(W<ScrollViewer>("AppearanceScroll").ScrollableHeight<1&&Btn("SaveAppearance").IsVisible,"compact picker fits");
        Press("DefaultAppearance");Press("WallpaperTab");Press("DefaultAppearance");
        Press("SaveAppearance");await Wait(()=>!savingAppearance,"reset both");
        win.Width=1170;win.Height=790;
        var test=new ThemePalette();var random=new Random(248);
        for(int i=0;i<1024;i++){
            var hex=random.Next(0x1000000).ToString("X6");
            test.Apply(hex);
            double h=0,s,v;ThemePalette.ToHsv(test.Accent.Color,ref h,out s,out v);
            if(ThemePalette.Hex(ThemePalette.Hsv(h,s,v))!=hex)throw new Exception("HSV round trip "+hex);
            double a=ThemePalette.Luma(test.Accent.Color)+.05,b=ThemePalette.Luma(test.OnAccent.Color)+.05;
            if(Math.Max(a/b,b/a)<4.5||ThemePalette.Luma(test.Text.Color)>.15)throw new Exception("contrast "+hex);
        }
        Check(appearance.Accent==ThemePalette.Default&&appearance.Fade==18,"1024 RGB round trips and button contrast checks, defaults restored");
    }
}
}
