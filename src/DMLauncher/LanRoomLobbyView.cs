using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 void PopulateLanRoomLobby(StackPanel panel)
 {
  panel.Children.Clear();
  var header = new DockPanel();
  var host = B(lanRoomPublishing is null && peerRoomOperation is null ? "创建联机" : "我的房间", ShowUnifiedRoomHost, true);
  AutomationProperties.SetAutomationId(host, "LanRoomHost");
  host.Margin = new Thickness(8, 4, 0, 0);
  host.VerticalAlignment = VerticalAlignment.Top;
  DockPanel.SetDock(host, Dock.Right);
  header.Children.Add(host);
  var heading = S();
  var title = T("联机大厅", 30, true);
  title.Margin = new Thickness(0, 0, 0, 3);
  heading.Children.Add(title);
  heading.Children.Add(T("和朋友一起，从这里出发。", 15));
  header.Children.Add(heading);
  panel.Children.Add(header);


  var searchRow = new Grid { Margin = new Thickness(0, 9, 0, 7) };
  searchRow.ColumnDefinitions.Add(new());
  searchRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
  searchRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
  var input = new TextBox { MaxLength = 16384, FontSize = 15 };
  AutomationProperties.SetName(input, "搜索房间名称或输入房间号");
  var inputBox = new Grid();
  inputBox.Children.Add(input);
  var searchIcon = Glyph("\uE721", 17);
  searchIcon.Margin = new Thickness(10, 0, 0, 0);
  searchIcon.IsHitTestVisible = false;
  inputBox.Children.Add(searchIcon);
  var placeholder = new TextBlock { Text = "搜索房间名称或输入房间号", Margin = new Thickness(34, 0, 0, 0),
   Foreground = new SolidColorBrush(Color.FromRgb(91, 110, 143)), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
  inputBox.Children.Add(placeholder);
  input.Padding = new Thickness(34, 6, 8, 6);
  input.TextChanged += (_, _) => placeholder.Visibility = input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
  searchRow.Children.Add(inputBox);
  var search = B("搜索", () => { }, true);
  AutomationProperties.SetAutomationId(search, "LanRoomSearch");
  search.Margin = new Thickness(8, 0, 0, 0);
  search.Height = 40;
  Grid.SetColumn(search, 1);
  searchRow.Children.Add(search);
  var scope = new Border { Child = new TextBlock { Text = "范围  ·  公开局域网", VerticalAlignment = VerticalAlignment.Center, FontSize = 14 },
   Margin = new Thickness(16, 0, 0, 0), Padding = new Thickness(12, 0, 12, 0),
   BorderBrush = new SolidColorBrush(Color.FromRgb(198, 213, 239)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) };
  Grid.SetColumn(scope, 2);
  searchRow.Children.Add(scope);
  panel.Children.Add(searchRow);
  panel.Children.Add(T("只显示同一局域网内由 DM 启动器分享的公开房间。", 13));

  var listHeading = new DockPanel { Margin = new Thickness(0, 7, 0, 0) };
  var tools = new WrapPanel();
  DockPanel.SetDock(tools, Dock.Right);
  var refresh = B("刷新附近房间", () => { });
  tools.Children.Add(refresh);
  tools.Children.Add(B("发现附近世界", () => ShowLanWorlds("返回联机大厅", () => Show("联机"))));
  listHeading.Children.Add(tools);
  var listTitle = T("附近房间", 17, true);
  listTitle.VerticalAlignment = VerticalAlignment.Center;
  listTitle.Margin = new Thickness(0);
  listHeading.Children.Add(listTitle);
  panel.Children.Add(listHeading);
  var roomRows = S();
  roomRows.MinHeight = 118;
  var status = T("点击「刷新附近房间」开始查找。", 14);
  AutomationProperties.SetAutomationId(status, "LanLobbyStatus");
  status.Margin = new Thickness(0, 4, 0, 9);
  roomRows.Children.Add(status);
  var list = new ScrollViewer { Content = roomRows, MaxHeight = 250, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
  panel.Children.Add(JavaPreviewPanel(list, 12));

  var recent = T("最近房间", 17, true);
  recent.Margin = new Thickness(0, 21, 0, 0);
  panel.Children.Add(recent);
  var records = ReadRecentRooms(out var historyFailed);
  var history = new DockPanel();
  var historyLink = B("查看记录", ShowLanRecentRooms);
  historyLink.Margin = new Thickness(8, 0, 0, 0);
  historyLink.MinHeight = 30;
  DockPanel.SetDock(historyLink, Dock.Right);
  history.Children.Add(historyLink);
  history.Children.Add(new TextBlock { Text = historyFailed ? "本机记录读取失败" : records.FirstOrDefault()?.Name ?? "暂无最近房间",
   FontSize = 14, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
  panel.Children.Add(JavaPreviewPanel(history, 12));

  CancellationTokenSource? active = null;
  status.Unloaded += (_, _) => active?.Cancel();
  void Submit()
  {
   if (active is not null) return;
   var query = input.Text.Trim();
   if(query.Trim().StartsWith("DMJOIN1.",StringComparison.Ordinal)){ShowPeerRoom(query.Trim());return;}
   if (LanRoomDirectory.NormalizeCode(query) is { } code) { ShowLanRoomLookup(code); return; }
   if (query.Length != 0 && query.All(c => char.IsWhiteSpace(c) || char.IsDigit(c)))
   {
    status.Text = "请输入 8 位数字房间号。";
    input.Focus();
    return;
   }
   Scan(query);
  }
  search.Click += (_, _) => Submit();
  input.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Submit(); e.Handled = true; } };
  refresh.Click += (_, _) => Scan("");

  async void Scan(string query)
  {
   if (active is not null) return;
   using var operation = new CancellationTokenSource();
   active = operation;
   search.IsEnabled = refresh.IsEnabled = false;
   status.Text = "正在查找附近房间…";
   while (roomRows.Children.Count > 1) roomRows.Children.RemoveAt(1);
   try
   {
    var results = await LanRoomDirectory.ListAsync(TimeSpan.FromSeconds(3), operation.Token);
    if (operation.IsCancellationRequested) return;
    var visible = results.Where(offer => offer.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToArray();
    status.Text = visible.Length == 0 ? (query.Length == 0 ? "未收到附近房间广播。" : "未找到匹配的附近房间。") : $"发现 {visible.Length} 个公开局域网房间";
    foreach (var offer in visible) roomRows.Children.Add(LanLobbyRoomRow(offer));
   }
   catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
   catch (Exception ex) when (ex is SocketException or NetworkInformationException or InvalidOperationException)
   {
    status.Text = "无法查找附近房间，请检查本机局域网连接。";
   }
   finally { active = null; search.IsEnabled = refresh.IsEnabled = true; }
  }
 }

 FrameworkElement LanLobbyRoomRow(LanRoomOffer room)
 {
  var row = new DockPanel { MinHeight = 55, Margin = new Thickness(0, 4, 0, 4) };
  var view = B("查看", () => ShowLanRoomLookup(room.Code, room.Session));
  view.VerticalAlignment = VerticalAlignment.Center;
  DockPanel.SetDock(view, Dock.Right);
  row.Children.Add(view);
  var badge = new Border
  {
   Background = new SolidColorBrush(Color.FromRgb(209, 224, 251)), CornerRadius = new CornerRadius(7),
   Child = new TextBlock { Text = "局域网", FontSize = 13 }, Padding = new Thickness(9, 4, 9, 4),
   VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 16, 0)
  };
  DockPanel.SetDock(badge, Dock.Right);
  row.Children.Add(badge);
  var icon = CubeIcon(31);
  icon.Margin = new Thickness(8, 0, 14, 0);
  row.Children.Add(icon);
  var text = S();
  text.VerticalAlignment = VerticalAlignment.Center;
  text.Children.Add(new TextBlock { Text = room.Name, FontSize = 16, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = room.Name });
  text.Children.Add(new TextBlock { Text = room.Environment is { } profile ? $"{profile.GameVersion} · {RoomLoaderLabel(profile)}" : "房主仅分享了地址", FontSize = 13 });
  row.Children.Add(text);
  return new Border { Child = row, BorderBrush = new SolidColorBrush(Color.FromRgb(207, 221, 245)), BorderThickness = new Thickness(0, 1, 0, 0) };
 }
}
