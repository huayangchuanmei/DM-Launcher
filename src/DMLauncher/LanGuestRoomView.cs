using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 void PopulateLanRoomDetails(StackPanel panel)
 {
  panel.Children.Clear();
  if (locatedLanRoom is not { Offer: { } room, Endpoint: { } endpoint })
  {
   panel.Children.Add(T("还没有查找到房间", 25, true));
   panel.Children.Add(B("返回联机大厅", () => Show("联机")));
   return;
  }

  var breadcrumb = T("联机  /  房间详情", 13);
  breadcrumb.Foreground = blue;
  panel.Children.Add(breadcrumb);
  var heading = new DockPanel { LastChildFill = false };
  heading.Children.Add(new TextBlock { Text = room.Name, FontSize = 30, FontWeight = FontWeights.SemiBold,
   MaxWidth = 490, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = room.Name });
  heading.Children.Add(new Border
  {
   Child = new TextBlock { Text = "访客", Foreground = blue, FontSize = 14 },
   Background = new SolidColorBrush(Color.FromRgb(221, 234, 255)), Padding = new Thickness(10, 3, 10, 3),
   CornerRadius = new CornerRadius(12), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
  });
  panel.Children.Add(heading);
  var code = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 7, 0, 4) };
  code.Children.Add(new TextBlock { Text = "房间号", FontSize = 14, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
  code.Children.Add(new TextBlock { Text = $"{room.Code[..4]} {room.Code[4..]}", FontSize = 18, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
  var copyCode = B("复制房间号", () => CopyLanRoomValue(room.Code));
  copyCode.Margin = new Thickness(10, 0, 0, 0);
  copyCode.MinHeight = 30;
  copyCode.Padding = new Thickness(8, 3, 8, 3);
  code.Children.Add(copyCode);
  panel.Children.Add(code);
  var status = new TextBlock { Text = "查找时端口可达 · 入房状态待确认", FontSize = 14, Foreground = Brushes.SeaGreen };
  panel.Children.Add(new Border { Child = status, Padding = new Thickness(11, 8, 11, 8), CornerRadius = new CornerRadius(8),
   Margin = new Thickness(0, 8, 0, 16), Background = new SolidColorBrush(Color.FromRgb(225, 242, 238)) });

  var columns = new Grid();
  columns.ColumnDefinitions.Add(new() { Width = new GridLength(1.45, GridUnitType.Star) });
  columns.ColumnDefinitions.Add(new() { Width = new GridLength(1) });
  columns.ColumnDefinitions.Add(new());
  var left = S();
  left.Margin = new Thickness(0, 0, 18, 0);
  columns.Children.Add(left);
  left.Children.Add(T("成员", 18, true));
  left.Children.Add(JavaPreviewPanel(new TextBlock { Text = "成员列表待接入", FontSize = 14 }, 10));
  var world = T("世界预览", 18, true);
  world.Margin = new Thickness(0, 12, 0, 8);
  left.Children.Add(world);
  left.Children.Add(RoomBackgroundPreview());
  var separator = new SolidColorBrush(Color.FromRgb(207, 220, 243));
  var divider = new Border { Background = separator };
  Grid.SetColumn(divider, 1);
  columns.Children.Add(divider);
  var right = S();
  right.Margin = new Thickness(18, 0, 0, 0);
  Grid.SetColumn(right, 2);
  columns.Children.Add(right);
  right.Children.Add(T("房间信息", 18, true));
  var environment = room.Environment;
  LanRoomInfoRow(right, "游戏版本", environment?.GameVersion ?? "未分享");
  LanRoomInfoRow(right, "加载器", environment is null ? "未分享" : RoomLoaderLabel(environment));
  LanRoomInfoRow(right, "连接方式", "局域网");
  LanRoomInfoRow(right, "游戏地址", endpoint.ToString());
  panel.Children.Add(columns);

  panel.Children.Add(new Border { Height = 1, Background = separator, Margin = new Thickness(0, 15, 0, 5) });
  var footer = new WrapPanel();
  footer.Children.Add(B("复制游戏地址", () => CopyLanRoomValue(endpoint.ToString()), true));
  footer.Children.Add(B("检查本机环境", () => Show("联机", "环境准备")));
  footer.Children.Add(B("检测连接", () => ShowRoomJoinNetwork(room, endpoint, () => Show("联机", "房间详情"))));
  Button? leave = null;
  leave = B("离开房间", () => ShowLanGuestLeaveConfirmation(leave!));
  AutomationProperties.SetAutomationId(leave, "LanGuestLeave");
  footer.Children.Add(leave);
  panel.Children.Add(footer);
  panel.Children.Add(T("复制地址后，可在 Minecraft Java 版的「多人游戏 → 直接连接」中输入。", 12));
 }

 void ShowLanGuestLeaveConfirmation(Button opener)
 {
  var overlay = new Grid { Background = new SolidColorBrush(Color.FromArgb(83, 28, 42, 70)), Focusable = true };
  Panel.SetZIndex(overlay, 20);
  KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle);
  KeyboardNavigation.SetControlTabNavigation(overlay, KeyboardNavigationMode.Cycle);
  var body = S();
  var title = T("离开房间？", 25, true);
  title.TextAlignment = TextAlignment.Center;
  body.Children.Add(title);
  var message = T("离开后将返回最近房间。如果已进入世界，请在 Minecraft 中管理游戏连接。", 14);
  message.TextAlignment = TextAlignment.Center;
  body.Children.Add(message);
  var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0) };
  void Close()
  {
   Surface.Children.Remove(overlay);
   opener.Focus();
  }
  var cancel = B("继续查看", Close);
  cancel.Width = 124;
  actions.Children.Add(cancel);
  var confirm = B("离开房间", () =>
  {
   LeaveLocatedLanRoom();
  }, true);
  confirm.Width = 124;
  confirm.Margin = new Thickness(0, 4, 0, 4);
  confirm.Background = new SolidColorBrush(Color.FromRgb(211, 55, 61));
  confirm.BorderBrush = confirm.Background;
  AutomationProperties.SetAutomationId(confirm, "LanGuestConfirmLeave");
  actions.Children.Add(confirm);
  body.Children.Add(actions);
  var card = new Border
  {
   Child = body, Width = 415, Padding = new Thickness(26, 21, 26, 22), CornerRadius = new CornerRadius(14),
   HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
   Background = new SolidColorBrush(Color.FromRgb(244, 248, 255)), BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
   Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(30, 51, 84), BlurRadius = 26, ShadowDepth = 5, Opacity = .28 }
  };
  AutomationProperties.SetAutomationId(card, "LanGuestLeaveDialog");
  AutomationProperties.SetName(card, "离开房间确认");
  overlay.Children.Add(card);
  overlay.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
  Surface.Children.Add(overlay);
  cancel.Focus();
 }
}
