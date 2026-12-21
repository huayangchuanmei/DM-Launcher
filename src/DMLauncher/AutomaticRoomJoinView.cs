using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Controls;

namespace DMLauncher;

public partial class MainWindow
{
 async void PopulateAutomaticRoomJoin(StackPanel panel,LanRoomLookup located)
 {
  panel.Children.Clear();
  panel.Children.Add(T("正在匹配房主的游戏环境",28,true));
  var status=T("正在检查游戏版本、加载器与模组…",15);panel.Children.Add(status);
  var bar=new ProgressBar{IsIndeterminate=true,Height=8,Margin=new Thickness(0,24,0,20)};
  panel.Children.Add(bar);
  using var operation=new CancellationTokenSource();
  var cancel=B("取消",()=>operation.Cancel());panel.Children.Add(cancel);
  RoutedEventHandler unload=(_,_)=>operation.Cancel();panel.Unloaded+=unload;
  try
  {
   var room=located.Offer ?? throw new IOException("房间信息不可用。");
   var endpoint=located.Endpoint ?? throw new IOException("房主地址不可用。");
   var required=room.Environment ?? throw new IOException("房主尚未分享游戏环境，请房主选择世界所用实例后重新建房。");
   var resources=room.ManifestPort is int sharedPort?new RoomResourceRoute(new IPEndPoint(endpoint.Address,sharedPort),room.Session,true):null;
   var progress=new Progress<string>(message=>status.Text=message);
   var games=library?.Items??Array.Empty<GameInstance>();
   var compatible=await Task.Run(()=>RoomEnvironment.FindCompatibleAsync(games,required,operation.Token),operation.Token);
   if(compatible is null)
   {
    status.Text="正在获取房主模组清单…";
    IReadOnlyList<RoomModFile> mods=Array.Empty<RoomModFile>();
    if(required.ModCount>0)
    {
     if(room.ManifestPort is not int manifestPort)throw new IOException("房主没有提供模组清单，请房主重新创建房间。");
     mods=await RoomModManifest.FetchAsync(new IPEndPoint(endpoint.Address,manifestPort),room.Session,required,operation.Token);
    }
    compatible=await InternetRoomPreparation.PrepareAsync(data,required,mods,progress,operation.Token, modEndpoint: room.ManifestPort is int hostPort ? new IPEndPoint(endpoint.Address, hostPort) : null, roomSession: room.Session,resourceRoute:resources)
     ?? throw new IOException("此房间环境暂时无法自动准备。");
   }
   operation.Token.ThrowIfCancellationRequested();
   status.Text="正在连接房主…";
   if(await LanWorldDiscovery.ProbeAsync(endpoint,operation.Token)!=LanPortStatus.Reachable)
   {
    if(LanRoomDirectory.Fallback(room) is{} fallback){panel.Unloaded-=unload;PopulatePeerJoinWithRoute(panel,fallback.Encode(),true);return;}
    throw new IOException("房主游戏端口不可达，请确认世界仍在开放，并检查 Java 防火墙权限。");
   }
   operation.Token.ThrowIfCancellationRequested();
   var current=await LanRoomDirectory.FindAsync(room.Code,TimeSpan.FromSeconds(3),operation.Token,room.Session);
   if(current.State!=LanRoomLookupState.Found || current.Endpoint is null || !current.Endpoint.Equals(endpoint))throw new IOException("房间已关闭或地址发生变化，请重新查找房间。");
   panel.Unloaded-=unload;
   var launchLifetime=new CancellationTokenSource();
   RoutedEventHandler launchUnload=(_,_)=>launchLifetime.Cancel();
   panel.Unloaded+=launchUnload;
   PopulateLocalGameLaunchWithResources(panel,compatible,endpoint,_=>{panel.Unloaded-=launchUnload;},guestCancellation: launchLifetime.Token,guestFinished:()=>
   {
    panel.Unloaded-=launchUnload;launchLifetime.Dispose();
    panel.Children.Add(B("重新加入房间",()=>PopulateAutomaticRoomJoin(panel,located),true));
   },resources:resources);
  }
  catch(OperationCanceledException){status.Text="已取消匹配。";bar.IsIndeterminate=false;}
  catch(Exception ex) when(ex is IOException or SocketException or InvalidDataException or System.Net.Http.HttpRequestException or UnauthorizedAccessException or ArgumentException or TimeoutException)
  {
   var stage=status.Text;
   var detail=ex is EndOfStreamException?"房主环境清单或 Mod 传输提前中断。请确认房主仍在分享，且建房后没有修复或更改 Mod；更改后需要重新建房。":ex.Message;
   status.Text="自动匹配未完成："+detail;bar.IsIndeterminate=false;
   panel.Children.Add(T("失败阶段："+stage,15,true));
   panel.Children.Add(new TextBox{IsReadOnly=true,Text=RedactDiagnostic(ex.ToString()),TextWrapping=TextWrapping.Wrap,Height=150,VerticalContentAlignment=VerticalAlignment.Top,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
   try{Directory.CreateDirectory(Path.Combine(data,"logs"));File.WriteAllText(Path.Combine(data,"logs","room-join-error.txt"),RedactDiagnostic(DateTimeOffset.Now+"\n阶段："+stage+"\n"+ex));}catch(IOException){}
   panel.Children.Add(B("重试",()=>PopulateAutomaticRoomJoin(panel,located),true));
  }
  finally{panel.Unloaded-=unload;cancel.IsEnabled=false;}
 }
}
