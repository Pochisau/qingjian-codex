using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Markup;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Reflection;
using Map=System.Collections.Generic.Dictionary<string,object>;
[assembly: AssemblyTitle("青笺 · Codex")]
[assembly: AssemblyProduct("青笺")]
[assembly: AssemblyVersion("1.3.0.0")]

namespace QingJian {
partial class PanelApp {
    Window win;
    System.Windows.Media.Imaging.BitmapSource avatar;
    System.Windows.Media.Imaging.BitmapSource builtInBrand,builtInHero,builtInAvatar,builtInIcon;
    readonly List<Image> logoImages=new List<Image>();
    Rpc rpc;
    Options opts=new Options();
    bool ready,busy,loading,sending,closing,stopping,connecting;
    string cwd,threadId="",turnId="",model="",effort="",mode="workspace-write",title="",cursor="",prevCursor="";
    string savedModel="",savedEffort="";
    int epoch,historyRequest;
    List<Map> threads=new List<Map>(),models=new List<Map>();
    HashSet<string> live=new HashSet<string>();
    static readonly FontFamily Icons=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
    static readonly FontFamily Chinese=new FontFamily("Segoe UI, Microsoft YaHei UI");
    public static SolidColorBrush C(string s){return Art.ColorOf(s);}
    T W<T>(string name) where T:class {return (T)win.FindName(name);}
    Button Btn(string name){return W<Button>(name);}
    TextBlock L(string name){return W<TextBlock>(name);}
    void Show(string name,bool visible){
        var element=W<UIElement>(name);if(element==null)return;
        element.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        if(visible&&(name=="Welcome"||name=="ChatScroll"))AnimateIn(element);
        if(name=="Welcome"){
            var home=win.FindName("HomeBackdrop") as UIElement;
            if(home!=null)home.Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        }
    }
    void AnimateIn(UIElement element){
        if(element==null)return;
        if(!animations){element.Opacity=1;element.RenderTransform=null;return;}
        var move=new TranslateTransform(0,5);element.RenderTransform=move;element.Opacity=0;
        var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
        element.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(200)){EasingFunction=ease});
        move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(5,0,TimeSpan.FromMilliseconds(200)){EasingFunction=ease});
    }
    void AnimateOut(UIElement element,Action completed){
        if(element==null||!animations){if(element!=null){element.Opacity=1;element.RenderTransform=null;}if(completed!=null)completed();return;}
        var ease=new CubicEase{EasingMode=EasingMode.EaseIn};
        var animation=new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(160)){EasingFunction=ease};
        animation.Completed+=(s,e)=>{element.Opacity=1;element.RenderTransform=null;if(completed!=null)completed();};
        element.BeginAnimation(UIElement.OpacityProperty,animation);
    }
    void Click(string name,Action action){Btn(name).Click+=(s,e)=>action();}
    StackPanel chat {get{return W<StackPanel>("Chat");}}
    TextBox input {get{return W<TextBox>("Input");}}
    TextBox search {get{return W<TextBox>("Search");}}
    ScrollViewer scroll {get{return W<ScrollViewer>("ChatScroll");}}
    string AppTitle {get{return "青笺 · Codex";}}
    DispatcherTimer clock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
    bool animations;
    public PanelApp(){
        opts.Load();cwd=opts.Cwd;animations=opts.Animations&&SystemParameters.ClientAreaAnimation;
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))win=(Window)XamlReader.Load(s);
        var area=SystemParameters.WorkArea;
        win.MinWidth=Math.Min(846,area.Width);win.MinHeight=Math.Min(590,area.Height);
        win.Width=Math.Min(area.Width-28,opts.Width);win.Height=Math.Min(area.Height-28,opts.Height);
        WindowChrome.SetWindowChrome(win,new WindowChrome{CaptionHeight=0,ResizeBorderThickness=new Thickness(6),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false});
        builtInAvatar=Art.Logo(32);builtInIcon=Art.Logo(64);builtInBrand=Art.Logo(128);builtInHero=Art.Hero();avatar=builtInAvatar;
        win.Icon=builtInIcon;W<Image>("Brand").Source=builtInBrand;W<Image>("Hero").Source=builtInHero;
        win.StateChanged+=delegate{
            bool full=win.WindowState==WindowState.Maximized;
            W<Grid>("Shell").Margin=new Thickness(full?7:0);
            Btn("MaxBtn").Content=full?"\uE923":"\uE922";
            Btn("MaxBtn").ToolTip=full?"还原":"最大化";
        };
        win.SizeChanged+=delegate{Layout();};
        win.Closing+=Closing;
        win.Closed+=delegate{closing=true;clock.Stop();if(rpc!=null)rpc.Dispose();CleanupPaste();};
        foreach(string part in new[]{"BrandBar","TitleBar"}) W<Grid>(part).MouseLeftButtonDown+=(s,e)=>{
            if(e.ClickCount==2)Maximize();
            else if(e.ButtonState==MouseButtonState.Pressed)try{win.DragMove();}catch(InvalidOperationException){}
        };
        Click("MaxBtn",Maximize); Click("MinBtn",()=>win.WindowState=WindowState.Minimized);Click("CloseBtn",()=>win.Close());
        Click("NoticeClose",()=>Show("NoticeBox",false));Click("Retry",async()=>await Connect());
        Click("NewChat",()=>NewChat(cwd));Click("ClearSearch",()=>search.Clear());
        Click("Refresh",async()=>{if(ready)await History(false);else await Connect();});
        Click("Earlier",async()=>await ReadPage(false));
        search.TextChanged+=delegate{Show("SearchHint",search.Text.Length==0);Show("ClearSearch",search.Text.Length>0);ListThreads();};
        Click("Bottom",()=>{follow=true;scroll.ScrollToEnd();});
        scroll.ScrollChanged+=(s,e)=>{
            if(e.ExtentHeightChange==0&&e.VerticalChange!=0)follow=scroll.ScrollableHeight-scroll.VerticalOffset<64;
            else if(e.ExtentHeightChange!=0&&follow&&e.ExtentHeightChange>0)scroll.ScrollToEnd();
            Show("Bottom",scroll.ScrollableHeight-scroll.VerticalOffset>145);
        };
        HookAppearance();HookInput();
        clock.Tick+=delegate{Tick();};
        win.Loaded+=async delegate{Layout();input.Focus();await Connect();};
        UpdateUI();
    }
    void Layout(){
        double width=W<Grid>("MainPanel").ActualWidth;
        double total=win.ActualWidth;
        W<ColumnDefinition>("RailColumn").Width=new GridLength(folded?0:(total<980?208:250));
        Show("ApiBadge",total>=980);
        Show("PermissionLabel",width>=700);Show("PrivacyHint",width>590);
        L("Model").MaxWidth=width<670?128:168;
        L("Folder").MaxWidth=Math.Max(105,Math.Min(220,width*.28));
        input.MaxHeight=Math.Min(196,Math.Max(78,win.ActualHeight*.21));
    }
    void Maximize(){win.WindowState=win.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;}
    void Closing(object sender,CancelEventArgs e){
        if(savingAppearance){e.Cancel=true;return;}
        if(!closing&&(busy||sending)&&MessageBox.Show(win,"当前任务仍在运行。关闭青笺会中断连接，确定要退出吗？","退出青笺",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes){e.Cancel=true;return;}
        if(!closing&&HasDraft()&&MessageBox.Show(win,"输入框里还有未发送的内容。要放弃草稿并退出吗？","退出青笺",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes){e.Cancel=true;return;}
        if(!closing&&busy&&turnId!=""&&ready)Stop();
        closing=true;
        if(win.WindowState==WindowState.Normal){opts.Width=win.ActualWidth;opts.Height=win.ActualHeight;}
        opts.Save();
    }
    void Notice(string msg,bool retry=false){
        if(closing)return;
        L("Notice").Text=J.Cut(J.Safe(msg),300);L("Notice").ToolTip=J.Safe(msg);
        Show("NoticeBox",true);Show("Retry",retry);
    }
    void Lamp(string state,string color){L("Connection").Text=state;W<System.Windows.Shapes.Ellipse>("Lamp").Fill=C(color);}
    void Down(string why){
        if(closing)return;
        ready=false;live.Clear();loading=false;
        Lamp("连接已断开","D76E55");
        if(busy)Finish("failed",why);
        sending=false;
        UpdateUI();Notice(why,true);
    }
    async Task Connect(){
        if(busy||sending||closing||connecting)return;
        connecting=true;epoch++;bridgeRev++;building=recounting=false;historyRequest++;ready=false;loading=false;
        Show("NoticeBox",false);Lamp("正在连接","DFA84C");UpdateUI();
        live.Clear();
        if(rpc!=null)rpc.Dispose();
        var now=rpc=new Rpc(win.Dispatcher);
        now.Incoming=(m,p,id)=>{if(now==rpc&&!closing)Incoming(m,p,id);};
        now.Down=why=>{if(now==rpc)Down(why);};
        try{
            await now.Connect(cwd);
            if(now!=rpc||closing)return;
            ready=true;Lamp("已连接 · 独立配置","10A280");
            savedModel=model=now.Model;savedEffort=effort=now.Effort;models.Clear();
            threads.Clear();cursor="";
            L("PrivacyHint").ToolTip=Paths.Vendor+"\n使用 Codex Vendor 的独立配置和历史记录";
            UpdateUI();
            await Task.WhenAll(History(false),LoadModels(now),Recount());
        }catch(Exception ex){
            if(rpc==now&&!closing){now.Dispose();Down(ex.Message);}
        }finally{connecting=false;}
    }
    async Task LoadModels(Rpc server){
        try{
            var reply=await server.Call("model/list",new{limit=100,modelProvider=server.Provider},30000);
            if(rpc!=server||closing)return;
            models=reply.Rows("data").Where(m=>m.S("model")!=""&&!m.B("hidden")).ToList();
            UpdateUI();
        }catch{if(rpc==server&&ready)Btn("PickModel").ToolTip="模型列表暂不可用，可以输入厂商模型名";}
    }
    async Task History(bool more){
        if(!ready)return;
        int rev=++historyRequest;
        try{
            var page=await rpc.Call("thread/list",new{sortKey="updated_at",cursor=more?cursor:null,limit=60,sourceKinds=new[]{"cli","vscode","appServer"}});
            if(rev!=historyRequest||closing)return;
            var rows=page.Rows("data").Where(x=>!String.IsNullOrEmpty(x.S("id"))&&x.S("parentThreadId")=="").ToList();
            if(more)threads.AddRange(rows.Where(t=>!threads.Any(v=>v.S("id")==t.S("id"))));
            else threads=rows;
            cursor=page.S("nextCursor");
            var here=threads.FirstOrDefault(x=>x.S("id")==threadId);
            if(here!=null&&here.S("name")!="")title=TitleOf(here);
            ListThreads();UpdateUI();
        }catch(Exception e){if(rev==historyRequest&&ready)Notice("刷新列表失败。"+e.Message);}
    }
    static string TitleOf(Map t){return J.One(t.S("name").Trim()!=""?t.S("name"):(t.S("preview").Trim()!=""?t.S("preview"):"新对话"),100);}
    void ListThreads(){
        var list=W<StackPanel>("History");list.Children.Clear();
        string query=search.Text.Trim();
        var data=threads.Where(t=>query==""||(TitleOf(t)+" "+t.S("cwd")+" "+t.S("preview")).IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0).ToList();
        string group="";L("HistoryHead").Text=query==""?"历史对话":"搜索结果  "+data.Count;
        foreach(var th in data){
            var t=th;var name=TitleOf(t);bool selected=threadId==t.S("id");
            var date=J.Date(t.N("updatedAt"));int days=(DateTime.Today-date.Date).Days;
            string label=days<=0?"今天":days==1?"昨天":days<7?"过去 7 天":date.ToString("yyyy 年 M 月");
            if(label!=group&&query==""){
                list.Children.Add(new TextBlock{Text=label,FontSize=12,Foreground=C("304D47"),Margin=new Thickness(11,group==""?5:15,0,5)});
                group=label;
            }
            var row=new DockPanel();
            var symbol=new TextBlock{FontFamily=Icons,FontSize=14,Text="\uE8BD",Margin=new Thickness(0,1,10,0),VerticalAlignment=VerticalAlignment.Center,Foreground=selected?theme.Text:C("435F59")};
            row.Children.Add(symbol);
            row.Children.Add(new TextBlock{Text=name,FontSize=13.4,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=selected?theme.Deep:C("152F2B"),FontWeight=selected?FontWeights.SemiBold:FontWeights.Normal});
            var btn=new Button{Content=row,HorizontalContentAlignment=HorizontalAlignment.Stretch,Height=37,Padding=new Thickness(10,3,8,4),Margin=new Thickness(0,1,0,1),BorderThickness=new Thickness(1),BorderBrush=selected?C("DAFFFFFF"):Brushes.Transparent,Background=selected?theme.Selected:Brushes.Transparent,ToolTip=name+"\n"+t.S("cwd")+"\n"+date.ToString("yyyy-MM-dd  HH:mm")};
            btn.Click+=async delegate{await Open(t);};
            list.Children.Add(btn);
        }
        if(data.Count==0)list.Children.Add(new TextBlock{Text=query!=""?"没有匹配的对话":ready?"还没有对话":"等待连接",Foreground=C("304D47"),Margin=new Thickness(10,13,8,0),FontSize=13});
        if(cursor!=""){
            var btn=SmallBtn("加载更多对话");btn.Click+=async delegate{btn.IsEnabled=false;await History(true);btn.IsEnabled=true;};list.Children.Add(btn);
        }
    }
    bool CanLeave(){
        if(busy||sending){Notice("当前任务正在执行，请等它完成，或先点停止。");return false;}
        if(HasDraft()&&MessageBox.Show(win,"切换会清空当前输入框和附件，确定继续吗？","保留草稿",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return false;
        return true;
    }
    void ResetView(string folder){
        epoch++;loading=false;Unload(threadId);
        ClearDraft();itemsById.Clear();threadId=turnId=title=prevCursor="";chat.Children.Clear();follow=true;ClearRounds();
        Show("NoticeBox",false);Show("Earlier",false);Show("Bottom",false);Show("Welcome",true);Show("ChatScroll",false);
        cwd=folder;opts.Remember(cwd);opts.Save();
        mode=mode=="danger-full-access"?"workspace-write":mode;model=savedModel;effort=savedEffort;lastSent=null;
    }
    void NewChat(string path){
        if(!Directory.Exists(path)){Notice("工作目录不存在，请重新选择文件夹。");return;}
        if(!CanLeave())return;ResetView(path);search.Clear();UpdateUI();ListThreads();input.Focus();
    }
    async Task Open(Map t){
        if(!ready||!CanLeave())return;
        string path=t.S("cwd");
        if(!Directory.Exists(path)){Notice("原工作目录不存在，请先恢复目录，或从顶部选择其他文件夹新建对话。");return;}
        ResetView(path);threadId=t.S("id");title=TitleOf(t);usagePath=t.S("path");
        Show("Welcome",false);Show("ChatScroll",true);ListThreads();
        await Task.WhenAll(ReadPage(true),Recount());
        if(!loading)input.Focus();
    }
    async Task ReadPage(bool first){
        if(loading||threadId==""||!ready)return;
        loading=true;int rev=epoch;UpdateUI();
        try{
            var page=await rpc.Call("thread/items/list",new{threadId=threadId,sortDirection="desc",limit=100,cursor=first?null:prevCursor},45000);
            if(rev!=epoch||closing)return;
            var rows=page.Rows("data").Select(r=>r.Obj("item")).Where(i=>i!=null).Reverse().ToList();
            prevCursor=page.S("nextCursor");
            double old=scroll.ExtentHeight;double offset=scroll.VerticalOffset;
            follow=first;Show("Earlier",prevCursor!="");
            var pagePanel=new StackPanel();
            foreach(var item in rows)RenderHistory(item,pagePanel);
            if(pagePanel.Children.Count==0)pagePanel.Children.Add(Note(prevCursor!=""?"这段记录主要是工具活动，点上方查看更早消息。":"暂时没有可显示的消息。"));
            chat.Children.Insert(0,pagePanel);
            scroll.UpdateLayout();
            if(first)Tail(true);else scroll.ScrollToVerticalOffset(Math.Max(0,scroll.ExtentHeight-old+offset));
        }catch(Exception e){if(rev==epoch&&ready)Notice("加载会话失败。"+e.Message);}
        finally{if(rev==epoch){loading=false;UpdateUI();}}
    }
    void UpdateUI(){
        L("Folder").Text=J.DirName(cwd);Btn("Workspace").ToolTip=cwd+"\n点击切换工作目录";
        L("ChatTitle").Text=title==""?"":" /   "+title;L("ChatTitle").ToolTip=title;
        win.Title=title==""?AppTitle:title+"  ·  "+AppTitle;
        L("Model").Text=model==""?"默认模型":ModelLabel(model);
        L("Effort").Text=EffortLabel(effort);
        L("PermissionLabel").Text=ModeLabel(mode);
        Btn("Permission").Foreground=mode=="danger-full-access"?C("BD5635"):C("425E5A");
        Btn("Permission").ToolTip="权限  ·  "+ModeLabel(mode)+(threadId!=""&&live.Contains(threadId)?"\n新建对话后可更改":"");
        bool can=ready&&!loading&&!building&&!recounting;BridgeUI();
        Btn("Send").IsEnabled=can&&(!sending||busy)&&HasDraft();
        Btn("Send").ToolTip=busy?"发送追问":"发送消息";
        Btn("Send").Background=busy?C("C05340"):theme.Accent;Btn("Send").BorderBrush=busy?Brushes.Transparent:theme.Edge;
        Btn("StopTask").IsEnabled=busy&&turnId!=""&&!stopping;Show("StopTask",busy);
        Btn("PickEffort").IsEnabled=Btn("PickModel").IsEnabled=can&&!busy;
        Btn("Permission").IsEnabled=!busy&&!sending&&!live.Contains(threadId);
        Btn("Attach").IsEnabled=!sending||busy;
        Btn("Earlier").IsEnabled=!loading;
        Btn("NewChat").IsEnabled=Btn("Workspace").IsEnabled=!busy&&!sending;
        input.IsReadOnly=false; Show("Hint",input.Text.Length==0);
        L("Hint").Text=busy?"任务进行中，也可以继续发送追问…":"发消息，或拖入图片和文件…";
        L("Hotkey").Text=busy?"Enter 发送追问    Esc 停止任务":opts.CtrlEnter?"Ctrl + Enter 发送    Enter 换行":"Enter 发送    Shift + Enter 换行";
        Show("StatusBar",busy||sending||loading);
        if(!busy){L("Progress").Text=loading?"正在读取会话…":sending?"正在准备会话…":"";L("Elapsed").Text="";}
    }
#if !CHECK
    [STAThread] static void Main(){
        bool first;
        using(var mutex=new Mutex(true,@"Local\QingJian.Codex.Pirten.v1",out first)){
            if(!first){ActivateFirst();return;}
            try{
                var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
                var host=new PanelApp();
                app.DispatcherUnhandledException+=(s,e)=>{host.Notice("操作未完成。"+J.Safe(e.Exception.Message));e.Handled=true;};
                app.Run(host.win);
            }catch(Exception e){MessageBox.Show("启动失败。"+J.Safe(e.Message),"青笺 · Codex",MessageBoxButton.OK,MessageBoxImage.Error);}
        }
    }
#endif
}
}

