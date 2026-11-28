using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace DMLauncher;
public partial class MainWindow
{
 internal static string RedactDiagnostic(string text)
 {
  text=Regex.Replace(text,@"DMJOIN1\.[A-Za-z0-9_-]+","[联机邀请已隐藏]");
  text=Regex.Replace(text,@"(?i)(Bearer\s+)[\w.\-]+","$1[已隐藏]");
  text=Regex.Replace(text,@"(?i)((?:access_token|refresh_token|client_secret|authorization|hostcredential|network_secret|et_network_secret|password)[""']?\s*[=:]\s*[""']?)[^\s""',}]+","$1[已隐藏]");
  text=Regex.Replace(text,@"(房间号\s*)\d{4}\s?\d{4}","$1[已隐藏]");
  var home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  return home.Length>0 ? text.Replace(home,"%USERPROFILE%",StringComparison.OrdinalIgnoreCase) : text;
 }
 void PopulateDiagnosticLogs(StackPanel body,string? previewInstanceId=null)
 {
  body.Children.Clear(); body.Children.Add(T("诊断与日志",28,true));
  var instances=library?.Items.ToArray()??[];
  var choices=new ComboBox{ItemsSource=instances.Select(x=>x.Name).ToArray(),SelectedIndex=Array.FindIndex(instances,x=>x.Id==(previewInstanceId??library?.Selected?.Id)),MinHeight=34};body.Children.Add(choices);
  var files=new ComboBox{MinHeight=34,Margin=new Thickness(0,8,0,8)};body.Children.Add(files);
  var content=new TextBox{IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.NoWrap,Height=330,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};body.Children.Add(content);
  var note=T("常见令牌与用户目录会隐藏；分享前请检查内容。日志最多读取末尾 256 KiB。",12);body.Children.Add(note);
  string[] paths=[];
  void Read()
  {
   try
   {
    if(files.SelectedIndex<0){content.Text="暂无日志。启动游戏后可在此查看 latest.log 和崩溃报告。";return;}
    using var stream=new FileStream(paths[files.SelectedIndex],FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
    if(stream.Length>262144)stream.Seek(-262144,SeekOrigin.End);using var reader=new StreamReader(stream);content.Text=RedactDiagnostic(reader.ReadToEnd());
   }catch(Exception ex){content.Text="日志读取失败："+ex.Message;}
  }
  void Scan()
  {
   try
   {
    var found=new List<string>();
    if(choices.SelectedIndex>=0)
    {
     var root=InstancePaths.Game(instances[choices.SelectedIndex]);
     foreach(var folder in new[]{"logs","crash-reports"})
     {var directory=InstancePaths.Inside(root,folder);if(Directory.Exists(directory))found.AddRange(Directory.EnumerateFiles(directory).Where(x=>x.EndsWith(".log",StringComparison.OrdinalIgnoreCase)||x.EndsWith(".txt",StringComparison.OrdinalIgnoreCase)));}
    }
    var tasks=Path.Combine(data,"download-tasks.json");if(File.Exists(tasks))found.Add(tasks);
    paths=found.Where(x=>(File.GetAttributes(x)&FileAttributes.ReparsePoint)==0).OrderByDescending(File.GetLastWriteTimeUtc).Take(100).ToArray();files.ItemsSource=paths.Select(Path.GetFileName).ToArray();files.SelectedIndex=paths.Length>0?0:-1;Read();
   }catch(Exception ex){content.Text="扫描失败："+ex.Message;}
  }
  files.SelectionChanged+=(_,_)=>Read();choices.SelectionChanged+=(_,_)=>Scan();
  var actions=new WrapPanel();actions.Children.Add(B("刷新日志",Scan));
  actions.Children.Add(B("导出当前报告",()=>{var picker=new SaveFileDialog{Filter="文本报告|*.txt",FileName="DM-诊断-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".txt"};if(picker.ShowDialog(this)!=true)return;try{File.WriteAllText(picker.FileName,"DM Launcher\n.NET "+Environment.Version+"\n"+DateTimeOffset.Now+"\n\n"+RedactDiagnostic(content.Text));note.Text="报告已导出。";}catch(Exception ex){note.Text=ex.Message;}},true));
  actions.Children.Add(B("连接诊断",()=>PopulateConnectionDiagnostics(body)));body.Children.Add(actions);Scan();
 }
}
