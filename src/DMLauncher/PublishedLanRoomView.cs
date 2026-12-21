using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 void PopulatePublishedLanRoom(StackPanel panel, LanRoomOffer room)
 {
  panel.Children.Clear();
  var ink = new SolidColorBrush(Color.FromRgb(28, 30, 33));
  var muted = new SolidColorBrush(Color.FromRgb(91, 97, 105));
  var line = new SolidColorBrush(Color.FromRgb(208, 216, 224));
  TextBlock Text(string value, double size = 14, bool bold = false)
  {
   var text = T(value, size, bold); text.Foreground = ink; return text;
  }
  Border Card(UIElement child, Thickness padding) => new() { Child = child, Padding = padding,
   BorderBrush = line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
   Background = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)) };
  var top = new DockPanel();
  var role = Text("房主", 13, true); role.Foreground = blue; role.Margin = new Thickness(12, 0, 0, 0);
  top.Children.Add(Text(room.Name + "  ·", 19, true)); top.Children.Add(role); panel.Children.Add(top);
  var heading = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 3, 0, 16) };
  Button? close = null;
  close = B("关闭房间", () => ConfirmLanRoomStop(room, close!)); close.Margin = new Thickness(12, 0, 0, 0);
  DockPanel.SetDock(close, Dock.Right); heading.Children.Add(close);
  var title = Text("邀请朋友加入", 34, true); title.Margin = new Thickness(0); heading.Children.Add(title); panel.Children.Add(heading);

  var hero = new Grid(); hero.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); hero.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); hero.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); hero.ColumnDefinitions.Add(new());
  var codeLabel = Text("房间号", 17, true); codeLabel.Margin = new Thickness(0, 0, 16, 0); codeLabel.VerticalAlignment = VerticalAlignment.Center; hero.Children.Add(codeLabel);
  var code = Text("", 30, true); code.Margin = new Thickness(0, 0, 18, 0); code.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(code, 1); hero.Children.Add(code);
  var copy = B("复制房间号", () => CopyLanRoomValue(PublishedRoomCode(room)), true); copy.Margin = new Thickness(0, 0, 18, 0); Grid.SetColumn(copy, 2); hero.Children.Add(copy);
  var codeHint = Text("", 13); codeHint.Margin = new Thickness(0); codeHint.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(codeHint, 3); hero.Children.Add(codeHint);
  System.Windows.Automation.AutomationProperties.SetAutomationId(code, "PublishedRoomCode");
  System.Windows.Automation.AutomationProperties.SetAutomationId(copy, "PublishedRoomCopy");
  panel.Children.Add(Card(hero, new Thickness(18, 16, 18, 16)));

  var channels = new Grid { Margin = new Thickness(0, 20, 0, 18) };
  channels.ColumnDefinitions.Add(new()); channels.ColumnDefinitions.Add(new() { Width = new GridLength(16) }); channels.ColumnDefinitions.Add(new());
  var lan = new StackPanel(); var remote = new StackPanel();
  void Channel(StackPanel content, string glyph, string name, string subtitle)
  {
   var row = new StackPanel { Orientation = Orientation.Horizontal };
   var icon = Glyph(glyph, 42); icon.Foreground = ink; icon.Margin = new Thickness(0, 0, 18, 12); row.Children.Add(icon);
   var labels = new StackPanel(); labels.Children.Add(Text(name, 29, true)); labels.Children.Add(Text(subtitle, 15)); row.Children.Add(labels); content.Children.Add(row);
  }
  Channel(lan, "\uE701", "局域网", "和朋友在同一 Wi-Fi");
  Channel(remote, "\uE774", "跨网络", "朋友在不同网络或地区");
  var lanState = Text("", 14, true); var crossState = Text("", 14, true);
  System.Windows.Automation.AutomationProperties.SetAutomationId(crossState, "PublishedCrossStatus");
  lan.Children.Add(lanState); remote.Children.Add(crossState);
  var lanDescription = Text("在同一局域网下建立连接，通常更快更稳定。", 13); lanDescription.Margin = new Thickness(0); lan.Children.Add(lanDescription);
  var remoteDescription = Text("通过互联网建立连接，适合不在同一网络的朋友。", 13); remoteDescription.Margin = new Thickness(0); remote.Children.Add(remoteDescription);
  var remoteCopy = B("复制跨网络邀请", () => { if (hostedPeerInvitation?.GamePort == room.GamePort) CopyLanRoomValue(hostedPeerInvitation.Encode()); });
  remoteCopy.HorizontalAlignment = HorizontalAlignment.Left; remoteCopy.Margin = new Thickness(0, 12, 0, 0);
  System.Windows.Automation.AutomationProperties.SetAutomationId(remoteCopy, "PublishedCrossInvitationCopy");
  remote.Children.Add(remoteCopy);
  var lanCard = Card(lan, new Thickness(20, 18, 20, 18)); channels.Children.Add(lanCard);
  var remoteCard = Card(remote, new Thickness(20, 18, 20, 18)); Grid.SetColumn(remoteCard, 2); channels.Children.Add(remoteCard); panel.Children.Add(channels);

  var advancedBody = new StackPanel { Margin = new Thickness(4, 12, 4, 4) };
  advancedBody.Children.Add(Text("共享节点用于发现和连接朋友；关闭房间时自动停止关联的联机服务。", 12));
  var advancedActions = new WrapPanel(); advancedActions.Children.Add(B("共享节点设置", ShowPeerNodeSettings));
  var retry = B("重试跨网络准备", () => RetryPublishedCross(room)); advancedActions.Children.Add(retry);
  var legacyCopy = B("复制完整邀请（兼容方式）", () => { if (hostedPeerInvitation?.GamePort == room.GamePort) CopyLanRoomValue(hostedPeerInvitation.Encode()); }); advancedActions.Children.Add(legacyCopy); advancedBody.Children.Add(advancedActions);
  var advanced = new Expander { Header = "高级连接设置", IsExpanded = false, Content = advancedBody, Foreground = ink, FontSize = 15, Padding = new Thickness(0, 10, 0, 10) };
  panel.Children.Add(new Border { Child = advanced, BorderBrush = line, BorderThickness = new Thickness(0, 1, 0, 1), Margin = new Thickness(0, 0, 0, 16) });

  panel.Children.Add(Text("成员", 23, true));
  var memberRow = new Grid(); memberRow.ColumnDefinitions.Add(new()); memberRow.ColumnDefinitions.Add(new());
  var playerName = LauncherSettings.Active.PlayerName;
  var host = Text((string.IsNullOrWhiteSpace(playerName) ? "本机房主" : playerName) + "  ·  房主", 15, true); host.Margin = new Thickness(0); memberRow.Children.Add(host);
  var environment = room.Environment;
  var game = Text(environment is null ? "未分享游戏环境" : "Minecraft " + environment.GameVersion + " · " + RoomLoaderLabel(environment), 13); game.Margin = new Thickness(8, 0, 0, 0); game.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(game, 1); memberRow.Children.Add(game);
  panel.Children.Add(Card(memberRow, new Thickness(16, 13, 16, 13)));
  var memberNote = Text("玩家连接状态由游戏内名单确认。", 12); memberNote.Foreground = muted; memberNote.Margin = new Thickness(0, 8, 0, 10); panel.Children.Add(memberNote);
  var secondary = new WrapPanel();
  var members = B("成员管理", () => PopulateLanRoomMembers(panel, room)); secondary.Children.Add(members);
  var settings = B("房间设置", () => PopulateLanRoomSettings(panel, room)); secondary.Children.Add(settings);
  secondary.Children.Add(B("返回大厅", () => Show("联机"))); panel.Children.Add(secondary);

  void Refresh()
  {
   var stopping = lanRoomPublishing?.IsCancellationRequested == true;
   var pending = PublishedRoomCodePending(room);
   var currentCode = PublishedRoomCode(room);
   codeLabel.Text = PeerDirectoryClient.IsConfigured ? "房间号" : "局域网房间号";
   code.Text = pending ? "准备中…" : currentCode.Length == 8 ? currentCode[..4] + " " + currentCode[4..] : currentCode;
   copy.Content = pending ? "正在准备房间号…" : "复制房间号";
   copy.IsEnabled = !stopping && !pending && currentCode.Length > 0;
   codeHint.Text = !PeerDirectoryClient.IsConfigured ? "此号码仅用于局域网；异地朋友请使用下方跨网络邀请。"
    : PublishedCrossReady(room) ? "同网、异地共用一个号码，自动选择连接方式。"
    : pending ? "正在自动准备跨网络连接，请稍候。" : "局域网可用；跨网络尚未就绪，请查看连接状态。";
   lanState.Text = stopping ? "正在关闭房间" : "可用 · 优先直连";
   crossState.Text = PublishedCrossStatus(room);
   remoteCopy.Visibility = PeerDirectoryClient.IsConfigured ? Visibility.Collapsed : Visibility.Visible;
   remoteCopy.IsEnabled = !stopping && hostedPeerInvitation?.GamePort == room.GamePort;
   legacyCopy.IsEnabled = !stopping && hostedPeerInvitation?.GamePort == room.GamePort;
   retry.IsEnabled = !stopping && peerRoomOperation is null && !PublishedCrossReady(room);
   close.IsEnabled = !stopping && lanRoomPublishing is not null;
   members.IsEnabled = settings.IsEnabled = !stopping;
  }
  var subscribed = false;
  hero.Loaded += (_, _) => { if (!subscribed) { PeerRoomChanged += Refresh; LanHostChanged += Refresh; subscribed = true; } Refresh(); };
  hero.Unloaded += (_, _) => { if (subscribed) { PeerRoomChanged -= Refresh; LanHostChanged -= Refresh; subscribed = false; } };
  Refresh();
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
