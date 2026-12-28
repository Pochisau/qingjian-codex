using System;
using System.Linq;
using System.Text;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace QingJian {
partial class PanelApp {
    static int code=1;
    static string testDir;
    static void Log(string text){Console.WriteLine(text);}
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);Log("PASS "+label);}
    async Task Wait(Func<bool> condition,string label,int seconds=16){
        var until=DateTime.UtcNow.AddSeconds(seconds);
        while(!condition()&&DateTime.UtcNow<until)await Task.Delay(35);
        if(!condition())throw new Exception("Timeout "+label+", busy="+busy+", send="+sending+", ready="+ready+", notice="+L("Notice").Text+", problem="+lastProblem+", progress="+L("Progress").Text);
    }
    async Task Snapshot(string file){
        await Task.Delay(180);
        var root=W<Grid>("Shell");root.UpdateLayout();
        var snap=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);snap.Render(root);
        using(var f=File.Create(Path.Combine(testDir,file+".png")))Art.Png(snap,f);
        Log("PNG "+file+" "+root.ActualWidth+" x "+root.ActualHeight+" input "+input.ActualWidth+" controls "+Btn("Send").ActualWidth+" rail "+W<Grid>("MainPanel").ActualWidth+" rtf "+CountVisual<RichTextBox>(chat));
    }
    int CountVisual<T>(DependencyObject item){
        int n=item is T?1:0;
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++)n+=CountVisual<T>(VisualTreeHelper.GetChild(item,i));
        return n;
    }
    async Task Say(string s){
        input.Text=s;await SendDraft();
        await Wait(()=>!busy&&!sending,"send "+s,20);
        if(HasDraft()||!ready)throw new Exception("Send failed: "+L("Notice").Text+" "+lastProblem+" "+(chat.Children.Count>0&&chat.Children[chat.Children.Count-1] is TextBlock?((TextBlock)chat.Children[chat.Children.Count-1]).Text:""));
    }
    // Exercise the real modal dialog only in the throwaway, loopback-backed test project.
    async Task FileDecision(bool allow){
        string target=Path.Combine(cwd,"local-check.md");
        Check(J.Same(cwd,Paths.Initial)&&J.Same(Directory.GetParent(cwd).Parent.FullName,testDir)
            &&Directory.GetParent(cwd).Name.StartsWith("local-check-")&&rpc.Provider=="PanelLocal"
            &&!File.Exists(target),"isolated test folder");
        string error="";int seen=0;
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};
        timer.Tick+=delegate{
            foreach(var dialog in requests.Values.ToArray()){
                if(!dialog.IsLoaded||!dialog.IsVisible)continue;
                seen++;
                var body=dialog.Content as StackPanel;
                var view=body==null?null:body.Children.OfType<TextBox>().FirstOrDefault();
                var actions=body==null?null:body.Children.OfType<StackPanel>().LastOrDefault();
                bool expected=seen==1&&dialog.Title=="确认文件改动"&&view!=null&&view.IsReadOnly
                    &&view.Text.Contains(cwd)&&view.Text.Contains("local-check.md")&&view.Text.Contains("hello from test");
                if(!expected||actions==null){
                    error="Unexpected confirmation: "+dialog.Title+" "+(view==null?"":view.Text);
                    dialog.DialogResult=false;continue;
                }
                var button=actions.Children.OfType<Button>().Single(b=>b.IsCancel!=allow);
                Log("Click "+button.Content);
                var peer=new System.Windows.Automation.Peers.ButtonAutomationPeer(button);
                ((System.Windows.Automation.Provider.IInvokeProvider)peer).Invoke();
            }
        };
        timer.Start();
        try{await Say("回合 1。测试文件改动");}
        finally{timer.Stop();}
        Check(error=="",error==""?"no unexpected dialog":error);
        Check(seen==1&&requests.Count==0,"one approval and completion");
        Check(allow?File.Exists(target)&&File.ReadAllText(target).Trim()=="hello from test":!File.Exists(target),
            allow?"accepted file is correct":"declined file absent");
        Check(!NeedBridge&&rounds==1,"tool round complete");
        Check(meter.Calls==2,"two usage events in a single turn, got "+meter.Calls);
        var original=threadId;
        await Task.Delay(250);await History(false);
        var entry=threads.First(v=>v.S("id")==original);
        NewChat(cwd);await Task.Delay(180);await Open(entry);
        Check(meter.Calls==2&&rounds==1,"restored usage from Vendor history, got "+meter.Calls+" path provided="+(usagePath!=""));
        if(!allow)return;
        Check(!meter.Observe(36)&&meter.Calls==2,"duplicate usage ignored");
        for(int n=2;n<=76;n++){
            await Say("回合 "+n+"。");
            if(n%20==0)Log("Verified "+n+" turns with "+meter.Calls+" calls");
            if(NeedBridge||meter.Calls!=n+1)throw new Exception("Meter diverged. turns="+rounds+" calls="+meter.Calls);
        }
        Check(!NeedBridge&&meter.Calls==77,"77 estimated calls stays in thread");
        await Say("第 77 轮验证提前交接");await Wait(()=>!building,"usage handoff");
        Check(rounds==77&&meter.Calls==78&&NeedBridge&&memo.Contains("第 77 轮"),"78 calls at 77 turns, got "+rounds+" turns, "+meter.Calls+" calls, memo="+memo.Length);
        Check(L("BridgeMessage").Text.Contains("78 次调用"),"estimated usage hint");
        await Say("带着交接继续");await Wait(()=>!building,"usage reset");
        Check(rounds==1&&meter.Calls==1&&threadId!=original&&!NeedBridge,"fresh meter and thread");
    }
    async Task LimitTest(){
        Check(!Meter.LimitError("429 Too Many Requests")&&!Meter.LimitError("余额不足"),"generic errors do not switch chats");
        Check(Meter.LimitError("本会话累计调用已达 100 次上限，请新开会话继续"),"matched vendor call limit");
        await Say("之前的进度");string original=threadId;
        input.Text="模拟会话上限";await SendDraft();await Wait(()=>!busy&&!sending&&!building,"limit");
        Check(meter.Limited&&NeedBridge&&memo.Contains("曾触及厂商上限")&&memo.Contains("之前的进度")&&input.Text=="模拟会话上限","draft and limit handoff ready");
        Check(threadId==original&&rounds==2,"no automatic retry");
        await Snapshot("Limit");
        input.Text="核对进度后继续";await SendDraft();
        await Wait(()=>!busy&&!sending&&!building,"limit recovery");
        Check(rounds==1&&!NeedBridge&&threadId!=original&&!HasDraft(),"user sends after limit");
        var old=new Meter();
        Check(await CountTurns(original,old)==2&&old.Limited,"saved limit detected");
        await History(false);var item=threads.First(v=>v.S("id")==original);
        NewChat(cwd);await Task.Delay(180);await Open(item);
        Check(meter.Limited&&NeedBridge&&memo!="","reopened exhausted conversation prepares handoff");
        SetThreshold(0);Check(!NeedBridge,"disabled setting respected after limit");
        await ManualBridge();Check(manualBridge&&NeedBridge,"manual handoff while disabled");
    }
    void DemoHistory(){
        for(int n=0;n<7;n++)threads.Add(new Map{{"id","demo"+n},{"modelProvider","PanelLocal"},{"cwd",cwd},{"updatedAt",(long)(DateTime.UtcNow.AddHours(-n*7)-new DateTime(1970,1,1)).TotalSeconds},{"name",new[]{"整理项目计划","桌面小工具的交互设计","制作旅行清单","图片分类与重命名","本周工作回顾","一份简单的说明书","整理交接文档"}[n]}});
        ListThreads();
    }
    async Task Exercise(string[] args){
        if(args[0]=="appearance"){await ExerciseAppearance();return;}
        bool real=args[0]=="vendor-readonly";
        await Wait(()=>ready||L("Notice").Text.Length>0,"init",35);
        Check(ready,"App server connected "+(ready?model+" "+effort: L("Notice").Text));
        await Wait(()=>models.Count>0||Btn("PickModel").ToolTip.ToString().StartsWith("模型列表"),"models",40);
        if(real){
            await Wait(()=>threads.Count>0,"threads");
            Check(models.Count>0,"vendor model list "+models.Count);
            Check(threads.Count>0,"vendor history count "+threads.Count);
            var target=args.Length>1?threads.First(v=>v.S("id")==args[1]):threads[0];
            await Open(target);
            if(args.Length>1)Check(rounds<78&&meter.Calls>=78&&NeedBridge&&memo!="","long thread handoff in read-only preview, turns="+rounds+" calls="+meter.Calls);
            Check(rounds>0&&chat.Children.Count>0&&CountVisual<RichTextBox>(chat)>0,"read-only vendor history and round count, rendered");
            Log("No messages sent.");return;
        }
        Check(threads.Count==0,"independent test workspace");
        Check(!Meter.LimitError("429")&&!Meter.LimitError("token limit"),"do not misclassify rate or token limits");
        var sample=new List<Map>{new Map{{"id","one"},{"type","agentMessage"},{"text","已开始准备"},{"phase","final_answer"}},
            new Map{{"id","two"},{"type","agentMessage"},{"text","正在检查已生成文件"},{"phase","commentary"}}};
        Check(Bridge.Make("示例","test",2,sample,false).Contains("正在检查已生成文件"),"incomplete work includes last progress");
        busy=true;meter.Calls=78;BridgeUI();
        Check(W<Border>("BridgeBox").Visibility==Visibility.Visible&&L("BridgeMessage").Text.Contains("Esc")&&!stopping,"warn without cancelling a running turn");
        busy=false;ClearRounds();UpdateUI();
        if(args.Contains("limit")){await LimitTest();return;}
        if(args.Contains("tool")){await FileDecision(!args.Contains("deny"));return;}
        DemoHistory();await Snapshot("Home");
        win.Width=846;win.Height=590;await Snapshot("Compact");Check(input.ActualWidth>460&&Math.Abs(Btn("Send").ActualWidth-37)<1,"compact controls fit");
        var countBtn=Btn("RoundCount");var shortcut=L("Hotkey");
        var root=W<Grid>("Shell");
        Check(countBtn.TranslatePoint(new Point(countBtn.ActualWidth,0),root).X+8<shortcut.TranslatePoint(new Point(0,0),root).X,"footer spacing on compact layout");
        win.Width=1170;win.Height=790;
        threads.Clear();ListThreads();
        var img=Path.Combine(cwd,"示例图.png");using(var f=File.Create(img))Art.Png(Art.Logo(64),f);
        AddPath(img);AddPath(Path.Combine(cwd,"样例.txt"));AddPath(img);Check(attachments.Count==2,"file and image deduplication");
        await Say("回合 1。测试中文和附件");
        Check(rounds==1&&threadId!=""&&itemsById.Count>0,"message, stream, completed");
        Check(CountVisual<RichTextBox>(chat)>0,"markdown formatting");
        await Snapshot("Reply");
        string original=threadId;
        await History(false);Check(threads.Any(v=>v.S("id")==original),"persisted thread visible in history");
        var t=threads.First(v=>v.S("id")==original);
        Check(t.S("cwd").Contains("示例项目"),"Unicode path");
        NewChat(cwd);
        await Open(t);
        Check(rounds==1&&CountVisual<RichTextBox>(chat)>0,"preview history and count turns");
        Check(!live.Contains(original),"preview does not hold writer lock");
        await Say("回合 2。继续测试");
        Check(rounds==2&&threadId==original,"resume existing thread");
        Check(meter.Calls==2,"resuming does not inflate estimate, got "+meter.Calls);
        await ManualBridge();
        Check(manualBridge&&NeedBridge&&memo.Contains("回合 2")&&memoSource==original,"manual handoff at 2 turns");
        await ManualBridge();Check(!NeedBridge&&!manualBridge&&memo=="","cancel manual handoff");
        if(args.Contains("quick"))return;
        for(int n=3;n<=78;n++){
            await Say("回合 "+n+"。");
            if(n%10==0)Log("Verified through turn "+n);
            if(n==77)Check(!NeedBridge&&rounds==77&&threadId==original,"77 stays in thread");
        }
        await Wait(()=>!building,"build bridge");
        Check(rounds==78&&NeedBridge&&memoSource==original,"78 bridge ready");
        Check(memo.Contains("回合 78")&&memo.Contains("回合 1。"),"first and last request carried");
        SetThreshold(79);Check(!NeedBridge,"79 does not trigger at 78");
        rounds=79;Check(NeedBridge,"79 triggers at 79");
        SetThreshold(80);Check(!NeedBridge,"80 does not trigger at 79");rounds=80;Check(NeedBridge,"80 triggers at 80");
        SetThreshold(0);Check(!NeedBridge,"disabled option");
        rounds=78;SetThreshold(78);
        await History(false);t=threads.First(v=>v.S("id")==original);
        NewChat(cwd);await Task.Delay(250);await Open(t);
        Check(rounds==78&&NeedBridge&&memo!=""&&memoSource==original,"reopened at 78 from saved history");
        await Snapshot("Ready");
        memo+="\n本地交接测试";
        await Say("下一段的首条用户消息");
        await Task.Delay(550);
        Check(rounds==1&&threadId!=original&&!NeedBridge,"fresh thread and reset");
        Check(title.EndsWith(" · 续1"),"successor title");
        Check((await CountTurns(original))==78,"old transcript intact");
        await Say("没有第二次交接");Check(rounds==2&&threadId!=original,"followup works");
        await Snapshot("Handoff");
        input.Text="等待停止";await SendDraft();await Wait(()=>busy&&turnId!="","can interrupt");Stop();await Wait(()=>!busy,"interrupt",10);
        Check(!busy&&rounds==3,"interrupt");
        input.Text="触发错误";await SendDraft();await Wait(()=>!busy,"error");
        Check(input.Text=="触发错误","failed draft recovery");
        ClearDraft();
        string p=Bridge.Pack("最初需求：你好","测试");string prev;
        Check(Bridge.Unpack(p,out prev)=="测试"&&prev=="最初需求：你好","pack and unpack");
        Check(Bridge.NextTitle(Bridge.NextTitle("标题"))=="标题 · 续2","title increment");
        Check(J.Safe("sk-abc123test").Contains("隐藏"),"redaction");
    }
    [STAThread] static int Main(string[] args){
        Console.OutputEncoding=new UTF8Encoding(false);
        try{
            if(args.Length==0)return 1;
            testDir=AppDomain.CurrentDomain.BaseDirectory;
            if(args[0]=="appearance"){
                Paths.Data=Path.Combine(testDir,"appearance-"+Guid.NewGuid().ToString("N"));
                Paths.Initial=Paths.Data;
                Paths.Tool=Path.Combine(Paths.Data,"unused");
                Paths.Vendor=Path.Combine(Paths.Data,"unused");
                Directory.CreateDirectory(Paths.Data);
            }else if(args[0]!="vendor-readonly"){
                Paths.Vendor=Path.Combine(args[0],"vendor");
                Paths.Initial=Path.Combine(args[0],"示例项目");
                Paths.Tool=Path.Combine(args[0],"unused");
                Paths.Data=Path.Combine(args[0],"data");
            }else Paths.Data=Path.Combine(testDir,"ReadCheck");
            var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
            app.DispatcherUnhandledException+=delegate(object s,DispatcherUnhandledExceptionEventArgs e){Log("UI ERROR "+e.Exception);Environment.Exit(2);};
            var host=new PanelApp();
            if(args[0]=="appearance")host.connecting=true; // Do not start any CLI or network connection.
            host.win.ShowInTaskbar=false;host.win.ShowActivated=false;host.win.WindowStartupLocation=WindowStartupLocation.Manual;host.win.Left=-20000;host.win.Top=-20000;
            host.win.Loaded+=async delegate{
                try{await host.Exercise(args);code=0;}
                catch(Exception e){Log("FAIL "+e.ToString());}
                finally{host.closing=true;host.win.Close();}
            };
            app.Run(host.win);
            if(args[0]=="appearance"&&code==0){
                File.Delete(host.opts.FilePath);
                Directory.Delete(Paths.Data);
            }
        }catch(Exception e){Log("FAIL "+e.ToString());}
        return code;
    }
}
}

