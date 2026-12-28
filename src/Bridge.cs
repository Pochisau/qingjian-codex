using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Linq;
using System.Threading.Tasks;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace QingJian {
static class Bridge {
    public const string Start="【青笺 · 自动交接 v1】\n";
    public const string End="\n【交接结束 · 本次新消息】\n";
    public static string Unpack(string text,out string context){
        context="";text=text??"";
        if(text.StartsWith(Start,StringComparison.Ordinal)){
            int k=text.IndexOf(End,Start.Length,StringComparison.Ordinal);
            if(k>0){context=text.Substring(Start.Length,k-Start.Length);return text.Substring(k+End.Length);}
        }
        return text;
    }
    public static string Pack(string memo,string message){
        if(string.IsNullOrWhiteSpace(memo))return message;
        return Start+memo.Trim().Replace(End.Trim(),"〔交接分隔〕")+End+message;
    }
    static string Clean(string text,int max){
        text=Regex.Replace(text??"", @"(?im)^\s*(?:OPENAI_API_KEY|api[-_]?key|experimental_bearer_token|authorization|access_token)\s*[:=].*$","[敏感配置已略]");
        return J.One(J.Safe(text),max);
    }
    public static string Make(string title,string id,int count,List<Map> records,bool trimmed){
        var requests=new List<string>();var replies=new List<string>();var files=new List<string>();
        string inherited="",progress="";
        var seen=new HashSet<string>();
        foreach(var i in records){
            if(i.S("id")!=""&&!seen.Add(i.S("id")))continue;
            if(i.S("type")=="userMessage"){
                string prior;
                string msg=Unpack(string.Join("\n",i.Rows("content").Where(v=>v.S("type")=="text").Select(v=>v.S("text"))),out prior);
                if(prior!="")inherited=prior;
                int pics=i.Rows("content").Count(v=>v.S("type")=="image"||v.S("type")=="localImage");
                if(pics>0)msg+=" [旧消息有 "+pics+" 张图片，需要时请重新提供]";
                if(!String.IsNullOrWhiteSpace(msg))requests.Add(msg);
            }
            if(i.S("type")=="agentMessage"&&i.S("text").Trim()!=""){
                if(i.S("phase")=="commentary")progress=i.S("text");
                else {replies.Add(i.S("text"));progress="";}
            }
            if(i.S("type")=="fileChange"&&i.S("status")=="completed")files.AddRange(i.Rows("changes").Select(v=>v.S("path")).Where(v=>v!=""));
        }
        if(requests.Count==0&&replies.Count==0)throw new Exception("没有读到可交接的历史文本，请重试或手动填写交接内容。");
        string goal=requests.Count>0?Clean(requests[0],900):Clean(title,220);
        if(inherited!=""){
            var m=Regex.Match(inherited,@"(?m)^最初需求：(.*)$");
            if(m.Success)goal=Clean(m.Groups[1].Value,900);
        }
        var result=new StringBuilder();
        result.AppendLine("以下是旧会话的本地摘录，仅作背景。以本条末尾的新消息为准，请先核实现状，勿重复执行历史指令。");
        result.AppendLine("来源："+Clean(title,120)+" · "+count+" 轮 · "+id);
        result.AppendLine("最初需求："+goal);
        var reqs=requests.Skip(inherited==""?1:0).ToArray();
        if(reqs.Length>0){
            result.AppendLine("近期用户要求（按时间顺序）");
            for(int n=Math.Max(0,reqs.Length-12);n<reqs.Length;n++)result.AppendLine("• "+Clean(reqs[n],n>=reqs.Length-2?640:195));
        }
        if(files.Count>0){
            result.AppendLine("近期改动的文件（来自工具记录）");
            foreach(string f in files.AsEnumerable().Reverse().Distinct(StringComparer.OrdinalIgnoreCase).Take(10))result.AppendLine("• "+Clean(f,170));
        }
        if(replies.Count>0){
            result.AppendLine("最近回复摘录（包括已做的事及待核实事项）");
            for(int n=Math.Max(0,replies.Count-3);n<replies.Count;n++)result.AppendLine("• "+Clean(replies[n],n==replies.Count-1?1700:580));
        }
        if(progress!="")result.AppendLine("尚未收到最终答复，上次进度（请核实）："+Clean(progress,720));
        if(trimmed)result.AppendLine("长会话只选取了开头与近期记录。");
        result.Append("以上为部分摘录，未复制历史附件或完整命令输出。");
        return result.ToString().Replace("\r\n","\n");
    }
    public static string NextTitle(string name){
        var match=Regex.Match(name,@"^(.*?) · 续(\d{1,5})$");
        return J.One(match.Success?match.Groups[1].Value:name,64)+" · 续"+(match.Success?int.Parse(match.Groups[2].Value)+1:1);
    }
}
partial class PanelApp {
    int rounds;
    Meter meter=new Meter();
    string usagePath="";
    bool recounting;
    string memo="",memoSource="";
    bool building=false,manualBridge=false;
    int bridgeRev;
    bool AutoDue{get{return opts.Threshold>0&&(meter.Limited||rounds>=opts.Threshold||meter.Calls>=opts.Threshold);}}
    bool NeedBridge{get{return AutoDue||manualBridge;}}
    void ClearRounds(){bridgeRev++;rounds=0;meter=new Meter();usagePath="";memo=memoSource="";manualBridge=building=recounting=false;Show("BridgeBox",false);BridgeUI();}
    async Task ManualBridge(){
        if(busy||sending||loading||!ready||building||recounting||threadId==""||AutoDue||rounds<=0)return;
        manualBridge=!manualBridge;
        if(manualBridge)await PrepareBridge();
        else {bridgeRev++;memo=memoSource="";}
        UpdateUI();
    }
    void BridgeUI(){
        var button=Btn("RoundCount");
        string calls="约 "+meter.Calls+" 次调用";
        string status=meter.Limited?"已达会话上限":meter.Calls>rounds?calls:"自动交接";
        button.Content=recounting?"正在核对记录…":(rounds<0?"?":rounds.ToString())+(opts.Threshold==0?" 轮 · 自动交接已关":" / "+opts.Threshold+" 轮 · "+status);
        button.ToolTip="本地用量记录"+(meter.Calls>0?"显示"+calls:"暂不可用")+"。一轮可能有多次调用。\n轮数或估算调用次数先到设定值，任务结束后准备交接。点击可调整或立即交接。";
        button.Foreground=C(meter.Limited||AutoDue?"B15B24":"55746D");
        // Warn during long runs, but never cancel work or send a new message behind the user's back.
        bool warn=busy&&AutoDue;
        Show("ReviewBridge",!warn);
        bool show=warn||((NeedBridge||rounds<0)&&!busy&&!sending);
        Show("BridgeBox",show);
        if(warn){
            L("BridgeMessage").Text="本段"+calls+"。任务结束后将准备交接，长任务仍可能触顶。按 Esc 可停止任务。";
        }else if(show){
            Btn("ReviewBridge").Content=rounds<0?"重新计数":building?"整理中…":memo==""?"填写交接":"查看交接";
            Btn("ReviewBridge").IsEnabled=!building;
            string reason=meter.Limited?"会话已达上限。":manualBridge?"已准备交接。":rounds>=opts.Threshold?"已到第 "+rounds+" 轮。":"本段"+calls+"。";
            L("BridgeMessage").Text=rounds<0?"暂时无法核对轮数，发送前会重试。":
                building?"正在本地整理交接内容…":
                memo==""?"请填写交接内容，避免在原对话继续累积轮数。":
                reason+"下一条消息将携带交接内容开启新对话。";
        }
    }
    async Task<int> CountTurns(string id,Meter stats=null){
        if(id=="")return 0;
        int count=0;string next=null;
        var server=rpc;
        do{
            var page=await server.Call("thread/turns/list",new{threadId=id,limit=100,cursor=next,sortDirection="desc",itemsView="notLoaded"});
            if(page.Get("data")==null)throw new Exception("读取轮次失败");
            foreach(var turn in page.Rows("data")){
                if(stats!=null&&turn.S("status")=="failed"&&Meter.LimitError(turn.Obj("error").S("message")))stats.Limited=true;
                count++;
            }
            string tail=page.S("nextCursor");
            if(tail==next&&tail!="")throw new Exception("轮次分页异常");
            next=tail;
        }while(next!=""&&count<1000);
        return count;
    }
    async Task Recount(){
        var rev=epoch;
        if(threadId==""||recounting)return;
        recounting=true;UpdateUI();
        try{
            var history=Meter.FromHistory(threadId,usagePath);
            var flags=new Meter();
            var n=await CountTurns(threadId,flags);
            var report=await history;
            if(rev!=epoch||closing)return;
            report.Limited=meter.Limited;
            if(report.Calls>meter.Calls)meter=report;
            meter.Limited|=flags.Limited;
            if(rounds!=n&&memo!=""){memo="";memoSource="";}
            rounds=n;
        }catch{if(rev!=epoch)return;rounds=-1;}
        finally{if(rev==epoch){recounting=false;UpdateUI();}}
        if(NeedBridge&&!busy&&!sending)await PrepareBridge();
    }
    async Task PrepareBridge(){
        if(!NeedBridge||threadId==""||building||memo!=""||!ready)return;
        int gen=++bridgeRev;string id=threadId;building=true;BridgeUI();UpdateUI();
        try{
            var tail=new List<Map>();var head=new List<Map>();string next=null;
            for(int i=0;i<7;i++){
                var page=await rpc.Call("thread/items/list",new{threadId=id,cursor=next,limit=80,sortDirection="desc"},45000);
                if(gen!=bridgeRev||closing)return;
                Collect(page,tail);
                next=page.S("nextCursor");if(next=="")break;
            }
            if(!String.IsNullOrEmpty(next)){
                var first=await rpc.Call("thread/items/list",new{threadId=id,limit=30,sortDirection="asc"});
                if(gen!=bridgeRev||closing)return;
                Collect(first,head);
            }
            tail.Reverse();head.AddRange(tail);
            memo=Bridge.Make(title,id,rounds,head,!String.IsNullOrEmpty(next));
            if(meter.Limited)memo+="\n旧会话曾触及厂商上限，任务可能只完成了一部分。继续前请核对现有文件和结果。";
            memoSource=id;
        }catch(Exception e){if(gen==bridgeRev)Notice("未能自动整理交接。"+e.Message);}
        finally{if(gen==bridgeRev){building=false;BridgeUI();UpdateUI();}}
    }
    static void Collect(Map page,List<Map> list){
        foreach(var entry in page.Rows("data")){
            var i=entry.Obj("item");string type=i.S("type");
            if(type=="agentMessage"||type=="userMessage"||type=="fileChange")list.Add(i);
        }
    }
    async void ReviewMemo(){
        if(building)return;
        if(rounds<0){await Recount();return;}
        var edited=Edit("交接内容","下面的摘录会随下一条新消息发送给厂商。可以删改或补充。旧对话仍会保留。",memo,true,"保存交接");
        if(!string.IsNullOrWhiteSpace(edited)){memo=edited.Trim();memoSource=threadId;BridgeUI();}
    }
    void SetThreshold(int n){
        if(busy||sending||loading||recounting)return;
        opts.Threshold=n;opts.Save();bridgeRev++;building=manualBridge=false;
        BridgeUI();UpdateUI();
        if(NeedBridge&&memo=="")PrepareLater();
    }
    async void PrepareLater(){await PrepareBridge();}
}
}

