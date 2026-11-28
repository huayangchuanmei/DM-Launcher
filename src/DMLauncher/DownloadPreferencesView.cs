using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 void PopulateDownloadPreferences(StackPanel body, Action cancel)
 {
  body.Children.Clear();
  body.Children.Add(JavaText("设置 / 网络 / 下载", 12));
  body.Children.Add(JavaText("下载设置", 28, true));
  body.Children.Add(JavaText("当前设置为草稿，下载服务尚未接入。", 13));
  var tabs = new StackPanel { Orientation = Orientation.Horizontal };
  tabs.Children.Add(B("联机网络", () => Show("设置", "网络")));
  tabs.Children.Add(B("下载", () => { }, true));
  body.Children.Add(tabs);

  ComboBox Choice(params string[] values) => new()
  {
   ItemsSource = values,
   SelectedIndex = 0,
   Height = 34,
   Style = (Style)FindResource("PreviewCombo")
  };
  var fields = new StackPanel();
  var files = Choice("官方优先，失败时使用已配置镜像", "仅使用官方来源");
  var versions = Choice("官方优先，失败时使用已配置镜像", "仅使用官方来源");
  fields.Children.Add(GlobalGameField("文件下载源", files, null, 41));
  fields.Children.Add(GlobalGameField("版本列表源", versions, null, 41));
  var manage = B("管理来源…", () => { });
  manage.IsEnabled = false;
  manage.Margin = new Thickness(12, 0, 0, 0);
  fields.Children.Add(GlobalGameField("可用镜像", JavaText("尚未配置", 14), manage, 44));

  Slider AddCount(string label, int maximum, int defaultValue)
  {
   var row = new Grid();
   row.ColumnDefinitions.Add(new ColumnDefinition());
   row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(64) });
   var slider = new Slider
   {
    Minimum = 1, Maximum = maximum, Value = defaultValue,
    IsSnapToTickEnabled = true, TickFrequency = 1,
    VerticalAlignment = VerticalAlignment.Center,
    Margin = new Thickness(0, 0, 20, 0)
   };
   AutomationProperties.SetName(slider, label);
   row.Children.Add(slider);
   var number = JavaText(defaultValue.ToString(CultureInfo.InvariantCulture), 15, true);
   number.VerticalAlignment = VerticalAlignment.Center;
   Grid.SetColumn(number, 1);
   row.Children.Add(number);
   slider.ValueChanged += (_, e) => number.Text = e.NewValue.ToString("0", CultureInfo.InvariantCulture);
   fields.Children.Add(GlobalGameField(label, row, null, 41));
   return slider;
  }
  var tasks = AddCount("并发下载任务", 10, 4);
  var connections = AddCount("每任务连接数", 8, 2);

  var limitRow = new StackPanel { Orientation = Orientation.Horizontal };
  var limit = Choice("不限速", "自定义");
  AutomationProperties.SetAutomationId(limit, "DownloadLimitMode");
  limit.Width = 220;
  limitRow.Children.Add(limit);
  var speed = new TextBox { Text = "10", Width = 85, Height = 34, IsEnabled = false, Margin = new Thickness(12, 0, 8, 0) };
  AutomationProperties.SetAutomationId(speed, "DownloadSpeedPreview");
  limitRow.Children.Add(speed);
  var unit = JavaText("MB/s", 13);
  unit.VerticalAlignment = VerticalAlignment.Center;
  limitRow.Children.Add(unit);
  fields.Children.Add(GlobalGameField("下载速度限制", limitRow, null, 41));
  var speedNote = JavaText("限速按所有下载任务合计。", 12);
  fields.Children.Add(speedNote);
  body.Children.Add(JavaPreviewPanel(fields, 8));
  void RefreshLimit()
  {
   speed.IsEnabled = limit.SelectedIndex == 1;
   var valid = decimal.TryParse(speed.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var rate) && rate > 0;
   speedNote.Text = speed.IsEnabled && !valid ? "请输入大于 0 的限速值。" : "限速按所有下载任务合计。";
   speedNote.Foreground = speed.IsEnabled && !valid ? Brushes.DarkOrange : SystemColors.ControlTextBrush;
  }
  limit.SelectionChanged += (_, _) => RefreshLimit();
  speed.TextChanged += (_, _) => RefreshLimit();

  body.Children.Add(JavaPreviewPanel(JavaText("安全校验 · 证书验证为必需项，文件摘要校验待接入。", 13, true), 8, true));
  body.Children.Add(JavaPreviewPanel(JavaText("镜像需配置后才可使用。更换来源仍需验证来源与文件。", 12), 8));
  var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
  footer.Children.Add(B("恢复默认", () =>
  {
   files.SelectedIndex = versions.SelectedIndex = limit.SelectedIndex = 0;
   tasks.Value = 4;
   connections.Value = 2;
   speed.Text = "10";
   RefreshLimit();
  }));
  footer.Children.Add(B("取消", cancel));
  var save = B("保存设置", () => { }, true);
  save.IsEnabled = false;
  save.ToolTip = "下载设置保存与应用尚未接入";
  footer.Children.Add(save);
  body.Children.Add(footer);
 }
}
