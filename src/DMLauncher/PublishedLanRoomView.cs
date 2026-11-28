using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 void PopulatePublishedLanRoom(StackPanel panel, LanRoomOffer room)
 {
  panel.Children.Clear();
  var breadcrumb = T("联机  /  我的房间", 13);
  breadcrumb.Foreground = blue;
  panel.Children.Add(breadcrumb);
  var heading = new DockPanel { LastChildFill = false };
  var invite = B("邀请朋友", () => PopulateLanRoomInvitation(panel, room));
  invite.IsEnabled = lanRoomPublishing?.IsCancellationRequested != true;
  invite.VerticalAlignment = VerticalAlignment.Center;
  invite.Margin = new Thickness(10, 0, 0, 0);
  DockPanel.SetDock(invite, Dock.Right);
  heading.Children.Add(invite);
  var role = new Border
  {
   Child = new TextBlock { Text = "房主", Foreground = blue, FontSize = 14 },
   Background = new SolidColorBrush(Color.FromRgb(221, 234, 255)), BorderBrush = new SolidColorBrush(Color.FromRgb(166, 198, 249)),
   Padding = new Thickness(10, 3, 10, 3), CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1),
   Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
  };
  heading.Children.Add(new TextBlock { Text = room.Name, FontSize = 30, FontWeight = FontWeights.SemiBold,
   MaxWidth = 460, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = room.Name });
  heading.Children.Add(role);
  panel.Children.Add(heading);

  var code = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 3) };
  code.Children.Add(new TextBlock { Text = "房间号", FontSize = 14, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center });
  code.Children.Add(new TextBlock { Text = $"{room.Code[..4]} {room.Code[4..]}", FontSize = 20, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
  var copy = B("复制房间号", () => CopyLanRoomValue(room.Code));
  copy.Margin = new Thickness(12, 0, 0, 0);
  copy.MinHeight = 30;
  copy.Padding = new Thickness(10, 3, 10, 3);
  code.Children.Add(copy);
  panel.Children.Add(code);

  var stopping = lanRoomPublishing?.IsCancellationRequested == true;
  var strip = new WrapPanel();
  foreach (var status in new[] { "本机端口已通过检测", stopping ? "正在停止分享" : "房间已发布",
   room.Environment is null ? "仅分享地址" : "已发布环境摘要" })
  {
   strip.Children.Add(new TextBlock { Text = "✓", Foreground = Brushes.SeaGreen, FontSize = 15, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
   strip.Children.Add(new TextBlock { Text = status, FontSize = 14, Margin = new Thickness(0, 0, 24, 0), VerticalAlignment = VerticalAlignment.Center });
  }
  panel.Children.Add(new Border { Child = strip, Padding = new Thickness(12, 10, 12, 10), CornerRadius = new CornerRadius(8),
   Margin = new Thickness(0, 8, 0, 17), Background = new SolidColorBrush(Color.FromRgb(225, 242, 238)) });

  var columns = new Grid();
  columns.ColumnDefinitions.Add(new() { Width = new GridLength(1.45, GridUnitType.Star) });
  columns.ColumnDefinitions.Add(new() { Width = new GridLength(1) });
  columns.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
  var left = S();
  left.Margin = new Thickness(0, 0, 20, 0);
  columns.Children.Add(left);
  var divider = new SolidColorBrush(Color.FromRgb(207, 220, 243));
  var split = new Border { Background = divider };
  Grid.SetColumn(split, 1);
  columns.Children.Add(split);
  var right = S();
  right.Margin = new Thickness(20, 0, 0, 0);
  Grid.SetColumn(right, 2);
  columns.Children.Add(right);
  panel.Children.Add(columns);

  left.Children.Add(T("成员", 19, true));
  var member = new DockPanel();
  var state = new TextBlock { Text = stopping ? "正在停止分享" : "正在分享", Foreground = Brushes.SeaGreen, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
  DockPanel.SetDock(state, Dock.Right);
  member.Children.Add(state);
  member.Children.Add(new TextBlock { Text = "本机房主", FontSize = 15, FontWeight = FontWeights.SemiBold });
  left.Children.Add(JavaPreviewPanel(member, 10));
  var guestStatus = T("访客状态未接入", 12);
  guestStatus.Margin = new Thickness(0, 7, 0, 14);
  left.Children.Add(guestStatus);
  var members = B("成员管理", () => PopulateLanRoomMembers(panel, room));
  members.HorizontalAlignment = HorizontalAlignment.Left;
  members.IsEnabled = !stopping;
  left.Children.Add(members);
  left.Children.Add(T("我的世界", 19, true));
  left.Children.Add(RoomBackgroundPreview());

  right.Children.Add(T("房间信息", 19, true));
  var environment = room.Environment;
  LanRoomInfoRow(right, "游戏版本", environment?.GameVersion ?? "未分享");
  LanRoomInfoRow(right, "加载器", environment is null ? "未分享" : RoomLoaderLabel(environment));
  LanRoomInfoRow(right, "连接范围", "仅局域网");
  LanRoomInfoRow(right, "身份验证", "由游戏处理");
  LanRoomInfoRow(right, "房间访问", "公开房间");
  LanRoomInfoRow(right, "游戏端口", room.GamePort.ToString(System.Globalization.CultureInfo.InvariantCulture));

  panel.Children.Add(new Border { Height = 1, Background = divider, Margin = new Thickness(0, 16, 0, 10) });
  var footer = new DockPanel();
  var back = B("返回大厅", () => Show("联机"));
  back.Margin = new Thickness(10, 0, 0, 0);
  DockPanel.SetDock(back, Dock.Right);
  footer.Children.Add(back);
  var settings = B("房间设置", () => PopulateLanRoomSettings(panel, room));
  settings.IsEnabled = !stopping;
  DockPanel.SetDock(settings, Dock.Right);
  footer.Children.Add(settings);
  Button? stop = null;
  stop = B("停止分享", () => ConfirmLanRoomStop(room, stop!));
  stop.Foreground = Brushes.DarkRed;
  stop.BorderBrush = new SolidColorBrush(Color.FromRgb(220, 144, 145));
  stop.IsEnabled = !stopping && lanRoomPublishing is not null;
  footer.Children.Add(stop);
  footer.Children.Add(new TextBlock { Text = "停止房间号发现。已连接的玩家仍由游戏管理。", TextWrapping = TextWrapping.Wrap,
   VerticalAlignment = VerticalAlignment.Center, FontSize = 12, Margin = new Thickness(4, 0, 0, 0) });
  panel.Children.Add(footer);
 }

 Border RoomBackgroundPreview()
 {
  var picture = new Grid { Height = 145, Background = Scenery.Background?.CloneCurrentValue() };
  picture.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(207, 23, 47, 85)),
   Padding = new Thickness(9, 5, 9, 5), VerticalAlignment = VerticalAlignment.Bottom,
   Child = new TextBlock { Text = "启动器背景示意", Foreground = Brushes.White, FontSize = 12 } });
  return new Border { Child = picture, CornerRadius = new CornerRadius(8), ClipToBounds = true };
 }

 static TextBlock LanRoomInfoRow(Panel panel, string label, string value)
 {
  var row = new Grid { MinHeight = 33, Margin = new Thickness(0, 0, 0, 1) };
  row.ColumnDefinitions.Add(new() { Width = new GridLength(91) });
  row.ColumnDefinitions.Add(new());
  row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, FontSize = 13 });
  var content = new TextBlock { Text = value, VerticalAlignment = VerticalAlignment.Center, FontSize = 14,
   TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = value };
  Grid.SetColumn(content, 1);
  row.Children.Add(content);
  panel.Children.Add(new Border { Child = row, BorderBrush = new SolidColorBrush(Color.FromRgb(214, 225, 243)), BorderThickness = new Thickness(0, 0, 0, 1) });
  return content;
 }
}
