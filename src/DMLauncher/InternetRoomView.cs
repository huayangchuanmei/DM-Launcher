using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace DMLauncher;

public partial class MainWindow
{
 CancellationTokenSource? internetOperation;
 sealed record InternetServiceSettings(string Address, string? HostCredential);

 void ShowInternetRoom()
 {
  ShowWorkspace("联机", "房间详情", panel =>
  {
   panel.Children.Clear();
   panel.Children.Add(T("跨地区联机", 28, true));
   var status = T("选择首页游戏实例后，可创建房间或输入朋友的房间号。");
   panel.Children.Add(status);
   var code = new TextBox { MaxLength = 8 };
   panel.Children.Add(T("房间号"));
   panel.Children.Add(code);
   var port = new TextBox { MaxLength = 5 };
   panel.Children.Add(T("房主填写游戏中「对局域网开放」显示的端口"));
   panel.Children.Add(port);
   var host = B("创建网络房间", () => { }, true);
   var join = B("加入网络房间", () => { }, true);
   host.Click += (_, _) => Run(true);
   join.Click += (_, _) => Run(false);
   panel.Children.Add(host);
   panel.Children.Add(join);
   panel.Children.Add(B("停止网络连接", () => internetOperation?.Cancel()));
   panel.Children.Add(B("返回大厅", () => Show("联机")));
   async void Run(bool hosting)
   {
    if (internetOperation is not null) { status.Text = "已有网络连接，请先停止。"; return; }
    var instance = library?.Selected;
    if (hosting && instance is null) { status.Text = "请先在首页选择游戏实例。"; return; }
    using var operation = new CancellationTokenSource();
    internetOperation = operation;
    host.IsEnabled = join.IsEnabled = false;
    try
    {
     var path = Path.Combine(AppContext.BaseDirectory, "internet-service.json");
     if (!File.Exists(path)) { status.Text = "网络房间服务尚未配置，需要软件发布方部署后提供服务地址。"; return; }
     var settings = JsonSerializer.Deserialize<InternetServiceSettings>(await File.ReadAllTextAsync(path, operation.Token))
      ?? throw new InvalidDataException("网络服务配置无效。");
     using var client = new InternetRoomClient(new Uri(settings.Address));
     if (hosting)
     {
      if (!int.TryParse(port.Text, out var number) || number is <= 0 or > 65535)
      { status.Text = "请输入游戏显示的局域网端口。"; return; }
      if (string.IsNullOrWhiteSpace(settings.HostCredential))
      { status.Text = "网络建房凭证尚未配置。"; return; }
      var endpoint = new IPEndPoint(IPAddress.Loopback, number);
      if (await LanWorldDiscovery.ProbeAsync(endpoint, operation.Token) != LanPortStatus.Reachable)
      { status.Text = "游戏端口无法连接，请先进入世界并对局域网开放。"; return; }
      if (!RoomAccountHost.IsReadyForPort(endpoint.Port)) throw new IOException("请先使用「启动游戏并创建联机」启动房主游戏，使混合账号组件生效。");
      var snapshot = await RoomEnvironment.ReadSnapshotAsync(instance!, operation.Token);
      var room = await client.CreateAsync(instance!.Name.Length > 40 ? instance.Name[..40] : instance.Name,
       settings.HostCredential, snapshot.Profile, snapshot.Mods, operation.Token);
      code.Text = room.Code;
      status.Text = $"网络房间 {room.Code} 已创建，保持游戏世界开放。";
      await client.HostAsync(room, endpoint, operation.Token);
     }
     else
     {
      var roomCode = code.Text.Trim();
      if (roomCode.Length != 8 || !roomCode.All(char.IsAsciiDigit))
      { status.Text = "请输入八位数字房间号。"; return; }
      status.Text = "正在查询房间并核对游戏环境…";
      var remote = await client.LookupAsync(roomCode, operation.Token);
      var required = remote.Environment!;
      var candidates = (instance is null ? Enumerable.Empty<GameInstance>() : new[] { instance })
       .Concat(library?.Items.Where(item => item.Id != instance?.Id) ?? []).ToArray();
      var compatible = await Task.Run(() => RoomEnvironment.FindCompatibleAsync(candidates, required, operation.Token), operation.Token);
      if (compatible is null)
      {
       status.Text = "本机没有匹配实例，正在准备独立联机环境…";
       var preparationProgress = new Progress<string>(message => status.Text = message);
       compatible = await InternetRoomPreparation.PrepareAsync(data, required, remote.Mods ?? [], preparationProgress, operation.Token);
       if (compatible is null)
       {
        status.Text = $"房间需要 {required.Loader} {required.LoaderVersion} 和 {required.ModCount} 个模组，当前暂不能自动准备此环境。";
        return;
       }
      }
      using var listener = new TcpListener(IPAddress.Loopback, 0);
      listener.Start(16);
      var connections = new List<Task>();
      var endpoint = (IPEndPoint)listener.LocalEndpoint;
      status.Text = "已准备本地连接入口，正在启动游戏…";
      ShowLocalGameLaunch(compatible, endpoint);
      try
      {
       while (true)
       {
        var connection = await listener.AcceptTcpClientAsync(operation.Token);
        connections.Add(Forward(connection));
        foreach (var completed in connections.Where(task => task.IsCompleted).ToArray())
        {
         await completed;
         connections.Remove(completed);
        }
       }
      }
      finally
      {
       operation.Cancel();
       try { await Task.WhenAll(connections); }
       catch (Exception ex) when (ex is OperationCanceledException or IOException or System.Net.WebSockets.WebSocketException or System.Net.Http.HttpRequestException or SocketException) { }
      }
      async Task Forward(TcpClient connection)
      {
       using (connection) await client.JoinConnectionAsync(roomCode, connection, operation.Token);
      }
     }
    }
    catch (OperationCanceledException) when (operation.IsCancellationRequested) { status.Text = "网络连接已停止。"; }
    catch (Exception ex) { status.Text = "网络连接失败：" + ex.Message; Status.Text = status.Text; }
    finally { internetOperation = null; host.IsEnabled = join.IsEnabled = true; }
   }
  });
 }
}
