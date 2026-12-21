using System.IO;
using System.Windows;
using System.Windows.Controls;
namespace DMLauncher;
public partial class MainWindow
{
 bool repairingGame;
 void ShowOneClickRepair()=>ShowOneClickRepair(library?.Selected);
 void ShowOneClickRepair(GameInstance? failedInstance)
 {
  var instance=failedInstance??library?.Selected;
  if(instance is not null)instance=instance with{SettingsDirectory=data};
  ShowWorkspace("设置","诊断",body=>
  {
   body.Children.Add(T("一键检测并修复",28,true));
   if(instance is null){body.Children.Add(T("请先选择一个游戏实例。",16));return;}
   body.Children.Add(T(instance.Name,18,true));
   body.Children.Add(T("自动检测并修复 Java、无效 JVM 参数、运行文件、Mod 前置及光影/材质配置；自动恢复中断修复和内置组件。Mod、参数和图形设置保留恢复记录，完成后复检。",14));
   var status=T("正在准备检测…",16,true);body.Children.Add(status);
   var report=new TextBox{IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=300,VerticalContentAlignment=VerticalAlignment.Top,Padding=new Thickness(12),VerticalScrollBarVisibility=ScrollBarVisibility.Auto};body.Children.Add(report);
   var bar=new ProgressBar{Height=8};body.Children.Add(bar);
   CancellationTokenSource? active=null;GameRepairResult? result=null;Button? retry=null;Button? restore=null;string? lastBackup=null;
   var validate=B("启动游戏并验证",()=>ShowLocalGameLaunch(instance,repairValidation:true),true);validate.IsEnabled=false;
   string? FindBackup()=>ModRepairTransaction.Latest(InstancePaths.Game(instance),true)??ModRepairTransaction.Latest(InstancePaths.Game(instance));
   void Log(string text){report.AppendText(RedactDiagnostic(text)+Environment.NewLine);report.ScrollToEnd();}
   async void Run()
   {
    if(repairingGame){status.Text="已有修复任务正在运行，请等待结束。";return;}
    repairingGame=true;using var operation=new CancellationTokenSource();active=operation;result=null;lastBackup=null;
    bar.IsIndeterminate=true;report.Clear();validate.IsEnabled=false;retry!.IsEnabled=false;restore!.IsEnabled=false;
    try
    {
     var feedback=new Progress<string>(text=>{status.Text=text;if(!text.StartsWith("正在校验运行文件")&&!text.StartsWith("加载器修复"))Log(text);});
     AvatarEvents.Signal("repair");
     result=await Task.Run(()=>GameRepairService.RunAsync(data,instance,feedback,operation.Token),operation.Token);
     status.Text=result.Remaining.Count==0?$"自动处理 {result.Changes} 项，文件与依赖复检通过；请启动游戏验证。":$"自动处理 {result.Changes} 项，仍有 {result.Remaining.Count} 项未解决；具体原因见下方。";
     validate.IsEnabled=result.RuntimeReady;
     lastBackup=result.ModBackup??FindBackup();restore.IsEnabled=lastBackup is not null;
    }
    catch(OperationCanceledException){status.Text="已取消。已完成的环境下载保留；未提交的 Mod 更改不会生效。";}
    catch(Exception ex){status.Text="修复未完成："+RedactDiagnostic(ex.Message);Log(status.Text);}
    finally{active=null;repairingGame=false;bar.IsIndeterminate=false;retry.IsEnabled=true;try{lastBackup??=FindBackup();restore.IsEnabled=lastBackup is not null;}catch(Exception ex){Log("备份记录无法读取："+ex.Message);}}
   }
   var actions=new WrapPanel();body.Children.Add(actions);
   void AddAction(Button button,double width){button.Width=width;actions.Children.Add(button);}
   retry=B("重新检测并修复",Run,true);AddAction(retry,160);AddAction(validate,160);
   restore=B("恢复上次修复前的 Mod",async()=>
   {
    if(lastBackup is not {} backup)return;restore!.IsEnabled=false;
    try{await Task.Run(()=>{var root=InstancePaths.Game(instance);using var guard=GameRepairGuard.Acquire(root);ModRepairTransaction.Restore(root,backup);});status.Text="原 Mod 已恢复。请重新检测或启动游戏。";Log(status.Text);}
    catch(Exception ex){status.Text="恢复未完成："+RedactDiagnostic(ex.Message);restore.IsEnabled=true;}
   });restore.IsEnabled=false;AddAction(restore,210);
   AddAction(B("恢复启动参数备份",()=>{try{var root=InstancePaths.Game(instance);using var guard=GameRepairGuard.Acquire(root);status.Text=JvmArgumentRepair.Restore(data,instance)?"已恢复修复前的自定义 JVM 参数。":"没有可恢复的启动参数备份。";}catch(Exception ex){status.Text="恢复失败："+ex.Message;}}),180);
   AddAction(B("恢复图形设置备份",()=>{try{var root=InstancePaths.Game(instance);using var guard=GameRepairGuard.Acquire(root);var count=GraphicsRepair.Restore(root);status.Text=count>0?$"已恢复 {count} 个图形设置文件。":"没有可恢复的图形设置备份。";}catch(Exception ex){status.Text="恢复失败："+ex.Message;}}),180);
   AddAction(B("取消当前任务",()=>active?.Cancel()),140);
   AddAction(B("查看诊断日志",()=>PopulateDiagnosticLogs(body,instance.Id)),140);
   status.Unloaded+=(_,_)=>active?.Cancel();status.Loaded+=(_,_)=>Run();
  });
 }
}
