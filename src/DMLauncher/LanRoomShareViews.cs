using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 void PopulateLanRoomInvitation(StackPanel panel, LanRoomOffer room)
 {
  panel.Children.Clear();
  panel.Children.Add(T("联机  /  我的房间  /  邀请朋友", 13));
  panel.Children.Add(T("邀请朋友一起玩", 30, true));
  panel.Children.Add(T($"{room.Name} · 公开局域网房间", 15));
  panel.Children.Add(JavaPreviewPanel(T("房间已发布 · 请与朋友连接同一局域网", 15), 12, true));
  var columns = new Grid { Margin = new Thickness(0, 20, 0, 14) };
  columns.ColumnDefinitions.Add(new() { Width = new GridLength(1.5, GridUnitType.Star) });
  columns.ColumnDefinitions.Add(new());
  var left = S();
  left.Margin = new Thickness(0, 0, 16, 0);
  columns.Children.Add(left);
  var right = S();
  Grid.SetColumn(right, 1);
  columns.Children.Add(right);
  panel.Children.Add(columns);
  var code = $"{room.Code[..4]} {room.Code[4..]}";
  left.Children.Add(T("房间号", 18, true));
  var codeRow = new DockPanel();
  var copyCode = B("复制房间号", () => CopyLanRoomValue(room.Code));
  DockPanel.SetDock(copyCode, Dock.Right);
  codeRow.Children.Add(copyCode);
  codeRow.Children.Add(new TextBlock { Text = code, FontSize = 29, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
  left.Children.Add(JavaPreviewPanel(codeRow, 11, true));
  var label = T("邀请内容", 18, true);
  label.Margin = new Thickness(0, 15, 0, 2);
  left.Children.Add(label);
  var invitation = $"来 DM 启动器查看「{room.Name}」\n局域网房间号：{code}\n请先连接同一局域网，再在启动器中查找。";
  var invitationBody = S();
  invitationBody.Children.Add(T(invitation, 14));
  var copy = B("复制邀请", () => CopyLanRoomValue(invitation), true);
  copy.HorizontalAlignment = HorizontalAlignment.Right;
  invitationBody.Children.Add(copy);
  left.Children.Add(JavaPreviewPanel(invitationBody, 12));
  right.Children.Add(T("加入前需要", 18, true));
  LanRoomInfoRow(right, "1", "连接同一局域网");
  LanRoomInfoRow(right, "2", "在启动器输入房间号");
  LanRoomInfoRow(right, "3", "在 Minecraft 中连接");
  panel.Children.Add(T("复制后，可将邀请文字发给同一局域网的朋友。", 13));
  var back = B("返回房间详情", () => PopulatePublishedLanRoom(panel, room));
  back.HorizontalAlignment = HorizontalAlignment.Left;
  panel.Children.Add(back);
 }

 void ConfirmLanRoomStop(LanRoomOffer room, Button opener)
 {
  var overlay = new Grid { Background = new SolidColorBrush(Color.FromArgb(90, 28, 42, 70)) };
  Panel.SetZIndex(overlay, 20);
  KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle);
  KeyboardNavigation.SetControlTabNavigation(overlay, KeyboardNavigationMode.Cycle);
  void Close() { Surface.Children.Remove(overlay); if (opener.IsLoaded) opener.Focus(); }
  void CloseIfStale()
  {
   if (hostedLanRoom?.Session != room.Session && Surface.Children.Contains(overlay)) Close();
  }
  var body = S();
  body.Children.Add(T("停止分享这个房间？", 24, true));
  body.Children.Add(T($"{room.Name} · {room.Code[..4]} {room.Code[4..]}", 15, true));
  body.Children.Add(T("停止分享后，朋友将无法通过这次的房间号找到你。", 14));
  body.Children.Add(JavaPreviewPanel(T("现有游戏连接和世界存档由 Minecraft 管理。", 13), 10, true));
  var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
  var cancel = B("继续分享", Close);
  actions.Children.Add(cancel);
  var confirm = B("停止分享", () =>
  {
   Close();
   if (hostedLanRoom?.Session == room.Session) StopLanRoom();
  }, true);
  confirm.Background = new SolidColorBrush(Color.FromRgb(211, 55, 61));
  confirm.BorderBrush = confirm.Background;
  AutomationProperties.SetAutomationId(confirm, "ConfirmLanRoomStop");
  actions.Children.Add(confirm);
  body.Children.Add(actions);
  overlay.Children.Add(new Border { Child = body, Width = 440, Padding = new Thickness(22), CornerRadius = new CornerRadius(14),
   Background = new SolidColorBrush(Color.FromRgb(244, 248, 255)), BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
   HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
  overlay.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
  overlay.Loaded += (_, _) => LanHostChanged += CloseIfStale;
  overlay.Unloaded += (_, _) => LanHostChanged -= CloseIfStale;
  Surface.Children.Add(overlay);
  cancel.Focus();
 }

 void PopulateEndedLanRoom(StackPanel panel, LanRoomOffer room, Action republish)
 {
  panel.Children.Clear();
  panel.Children.Add(T("联机  /  我的房间", 13));
  panel.Children.Add(T("房间分享已结束", 30, true));
  panel.Children.Add(T($"{room.Name} · 房主", 15));
  panel.Children.Add(JavaPreviewPanel(T(lanHostStatus.Length == 0 ? "房间号已停止广播。" : lanHostStatus, 15), 12, true));
  var summary = S();
  summary.Margin = new Thickness(0, 15, 0, 10);
  LanRoomInfoRow(summary, "原房间号", $"{room.Code[..4]} {room.Code[4..]} · 已停止广播");
  LanRoomInfoRow(summary, "游戏连接", "由 Minecraft 管理");
  LanRoomInfoRow(summary, "游戏实例", "保存在本机");
  panel.Children.Add(summary);
  panel.Children.Add(JavaPreviewPanel(T("重新发布前，请再次检测游戏端口。", 14), 12));
  var actions = new WrapPanel { Margin = new Thickness(0, 17, 0, 0) };
  actions.Children.Add(B("返回联机大厅", () => Show("联机")));
  actions.Children.Add(B("重新检查并发布", republish, true));
  panel.Children.Add(actions);
 }
}
