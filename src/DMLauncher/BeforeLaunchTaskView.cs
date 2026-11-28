using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace DMLauncher;

public partial class MainWindow
{
 sealed record BeforeLaunchTaskDraft(bool Enabled = false, string Executable = "", string Arguments = "",
  string Directory = "", int FailurePolicy = 0, int TimeoutSeconds = 30);

 void PopulateBeforeLaunchTask(StackPanel body, LaunchSettingsPreview draft)
 {
  var task = draft.Task;
  body.Children.Clear();
  body.Children.Add(T("设置  /  游戏  /  高级  /  启动前任务", 13));
  body.Children.Add(T("配置启动前任务", 28, true));
  var fields = S();
  var enabled = PreviewSwitch("本机任务草稿", task.Enabled);
  fields.Children.Add(GlobalGameField("启用此任务", enabled, null, 43, 136));
  var executable = new TextBox { Text = task.Executable, Height = 34, MaxLength = 1024 };
  AutomationProperties.SetAutomationId(executable, "BeforeTaskExecutable");
  AutomationProperties.SetName(executable, "可执行文件");
  var browse = B("浏览…", () =>
  {
   var picker = new OpenFileDialog { Filter = "Windows 可执行文件|*.exe", CheckFileExists = true };
   if (picker.ShowDialog(this) == true) executable.Text = picker.FileName;
  });
  fields.Children.Add(GlobalGameField("可执行文件", executable, browse, 48, 136));
  var arguments = new TextBox { Text = task.Arguments, Height = 75, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxLength = 8192,
   VerticalScrollBarVisibility = ScrollBarVisibility.Auto, ToolTip = "每行一个参数" };
  AutomationProperties.SetName(arguments, "参数列表，每行一个参数");
  fields.Children.Add(GlobalGameField("参数列表", arguments, null, 86, 136));
  var directory = new TextBox { Text = task.Directory, Height = 34, MaxLength = 1024 };
  AutomationProperties.SetName(directory, "工作目录");
  fields.Children.Add(GlobalGameField("工作目录", directory, null, 48, 136));
  var failure = new ComboBox { ItemsSource = new[] { "停止启动并显示原因", "每次询问" },
   SelectedIndex = task.FailurePolicy, Style = (Style)FindResource("PreviewCombo") };
  AutomationProperties.SetName(failure, "任务失败后");
  fields.Children.Add(GlobalGameField("任务失败后", failure, null, 46, 136));
  var timeout = new TextBox { Text = task.TimeoutSeconds.ToString(CultureInfo.InvariantCulture), Height = 34, MaxLength = 3, Width = 95, HorizontalAlignment = HorizontalAlignment.Left };
  AutomationProperties.SetAutomationId(timeout, "BeforeTaskTimeout");
  AutomationProperties.SetName(timeout, "等待上限（秒）");
  fields.Children.Add(GlobalGameField("等待上限（秒）", timeout, null, 46, 136));
  body.Children.Add(JavaPreviewPanel(fields, 10));
  var feedback = T("", 13);
  feedback.Foreground = Brushes.SaddleBrown;
  feedback.Margin = new Thickness(0, 10, 0, 3);
  body.Children.Add(feedback);
  var footer = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
  footer.Children.Add(B("取消", () => PopulateAdvancedLaunch(body, draft)));
  var save = B("保存到草稿", () =>
  {
   draft.Task = new(enabled.IsChecked == true, executable.Text.Trim(), arguments.Text, directory.Text.Trim(), failure.SelectedIndex,
    int.Parse(timeout.Text, CultureInfo.InvariantCulture));
   PopulateAdvancedLaunch(body, draft);
  }, true);
  footer.Children.Add(save);
  body.Children.Add(footer);
  void Validate()
  {
   var path = executable.Text.Trim();
   var working = directory.Text.Trim();
   var validTimeout = int.TryParse(timeout.Text, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds is >= 1 and <= 600;
   var validProgram = enabled.IsChecked != true || (Path.IsPathFullyQualified(path) && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(path));
   var validDirectory = enabled.IsChecked != true || working.Length == 0 || (Path.IsPathFullyQualified(working) && System.IO.Directory.Exists(working));
   save.IsEnabled = validTimeout && validProgram && validDirectory;
   feedback.Text = !validTimeout ? "等待上限须为 1–600 秒。"
    : !validProgram ? "请选择本机已有的 .exe 文件。"
    : !validDirectory ? "工作目录需为本机已有的绝对路径。"
    : "此页编辑当前会话草稿。程序执行和持久化待接入。";
  }
  enabled.Checked += (_, _) => Validate();
  enabled.Unchecked += (_, _) => Validate();
  foreach (var editor in new[] { executable, directory, timeout }) editor.TextChanged += (_, _) => Validate();
  Validate();
 }
}
