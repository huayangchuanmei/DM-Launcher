using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace DMLauncher;

public partial class MainWindow
{
 CancellationTokenSource? lanRoomPublishing;
 LanRoomOffer? hostedLanRoom;
 LanRoomOffer? endedLanRoom;
 string? publishedLanRoomInstanceId;
 LanRoomLookup? locatedLanRoom;
 string lanHostStatus = "";
 event Action? LanHostChanged;

 async void StartLanRoom(LanRoomOffer offer, GameInstance? instance,int? ownerProcess=null,bool prepareCross=true)
 {
  if (lanRoomPublishing is not null) return;
  using var operation = new CancellationTokenSource();
  lanRoomPublishing = operation;
  automaticCrossOwner=null;automaticCrossOperation=null;unifiedPublicationCode=null;preparingUnifiedCode=false;
  PeerRoomChanged+=SynchronizePublishedRoom;
  endedLanRoom = null;
  lanHostStatus = instance is null ? "正在检查本机游戏端口…" : "正在读取所选实例并计算 Mod 指纹…";
  LanHostChanged?.Invoke();
  using var manifestLifetime = CancellationTokenSource.CreateLinkedTokenSource(operation.Token);
  TcpListener? manifestListener = null;
  Task? manifestServer = null;
  try
  {
   if (instance is not null)
   {
    var snapshot = await Task.Run(() => RoomEnvironment.ReadSnapshotAsync(instance, operation.Token), operation.Token);
    operation.Token.ThrowIfCancellationRequested();
    offer = offer with { Environment = snapshot.Profile };
    if (RoomModManifest.Encode(snapshot.Mods) is { } payload)
    {
     manifestListener = new TcpListener(IPAddress.Any, 0);
     manifestListener.Start(8);
     offer = offer with { ManifestPort = ((IPEndPoint)manifestListener.LocalEndpoint).Port };
     manifestServer = RoomModManifest.ServeAsync(manifestListener, offer.Session, payload, manifestLifetime.Token, RoomModManifest.SourceDirectory(instance),data,skinPlayer:SharingPlayer());
    }
    lanHostStatus = "正在检查本机游戏端口…";
    LanHostChanged?.Invoke();
   }
   var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
   var publishing = LanRoomDirectory.PublishAsync(offer, operation.Token, () => ready.TrySetResult(),()=>PublishedRoomCode(offer),()=>PublishedFallback(offer));
   if (await Task.WhenAny(ready.Task, publishing) == ready.Task && !operation.IsCancellationRequested)
   {
    hostedLanRoom = offer;AvatarEvents.Signal("house");
    publishedLanRoomInstanceId = instance?.Id;
    if(instance is not null&&prepareCross)RetryPublishedCross(offer);
    lanHostStatus = $"正在分享「{offer.Name}」 · 房间号 {offer.Code[..4]} {offer.Code[4..]}";
    LanHostChanged?.Invoke();
   }
   while(!publishing.IsCompleted)
   {
    await Task.WhenAny(publishing,Task.Delay(1000));
    if(ownerProcess is int pid && !GameListenerOwner.Owns(pid,offer.GamePort)){operation.Cancel();lanHostStatus="游戏世界已关闭，房间号已失效。";break;}
   }
   await publishing;
   lanHostStatus = "已停止分享房间。";
  }
  catch (OperationCanceledException) when (operation.IsCancellationRequested) { lanHostStatus = "已停止分享房间。"; }
  catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
  {
   lanHostStatus = "创建失败："+RedactDiagnostic(ex.Message);
  }
  catch (InvalidOperationException ex) { lanHostStatus = ex.Message; }
  catch (Exception ex) when (ex is SocketException or NetworkInformationException or System.ComponentModel.Win32Exception)
  {
   lanHostStatus = "无法分享房间，请检查本机网络或 Windows 网络权限。";
  }
  finally
  {
   PeerRoomChanged-=SynchronizePublishedRoom;
   StopPublishedCross(offer.Session);
   automaticCrossOwner=null;automaticCrossOperation=null;unifiedPublicationCode=null;preparingUnifiedCode=false;
   manifestLifetime.Cancel();
   try { if (manifestServer is not null) await manifestServer; }
   catch (SocketException) { }
   finally { manifestListener?.Stop(); }
   endedLanRoom = null;
   publishedLanRoomInstanceId = null;
   hostedLanRoom = null;
   lanRoomPublishing = null;
   Status.Text=lanHostStatus;LanHostChanged?.Invoke();
  }
 }

 void StopLanRoom()
 {
  if (lanRoomPublishing is null || lanRoomPublishing.IsCancellationRequested) return;
  lanRoomPublishing.Cancel();
  lanHostStatus = "正在停止分享…";
  LanHostChanged?.Invoke();
 }

 void ShowLanRoomLookup(string code, Guid? expectedSession = null)
 {
  locatedLanRoom = null;
  ShowWorkspace("联机", "房间详情", panel => PopulateLanRoomLookup(panel, code, expectedSession));
 }

 async void PopulateLanRoomLookup(StackPanel panel, string code, Guid? expectedSession)
 {
  panel.Children.Clear();
  panel.Children.Add(T($"正在查找房间 {code[..4]} {code[4..]}", 25, true));
  var feedback = T("正在监听同一局域网内的房间广播…", 14);
  panel.Children.Add(feedback);
  panel.Children.Add(B("返回联机大厅", () => Show("联机")));
  using var operation = new CancellationTokenSource();
  RoutedEventHandler cancel = (_, _) => operation.Cancel();
  feedback.Unloaded += cancel;
  try
  {
   var result = await LanRoomDirectory.FindAsync(code, TimeSpan.FromSeconds(3), operation.Token, expectedSession);
   if (operation.IsCancellationRequested || !panel.Children.Contains(feedback)) return;
   if (result.State == LanRoomLookupState.Found)
   {
    locatedLanRoom = result;
    PopulateAutomaticRoomJoin(panel,result);
    return;
   }
   if(result.State==LanRoomLookupState.Missing && expectedSession is null){PopulatePeerRoomLookup(panel,code);return;}
   if(result.State==LanRoomLookupState.Unreachable && result.Offer is{} unreachable)
   {
    try{System.IO.Directory.CreateDirectory(System.IO.Path.Combine(data,"logs"));System.IO.File.WriteAllText(System.IO.Path.Combine(data,"logs","lan-port-check.log"),$"{DateTimeOffset.Now:O}\nLAN TCP probes: {result.Failure}\nFallback ready: {LanRoomDirectory.Fallback(unreachable) is not null}");}catch(Exception logError)when(logError is System.IO.IOException or UnauthorizedAccessException){}
    if(LanRoomDirectory.Fallback(unreachable) is{} fallback)
    {
     feedback.Unloaded-=cancel;
     PopulatePeerJoinWithRoute(panel,fallback.Encode(),true);return;
    }
   }
   feedback.Text = result.State switch
   {
    LanRoomLookupState.Ambiguous => "附近有同号房间，请房主停止分享后重新创建房间。",
    LanRoomLookupState.Changed => "此号码已对应另一个房间。请返回联机大厅刷新列表。",
    LanRoomLookupState.Unreachable => "已发现房主，但局域网游戏连接未通过。备用连接尚未就绪，请稍后重新查找；若持续失败，请检查房主 Java 的防火墙权限或路由器设备隔离。",
    _ => "未在同一局域网收到这个房间号。请确认房主正在分享，且两台电脑连接同一网络。"
   };
   if(result.State==LanRoomLookupState.Unreachable&&result.Failure is{} failure)panel.Children.Add(T("连接检测："+failure,14));
   if (result.State != LanRoomLookupState.Changed)
    panel.Children.Add(B("重新查找", () => ShowLanRoomLookup(code, expectedSession)));
  }
  catch (OperationCanceledException) { }
  catch (InvalidOperationException ex) { feedback.Text = ex.Message; }
  catch (Exception ex) when (ex is SocketException or NetworkInformationException or System.ComponentModel.Win32Exception)
  {
   feedback.Text = "无法扫描房间，请检查本机网络或 Windows 网络权限。";
   panel.Children.Add(B("重新查找", () => ShowLanRoomLookup(code, expectedSession)));
  }
  finally { feedback.Unloaded -= cancel; }
 }

 void CopyLanRoomValue(string value)
 {
  try { Clipboard.SetText(value); Status.Text = "已复制。"; }
  catch (ExternalException) { Status.Text = "剪贴板暂不可用，可手动复制。"; }
 }
}
