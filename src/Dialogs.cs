using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace QingJian {
partial class PanelApp {
    readonly Dictionary<string,Window> requests=new Dictionary<string,Window>();
    string PickFolder(){
        using(var dlg=new System.Windows.Forms.FolderBrowserDialog{Description="选择新的工作目录",SelectedPath=cwd,ShowNewFolderButton=true,RootFolder=Environment.SpecialFolder.Desktop}){
            return dlg.ShowDialog()==System.Windows.Forms.DialogResult.OK?dlg.SelectedPath:null;
        }
    }
    Window Prompt(string title,string description,FrameworkElement content,string ok,string cancel,bool focusOk){
        var dialog=new Window{Owner=win,Title=title,Icon=win.Icon,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=Math.Min(Math.Max(538,win.ActualWidth*.6),780),SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,FontSize=14,FontFamily=Chinese,Foreground=C("203533"),Background=C("FFFFFF")};
        theme.Attach(dialog);
        var body=new StackPanel{Margin=new Thickness(23,19,23,19)};
        body.Children.Add(new TextBlock{Text=title,FontWeight=FontWeights.SemiBold,FontSize=19});
        body.Children.Add(new TextBlock{Text=description,TextWrapping=TextWrapping.Wrap,Foreground=C("56706A"),Margin=new Thickness(0,8,0,15),MaxHeight=115});
        body.Children.Add(content);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,18,0,0)};
        var back=new Button{Content=cancel,IsCancel=true,MinWidth=84,Padding=new Thickness(17,8,17,8),Background=theme.Wash,Style=(Style)win.FindResource(typeof(Button))};
        var go=new Button{Content=ok,IsDefault=focusOk,MinWidth=92,Foreground=theme.OnAccent,Background=theme.Accent,BorderBrush=theme.Edge,BorderThickness=new Thickness(1),Padding=back.Padding,Margin=new Thickness(9,0,0,0),Style=back.Style};
        go.Click+=delegate{dialog.DialogResult=true;};
        actions.Children.Add(back);actions.Children.Add(go);body.Children.Add(actions);dialog.Content=body;
        if(!focusOk)dialog.Loaded+=delegate{back.Focus();};
        return dialog;
    }
    TextBox Field(string text,bool multiline){
        return new TextBox{Text=text,TextWrapping=TextWrapping.Wrap,AcceptsReturn=multiline,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxLength=multiline?30000:256,
            Padding=new Thickness(10),BorderThickness=new Thickness(1),BorderBrush=theme.Line,FontSize=14,Foreground=C("233936"),Background=C("FBFDFC"),Height=multiline?Math.Min(357,SystemParameters.WorkArea.Height*.42):43};
    }
    string Edit(string title,string hint,string initial,bool multiline,string ok){
        var field=Field(initial,multiline);
        var popup=Prompt(title,hint,field,ok,"取消",!multiline);
        popup.Loaded+=delegate{field.Focus();if(!multiline)field.SelectAll();};
        return popup.ShowDialog()==true?field.Text:null;
    }
    void CloseRequest(string id){Window w;if(requests.TryGetValue(id,out w)){requests.Remove(id);w.Close();}}
    void CloseAllRequests(){foreach(var k in requests.Keys.ToArray())CloseRequest(k);}
    bool Ask(object id,Window w){
        string key=id.ToString();requests[key]=w;
        try{bool yes=w.ShowDialog()==true;return requests.ContainsKey(key)&&yes&&busy&&!closing;}
        finally{requests.Remove(key);}
    }
    object Questions(object id,Map p){
        var body=new StackPanel();var answers=new Dictionary<string,Func<string>>();
        foreach(var q in p.Rows("questions")){
            var section=new StackPanel{Margin=new Thickness(0,3,0,14)};
            section.Children.Add(new TextBlock{Text=q.S("question"),TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)});
            if(q.B("isSecret")){
                section.Children.Add(new TextBlock{Text="请勿在对话中提交密码或密钥。",Foreground=C("AC5531")});
                answers[q.S("id")]=()=>"";body.Children.Add(section);continue;
            }
            var options=new List<RadioButton>();var custom=Field("",false);
            foreach(var opt in q.Rows("options")){
                var rb=new RadioButton{Tag=opt.S("label"),Margin=new Thickness(2,5,0,6),Content=new TextBlock{Text=opt.S("label")+"   "+opt.S("description"),TextWrapping=TextWrapping.Wrap,MaxWidth=420}};
                options.Add(rb);section.Children.Add(rb);
            }
            section.Children.Add(custom);body.Children.Add(section);
            answers[q.S("id")]=()=>custom.Text.Trim().Length>0?custom.Text:Convert.ToString(options.Where(b=>b.IsChecked==true).Select(b=>b.Tag).FirstOrDefault());
        }
        var dialog=Prompt("Codex 需要你的补充","可以选择建议项，或直接输入你的回答。",new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=365},"提交","跳过",false);
        bool ok=Ask(id,dialog);
        var values=new Map();
        foreach(var pair in answers){string s=ok?pair.Value():"";values[pair.Key]=new{answers=s==""?new string[0]:new[]{s}};}
        return new{answers=values};
    }
    void OnRequest(string method,Map p,object id){
        var server=rpc;
        object result=null;
        try{
            bool valid=busy&&p.S("threadId")==threadId&&threadId!=""&&(turnId==""||p.S("turnId")==""||p.S("turnId")==turnId);
            if(method=="item/tool/requestUserInput"){result=valid?Questions(id,p):(object)new{answers=new{}};return;}
            if(method=="mcpServer/elicitation/request"){result=new{action="decline",content=(object)null,_meta=(object)null};Notice("外部工具请求了交互式表单，当前版本已拒绝该请求。");return;}
            if(method=="execCommandApproval"||method=="applyPatchApproval"){result=new{decision="abort"};return;}
            bool file=method=="item/fileChange/requestApproval",permission=method=="item/permissions/requestApproval";
            if(!file&&!permission&&method!="item/commandExecution/requestApproval")return;
            string details="";
            if(file){
                string diff;approvalDetails.TryGetValue(p.S("itemId"),out diff);
                details=(p.S("grantRoot")!=""?"写入目录授权，可能持续到会话结束\n"+p.S("grantRoot")+"\n":"")+diff;
            }else if(permission)details=J.Json(p.Get("permissions"));
            else{
                details=p.S("command");
                if(p.Obj("networkApprovalContext")!=null)details+="\n网络目标  "+J.Json(p.Get("networkApprovalContext"));
                if(p.S("kind","command")!="command")details=p.S("kind")+"\n"+details;
            }
            bool ok=false;
            if(valid&&!string.IsNullOrWhiteSpace(details)){
                string heading=file?"确认文件改动":permission?"本轮申请额外权限":"确认执行命令";
                string message=J.Safe(p.S("reason","请核对下面的操作。"));
                string all="目录  "+p.S("cwd",cwd)+"\n\n"+details;
                var field=Field(all,true);field.IsReadOnly=true;field.FontFamily=new System.Windows.Media.FontFamily("Consolas, Microsoft YaHei UI");
                SetProgress("等待你的确认…");
                var w=Prompt(heading,message,field,permission?"本轮允许":file&&p.S("grantRoot")!=""?"允许写入":"允许一次","拒绝",false);
                ok=Ask(id,w);if(busy)SetProgress(ok?"已确认，正在继续…":"已拒绝，正在继续…");
            }else if(valid)Notice("收到缺少操作详情的授权请求，已拒绝。");
            if(permission)result=new{permissions=ok?p.Obj("permissions"):new Map(),scope="turn"};
            else result=new{decision=ok?"accept":"decline"};
        }catch(Exception e){Notice("无法处理确认请求。"+e.Message);}
        finally{if(ready&&rpc==server)server.Respond(id,result);}
    }
}
}

