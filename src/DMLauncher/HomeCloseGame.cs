using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace DMLauncher;
public partial class MainWindow
{
 void AddHomeCloseGame(Grid shortcuts,Button appearance,bool white)
 {
  var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
  var close=FlatButton("关闭游戏","\uE7E8",()=>{});close.Visibility=Visibility.Collapsed;close.ToolTip="请求正常关闭游戏";
  System.Windows.Automation.AutomationProperties.SetAutomationId(close,"HomeCloseGame");
  if(white)SetHomeShortcutForeground(close);
  IReadOnlyList<(int Id,long Started)> Games()
  {
   var roots=(library?.Items??[]).Select(InstancePaths.Game).ToList();
   try
   {
    var networkInstances=Path.Combine(data,"network-instances");
    if(Directory.Exists(networkInstances))roots.AddRange(Directory.EnumerateDirectories(networkInstances).Take(128));
   }
   catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){ }
   return GameRepairGuard.ActiveGames(roots);
  }
  void Close(int id,long started)
  {
   try{using var process=Process.GetProcessById(id);if(process.HasExited||process.StartTime.ToUniversalTime().Ticks!=started)return;if(process.CloseMainWindow())Status.Text="已请求关闭游戏，正在等待游戏保存并退出。";else Status.Text="游戏窗口尚未就绪，请稍后再试或在游戏内退出。";}
   catch(Exception ex)when(ex is InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception){Status.Text="无法关闭游戏："+ex.Message;}
  }
  async Task<IReadOnlyList<(int Id,long Started)>> ScanAsync()
  {
   try{return await Task.Run(Games);}
   catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
   {System.Diagnostics.Debug.WriteLine(ex.GetType().Name);return Array.Empty<(int,long)>();}
  }
  close.Click+=async (_,_)=>
  {
   var games=await ScanAsync();if(!close.IsLoaded)return;if(games.Count==1){Close(games[0].Id,games[0].Started);return;}
   var menu=new ContextMenu();foreach(var game in games){var item=new MenuItem{Header="关闭游戏（进程 "+game.Id+"）"};item.Click+=(_,_)=>Close(game.Id,game.Started);menu.Items.Add(item);}if(games.Count>0){close.ContextMenu=menu;menu.IsOpen=true;}
  };
  var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
  bool refreshing=false;
  async void Refresh()
  {
   if(refreshing||!close.IsLoaded||WindowState==WindowState.Minimized)return;
   refreshing=true;
   try{
    var games=await ScanAsync();
    if(close.IsLoaded)close.Visibility=games.Count>0?Visibility.Visible:Visibility.Collapsed;
   }finally{refreshing=false;}
  }
  timer.Tick+=(_,_)=>Refresh();close.Loaded+=(_,_)=>{Refresh();timer.Start();};close.Unloaded+=(_,_)=>timer.Stop();
  shortcuts.Children.Remove(appearance);actions.Children.Add(close);actions.Children.Add(appearance);shortcuts.Children.Add(actions);
 }
}
