using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;

namespace DMLauncher;

public partial class MainWindow
{
 void LaunchRoomWorld(GameInstance game,Action<System.Diagnostics.Process> ready)
 {
  ShowWorkspace("游戏管理",null,panel=>PopulateLocalGameLaunchWithResources(panel,game,onGameStarted:ready,shareWorld:true));
 }
 void ShowUnifiedRoomHost()
 {
  if(hostedLanRoom is not null){ShowLanRoomHost();return;}
  if(peerRoomOperation is not null){ShowPeerRoom();return;}
  ShowWorkspace("联机","我的房间",PopulateUnifiedRoomHost);
 }
 void PopulateUnifiedRoomHost(StackPanel body)
 {
   if(terraSession){RoomConnection(body,"");return;}
   body.Children.Clear();
   body.Children.Add(T("创建联机",28,true));
   if(library?.Items.Any()!=true){body.Children.Add(T("还没有可用游戏。请先下载游戏，或扫描电脑中已有的游戏。",16));body.Children.Add(B("下载游戏",()=>Show("资源","原版游戏"),true));body.Children.Add(B("扫描已有游戏",ChooseGameScanFolder));return;}
   var networkMode=new ComboBox{ItemsSource=new[]{"模组同步（DM）","仅局域网（高级）","自动联机"},SelectedIndex=2,Height=36,Style=(Style)FindResource("PreviewCombo")};
   body.Children.Add(T("联机方式",16,true));body.Children.Add(networkMode);
   var networkHint=T("",13);body.Children.Add(networkHint);
   void UpdateNetworkHint(){networkHint.Text=networkMode.SelectedIndex==2?"进入第一个单人世界后将尝试自动开放局域网并生成邀请码。":networkMode.SelectedIndex==1?"仅向同一局域网分享，不自动启动跨网络组件。":PeerDirectoryClient.IsConfigured?"同网和异地朋友可同时加入，建房后自动准备两条通道。":"同网朋友输入房间号，异地朋友粘贴完整邀请；建房后自动准备，无需自建服务器。";}
   networkMode.SelectionChanged+=(_,_)=>UpdateNetworkHint();UpdateNetworkHint();
   var picker=RoomInstancePicker(library?.Selected);picker.Style=(Style)FindResource("PreviewCombo");picker.Height=36;body.Children.Add(picker);
   var name=new TextBox{Text="朋友的世界",MaxLength=40,Height=36};
   var nameLabel=T("房间名称",14);body.Children.Add(nameLabel);body.Children.Add(name);
   var password=new PasswordBox{MaxLength=128,Height=36,Padding=new Thickness(10,4,10,4)};
   var passLabel=T("密码（选填）",14);body.Children.Add(passLabel);body.Children.Add(password);
   void Details(){nameLabel.Visibility=passLabel.Visibility=name.Visibility=password.Visibility=networkMode.SelectedIndex==2?Visibility.Collapsed:Visibility.Visible;}
   networkMode.SelectionChanged+=(_,_)=>Details();Details();
   body.Children.Add(B("启动游戏并创建联机",()=>{
    if((picker.SelectedItem as ComboBoxItem)?.Tag is not GameInstance game){Status.Text="请先选择游戏实例。";return;}
    if(networkMode.SelectedIndex==2){LaunchRoomWorld(game,process=>{sharedGame=game;ShowTerra("");});return;}
    var roomName=name.Text.Trim();var secret=password.Password;
    if(roomName.Length==0){Status.Text="请输入房间名称。";return;}
    if(networkMode.SelectedIndex==1 && secret.Length>0){Status.Text="局域网房间暂不支持房间密码，请清空密码或选择自动联机。";return;}
    var crossNetwork=networkMode.SelectedIndex==0;var previousPorts=IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(endpoint=>endpoint.Port).ToHashSet();
    LaunchRoomWorld(game,process=>WaitForHostedWorld(game,roomName,secret,previousPorts,process,crossNetwork));
   },true));
   body.Children.Add(B("游戏已打开，检测世界",()=>{
    if(networkMode.SelectedIndex==2){sharedGame=(picker.SelectedItem as ComboBoxItem)?.Tag as GameInstance;ShowTerra("");return;}
    if((picker.SelectedItem as ComboBoxItem)?.Tag is GameInstance game)
     WaitForHostedWorld(game,name.Text.Trim(),password.Password,crossNetwork:networkMode.SelectedIndex==0);
   }));


 }
 void WaitForHostedWorld(GameInstance instance,string roomName,string password,HashSet<int>? previousPorts=null,System.Diagnostics.Process? gameProcess=null,bool crossNetwork=false)
 {
  ShowWorkspace("联机","我的房间",async body=>
  {
   body.Children.Add(T("等待你开放游戏世界",28,true));
   var status=T("进入存档，在暂停菜单选择「对局域网开放」。检测成功后自动生成房间号。",15);
   body.Children.Add(status);
   body.Children.Add(T("如果游戏聊天显示“本地游戏已在端口 xxxx 上开启”，但这里仍在等待，可填写端口手动检测。",13));
   var manualPortRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,0)};
   var manualPort=new TextBox{MaxLength=5,Width=130,Height=36,VerticalContentAlignment=VerticalAlignment.Center,ToolTip="游戏聊天中的端口号"};
   manualPortRow.Children.Add(manualPort);
   var manualPortButton=B("验证端口并生成房间号",()=>{});manualPortButton.Margin=new Thickness(8,0,0,0);manualPortRow.Children.Add(manualPortButton);body.Children.Add(manualPortRow);
   var progress=new ProgressBar{Height=8,IsIndeterminate=true,Margin=new Thickness(0,20,0,20)};body.Children.Add(progress);
   using var operation=new CancellationTokenSource();
   var operationToken=operation.Token;
   var waitActive=true;
   RoutedEventHandler unload=(_,_)=>{if(waitActive)operation.Cancel();};status.Unloaded+=unload;
   var cancel=B("取消",()=>{if(waitActive)operation.Cancel();Show("联机");});body.Children.Add(cancel);
   var choices=new StackPanel();body.Children.Add(choices);
   var repair=B("检测并修复本次启动失败",()=>{operation.Cancel();ShowOneClickRepair(instance);},true);
   repair.Visibility=Visibility.Collapsed;body.Children.Add(repair);
   EventHandler gameExited=(_,_)=>Dispatcher.BeginInvoke(new Action(()=>{if(cancel.IsEnabled){operation.Cancel();status.Text="游戏已退出，尚未创建房间。请检测启动错误，修复后再启动。";repair.Visibility=Visibility.Visible;}}));
   if(gameProcess is not null){gameProcess.EnableRaisingEvents=true;gameProcess.Exited+=gameExited;}
   var selected=new TaskCompletionSource<LanWorld>(TaskCreationOptions.RunContinuationsAsynchronously);
   manualPortButton.Click+=async (_,_)=>
   {
    if(!waitActive||operationToken.IsCancellationRequested)return;
    if(!int.TryParse(manualPort.Text,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out var port)||port is <=0 or >65535)
    {status.Text="请输入游戏聊天中显示的有效端口号。";return;}
    manualPortButton.IsEnabled=false;status.Text="正在验证游戏端口和联机组件…";
    try
    {
     if(gameProcess is not null && (gameProcess.HasExited||!GameListenerOwner.Owns(gameProcess.Id,port)))throw new IOException("该端口不属于本次启动的游戏进程。请填写 Minecraft 聊天中刚显示的端口号。");
     if(await LanWorldDiscovery.ProbeAsync(new IPEndPoint(IPAddress.Loopback,port),operationToken)!=LanPortStatus.Reachable)throw new IOException("该端口当前无法连接，请确认世界仍保持对局域网开放。");
     if(!waitActive||operationToken.IsCancellationRequested)return;
     if(!RoomAccountHost.IsReadyForPort(port))throw new IOException("游戏端口已开放，但联机身份组件未就绪。请退出游戏后，从启动器选择「启动游戏并创建联机」重新启动。");
     status.Unloaded-=unload;operation.Cancel();
     if(password.Length>0){ShowPeerRoom();RunPeerRoom(instance,roomName,port,null,password);}
     else{StartLanRoom(LanRoomDirectory.Create(roomName,port),instance,gameProcess?.Id,prepareCross:crossNetwork);ShowLanRoomHost();}
    }
    catch(OperationCanceledException)when(operationToken.IsCancellationRequested){}
    catch(Exception ex)
    {if(waitActive){status.Text="房间未创建："+ex.Message;manualPortButton.IsEnabled=true;}}
   };
   try
   {
    var addresses=NetworkInterface.GetAllNetworkInterfaces().SelectMany(adapter=>adapter.GetIPProperties().UnicastAddresses).Select(item=>item.Address).ToHashSet();
    LanWorld? world=null;
    while(world is null)
    {
     var logged=gameProcess is not null?HostedWorldLog.Read(instance,gameProcess):HostedWorldLog.ReadTracked(instance);
     if(logged is not null){world=logged;break;}
     var worlds=await LanWorldDiscovery.ScanAsync(TimeSpan.FromSeconds(3),operation.Token);
     var local=worlds.Where(candidate=>(IPAddress.IsLoopback(candidate.Endpoint.Address)||addresses.Contains(candidate.Endpoint.Address)) && (gameProcess is not null ? GameListenerOwner.Owns(gameProcess.Id,candidate.Endpoint.Port) : (previousPorts is null || !previousPorts.Contains(candidate.Endpoint.Port)))).ToArray();
     if(local.Length==1)world=local[0];
     else if(local.Length>0)
     {
      status.Text="请选择当前实例实际开放的世界，请勿选择其他仍在运行的游戏。";
      progress.IsIndeterminate=false;
      choices.Children.Clear();
      foreach(var candidate in local)choices.Children.Add(B("选择此世界并创建房间："+candidate.Name,()=>{progress.IsIndeterminate=true;status.Text="正在创建房间…";selected.TrySetResult(candidate);},true));
      world=await selected.Task.WaitAsync(operation.Token);
     }
     else await Task.Delay(500,operation.Token);
    }
    operation.Token.ThrowIfCancellationRequested();
    if (!RoomAccountHost.IsReadyForPort(world.Endpoint.Port))
     throw new IOException("混合账号联机组件尚未生效。请关闭游戏，使用「启动游戏并创建联机」重新启动；若仍失败，此版本需要进一步适配。");
    status.Unloaded-=unload;
    if(password.Length>0){ShowPeerRoom();RunPeerRoom(instance,roomName,world.Endpoint.Port,null,password);}
    else
    {
     if(password.Length>0)throw new IOException("局域网房间请留空密码。");
     StartLanRoom(LanRoomDirectory.Create(roomName,world.Endpoint.Port),instance,gameProcess?.Id,prepareCross:crossNetwork);ShowLanRoomHost();
    }
   }
   catch(OperationCanceledException){}
   catch(Exception ex) when(ex is IOException or SocketException or NetworkInformationException or ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){status.Text="创建未完成："+ex.Message;}
   finally{waitActive=false;progress.IsIndeterminate=false;status.Unloaded-=unload;cancel.IsEnabled=false;manualPort.IsEnabled=false;manualPortButton.IsEnabled=false;if(gameProcess is not null)gameProcess.Exited-=gameExited;}
  });
 }
}
