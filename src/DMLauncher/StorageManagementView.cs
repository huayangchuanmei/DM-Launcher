using System.IO;
using System.Windows.Controls;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateStorageManagement(StackPanel body,string? previewDataPath=null)
 {
  var directory=Path.GetFullPath(previewDataPath??data);body.Children.Clear();body.Children.Add(T("存储管理",28,true));body.Children.Add(T(directory));
  var result=T("扫描本机实际占用。外部导入的实例不计入此数据目录。",14);body.Children.Add(result);
  var scan=B("扫描占用",()=>{},true);scan.Click+=async(_,_)=>
  {
   scan.IsEnabled=false;result.Text="正在扫描…";
   try
   {
    result.Text=await Task.Run(()=>
    {
     long Size(string root)
     {
      if(!Directory.Exists(root))return 0;long bytes=0;var pending=new Stack<string>();pending.Push(root);
      while(pending.Count>0)
      {
       var current=pending.Pop();if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)continue;
       foreach(var path in Directory.EnumerateFileSystemEntries(current)){var attr=File.GetAttributes(path);if((attr&FileAttributes.ReparsePoint)!=0)continue;if((attr&FileAttributes.Directory)!=0)pending.Push(path);else bytes+=new FileInfo(path).Length;}
      }return bytes;
     }
     var lines=new List<string>();long total=0;
     if(Directory.Exists(directory))foreach(var folder in Directory.EnumerateDirectories(directory)){var size=Size(folder);total+=size;lines.Add($"{Path.GetFileName(folder)}：{size/1048576d:N1} MiB");}
     var disk=new DriveInfo(Path.GetPathRoot(directory)!);return string.Join("\n",lines)+$"\n子目录合计：{total/1073741824d:N2} GiB\n磁盘可用：{disk.AvailableFreeSpace/1073741824d:N1} GiB";
    });
   }catch(Exception ex){result.Text="扫描未完成："+ex.Message;}finally{scan.IsEnabled=true;}
  };var actions=new WrapPanel();actions.Children.Add(scan);body.Children.Add(actions);
  actions.Children.Add(B("打开数据目录",()=>{try{Directory.CreateDirectory(directory);System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(directory){UseShellExecute=true});}catch(Exception ex){result.Text=ex.Message;}}));
  body.Children.Add(T("下载缓存会在后续安装时复用。实例、存档和备份均保留；迁移可关闭启动器后复制完整数据目录。",13));
  var links=new WrapPanel();body.Children.Add(links);links.Children.Add(B("查看下载任务",()=>Show("下载")));links.Children.Add(B("诊断与日志",()=>PopulateDiagnosticLogs(body)));
 }
}
