using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace QingJian {
// One user turn can contain many model responses. Usage is a local estimate.
sealed class Meter {
    public int Calls;
    public bool Limited;
    long lastTotal;
    public bool Observe(long total){
        if(total<=0||total==lastTotal)return false;
        lastTotal=total;
        Calls++;
        return true;
    }
    public static bool LimitError(string text){
        return Regex.IsMatch(J.Cut(text,3500),@"(?:本|当前|该)?会话.{0,40}(?:已达|达到|超过|用尽).{0,20}(?:上限|限制)|(?:会话|对话).{0,25}(?:调用|轮数|轮次).{0,20}上限.{0,20}新开|(?:conversation|thread|session).{0,45}(?:turn|call|request)s?.{0,20}limit.{0,20}(?:exceeded|reached)",RegexOptions.IgnoreCase);
    }
    public static Task<Meter> FromHistory(string id,string path){
        return Task.Run(()=>ReadHistory(id,path));
    }
    static Meter ReadHistory(string id,string path){
        var result=new Meter();
        try{
            Guid key;
            if(String.IsNullOrEmpty(path)||!Guid.TryParseExact(id,"D",out key))return result;
            // Only accept the local rollout for this thread in the selected Vendor home.
            var root=Path.GetFullPath(Path.Combine(Paths.Vendor,"sessions"));
            if(!Path.IsPathRooted(path)||path.StartsWith(@"\\")||path.IndexOf(':',2)>=0)return result;
            var file=new FileInfo(path);
            if(!file.FullName.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||
               !file.Name.StartsWith("rollout-")||!file.Name.EndsWith("-"+id+".jsonl",StringComparison.OrdinalIgnoreCase)||
               !file.Exists||(file.Attributes&FileAttributes.ReparsePoint)!=0)return result;
            for(var dir=file.Directory;dir!=null;dir=dir.Parent){
                if((dir.Attributes&FileAttributes.ReparsePoint)!=0)return result;
                if(J.Same(dir.FullName,root))break;
            }
            using(var stream=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.SequentialScan)){
                // Bound memory even when the same file contains very large image records.
                var block=new byte[65536];var line=new byte[16384];int used=0;
                long left=stream.Length;
                while(left>0&&result.Calls<100){
                    int n=stream.Read(block,0,(int)Math.Min(left,block.Length));
                    if(n==0)break;
                    left-=n;
                    for(int start=0;start<n;){
                        int end=Array.IndexOf(block,(byte)10,start,n-start);
                        int size=(end<0?n:end)-start;
                        if(used+size<=line.Length){
                            Buffer.BlockCopy(block,start,line,used,size);used+=size;
                        }else used=line.Length+1;
                        if(end<0)break;
                        if(used>0&&used<=line.Length)result.ReadUsage(line,used);
                        used=0;start=end+1;
                    }
                }
            }
        }catch(Exception){/* Missing or changed local history format: use live reports and turns. */}
        return result;
    }
    void ReadUsage(byte[] line,int size){
        if(Encoding.UTF8.GetString(line,0,Math.Min(256,size)).IndexOf("\"token_count\"",StringComparison.Ordinal)<0)return;
        try{
            var record=J.Parse(Encoding.UTF8.GetString(line,0,size));
            var p=record.Obj("payload");
            if(record.S("type")=="event_msg"&&p.S("type")=="token_count")
                Observe(p.Obj("info").Obj("total_token_usage").N("total_tokens"));
        }catch(ArgumentException){}catch(InvalidOperationException){}
    }
}
}
