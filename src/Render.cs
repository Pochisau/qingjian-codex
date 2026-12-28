using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace QingJian {
partial class PanelApp {
    bool follow=true;
    void Tail(bool force=false){
        if(force)follow=true;
        if(follow)win.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{if(follow&&!closing)scroll.ScrollToEnd();}));
    }
    TextBlock Note(string text,bool bad=false){
        return new TextBlock{Text=J.Cut(text,800),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4,8,3,10),FontSize=13,Foreground=C(bad?"AC4939":"677F7A"),ToolTip=J.Cut(text,3000)};
    }
    Button CopyBtn(string text,string tip="复制消息"){
        var b=new Button{Style=(Style)win.FindResource("Icon"),Content="\uE8C8",Width=26,Height=23,FontSize=12,ToolTip=tip,Foreground=C("78918A")};
        b.Click+=async delegate{Copy(text);b.Content="\uE73E";await System.Threading.Tasks.Task.Delay(1350);b.Content="\uE8C8";};return b;
    }
    FrameworkElement TransferNote(string memo){
        var bar=new Border{Background=theme.Wash,CornerRadius=new CornerRadius(10),Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,4,0,11)};
        var row=new DockPanel();bar.Child=row;
        var button=SmallBtn("查看摘录");button.Foreground=theme.Text;DockPanel.SetDock(button,Dock.Right);
        button.Click+=delegate{Details("收到的交接内容",memo);};
        row.Children.Add(button);
        row.Children.Add(new TextBlock{Text="已从上一段对话交接",VerticalAlignment=VerticalAlignment.Center,Foreground=theme.Deep,FontSize=13});
        return bar;
    }
    void Details(string name,string text){
        var box=Field(text,true);box.IsReadOnly=true;
        var view=Prompt(name,"可选择文字复制。",box,"复制全部","关闭",false);
        if(view.ShowDialog()==true)Copy(text);
    }
    FrameworkElement UserBubble(string text,List<string> files){return UserBubble(text,files,null);}
    FrameworkElement UserBubble(string text,List<string> files,TextBlock status){
        var shell=new Grid{Margin=new Thickness(0,12,0,16)};
        shell.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        shell.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var wrap=new StackPanel{HorizontalAlignment=HorizontalAlignment.Right};
        wrap.SetBinding(FrameworkElement.MaxWidthProperty,new System.Windows.Data.Binding("ActualWidth"){Source=W<Grid>("MainPanel"),Converter=new WidthLimit()});
        var block=new Border{CornerRadius=new CornerRadius(15,15,3,15),Background=theme.Tint,Padding=new Thickness(16,11,16,11),Child=wrap};
        Grid.SetColumn(block,1);shell.Children.Add(block);
        foreach(string f in files){
            var source=f.StartsWith("[")||!IsImage(f)||!Path.IsPathRooted(f)||f.StartsWith(@"\\")?null:Thumbnail(f,400);
            if(source!=null)wrap.Children.Add(new Image{Source=source,MaxWidth=245,MaxHeight=145,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(1,0,1,6)});
            else wrap.Children.Add(new TextBlock{Text="◇  "+J.DirName(f),TextWrapping=TextWrapping.Wrap,FontSize=13,Foreground=theme.Deep,Margin=new Thickness(0,2,0,4),ToolTip=f});
        }
        if(!string.IsNullOrWhiteSpace(text)){
            var msg=new TextBox{Text=text.Trim(),IsReadOnly=true,IsReadOnlyCaretVisible=false,TextWrapping=TextWrapping.Wrap,FontSize=15,Padding=new Thickness(0),VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,MinWidth=15,Foreground=theme.Deep};
            WrapWheel(msg);wrap.Children.Add(msg);
            var button=CopyBtn(text);button.Margin=new Thickness(0,0,7,0);button.HorizontalAlignment=HorizontalAlignment.Right;button.VerticalAlignment=VerticalAlignment.Center;
            button.Opacity=0;shell.MouseEnter+=delegate{button.Opacity=1;};shell.MouseLeave+=delegate{button.Opacity=0;};
            shell.Children.Add(button);
        }
        if(status!=null)wrap.Children.Add(status);
        return shell;
    }
    class WidthLimit : System.Windows.Data.IValueConverter {
        public object Convert(object v,Type t,object p,System.Globalization.CultureInfo c){return Math.Min(645,Math.Max(240,(double)v*.72));}
        public object ConvertBack(object v,Type t,object p,System.Globalization.CultureInfo c){return DependencyProperty.UnsetValue;}
    }
    void WrapWheel(UIElement e){
        e.PreviewMouseWheel+=(s,args)=>{scroll.ScrollToVerticalOffset(scroll.VerticalOffset-args.Delta*.72);args.Handled=true;};
    }
    static readonly Regex inline=new Regex(@"(\*\*[^*\n]{1,1500}\*\*|\x60[^\x60\n]{1,2000}\x60|\[[^\]\n]{1,320}\]\([^\)\n]{1,2100}\))",RegexOptions.Compiled);
    void PutText(Paragraph p,string text){
        int offset=0;
        foreach(Match match in inline.Matches(text)){
            if(match.Index>offset)p.Inlines.Add(new Run(text.Substring(offset,match.Index-offset)));
            string s=match.Value;
            if(s[0]=='*')p.Inlines.Add(new Bold(new Run(s.Substring(2,s.Length-4))));
            else if(s[0]==(char)96)p.Inlines.Add(new Run(s.Substring(1,s.Length-2)){FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),Foreground=theme.Deep,Background=theme.Wash});
            else{
                int end=s.IndexOf("](");string target=s.Substring(end+2,s.Length-end-3);
                var link=new Hyperlink(new Run(s.Substring(1,end-1))){Foreground=theme.Text,ToolTip=target};
                link.Click+=delegate{OpenLink(target);};p.Inlines.Add(link);
            }
            offset=match.Index+match.Length;
        }
        if(offset<text.Length)p.Inlines.Add(new Run(text.Substring(offset)));
    }
    void OpenLink(string address){
        try{
            Uri uri;
            if(Uri.TryCreate(address,UriKind.Absolute,out uri)&&(uri.Scheme=="https"||uri.Scheme=="http")){
                if(MessageBox.Show(win,"在浏览器中打开以下地址？\n\n"+address,"打开链接",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)Process.Start(new ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true});
                return;
            }
            string path=Uri.UnescapeDataString(address).Replace('/','\\');
            if(path.StartsWith("file:",StringComparison.OrdinalIgnoreCase)&&uri!=null&&uri.IsFile)path=uri.LocalPath;
            if(path.Length>=4&&path[0]=='\\'&&path[2]==':')path=path.Substring(1);
            path=Regex.Replace(path,@"(?:#L[0-9]+(?:C[0-9]+)?|:\d+(?::\d+)?)$","");
            path=Path.GetFullPath(Path.Combine(cwd,path));
            if(path.StartsWith(@"\\")||path.Contains("\""))throw new Exception("不能直接打开这个位置。");
            if(Directory.Exists(path))FolderOpen(path);
            else if(File.Exists(path))Process.Start(new ProcessStartInfo("explorer.exe","/select,\""+path+"\""){UseShellExecute=true});
            else Notice("找不到本地项目。"+path);
        }catch(Exception ex){Notice("无法打开链接。"+ex.Message);}
    }
    FrameworkElement Message(string content){
        string text=J.Clean(content).Replace("\r\n","\n");
        if(text.Length>62000){var field=Field(text,true);field.IsReadOnly=true;return field;}
        var doc=new FlowDocument{PagePadding=new Thickness(0),FontFamily=Chinese,FontSize=15,Foreground=C("233935"),LineHeight=24};
        string[] lines=text.Split('\n');
        for(int k=0;k<lines.Length;k++){
            string line=lines[k].TrimEnd();if(line=="")continue;
            if(line.TrimStart().StartsWith("~~~")||line.TrimStart().StartsWith(new string((char)96,3))){
                string mark=line.TrimStart().Substring(0,3);string lang=J.One(line.TrimStart().Substring(3),36);
                var code=new List<string>();
                while(++k<lines.Length&&!lines[k].TrimStart().StartsWith(mark))code.Add(lines[k]);
                var wrap=new StackPanel();var head=new DockPanel{Margin=new Thickness(1,0,0,5)};
                string raw=string.Join("\n",code);
                var copy=CopyBtn(raw,"复制代码");DockPanel.SetDock(copy,Dock.Right);head.Children.Add(copy);
                head.Children.Add(new TextBlock{Text=lang==""?"代码":lang,FontSize=12,Foreground=C("61837B"),VerticalAlignment=VerticalAlignment.Center});
                wrap.Children.Add(head);
                var body=new TextBox{Text=raw,IsReadOnly=true,Background=Brushes.Transparent,BorderThickness=new Thickness(0),TextWrapping=TextWrapping.Wrap,FontSize=14,FontFamily=new FontFamily("Consolas, Microsoft YaHei UI"),Foreground=theme.Deep};
                WrapWheel(body);wrap.Children.Add(body);
                doc.Blocks.Add(new BlockUIContainer(new Border{Background=theme.Wash,Padding=new Thickness(12,8,11,10),Child=wrap,CornerRadius=new CornerRadius(9)}){Margin=new Thickness(0,6,0,12)});
                continue;
            }
            if(line.TrimStart().StartsWith("|")&&k+1<lines.Length&&Regex.IsMatch(lines[k+1],@"^\s*\|\s*:?-{2,}")){
                var table=new Table{CellSpacing=1,Background=theme.Line,Margin=new Thickness(0,6,0,12)};
                var group=new TableRowGroup();table.RowGroups.Add(group);
                bool header=true;
                for(;k<lines.Length&&lines[k].TrimStart().StartsWith("|");k++){
                    var row=new TableRow{Background=header?theme.Tint:Brushes.White};
                    foreach(var col in lines[k].Trim().Trim('|').Split('|')){
                        var par=new Paragraph{FontWeight=header?FontWeights.SemiBold:FontWeights.Normal,FontSize=14,LineHeight=22,Margin=new Thickness(0)};
                        PutText(par,col.Trim());row.Cells.Add(new TableCell(par){Padding=new Thickness(7,5,7,5)});
                    }
                    group.Rows.Add(row);if(header)k++;header=false;
                }
                k--;doc.Blocks.Add(table);continue;
            }
            var p=new Paragraph{Margin=new Thickness(0,k>0&&lines[k-1].Trim()==""?6:0,0,4)};
            var heading=Regex.Match(line,@"^(#{1,5})\s+(.+)$");
            if(heading.Success){
                p.FontSize=heading.Groups[1].Value.Length<=2?19:16;p.LineHeight=p.FontSize+10;p.FontWeight=FontWeights.SemiBold;
                p.Margin=new Thickness(0,k>0?9:0,0,6);line=heading.Groups[2].Value;
            }else if(Regex.IsMatch(line,@"^\s*[-*]\s+")){
                p.Margin=new Thickness(16,0,0,3);p.TextIndent=-13;line="•  "+line.TrimStart().Substring(2);
            }else if(line.StartsWith("> ")){p.Foreground=C("617E78");p.Margin=new Thickness(12,3,0,7);line=line.Substring(2);}
            else if(line.Trim()=="---")continue;
            PutText(p,line);doc.Blocks.Add(p);
        }
        var box=new RichTextBox(doc){IsReadOnly=true,IsDocumentEnabled=true,IsReadOnlyCaretVisible=false,BorderThickness=new Thickness(0),Background=Brushes.Transparent,Padding=new Thickness(0),VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Focusable=true,SelectionBrush=theme.Selection};
        WrapWheel(box);return box;
    }

    class StreamNode{
        readonly PanelApp app;readonly StackPanel root=new StackPanel();readonly TextBlock writing;
        readonly DockPanel top=new DockPanel();
        StringBuilder text=new StringBuilder();bool dirty,done;
        public StreamNode(PanelApp owner,StackPanel pane){
            app=owner;root.Margin=new Thickness(2,11,2,14);
            top.Margin=new Thickness(0,0,0,7);top.LastChildFill=false;
            var avatar=new Image{Source=owner.avatar,Width=23,Height=23};
            owner.logoImages.Add(avatar);
            RenderOptions.SetBitmapScalingMode(avatar,BitmapScalingMode.HighQuality);
            top.Children.Add(avatar);
            top.Children.Add(new TextBlock{Text="Codex",FontSize=14,Foreground=owner.theme.Deep,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,7,1)});
            root.Children.Add(top);
            writing=new TextBlock{TextWrapping=TextWrapping.Wrap,LineHeight=24,FontSize=15,Text="…",Foreground=C("243C38")};
            root.Children.Add(writing);pane.Children.Add(root);
        }
        public void Append(string s){if(!done){text.Append(s);dirty=true;}}
        public void Flush(){if(!dirty||done)return;writing.Text=text.ToString();dirty=false;app.Tail();}
        public void End(string final){
            if(done)return;done=true;
            string value=string.IsNullOrEmpty(final)?text.ToString():final;
            if(value.Trim()==""){root.Visibility=Visibility.Collapsed;return;}
            root.Children.Remove(writing);
            top.Children.Add(app.CopyBtn(value));
            try{root.Children.Add(app.Message(value));}
            catch{writing.Text=value;root.Children.Add(writing);}
            text.Clear();
        }
    }
    StreamNode StreamFor(string id){
        StreamNode node;if(!itemsById.TryGetValue(id,out node)){node=new StreamNode(this,chat);itemsById[id]=node;Tail();}
        return node;
    }
    string Activity(Map item){
        switch(item.S("type")){
            case "commandExecution":
                var a=item.Rows("commandActions").FirstOrDefault();
                if(a.S("type")=="read")return "读取文件  "+a.S("name");
                if(a.S("type")=="search")return "搜索项目文件";
                if(a.S("type")=="listFiles")return "查看文件目录";
                return "运行命令";
            case "fileChange":return "修改文件  "+J.One(string.Join("、",item.Rows("changes").Select(x=>J.DirName(x.S("path")))),75);
            case "webSearch":return "网页搜索  "+J.One(item.S("query"),58);
            case "mcpToolCall":case "dynamicToolCall":return "调用工具  "+J.One(item.S("tool"),70);
            case "imageView":return "查看图片  "+J.DirName(item.S("path"));
            case "imageGeneration":return "生成图片";
            case "contextCompaction":return "整理上下文";
            case "plan":return "更新计划";
            default:return "";
        }
    }
    FrameworkElement ToolRow(Map item){
        string s=Activity(item);if(s=="")return null;
        bool failed=item.S("status")=="failed"||item.S("status")=="declined";
        string type=item.S("type");
        string details=type=="commandExecution"?J.Safe(item.S("command"))+"\n\n"+J.Safe(item.S("aggregatedOutput")):
            type=="fileChange"?J.Safe(string.Join("\n\n",item.Rows("changes").Select(x=>x.S("path")+"\n"+x.S("diff")))):J.Safe(item.S("text"));
        string caption=(failed?"×   ":item.S("status")=="inProgress"?"·   ":"✓   ")+s;
        if(type=="commandExecution"&&item.N("durationMs")>900)caption+="   "+(item.N("durationMs")/1000.0).ToString("0.0")+" s";
        var label=new TextBlock{Text=caption,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=C(failed?"AA4A36":"638079"),FontSize=12.5};
        var row=SmallBtn("");row.Content=label;row.Padding=new Thickness(6,3,8,3);row.HorizontalContentAlignment=HorizontalAlignment.Left;
        if(details.Trim()!=""){row.ToolTip="查看记录摘录";row.Click+=delegate{Details(s,details);};}
        else row.IsHitTestVisible=false;
        return row;
    }
    void RenderHistory(Map item,StackPanel pane){
        string type=item.S("type");
        if(type=="userMessage"){
            var content=item.Rows("content").ToArray();
            string context;
            var msg=Bridge.Unpack(string.Join("\n",content.Where(v=>v.S("type")=="text").Select(v=>v.S("text"))),out context);
            var files=content.Where(v=>v.S("type")=="image"||v.S("type")=="localImage").Select(v=>v.S("type")=="image"?"[图片]":v.S("path","[图片]")).ToList();
            if(context!="")pane.Children.Add(TransferNote(context));
            if(msg!=""||files.Count>0)pane.Children.Add(UserBubble(msg,files));
        }else if(type=="agentMessage"&&item.S("text")!=""){
            new StreamNode(this,pane).End(item.S("text"));
        }else{
            var row=ToolRow(item);if(row!=null)pane.Children.Add(row);
        }
    }
}
}

