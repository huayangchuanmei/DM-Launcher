using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 void RenderRoomManagementHeading(StackPanel panel, LanRoomOffer room, string section, string title)
 {
  panel.Children.Clear();
  var breadcrumb = T($"联机  /  我的房间  /  {section}", 13);
  breadcrumb.Foreground = blue;
  panel.Children.Add(breadcrumb);
  var heading = T(title, 29, true);
  heading.Margin = new Thickness(0, 0, 0, 5);
  panel.Children.Add(heading);
  panel.Children.Add(T($"{room.Name} · {room.Code[..4]} {room.Code[4..]} · 房主", 15));
 }

 void PopulateLanRoomMembers(StackPanel panel, LanRoomOffer room)
 {
  RenderRoomManagementHeading(panel, room, "成员管理", "管理房间成员");
  panel.Children.Add(JavaPreviewPanel(T("启动器已确认本机房主。访客名单和移出权限待接入。", 14), 10, true));
  var roster = S();
  roster.Margin = new Thickness(0, 16, 0, 5);
  roster.Children.Add(PreviewTableRow(true, "玩家", "身份与状态", "操作"));
  roster.Children.Add(PreviewTableRow(false, "本机房主", "局域网房主", "—"));
  var preview = B("预览移出确认", () => ShowRemoveMemberPreview(panel, room));
  preview.HorizontalAlignment = HorizontalAlignment.Left;
  preview.Margin = new Thickness(8, 4, 0, 4);
  roster.Children.Add(PreviewTableRow(false, "示例访客", "界面预览", preview));
  panel.Children.Add(roster);
  panel.Children.Add(T("实际成员连接由 Minecraft 管理。", 13));
  var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
  footer.Children.Add(B("返回房间详情", () => PopulatePublishedLanRoom(panel, room)));
  footer.Children.Add(B("邀请朋友", () => PopulateLanRoomInvitation(panel, room), true));
  panel.Children.Add(footer);
 }

 void PopulateLanRoomSettings(StackPanel panel, LanRoomOffer room)
 {
  RenderRoomManagementHeading(panel, room, "房间设置", "房间设置");
  var fields = S();
  fields.Children.Add(GlobalGameField("房间名称", new TextBox { Text = room.Name, IsReadOnly = true, Height = 34 }, null, 52, 140));
  fields.Children.Add(GlobalGameField("身份策略", T("由 Minecraft 验证", 14), null, 47, 140));
  fields.Children.Add(GlobalGameField("连接策略", T("仅局域网", 14), null, 47, 140));
  fields.Children.Add(GlobalGameField("房间密码", T("当前为公开房间", 14), B("预览更改密码", () => ShowRoomPasswordPreview(room)), 52, 140));
  var environment = room.Environment;
  var summary = environment is null ? "房主仅分享游戏地址" : $"{environment.GameVersion} · {RoomLoaderLabel(environment)}"
   + (environment.JavaMajor is int java ? $" · 声明 Java {java}" : "");
  fields.Children.Add(GlobalGameField("游戏环境", T(summary, 14), null, 47, 140));
  panel.Children.Add(JavaPreviewPanel(fields, 12));
  panel.Children.Add(T("发布期间显示当前配置。调整房间名称可停止分享后重新创建。", 13));
  var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
  actions.Children.Add(B("返回房间详情", () => PopulatePublishedLanRoom(panel, room)));
  var save = B("保存名称", () => { }, true);
  save.IsEnabled = false;
  actions.Children.Add(save);
  panel.Children.Add(actions);
 }

 void ShowRemoveMemberPreview(StackPanel panel, LanRoomOffer room)
 {
  ShowRoomManagementPreviewDialog("移出示例访客？", room, body =>
  {
   body.Children.Add(T("移出会结束访客的本次加入。当前为确认界面预览。", 14));
   body.Children.Add(JavaPreviewPanel(T("实际成员管理待接入，当前连接由 Minecraft 管理。", 13), 10));
  }, "移出成员", "RoomRemoveMemberPreview", () => PopulateGuestRemovedPreview(panel, room));
 }

 void ShowRoomPasswordPreview(LanRoomOffer room)
 {
  ShowRoomManagementPreviewDialog("更改房间密码", room, body =>
  {
   foreach (var label in new[] { "新密码", "确认新密码" })
    body.Children.Add(GlobalGameField(label, new TextBlock { Text = "密码验证待接入", Foreground = Brushes.SlateGray, FontSize = 14 }, null, 41, 112));
   body.Children.Add(JavaPreviewPanel(T("密码变更后，访客需要重新通过验证。当前房间为公开房间。", 13), 10));
  }, "保存并重新验证", "RoomPasswordPreview");
 }

 void PopulateGuestRemovedPreview(StackPanel panel, LanRoomOffer room)
 {
  panel.Children.Clear();
  panel.Children.Add(T("联机  /  房间详情  /  连接结束预览", 13));
  panel.Children.Add(T("你已被移出房间", 29, true));
  panel.Children.Add(T($"{room.Name} · {room.Code[..4]} {room.Code[4..]} · 示例状态", 15));
  var warning = T("状态预览 · 房主结束本次加入时显示此页面。", 15, true);
  warning.Margin = new Thickness(0);
  panel.Children.Add(new Border { Child = warning, Padding = new Thickness(12), CornerRadius = new CornerRadius(8),
   Background = new SolidColorBrush(Color.FromRgb(255, 241, 219)), Margin = new Thickness(0, 7, 0, 13) });
  LanRoomInfoRow(panel, "联机状态", "断开 · 示例");
  LanRoomInfoRow(panel, "游戏实例", "可在本机实例中查看");
  LanRoomInfoRow(panel, "本地数据", "由本机游戏管理");
  var next = T("再次加入前，请与房主确认房间号和访问要求。", 14);
  next.Margin = new Thickness(0, 15, 0, 8);
  panel.Children.Add(next);
  var actions = new WrapPanel();
  actions.Children.Add(B("返回成员管理", () => PopulateLanRoomMembers(panel, room), true));
  actions.Children.Add(B("返回联机大厅", () => Show("联机")));
  actions.Children.Add(B("查看本地实例", GameManager));
  panel.Children.Add(actions);
 }

 void ShowRoomManagementPreviewDialog(string title, LanRoomOffer room, Action<StackPanel> populate, string confirmLabel,
  string automationId, Action? guestPreview = null)
 {
  var overlay = new Grid { Background = new SolidColorBrush(Color.FromArgb(92, 28, 42, 70)) };
  Panel.SetZIndex(overlay, 20);
  KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle);
  var body = S();
  body.Children.Add(T(title, 24, true));
  body.Children.Add(T($"{room.Name} · {room.Code[..4]} {room.Code[4..]}", 15));
  populate(body);
  void Close() => Surface.Children.Remove(overlay);
  var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 11, 0, 0) };
  if (guestPreview is not null) actions.Children.Add(B("预览访客提示", () => { Close(); guestPreview(); }));
  var cancel = B("取消", Close);
  actions.Children.Add(cancel);
  var confirm = B(confirmLabel, () => { }, true);
  confirm.IsEnabled = false;
  actions.Children.Add(confirm);
  body.Children.Add(actions);
  var card = new Border { Child = body, Width = 450, Padding = new Thickness(22), CornerRadius = new CornerRadius(14),
   Background = new SolidColorBrush(Color.FromRgb(244, 248, 255)), BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
   HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
  AutomationProperties.SetAutomationId(card, automationId);
  overlay.Children.Add(card);
  overlay.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
  Surface.Children.Add(overlay);
  cancel.Focus();
 }
}
