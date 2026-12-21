using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowLanRoomHost() => Show("联机", "我的房间");

 void PopulateLanRoomHost(StackPanel panel)
 {
  panel.Children.Clear();
  var content = S();
  panel.Children.Add(content);
  var showingPublished = false;
  void Render()
  {
   if (hostedLanRoom is { } room)
   {
    showingPublished = true;
    PopulatePublishedLanRoom(content, room);
   }
   else if (lanRoomPublishing is not null)
   {
    content.Children.Clear();
    content.Children.Add(T("正在发布局域网房间",28,true));
    content.Children.Add(T(lanHostStatus,15));
    content.Children.Add(new ProgressBar{IsIndeterminate=true,Height=8,Margin=new Thickness(0,20,0,20)});
    content.Children.Add(B("取消发布",StopLanRoom));
   }
   else if (!string.IsNullOrWhiteSpace(lanHostStatus))
   {
    content.Children.Clear();
    content.Children.Add(T("房间发布结果",28,true));
    var failure=T(lanHostStatus,15);failure.TextWrapping=TextWrapping.Wrap;content.Children.Add(failure);
    content.Children.Add(B("重新创建",()=>{lanHostStatus="";PopulateUnifiedRoomHost(content);},true));
   }
   else if (endedLanRoom is { } ended)
   {
    showingPublished = true;
    PopulateEndedLanRoom(content, ended, () =>
    {
     endedLanRoom = null;
     showingPublished = false;
     PopulateLanRoomPreflight(content, ended);
    });
   }
   else if (showingPublished || content.Children.Count == 0)
   {
    showingPublished = false;
    PopulateUnifiedRoomHost(content);
   }
  }
  content.Loaded += (_, _) => { LanHostChanged += Render; Render(); };
  content.Unloaded += (_, _) => LanHostChanged -= Render;
  Render();
 }

 void PopulateLanRoomPreflight(StackPanel panel, LanRoomOffer? previous = null)
 {
  panel.Children.Clear();
  var breadcrumb = T("联机  /  创建房间", 13);
  breadcrumb.Foreground = blue;
  panel.Children.Add(breadcrumb);
  panel.Children.Add(T(lanRoomPublishing is null ? "创建房间" : "我的房间", 30, true));

  var columns = new Grid { Margin = new Thickness(0, 7, 0, 0) };
  columns.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
  columns.ColumnDefinitions.Add(new() { Width = new GridLength(1) });
  columns.ColumnDefinitions.Add(new() { Width = new GridLength(1.05, GridUnitType.Star) });
  var steps = S();
  steps.Margin = new Thickness(0, 0, 18, 0);
  columns.Children.Add(steps);
  var divider = new SolidColorBrush(Color.FromRgb(206, 220, 244));
  var split = new Border { Background = divider };
  Grid.SetColumn(split, 1);
  columns.Children.Add(split);
  var form = S();
  form.Margin = new Thickness(20, 0, 0, 0);
  Grid.SetColumn(form, 2);
  columns.Children.Add(form);
  panel.Children.Add(columns);

  var instanceText = HostPreflightStep(steps, "游戏实例", out var instanceMarker);
  instanceText.TextWrapping = TextWrapping.NoWrap;
  instanceText.TextTrimming = TextTrimming.CharacterEllipsis;
  var gameText = HostPreflightStep(steps, "游戏运行", out _);
  gameText.Text = "请在 Minecraft Java 版进入要分享的世界。";
  var portText = HostPreflightStep(steps, "对局域网开放", out var portMarker);
  var portHelp = T("在游戏中选择「对局域网开放」，然后填写游戏显示的端口。", 12);
  portHelp.Margin = new Thickness(35, 2, 0, 5);
  steps.Children.Add(portHelp);
  var detect = B("自动检测开放世界", () => { });
  detect.HorizontalAlignment = HorizontalAlignment.Left;
  detect.Margin = new Thickness(35, 0, 0, 12);
  steps.Children.Add(detect);
  var publishText = HostPreflightStep(steps, "发布房间", out var publishMarker, last: true);
  AutomationProperties.SetAutomationId(portText, "LanHostPortStatus");

  var name = new TextBox { Text = previous?.Name ?? "我的世界", MaxLength = 40 };
  AutomationProperties.SetName(name, "房间名称");
  form.Children.Add(FormRow("房间名称", name));
  var port = new TextBox { MaxLength = 5, Text = previous?.GamePort.ToString(CultureInfo.InvariantCulture) ?? "" };
  AutomationProperties.SetName(port, "游戏端口");
  form.Children.Add(FormRow("游戏端口", port));
  var password=new PasswordBox{MaxLength=128};form.Children.Add(FormRow("邀请密码（选填）",password));form.Children.Add(T("密码用于验证启动器邀请。同一局域网内直接连接游戏端口仍可进入世界。",12));
  var preferredSource = previous is null ? library?.Selected
   : previous.Environment is null ? null : library?.Items.FirstOrDefault(item => item.Id == publishedLanRoomInstanceId);
  var sources = RoomInstancePicker(preferredSource, addressOnly: true);
  if (previous?.Environment is not null && preferredSource is null) sources.SelectedIndex = -1;
  sources.Style = (Style)FindResource("PreviewCombo");
  AutomationProperties.SetName(sources, "房主游戏实例");
  form.Children.Add(FormRow("世界所用实例", sources));
  if (previous?.Environment is not null && preferredSource is null)
   form.Children.Add(T("原实例已不可用。请重新选择实例，或仅分享地址。", 12));
  form.Children.Add(FormRow("网络范围", JavaPreviewPanel(new TextBlock { Text = "仅局域网", FontSize = 14 }, 7, true)));
  form.Children.Add(FormRow("房间访问", new TextBlock { Text = "公开房间", FontSize = 14, VerticalAlignment = VerticalAlignment.Center }));
  form.Children.Add(T("选择实例会分享已启用模组的文件名和指纹。进入游戏由 Minecraft 验证。", 12));

  var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 15, 0, 5) };
  var stop = B("取消发布", StopLanRoom);
  var back = B("返回联机大厅", () => Show("联机"));
  var message = T("检测到本机游戏端口可达后，即可创建房间。", 12);
  message.HorizontalAlignment = HorizontalAlignment.Center;
  panel.Children.Add(new Border { Height = 1, Background = divider, Margin = new Thickness(0, 17, 0, 0) });
  panel.Children.Add(footer);
  panel.Children.Add(message);

  int? verifiedPort = null;
  var wasPublishing = lanRoomPublishing is not null;
  CancellationTokenSource? probe = null;
  GameInstance? SelectedInstance() => (sources.SelectedItem as ComboBoxItem)?.Tag as GameInstance;
  int? ReadPort() => int.TryParse(port.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
   && number is > 0 and <= 65535 ? number : null;

  var create = B("创建局域网房间", () =>
  {
   if (lanRoomPublishing is not null || sources.SelectedIndex < 0 || verifiedPort is not int gamePort || ReadPort() != gamePort) return;
   if(password.Password.Length>0){message.Text="局域网房间暂不支持密码，请清空密码。";return;}
   try { StartLanRoom(LanRoomDirectory.Create(name.Text, gamePort), SelectedInstance()); }
   catch (ArgumentException ex) { message.Text = ex.Message; }
  }, true);
  footer.Children.Add(create);
  footer.Children.Add(stop);
  footer.Children.Add(back);

  void Update()
  {
   var publishing = lanRoomPublishing is not null;
   if (wasPublishing && !publishing)
   {
    verifiedPort = null;
    portText.Text = "再次分享前，请重新检测端口。";
   }
   wasPublishing = publishing;
   var selected = SelectedInstance();
   instanceText.Text = selected is not null ? $"{selected.Name} · {selected.Version}"
    : sources.SelectedIndex < 0 ? "请选择分享内容" : "仅分享地址";
   instanceText.ToolTip = instanceText.Text;
   PaintStep(instanceMarker, selected is not null);
   var reachable = verifiedPort is not null && verifiedPort == ReadPort();
   PaintStep(portMarker, reachable);
   PaintStep(publishMarker, false);
   publishText.Text = lanHostStatus.Length == 0 ? "尚未开始" : lanHostStatus;
   create.IsEnabled = !publishing && reachable && sources.SelectedIndex >= 0 && !string.IsNullOrWhiteSpace(name.Text);
   detect.IsEnabled = !publishing && probe is null;
   name.IsEnabled = port.IsEnabled = sources.IsEnabled = !publishing && probe is null;
   stop.IsEnabled = lanRoomPublishing is { IsCancellationRequested: false };
   create.Visibility = publishing ? Visibility.Collapsed : Visibility.Visible;
   stop.Visibility = publishing ? Visibility.Visible : Visibility.Collapsed;
  }
  portText.Text = "尚未检测。";
  port.TextChanged += (_, _) =>
  {
   verifiedPort = null;
   portText.Text = port.Text.Length == 0 ? "尚未检测。" : "端口已修改，请重新检测。";
   Update();
  };
  name.TextChanged += (_, _) => Update();
  sources.SelectionChanged += (_, _) => Update();
  publishText.Loaded += (_, _) => { LanHostChanged += Update; Update(); };
  publishText.Unloaded += (_, _) => { LanHostChanged -= Update; probe?.Cancel(); };
  Update();

  detect.Click += async (_, _) =>
  {
   if (probe is not null || lanRoomPublishing is not null) return;
   verifiedPort = null;
   var gamePort=ReadPort() ?? 0;
   using var operation = new CancellationTokenSource();
   probe = operation;
   portText.Text = "正在检测本机游戏端口…";
   Update();
   try
   {

    var state=gamePort>0 ? await LanWorldDiscovery.ProbeAsync(new IPEndPoint(IPAddress.Loopback,gamePort),operation.Token) : LanPortStatus.Unreachable;
    if(state!=LanPortStatus.Reachable)
    {
     portText.Text="正在自动查找本机开放世界…";
     var localAddresses=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
      .SelectMany(adapter=>adapter.GetIPProperties().UnicastAddresses).Select(address=>address.Address).ToHashSet();
     var worlds=await LanWorldDiscovery.ScanAsync(TimeSpan.FromSeconds(4),operation.Token);
     var local=worlds.Where(world=>IPAddress.IsLoopback(world.Endpoint.Address)||localAddresses.Contains(world.Endpoint.Address)).ToArray();
     if(local.Length==1)
     {
      gamePort=local[0].Endpoint.Port;
      state=await LanWorldDiscovery.ProbeAsync(new IPEndPoint(IPAddress.Loopback,gamePort),operation.Token);
      port.Text=gamePort.ToString(CultureInfo.InvariantCulture);
     }
     else if(local.Length>1){portText.Text="发现多个本机世界，请填写要分享世界显示的端口。";return;}
    }
    if(operation.IsCancellationRequested || ReadPort()!=gamePort)return;
    if (state == LanPortStatus.Reachable) verifiedPort = gamePort;
    portText.Text = state == LanPortStatus.Reachable ? "本机游戏端口可达。"
     : "未发现可连接的本机世界。请进入存档，在暂停菜单点击「对局域网开放」后重试。";
   }
   catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
   catch (SocketException) { portText.Text = "端口检测失败，请检查本机网络后重试。"; }
   finally { probe = null; Update(); }
  };
 }

 void PaintStep(TextBlock marker, bool complete)
 {
  marker.Text = complete ? "✓" : "○";
  marker.Foreground = complete ? Brushes.SeaGreen : blue;
 }

 TextBlock HostPreflightStep(Panel steps, string title, out TextBlock marker, bool last = false)
 {
  var step = new DockPanel { Margin = new Thickness(0, 5, 0, 8) };
  var track = new Grid { Width = 35 };
  marker = new TextBlock { Text = "○", FontSize = 22, Foreground = blue, VerticalAlignment = VerticalAlignment.Top };
  if (!last)
   track.Children.Add(new Border { Width = 1, Background = new SolidColorBrush(Color.FromRgb(192, 206, 231)),
    HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(8, 28, 0, -8) });
  track.Children.Add(marker);
  step.Children.Add(track);
  var labels = S();
  labels.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold });
  var detail = T("", 13);
  detail.Margin = new Thickness(0, 4, 0, 0);
  labels.Children.Add(detail);
  step.Children.Add(labels);
  steps.Children.Add(step);
  return detail;
 }
}
