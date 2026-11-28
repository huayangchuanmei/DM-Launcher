using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 sealed record PreviewResourceVersion(string Name, string Game, string Loader, int Size);
 static readonly PreviewResourceVersion[] ResourceVersionExamples =
 [
  new("v2.4.0", "1.21.1", "Fabric", 4), new("v2.3.1", "1.21.1", "Fabric", 3),
  new("v1.9.0", "1.20.1", "Fabric", 3), new("v1.8.2", "1.20.1", "Forge", 3)
 ];
 sealed class ResourceInstallDraft
 {
  public GameInstance? Target;
  public PreviewResourceVersion? Version;
  public bool OptionalPack;
 }

 void PopulateResourceVersionPreview(StackPanel body, ResourceInstallDraft draft)
 {
  body.Children.Clear();
  body.Children.Add(T("资源  /  Mod  /  建筑辅助", 13));
  body.Children.Add(T("建筑辅助", 29, true));
  body.Children.Add(T("示例资源 · 建筑工具", 14));
  var tabs = new WrapPanel();
  var intro = B("介绍", () => { });
  var versions = B("版本", () => { });
  var dependencies = B("依赖", () => { });
  foreach (var tab in new[] { intro, versions, dependencies }) tabs.Children.Add(tab);
  body.Children.Add(tabs);
  var stage = S();
  body.Children.Add(stage);
  intro.Click += (_, _) => ShowTab(0);
  versions.Click += (_, _) => ShowTab(1);
  dependencies.Click += (_, _) => ShowTab(2);
  ShowTab(1);
  void ShowTab(int tab)
  {
   stage.Children.Clear();
   var buttons = new[] { intro, versions, dependencies };
   for (var i = 0; i < buttons.Length; i++)
   {
    buttons[i].BorderBrush = i == tab ? blue : Brushes.Transparent;
    buttons[i].Background = i == tab ? new SolidColorBrush(Color.FromRgb(216, 231, 252)) : Brushes.Transparent;
   }
   if (tab == 0) stage.Children.Add(JavaPreviewPanel(T("示例资源用于演示建筑工具的版本与依赖选择。", 14), 12));
   if (tab == 2) stage.Children.Add(JavaPreviewPanel(T("核心前置为必需依赖。配套素材包可在安装确认页选择。", 14), 12));
   if (tab == 1) PopulateVersions();
   else stage.Children.Add(B("返回资源列表", () => Show("资源", "Mod")));
  }
  void PopulateVersions()
  {
   var targets = RoomInstancePicker(draft.Target, addressOnly: true);
   ((ComboBoxItem)targets.Items[0]).Content = "示例实例 · 1.21.1 · Fabric";
   if (draft.Target is null) targets.SelectedIndex = 0;
   targets.Style = (Style)FindResource("PreviewCombo");
   AutomationProperties.SetName(targets, "目标实例");
   stage.Children.Add(GlobalGameField("安装到", targets, null, 47, 106));
   var table = S();
   table.Margin = new Thickness(0, 12, 0, 0);
   stage.Children.Add(table);
   var summary = T("", 14, true);
   stage.Children.Add(JavaPreviewPanel(summary, 10, true));
   var next = B("下一步：确认依赖", () => PopulateResourceInstallPreview(body, draft), true);
   var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
   footer.Children.Add(B("返回资源列表", () => Show("资源", "Mod")));
   footer.Children.Add(next);
   stage.Children.Add(footer);
   void Refresh()
   {
    var game = draft.Target?.Version ?? "1.21.1";
    var loader = draft.Target?.Loader ?? "Fabric";
    var matched = ResourceVersionExamples.Where(v => v.Game == game && v.Loader == loader).ToArray();
    if (draft.Version is null || !matched.Contains(draft.Version)) draft.Version = matched.FirstOrDefault();
    table.Children.Clear();
    table.Children.Add(PreviewTableRow(true, "版本", "游戏版本", "加载器", "文件大小", "选择"));
    foreach (var version in matched)
    {
     var radio = new RadioButton { GroupName = "ResourceVersionPreview", IsChecked = draft.Version == version, VerticalAlignment = VerticalAlignment.Center };
     AutomationProperties.SetName(radio, "选择 " + version.Name);
     radio.Checked += (_, _) => { draft.Version = version; UpdateSummary(); };
     table.Children.Add(PreviewTableRow(false, version.Name, version.Game, version.Loader, $"{version.Size} MB", radio));
    }
    if (matched.Length == 0) table.Children.Add(T("示例清单没有适配所选实例的版本。", 13));
    var others = S();
    foreach (var version in ResourceVersionExamples.Except(matched))
     others.Children.Add(PreviewTableRow(false, version.Name, version.Game, version.Loader, $"{version.Size} MB", "不适配"));
    if (others.Children.Count > 0) table.Children.Add(new Expander { Header = $"其他版本（{others.Children.Count}）", Content = others, Margin = new Thickness(0, 5, 0, 0) });
    UpdateSummary();
   }
   void UpdateSummary()
   {
    next.IsEnabled = draft.Version is not null;
    summary.Text = draft.Version is { } version ? $"已选 {version.Name} · 本体 {version.Size} MB · 1 项必需依赖（示例）" : "请选择兼容版本。";
   }
   targets.SelectionChanged += (_, _) => { draft.Target = (targets.SelectedItem as ComboBoxItem)?.Tag as GameInstance; Refresh(); };
   Refresh();
  }
 }

 void PopulateResourceInstallPreview(StackPanel body, ResourceInstallDraft draft)
 {
  if (draft.Version is not { } version) return;
  body.Children.Clear();
  body.Children.Add(T("资源  /  Mod  /  建筑辅助  /  安装确认", 13));
  body.Children.Add(T("确认本次安装", 29, true));
  body.Children.Add(T($"建筑辅助 {version.Name} · {version.Loader} · {version.Game} · 示例", 15, true));
  body.Children.Add(JavaPreviewPanel(T($"安装到：{draft.Target?.Name ?? "示例实例"} · 运行状态待检查", 14), 10));
  var table = S();
  table.Margin = new Thickness(0, 14, 0, 0);
  table.Children.Add(PreviewTableRow(true, "内容", "类型", "大小", "选择"));
  table.Children.Add(PreviewTableRow(false, $"建筑辅助 {version.Name}", "本体", $"{version.Size} MB", "必选"));
  table.Children.Add(PreviewTableRow(false, "核心前置 v2.0.0", "必需依赖", "8 MB", "必选"));
  var optional = new CheckBox { Content = "选择", IsChecked = draft.OptionalPack, VerticalAlignment = VerticalAlignment.Center };
  AutomationProperties.SetName(optional, "选择配套素材包");
  table.Children.Add(PreviewTableRow(false, "配套素材包", "可选资源包", "32 MB", optional));
  body.Children.Add(table);
  var total = T("", 17, true);
  total.Margin = new Thickness(0);
  AutomationProperties.SetAutomationId(total, "ResourcePreviewTotal");
  body.Children.Add(JavaPreviewPanel(total, 12, true));
  void Calculate()
  {
   draft.OptionalPack = optional.IsChecked == true;
   total.Text = $"下载合计：{version.Size + 8 + (draft.OptionalPack ? 32 : 0)} MB · 示例";
  }
  optional.Checked += (_, _) => Calculate();
  optional.Unchecked += (_, _) => Calculate();
  Calculate();
  body.Children.Add(T("实际资源来源、目录写入和空间仍待检查。", 13));
  var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
  actions.Children.Add(B("返回版本选择", () => PopulateResourceVersionPreview(body, draft)));
  var install = B("确认下载并安装", () => { }, true);
  install.IsEnabled = false;
  actions.Children.Add(install);
  body.Children.Add(actions);
 }

 static Border PreviewTableRow(bool header, params object[] cells)
 {
  var row = new Grid { MinHeight = 39 };
  for (var i = 0; i < cells.Length; i++)
  {
   row.ColumnDefinitions.Add(new() { Width = new GridLength(i == 0 ? 1.55 : 1, GridUnitType.Star) });
   var cell = cells[i] as FrameworkElement ?? new TextBlock { Text = (string)cells[i], TextTrimming = TextTrimming.CharacterEllipsis,
    FontSize = 14, FontWeight = header ? FontWeights.SemiBold : FontWeights.Normal };
   cell.Margin = new Thickness(10, 0, 6, 0);
   cell.VerticalAlignment = VerticalAlignment.Center;
   Grid.SetColumn(cell, i);
   row.Children.Add(cell);
  }
  return new Border { Child = row, CornerRadius = header ? new CornerRadius(7) : new CornerRadius(0),
   Background = header ? new SolidColorBrush(Color.FromRgb(222, 233, 249)) : Brushes.Transparent,
   BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = new SolidColorBrush(Color.FromRgb(211, 224, 246)) };
 }
}
