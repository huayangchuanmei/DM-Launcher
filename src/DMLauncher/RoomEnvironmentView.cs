using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 ComboBox RoomInstancePicker(GameInstance? preferred, bool addressOnly = false)
 {
  var selector = new ComboBox();
  if (addressOnly) selector.Items.Add(new ComboBoxItem { Content = "仅分享地址" });
  foreach (var instance in library?.Items ?? [])
  {
   var option = new ComboBoxItem { Content = $"{instance.Name} · {instance.Version}", Tag = instance };
   selector.Items.Add(option);
   if (instance.Id == preferred?.Id) selector.SelectedItem = option;
  }
  if (selector.SelectedIndex < 0 && selector.Items.Count > 0) selector.SelectedIndex = 0;
  return selector;
 }

 static string RoomLoaderLabel(RoomEnvironment profile) => profile.Loader switch
 {
  "Vanilla" => "原版",
  "Unknown" => "未识别加载器",
  _ => $"{profile.Loader} {profile.LoaderVersion ?? "版本未知"}"
 };

 static bool HasKnownRoomLoader(RoomEnvironment profile) =>
  profile.Loader == "Vanilla" || (profile.Loader != "Unknown" && profile.LoaderVersion is not null);

 void PopulateRoomEnvironment(StackPanel panel)
 {
  if (locatedLanRoom is not { Offer: { } room, Endpoint: { } endpoint })
  {
   panel.Children.Add(T("请先用房间号查找房间。", 15));
   panel.Children.Add(B("返回联机大厅", () => Show("联机")));
   return;
  }
  panel.Children.Clear();
  var breadcrumb = T("联机  /  加入房间  /  环境检查", 13);
  breadcrumb.Foreground = blue;
  panel.Children.Add(breadcrumb);
  var title = T("加入前，准备好你的世界", 30, true);
  title.Margin = new Thickness(0, 0, 0, 4);
  panel.Children.Add(title);
  panel.Children.Add(T($"{room.Name} · {room.Code[..4]} {room.Code[4..]}", 15));
  panel.Children.Add(RoomEnvironmentSteps());
  if (room.Environment is not { } expected)
  {
   panel.Children.Add(RoomJoinNotice("房主仅分享了游戏地址。请向房主确认游戏版本、加载器与必需模组。"));
   var actions = new WrapPanel();
   actions.Children.Add(B("前往网络检测", () => ShowRoomJoinNetwork(room, endpoint, () => Show("联机", "环境准备")), true));
   actions.Children.Add(B("返回房间详情", () => Show("联机", "房间详情")));
   panel.Children.Add(actions);
   return;
  }
  var preferred = library?.Items.FirstOrDefault(instance => instance.VersionId == expected.VersionId) ?? library?.Selected;
  var instances = RoomInstancePicker(preferred);
  instances.Style = (Style)FindResource("PreviewCombo");
  AutomationProperties.SetName(instances, "访客本机实例");
  var instanceRow = new Grid();
  instanceRow.ColumnDefinitions.Add(new() { Width = new GridLength(44) });
  instanceRow.ColumnDefinitions.Add(new() { Width = new GridLength(174) });
  instanceRow.ColumnDefinitions.Add(new());
  var icon = Glyph("\uE81E", 27);
  icon.Foreground = blue;
  instanceRow.Children.Add(icon);
  var instanceLabel = S();
  instanceLabel.Children.Add(new TextBlock { Text = "选择本机实例", FontSize = 15, FontWeight = FontWeights.SemiBold });
  instanceLabel.Children.Add(new TextBlock { Text = "只读检查 · 原实例不修改", FontSize = 12, Margin = new Thickness(0, 3, 0, 0) });
  Grid.SetColumn(instanceLabel, 1);
  instanceRow.Children.Add(instanceLabel);
  Grid.SetColumn(instances, 2);
  instanceRow.Children.Add(instances);
  panel.Children.Add(JavaPreviewPanel(instanceRow, 12, true));

  var table = S();
  table.Margin = new Thickness(0, 14, 0, 0);
  panel.Children.Add(table);
  var feedback = T(instances.Items.Count == 0 ? "请先导入本机游戏实例。" : "选择本机实例，比较版本和启用的 Mod。", 13);
  feedback.Margin = new Thickness(0);
  AutomationProperties.SetAutomationId(feedback, "RoomEnvironmentStatus");
  void RenderRows(RoomEnvironment? actual = null)
  {
   table.Children.Clear();
   table.Children.Add(RoomEnvironmentRow("检查项", "房主要求", "本机情况", "状态", header: true));
   string State(bool? same) => same switch { true => "一致", false => "有差异", _ => "待确认" };
   var sameGame = actual is null ? (bool?)null : actual.GameVersion == expected.GameVersion;
   var sameLoader = actual is not null && HasKnownRoomLoader(expected) && HasKnownRoomLoader(actual)
    ? actual.Loader == expected.Loader && actual.LoaderVersion == expected.LoaderVersion : (bool?)null;
   var sameJava = actual?.JavaMajor is int local && expected.JavaMajor is int host ? local == host : (bool?)null;
   var sameMods = actual is null ? (bool?)null
    : actual.ModCount == expected.ModCount && string.Equals(actual.ModDigest, expected.ModDigest, StringComparison.OrdinalIgnoreCase);
   table.Children.Add(RoomEnvironmentRow("游戏版本", expected.GameVersion, actual?.GameVersion ?? "—", State(sameGame), sameGame));
   table.Children.Add(RoomEnvironmentRow("加载器", RoomLoaderLabel(expected), actual is null ? "—" : RoomLoaderLabel(actual), State(sameLoader), sameLoader));
   table.Children.Add(RoomEnvironmentRow("Java 声明", expected.JavaMajor is int major ? $"Java {major}" : "未声明",
    actual is null ? "—" : actual.JavaMajor is int localMajor ? $"Java {localMajor}" : "未声明",
    sameJava == true ? "声明一致" : State(sameJava), sameJava));
   table.Children.Add(RoomEnvironmentRow("Mod 内容", $"{expected.ModCount} 个", actual is null ? "—" : $"本机 {actual.ModCount} 个", State(sameMods), sameMods));
   if (actual is not null)
    feedback.Text = sameGame == true && sameLoader == true && sameJava == true && sameMods == true
     ? "所选实例的版本、Java 声明和 Mod 内容一致。" : "环境有差异或仍有待确认的项目。";
  }
  var check = B("检查本机环境", () => { }, true);
  check.IsEnabled = instances.Items.Count > 0;
  RoomEnvironment? checkedInstance = null;
  Func<IReadOnlyList<string>, CancellationToken, Task<RoomModPreparationResult>>? prepareLocalMods = null;
  var modDetails = S();
  modDetails.Visibility = Visibility.Collapsed;
  var detailsButton = B("查看模组差异", () =>
  {
   modDetails.Visibility = modDetails.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
   if (modDetails.Visibility == Visibility.Visible) modDetails.BringIntoView();
  });
  detailsButton.Visibility = Visibility.Collapsed;
  void ResetModDetails()
  {
   modDetails.Children.Clear();
   modDetails.Visibility = detailsButton.Visibility = Visibility.Collapsed;
  }
  instances.SelectionChanged += (_, _) =>
  {
   RenderRows();
   checkedInstance = null;
   prepareLocalMods = null;
   ResetModDetails();
   feedback.Text = "所选实例待检查。";
  };
  RenderRows();
  var summary = new Grid();
  summary.ColumnDefinitions.Add(new());
  summary.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
  summary.ColumnDefinitions.Add(new());
  var download = Heading("下载量 · 待计算", "\uE896");
  download.Margin = new Thickness(0);
  ((TextBlock)download.Children[1]).FontSize = 14;
  summary.Children.Add(download);
  var divider = new Border { Width = 1, Margin = new Thickness(0, 1, 12, 1), Background = new SolidColorBrush(Color.FromRgb(186, 203, 231)) };
  Grid.SetColumn(divider, 1);
  summary.Children.Add(divider);
  var disk = Heading("磁盘空间 · 待检查", "\uEDA2");
  disk.Margin = new Thickness(0);
  ((TextBlock)disk.Children[1]).FontSize = 14;
  Grid.SetColumn(disk, 2);
  summary.Children.Add(disk);
  panel.Children.Add(JavaPreviewPanel(summary, 8));
  var note = S();
  note.Children.Add(feedback);
  var limits = T("Java 实际运行环境待验证。光影和资源包可选，数据包由房主世界加载。", 12);
  limits.Margin = new Thickness(0, 5, 0, 0);
  note.Children.Add(limits);
  var noteCard = JavaPreviewPanel(note, 10);
  panel.Children.Add(noteCard);
  var footer = new WrapPanel { Margin = new Thickness(0, 13, 0, 0) };
  footer.Children.Add(check);
  var prepare = B("查看准备状态", () => ShowRoomJoinPreparation(checkedInstance, prepareLocalMods));
  footer.Children.Add(prepare);
  footer.Children.Add(detailsButton);
  footer.Children.Add(B("返回房间详情", () => Show("联机", "房间详情")));
  panel.Children.Add(footer);
  panel.Children.Add(modDetails);
  check.Click += async (_, _) =>
  {
   if ((instances.SelectedItem as ComboBoxItem)?.Tag is not GameInstance selected) return;
   using var operation = new CancellationTokenSource();
   RoutedEventHandler cancel = (_, _) => operation.Cancel();
   feedback.Unloaded += cancel;
   check.IsEnabled = false;
   instances.IsEnabled = false;
   RenderRows();
   checkedInstance = null;
   prepareLocalMods = null;
   ResetModDetails();
   prepare.IsEnabled = false;
   feedback.Text = "正在读取实例并计算 Mod 指纹…";
   try
   {
    var snapshot = await Task.Run(() => RoomEnvironment.ReadSnapshotAsync(selected, operation.Token), operation.Token);
    if (operation.IsCancellationRequested || !panel.Children.Contains(noteCard)) return;
    var actual = snapshot.Profile;
    RenderRows(actual);
    checkedInstance = actual;
    void SetPreparation(IReadOnlyList<RoomModFile> files)
    {
     if (actual.GameVersion == expected.GameVersion && HasKnownRoomLoader(actual) && HasKnownRoomLoader(expected)
      && actual.Loader == expected.Loader && actual.LoaderVersion == expected.LoaderVersion)
      prepareLocalMods = (additionalFiles, token) =>
       RoomModPreparation.PrepareAsync(data, room.Session, selected.GameDirectory, expected, files, token, additionalFiles);
    }
    if (actual.ModCount == expected.ModCount && string.Equals(actual.ModDigest, expected.ModDigest, StringComparison.OrdinalIgnoreCase))
    {
     SetPreparation(snapshot.Mods);
     return;
    }
    if (room.ManifestPort is not int manifestPort)
    {
     feedback.Text += " 房主未提供逐项模组清单。";
     return;
    }
    try
    {
     var address = new IPEndPoint(endpoint.Address, manifestPort);
     var hostMods = await RoomModManifest.FetchAsync(address, room.Session, expected, operation.Token);
     if (operation.IsCancellationRequested || !panel.Children.Contains(noteCard)) return;
     RenderModDifference(modDetails, RoomModManifest.Compare(hostMods, snapshot.Mods));
     SetPreparation(hostMods);
     detailsButton.Visibility = Visibility.Visible;
    }
    catch (Exception ex) when (!operation.IsCancellationRequested &&
     (ex is IOException or InvalidDataException or JsonException or SocketException or OperationCanceledException))
    {
     feedback.Text += " 暂时无法核对逐项模组清单，可重新检查。";
    }
   }
   catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
   catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
   {
    feedback.Text = "无法读取所选实例。请检查版本描述或 Mod 文件后重试。";
   }
   finally
   {
    feedback.Unloaded -= cancel;
    check.IsEnabled = true;
    instances.IsEnabled = true;
    prepare.IsEnabled = true;
   }
  };
 }

 void RenderModDifference(StackPanel panel, RoomModDifference difference)
 {
  panel.Children.Add(T("启用模组差异", 17, true));
  panel.Children.Add(T("以下是联机实例的待办清单。当前检查只读取文件。", 12));
  var files = new ListBox { MaxHeight = 180, BorderThickness = new Thickness(0),
   Background = Brushes.Transparent, HorizontalContentAlignment = HorizontalAlignment.Stretch };
  foreach (var file in difference.Missing)
   files.Items.Add(RoomEnvironmentRow("需要补齐", file.Name, "房主启用", "本机未启用", false));
  foreach (var file in difference.Extra)
   files.Items.Add(RoomEnvironmentRow("需要禁用", file.Name, "本机启用", "房主清单外", false));
  panel.Children.Add(JavaPreviewPanel(files, 8));
 }

 FrameworkElement RoomEnvironmentSteps()
 {
  var strip = new Grid { Margin = new Thickness(0, 2, 0, 9) };
  var labels = new[] { "房间已找到", "游戏身份待验证", "环境确认", "连接待开始" };
  for (var i = 0; i < labels.Length; i++)
  {
   if (i > 0)
   {
    strip.ColumnDefinitions.Add(new());
    var line = new Border { Height = 1, Background = new SolidColorBrush(Color.FromRgb(174, 190, 216)), Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
    Grid.SetColumn(line, i * 2 - 1);
    strip.Children.Add(line);
   }
   strip.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
   var stepContent = new StackPanel { Orientation = Orientation.Horizontal };
   var marker = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(1.5),
    BorderBrush = i is 0 or 2 ? blue : new SolidColorBrush(Color.FromRgb(158, 176, 205)), Background = i == 0 ? blue : Brushes.Transparent,
    Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
   if (i == 0) marker.Child = new TextBlock { Text = "✓", FontSize = 13, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
   if (i == 2) marker.Child = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = blue,
    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
   stepContent.Children.Add(marker);
   var label = new TextBlock { Text = labels[i], FontSize = 14, VerticalAlignment = VerticalAlignment.Center,
    Foreground = i is 0 or 2 ? blue : new SolidColorBrush(Color.FromRgb(69, 87, 116)) };
   stepContent.Children.Add(label);
   var step = new Border { Child = stepContent, Padding = new Thickness(7, 6, 7, 6), CornerRadius = new CornerRadius(17),
    Background = i == 2 ? new SolidColorBrush(Color.FromRgb(214, 229, 253)) : Brushes.Transparent };
   Grid.SetColumn(step, i * 2);
   strip.Children.Add(step);
  }
  return strip;
 }

 FrameworkElement RoomEnvironmentRow(string name, string expected, string actual, string status, bool? match = null, bool header = false)
 {
  var grid = new Grid { MinHeight = header ? 32 : 36 };
  grid.ColumnDefinitions.Add(new() { Width = new GridLength(120) });
  grid.ColumnDefinitions.Add(new());
  grid.ColumnDefinitions.Add(new());
  grid.ColumnDefinitions.Add(new() { Width = new GridLength(110) });
  var cells = new[] { name, expected, actual, status };
  for (var i = 0; i < cells.Length; i++)
  {
   var label = new TextBlock { Text = cells[i], FontSize = 14, FontWeight = header ? FontWeights.SemiBold : FontWeights.Normal,
    Margin = new Thickness(10, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = cells[i] };
   FrameworkElement cell = label;
   if (!header && i == 3)
   {
    label.Margin = new Thickness(0);
    label.Foreground = new SolidColorBrush(match switch { true => Color.FromRgb(22, 109, 65), false => Color.FromRgb(141, 74, 11), _ => Color.FromRgb(72, 91, 123) });
    cell = new Border { Child = label, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(5, 0, 0, 0),
     CornerRadius = new CornerRadius(10), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left,
     Background = new SolidColorBrush(match switch { true => Color.FromRgb(217, 239, 226), false => Color.FromRgb(255, 233, 202), _ => Color.FromRgb(225, 233, 248) }) };
   }
   Grid.SetColumn(cell, i);
   grid.Children.Add(cell);
  }
  return new Border { Child = grid,
   Background = header ? new SolidColorBrush(Color.FromRgb(225, 234, 250)) : Brushes.Transparent,
   CornerRadius = header ? new CornerRadius(8) : new CornerRadius(0),
   BorderThickness = header ? new Thickness(0) : new Thickness(0, 0, 0, 1),
   BorderBrush = new SolidColorBrush(Color.FromRgb(211, 224, 246)) };
 }
}
