using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DMLauncher;
public partial class MainWindow
{
 void PopulateDownloadCenter(StackPanel body, string filter)
 {
  body.Children.Clear(); body.Children.Add(T("下载中心", 28, true));
  body.Children.Add(T("切换页面不会取消下载；退出启动器后，可重新发起任务并复用已校验文件。", 13));
  var summary = T("", 14); body.Children.Add(summary); var rows = S(); body.Children.Add(B("清除全部已结束记录", () => { DownloadTasks.ClearEnded(data); Render(); })); body.Children.Add(rows);
  void Render()
  {
   var all = DownloadTasks.Snapshot(data);
   summary.Text = $"↓ {DownloadRate.Current}   ·   进行中 {all.Count(item => item.State == "Running")} · 已完成 {all.Count(item => item.State == "Completed")} · 失败或中断 {all.Count(item => item.State is "Failed" or "Interrupted")}";
   var tasks = all.Where(item => filter switch { "进行中" => item.State == "Running", "等待" => false, "已完成" => item.State == "Completed", "失败" => item.State is "Failed" or "Interrupted", _ => true }).ToArray();
   rows.Children.Clear();
   foreach (var task in tasks)
   {
    var card = S(); card.Children.Add(T(task.Title, 18, true));
    var state = task.State switch { "Running" => "进行中", "Completed" => "已完成", "Canceled" => "已取消", "Interrupted" => "已中断", _ => "失败" };
    card.Children.Add(T(state + " · " + task.Started.ToLocalTime().ToString("MM-dd HH:mm:ss"), 12)); card.Children.Add(T(task.Message, 13));
    card.Children.Add(new ProgressBar { Height = 8, Minimum = 0, Maximum = 100, IsIndeterminate = task.State == "Running" && task.Progress is null, Value = task.Progress ?? 0, Margin = new Thickness(0, 8, 0, 8) });
    if (task.State == "Running") card.Children.Add(B("取消此任务", () => { DownloadTasks.Cancel(data, task.Id); Render(); }));
    else card.Children.Add(B("移除记录", () => { DownloadTasks.ClearEnded(data, task.Id); Render(); }));
    if (task.Directory is { } folder && Directory.Exists(folder)) card.Children.Add(B("打开目录", () => OpenInstanceFolder(new("task", "task", folder, "", "", ""))));
    rows.Children.Add(JavaPreviewPanel(card, 12));
   }
   if (tasks.Length == 0) {
    var blank=S();blank.HorizontalAlignment=HorizontalAlignment.Center;
    var icon=Glyph(SectionIcon(filter),30);icon.HorizontalAlignment=HorizontalAlignment.Center;icon.Foreground=blue;icon.Margin=new Thickness(0,10,0,12);
    blank.Children.Add(icon);blank.Children.Add(T("此分类暂无任务。",16,true));
    rows.Children.Add(JavaPreviewPanel(blank,28));
   }
  }
  var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; timer.Tick += (_, _) => Render();
  rows.Loaded += (_, _) => timer.Start(); rows.Unloaded += (_, _) => timer.Stop(); Render();
 }
}
