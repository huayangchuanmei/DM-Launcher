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
  RoutedEventHandler unload=(_,_)=>operation.Cancel();status.Unloaded+=unload;
  try
  {
   var room=located.Offer ?? throw new IOException("房间信息不可用。");
   var endpoint=located.Endpoint ?? throw new IOException("房主地址不可用。");
   var required=room.Environment ?? throw new IOException("房主尚未分享游戏环境，请房主选择世界所用实例后重新建房。");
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
    compatible=await InternetRoomPreparation.PrepareAsync(data,required,mods,progress,operation.Token)
     ?? throw new IOException("此房间环境暂时无法自动准备。");
   }
   operation.Token.ThrowIfCancellationRequested();
   status.Text="正在连接房主…";
   if(await LanWorldDiscovery.ProbeAsync(endpoint,operation.Token)!=LanPortStatus.Reachable)
    throw new IOException("房主游戏端口不可达，请确认世界仍在开放。");
   operation.Token.ThrowIfCancellationRequested();
   var current=await LanRoomDirectory.FindAsync(room.Code,TimeSpan.FromSeconds(3),operation.Token,room.Session);
   if(current.State!=LanRoomLookupState.Found || current.Endpoint is null || !current.Endpoint.Equals(endpoint))throw new IOException("房间已关闭或地址发生变化，请重新查找房间。");
   status.Unloaded-=unload;
   ShowLocalGameLaunch(compatible,endpoint);
  }
  catch(OperationCanceledException){status.Text="已取消匹配。";bar.IsIndeterminate=false;}
  catch(Exception ex) when(ex is IOException or SocketException or InvalidDataException or System.Net.Http.HttpRequestException or UnauthorizedAccessException or ArgumentException)
  {
   status.Text="自动匹配未完成："+ex.Message;bar.IsIndeterminate=false;
   panel.Children.Add(B("重试",()=>PopulateAutomaticRoomJoin(panel,located),true));
  }
  finally{status.Unloaded-=unload;cancel.IsEnabled=false;}
 }
}
