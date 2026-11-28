using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace DMLauncher;

public partial class MainWindow
{
 void PopulateLauncherPreferences(StackPanel body, GameInstance? instance)
 {
  body.Children.Clear();
  body.Children.Add(JavaText("设置 / 诊断 / 启动器偏好", 12));
  body.Children.Add(JavaText("启动器偏好", 28, true));
  body.Children.Add(JavaText("更新、公告和缓存位置的设置草稿。", 13));

  ComboBox Choice(params string[] items) => new()
  {
   ItemsSource = items,
   SelectedIndex = 0,
   Height = 34,
   Style = (Style)FindResource("PreviewCombo")
  };

  var updates = new StackPanel();
  updates.Children.Add(JavaText("更新与通知", 20, true));
  var policy = Choice("仅提示，由我确认下载", "确认后在后台下载");
  updates.Children.Add(GlobalGameField("更新策略", policy, null, 48));
  var check = B("检查更新", () => { });
  check.IsEnabled = false;
  check.ToolTip = "官方更新源尚未配置";
  updates.Children.Add(GlobalGameField("官方更新源", JavaText("尚未配置", 14), check, 48));
  var announcements = Choice("仅显示重要公告", "显示全部公告", "关闭公告提示");
  updates.Children.Add(GlobalGameField("启动器公告", announcements, null, 48));
  body.Children.Add(JavaPreviewPanel(updates, 12));

  var cache = new StackPanel();
  cache.Children.Add(JavaText("缓存", 20, true));
  var directory = new TextBox { IsReadOnly = true, Text = "尚未配置", Height = 34 };
  var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0) };
  var browse = B("更改…", () =>
  {
   var picker = new OpenFolderDialog { Title = "选择缓存目录草稿" };
   if (picker.ShowDialog(this) != true) return;
   directory.Text = picker.FolderName;
   directory.ToolTip = picker.FolderName;
  });
  actions.Children.Add(browse);
  var open = B("打开缓存目录", () => { });
  open.IsEnabled = false;
  open.ToolTip = "缓存目录尚未配置";
  actions.Children.Add(open);
  cache.Children.Add(GlobalGameField("缓存目录", directory, actions, 50));
  cache.Children.Add(JavaText("选中的目录仅供预览。应用新位置前需暂停写入并确认迁移范围。", 12));
  var cleanup = B("查看缓存清理范围 →", () => ShowWorkspace("设置", "存储", storage => PopulateCacheCleanup(storage, data)));
  cleanup.HorizontalAlignment = HorizontalAlignment.Left;
  cache.Children.Add(cleanup);
  body.Children.Add(JavaPreviewPanel(cache, 12));

  body.Children.Add(JavaPreviewPanel(JavaText("更新包需校验通过后才能安装。需要退出时，先提示并保存任务。", 13), 10, true));
  var footer = new StackPanel
  {
   Orientation = Orientation.Horizontal,
   HorizontalAlignment = HorizontalAlignment.Right,
   Margin = new Thickness(0, 12, 0, 0)
  };
  footer.Children.Add(B("返回维护页", () => PopulateMaintenanceUpdates(body, instance)));
  footer.Children.Add(B("取消", () =>
  {
   policy.SelectedIndex = announcements.SelectedIndex = 0;
   directory.Text = "尚未配置";
   directory.ToolTip = null;
  }));
  var save = B("保存偏好", () => { }, true);
  save.IsEnabled = false;
  save.ToolTip = "偏好保存与应用尚未接入";
  footer.Children.Add(save);
  body.Children.Add(footer);
 }
}
