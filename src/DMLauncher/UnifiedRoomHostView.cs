using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowUnifiedRoomHost()
 {
  if(hostedLanRoom is not null){ShowLanRoomHost();return;}
  if(peerRoomOperation is not null){ShowPeerRoom();return;}
  ShowWorkspace("联机","我的房间",PopulateUnifiedRoomHost);
 }
 void PopulateUnifiedRoomHost(StackPanel body)
 {
   body.Children.Clear();
   body.Children.Add(T("创建联机",28,true));
   if(library?.Items.Any()!=true){body.Children.Add(T("还没有可用游戏。请先下载游戏，或扫描电脑中已有的游戏。",16));body.Children.Add(B("下载游戏",()=>Show("资源","原版游戏"),true));body.Children.Add(B("扫描已有游戏",ChooseGameScanFolder));return;}
   var picker=RoomInstancePicker(library?.Selected);picker.Style=(Style)FindResource("PreviewCombo");picker.Height=36;body.Children.Add(picker);
   var name=new TextBox{Text="朋友的世界",MaxLength=40,Height=36};
   body.Children.Add(T("房间名称",14));body.Children.Add(name);
   var password=new PasswordBox{MaxLength=128,Height=36,Padding=new Thickness(10,4,10,4)};
   body.Children.Add(T("密码（选填）",14));body.Children.Add(password);
   body.Children.Add(B("启动游戏并创建联机",()=>{
    if((picker.SelectedItem as ComboBoxItem)?.Tag is not GameInstance game){Status.Text="请先选择游戏实例。";return;}
    var roomName=name.Text.Trim();var secret=password.Password;
    if(roomName.Length==0){Status.Text="请输入房间名称。";return;}
    var previousPorts=IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(endpoint=>endpoint.Port).ToHashSet();
    ShowLocalGameLaunch(game,null,process=>WaitForHostedWorld(game,roomName,secret,previousPorts,process));
   },true));
   body.Children.Add(B("游戏已打开，检测世界",()=>{
    if((picker.SelectedItem as ComboBoxItem)?.Tag is GameInstance game)
     WaitForHostedWorld(game,name.Text.Trim(),password.Password);
   }));

 }
 void WaitForHostedWorld(GameInstance instance,string roomName,string password,HashSet<int>? previousPorts=null,System.Diagnostics.Process? gameProcess=null)
 {
  ShowWorkspace("联机","我的房间",async body=>
  {
   body.Children.Add(T("等待你开放游戏世界",28,true));
   var status=T("进入存档，在暂停菜单选择「对局域网开放」。检测成功后自动生成房间号。",15);
   body.Children.Add(status);
   body.Children.Add(new ProgressBar{Height=8,IsIndeterminate=true,Margin=new Thickness(0,20,0,20)});
   using var operation=new CancellationTokenSource();
   RoutedEventHandler unload=(_,_)=>operation.Cancel();status.Unloaded+=unload;
   var cancel=B("取消",()=>{operation.Cancel();Show("联机");});body.Children.Add(cancel);
   var choices=new StackPanel();body.Children.Add(choices);
   EventHandler gameExited=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{if(cancel.IsEnabled){operation.Cancel();status.Text="游戏已退出，请重新创建联机。";}}));
   if(gameProcess is not null){gameProcess.EnableRaisingEvents=true;gameProcess.Exited+=gameExited;}
   var selected=new TaskCompletionSource<LanWorld>(TaskCreationOptions.RunContinuationsAsynchronously);
   try
   {
    var addresses=NetworkInterface.GetAllNetworkInterfaces().SelectMany(adapter=>adapter.GetIPProperties().UnicastAddresses).Select(item=>item.Address).ToHashSet();
    LanWorld? world=null;
    while(world is null)
    {
     var worlds=await LanWorldDiscovery.ScanAsync(TimeSpan.FromSeconds(3),operation.Token);
     var local=worlds.Where(candidate=>(IPAddress.IsLoopback(candidate.Endpoint.Address)||addresses.Contains(candidate.Endpoint.Address)) && (gameProcess is not null ? GameListenerOwner.Owns(gameProcess.Id,candidate.Endpoint.Port) : (previousPorts is null || !previousPorts.Contains(candidate.Endpoint.Port)))).ToArray();
     if(local.Length==1 && gameProcess is not null)world=local[0];
     else if(local.Length>0)
     {
      status.Text="请选择当前实例实际开放的世界，请勿选择其他仍在运行的游戏。";
      choices.Children.Clear();
      foreach(var candidate in local)choices.Children.Add(B(candidate.Name,()=>selected.TrySetResult(candidate)));
      world=await selected.Task.WaitAsync(operation.Token);
     }
     else await Task.Delay(500,operation.Token);
    }
    operation.Token.ThrowIfCancellationRequested();
    status.Unloaded-=unload;
    var directory=Environment.GetEnvironmentVariable("DM_ROOM_DIRECTORY_URL")??LauncherSettings.Active.RoomDirectoryUrl;
    if(password.Length==0 && string.IsNullOrWhiteSpace(directory))
    {
     StartLanRoom(LanRoomDirectory.Create(roomName,world.Endpoint.Port),instance,gameProcess?.Id);
     ShowLanRoomHost();
    }
    else {ShowPeerRoom();RunPeerRoom(instance,roomName,world.Endpoint.Port,null,password);}
   }
   catch(OperationCanceledException){}
   catch(Exception ex) when(ex is IOException or SocketException or NetworkInformationException or ArgumentException or System.ComponentModel.Win32Exception){status.Text="创建未完成："+ex.Message;}
   finally{status.Unloaded-=unload;cancel.IsEnabled=false;if(gameProcess is not null)gameProcess.Exited-=gameExited;}
  });
 }
}
