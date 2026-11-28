using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace DMLauncher;

public partial class MainWindow
{
 void PopulateResourcePreferences(StackPanel body, Action cancel)
 {
  body.Children.Clear();
  body.Children.Add(JavaText("设置 / 游戏 / 资源偏好", 12));
  body.Children.Add(JavaText("资源与辅助偏好", 28, true));
  body.Children.Add(JavaText("设置草稿 · 当前仅供预览。", 13));

  ComboBox Choice(params string[] options) => new()
  {
   ItemsSource = options,
   SelectedIndex = 0,
   Height = 34,
   Style = (Style)FindResource("PreviewCombo")
  };

  var community = new StackPanel();
  community.Children.Add(JavaText("社区资源", 20, true));
  var source = Choice("优先使用原始来源", "仅使用原始来源");
  var format = Choice("名称 · 版本 · 原文件名", "原文件名");
  var mods = Choice("标题显示译名，详情保留原文件名", "标题显示原文件名");
  community.Children.Add(GlobalGameField("来源策略", source, null, 48));
  community.Children.Add(GlobalGameField("文件显示格式", format, null, 48));
  community.Children.Add(GlobalGameField("Mod 管理样式", mods, null, 48));
  community.Children.Add(JavaText("显示格式与安装、依赖识别使用的原文件信息分开管理。", 12));
  body.Children.Add(JavaPreviewPanel(community, 12));

  var assistance = new StackPanel();
  assistance.Children.Add(JavaText("游戏辅助", 20, true));
  CheckBox Option(string label, bool enabled) => new()
  {
   Content = label,
   IsChecked = enabled,
   VerticalAlignment = VerticalAlignment.Center,
   FontSize = 15
  };
  var releases = Option("正式版更新提示", true);
  var snapshots = Option("测试版更新提示", false);
  AutomationProperties.SetAutomationId(snapshots, "ResourceSnapshotPreview");
  var language = Option("新实例优先使用中文", true);
  foreach (var option in new[] { releases, snapshots, language })
  {
   assistance.Children.Add(new Border
   {
    Child = option,
    MinHeight = 36,
    Padding = new Thickness(8, 4, 8, 4)
   });
  }
  assistance.Children.Add(JavaPreviewPanel(JavaText("语言偏好用于新实例初始化。已有实例的语言调整需单独确认。", 12), 8, true));
  body.Children.Add(JavaPreviewPanel(assistance, 12));

  var footer = new StackPanel
  {
   Orientation = Orientation.Horizontal,
   HorizontalAlignment = HorizontalAlignment.Right,
   Margin = new Thickness(0, 12, 0, 0)
  };
  footer.Children.Add(B("恢复默认", () =>
  {
   source.SelectedIndex = format.SelectedIndex = mods.SelectedIndex = 0;
   releases.IsChecked = language.IsChecked = true;
   snapshots.IsChecked = false;
  }));
  footer.Children.Add(B("取消", cancel));
  var save = B("保存设置", () => { }, true);
  save.IsEnabled = false;
  save.ToolTip = "偏好保存与应用尚未接入";
  footer.Children.Add(save);
  body.Children.Add(footer);
 }
}
