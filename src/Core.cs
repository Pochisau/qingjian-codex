using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Threading;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace QingJian {
sealed class RpcException : Exception {
    public readonly string Code;
    public readonly string Info;
    public RpcException(string message,string code,string info):base(message){Code=code??"";Info=info??"";}
}
static class J {
    public static JavaScriptSerializer Serializer() {return new JavaScriptSerializer{MaxJsonLength=134217728,RecursionLimit=180};}
    public static string Json(object v){return Serializer().Serialize(v);}
    public static Map Parse(string s){return Serializer().DeserializeObject(s) as Map;}
    public static object Get(this Map m,string k){object v;return m!=null&&m.TryGetValue(k,out v)?v:null;}
    public static Map Obj(this Map m,string k){return m.Get(k) as Map;}
    public static string S(this Map m,string k,string d=""){return Convert.ToString(m.Get(k)??d);}
    public static long N(this Map m,string k){long n;return long.TryParse(m.S(k),out n)?n:0;}
    public static bool B(this Map m,string k){return true.Equals(m.Get(k));}
    public static IEnumerable<object> Arr(this Map m,string k){return (m.Get(k) as object[])??new object[0];}
    public static IEnumerable<Map> Rows(this Map m,string k){return m.Arr(k).OfType<Map>();}
    public static string One(string s,int n=80){return Cut(Regex.Replace((s??"").Trim(),@"\s+"," "),n);}
    public static string Cut(string s,int n){if(String.IsNullOrEmpty(s))return "";if(s.Length<=n)return s;return s.Substring(0,char.IsHighSurrogate(s[n-1])?n-1:n)+"…";}
    public static string Safe(string s) {
        s=Regex.Replace(Cut(s,3500),@"(?i)\b(?:sk-[\w-]{6,}|bearer\s+[\w./+=-]+)","[已隐藏]");
        return Regex.Replace(s,@"(?i)(api[-_]?key|authorization|access_token|experimental_bearer_token)([\s""'=:\]]+)([^""'\s,}]+)","$1$2[已隐藏]");
    }
    public static string Clean(string s){return (s??"").Replace("\0","").Trim();}
    public static DateTime Date(long secs){try{return new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(secs).ToLocalTime();}catch{return DateTime.MinValue;}}
    public static string DirName(string s){try{string leaf=Path.GetFileName(s.TrimEnd('\\','/'));return String.IsNullOrEmpty(leaf)?s:leaf;}catch{return s;}}
    public static bool Same(string a,string b){
        if(String.IsNullOrWhiteSpace(a)||String.IsNullOrWhiteSpace(b))return false;
        try{return String.Equals(Path.GetFullPath(a).TrimEnd('\\'),Path.GetFullPath(b).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);}catch{return false;}
    }
}
static class Paths {
    static string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static string User=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string Env(string name){
        var value=Environment.GetEnvironmentVariable(name);
        return String.IsNullOrWhiteSpace(value)?null:value.Trim();
    }
    public static string Vendor=Env("QINGJIAN_CODEX_HOME")??Path.Combine(User,".codex-pirten");
    public static string Data=Env("QINGJIAN_DATA_DIR")??Path.Combine(Local,"QingJian","pirten");
    public static string Tool=Env("QINGJIAN_VENDOR_TOOL_DIR")??Path.Combine(User,"CodexVendorTool");
    public static string Initial=Env("QINGJIAN_INITIAL_DIR")??Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
    public static string Cli(){
        var explicitCli=Env("QINGJIAN_CODEX_CLI");
        if(explicitCli!=null){
            if(File.Exists(explicitCli))return explicitCli;
            throw new Exception("环境变量 QINGJIAN_CODEX_CLI 指向的文件不存在。");
        }
        string[] options={Path.Combine(Local,@"Programs\OpenAI\Codex\bin\codex.exe"),Path.Combine(Tool,@"codex\codex.exe"),Path.Combine(Tool,@"codex\bin\codex.exe")};
        var path=options.FirstOrDefault(File.Exists);
        if(path==null)throw new Exception("找不到 Codex CLI。请先用 Codex Vendor 工具完成安装。");
        return path;
    }
    public static void CheckHome(){
        if(!Directory.Exists(Vendor)||!File.Exists(Path.Combine(Vendor,"config.toml")))throw new Exception("厂商目录没有配置，请先在 Codex Vendor 工具中保存配置，再点重新连接。");
        if((File.GetAttributes(Vendor)&FileAttributes.ReparsePoint)!=0)throw new Exception("厂商目录是重定向目录。为了保持隔离，已取消连接。");
    }
}
class Options {
    public string Cwd;
    public List<string> Recent=new List<string>();
    public bool CtrlEnter;
    public bool Animations=true;
    public int Threshold=78;
    public double Width=1170,Height=790;
    public string FilePath {get{return Path.Combine(Paths.Data,"window.json");}}
    public void Load(){
        try{
            var pref=J.Parse(File.ReadAllText(FilePath));
            CtrlEnter=pref.B("ctrlEnter");
            if(pref.ContainsKey("animations"))Animations=pref.B("animations");
            if(pref.ContainsKey("threshold")&&new long[]{0,78,79,80}.Contains(pref.N("threshold")))Threshold=(int)pref.N("threshold");
            if(pref.N("width")>=820&&pref.N("height")>=580){Width=pref.N("width"); Height=pref.N("height");}
            Recent.AddRange(pref.Arr("recent").OfType<string>());
            Cwd=pref.S("cwd");
        }catch{}
        try{
            var tool=J.Parse(File.ReadAllText(Path.Combine(Paths.Tool,"presets.json")));
            if(!Directory.Exists(Cwd))Cwd=tool.S("lastDir");
            Recent.AddRange(tool.Arr("slots").OfType<string>());
        }catch{}
        if(!Directory.Exists(Cwd))Cwd=Directory.Exists(Paths.Initial)?Paths.Initial:Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        Remember(Cwd);
    }
    public void Remember(string path){
        Cwd=path; Recent.Insert(0,path);
        Recent=Recent.Where(t=>!string.IsNullOrWhiteSpace(t)).Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToList();
    }
    public void Save(){
        try{Directory.CreateDirectory(Paths.Data);File.WriteAllText(FilePath,J.Json(new{cwd=Cwd,recent=Recent,ctrlEnter=CtrlEnter,animations=Animations,threshold=Threshold,width=(int)Width,height=(int)Height}),new UTF8Encoding(false));}catch{}
    }
}
class Rpc : IDisposable {
    Process child;
    readonly Dispatcher ui;
    readonly object gate=new object();
    readonly ConcurrentDictionary<string,TaskCompletionSource<Map>> pending=new ConcurrentDictionary<string,TaskCompletionSource<Map>>();
    int next;
    volatile bool closed,failed;
    public Action<string,Map,object> Incoming;
    public Action<string> Down;
    public string Model="",Effort="",Provider="",Version="",SandboxStatus="unknown";
    public Rpc(Dispatcher d){ui=d;}
    public async Task Connect(string cwd){
        Paths.CheckHome();
        string exe=Paths.Cli();
        var si=new ProcessStartInfo(exe,"--no-daemon app-server --stdio"){
            WorkingDirectory=cwd, UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=new UTF8Encoding(false),StandardErrorEncoding=new UTF8Encoding(false)
        };
        foreach(string name in new[]{"CODEX_THREAD_ID","CODEX_SESSION_ID","CODEX_TOOL_CALL_ID","CODEX_CI","CODEX_PERMISSION_PROFILE","CODEX_VERSION","OPENAI_API_KEY","CODEX_API_KEY","OPENAI_BASE_URL","CODEX_APP_SERVER_URL","CODEX_REMOTE"})si.EnvironmentVariables.Remove(name);
        si.EnvironmentVariables["CODEX_HOME"]=Paths.Vendor;
        child=Process.Start(si);
        child.BeginErrorReadLine();
        writer=new StreamWriter(child.StandardInput.BaseStream,new UTF8Encoding(false)){AutoFlush=true,NewLine="\n"};
        var reader=new Thread(Read){IsBackground=true,Name="QingJian.Rpc"};reader.Start();
        var init=await Call("initialize",new{clientInfo=new{name="qingjian",title="青笺",version="1.3.0"},capabilities=new{experimentalApi=false,requestAttestation=false}});
        if(!J.Same(init.S("codexHome"),Paths.Vendor))throw new Exception("Codex 返回的配置目录与厂商目录不符，连接已停止。");
        Version=J.One(init.S("userAgent"),120);
        Send(new{method="initialized",@params=new{}});
        var config=(await Call("config/read",new{includeLayers=false})).Obj("config");
        Model=config.S("model"); Effort=config.S("model_reasoning_effort");Provider=config.S("model_provider");
        if(String.IsNullOrWhiteSpace(Provider)||String.IsNullOrWhiteSpace(Model)||Provider=="openai")
            throw new Exception("没有识别到独立厂商和模型，已停止连接。请在 Codex Vendor 工具中检查当前厂商配置。");
        try{SandboxStatus=(await Call("windowsSandbox/readiness",null,8000)).S("status","unknown");}catch{}
    }
    StreamWriter writer;
    void Send(object payload){
        string line=J.Json(payload);
        lock(gate){if(closed||failed||writer==null)throw new IOException("Codex 连接已关闭。");writer.WriteLine(line);}
    }
    public async Task<Map> Call(string method,object p,int timeout=25000){
        int n=Interlocked.Increment(ref next);
        var tcs=new TaskCompletionSource<Map>(TaskCreationOptions.RunContinuationsAsynchronously);
        pending[n.ToString()]=tcs;
        try{
            Send(new{id=n,method=method,@params=p});
            using(var cancel=new CancellationTokenSource()){
                if(await Task.WhenAny(tcs.Task,Task.Delay(timeout,cancel.Token))!=tcs.Task)
                    throw new TimeoutException("等待 Codex 响应超时（"+method+"）。请刷新会话，确认执行状态后再试。");
                cancel.Cancel();
                return await tcs.Task;
            }
        }finally{TaskCompletionSource<Map> tmp; pending.TryRemove(n.ToString(),out tmp);}
    }
    public void Respond(object id,object result){
        try{if(result==null)Send(new{id=id,error=new{code=-32601,message="Unsupported client request"}});else Send(new{id=id,result=result});}
        catch(Exception e){Fail(e.Message);}
    }
    void Read(){
        try{
            string line;
            while(!closed&&(line=child.StandardOutput.ReadLine())!=null){
                if(String.IsNullOrWhiteSpace(line))continue;
                Map r=J.Parse(line);
                string method=r.S("method");object id=r.Get("id");
                if(method.Length>0){
                    if(id==null&&!(method=="error"||method=="turn/started"||method=="turn/completed"||method=="turn/plan/updated"||method=="item/started"||method=="item/completed"||method=="item/agentMessage/delta"||method=="thread/name/updated"||method=="model/rerouted"||method=="serverRequest/resolved"||method=="thread/tokenUsage/updated"))continue;
                    var p=r.Obj("params")??new Map();
                    ui.BeginInvoke(new Action(()=>{if(!closed&&Incoming!=null)Incoming(method,p,id);}));
                }else if(id!=null){
                    TaskCompletionSource<Map> src;
                    if(pending.TryRemove(id.ToString(),out src)){
                        if(r.Obj("error")!=null){
                            var error=r.Obj("error");
                            object infoValue=error.Get("codexErrorInfo");
                            string info=infoValue is Map?J.Json(infoValue):Convert.ToString(infoValue??"");
                            src.TrySetException(new RpcException(J.Safe(error.S("message","Codex 请求失败")),error.S("code"),info));
                        }
                        else src.TrySetResult(r.Obj("result")??new Map());
                    }
                }
            }
            Fail("Codex 连接已断开，请重新连接。");
        }catch(Exception e){Fail("Codex 连接异常。"+J.Safe(e.Message));}
    }
    void Fail(string message){
        if(closed||failed)return;
        failed=true;
        foreach(var src in pending.Values)src.TrySetException(new IOException(message));
        if(!ui.HasShutdownStarted)ui.BeginInvoke(new Action(()=>{if(!closed&&Down!=null)Down(message);}));
    }
    public void Dispose(){
        closed=true;
        foreach(var src in pending.Values)src.TrySetCanceled();
        lock(gate){try{if(writer!=null)writer.Close();}catch{}}
        var proc=child;if(proc==null)return;
        try{proc.StandardInput.Close();}catch{}
        ThreadPool.QueueUserWorkItem(_=>{try{if(!proc.WaitForExit(5000))proc.Kill();proc.Dispose();}catch{}});
    }
}
}
