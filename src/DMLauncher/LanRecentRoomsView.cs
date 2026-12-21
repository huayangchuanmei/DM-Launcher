using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 string? recentRoomNotice;
 bool recentRoomSaved;

 void ShowLanRecentRooms() => Show("联机", "最近房间");

 void LeaveLocatedLanRoom()
 {
  if (locatedLanRoom?.Offer is not { } room) { ShowLanRecentRooms(); return; }
  locatedLanRoom = null;
  try
  {
   RecentRoomHistory.Remember(data, room);
   recentRoomSaved = true;
   recentRoomNotice = $"已离开「{room.Name}」的详情，已保存到最近房间。";
  }
  catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
  {
   recentRoomSaved = false;
   recentRoomNotice = "已离开房间详情。本机记录保存失败。";
  }
  ShowLanRecentRooms();
 }

 RecentRoom[] ReadRecentRooms(out bool readFailed)
 {
  readFailed = false;
  try { return RecentRoomHistory.Read(appearancePreviewOwner?.data??data); }
  catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
  {
   readFailed = true;
   return [];
  }
 }

 void PopulateLanRecentRooms(StackPanel panel)
 {
  panel.Children.Clear();
  var breadcrumb = T("联机  /  最近房间", 13);
  breadcrumb.Foreground = blue;
  panel.Children.Add(breadcrumb);
  var title = T("最近房间", 30, true);
  title.Margin = new Thickness(0, 0, 0, 5);
  panel.Children.Add(title);
  panel.Children.Add(T("离开详情后，仍可从这里重新查找房间。", 15));
  Border? noticeBanner = null;
  if (recentRoomNotice is { } notice)
  {
   var banner = new Border
   {
    Margin = new Thickness(0, 5, 0, 16), Padding = new Thickness(12, 8, 12, 8), CornerRadius = new CornerRadius(8),
    Background = new SolidColorBrush(recentRoomSaved ? Color.FromRgb(224, 242, 233) : Color.FromRgb(255, 240, 215))
   };
   var line = new DockPanel();
   var dismiss = B("×", () => panel.Children.Remove(banner));
   dismiss.MinHeight = 24;
   dismiss.Margin = new Thickness(6, 0, 0, 0);
   dismiss.Padding = new Thickness(6, 1, 6, 1);
   dismiss.BorderBrush = Brushes.Transparent;
   dismiss.Background = Brushes.Transparent;
   AutomationProperties.SetName(dismiss, "关闭提示");
   DockPanel.SetDock(dismiss, Dock.Right);
   line.Children.Add(dismiss);
   line.Children.Add(new TextBlock { Text = (recentRoomSaved ? "✓  " : "") + notice, FontSize = 14,
    TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
   banner.Child = line;
   panel.Children.Add(banner);
   noticeBanner = banner;
   recentRoomNotice = null;
  }
  var records = ReadRecentRooms(out var failed);
  if (records.Length == 0)
   panel.Children.Add(JavaPreviewPanel(T(failed ? "本机记录读取失败。" : "暂无最近房间。", 14), 12));
  else
  {
   CancellationTokenSource? activeLookup = null;
   var lookupButtons = new List<Button>();
   foreach (var room in records)
   {
    var line = new Grid { MinHeight = 80 };
    line.ColumnDefinitions.Add(new() { Width = new GridLength(105) });
    line.ColumnDefinitions.Add(new());
    line.ColumnDefinitions.Add(new() { Width = new GridLength(120) });
    line.ColumnDefinitions.Add(new() { Width = new GridLength(113) });
    line.ColumnDefinitions.Add(new() { Width = new GridLength(42) });
    var icon = CubeIcon(36);
    icon.HorizontalAlignment = HorizontalAlignment.Center;
    line.Children.Add(new Border
    {
     Child = icon, Margin = new Thickness(0, 9, 14, 9), CornerRadius = new CornerRadius(8),
     Background = new SolidColorBrush(Color.FromRgb(223, 236, 255))
    });
    var label = S();
    label.Margin = new Thickness(0, 0, 12, 0);
    label.VerticalAlignment = VerticalAlignment.Center;
    label.Children.Add(new TextBlock { Text = room.Name, FontSize = 18, FontWeight = FontWeights.SemiBold,
     TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = room.Name });
    label.Children.Add(new TextBlock { Text = $"房间号 {room.Code[..4]} {room.Code[4..]}  ·  {room.ViewedAt.LocalDateTime:g}",
     FontSize = 13, Margin = new Thickness(0, 4, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
    Grid.SetColumn(label, 1);
    line.Children.Add(label);
    var state = Heading("待重新查询", "\uE81C");
    state.Margin = new Thickness(0);
    state.VerticalAlignment = VerticalAlignment.Center;
    var stateLabel = (TextBlock)state.Children[1];
    stateLabel.FontSize = 13;
    Grid.SetColumn(state, 2);
    line.Children.Add(state);
    var lookup = B("查找房间", () => { });
    lookup.Margin = new Thickness(6, 0, 0, 0);
    lookup.VerticalAlignment = VerticalAlignment.Center;
    Grid.SetColumn(lookup, 3);
    line.Children.Add(lookup);
    var more = B("⋯", () => { });
    more.Margin = new Thickness(6, 0, 0, 0);
    more.Padding = new Thickness(4, 2, 4, 2);
    more.VerticalAlignment = VerticalAlignment.Center;
    more.ToolTip = "移除记录";
    AutomationProperties.SetName(more, "移除房间记录");
    AutomationProperties.SetAutomationId(more, "RecentRoomRemove");
    more.Click += (_, _) => ConfirmRemoveRecentRoom(room, more);
    Grid.SetColumn(more, 4);
    line.Children.Add(more);
    var content = S();
    content.Children.Add(line);
    var warning = S();
    var warningTitle = T("", 16, true);
    warningTitle.Margin = new Thickness(0, 0, 0, 3);
    warningTitle.Foreground = new SolidColorBrush(Color.FromRgb(137, 67, 15));
    warning.Children.Add(warningTitle);
    var explanation = T("", 13);
    explanation.Margin = new Thickness(0);
    warning.Children.Add(explanation);
    var details = S();
    details.Visibility = Visibility.Collapsed;
    var warningContent = new DockPanel();
    warningContent.Children.Add(new TextBlock { Text = "ⓘ", Foreground = warningTitle.Foreground, FontSize = 21, Margin = new Thickness(0, 0, 9, 0) });
    warningContent.Children.Add(warning);
    details.Children.Add(new Border { Child = warningContent, Padding = new Thickness(12, 8, 12, 8), CornerRadius = new CornerRadius(8),
     BorderBrush = new SolidColorBrush(Color.FromRgb(246, 201, 138)), BorderThickness = new Thickness(1),
     Background = new SolidColorBrush(Color.FromRgb(255, 242, 224)) });
    var actions = new WrapPanel { Margin = new Thickness(0, 7, 0, 4) };
    var retry = B("重新查询", () => { });
    actions.Children.Add(retry);
    actions.Children.Add(B("输入其他房间号", () => Show("联机")));
    var remove = B("移除记录", () => { });
    remove.Click += (_, _) => ConfirmRemoveRecentRoom(room, remove);
    actions.Children.Add(remove);
    details.Children.Add(actions);
    content.Children.Add(details);
    var border = new Border { Child = content, BorderThickness = new Thickness(0, 1, 0, 0),
     BorderBrush = new SolidColorBrush(Color.FromRgb(207, 220, 243)) };
    panel.Children.Add(border);
    lookupButtons.Add(lookup);
    lookupButtons.Add(retry);
    lookupButtons.Add(more);
    lookupButtons.Add(remove);
    void Expand(bool expanded)
    {
     details.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
     lookup.Content = expanded ? "收起" : warningTitle.Text.Length == 0 ? "查找房间" : "展开";
     border.Padding = expanded ? new Thickness(8, 0, 8, 0) : new Thickness(0);
     border.CornerRadius = expanded ? new CornerRadius(8) : new CornerRadius(0);
     border.Background = expanded ? new SolidColorBrush(Color.FromRgb(226, 236, 253)) : Brushes.Transparent;
    }
    lookup.Click += (_, _) =>
    {
     if (details.Visibility == Visibility.Visible) Expand(false);
     else if (warningTitle.Text.Length != 0) Expand(true);
     else Query();
    };
    retry.Click += (_, _) => Query();
    CancellationTokenSource? rowLookup = null;
    border.Unloaded += (_, _) => rowLookup?.Cancel();
    async void Query()
    {
     if (activeLookup is not null) return;
     using var operation = new CancellationTokenSource();
     activeLookup = rowLookup = operation;
     if (noticeBanner is not null)
     {
      panel.Children.Remove(noticeBanner);
      noticeBanner = null;
     }
     foreach (var button in lookupButtons) button.IsEnabled = false;
     stateLabel.Text = "查询中…";
     Expand(false);
     try
     {
      var result = await LanRoomDirectory.FindAsync(room.Code, TimeSpan.FromSeconds(3), operation.Token, room.Session);
      if (operation.IsCancellationRequested || !panel.Children.Contains(border)) return;
      if (result.State == LanRoomLookupState.Changed)
       ShowWarning("房间号已变更", "这个房间暂时无法加入。", "此号码已对应另一个房间，请向原房主确认新的房间号。");
      else if (result.State == LanRoomLookupState.Found)
      {
       locatedLanRoom = result;
       Show("联机", "房间详情");
      }
      else if (result.State == LanRoomLookupState.Ambiguous)
       ShowWarning("房间号冲突", "这个房间暂时无法加入。", "附近有多个同号房间，请向房主确认新的房间号。");
      else if (result.State == LanRoomLookupState.Unreachable)
       ShowWarning("端口不可达", "已找到房间，游戏端口暂时不可达。", "请房主确认世界仍对局域网开放，再重新查询。");
      else
       ShowWarning("未找到房间", "这个房间暂时无法加入。", "请确认与房主处于同一局域网，并核对房间号是否更新。");
     }
     catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
     catch (Exception ex) when (ex is SocketException or NetworkInformationException or InvalidOperationException)
     {
      if (!operation.IsCancellationRequested && panel.Children.Contains(border))
       ShowWarning("查询失败", "暂时无法查询房间。", "请检查本机网络连接，然后重试。");
     }
     finally
     {
      activeLookup = rowLookup = null;
      foreach (var button in lookupButtons) button.IsEnabled = true;
     }
    }
    void ShowWarning(string stateText, string titleText, string description)
    {
     stateLabel.Text = stateText;
     warningTitle.Text = titleText;
     explanation.Text = description;
     Expand(true);
    }
   }
  }
  var tip = T("网络故障会显示查询失败。房间状态以重新查找的结果为准。", 13);
  tip.Margin = new Thickness(0, 15, 0, 8);
  panel.Children.Add(tip);
  var footer = new DockPanel();
  var games = B("查看本地实例", GameManager);
  DockPanel.SetDock(games, Dock.Right);
  footer.Children.Add(games);
  var back = B("返回联机大厅", () => Show("联机"));
  back.HorizontalAlignment = HorizontalAlignment.Left;
  footer.Children.Add(back);
  panel.Children.Add(footer);
 }
}
