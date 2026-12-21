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
 PeerRoomInvite? hostedPeerInvitation;
 string peerRoomState="先检测已开放的世界，再设置房间并邀请朋友。";
 string peerRoomDetail="";
 event Action? PeerRoomChanged;
 void PeerState(string state,string? detail=null){peerRoomState=state;if(detail is not null)peerRoomDetail=detail;PeerRoomChanged?.Invoke();}
 void ShowPeerRoom(string? invitation=null)=>ShowWorkspace("联机","异地联机",body=>PopulatePeerRoom(body,invitation));

 void PopulatePeerRoom(StackPanel body,string? invitation)
 {
  body.Children.Clear();body.Children.Add(T("联机 / 异地联机",12));body.Children.Add(T("和朋友一起玩",30,true));
  var state=T(peerRoomState,18,true);AutomationProperties.SetAutomationId(state,"PeerRoomState");body.Children.Add(state);var detail=T(peerRoomDetail,13);body.Children.Add(detail);
  var active=new WrapPanel();var copy=B("复制房间号 / 完整邀请",()=>{try{if(peerLease is not null || hostedPeerInvitation is not null){Clipboard.SetText(peerLease?.Code ?? hostedPeerInvitation!.Encode());Status.Text="联机邀请已复制，只发给要加入的朋友。";}}catch(System.Runtime.InteropServices.ExternalException){Status.Text="剪贴板暂不可用，请重试。";}});active.Children.Add(copy);
  var copyCrossLink=B("\u590d\u5236\u624b\u673a/\u7535\u8111\u9080\u8bf7\u94fe\u63a5",()=>{try{if(hostedPeerInvitation is null)throw new InvalidOperationException("\u53ea\u6709\u623f\u4e3b\u53ef\u5206\u4eab\u623f\u95f4\u9080\u8bf7\u94fe\u63a5\u3002");var link="dmjoin://invite?invite="+Uri.EscapeDataString(hostedPeerInvitation.Encode());Clipboard.SetText(link);Status.Text="\u624b\u673a/\u7535\u8111\u9080\u8bf7\u94fe\u63a5\u5df2\u590d\u5236\u3002";}catch(Exception ex) when(ex is InvalidOperationException or System.Runtime.InteropServices.ExternalException){Status.Text=ex.Message;}});active.Children.Add(copyCrossLink);
  var stop=B("停止联机",()=>{peerRoomOperation?.Cancel();PeerState("正在关闭联机连接…");});active.Children.Add(stop);body.Children.Add(active);
  var columns=new Grid();columns.ColumnDefinitions.Add(new());columns.ColumnDefinitions.Add(new(){Width=new GridLength(24)});columns.ColumnDefinitions.Add(new());
  var hosting=S();var hostHeading=new StackPanel{Orientation=Orientation.Horizontal};hostHeading.Children.Add(CubeIcon(28));var hostTitle=T("创建房间",21,true);hostTitle.Margin=new Thickness(10,0,0,12);hostHeading.Children.Add(hostTitle);hosting.Children.Add(hostHeading);hosting.Children.Add(T("先进入游戏世界，在菜单中选择「对局域网开放」。",13));var instances=RoomInstancePicker(library?.Selected);instances.Style=(Style)FindResource("PreviewCombo");instances.Height=36;instances.MinWidth=160;AutomationProperties.SetAutomationId(instances,"PeerHostInstance");hosting.Children.Add(instances);hosting.Children.Add(T("请选择当前开放世界所用的实例。",12));
  var launch=B("启动所选游戏",()=>{if((instances.SelectedItem as ComboBoxItem)?.Tag is GameInstance game)ShowUnifiedRoomHost();});hosting.Children.Add(launch);
  var name=new TextBox{Text="朋友的世界",MaxLength=40,Height=34};AutomationProperties.SetAutomationId(name,"PeerRoomName");hosting.Children.Add(T("房间名称",13));hosting.Children.Add(name);
  var setup=S();hosting.Children.Remove(name);hosting.Children.RemoveAt(hosting.Children.Count-1);setup.Children.Add(T("房间名称",13));setup.Children.Add(name);
  var port=new TextBox{Height=34,MaxLength=5};AutomationProperties.SetAutomationId(port,"PeerGamePort");setup.Children.Add(T("游戏开放端口",13));setup.Children.Add(port);
  var hostPassword=new PasswordBox{MaxLength=128};setup.Children.Add(T("房间密码（选填）",13));setup.Children.Add(hostPassword);hostPassword.Height=34;hostPassword.Padding=new Thickness(10,4,10,4);hostPassword.BorderBrush=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(157,185,222));
  var detect=B("自动查找本机开放世界",()=>{});hosting.Children.Add(detect);var detected=S();hosting.Children.Add(detected);
  var create=B("创建房间并生成房间号",()=>{if((instances.SelectedItem as ComboBoxItem)?.Tag is not GameInstance game){PeerState("请先导入或安装一个游戏实例。");return;}if(!int.TryParse(port.Text,out var number)||number is <=0 or >65535){PeerState("请检测本机世界，或填写游戏显示的开放端口。");return;}RunPeerRoom(game,name.Text.Trim(),number,null,hostPassword.Password);},true);AutomationProperties.SetAutomationId(create,"PeerCreate");setup.Children.Add(T(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DM_ROOM_DIRECTORY_URL")) && string.IsNullOrWhiteSpace(LauncherSettings.Active.RoomDirectoryUrl) ? "未配置短房间号服务时，使用完整邀请跨网络连接。" : "创建成功后显示 8 位房间号。",12));setup.Children.Add(create);setup.Visibility=Visibility.Collapsed;hosting.Children.Add(setup);columns.Children.Add(hosting);
  var joining=S();var joinHeading=new StackPanel{Orientation=Orientation.Horizontal};joinHeading.Children.Add(Glyph("\uE716",26));var joinTitle=T("加入朋友",21,true);joinTitle.Margin=new Thickness(10,0,0,12);joinHeading.Children.Add(joinTitle);joining.Children.Add(joinHeading);joining.Children.Add(T("输入好友的 8 位房间号，或粘贴完整 DMJOIN1 联机邀请。",13));
  var input=new TextBox{Text=invitation??"",Height=34,MaxLength=16384};AutomationProperties.SetAutomationId(input,"PeerInvitationInput");joining.Children.Add(input);input.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;System.Windows.Input.Keyboard.ClearFocus();}};
  var guestPassword=new PasswordBox{MaxLength=128};joining.Children.Add(T("房间密码（公开房间留空）",13));joining.Children.Add(guestPassword);guestPassword.Height=34;guestPassword.Padding=new Thickness(10,4,10,4);
  var paste=B("粘贴房间号 / 完整邀请",()=>{try{if(Clipboard.ContainsText())input.Text=Clipboard.GetText();}catch(System.Runtime.InteropServices.ExternalException){PeerState("剪贴板暂不可用，请重试。");}});joining.Children.Add(paste);
  var join=B("加入并启动",async ()=>{try{var room=LanRoomDirectory.NormalizeCode(input.Text) is {} code ? await PeerDirectoryClient.Resolve(code,guestPassword.Password,CancellationToken.None) : PeerRoomInvite.Parse(input.Text);if(!input.IsLoaded)return;RunPeerRoom(null,"",0,room,guestPanel:body);}catch(Exception ex) when(ex is IOException or InvalidDataException or System.Net.Http.HttpRequestException or OperationCanceledException){PeerState(ex.Message);}},true);AutomationProperties.SetAutomationId(join,"PeerJoin");joining.Children.Add(join);Grid.SetColumn(joining,2);columns.Children.Add(joining);var roomForms=JavaPreviewPanel(columns,14);body.Children.Add(roomForms);
  var returnRoom=B("\u8fd4\u56de\u6211\u7684\u623f\u95f4",()=>ShowLanRoomHost());returnRoom.Visibility=hostedLanRoom is not null?Visibility.Visible:Visibility.Collapsed;body.Children.Add(returnRoom);
  var footer=new WrapPanel();footer.Children.Add(B("共享节点设置",ShowPeerNodeSettings));footer.Children.Add(B("局域网大厅",()=>Show("联机")));footer.Children.Add(B("自建中继（高级）",ShowInternetRoom));body.Children.Add(footer);
  void Update(){roomForms.Visibility=hostedPeerInvitation is not null?Visibility.Collapsed:Visibility.Visible;state.Text=peerRoomState;detail.Text=peerRoomDetail;var running=peerRoomOperation is not null;copy.IsEnabled=running&&(peerLease is not null || hostedPeerInvitation is not null);copyCrossLink.IsEnabled=running&&hostedPeerInvitation is not null;stop.IsEnabled=running&&!peerRoomOperation!.IsCancellationRequested;hostPassword.IsEnabled=guestPassword.IsEnabled=input.IsEnabled=paste.IsEnabled=create.IsEnabled=join.IsEnabled=instances.IsEnabled=name.IsEnabled=port.IsEnabled=detect.IsEnabled=launch.IsEnabled=!running;}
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

 void RunPeerRoom(GameInstance? instance,string name,int gamePort,PeerRoomInvite? incoming,string password="",StackPanel? guestPanel=null)
  =>RunPeerRoomWithRoute(instance,name,gamePort,incoming,password,guestPanel,false);
 async void RunPeerRoomWithRoute(GameInstance? instance,string name,int gamePort,PeerRoomInvite? incoming,string password,StackPanel? guestPanel,bool preferHostTransfer)
 {
  if(peerRoomOperation is not null)
  {
   PeerState("已有房间连接，请先停止后再加入其他房间。");
   if(guestPanel is not null)
   {
    guestPanel.Children.Clear();guestPanel.Children.Add(T("加入并启动",28,true));
    var occupied=T(peerRoomState,16);guestPanel.Children.Add(occupied);
    guestPanel.Children.Add(B("管理当前联机",()=>ShowPeerRoom()));
    guestPanel.Children.Add(B("断开当前联机",()=>{peerRoomOperation?.Cancel();occupied.Text="正在断开当前联机，请稍后重新加入房间。";}));
    guestPanel.Children.Add(B("返回首页",()=>Show("启动")));
   }
   return;
  }
  using var operation=new CancellationTokenSource();
  TextBlock? guestStatus=null;
  ProgressBar? guestBar=null;Button? guestCancel=null;
  var gameStarted=false;
  void EndGuest(){if(ReferenceEquals(peerRoomOperation,operation))operation.Cancel();}
  RoutedEventHandler guestUnload=(_,_)=>{if(!gameStarted)operation.Cancel();};
  void UpdateGuest(){if(guestStatus is not null)guestStatus.Text=peerRoomState+"\n"+peerRoomDetail;}
  if(guestPanel is not null)
  {
   guestPanel.Children.Clear();guestPanel.Children.Add(T("加入并启动",28,true));
   guestStatus=T("正在连接房主…",16);guestPanel.Children.Add(guestStatus);
   guestBar=new ProgressBar{IsIndeterminate=true,Height=8,Margin=new Thickness(0,20,0,20)};guestPanel.Children.Add(guestBar);
   guestCancel=B("取消加入",()=>operation.Cancel());guestPanel.Children.Add(guestCancel);
   guestPanel.Children.Add(B("返回首页",()=>Show("启动")));
   guestPanel.Unloaded+=guestUnload;PeerRoomChanged+=UpdateGuest;
  }
  peerRoomOperation=operation;peerLease=null;PeerState("正在准备联机…","");TcpListener? manifestListener=null;Task? serving=null;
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
    PeerState("正在选择公共节点…");
    var peers=await PeerRoomSettings.SelectForHostAsync(data,new Progress<string>(message=>PeerState("正在准备跨网络连接…",message)),operation.Token);
    room=PeerRoomInvite.Create(name,gamePort,((IPEndPoint)manifestListener.LocalEndpoint).Port,snapshot.Profile,peers);serving=RoomModManifest.ServeAsync(manifestListener,room.Session,payload,operation.Token,RoomModManifest.SourceDirectory(InstanceLibrary.ResolveMetadata(instance!)),data,skinPlayer:SharingPlayer());
   }
   PeerState(incoming is null?"正在建立私密房间…":"正在按本机网络测试共享节点…");
   if(incoming is not null)
   {
    var known=PeerNodeCatalog.Candidates.ToDictionary(candidate=>candidate.Address,StringComparer.OrdinalIgnoreCase);
    var candidates=room.Peers.Select(address=>known.TryGetValue(address,out var candidate)?candidate:new PeerNodeCandidate(address,false));
    var peers=await PeerNodeSelector.SelectAsync(candidates,room.Peers,new Progress<string>(message=>PeerState("正在按本机网络测试共享节点…",message)),operation.Token);
    room=room with{Peers=peers};
   }
   await using var session=await PeerRoomSession.StartAsync(room,incoming is null,operation.Token);
   var renewAt=DateTime.UtcNow.AddSeconds(45);if(incoming is null){hostedPeerInvitation=room;AvatarEvents.Signal("house");if(PeerDirectoryClient.IsConfigured)peerLease=await PeerDirectoryClient.Publish(room,password,operation.Token);else if(password.Length>0)throw new IOException("密码房间需要房间号服务；可先留空密码，使用私密完整邀请联机。");PeerState(peerLease is null ? "跨网络邀请已准备好，请复制完整邀请发给朋友。" : "房间号 "+peerLease.Code,"正在连接共享节点，朋友接入后显示实际链路。");}
   else
   {
    var resources=new RoomResourceRoute(new IPEndPoint(IPAddress.Loopback,session.ManifestPort),room.Session,preferHostTransfer);
    PeerState("正在连接房主并核对环境…","正在尝试直连或中转，请保持房主游戏和启动器运行。");
    IReadOnlyList<RoomModFile>? mods=null;var connectDeadline=DateTime.UtcNow.AddSeconds(75);
    var actualConnectionState="尚未取得组网状态";
    while(mods is null)
    {
     operation.Token.ThrowIfCancellationRequested();if(session.Exited)throw new IOException("联机组件已退出。");
     try{mods=await RoomModManifest.FetchAsync(new IPEndPoint(IPAddress.Loopback,session.ManifestPort),room.Session,room.Environment,operation.Token);}
     catch(Exception ex) when(ex is IOException or SocketException or OperationCanceledException&&!operation.IsCancellationRequested)
     {
      try{actualConnectionState=await session.StatusAsync(operation.Token);}
      catch(Exception stateError)when(stateError is IOException or JsonException or OperationCanceledException&&!operation.IsCancellationRequested){actualConnectionState="组网状态暂不可查询";}
      PeerState("正在连接房主并读取环境…",actualConnectionState.Replace("等待朋友加入","等待房主")+"\n最近一次环境请求："+RedactDiagnostic(ex.Message));
      if(DateTime.UtcNow>=connectDeadline)throw new IOException("未能读取房主环境。\n实际组网状态："+actualConnectionState+"\n环境服务返回："+RedactDiagnostic(ex.Message)+"\n请确认房主仍在分享，并使用房主本次重新创建的完整邀请。",ex);
      await Task.Delay(500,operation.Token);
     }
    }
    PeerState("房主已连接，正在匹配本地游戏…");var games=library?.Items??Array.Empty<GameInstance>();var compatible=await Task.Run(()=>RoomEnvironment.FindCompatibleAsync(games,room.Environment,operation.Token),operation.Token);
    if(compatible is null)
    {
     PeerState("正在准备独立联机环境…");compatible=await InternetRoomPreparation.PrepareAsync(data,room.Environment,mods,new Progress<string>(message=>PeerState("正在准备独立联机环境…",message)),operation.Token, modEndpoint: resources.Endpoint, roomSession: room.Session,resourceRoute:resources);
     if(compatible is null)throw new InvalidDataException("当前房间环境无法自动准备，请先导入匹配版本和模组的实例。");
    }
    PeerState("已连接房主，游戏环境核对通过。",room.Name+" · "+room.Environment.GameVersion+" · "+room.Environment.Loader);
    if(guestPanel is null)ShowLocalGameLaunch(compatible,new IPEndPoint(IPAddress.Loopback,session.GamePort));
    else
    {
     PeerRoomChanged-=UpdateGuest;
     PopulateLocalGameLaunchWithResources(guestPanel,compatible,new IPEndPoint(IPAddress.Loopback,session.GamePort),_=>
     {
      gameStarted=true;guestPanel.Unloaded-=guestUnload;
     },guestCancellation:operation.Token,guestLaunchFailed:EndGuest,guestFinished:()=>{gameStarted=false;EndGuest();},resources:resources);
    }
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
  catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or SocketException or JsonException or ArgumentException or OperationCanceledException or System.Net.Http.HttpRequestException or System.ComponentModel.Win32Exception)
  {
   PeerState("联机未完成："+ex.Message,"可检查共享节点后重新创建或加入。");Status.Text=peerRoomState;
   try{var logRoot=InstancePaths.Inside(data,"logs");Directory.CreateDirectory(logRoot);var logPath=InstancePaths.Inside(logRoot,"peer-room-error.log");File.WriteAllText(logPath,RedactDiagnostic(DateTimeOffset.Now+"\n"+peerRoomState+"\n"+ex));}
   catch(Exception logError)when(logError is IOException or UnauthorizedAccessException){ }
  }
  finally
  {
   if(guestPanel is not null)
   {
    if(guestBar is not null)guestBar.IsIndeterminate=false;
    if(guestCancel is not null)guestCancel.IsEnabled=false;
    guestPanel.Unloaded-=guestUnload;PeerRoomChanged-=UpdateGuest;
    if(guestStatus is not null)guestStatus.Text=peerRoomState+"\n"+peerRoomDetail;
    if(!gameStarted)
    {
     if(guestStatus is not null && !guestPanel.Children.Contains(guestStatus))guestPanel.Children.Add(T(peerRoomState,14));
     guestPanel.Children.Add(B("重试加入",()=>RunPeerRoomWithRoute(null,"",0,incoming,"",guestPanel,preferHostTransfer),true));
    }
   }
   operation.Cancel();if(peerLease is {} expired){try{await PeerDirectoryClient.Update(expired,System.Net.Http.HttpMethod.Delete,CancellationToken.None);}catch(Exception ex) when(ex is IOException or System.Net.Http.HttpRequestException or OperationCanceledException){}}try{if(serving is not null)await serving;}catch(Exception ex) when(ex is SocketException or IOException or OperationCanceledException){}finally{manifestListener?.Stop();}
   peerRoomOperation=null;peerLease=null;hostedPeerInvitation=null;PeerRoomChanged?.Invoke();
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


