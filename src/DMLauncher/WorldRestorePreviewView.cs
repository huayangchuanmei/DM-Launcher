using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowWorldRestorePreview(GameInstance instance, LocalWorldFolder world)
 {
  var overlay = new Grid { Background = new SolidColorBrush(Color.FromArgb(92, 28, 42, 70)) };
  Panel.SetZIndex(overlay, 20);
  KeyboardNavigation.SetTabNavigation(overlay, KeyboardNavigationMode.Cycle);
  var body = S();
  body.Children.Add(T("恢复这个备份？", 24, true));
  var details = S();
  foreach (var item in new[] { ("目标世界", world.Name), ("所属实例", instance.Name), ("备份来源", "尚未选定"), ("游戏版本", instance.Version) })
  {
   var label = new TextBlock { Text = item.Item2, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = item.Item2, FontSize = 14 };
   details.Children.Add(GlobalGameField(item.Item1, label, null, 32, 98));
  }
  body.Children.Add(details);
  var warning = T("恢复会覆盖当前世界。恢复前须先备份当前存档。", 13, true);
  warning.Margin = new Thickness(0);
  warning.Foreground = Brushes.SaddleBrown;
  body.Children.Add(new Border { Child = warning, Padding = new Thickness(10), CornerRadius = new CornerRadius(7),
   Margin = new Thickness(0, 11, 0, 0), Background = new SolidColorBrush(Color.FromRgb(255, 239, 215)) });
  body.Children.Add(JavaPreviewPanel(T("备份完整性、版本兼容与世界运行状态均待检查。", 13), 10));
  var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 9, 0, 0) };
  void Close() => Surface.Children.Remove(overlay);
  var cancel = B("取消", Close);
  actions.Children.Add(cancel);
  var restore = B("备份并恢复", () => { }, true);
  restore.IsEnabled = false;
  actions.Children.Add(restore);
  body.Children.Add(actions);
  var card = new Border { Child = body, Width = 437, Padding = new Thickness(21), CornerRadius = new CornerRadius(14),
   Background = new SolidColorBrush(Color.FromRgb(244, 248, 255)), BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
   HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
  AutomationProperties.SetAutomationId(card, "WorldRestorePreview");
  overlay.Children.Add(card);
  overlay.PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { Close(); e.Handled = true; } };
  Surface.Children.Add(overlay);
  cancel.Focus();
 }
}
