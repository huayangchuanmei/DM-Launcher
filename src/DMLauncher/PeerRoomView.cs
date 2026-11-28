using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace DMLauncher;

public partial class MainWindow
{
 CancellationTokenSource? peerRoomOperation;
 PeerDirectoryClient.Lease? peerLease;
 string peerRoomState="先检测已开放的世界，再设置房间并邀请朋友。";
 string peerRoomDetail="";
 event Action? PeerRoomChanged;
 void PeerState(string state,string? detail=null){peerRoomState=state;if(detail is not null)peerRoomDetail=detail;PeerRoomChanged?.Invoke();}
 void ShowPeerRoom(string? invitation=null)=>ShowWorkspace("联机","异地联机",body=>PopulatePeerRoom(body,invitation));

 void PopulatePeerRoom(StackPanel body,string? invitation)
 {
  body.Children.Clear();body.Children.Add(T("联机 / 异地联机",12));body.Children.Add(T("和朋友一起玩",30,true));
  var state=T(peerRoomState,18,true);AutomationProperties.SetAutomationId(state,"PeerRoomState");body.Children.Add(state);var detail=T(peerRoomDetail,13);body.Children.Add(detail);
  var active=new WrapPanel();var copy=B("复制房间号",()=>{try{if(peerLease is {} lease){Clipboard.SetText(lease.Code);Status.Text="联机邀请已复制，只发给要加入的朋友。";}}catch(System.Runtime.InteropServices.ExternalException){Status.Text="剪贴板暂不可用，请重试。";}});active.Children.Add(copy);
  var stop=B("停止联机",()=>{peerRoomOperation?.Cancel();PeerState("正在关闭联机连接…");});active.Children.Add(stop);body.Children.Add(active);
  var columns=new Grid();columns.ColumnDefinitions.Add(new());columns.ColumnDefinitions.Add(new(){Width=new GridLength(24)});columns.ColumnDefinitions.Add(new());
  var hosting=S();var hostHeading=new StackPanel{Orientation=Orientation.Horizontal};hostHeading.Children.Add(CubeIcon(28));var hostTitle=T("创建房间",21,true);hostTitle.Margin=new Thickness(10,0,0,12);hostHeading.Children.Add(hostTitle);hosting.Children.Add(hostHeading);hosting.Children.Add(T("先进入游戏世界，在菜单中选择「对局域网开放」。",13));var instances=RoomInstancePicker(library?.Selected);instances.Style=(Style)FindResource("PreviewCombo");instances.Height=36;instances.MinWidth=160;AutomationProperties.SetAutomationId(instances,"PeerHostInstance");hosting.Children.Add(instances);hosting.Children.Add(T("请选择当前开放世界所用的实例。",12));
  var launch=B("启动所选游戏",()=>{if((instances.SelectedItem as ComboBoxItem)?.Tag is GameInstance game)ShowLocalGameLaunch(game);});hosting.Children.Add(launch);
  var name=new TextBox{Text="朋友的世界",MaxLength=40,Height=34};AutomationProperties.SetAutomationId(name,"PeerRoomName");hosting.Children.Add(T("房间名称",13));hosting.Children.Add(name);
  var setup=S();hosting.Children.Remove(name);hosting.Children.RemoveAt(hosting.Children.Count-1);setup.Children.Add(T("房间名称",13));setup.Children.Add(name);
  var port=new TextBox{Height=34,MaxLength=5};AutomationProperties.SetAutomationId(port,"PeerGamePort");setup.Children.Add(T("游戏开放端口",13));setup.Children.Add(port);
  var hostPassword=new PasswordBox{MaxLength=128};setup.Children.Add(T("房间密码（选填）",13));setup.Children.Add(hostPassword);hostPassword.Height=34;hostPassword.Padding=new Thickness(10,4,10,4);hostPassword.BorderBrush=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(157,185,222));
  var detect=B("自动查找本机开放世界",()=>{});hosting.Children.Add(detect);var detected=S();hosting.Children.Add(detected);
  var create=B("创建房间并生成房间号",()=>{if((instances.SelectedItem as ComboBoxItem)?.Tag is not GameInstance game){PeerState("请先导入或安装一个游戏实例。");return;}if(!int.TryParse(port.Text,out var number)||number is <=0 or >65535){PeerState("请检测本机世界，或填写游戏显示的开放端口。");return;}if(hostPassword.Password.Length==0 && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DM_ROOM_DIRECTORY_URL")) && string.IsNullOrWhiteSpace(LauncherSettings.Active.RoomDirectoryUrl)){StartLanRoom(LanRoomDirectory.Create(name.Text.Trim(),number),game);ShowLanRoomHost();return;}RunPeerRoom(game,name.Text.Trim(),number,null,hostPassword.Password);},true);AutomationProperties.SetAutomationId(create,"PeerCreate");setup.Children.Add(T(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DM_ROOM_DIRECTORY_URL")) && string.IsNullOrWhiteSpace(LauncherSettings.Active.RoomDirectoryUrl) ? "当前未连接异地房间号服务。无密码房间将生成仅限同一局域网使用的房间号。" : "创建成功后显示 8 位房间号。",12));setup.Children.Add(create);setup.Visibility=Visibility.Collapsed;hosting.Children.Add(setup);columns.Children.Add(hosting);
  var joining=S();var joinHeading=new StackPanel{Orientation=Orientation.Horizontal};joinHeading.Children.Add(Glyph("\uE716",26));var joinTitle=T("加入朋友",21,true);joinTitle.Margin=new Thickness(10,0,0,12);joinHeading.Children.Add(joinTitle);joining.Children.Add(joinHeading);joining.Children.Add(T("输入好友的 8 位房间号。",13));
  var input=new TextBox{Text=invitation??"",Height=34,MaxLength=16384};AutomationProperties.SetAutomationId(input,"PeerInvitationInput");joining.Children.Add(input);input.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;System.Windows.Input.Keyboard.ClearFocus();}};
  var guestPassword=new PasswordBox{MaxLength=128};joining.Children.Add(T("房间密码（公开房间留空）",13));joining.Children.Add(guestPassword);guestPassword.Height=34;guestPassword.Padding=new Thickness(10,4,10,4);
  var paste=B("粘贴房间号",()=>{try{if(Clipboard.ContainsText())input.Text=Clipboard.GetText();}catch(System.Runtime.InteropServices.ExternalException){PeerState("剪贴板暂不可用，请重试。");}});joining.Children.Add(paste);
  var join=B("连接并加入房间",async ()=>{try{var room=LanRoomDirectory.NormalizeCode(input.Text) is {} code ? await PeerDirectoryClient.Resolve(code,guestPassword.Password,CancellationToken.None) : PeerRoomInvite.Parse(input.Text);if(!input.IsLoaded)return;RunPeerRoom(null,"",0,room);}catch(Exception ex) when(ex is IOException or InvalidDataException or System.Net.Http.HttpRequestException or OperationCanceledException){PeerState(ex.Message);}},true);AutomationProperties.SetAutomationId(join,"PeerJoin");joining.Children.Add(join);Grid.SetColumn(joining,2);columns.Children.Add(joining);body.Children.Add(JavaPreviewPanel(columns,14));
  var footer=new WrapPanel();footer.Children.Add(B("共享节点设置",ShowPeerNodeSettings));footer.Children.Add(B("局域网大厅",()=>Show("联机")));footer.Children.Add(B("自建中继（高级）",ShowInternetRoom));body.Children.Add(footer);
  void Update(){state.Text=peerRoomState;detail.Text=peerRoomDetail;var running=peerRoomOperation is not null;copy.IsEnabled=running&&peerLease is not null;stop.IsEnabled=running&&!peerRoomOperation!.IsCancellationRequested;hostPassword.IsEnabled=guestPassword.IsEnabled=input.IsEnabled=paste.IsEnabled=create.IsEnabled=join.IsEnabled=instances.IsEnabled=name.IsEnabled=port.IsEnabled=detect.IsEnabled=launch.IsEnabled=!running;}
  state.Loaded+=(_,_)=>{PeerRoomChanged+=Update;Update();};state.Unloaded+=(_,_)=>PeerRoomChanged-=Update;Update();
  detect.Click+=async(_,_)=>
  {
   detect.IsEnabled=false;detected.Children.Clear();detected.Children.Add(T("正在监听本机 Minecraft 开放世界…",12));using var operation=new CancellationTokenSource();void Cancel(object s,RoutedEventArgs e)=>operation.Cancel();detected.Unloaded+=Cancel;
   try
   {
    var addresses=NetworkInterface.GetAllNetworkInterfaces().SelectMany(x=>x.GetIPProperties().UnicastAddresses).Select(x=>x.Address).ToHashSet();
    var worlds=await LanWorldDiscovery.ScanAsync(TimeSpan.FromSeconds(3),operation.Token);var local=worlds.Where(x=>IPAddress.IsLoopback(x.Endpoint.Address)||addresses.Contains(x.Endpoint.Address)).ToArray();detected.Children.Clear();
    if(local.Length==0)detected.Children.Add(T("未发现本机开放世界。请先在游戏中对局域网开放，也可以手动输入端口。",12));
    foreach(var world in local){var found=world;detected.Children.Add(B(world.Name+" · "+world.Endpoint.Port,()=>{setup.Visibility=Visibility.Visible;port.Text=found.Endpoint.Port.ToString();name.Text=found.Name.Length>40?found.Name[..40]:found.Name;}));}if(local.Length==1){port.Text=local[0].Endpoint.Port.ToString();setup.Visibility=Visibility.Visible;}if(local.Length==0)detected.Children.Add(B("手动填写开放端口",()=>setup.Visibility=Visibility.Visible));
   }catch(OperationCanceledException){}catch(Exception ex) when(ex is SocketException or NetworkInformationException or InvalidOperationException){detected.Children.Clear();detected.Children.Add(T("自动检测不可用，可手动填写开放端口。",12));}
   finally{detected.Unloaded-=Cancel;detect.IsEnabled=peerRoomOperation is null;}
  };
 }

 async void RunPeerRoom(GameInstance? instance,string name,int gamePort,PeerRoomInvite? incoming,string password="")
 {
  if(peerRoomOperation is not null){PeerState("已有房间连接，请先停止后再加入其他房间。");return;}
  using var operation=new CancellationTokenSource();peerRoomOperation=operation;peerLease=null;PeerState("正在准备联机…","");TcpListener? manifestListener=null;Task? serving=null;
  try
  {
   var room=incoming;
   if(room is null)
   {
    if(password.Length>0)ProtectedRoomAccess.Validate(gamePort);
    if(name.Length is 0 or >40||name.Any(char.IsControl))throw new InvalidDataException("房间名称应为 1–40 个可见字符。");
    if(await LanWorldDiscovery.ProbeAsync(new IPEndPoint(IPAddress.Loopback,gamePort),operation.Token)!=LanPortStatus.Reachable)throw new IOException("游戏端口无法连接，请先进入世界并对局域网开放。");
    PeerState("正在核对游戏与模组…");var snapshot=await Task.Run(()=>RoomEnvironment.ReadSnapshotAsync(InstanceLibrary.ResolveMetadata(instance!),operation.Token),operation.Token);
    var payload=RoomModManifest.Encode(snapshot.Mods)??throw new InvalidDataException("模组清单过大，无法分享。");manifestListener=new TcpListener(IPAddress.Loopback,0);manifestListener.Start(8);
    room=PeerRoomInvite.Create(name,gamePort,((IPEndPoint)manifestListener.LocalEndpoint).Port,snapshot.Profile,PeerRoomSettings.Load(data));serving=RoomModManifest.ServeAsync(manifestListener,room.Session,payload,operation.Token);
   }
   PeerState(incoming is null?"正在建立私密房间…":"正在连接朋友的房间…");
   await using var session=await PeerRoomSession.StartAsync(room,incoming is null,operation.Token);
   var renewAt=DateTime.UtcNow.AddSeconds(45);if(incoming is null){peerLease=await PeerDirectoryClient.Publish(room,password,operation.Token);PeerState("房间号 "+peerLease.Code,"正在连接共享节点，朋友接入后显示实际链路。");}
   else
   {
    PeerState("正在连接房主并核对环境…","正在尝试直连或中转，请保持房主游戏和启动器运行。");
    IReadOnlyList<RoomModFile>? mods=null;var connectDeadline=DateTime.UtcNow.AddSeconds(75);
    while(mods is null)
    {
     operation.Token.ThrowIfCancellationRequested();if(session.Exited)throw new IOException("联机组件已退出。");
     try{mods=await RoomModManifest.FetchAsync(new IPEndPoint(IPAddress.Loopback,session.ManifestPort),room.Session,room.Environment,operation.Token);}
     catch(Exception ex) when(ex is IOException or SocketException or OperationCanceledException&&!operation.IsCancellationRequested)
     {if(DateTime.UtcNow>=connectDeadline)throw new IOException("未能连接房主。请确认邀请未过期、房主仍在线，或更换双方可达的共享节点。",ex);await Task.Delay(500,operation.Token);}
    }
    PeerState("房主已连接，正在匹配本地游戏…");var games=library?.Items??Array.Empty<GameInstance>();var compatible=await Task.Run(()=>RoomEnvironment.FindCompatibleAsync(games,room.Environment,operation.Token),operation.Token);
    if(compatible is null)
    {
     PeerState("正在准备独立联机环境…");compatible=await InternetRoomPreparation.PrepareAsync(data,room.Environment,mods,new Progress<string>(message=>PeerState("正在准备独立联机环境…",message)),operation.Token);
     if(compatible is null)throw new InvalidDataException("当前房间环境无法自动准备，请先导入匹配版本和模组的实例。");
    }
    PeerState("已连接房主，游戏环境核对通过。",room.Name+" · "+room.Environment.GameVersion+" · "+room.Environment.Loader);
    ShowLocalGameLaunch(compatible,new IPEndPoint(IPAddress.Loopback,session.GamePort));
   }
   while(true)
   {
    operation.Token.ThrowIfCancellationRequested();if(session.Exited)throw new IOException("联机组件意外停止，请重新创建或加入房间。");
    if(peerLease is {} activeLease && DateTime.UtcNow>=renewAt){await PeerDirectoryClient.Update(activeLease,System.Net.Http.HttpMethod.Put,operation.Token);renewAt=DateTime.UtcNow.AddSeconds(45);}
    try{peerRoomDetail=await session.StatusAsync(operation.Token);PeerRoomChanged?.Invoke();}catch(Exception ex) when(ex is JsonException or IOException or OperationCanceledException&&!operation.IsCancellationRequested){}
    await Task.Delay(TimeSpan.FromSeconds(3),operation.Token);
   }
  }
  catch(OperationCanceledException) when(operation.IsCancellationRequested){PeerState("联机已停止。","");}
  catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or SocketException or JsonException or ArgumentException or OperationCanceledException or System.Net.Http.HttpRequestException or System.ComponentModel.Win32Exception){PeerState("联机未完成："+ex.Message,"可检查共享节点后重新创建或加入。");Status.Text=peerRoomState;}
  finally
  {
   operation.Cancel();if(peerLease is {} expired){try{await PeerDirectoryClient.Update(expired,System.Net.Http.HttpMethod.Delete,CancellationToken.None);}catch(Exception ex) when(ex is IOException or System.Net.Http.HttpRequestException or OperationCanceledException){}}try{if(serving is not null)await serving;}catch(Exception ex) when(ex is SocketException or IOException or OperationCanceledException){}finally{manifestListener?.Stop();}
   peerRoomOperation=null;peerLease=null;PeerRoomChanged?.Invoke();
  }
 }

 void ShowPeerNodeSettings()
 {
  ShowWorkspace("联机","异地联机",body=>
  {
   body.Children.Clear();body.Children.Add(T("异地联机 / 共享节点",12));body.Children.Add(T("共享节点设置",28,true));body.Children.Add(T("共享节点帮助设备发现彼此；可直连时优先直连，无法直连时可能中转。社区节点可用性会变化，设置对新建房间生效。",14));
   body.Children.Add(T("房间号服务地址",16,true));
   var directory=new TextBox{Text=LauncherSettings.Active.RoomDirectoryUrl,MaxLength=2048,Height=34};
   body.Children.Add(directory);
   body.Children.Add(T("双方使用相同的 HTTPS 服务地址。",12));
   var directoryStatus=T("",12);body.Children.Add(directoryStatus);
   body.Children.Add(B("保存服务地址",()=>{
    if(!Uri.TryCreate(directory.Text.Trim(),UriKind.Absolute,out var uri) || (uri.Scheme!="https" && !(uri.IsLoopback && uri.Scheme=="http")) || uri.UserInfo.Length>0 || uri.Query.Length>0 || uri.Fragment.Length>0){
     directoryStatus.Text="请输入有效的 HTTPS 服务地址。";return;
    }
    try{LauncherSettings.Save(data,LauncherSettings.Active with {RoomDirectoryUrl=uri.AbsoluteUri});directoryStatus.Text="服务地址已保存。";}
    catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){directoryStatus.Text=ex.Message;}
   }));
   string[] peers;try{peers=PeerRoomSettings.Load(data);}catch(Exception ex) when(ex is IOException or JsonException or InvalidDataException){peers=PeerRoomSettings.DefaultPeers;body.Children.Add(T("原设置无法读取，可重新保存节点列表。",12));}
   var input=new TextBox{Text=string.Join("\n",peers),AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=130,MaxLength=4096};AutomationProperties.SetAutomationId(input,"PeerNodeList");body.Children.Add(input);body.Children.Add(T("每行一个地址，最多 8 个；只使用你信任的社区或自有节点。房主的节点列表会随邀请一起提供给朋友。",12));var status=T("",13);body.Children.Add(status);var actions=new WrapPanel();
   actions.Children.Add(B("保存节点",()=>{try{PeerRoomSettings.Save(data,input.Text.Split('\n'));status.Text="节点已保存，新建房间时使用。";}catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException){status.Text=ex.Message;}},true));
   actions.Children.Add(B("恢复默认",()=>input.Text=string.Join("\n",PeerRoomSettings.DefaultPeers)));actions.Children.Add(B("返回异地联机",()=>ShowPeerRoom()));body.Children.Add(actions);
  });
 }
}
