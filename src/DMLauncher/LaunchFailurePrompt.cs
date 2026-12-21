using System.Windows;
using System.Windows.Controls;
namespace DMLauncher;

public partial class MainWindow
{
 readonly Dictionary<string,Window> repairPrompts=new();
 internal static bool ShouldOfferLaunchRepair(int exitCode,bool windowSeen,bool cancelled)=>!cancelled&&(exitCode!=0||!windowSeen);
 void OfferLaunchRepair(GameInstance instance,string reason)
 {
  Dispatcher.BeginInvoke(new Action(()=>
  {
   if(!IsVisible)return;
   if(repairPrompts.TryGetValue(instance.Id,out var existing)){existing.Activate();return;}
   var content=new StackPanel{Margin=new Thickness(24)};
   content.Children.Add(T("游戏未能正常启动",23,true));
   content.Children.Add(T(instance.Name,18,true));
   content.Children.Add(T("可以先运行一键检测并修复，自动检查 Java、游戏文件和 Mod 依赖。",16));
   var safe=RedactDiagnostic(reason);if(safe.Length>500)safe=safe[..500]+"…";
   content.Children.Add(T(safe,15));
   var dialog=new Window{Title="启动故障 · 一键修复",Owner=this,Width=560,FontFamily=FontFamily,FontSize=16,Foreground=System.Windows.Media.Brushes.Black,SizeToContent=SizeToContent.Height,MaxHeight=SystemParameters.WorkArea.Height-40,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,Content=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled}};
   dialog.Resources[typeof(Button)]=FindResource(typeof(Button));
   void AddAction(Button button,bool primary=false){button.FontSize=16;button.MinHeight=primary?54:48;button.Padding=new Thickness(18,12,18,12);button.Margin=new Thickness(0,6,0,6);button.Cursor=System.Windows.Input.Cursors.Hand;if(!primary)button.Foreground=System.Windows.Media.Brushes.Black;content.Children.Add(button);}
   var repair=B("🔧 一键检测并修复",()=>{dialog.Close();if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;Activate();ShowOneClickRepair(instance);},true);
   repair.IsDefault=true;AddAction(repair,true);
   AddAction(B("查看本次游戏日志",()=>{dialog.Close();ShowWorkspace("设置","诊断",body=>PopulateDiagnosticLogs(body,instance.Id));}));
   var later=B("暂不修复",()=>dialog.Close());later.IsCancel=true;AddAction(later);
   dialog.Closed+=(_,_)=>repairPrompts.Remove(instance.Id);repairPrompts[instance.Id]=dialog;dialog.Show();
  }));
 }
}
