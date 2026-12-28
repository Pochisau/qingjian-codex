using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace QingJian {
sealed class SidebarAppearance {
    public const int MaxBlur=28;
    public int Fade=18,Blur=7,Position=50;
    public string Name="",ImageId="";
    public int HomeFade=16,HomeBlur=0,HomePosition=50,LogoSize=100;
    public string HomeName="",HomeImageId="",LogoName="",LogoImageId="";
    public string Accent=ThemePalette.Default;
    public BitmapSource Photo,HomePhoto,LogoPhoto;
    public SidebarAppearance Copy(){return (SidebarAppearance)MemberwiseClone();}
    static string Preferences {get{return Path.Combine(Paths.Data,"sidebar.json");}}
    static string Cache(string prefix,string id){return Path.Combine(Paths.Data,prefix+"-"+id+".png");}
    static string Cache(string id){return Cache("sidebar",id);}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool MoveFileEx(string from,string to,int flags);
    static int ReadNumber(string text,int fallback,int max){
        int value;
        return int.TryParse(text,out value)?Math.Min(max,Math.Max(0,value)):fallback;
    }
    public static SidebarAppearance Load(out string warning){
        var result=new SidebarAppearance();
        warning="";
        if(!File.Exists(Preferences))return result;
        try{
            var info=J.Parse(File.ReadAllText(Preferences));
            if(info==null)throw new InvalidDataException();
            result.Accent=ThemePalette.Normalize(info.S("accent"))??ThemePalette.Default;
            result.Fade=ReadNumber(info.S("transparency"),result.Fade,100);
            result.Blur=ReadNumber(info.S("blur"),result.Blur,MaxBlur);
            result.Position=ReadNumber(info.S("position"),result.Position,100);
            var id=info.S("imageId");
            if(id!=""){
                Guid token;
                if(!Guid.TryParseExact(id,"N",out token))throw new InvalidDataException();
                result.ImageId=token.ToString("N");
                result.Photo=ReadImage(Cache(result.ImageId));
                result.Name=info.S("name","自定义背景");
            }
            result.HomeFade=ReadNumber(info.S("homeTransparency"),result.HomeFade,100);
            result.HomeBlur=ReadNumber(info.S("homeBlur"),result.HomeBlur,MaxBlur);
            result.HomePosition=ReadNumber(info.S("homePosition"),result.HomePosition,100);
            var homeId=info.S("homeImageId");
            if(homeId!=""){
                Guid token;
                if(!Guid.TryParseExact(homeId,"N",out token))throw new InvalidDataException();
                result.HomeImageId=token.ToString("N");
                result.HomePhoto=ReadImage(Cache("home",result.HomeImageId));
                result.HomeName=info.S("homeName","自定义主页背景");
            }
            result.LogoSize=ReadNumber(info.S("logoSize"),result.LogoSize,160);
            if(result.LogoSize<60)result.LogoSize=60;
            var logoId=info.S("logoImageId");
            if(logoId!=""){
                Guid token;
                if(!Guid.TryParseExact(logoId,"N",out token))throw new InvalidDataException();
                result.LogoImageId=token.ToString("N");
                result.LogoPhoto=ReadImage(Cache("logo",result.LogoImageId));
                result.LogoName=info.S("logoName","自定义标志");
            }
        }catch{
            warning="未能读取上次的侧栏外观，已使用内置背景。可重新选择图片。";
        }
        return result;
    }
    // Save every new image before publishing its IDs. A failed write leaves the old pair intact.
    public void Save(SidebarAppearance previous){
        Directory.CreateDirectory(Paths.Data);
        string next=Photo==null?"":ImageId,homeNext=HomePhoto==null?"":HomeImageId,logoNext=LogoPhoto==null?"":LogoImageId;
        bool create=Photo!=null&&(next==""||!File.Exists(Cache(next)));
        bool createHome=HomePhoto!=null&&(homeNext==""||!File.Exists(Cache("home",homeNext)));
        bool createLogo=LogoPhoto!=null&&(logoNext==""||!File.Exists(Cache("logo",logoNext)));
        if(create)next=Guid.NewGuid().ToString("N");
        if(createHome)homeNext=Guid.NewGuid().ToString("N");
        if(createLogo)logoNext=Guid.NewGuid().ToString("N");
        string temp=Preferences+"."+Guid.NewGuid().ToString("N")+".tmp";
        var created=new List<string>();
        try{
            if(create){
                using(var output=File.Open(Cache(next),FileMode.CreateNew,FileAccess.Write)){
                    Art.Png(Photo,output);
                }
                created.Add(Cache(next));
            }
            if(createHome){
                using(var output=File.Open(Cache("home",homeNext),FileMode.CreateNew,FileAccess.Write))Art.Png(HomePhoto,output);
                created.Add(Cache("home",homeNext));
            }
            if(createLogo){
                using(var output=File.Open(Cache("logo",logoNext),FileMode.CreateNew,FileAccess.Write))Art.Png(LogoPhoto,output);
                created.Add(Cache("logo",logoNext));
            }
            File.WriteAllText(temp,J.Json(new{accent=Accent,transparency=Fade,blur=Blur,position=Position,imageId=next,name=Name,
                homeTransparency=HomeFade,homeBlur=HomeBlur,homePosition=HomePosition,homeImageId=homeNext,homeName=HomeName,
                logoSize=LogoSize,logoImageId=logoNext,logoName=LogoName}),new UTF8Encoding(false));
            // Same-directory rename, without merging ACLs from the previous file.
            const int ReplaceExisting=1,WriteThrough=8;
            if(!MoveFileEx(temp,Preferences,ReplaceExisting|WriteThrough))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }catch{
            foreach(string file in created)try{File.Delete(file);}catch{}
            throw;
        }finally{try{File.Delete(temp);}catch{}}
        ImageId=next;
        HomeImageId=homeNext;LogoImageId=logoNext;
        if(previous.ImageId!=""&&previous.ImageId!=next){
            try{File.Delete(Cache(previous.ImageId));}catch{}
        }
        if(previous.HomeImageId!=""&&previous.HomeImageId!=homeNext){try{File.Delete(Cache("home",previous.HomeImageId));}catch{}}
        if(previous.LogoImageId!=""&&previous.LogoImageId!=logoNext){try{File.Delete(Cache("logo",previous.LogoImageId));}catch{}}
    }
    public static BitmapSource ReadImage(string path){
        using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){
            if(input.Length>64L*1024*1024)throw new InvalidDataException("图片超过 64 MB，请选择较小的图片。");
            var header=BitmapFrame.Create(input,BitmapCreateOptions.DelayCreation|BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
            int width=header.PixelWidth,height=header.PixelHeight,orientation=1;
            if(width<1||height<1||(long)width*height>100000000||Math.Max(width,height)>65535)
                throw new InvalidDataException("图片尺寸过大，请缩小后重试。");
            if(header.Decoder is JpegBitmapDecoder){
                try{
                    var meta=header.Metadata as BitmapMetadata;
                    if(meta!=null)orientation=Convert.ToInt32(meta.GetQuery("/app1/ifd/{ushort=274}"));
                }catch(NotSupportedException){}catch(ArgumentException){}
            }
            // Decode at a bounded size, apply camera orientation and keep only pixels, not EXIF or a path.
            input.Position=0;
            var image=new BitmapImage();
            image.BeginInit();
            image.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
            image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=input;
            double scale=Math.Min(2560.0/Math.Max(width,height),Math.Sqrt(3200000.0/width/height));
            if(scale<1){
                if(width>=height)image.DecodePixelWidth=Math.Max(1,(int)(width*scale));
                else image.DecodePixelHeight=Math.Max(1,(int)(height*scale));
            }
            image.EndInit();
            BitmapSource source=image;
            var transform=Matrix.Identity;
            if(orientation==2||orientation==5||orientation==7)transform.Scale(-1,1);
            if(orientation==4)transform.Scale(1,-1);
            if(orientation==3)transform.Rotate(180);
            if(orientation==5||orientation==8)transform.Rotate(270);
            if(orientation==6||orientation==7)transform.Rotate(90);
            if(!transform.IsIdentity)source=new TransformedBitmap(source,new MatrixTransform(transform));
            var rgba=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);
            int w=rgba.PixelWidth,h=rgba.PixelHeight;
            byte[] pixels=new byte[checked(w*h*4)];
            rgba.CopyPixels(pixels,w*4,0);
            var copy=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);
            copy.Freeze();return copy;
        }
    }
}

partial class PanelApp {
    SidebarAppearance appearance,editingAppearance;
    string appearanceWarning;
    bool savingAppearance,syncingAppearance;
    BitmapSource hills;
    readonly ImageBrush railBrush=new ImageBrush{Stretch=Stretch.Fill,ViewportUnits=BrushMappingMode.Absolute,TileMode=TileMode.FlipXY};
    readonly ImageBrush homeBrush=new ImageBrush{Stretch=Stretch.Fill,ViewportUnits=BrushMappingMode.Absolute,TileMode=TileMode.FlipXY};
    readonly BlurEffect frost=new BlurEffect{KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Performance};
    readonly BlurEffect homeFrost=new BlurEffect{KernelType=KernelType.Gaussian,RenderingBias=RenderingBias.Performance};
    void HookAppearance(){
        hills=Art.Hills();
        W<Border>("FrostGrain").Background=Art.FrostTexture();
        var photo=W<Border>("RailPhoto");
        photo.Margin=new Thickness(-SidebarAppearance.MaxBlur);
        photo.Background=railBrush;
        W<Border>("HomePhoto").Background=homeBrush;
        W<Border>("HomePhoto").Margin=new Thickness(-SidebarAppearance.MaxBlur);
        W<Grid>("RailBody").SizeChanged+=delegate{CropWallpaper();};
        W<Grid>("MainPanel").SizeChanged+=delegate{CropHome();};
        appearance=SidebarAppearance.Load(out appearanceWarning);
        HookTheme();
        ShowWallpaper(appearance);
        ShowHomeWallpaper(appearance);
        ApplyLogo(appearance);
        Click("Appearance",EditAppearance);
        Click("CloseAppearance",CancelAppearance);Click("CancelAppearance",CancelAppearance);
        W<Border>("AppearanceShade").MouseLeftButtonDown+=(s,e)=>{e.Handled=true;CancelAppearance();};
        Click("DefaultAppearance",()=>{
            if(appearancePage==0)SetPicker(ThemePalette.Default);
            else if(appearancePage==1){var next=editingAppearance.Copy();next.Photo=null;next.ImageId="";next.Name="";next.Fade=18;next.Blur=7;next.Position=50;PreviewAppearance(next);}
            else if(appearancePage==2){var next=editingAppearance.Copy();next.HomePhoto=null;next.HomeImageId="";next.HomeName="";next.HomeFade=16;next.HomeBlur=0;next.HomePosition=50;PreviewAppearance(next);}
            else {var next=editingAppearance.Copy();next.LogoPhoto=null;next.LogoImageId="";next.LogoName="";next.LogoSize=100;PreviewAppearance(next);}
        });
        Click("PickWallpaper",PickWallpaper);
        Click("PickHomeWallpaper",PickHomeWallpaper);
        Click("PickLogo",PickLogo);
        Click("SaveAppearance",SaveAppearance);
        foreach(var name in new[]{"BackgroundFade","FrostRadius","CropPosition","HomeBackgroundFade","HomeFrostRadius","HomeCropPosition","LogoSize"}){
            W<Slider>(name).ValueChanged+=delegate{
                if(syncingAppearance||editingAppearance==null||savingAppearance)return;
                editingAppearance.Fade=(int)Math.Round(W<Slider>("BackgroundFade").Value);
                editingAppearance.Blur=(int)Math.Round(W<Slider>("FrostRadius").Value);
                editingAppearance.Position=(int)Math.Round(W<Slider>("CropPosition").Value);
                editingAppearance.HomeFade=(int)Math.Round(W<Slider>("HomeBackgroundFade").Value);
                editingAppearance.HomeBlur=(int)Math.Round(W<Slider>("HomeFrostRadius").Value);
                editingAppearance.HomePosition=(int)Math.Round(W<Slider>("HomeCropPosition").Value);
                editingAppearance.LogoSize=(int)Math.Round(W<Slider>("LogoSize").Value);
                ShowWallpaper(editingAppearance);
                ShowHomeWallpaper(editingAppearance);
                ApplyLogo(editingAppearance);
            };
        }
    }
    void ShowWallpaper(SidebarAppearance style){
        var photo=W<Border>("RailPhoto");
        var source=style.Photo??hills;
        if(railBrush.ImageSource!=source){
            railBrush.ImageSource=source;
            W<Border>("WallpaperThumb").Background=new ImageBrush(source){Stretch=Stretch.UniformToFill};
        }
        photo.Opacity=1-style.Fade/100.0;
        frost.Radius=style.Blur;
        photo.Effect=style.Blur==0?null:frost;
        L("FadeReadout").Text=style.Fade+"%";
        L("BlurReadout").Text=style.Blur==0?"关闭":style.Blur+" px";
        L("CropReadout").Text=style.Position==50?"居中":style.Position+"%";
        L("WallpaperName").Text=style.Photo==null?"青山薄雾 · 内置":style.Name;
        L("WallpaperName").ToolTip=L("WallpaperName").Text;
        Show("CropControls",style.Photo!=null);
        CropWallpaper();
    }
    void ShowHomeWallpaper(SidebarAppearance style){
        var photo=W<Border>("HomePhoto");
        var source=style.HomePhoto;
        if(homeBrush.ImageSource!=source){
            homeBrush.ImageSource=source;
            W<Border>("HomeWallpaperThumb").Background=source==null?null:new ImageBrush(source){Stretch=Stretch.UniformToFill};
        }
        photo.Opacity=source==null?0:1-style.HomeFade/100.0;
        homeFrost.Radius=style.HomeBlur;
        photo.Effect=source==null||style.HomeBlur==0?null:homeFrost;
        L("HomeFadeReadout").Text=style.HomeFade+"%";
        L("HomeBlurReadout").Text=style.HomeBlur==0?"关闭":style.HomeBlur+" px";
        L("HomeCropReadout").Text=style.HomePosition==50?"居中":style.HomePosition+"%";
        L("HomeWallpaperName").Text=source==null?"无 · 使用干净底色":style.HomeName;
        L("HomeWallpaperName").ToolTip=L("HomeWallpaperName").Text;
        Show("HomeCropControls",source!=null);
        CropHome();
    }
    void CropWallpaper(){
        var rail=W<Grid>("RailBody");
        double w=rail.ActualWidth,h=rail.ActualHeight;
        if(w<=0||h<=0||railBrush.ImageSource==null)return;
        var current=editingAppearance??appearance;
        double ratio=w*railBrush.ImageSource.Height/(h*railBrush.ImageSource.Width);
        double dx=Math.Min(1,ratio),dy=Math.Min(1,1/ratio),p=current.Position/100.0;
        railBrush.Viewbox=new Rect((1-dx)*p,(1-dy)*p,dx,dy);
        // Reflect the edges into the blur margin, keeping the same framing at every radius.
        railBrush.Viewport=new Rect(SidebarAppearance.MaxBlur,SidebarAppearance.MaxBlur,w,h);
        L("CropTitle").Text=ratio<=1?"左右取景":"上下取景";
    }
    void CropHome(){
        var main=W<Grid>("MainPanel");double w=main.ActualWidth,h=main.ActualHeight;
        if(w<=0||h<=0||homeBrush.ImageSource==null)return;
        var current=editingAppearance??appearance;double ratio=w*homeBrush.ImageSource.Height/(h*homeBrush.ImageSource.Width);
        double dx=Math.Min(1,ratio),dy=Math.Min(1,1/ratio),p=current.HomePosition/100.0;
        homeBrush.Viewbox=new Rect((1-dx)*p,(1-dy)*p,dx,dy);
        homeBrush.Viewport=new Rect(SidebarAppearance.MaxBlur,SidebarAppearance.MaxBlur,w,h);
        L("HomeCropTitle").Text=ratio<=1?"左右取景":"上下取景";
    }
    void ApplyLogo(SidebarAppearance style){
        var source=style.LogoPhoto??builtInHero;
        W<Image>("Hero").Source=source;W<Image>("Brand").Source=style.LogoPhoto??builtInBrand;
        W<Image>("Hero").Width=304*style.LogoSize/100.0;W<Image>("Hero").Height=148*style.LogoSize/100.0;
        W<Image>("Brand").Stretch=Stretch.Uniform;W<Image>("Hero").Stretch=Stretch.Uniform;
        avatar=style.LogoPhoto??builtInAvatar;win.Icon=style.LogoPhoto??builtInIcon;
        W<Border>("LogoThumb").Background=new ImageBrush(style.LogoPhoto??builtInIcon){Stretch=Stretch.Uniform};
        L("LogoName").Text=style.LogoPhoto==null?"水墨竹筏 · 内置":style.LogoName;
        L("LogoName").ToolTip=L("LogoName").Text;
        L("LogoSizeReadout").Text=style.LogoSize+"%";
        foreach(var image in logoImages)image.Source=avatar;
    }
    void AppearanceStatus(string message){
        L("AppearanceStatus").Text=message;
        Show("AppearanceStatus",!string.IsNullOrEmpty(message));
    }
    void EditAppearance(){EditAppearance(false);}
    void EditAppearance(bool colors){
        if(editingAppearance!=null)return;
        if(folded)ToggleRail();
        Show("AppearanceLayer",true);AnimateIn(W<Grid>("AppearanceLayer"));
        W<Border>("Rail").IsHitTestVisible=false;
        W<Grid>("MainPanel").IsHitTestVisible=false;
        PreviewAppearance(appearance.Copy());
        AppearanceStatus(appearanceWarning);
        SelectAppearancePage(colors);
    }
    void PreviewAppearance(SidebarAppearance style){
        editingAppearance=style;
        syncingAppearance=true;
        W<Slider>("BackgroundFade").Value=style.Fade;
        W<Slider>("FrostRadius").Value=style.Blur;
        W<Slider>("CropPosition").Value=style.Position;
        W<Slider>("HomeBackgroundFade").Value=style.HomeFade;
        W<Slider>("HomeFrostRadius").Value=style.HomeBlur;
        W<Slider>("HomeCropPosition").Value=style.HomePosition;
        W<Slider>("LogoSize").Value=style.LogoSize;
        syncingAppearance=false;
        Btn("PickWallpaper").IsEnabled=Btn("SaveAppearance").IsEnabled=true;
        SetPicker(style.Accent);
        AppearanceStatus("");
        ShowWallpaper(style);
        ShowHomeWallpaper(style);
        ApplyLogo(style);
    }
    void CancelAppearance(){
        if(savingAppearance||editingAppearance==null)return;
        editingAppearance=null;
        theme.Apply(appearance.Accent);
        ShowWallpaper(appearance);
        ShowHomeWallpaper(appearance);
        ApplyLogo(appearance);
        Show("AppearanceLayer",false);
        W<Border>("Rail").IsHitTestVisible=true;
        W<Grid>("MainPanel").IsHitTestVisible=true;
        Btn("Appearance").Focus();
    }
    void PickWallpaper(){
        var dialog=new Microsoft.Win32.OpenFileDialog{
            Multiselect=false,Title="选择侧栏背景图",
            Filter="图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp|所有文件|*.*"
        };
        if(dialog.ShowDialog(win)==true)DropWallpaper(dialog.FileNames);
    }
    void PickHomeWallpaper(){
        var dialog=new Microsoft.Win32.OpenFileDialog{Multiselect=false,Title="选择主页背景图",Filter="图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp|所有文件|*.*"};
        if(dialog.ShowDialog(win)==true)DropHomeWallpaper(dialog.FileNames);
    }
    void PickLogo(){
        var dialog=new Microsoft.Win32.OpenFileDialog{Multiselect=false,Title="选择标志图片",Filter="图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp|所有文件|*.*"};
        if(dialog.ShowDialog(win)==true)DropLogo(dialog.FileNames);
    }
    async void DropWallpaper(string[] files){
        var draft=editingAppearance;
        if(draft==null||savingAppearance||!Btn("PickWallpaper").IsEnabled)return;
        SelectAppearancePage(false);
        if(files==null||files.Length!=1){
            AppearanceStatus("请一次选择一张背景图。");return;
        }
        Btn("PickWallpaper").IsEnabled=Btn("SaveAppearance").IsEnabled=false;
        AppearanceStatus("正在读取图片…");
        try{
            var photo=await Task.Run(()=>SidebarAppearance.ReadImage(files[0]));
            if(closing||editingAppearance!=draft)return;
            draft.Photo=photo;draft.Name=Path.GetFileName(files[0]);draft.ImageId="";draft.Position=50;
            if(draft.Fade==100)draft.Fade=new SidebarAppearance().Fade;
            PreviewAppearance(draft);
        }catch(Exception ex){
            if(editingAppearance==draft)AppearanceStatus(ex is InvalidDataException?ex.Message:"无法读取图片，请尝试 PNG 或 JPG 文件。");
        }finally{
            if(editingAppearance==draft){
                Btn("PickWallpaper").IsEnabled=true;
                ThemeValidation(ThemePalette.Normalize(ThemeField.Text)!=null);
            }
        }
    }
    async void DropHomeWallpaper(string[] files){
        var draft=editingAppearance;
        if(draft==null||savingAppearance||!Btn("PickHomeWallpaper").IsEnabled)return;
        SelectAppearancePage(2);
        if(files==null||files.Length!=1){AppearanceStatus("请一次选择一张主页背景图。");return;}
        Btn("PickHomeWallpaper").IsEnabled=Btn("SaveAppearance").IsEnabled=false;AppearanceStatus("正在读取图片…");
        try{
            var photo=await Task.Run(()=>SidebarAppearance.ReadImage(files[0]));
            if(closing||editingAppearance!=draft)return;
            draft.HomePhoto=photo;draft.HomeName=Path.GetFileName(files[0]);draft.HomeImageId="";draft.HomePosition=50;
            if(draft.HomeFade==100)draft.HomeFade=new SidebarAppearance().HomeFade;
            PreviewAppearance(draft);
        }catch(Exception ex){if(editingAppearance==draft)AppearanceStatus(ex is InvalidDataException?ex.Message:"无法读取主页背景图片，请尝试 PNG 或 JPG 文件。");}
        finally{if(editingAppearance==draft){Btn("PickHomeWallpaper").IsEnabled=true;ThemeValidation(ThemePalette.Normalize(ThemeField.Text)!=null);}}
    }
    async void DropLogo(string[] files){
        var draft=editingAppearance;
        if(draft==null||savingAppearance||!Btn("PickLogo").IsEnabled)return;
        SelectAppearancePage(3);
        if(files==null||files.Length!=1){AppearanceStatus("请一次选择一张标志图片。");return;}
        Btn("PickLogo").IsEnabled=Btn("SaveAppearance").IsEnabled=false;AppearanceStatus("正在读取标志图片…");
        try{
            var photo=await Task.Run(()=>SidebarAppearance.ReadImage(files[0]));
            if(closing||editingAppearance!=draft)return;
            draft.LogoPhoto=photo;draft.LogoName=Path.GetFileName(files[0]);draft.LogoImageId="";
            PreviewAppearance(draft);
        }catch(Exception ex){if(editingAppearance==draft)AppearanceStatus(ex is InvalidDataException?ex.Message:"无法读取标志图片，请尝试 PNG 或 JPG 文件。");}
        finally{if(editingAppearance==draft){Btn("PickLogo").IsEnabled=true;ThemeValidation(ThemePalette.Normalize(ThemeField.Text)!=null);}}
    }
    async void SaveAppearance(){
        if(editingAppearance==null||savingAppearance||!Btn("SaveAppearance").IsEnabled)return;
        savingAppearance=true;
        W<Grid>("AppearanceCard").IsEnabled=false;
        try{
            var draft=editingAppearance;
            await Task.Run(()=>draft.Save(appearance));
            appearance=draft;appearanceWarning="";
        }catch{
            AppearanceStatus("保存失败，请检查本机存储空间和写入权限。");return;
        }finally{
            W<Grid>("AppearanceCard").IsEnabled=true;
            savingAppearance=false;
        }
        CancelAppearance();
    }
}
}
