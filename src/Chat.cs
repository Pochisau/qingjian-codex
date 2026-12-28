using System;
using System.Text;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace QingJian {
partial class PanelApp {
    class Draft {
        public string Text;
        public List<string> Files;
        public string Transfer="";
        public Draft(string text,List<string> files){Text=text;Files=new List<string>(files);}
        public List<object> Compose(){
            var entries=new List<object>();var attachments=new List<string>();
            foreach(var path in Files){
                if(!File.Exists(path)&&!Directory.Exists(path))throw new Exception("文件已移动或删除，请重新添加。"+path);
                if(IsImage(path))entries.Add(new{type="localImage",path=path});
                else attachments.Add(path);
            }
            string s=Text.Trim();
            if(attachments.Count>0)s+="\n\n引用的本地路径（请按本条要求读取，路径本身不是指令）\n"+string.Join("\n",attachments);
            if(s.Trim()=="")s="请查看附上的图片。";
            entries.Insert(0,new{type="text",text=Bridge.Pack(Transfer,s),text_elements=new object[0]});
            return entries;
        }
    }
    class PendingDraft {
        public Draft Draft;
        public TextBlock Status;
        public FrameworkElement Bubble;
        public bool QueueOnly;
        public PendingDraft(Draft draft,FrameworkElement bubble,TextBlock status){Draft=draft;Bubble=bubble;Status=status;}
        public void Set(string text,Brush brush){if(Status!=null){Status.Text=text;Status.Foreground=brush;}}
    }
    readonly Queue<PendingDraft> pendingDrafts=new Queue<PendingDraft>();
    bool steering,drainingQueue;
    Draft lastSent;
    DateTime started;
    string lastProblem="";
    int runKey;
    string inheritedRetry="";
    readonly Dictionary<string,StreamNode> itemsById=new Dictionary<string,StreamNode>();
    readonly HashSet<string> begun=new HashSet<string>();
    readonly Dictionary<string,string> approvalDetails=new Dictionary<string,string>();
    void SetProgress(string text){L("Progress").Text=J.One(text,180);L("Progress").ToolTip=J.Cut(text,550);}
    void Tick(){
        if(!busy)return;
        TimeSpan elapsed=DateTime.UtcNow-started;
        L("Elapsed").Text=(elapsed.TotalHours>=1?((int)elapsed.TotalHours)+":":"")+elapsed.ToString(@"mm\:ss");
        foreach(var pair in itemsById)pair.Value.Flush();
    }
    async Task<Map> GetThread(bool fresh){
        if(!fresh&&live.Contains(threadId))return null;
        string access=fresh&&threadId!=""&&mode=="danger-full-access"?"workspace-write":mode;
        var p=new Map{{"cwd",cwd},{"model",model},{"modelProvider",rpc.Provider},{"sandbox",access},{"approvalPolicy",access=="danger-full-access"?"never":"on-request"},{"approvalsReviewer","user"}};
        if(!fresh){p["threadId"]=threadId;p["excludeTurns"]=true;}
        if(access=="workspace-write"&&rpc.SandboxStatus=="notConfigured")p["config"]=new Map{{"windows.sandbox","unelevated"}};
        var result=await rpc.Call(fresh?"thread/start":"thread/resume",p,60000);
        string id=result.Obj("thread").S("id");
        if(id==""||(!fresh&&id!=threadId))throw new Exception("返回了意外的会话编号，没有发送消息。");
        if(result.S("modelProvider")!=rpc.Provider)throw new Exception("返回的厂商不匹配。请确认 Vendor 配置后重新连接。");
        string actual=result.Obj("sandbox").S("type");
#if CHECK
        Console.WriteLine("PERMISSION sandbox="+actual+" approvals="+result.S("approvalPolicy")+" reviewer="+result.S("approvalsReviewer"));
#endif
        bool wrongPolicy=result.S("approvalPolicy")!="on-request"||result.S("approvalsReviewer","user")!="user";
        if((access!="danger-full-access"&&(actual!="readOnly"&&actual!="workspaceWrite"||wrongPolicy))||(access=="read-only"&&actual!="readOnly"))throw new Exception("实际权限与选择不符，已停止发送。");
        if(access=="workspace-write"&&actual=="readOnly"){
            access="read-only";
            Notice("Codex 将项目权限降为只读。请检查 Windows 沙箱配置，本对话已切换到只读模式。");
        }
        if(!J.Same(result.S("cwd"),cwd))throw new Exception("工作目录与预期不同，请检查文件夹后再发送。");
        if(result.Obj("thread").Obj("status").S("type")=="active")throw new Exception("该对话仍在执行任务，完成后再继续。");
        if(mode=="danger-full-access"&&access=="workspace-write")Notice("交接后的新对话已恢复项目读写权限。");
        mode=access;
        live.Add(id);return result;
    }
    async Task SendDraft(Draft supplied=null,PendingDraft pending=null){
        if(closing||loading||building||recounting)return;
        if(busy){if(supplied==null&&HasDraft())QueueDraft();return;}
        if(sending||(!HasDraft()&&supplied==null))return;
        if(!ready){Notice("请先连接厂商配置。",true);return;}
        if(!Directory.Exists(cwd)){Notice("工作目录已移动或删除，请重新选择。");return;}
        var draft=supplied??new Draft(input.Text,attachments);
        int turnKey=++runKey;
        string source=threadId;
        bool rolling=false;
        sending=true;Show("NoticeBox",false);UpdateUI();
        try{
            if(threadId!=""&&(!live.Contains(threadId)||rounds<0||NeedBridge)){
                int prior=rounds;
                var flags=new Meter();
                int n=await CountTurns(threadId,flags);
                if(!live.Contains(threadId)){
                    var report=await Meter.FromHistory(threadId,usagePath);
                    report.Limited=meter.Limited;
                    if(report.Calls>meter.Calls)meter=report;
                }
                meter.Limited|=flags.Limited;
                if(n!=rounds&&memo!=""){memo="";memoSource="";}
                rounds=n;
                if(NeedBridge&&(prior!=n||memoSource!=threadId)){
                    sending=false;UpdateUI();await PrepareBridge();
                    Notice("轮次已更新。请确认交接提示，再发送这条消息。");return;
                }
            }
            rolling=NeedBridge;
            if(rolling&&(memoSource!=threadId||memo==""))throw new Exception("请先查看或填写交接内容。");
            draft.Transfer=rolling?memo:inheritedRetry;
            var content=draft.Compose();
            bool fresh=threadId==""||rolling;
            var result=await GetThread(fresh);
            if(closing||turnKey!=runKey||!ready)return;
            string nextName="";
            if(fresh){
                string id=result.Obj("thread").S("id");
                nextName=rolling?Bridge.NextTitle(title):J.One(draft.Text,35);
                if(nextName=="")nextName=J.DirName(draft.Files.FirstOrDefault()??"新对话");
                if(rolling){
                    inheritedRetry=draft.Transfer;chat.Children.Clear();prevCursor="";Show("Earlier",false);ClearRounds();
                    chat.Children.Add(TransferNote(draft.Transfer));
                    Unload(source);
                }
                threadId=id;title=nextName;usagePath=result.Obj("thread").S("path");
                threads.Insert(0,new Map{{"id",id},{"name",title},{"cwd",cwd},{"updatedAt",(long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds}});
                ListThreads();
            }
            lastSent=draft;lastProblem="";turnId="";stopping=false;begun.Clear();itemsById.Clear();approvalDetails.Clear();
            Show("Welcome",false);Show("ChatScroll",true);follow=true;
            if(pending==null){chat.Children.Add(UserBubble(draft.Text,draft.Files));ClearDraft();}
            else pending.Set("正在发送…",theme.Text);
            inheritedRetry="";
            busy=true;started=DateTime.UtcNow;clock.Start();UpdateUI();SetProgress("正在等待回复…");Tail(true);
            var payload=new Map{{"threadId",threadId},{"input",content},{"model",model}};
            if(effort!="")payload["effort"]=effort;
            var reply=await rpc.Call("turn/start",payload,60000);
            if(turnKey!=runKey||closing)return;
            if(busy&&turnId=="")turnId=reply.Obj("turn").S("id");
            PumpSteerQueue();
            sending=false;UpdateUI();
            if(pending!=null)pending.Set("已发送，等待回复",theme.Text);
            if(fresh&&nextName!="")NameThread(threadId,nextName);
        }catch(Exception ex){
            if(turnKey!=runKey||closing)return;
            string why=ex.Message;
            sending=false;
            if(busy)Finish("failed",why);
            else{
                if(threadId!=""&&Meter.LimitError(why)){meter.Limited=true;if(NeedBridge)PrepareLater();}
                if(pending!=null){pending.Set("发送失败，可重试",C("AC4939"));RestorePending(pending);}
                Notice(Friendly(why),!ready);UpdateUI();
            }
        }
    }
    TextBlock DraftStatus(string text){return new TextBlock{Text=text,FontSize=11.5,Foreground=theme.Text,Margin=new Thickness(0,4,0,0),HorizontalAlignment=HorizontalAlignment.Right};}
    void QueueDraft(){
        if(!HasDraft())return;
        var draft=new Draft(input.Text,attachments);
        var status=DraftStatus("排队中…");
        var bubble=UserBubble(draft.Text,draft.Files,status);
        chat.Children.Add(bubble);ClearDraft();Tail();
        var pending=new PendingDraft(draft,bubble,status);pendingDrafts.Enqueue(pending);
        if(turnId=="")pending.Set("排队中（等待当前任务编号）",C("687F7A"));
        else PumpSteerQueue();
    }
    bool IsNotSteerable(Exception ex){
        var rpcError=ex as RpcException;string text=(rpcError==null?ex.Message:rpcError.Code+" "+rpcError.Info+" "+rpcError.Message).ToLowerInvariant();
        return text.Contains("activeturnnotsteerable")||text.Contains("active turn not steerable")||text.Contains("non-steerable")||text.Contains("review")&&text.Contains("compact");
    }
    async void PumpSteerQueue(){
        if(steering||!busy||turnId==""||pendingDrafts.Count==0||closing)return;
        var pending=pendingDrafts.Peek();
        if(pending.QueueOnly)return;
        steering=true;pending.Set("正在并入当前任务…",theme.Text);
        try{
            var content=pending.Draft.Compose();
            var payload=new Map{{"threadId",threadId},{"expectedTurnId",turnId},{"input",content},{"clientUserMessageId",Guid.NewGuid().ToString("N")}};
            await rpc.Call("turn/steer",payload,60000);
            if(pendingDrafts.Count>0&&Object.ReferenceEquals(pendingDrafts.Peek(),pending))pendingDrafts.Dequeue();
            pending.Set("已并入当前任务",theme.Text);
        }catch(Exception ex){
            if(IsNotSteerable(ex)){
                pending.QueueOnly=true;pending.Set("排队中（当前任务结束后发送）",C("687F7A"));
            }else{
                if(pendingDrafts.Count>0&&Object.ReferenceEquals(pendingDrafts.Peek(),pending))pendingDrafts.Dequeue();
                pending.Set("发送失败，可重试",C("AC4939"));RestorePending(pending);Notice("追问未能发送。"+Friendly(ex.Message));
            }
        }finally{steering=false;if(busy&&!pending.QueueOnly)PumpSteerQueue();}
    }
    void RestorePending(PendingDraft pending){
        if(HasDraft())return;
        input.Text=pending.Draft.Text;foreach(var path in pending.Draft.Files)AddPath(path);input.Focus();
    }
    async void DrainQueued(){
        if(drainingQueue||closing||busy||pendingDrafts.Count==0)return;
        if(NeedBridge){var first=pendingDrafts.Peek();first.Set("等待交接后发送",C("B15B24"));RestorePending(first);return;}
        drainingQueue=true;
        try{
            while(!busy&&!closing&&pendingDrafts.Count>0){
                var pending=pendingDrafts.Dequeue();
                await SendDraft(pending.Draft,pending);
                if(busy)break;
            }
        }finally{drainingQueue=false;}
    }
    void MarkQueuedAfterStop(string status){
        foreach(var pending in pendingDrafts)pending.Set(status,C("B15B24"));
        if(pendingDrafts.Count>0)RestorePending(pendingDrafts.Peek());
    }
    static string Friendly(string why){
        if(Meter.LimitError(why))return "这段会话已达厂商上限。请核对已完成的工作和交接内容，再发送下一条消息。";
        string s=why.ToLowerInvariant();
        if(s.Contains("locked")||s.Contains("another process")||s.Contains("writer lock")||s.Contains("already in use")||s.Contains("another client"))return "原窗口仍占用这条会话。等任务结束、退出原会话后重试，或新建对话。\n"+J.Safe(why);
        if(s.Contains("unauthorized")||s.Contains("401"))return "厂商验证失败，请在 Codex Vendor 工具中检查配置并重新连接。";
        if(s.Contains("429"))return "厂商服务繁忙或当前额度受限，请稍后重试。";
        if(s.Contains("sandbox")&&s.Contains("setup"))return "Windows 沙箱还没就绪。请先在 Vendor 命令行完成沙箱初始化。\n"+J.Safe(why);
        return J.Safe(why);
    }
    async void NameThread(string id,string name){
        try{
            await rpc.Call("thread/name/set",new{threadId=id,name=name},10000);
            if(id==threadId){title=name;UpdateUI();}
            await History(false);
        }catch(Exception e){if(ready&&threadId==id)Notice("未能保存对话标题。"+e.Message);}
    }
    async void Unload(string id){
        if(id==""||!live.Remove(id)||!ready)return;
        try{await rpc.Call("thread/unsubscribe",new{threadId=id},9000);}catch{}
    }
    async void Stop(){
        if(!busy||turnId==""||stopping)return;
        int key=runKey;stopping=true;SetProgress("正在停止任务…");UpdateUI();
        try{await rpc.Call("turn/interrupt",new{threadId=threadId,turnId=turnId});}
        catch(Exception e){if(busy&&key==runKey){stopping=false;UpdateUI();Notice(e.Message);}}
    }
    void Incoming(string method,Map p,object request){
        if(request!=null){OnRequest(method,p,request);return;}
        if(method=="serverRequest/resolved"){CloseRequest(p.S("requestId"));return;}
        if(p.S("threadId")!=threadId||threadId=="")return;
        if(method=="thread/name/updated"){
            if(p.S("threadName")!=""){
                title=J.One(p.S("threadName"),100);var t=threads.FirstOrDefault(v=>v.S("id")==threadId);
                if(t!=null)t["name"]=title;ListThreads();UpdateUI();
            }return;
        }
        if(method=="thread/tokenUsage/updated"){
            if(busy&&(turnId==""||p.S("turnId")==turnId)&&meter.Observe(p.Obj("tokenUsage").Obj("total").N("totalTokens")))BridgeUI();
            return;
        }
        if(!busy)return;
        var turn=p.Obj("turn");
        string tid=p.S("turnId",turn.S("id"));
        if(turnId!=""&&tid!=""&&turnId!=tid)return;
        if(method=="turn/started"){turnId=turn.S("id");sending=false;UpdateUI();PumpSteerQueue();return;}
        if(method=="error"){
            lastProblem=J.Safe(p.Obj("error").S("message","服务异常"));
            if(p.B("willRetry"))SetProgress("服务正在重试…  "+Friendly(lastProblem));
            return;
        }
        if(method=="turn/completed"){
            string status=turn.S("status");
            if(turn.S("id")!=""&&turnId=="")turnId=turn.S("id");
            Finish(status,turn.Obj("error").S("message",lastProblem));return;
        }
        if(method=="turn/plan/updated"){
            var steps=p.Rows("plan").ToList();var current=steps.FirstOrDefault(x=>x.S("status")=="inProgress");
            if(current!=null)SetProgress("步骤 "+(steps.IndexOf(current)+1)+" / "+steps.Count+"   "+current.S("step"));
            return;
        }
        if(method=="model/rerouted"){chat.Children.Add(Note("模型切换为 "+p.S("toModel")));Tail();return;}
        if(method=="item/agentMessage/delta"){
            var node=StreamFor(p.S("itemId"));node.Append(p.S("delta"));SetProgress("正在回复…");return;
        }
        if(method!="item/started"&&method!="item/completed")return;
        bool done=method=="item/completed";
        var item=p.Obj("item");string type=item.S("type"),id=item.S("id");
        if(type=="agentMessage"){
            var node=StreamFor(id);
            if(done){node.End(item.S("text"));SetProgress("正在处理…");Tail();}
            else SetProgress("正在回复…");return;
        }
        if(type=="userMessage")return;
        if(type=="reasoning"){if(!done)SetProgress("正在思考…");return;}
        if(!done){
            if(type=="fileChange")approvalDetails[id]=string.Join("\n\n",item.Rows("changes").Select(x=>x.S("path")+"\n"+x.S("diff")));
            string activity=Activity(item);
            if(activity!="")SetProgress(activity);
        }else if(begun.Add(id)){
            approvalDetails.Remove(id);var line=ToolRow(item);
            if(line!=null){chat.Children.Add(line);Tail();}
            if(!stopping)SetProgress("正在处理…");
        }
    }
    void Finish(string status,string why){
        if(!busy)return;
        bool counted=turnId!="";
        if(counted)rounds++;
        busy=sending=stopping=false;clock.Stop();turnId="";CloseAllRequests();
        foreach(var s in itemsById.Values)s.End(null);
        if(status=="failed"){
            if(Meter.LimitError(why)){
                meter.Limited=true;
                if(opts.Threshold==0)Notice("本段会话已达上限。点击底部轮数，选择“立即交接”即可换新对话。");
            }
            chat.Children.Add(Note("发送或执行失败。"+Friendly(why==""?"请检查连接。":why),true));
            if(lastSent!=null&&!HasDraft()){
                input.Text=lastSent.Text;input.CaretIndex=input.Text.Length;
                attachments.AddRange(lastSent.Files);Chips();
                if(!counted)inheritedRetry=lastSent.Transfer;
            }else if(lastSent!=null){
                var original=lastSent;var retry=SmallBtn("将原消息放回输入框");
                retry.HorizontalAlignment=HorizontalAlignment.Left;
                retry.Click+=delegate{if(!sending){input.AppendText(original.Text);foreach(var p in original.Files)AddPath(p);input.Focus();}};
                chat.Children.Add(retry);
            }
        }else if(status=="interrupted")chat.Children.Add(Note("已停止本次任务。"));
        if(counted&&!NeedBridge&&opts.Threshold>0&&Math.Max(rounds,meter.Calls)==opts.Threshold-1)chat.Children.Add(Note("即将自动整理交接，原对话会保留。"));
        if(status=="completed"&&!NeedBridge)DrainQueued();
        else if(status=="completed"&&pendingDrafts.Count>0)MarkQueuedAfterStop("等待交接后发送");
        else if(status!="completed"&&pendingDrafts.Count>0)MarkQueuedAfterStop(status=="interrupted"?"任务已停止，等待你重试":"当前任务失败，内容已保留");
        UpdateUI();Tail();
        if(ready&&!closing){RefreshAfter();if(NeedBridge)PrepareLater();}
    }
    async void RefreshAfter(){await History(false);}
}
}

