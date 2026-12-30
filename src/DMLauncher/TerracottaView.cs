using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace DMLauncher;

public partial class MainWindow
{
 static readonly Regex TerraCode = new(@"U/[A-Z0-9]{4}(-[A-Z0-9]{4}){3}",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
 static bool IsTerraCode(string text)=>TerraCode.IsMatch(text);
 bool terraSession;
 static readonly HttpClient TerraHttp = new(new HttpClientHandler{UseProxy=false,AllowAutoRedirect=false})
 { Timeout=TimeSpan.FromSeconds(4) };

 static async Task<JsonElement> TerraGet(string root,string path,CancellationToken token)
 {
  var json=await TerraHttp.GetStringAsync(root+path,token);
  return JsonSerializer.Deserialize<JsonElement>(json);
 }

 static async Task<string> TerraStart(CancellationToken token)
 {
  var file=Path.Combine(Path.GetTempPath(),"terracotta","terracotta.lock");
  var dir=Path.Combine(AppContext.BaseDirectory,"components","terracotta");
  for(int i=0;i<60;i++)
  {
   token.ThrowIfCancellationRequested();
   try
   {
    using var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
    int high=stream.ReadByte(),low=stream.ReadByte();
    if(high>=0&&low>=0)
    {
     string root="http://127.0.0.1:"+(high*256+low);
     var meta=await TerraGet(root,"/meta",token);
     if(meta.GetProperty("version").GetString()!="0.4.2")
      throw new InvalidOperationException("请先关闭其他版本的陶瓦联机");
     return root;
    }
   }
   catch(Exception e) when(e is IOException or HttpRequestException){}
   if(i==0)
   {
    var report=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".json");
    using var process=Process.Start(new ProcessStartInfo(Path.Combine(dir,"terracotta-0.4.2-windows-x86_64.exe"))
     {ArgumentList={"--hmcl",report},WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
    if(process!=null){await process.WaitForExitAsync(token).WaitAsync(TimeSpan.FromSeconds(8),token);if(File.Exists(report))File.Delete(report);}
   }
   await Task.Delay(250,token);
  }
  throw new TimeoutException("陶瓦没有响应，请检查组件是否完整");
 }

 void ShowTerra(string initial)
 {
  ShowWorkspace("联机","我的房间",body=>RoomConnection(body,initial));
 }
 void RoomConnection(StackPanel body,string initial)
 {
  body.Children.Clear();
  var code=TerraCode.Match(initial).Value.ToUpperInvariant();
  bool guest=code.Length>0;
  var title=T(guest?"加入房间":"我的房间",26,true);
  body.Children.Add(title);
  var status=T("正在准备联机…",15,true);
  Action<int,string> progress=(_,message)=>status.Text=message;
  if(guest){
   body.Children.Add(RoomSyncCard(status,out var update));
   progress=update;
   progress(0,"正在准备联机组件…");
  }else body.Children.Add(status);
  var address=new TextBox{IsReadOnly=true};
  var share=RoomShareCard(address);
  share.Visibility=guest?Visibility.Collapsed:Visibility.Visible;
  // Keep the host layout stable while Minecraft owns the foreground.
  if(!guest)share.Loaded+=(_,_)=>{
   if(PresentationSource.FromVisual(share) is not System.Windows.Interop.HwndSource source||source.CompositionTarget is not {} target)return;
   var previous=target.RenderMode;
   target.RenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
   void Restore(object sender,RoutedEventArgs e){
    share.Unloaded-=Restore;
    if(!source.IsDisposed&&source.CompositionTarget==target)target.RenderMode=previous;
   }
   share.Unloaded+=Restore;
  };
  body.Children.Add(share);
  var actions=new WrapPanel();
  body.Children.Add(actions);
  var lifetime=new CancellationTokenSource();
  var token=lifetime.Token;
  void Leave(object sender,RoutedEventArgs args)=>lifetime.Cancel();
  status.Unloaded+=Leave;
  string root="",kind="";
  bool busy=false,failed=false,syncing=false,attempted=false;
  IPEndPoint? endpoint=null;
  Button host=null!,join=null!,stop=null!,play=null!,retry=null!;
  host=B("创建房间",()=>_=Run("/state/scanning"),true);
  join=B("重新连接",()=>_=Run(JoinPath()),true);
  retry=B("重新同步",()=>_=Sync(),true);
  CancellationTokenSource? syncAttempt=null;
  play=B("使用所选游戏加入",()=>{
   if(library?.Selected is not {} selected){status.Text="请先在启动页选择游戏";return;}
   if(syncing)syncAttempt?.Cancel();
   ShowLocalGameLaunch(selected,endpoint);
  },true);
  stop=B("断开联机",()=>_=Run("/state/ide"));
  actions.Children.Add(guest?join:host);
  actions.Children.Add(retry);
  actions.Children.Add(play);
  actions.Children.Add(B("返回联机大厅",()=>Show("联机","联机大厅")));
  actions.Children.Add(stop);
  var attribution=T("Terracotta 陶瓦联机 0.4.2 © burningtnt 及贡献者",12);
  attribution.Margin=new Thickness(0,18,0,0);
  body.Children.Add(attribution);
  string JoinPath()=>"/state/guesting?room="+Uri.EscapeDataString(code)+"&player="+Uri.EscapeDataString(CurrentIdentity);
  void Enable()
  {
   host.Visibility=join.Visibility=kind=="waiting"||kind=="exception"||failed&&kind==""?Visibility.Visible:Visibility.Collapsed;
   host.IsEnabled=join.IsEnabled=!busy;
   stop.Visibility=kind==""||kind=="waiting"?Visibility.Collapsed:Visibility.Visible;
   stop.IsEnabled=!busy&&!syncing;
   share.Visibility=!guest||kind=="host-ok"?Visibility.Visible:Visibility.Collapsed;
   play.Visibility=endpoint!=null&&(!guest||failed||syncing)?Visibility.Visible:Visibility.Collapsed;
   retry.Visibility=guest&&failed&&endpoint!=null?Visibility.Visible:Visibility.Collapsed;
   retry.IsEnabled=!busy&&!syncing;
  }
  async Task Sync(bool fallback=false)
  {
   if(syncing||(!fallback&&endpoint==null)||token.IsCancellationRequested)return;
   using var current=CancellationTokenSource.CreateLinkedTokenSource(token);
   syncAttempt=current;
   attempted=syncing=true;failed=false;Enable();
   try{
    progress(1,"正在读取房主的游戏版本和模组清单…");
    await SyncTerraGuestAsync(code,endpoint,progress,current.Token);
   }catch(OperationCanceledException)when(current.IsCancellationRequested){failed=true;
   }catch(Exception e)when(!token.IsCancellationRequested){failed=true;progress(-1,e.Message);}
   catch(Exception)when(token.IsCancellationRequested){}
   finally{syncAttempt=null;syncing=false;Enable();}
  }
  async Task Run(string action)
  {
   if(busy||token.IsCancellationRequested)return;
   busy=true;Enable();
   try
   {
    if(root=="")root=await TerraStart(token);
    var data=await TerraGet(root,"/state",token);
    if(action is not ("" or "/state/ide")&&data.GetProperty("state").GetString()=="exception"){
     await TerraHttp.GetStringAsync(root+"/state/ide",token);
     data=await TerraGet(root,"/state",token);
    }
    if(action!="")
    {
     if(action!="/state/ide"&&data.GetProperty("state").GetString()!="waiting"&&guest){
      kind="occupied";failed=true;progress(-1,"已有联机正在运行，请先断开再加入新房间。");return;
     }
     if(action=="/state/ide"||data.GetProperty("state").GetString()=="waiting"){
      if(guest)progress(0,"正在建立连接…");
      await TerraHttp.GetStringAsync(root+action,token);
      data=await TerraGet(root,"/state",token);
     }
    }
    var next=data.GetProperty("state").GetString()??"";
    var room=next=="host-ok"&&data.TryGetProperty("room",out var key)?key.GetString()?.Trim():null;
    if(next=="host-ok"&&string.IsNullOrEmpty(room))next="host-code-pending";
    if(next=="host-scanning" && sharedGame is {} host){
     try{
      var local=await Task.Run(()=>HostedWorldLog.ReadTracked(host),token);
      if(local!=null && !token.IsCancellationRequested){
       using var socket=new System.Net.Sockets.UdpClient();
       var packet=System.Text.Encoding.UTF8.GetBytes($"[MOTD]DM[/MOTD][AD]{local.Endpoint.Port}[/AD]");
       await socket.SendAsync(packet,new IPEndPoint(IPAddress.Loopback,4445),token);
      }
     }catch(Exception e) when(e is IOException or UnauthorizedAccessException or System.Net.Sockets.SocketException or InvalidOperationException){}
    }
    if(next==kind&&action==""&&(kind!="host-ok"||address.Text==room&&advertising==room))return;
    endpoint=null;kind=next;failed=false;
    terraSession=kind is not ("waiting" or "exception");
    if(action=="/state/ide"&&!terraSession){
     AdvertiseWorld(null,root);
     if(guest){attempted=false;progress(-1,"联机已断开，可以重新连接。");return;}
     ShowUnifiedRoomHost();return;
    }
    address.Text=room??"";
    AdvertiseWorld(kind=="host-ok"?address.Text:null,root);
    if(kind=="guest-ok"&&IPEndPoint.TryParse(data.GetProperty("url").GetString()??"",out var ep)&&ep.Address.Equals(IPAddress.Loopback))
     endpoint=new IPEndPoint(IPAddress.Loopback,ep.Port==0?25565:ep.Port);
    var message=kind switch{
     "waiting"=>guest?"连接已结束，请重新连接。":"点击创建房间，检测已开放的游戏世界。",
     "host-scanning"=>"正在检测世界…进入地图后会尝试自动开放。若未检测到，请在暂停菜单中对局域网开放。",
     "host-code-pending"=>"已检测到世界，正在获取联机码…",
     "host-starting"=>"已发现世界，正在创建房间…",
     "host-ok"=>"房间已开放 · 离开此页面后仍可联机",
     "guest-connecting" or "guest-starting"=>"正在连接房主…",
     "guest-ok"=>endpoint==null?"房间地址无效，请断开后重试。":"已连接房主",
     "exception"=>"连接中断，请检查房主是否已开放世界，断开后重试。",
     _=>"正在准备联机…"};
    if(guest){
     failed=kind is "waiting" or "exception"||kind=="guest-ok"&&endpoint==null;
     progress(failed?-1:0,message);
     if(kind=="exception" && data.TryGetProperty("type",out var error) &&
        error.ValueKind==JsonValueKind.Number && error.TryGetInt32(out var value) && value==0){
      progress(0,"陶瓦未连通房主，正在尝试备用连接…");
      await Sync(true);
     }
     else if(endpoint!=null&&!attempted)await Sync();
     if(endpoint==null)attempted=false;
    }else status.Text=message;
   }
   catch(Exception) when(token.IsCancellationRequested){}
   catch(Exception e)
   {
    failed=true;progress(-1,"联机未完成 · "+e.Message);
    address.Clear();root="";kind="";endpoint=null;attempted=false;
   }
   finally{busy=false;Enable();}
  }
  async Task Watch()
  {
   try{
    bool creating=!guest&&!terraSession;
    int restarts=0;
    await Run(guest?JoinPath():creating?"/state/scanning":"");
    while(!token.IsCancellationRequested){
     await Task.Delay(1200,token);
     if(kind=="occupied"||syncing||busy)continue;
     if(kind=="host-ok")creating=false;
     if(creating&&(kind=="waiting"||kind=="exception")&&restarts<3){
      restarts++;await Run("/state/scanning");
     }else await Run("");
    }}
   catch(OperationCanceledException){}
   finally{status.Unloaded-=Leave;lifetime.Dispose();}
  }
  Enable();_=Watch();
 }
}
