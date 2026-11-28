using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 void ConfirmRemoveRecentRoom(RecentRoom room, Button opener)
 {
  var overlay = new Grid { Background = new SolidColorBrush(Color.FromArgb(83, 28, 42, 70)) };
  Panel.SetZIndex(overlay, 20);
  KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle);
  KeyboardNavigation.SetControlTabNavigation(overlay, KeyboardNavigationMode.Cycle);
  void Close()
  {
   Surface.Children.Remove(overlay);
   opener.Focus();
  }

  var content = S();
  var heading = new DockPanel();
  var close = B("×", Close);
  close.Padding = new Thickness(7, 0, 7, 0);
  close.MinHeight = 26;
  close.Margin = new Thickness(8, 0, 0, 0);
  AutomationProperties.SetName(close, "关闭确认");
  DockPanel.SetDock(close, Dock.Right);
  heading.Children.Add(close);
  var clock = ClockIcon(28);
  clock.Margin = new Thickness(0, 0, 10, 0);
  heading.Children.Add(clock);
  var title = T("移除这条记录？", 24, true);
  title.Margin = new Thickness(0);
  heading.Children.Add(title);
  content.Children.Add(heading);
  var name = T($"将从最近房间中移除「{room.Name}」。", 15);
  name.Margin = new Thickness(0, 14, 0, 5);
  content.Children.Add(name);
  content.Children.Add(T($"房间号 {room.Code[..4]} {room.Code[4..]}", 13));
  var note = T("此操作仅移除本机的最近房间记录。", 13);
  note.Margin = new Thickness(0);
  content.Children.Add(new Border { Child = note, Padding = new Thickness(12, 9, 12, 9), CornerRadius = new CornerRadius(8),
   Background = new SolidColorBrush(Color.FromRgb(222, 234, 254)) });
  var feedback = T("", 13);
  feedback.Foreground = Brushes.DarkRed;
  feedback.Margin = new Thickness(0, 8, 0, 0);
  feedback.Visibility = Visibility.Collapsed;
  content.Children.Add(feedback);
  var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 13, 0, 0) };
  var cancel = B("取消", Close);
  cancel.Width = 124;
  AutomationProperties.SetAutomationId(cancel, "RecentRoomCancelRemove");
  actions.Children.Add(cancel);
  var confirm = B("移除记录", () =>
  {
   try
   {
    RecentRoomHistory.Remove(data, room.Session);
    recentRoomSaved = true;
    recentRoomNotice = $"已移除「{room.Name}」的本机记录。";
    ShowLanRecentRooms();
   }
   catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
   {
    feedback.Text = "本机记录保存失败，请重试。";
    feedback.Visibility = Visibility.Visible;
   }
  });
  confirm.Width = 124;
  confirm.Margin = new Thickness(0, 4, 0, 4);
  confirm.Foreground = Brushes.DarkRed;
  confirm.Background = new SolidColorBrush(Color.FromRgb(250, 221, 226));
  confirm.BorderBrush = confirm.Background;
  AutomationProperties.SetAutomationId(confirm, "RecentRoomConfirmRemove");
  actions.Children.Add(confirm);
  content.Children.Add(actions);
  var card = new Border { Child = content, Width = 424, Padding = new Thickness(22, 19, 22, 20), CornerRadius = new CornerRadius(14),
   HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
   Background = new SolidColorBrush(Color.FromRgb(244, 248, 255)), BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
   Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(30, 51, 84), BlurRadius = 26, ShadowDepth = 5, Opacity = .28 } };
  AutomationProperties.SetName(card, "移除最近房间记录确认");
  overlay.Children.Add(card);
  overlay.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
  Surface.Children.Add(overlay);
  cancel.Focus();
 }
}
