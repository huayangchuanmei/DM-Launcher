using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
namespace DMLauncher;
public partial class MainWindow
{
 CancellationTokenSource? gameScanOperation;
 void ChooseGameScanFolder()=>ChooseGameScanFolder(false);
 void ChooseGameScanFolder(bool confirmSelection)
 {
  var picker=new OpenFolderDialog{Title="选择要扫描的文件夹（自动搜索子文件夹）"};
  if(picker.ShowDialog(this)==true)ShowLocalGameScan(picker.FolderName,confirmSelection);
 }
 void ShowLocalGameScan(string? folder,bool confirmSelection=false)
 {
  gameScanOperation?.Cancel();StyleHeader("游戏管理");var(rail,body)=Workspace();rail.Children.Add(B("返回我的游戏",GameManager));rail.Children.Add(B("查看任务",()=>Show("下载")));
  body.Children.Add(T(folder is null?"扫描本地电脑":"扫描指定文件夹",28,true));
  body.Children.Add(T(folder??"优先查找已知与常见游戏目录，再扫描可用本地磁盘。",13));
  body.Children.Add(T(confirmSelection?"扫描完成后选择要添加的游戏，不移动游戏或存档。":"自动登记可识别的 Minecraft 实例，不移动游戏或存档。离开此页会停止扫描，已经导入的实例保留。",13));
  var state=T("正在准备扫描…",20,true);body.Children.Add(state);
  var bar=new ProgressBar{Height=8,IsIndeterminate=true,Margin=new Thickness(0,8,0,14)};body.Children.Add(bar);
  var counts=T("",14);body.Children.Add(counts);var current=T("",12);body.Children.Add(current);
  var controls=new WrapPanel();var stop=B("停止扫描",()=>gameScanOperation?.Cancel());controls.Children.Add(stop);controls.Children.Add(B("查看我的游戏",GameManager,true));body.Children.Add(controls);
  var results=S();body.Children.Add(results);body.Children.Add(T("会跳过系统、资源缓存、链接及无法访问的目录。发现实例后仍需在启动时检查资源完整性。",12));
  var started=false;CancellationTokenSource? own=null;
  body.Unloaded+=(_,_)=>own?.Cancel();
  state.Loaded+=async(_,_)=>
  {
   if(started)return;started=true;using var operation=new CancellationTokenSource();own=operation;gameScanOperation=operation;
   try{library??=new InstanceLibrary(Path.Combine(data,"instances.json"));}catch(Exception ex) when(ex is IOException or System.Text.Json.JsonException or InvalidDataException or UnauthorizedAccessException){state.Text="实例列表无法读取";current.Text=ex.Message;bar.IsIndeterminate=false;stop.IsEnabled=false;own=null;gameScanOperation=null;return;}var scanFile=confirmSelection?Path.Combine(data,"scan-"+Guid.NewGuid().ToString("N")+".json"):null;var target=scanFile is null?library:new InstanceLibrary(scanFile);var original=new HashSet<string>(target.Items.Select(x=>x.Id));
   using var task=DownloadTasks.Start(data,folder is null?"扫描本地电脑导入游戏":"扫描文件夹导入游戏",operation);
   var progress=new Progress<GameScanProgress>(value=>
   {
    state.Text=confirmSelection?"正在查找已有游戏…":"正在扫描并导入…";counts.Text=$"已扫描 {value.VisitedFolders:N0} 个目录 · 发现 {value.Found:N0} 个实例 · 新增 {value.Added:N0} 个";current.Text=value.Current;
    task.Report(counts.Text+" · "+value.Current);
   });
   var completed=false;
   try
   {
    var roots=await Task.Run(()=>folder is null?LocalGameScanner.LocalRoots(target.Items):new[]{folder},operation.Token);
    AvatarEvents.Signal("scan");
    var result=await LocalGameScanner.ScanAsync(roots,target,progress,operation.Token);
    completed=!result.Limited;
    state.Text=result.Limited?"已达到本轮扫描上限，已发现的游戏已导入":"扫描完成";
    counts.Text=$"发现 {result.Found:N0} 个实例，新增 {result.Added:N0} 个；跳过重复 {result.Found-result.Added:N0} 个。";
    current.Text=$"扫描目录 {result.VisitedFolders:N0} 个 · 无效版本描述 {result.InvalidProfiles:N0} 个 · 跳过目录 {result.SkippedFolders:N0} 个。";
    if(result.Limited)results.Children.Add(T("还有目录未扫描，可选择具体文件夹继续扫描。",14));
    task.Complete(folder??data);Status.Text=confirmSelection?$"扫描完成，找到 {result.Found} 个游戏，请选择添加。":$"扫描完成，新增 {result.Added} 个游戏实例。";
   }
   catch(OperationCanceledException ex){task.Fail(ex);state.Text="扫描已停止";current.Text=confirmSelection?"可以从已找到的游戏中选择添加。":"已经导入的游戏已保留，可在我的游戏中查看。";}
   catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException){task.Fail(ex);state.Text="扫描未完成";current.Text=ex.Message;}
   finally
   {
    bar.IsIndeterminate=false;bar.Value=completed?100:0;stop.IsEnabled=false;own=null;if(ReferenceEquals(gameScanOperation,operation))gameScanOperation=null;
    if(confirmSelection)
    {
     var choices=new List<(CheckBox Box,GameInstance Instance)>();
     results.Children.Add(T("选择要添加的游戏，列表中的第一个将成为默认游戏。",15));
     foreach(var found in target.Items)
     {
      var box=new CheckBox{Content=found.Name+" · "+found.Version,IsChecked=true,Margin=new Thickness(0,5,0,5),ToolTip=found.GameDirectory};
      choices.Add((box,found));results.Children.Add(box);
     }
     if(choices.Count==0){results.Children.Add(B("选择文件夹继续扫描",()=>ChooseGameScanFolder(true)));results.Children.Add(B("下载游戏",ShowInstallWizard,true));}
     else results.Children.Add(B("添加所选游戏",()=>{
      var selected=choices.Where(choice=>choice.Box.IsChecked==true).Select(choice=>choice.Instance).ToArray();
      if(selected.Length==0){state.Text="请至少选择一个游戏。";return;}
      try{library!.ImportDetected(selected);library.Select(selected[0].Id);Show("启动");}
      catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){state.Text="添加失败："+ex.Message;}
     },true));
     if(scanFile is not null)File.Delete(scanFile);
    }    var added=target.Items.Where(x=>!original.Contains(x.Id)).ToArray();
    if(!confirmSelection && added.Length>0){results.Children.Add(T("本次新增",18,true));foreach(var item in added){var entry=item;var row=B(item.Name+" · "+item.Loader,()=>{target.Select(entry.Id);GameManager();});row.HorizontalContentAlignment=HorizontalAlignment.Left;row.ToolTip=item.GameDirectory;results.Children.Add(row);}}
   }
  };
 }
}
