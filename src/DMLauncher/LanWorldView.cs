using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowLanWorlds(string backLabel, Action back)
 {
  StyleHeader("联机");
  var (rail, body) = Workspace();
  rail.Children.Add(T("仅局域网", 16, true));
  rail.Children.Add(B(backLabel, back));
  body.Children.Add(T("联机 / 附近世界", 12));
  body.Children.Add(T("局域网世界", 28, true));
  body.Children.Add(T("查找同一网络内会发送局域网广播的 Minecraft Java 版世界。请房主先在游戏里开放世界。", 14));
  var status = T("尚未扫描附近世界", 18, true);
  AutomationProperties.SetAutomationId(status, "LanScanStatus");
  var results = S();
  var panel = S();
  panel.Children.Add(status);
  panel.Children.Add(results);
  body.Children.Add(JavaPreviewPanel(panel, 18));
  var scan = B("开始扫描", () => { }, true);
  scan.HorizontalAlignment = HorizontalAlignment.Left;
  AutomationProperties.SetAutomationId(scan, "LanScan");
  body.Children.Add(scan);
  body.Children.Add(T("发现世界后，可以检测端口，或复制地址到游戏的「多人游戏 → 直接连接」。端口可达只代表网络连通，入房仍由游戏验证。", 13));

  CancellationTokenSource? active = null;
  body.Unloaded += (_, _) => active?.Cancel();
  scan.Click += async (_, _) =>
  {
   if (active is not null) { active.Cancel(); return; }
   using var operation = new CancellationTokenSource();
   active = operation;
   scan.Content = "取消扫描";
   status.Text = "正在扫描附近世界…";
   results.Children.Clear();
   try
   {
    var worlds = await LanWorldDiscovery.ScanAsync(TimeSpan.FromSeconds(5), operation.Token);
    status.Text = worlds.Count == 0 ? "未收到附近世界广播" : $"发现 {worlds.Count} 个广播地址";
    if (worlds.Count == 0)
     results.Children.Add(T("可以确认两台电脑已连接同一网络，并请房主保持世界开放后重新扫描。", 13));
    foreach (var world in worlds) results.Children.Add(WorldRow(world));
   }
   catch (OperationCanceledException) { status.Text = "扫描已取消"; }
   catch (InvalidOperationException ex) { status.Text = ex.Message; }
   catch (Exception ex) when (ex is SocketException or NetworkInformationException)
   {
    status.Text = "无法扫描，请检查局域网连接或 Windows 网络权限后重试。";
   }
   finally
   {
    active = null;
    scan.Content = "重新扫描";
   }
  };

  FrameworkElement WorldRow(LanWorld world)
  {
   var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
   var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
   DockPanel.SetDock(actions, Dock.Right);
   row.Children.Add(actions);
   var probe = B("检测端口", () => { });
   actions.Children.Add(probe);
   var copy = B("复制地址", () =>
   {
    try { Clipboard.SetText(world.Endpoint.ToString()); Status.Text = "已复制游戏地址。"; }
    catch (ExternalException) { Status.Text = "剪贴板暂不可用，可手动复制地址。"; }
   });
   actions.Children.Add(copy);
   var summary = S();
   var name = T(world.Name, 15, true);
   name.Margin = new Thickness(0, 0, 8, 4);
   summary.Children.Add(name);
   var endpoint = T($"{world.Endpoint} · 未检测", 13);
   endpoint.Margin = new Thickness(0, 0, 8, 4);
   summary.Children.Add(endpoint);
   row.Children.Add(summary);
   probe.Click += async (_, _) =>
   {
    if (active is not null) return;
    using var operation = new CancellationTokenSource();
    active = operation;
    scan.IsEnabled = false;
    probe.IsEnabled = false;
    endpoint.Text = $"{world.Endpoint} · 正在检测";
    try
    {
     var outcome = await LanWorldDiscovery.ProbeAsync(world.Endpoint, operation.Token);
     var label = outcome switch
     {
      LanPortStatus.Reachable => "端口可达",
      LanPortStatus.Refused => "端口拒绝连接",
      LanPortStatus.TimedOut => "连接超时",
      _ => "地址不可达"
     };
     endpoint.Text = $"{world.Endpoint} · {label}";
    }
    catch (OperationCanceledException) { endpoint.Text = $"{world.Endpoint} · 已取消检测"; }
    finally
    {
     active = null;
     scan.IsEnabled = true;
     probe.IsEnabled = true;
    }
   };
   return row;
  }
 }
}
