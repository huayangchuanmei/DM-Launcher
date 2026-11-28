using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;

namespace DMLauncher;

public partial class MainWindow
{
 void PopulateRuntimeCompatibility(StackPanel body, LaunchSettingsPreview draft)
 {
  body.Children.Clear();
  body.Children.Add(JavaText("设置 / 游戏 / 高级 / 兼容选项", 12));
  body.Children.Add(JavaText("运行时与兼容选项", 28, true));
  var instance = JavaText(library?.Selected is { } selected ? "当前实例：" + selected.Name : "尚未选择实例", 14);
  instance.TextWrapping = TextWrapping.NoWrap;
  instance.TextTrimming = TextTrimming.CharacterEllipsis;
  instance.ToolTip = instance.Text;
  body.Children.Add(instance);

  ComboBox Choice(string[] values, int selectedIndex) => new()
  {
   ItemsSource = values,
   SelectedIndex = selectedIndex,
   Height = 36,
   Style = (Style)FindResource("PreviewCombo")
  };

  var runtime = new StackPanel();
  var java = Choice(["自动匹配（待检测）"], 0);
  var scan = B("重新扫描", () => { });
  scan.IsEnabled = false;
  scan.ToolTip = "Java 扫描尚未接入";
  scan.Margin = new Thickness(12, 0, 0, 0);
  runtime.Children.Add(GlobalGameField("Java 运行时", java, scan, 52, 205));
  var gc = Choice(["使用所选 Java 默认策略", "自定义 JVM 参数（草稿）"], draft.GcStrategy);
  runtime.Children.Add(GlobalGameField("垃圾回收策略", gc, null, 52, 205));
  runtime.Children.Add(JavaText("自定义参数需要检查 Java 版本及参数冲突。", 12));
  body.Children.Add(JavaPreviewPanel(runtime, 10));

  var heading = JavaText("兼容开关", 20, true);
  heading.Margin = new Thickness(0, 14, 0, 4);
  body.Children.Add(heading);
  var compatibility = new StackPanel();
  var wrapper = Choice(["自动（按启动链）", "禁用（排查草稿）"], draft.LaunchWrapperMode);
  AutomationProperties.SetAutomationId(wrapper, "LaunchWrapperPreview");
  var agent = Choice(["自动（按版本）", "禁用（排查草稿）"], draft.UnsafeAgentMode);
  var gpu = PreviewSwitch("请求高性能显卡（草稿）", draft.PreferHighPerformanceGpu);
  compatibility.Children.Add(GlobalGameField("Java Launch Wrapper", wrapper, null, 55, 205));
  compatibility.Children.Add(GlobalGameField("LWJGL Unsafe Agent", agent, null, 55, 205));
  compatibility.Children.Add(GlobalGameField("高性能显卡偏好", gpu, null, 55, 205));
  body.Children.Add(JavaPreviewPanel(compatibility, 10));
  body.Children.Add(JavaPreviewPanel(JavaText("当前为设置草稿。Java、辅助组件兼容性和显卡偏好尚未验证或应用。", 12), 10, true));

  gc.SelectionChanged += (_, _) => draft.GcStrategy = gc.SelectedIndex;
  wrapper.SelectionChanged += (_, _) => draft.LaunchWrapperMode = wrapper.SelectedIndex;
  agent.SelectionChanged += (_, _) => draft.UnsafeAgentMode = agent.SelectedIndex;
  gpu.Checked += (_, _) => draft.PreferHighPerformanceGpu = true;
  gpu.Unchecked += (_, _) => draft.PreferHighPerformanceGpu = false;

  var footer = new StackPanel
  {
   Orientation = Orientation.Horizontal,
   HorizontalAlignment = HorizontalAlignment.Right,
   Margin = new Thickness(0, 14, 0, 0)
  };
  footer.Children.Add(B("返回高级设置", () => PopulateAdvancedLaunch(body, draft)));
  footer.Children.Add(B("恢复自动", () =>
  {
   gc.SelectedIndex = wrapper.SelectedIndex = agent.SelectedIndex = 0;
   gpu.IsChecked = false;
  }));
  var save = B("保存设置", () => { }, true);
  save.IsEnabled = false;
  save.ToolTip = "兼容性检测和设置保存尚未接入";
  footer.Children.Add(save);
  body.Children.Add(footer);
 }
}
