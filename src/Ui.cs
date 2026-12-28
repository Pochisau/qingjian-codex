using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
using System.Diagnostics;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace QingJian {
partial class PanelApp {
    [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int command);
    [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
    static void ActivateFirst(){
        var current=Process.GetCurrentProcess();
        foreach(var p in Process.GetProcessesByName(current.ProcessName)){
            if(p.Id==current.Id||p.SessionId!=current.SessionId)continue;
            if(p.MainWindowHandle==IntPtr.Zero)continue;
            if(IsIconic(p.MainWindowHandle))ShowWindow(p.MainWindowHandle,9);
            SetForegroundWindow(p.MainWindowHandle);break;
        }
    }
    bool folded,ime;
    List<string> attachments=new List<string>();
    readonly List<string> pasted=new List<string>();
    void HookInput(){
        win.PreviewGotKeyboardFocus+=(s,e)=>{
            if(editingAppearance!=null&&e.NewFocus is Visual&&
                !W<Grid>("AppearanceLayer").IsAncestorOf((DependencyObject)e.NewFocus))e.Handled=true;
        };
        Click("Fold",ToggleRail);Click("Unfold",ToggleRail);
        Click("Send",async()=>await SendDraft());
        Click("StopTask",Stop);
        input.TextChanged+=delegate{UpdateUI();};
        input.GotKeyboardFocus+=delegate{W<Border>("Composer").BorderBrush=theme.Focus;};
        input.LostKeyboardFocus+=delegate{W<Border>("Composer").BorderBrush=theme.Line;ime=false;};
        TextCompositionManager.AddPreviewTextInputStartHandler(input,(s,e)=>{ime=true;});
        TextCompositionManager.AddPreviewTextInputHandler(input,(s,e)=>{ime=false;});
        input.PreviewKeyDown+=async(s,e)=>{
            if(editingAppearance!=null){e.Handled=true;return;}
            if(e.Key==Key.ImeProcessed||ime)return;
            if(e.Key!=Key.Return)return;
            e.Handled=true;
            if(e.IsRepeat)return;
            bool send=Keyboard.Modifiers==(opts.CtrlEnter?ModifierKeys.Control:ModifierKeys.None);
            if(!opts.CtrlEnter&&Keyboard.Modifiers==ModifierKeys.Control)send=true;
            if(send){
                await SendDraft();
            }else if(!input.IsReadOnly){
                int n=input.SelectionStart;input.SelectedText=Environment.NewLine;input.CaretIndex=n+Environment.NewLine.Length;
            }
        };
        win.PreviewKeyDown+=(s,e)=>{
            if(editingAppearance!=null){
                if(e.Key==Key.Escape){e.Handled=true;CancelAppearance();}
                return;
            }
            if(e.Key==Key.Escape&&!ime){
                if(busy)Stop();else if(search.IsKeyboardFocusWithin){search.Clear();input.Focus();}else Show("NoticeBox",false);
                e.Handled=true;return;
            }
            if(Keyboard.Modifiers!=ModifierKeys.Control)return;
            if(e.Key==Key.K){if(folded)ToggleRail();search.Focus();search.SelectAll();e.Handled=true;}
            if(e.Key==Key.N){NewChat(cwd);e.Handled=true;}
            if(e.Key==Key.B){ToggleRail();e.Handled=true;}
            if(e.Key==Key.O){PickFiles();e.Handled=true;}
            if(e.Key==Key.V&&input.IsKeyboardFocusWithin&&(!sending||busy)){if(PasteFiles())e.Handled=true;}
        };
        win.PreviewDragOver+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){
            bool styling=editingAppearance!=null;
            Show("DragLayer",!styling);
            bool editorBusy=styling&&!Btn("PickWallpaper").IsEnabled&&!Btn("PickHomeWallpaper").IsEnabled&&!Btn("PickLogo").IsEnabled;
            e.Effects=(editorBusy||(!styling&&sending&&!busy))?DragDropEffects.None:DragDropEffects.Copy;e.Handled=true;
        }};
        win.PreviewDragLeave+=(s,e)=>{Show("DragLayer",false);};
        win.PreviewDrop+=(s,e)=>{
            Show("DragLayer",false);
            if(editingAppearance!=null){
                e.Handled=true;
                if(e.Data.GetDataPresent(DataFormats.FileDrop)){
                    var files=(string[])e.Data.GetData(DataFormats.FileDrop);
                    if(appearancePage==1)DropWallpaper(files);else if(appearancePage==2)DropHomeWallpaper(files);else if(appearancePage==3)DropLogo(files);else AppearanceStatus("请切换到背景或标志页再拖入图片。");
                }
                return;
            }
            if((!sending||busy)&&e.Data.GetDataPresent(DataFormats.FileDrop)){e.Handled=true;foreach(var path in (string[])e.Data.GetData(DataFormats.FileDrop))AddPath(path);input.Focus();}
        };
        Click("Attach",PickFiles);Click("Workspace",WorkspaceMenu);Click("PickModel",ModelMenu);Click("PickEffort",EffortMenu);
        Click("Permission",Permissions);Click("Settings",Settings);Click("More",More);Click("Explorer",()=>FolderOpen(cwd));
        Click("RoundCount",()=>ThresholdMenu("RoundCount"));Click("ReviewBridge",ReviewMemo);
        Click("StartProject",()=>Insert("请先阅读当前工作目录，概括项目用途、主要文件和运行方式，先不要改动文件。"));
        Click("StartIdea",()=>Insert("我有一个想法，想先和你讨论几种可行方案。我的想法是："));
        Click("StartFile",()=>{int count=attachments.Count;PickFiles();if(count<attachments.Count)Insert("请分析这些附件，列出重点和需要我留意的地方。");});
        Btn("Attach").ToolTip="添加附件  Ctrl+O\n图片直接发送，其他文件和文件夹引用本地路径。可粘贴截图或拖入文件。";
    }
    bool HasDraft(){return input.Text.Trim().Length>0||attachments.Count>0;}
    void ClearDraft(){input.Clear();attachments.Clear();Chips();inheritedRetry="";}
    void Insert(string s){input.AppendText((input.Text.Length==0?"":"\n")+s);input.Focus();input.CaretIndex=input.Text.Length;}
    void ToggleRail(){folded=!folded;Show("Rail",!folded);Show("Unfold",folded);if(!folded)AnimateIn(W<Border>("Rail"));Layout();}
    void PickFiles(){
        if(sending&&!busy)return;
        var dlg=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Title="添加图片或文件",Filter="所有文件|*.*"};
        if(Directory.Exists(cwd))dlg.InitialDirectory=cwd;
        if(dlg.ShowDialog(win)==true)foreach(var p in dlg.FileNames)AddPath(p);
        input.Focus();
    }
    static bool IsImage(string p){
        return new[]{".png",".jpg",".jpeg",".webp",".gif"}.Contains(Path.GetExtension(p).ToLowerInvariant())&& !Directory.Exists(p);
    }
    void AddPath(string p){
        if(!File.Exists(p)&&!Directory.Exists(p)){Notice("找不到附件。"+p);return;}
        if(attachments.Contains(p,StringComparer.OrdinalIgnoreCase))return;
        attachments.Add(p);Chips();
    }
    bool PasteFiles(){
        try{
            if(Clipboard.ContainsFileDropList()){
                foreach(string p in Clipboard.GetFileDropList())AddPath(p);
                return true;
            }
            if(Clipboard.ContainsImage()&&!Clipboard.ContainsText()){
                var bmp=Clipboard.GetImage();if(bmp==null)return false;
                string dir=Path.Combine(Paths.Data,"Paste");
                Directory.CreateDirectory(dir);
                string path=Path.Combine(dir,"粘贴-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".png");
                using(var f=File.Open(path,FileMode.CreateNew))Art.Png(new FormatConvertedBitmap(bmp,PixelFormats.Bgr32,null,0),f);
                pasted.Add(path);AddPath(path);return true;
            }
        }catch(Exception ex){Notice("读取剪贴板失败。"+ex.Message);}
        return false;
    }
    void CleanupPaste(){
        foreach(var p in pasted)try{File.Delete(p);}catch{}
    }
    static BitmapSource Thumbnail(string path,int pixels){
        try{
            using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                var im=new BitmapImage();im.BeginInit();im.CacheOption=BitmapCacheOption.OnLoad;im.StreamSource=fs;im.DecodePixelWidth=pixels;im.EndInit();im.Freeze();return im;
            }
        }catch{return null;}
    }
    void Chips(){
        var panel=W<WrapPanel>("Chips");panel.Children.Clear();
        foreach(var path in attachments){
            string p=path;var b=new Border{Background=theme.Wash,Padding=new Thickness(7,4,4,4),CornerRadius=new CornerRadius(7),Margin=new Thickness(2,2,4,3),ToolTip=p+"\n"+(IsImage(p)?"作为图片发送":"引用本地路径，Codex 按权限读取")};
            var row=new StackPanel{Orientation=Orientation.Horizontal};b.Child=row;
            var bmp=IsImage(p)?Thumbnail(p,92):null;
            if(bmp!=null)row.Children.Add(new Image{Source=bmp,Width=32,Height=32,Stretch=Stretch.UniformToFill});
            else row.Children.Add(new TextBlock{FontFamily=Icons,FontSize=16,Text=Directory.Exists(p)?"\uE8B7":"\uE8A5",Foreground=theme.Text,VerticalAlignment=VerticalAlignment.Center});
            row.Children.Add(new TextBlock{Text=J.DirName(p),Margin=new Thickness(7,0,3,0),MaxWidth=151,TextTrimming=TextTrimming.CharacterEllipsis,FontSize=12.5,VerticalAlignment=VerticalAlignment.Center});
            var remove=new Button{Style=(Style)win.FindResource("Icon"),Width=23,Height=24,FontSize=11,Content="\uE711",ToolTip="移除附件"};
            remove.Click+=delegate{if(!sending||busy){attachments.Remove(p);Chips();input.Focus();}};
            row.Children.Add(remove);panel.Children.Add(b);
        }
        Show("AttachmentScroll",attachments.Count>0);UpdateUI();
    }
    Button SmallBtn(string text){return new Button{Style=(Style)win.FindResource("Small"),Content=text};}
    ContextMenu Menu(string target,bool top=false){
        return new ContextMenu{PlacementTarget=Btn(target),Placement=top?PlacementMode.Top:PlacementMode.Bottom,MinWidth=190,MaxWidth=520,FontFamily=Chinese,FontSize=13,Background=C("FFFFFF"),Foreground=C("243D39"),BorderBrush=theme.Line,Padding=new Thickness(5)};
    }
    MenuItem Choice(ItemsControl m,string label,Action action,bool marked=false,string hint=null,bool enabled=true){
        var it=new MenuItem{Header=new TextBlock{Text=label,FontFamily=Chinese,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=424},Padding=new Thickness(9,7,13,7),IsEnabled=enabled};
        if(marked){it.Icon=new TextBlock{Text="\uE73E",FontFamily=Icons,FontSize=12,Foreground=theme.Text};it.Foreground=theme.Text;}
        if(!string.IsNullOrEmpty(hint))it.ToolTip=hint;
        if(action!=null)it.Click+=(s,e)=>{action();e.Handled=true;};
        m.Items.Add(it);return it;
    }
    void Sep(ItemsControl m){m.Items.Add(new Separator{Margin=new Thickness(4)});}
    void WorkspaceMenu(){
        var m=Menu("Workspace");
        Choice(m,"选择文件夹…",()=>{string p=PickFolder();if(p!=null)NewChat(p);});
        Choice(m,"输入目录路径…",()=>{
            string path=Edit("切换工作目录","输入要打开的文件夹完整路径，切换后会新建对话。",cwd,false,"切换");
            if(!string.IsNullOrWhiteSpace(path))NewChat(Environment.ExpandEnvironmentVariables(path.Trim().Trim('"')));
        });
        Sep(m);
        foreach(string path in opts.Recent){
            string p=path;Choice(m,p,()=>NewChat(p),J.Same(cwd,p),p);
        }
        m.IsOpen=true;
    }
    void FolderOpen(string path){
        try{if(!Directory.Exists(path))throw new Exception("文件夹不存在。");Process.Start(new ProcessStartInfo("explorer.exe","\""+path+"\""){UseShellExecute=true});}
        catch(Exception e){Notice("无法打开目录。"+e.Message);}
    }
    string ModelLabel(string s){
        if(s.StartsWith("gpt-",StringComparison.OrdinalIgnoreCase))return "GPT-"+s.Substring(4).Replace("-astra"," Astra").Replace("-sol"," Sol");
        return s;
    }
    static string EffortLabel(string s){
        switch(s){case "none":return "无";case "minimal":return "极低";case "low":return "低";case "medium":return "中";case "high":return "高";case "xhigh":return "超高";case "max":return "最高";case "ultra":return "极致";case "persistent":return "持久";case "":return "默认";default:return s;}
    }
    IEnumerable<string> Efforts(){
        var active=models.FirstOrDefault(x=>x.S("model")==model);
        var list=active.Rows("supportedReasoningEfforts").Select(r=>r.S("reasoningEffort")).Where(s=>s!="").Distinct().ToList();
        if(list.Count==0)list.AddRange(new[]{"low","medium","high","xhigh"});
        if(savedModel==model&&savedEffort!=""&&!list.Contains(savedEffort))list.Add(savedEffort);
        return list;
    }
    void ModelMenu(){
        var m=Menu("PickModel",true);
        foreach(string n in new[]{savedModel,model}.Concat(models.Select(x=>x.S("model"))).Distinct().Where(v=>v!="")){
            string value=n;
            Choice(m,ModelLabel(n)+(n==savedModel?"    ·    厂商配置":""),()=>SetModel(value),model==value,n);
        }
        Sep(m);
        Choice(m,"输入其他模型名…",()=>{
            var value=Edit("选择模型","输入厂商支持的模型 ID，仅在当前窗口中使用。",model,false,"应用");
            if(!string.IsNullOrWhiteSpace(value))SetModel(value.Trim());
        });
        m.IsOpen=true;
    }
    void SetModel(string n){
        model=n;
        var current=models.FirstOrDefault(x=>x.S("model")==n);
        if(n==savedModel)effort=savedEffort;
        else effort=current.S("defaultReasoningEffort","medium");
        UpdateUI();
    }
    void EffortMenu(){
        var m=Menu("PickEffort",true);
        foreach(string v in Efforts()){string value=v;Choice(m,EffortLabel(v)+"   ·   "+v,()=>{effort=value;UpdateUI();},effort==v);}
        m.IsOpen=true;
    }
    static string ModeLabel(string v){return v=="workspace-write"?"项目读写":v=="read-only"?"只读":"完全访问";}
    void Permissions(){
        var m=Menu("Permission",true);
        Choice(m,"只读",()=>SetMode("read-only"),mode=="read-only","额外写入需要确认");
        Choice(m,"项目读写",()=>SetMode("workspace-write"),mode=="workspace-write","允许处理当前项目，需要额外权限时确认");
        Choice(m,"完全访问…",()=>SetMode("danger-full-access"),mode=="danger-full-access","可操作项目外的文件，不再请求确认");
        m.IsOpen=true;
    }
    void SetMode(string v){
        if(v=="danger-full-access"&&MessageBox.Show(win,"完全访问允许 Codex 读写项目外的文件、运行命令和联网，且不会逐次确认。仅在你信任当前项目及厂商时使用。确定为这条对话开启吗？","开启完全访问",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        mode=v;UpdateUI();
    }
    void AddThresholds(ItemsControl menu){
        Choice(menu,manualBridge?"取消本次交接":"立即交接",async()=>await ManualBridge(),false,"现在整理摘录，下一条消息自动进入新对话",ready&&threadId!=""&&rounds>0&&!busy&&!sending&&!loading&&!building&&!recounting&&!AutoDue);
        Sep(menu);
        Choice(menu,"轮数或估算调用次数，先到即交接",null,false,null,false);
        foreach(int threshold in new[]{78,79,80,0}){
            int n=threshold;
            Choice(menu,n==0?"关闭自动交接":n+" 轮或约 "+n+" 次调用",()=>SetThreshold(n),opts.Threshold==n,null,!busy&&!sending&&!loading&&!recounting);
        }
    }
    void ThresholdMenu(string target){
        var m=Menu(target,true);AddThresholds(m);m.IsOpen=true;
    }
    void Settings(){
        var m=Menu("Settings",true);
        Choice(m,"主题颜色…",()=>EditAppearance(true),false,"选择预设颜色或自定义色号");
        Choice(m,"侧栏背景…",()=>EditAppearance(false),false,"更换背景图片，调整透明度和磨砂强度");
        Choice(m,"主页背景…",()=>{EditAppearance(false);SelectAppearancePage(2);},false,"设置欢迎页背景图片和可读性遮罩");
        Choice(m,"标志 / Logo…",()=>{EditAppearance(false);SelectAppearancePage(3);},false,"替换欢迎页、头像和窗口标志");
        Sep(m);
        var group=Choice(m,"自动交接 · "+(opts.Threshold==0?"关闭":opts.Threshold+" 轮"),null);
        AddThresholds(group);
        Choice(m,"用 Ctrl + Enter 发送",()=>{opts.CtrlEnter=!opts.CtrlEnter;opts.Save();UpdateUI();},opts.CtrlEnter);
        Choice(m,"启用界面动画",()=>{opts.Animations=!opts.Animations;animations=opts.Animations&&SystemParameters.ClientAreaAnimation;opts.Save();UpdateUI();},animations);
        Sep(m);
        Choice(m,"重新连接厂商配置",async()=>await Connect(),false,"在 Vendor 工具里修改后，点此重新读取",!busy&&!sending);
        Choice(m,"打开 Vendor 工具目录",()=>FolderOpen(Paths.Tool));
        Choice(m,"连接信息与快捷键",About);
        m.IsOpen=true;
    }
    void More(){
        var m=Menu("More");
        Choice(m,"新建对话",()=>NewChat(cwd),false,null,!busy&&!sending);
        Choice(m,"重命名对话…",()=>{string name=Edit("重命名对话","输入新标题",title,false,"保存");if(!string.IsNullOrWhiteSpace(name))NameThread(threadId,J.One(name,100));},false,null,ready&&threadId!=""&&!sending);
        Choice(m,"复制工作目录",()=>Copy(cwd));Choice(m,"复制会话编号",()=>Copy(threadId),false,null,threadId!="");
        Choice(m,"刷新当前对话",async()=>{var t=threads.FirstOrDefault(x=>x.S("id")==threadId);if(t!=null)await Open(t);},false,null,ready&&threadId!=""&&!busy&&!sending);
        var group=Choice(m,"对话交接",null);AddThresholds(group);
        Sep(m);Choice(m,"设置与连接",Settings);m.IsOpen=true;
    }
    void About(){
        MessageBox.Show(win,"青笺 · Codex  1.3\n\n厂商配置    "+Paths.Vendor+"\n模型    "+model+"     "+EffortLabel(effort)+"\n工作目录    "+cwd+"\n\nCtrl + N    新建对话\nCtrl + K    搜索对话\nCtrl + B    展开或收起侧栏\nCtrl + O    选择附件\nCtrl + V    粘贴文字、文件或截图\nEsc           停止任务\n\n任务运行期间仍可输入并发送追问。青笺会优先把追问并入当前任务，若当前任务不支持则在结束后按顺序发送。\n\n点击底部轮数可调整交接。轮数或本地估算的调用次数先到设定值，在任务结束后整理摘录，随下一条消息进入新对话。厂商计数可能不同，单次长任务仍可能触顶。\n\n修改 API 时请使用原来的 Vendor 工具，保存后回到这里重新连接。","连接信息与快捷键",MessageBoxButton.OK,MessageBoxImage.Information);
    }
    void Copy(string text){try{Clipboard.SetText(text);}catch{Notice("剪贴板正忙，请稍后重试。");}}
}
}

