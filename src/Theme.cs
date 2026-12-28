using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace QingJian {
// Shared, live brushes keep existing chat content, menus and newly rendered nodes consistent.
sealed class ThemePalette {
    public const string Default="087B6B";
    public readonly SolidColorBrush Accent=new SolidColorBrush(), OnAccent=new SolidColorBrush(),
        Edge=new SolidColorBrush(), Text=new SolidColorBrush(), Deep=new SolidColorBrush(),
        Tint=new SolidColorBrush(), Wash=new SolidColorBrush(), Line=new SolidColorBrush(),
        Hover=new SolidColorBrush(), Press=new SolidColorBrush(), Focus=new SolidColorBrush(),
        Selected=new SolidColorBrush(), Selection=new SolidColorBrush();
    // WPF freezes plain resource brushes. A one-way binding keeps the resource
    // live without allowing a template to freeze the shared source.
    static SolidColorBrush Live(SolidColorBrush source){
        var brush=new SolidColorBrush();
        BindingOperations.SetBinding(brush,SolidColorBrush.ColorProperty,new Binding("Color"){Source=source,Mode=BindingMode.OneWay});
        return brush;
    }
    public void Attach(Window window){
        var r=window.Resources;
        r["ThemeAccent"]=Live(Accent);r["ThemeOnAccent"]=Live(OnAccent);r["ThemeEdge"]=Live(Edge);
        r["ThemeText"]=Live(Text);r["ThemeDeep"]=Live(Deep);r["ThemeWash"]=Live(Wash);
        r["ThemeTint"]=Live(Tint);r["ThemeLine"]=Live(Line);r["ThemeHover"]=Live(Hover);
        r["ThemePress"]=Live(Press);r["ThemeFocus"]=Live(Focus);r["ThemeSelection"]=Live(Selection);
    }
    public static string Normalize(string input){
        string v=(input??"").Trim();
        if(v.StartsWith("#"))v=v.Substring(1);
        uint n;
        if(v.Length!=6||!uint.TryParse(v,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out n))return null;
        return n.ToString("X6",CultureInfo.InvariantCulture);
    }
    public static string Hex(Color c){return c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2");}
    static double Linear(byte n){
        double f=n/255.0;
        return f<=.04045?f/12.92:Math.Pow((f+.055)/1.055,2.4);
    }
    public static double Luma(Color c){return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
    static Color Mix(Color a,Color b,double f){
        return Color.FromRgb((byte)Math.Round(a.R+(b.R-a.R)*f),(byte)Math.Round(a.G+(b.G-a.G)*f),(byte)Math.Round(a.B+(b.B-a.B)*f));
    }
    public void Apply(string hex){
        Color c=Art.ColorOf(hex).Color;
        if(Accent.Color==c)return;
        Accent.Color=c;
        double light=Luma(c);
        OnAccent.Color=light>.179?Colors.Black:Colors.White;
        // Keep the user's exact button fill. Derive darker accents for text on white.
        Color ink=c;
        for(int i=1;i<=50&&Luma(ink)>.148;i++)ink=Mix(c,Colors.Black,i/50.0);
        Text.Color=ink;
        Deep.Color=Mix(ink,Color.FromRgb(20,21,23),.41);
        var pigment=Mix(c,ink,.46);
        Tint.Color=Mix(Colors.White,pigment,.146);
        Wash.Color=Mix(Colors.White,pigment,.054);
        Line.Color=Mix(Colors.White,ink,.23);
        Focus.Color=Mix(Colors.White,ink,.70);
        Selection.Color=Mix(Colors.White,ink,.63);
        Selected.Color=Mix(Colors.White,pigment,.17);
        Edge.Color=light>.70?Mix(c,ink,.50):Colors.Transparent;
        Hover.Color=Color.FromArgb(19,ink.R,ink.G,ink.B);
        Press.Color=Color.FromArgb(36,ink.R,ink.G,ink.B);
    }
    public static Color Hsv(double hue,double sat,double value){
        double h=hue/60%6,c=value*sat,x=c*(1-Math.Abs(h%2-1)),m=value-c;
        double r=0,g=0,b=0;
        switch((int)h){
            case 0:r=c;g=x;break;case 1:r=x;g=c;break;case 2:g=c;b=x;break;
            case 3:g=x;b=c;break;case 4:r=x;b=c;break;default:r=c;b=x;break;
        }
        return Color.FromRgb((byte)Math.Round((r+m)*255),(byte)Math.Round((g+m)*255),(byte)Math.Round((b+m)*255));
    }
    public static void ToHsv(Color c,ref double hue,out double sat,out double value){
        double r=c.R/255.0,g=c.G/255.0,b=c.B/255.0;
        value=Math.Max(r,Math.Max(g,b));
        double delta=value-Math.Min(r,Math.Min(g,b));
        sat=value==0?0:delta/value;
        if(delta==0)return; // Grey should not send the hue slider back to red.
        double h=value==r?(g-b)/delta:value==g?2+(b-r)/delta:4+(r-g)/delta;
        hue=(h*60+360)%360;
    }
}

partial class PanelApp {
    readonly ThemePalette theme=new ThemePalette();
    bool themeTab,syncingTheme;
    int appearancePage;
    double hue,saturation,brightness;
    TextBox ThemeField {get{return W<TextBox>("ThemeHex");}}
    void HookTheme(){
        theme.Attach(win);
        theme.Apply(appearance.Accent);
        Click("ThemeTab",()=>SelectAppearancePage(0));
        Click("WallpaperTab",()=>SelectAppearancePage(1));
        Click("HomeTab",()=>SelectAppearancePage(2));
        Click("LogoTab",()=>SelectAppearancePage(3));
        var strip=W<System.Windows.Controls.Primitives.UniformGrid>("ThemePresets");
        var names=new[]{"竹青","松柏","湖蓝","靛青","藤紫","胭脂","赭石","松烟"};
        var shades=new[]{ThemePalette.Default,"46784E","107C9E","385AB2","7953AB","AE436A","B35427","373B40"};
        for(int i=0;i<shades.Length;i++){
            string hex=shades[i];
            var swatch=new Button{Tag=hex,Margin=new Thickness(2,0,2,0),Padding=new Thickness(3),ToolTip=names[i]+"  #"+hex,Height=36,BorderThickness=new Thickness(1.5)};
            swatch.Content=new Ellipse{Width=24,Height=24,Fill=C(hex)};
            System.Windows.Automation.AutomationProperties.SetName(swatch,names[i]+" #"+hex);
            swatch.Click+=delegate{SetPicker(hex);};
            strip.Children.Add(swatch);
        }
        var square=W<Grid>("ToneField");
        square.SizeChanged+=delegate{PlaceToneMarker();};
        square.MouseLeftButtonDown+=(s,e)=>{square.Focus();square.CaptureMouse();PickTone(e.GetPosition(square));e.Handled=true;};
        square.MouseMove+=(s,e)=>{if(square.IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed)PickTone(e.GetPosition(square));};
        square.MouseLeftButtonUp+=(s,e)=>{if(square.IsMouseCaptured){PickTone(e.GetPosition(square));square.ReleaseMouseCapture();e.Handled=true;}};
        square.KeyDown+=(s,e)=>{
            double step=(Keyboard.Modifiers&ModifierKeys.Shift)!=0?.1:.01;
            if(e.Key==Key.Left)saturation=Clamp(saturation-step);
            else if(e.Key==Key.Right)saturation=Clamp(saturation+step);
            else if(e.Key==Key.Up)brightness=Clamp(brightness+step);
            else if(e.Key==Key.Down)brightness=Clamp(brightness-step);
            else return;
            SetFromTone();e.Handled=true;
        };
        W<Slider>("HueSlider").ValueChanged+=(s,e)=>{
            if(syncingTheme||editingAppearance==null)return;
            hue=e.NewValue;SetFromTone();
        };
        ThemeField.TextChanged+=delegate{
            if(syncingTheme||editingAppearance==null)return;
            var hex=ThemePalette.Normalize(ThemeField.Text);
            if(hex==null){ThemeValidation(false);return;}
            SetPicker(hex,false);
        };
        ThemeField.GotKeyboardFocus+=delegate{ThemeField.SelectAll();};
        ThemeField.PreviewKeyDown+=(s,e)=>{
            if(e.Key!=Key.Enter)return;
            e.Handled=true;
            if(ThemePalette.Normalize(ThemeField.Text)!=null)SetPicker(editingAppearance.Accent);
        };
    }
    static double Clamp(double v){return Math.Max(0,Math.Min(1,v));}
    void PickTone(Point p){
        var field=W<Grid>("ToneField");
        saturation=Clamp(p.X/Math.Max(1,field.ActualWidth));
        brightness=1-Clamp(p.Y/Math.Max(1,field.ActualHeight));
        SetFromTone();
    }
    void SetFromTone(){SetPicker(ThemePalette.Hex(ThemePalette.Hsv(hue,saturation,brightness)),true,false);}
    void PlaceToneMarker(){
        var field=W<Grid>("ToneField");var marker=W<Grid>("ToneMarker");
        Canvas.SetLeft(marker,field.ActualWidth*saturation-7);
        Canvas.SetTop(marker,field.ActualHeight*(1-brightness)-7);
    }
    void ThemeValidation(bool valid){
        Show("ThemeError",!valid);
        W<Border>("HexFrame").BorderBrush=valid?theme.Line:C("BD4638");
        Btn("SaveAppearance").IsEnabled=valid&&Btn("PickWallpaper").IsEnabled;
    }
    void SetPicker(string hex,bool writeField=true,bool updateTone=true){
        editingAppearance.Accent=hex;
        theme.Apply(hex);
        syncingTheme=true;
        if(writeField)ThemeField.Text="#"+hex;
        if(updateTone){
            ThemePalette.ToHsv(theme.Accent.Color,ref hue,out saturation,out brightness);
            W<Slider>("HueSlider").Value=hue;
        }
        syncingTheme=false;
        var pureHue=new SolidColorBrush(ThemePalette.Hsv(hue,1,1));
        W<Border>("ToneBase").Background=W<Slider>("HueSlider").Background=pureHue;
        PlaceToneMarker();ThemeValidation(true);
        foreach(Button b in W<System.Windows.Controls.Primitives.UniformGrid>("ThemePresets").Children)
            b.BorderBrush=(string)b.Tag==hex?theme.Text:Brushes.Transparent;
    }
    void SelectAppearancePage(bool colors){SelectAppearancePage(colors?0:1);}
    void SelectAppearancePage(int page){
        appearancePage=page;themeTab=page==0;
        Show("ThemePage",page==0);Show("WallpaperPage",page==1);Show("HomePage",page==2);Show("LogoPage",page==3);
        foreach(string name in new[]{"ThemeTab","WallpaperTab","HomeTab","LogoTab"}){
            var button=Btn(name);bool active=(name==new[]{"ThemeTab","WallpaperTab","HomeTab","LogoTab"}[page]);
            button.Background=active?Brushes.White:Brushes.Transparent;button.Foreground=active?theme.Text:C("50605D");button.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
        }
        Btn("DefaultAppearance").ToolTip=page==0?"恢复默认竹青色，保留背景和标志设置":page==1?"恢复内置侧栏背景及参数，保留其他外观":page==2?"移除主页背景，恢复干净底色":"恢复内置水墨竹筏标志";
        if(page==0&&W<TextBlock>("ThemeError").Visibility==Visibility.Visible)SetPicker(editingAppearance.Accent);
        W<ScrollViewer>("AppearanceScroll").ScrollToTop();
        Btn(new[]{"ThemeTab","WallpaperTab","HomeTab","LogoTab"}[page]).Focus();
    }
}
}
