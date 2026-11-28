using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 (string InstanceId,LocalWorldFolder World)? dataPackContext;
 void ShowWorldDataPacks(GameInstance instance,LocalWorldFolder world){dataPackContext=(instance.Id,world);ShowInstancePage("数据包");}
 void PopulateWorldDataPacks(StackPanel body,GameInstance instance,LocalWorldFolder world)
 {
  body.Children.Add(T(world.Name + " · 数据包", 24, true));
  var status = T("启停数据包前会自动备份世界，请先退出游戏。", 13); body.Children.Add(status);
  var toolbar = new WrapPanel(); body.Children.Add(toolbar);
  toolbar.Children.Add(B("获取数据包", () => Show("资源", "数据包"), true));
  var import = B("导入数据包 ZIP", () => { }); toolbar.Children.Add(import);
  toolbar.Children.Add(B("返回世界管理", () => ShowInstancePage("世界")));
  string[] enabled = []; var readable = true;
  try { enabled = WorldDataPacks.Enabled(world.Directory); }
  catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = "无法读取数据包启用配置：" + ex.Message; readable = false; }
  foreach (var pack in LocalDataPackCatalog.Read(world.Directory))
  {
   var row = new DockPanel(); var toggle = new CheckBox { Content = "启用", IsChecked = enabled.Contains("file/" + pack.Name), IsEnabled = readable, VerticalAlignment = VerticalAlignment.Center };
   DockPanel.SetDock(toggle, Dock.Right); row.Children.Add(toggle); row.Children.Add(T(pack.Name, 14)); body.Children.Add(JavaPreviewPanel(row, 8));
   toggle.Click += async (_, _) =>
   {
    var requested = toggle.IsChecked == true;
    toggle.IsEnabled = false;
    try { await Task.Run(() => WorldDataPacks.SetEnabledAsync(data, world.Directory, pack.Name, requested, CancellationToken.None)); status.Text = "已备份世界并保存数据包状态。"; }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { toggle.IsChecked = enabled.Contains("file/" + pack.Name); status.Text = "未能应用：" + ex.Message; }
    finally { toggle.IsEnabled = true; }
   };
  }
  body.Children.Add(T("禁用数据包不会撤销已经生成的地形或其他世界变化。", 12));
  import.Click += async (_, _) =>
  {
   var dialog = new Microsoft.Win32.OpenFileDialog { Filter = "数据包|*.zip", Multiselect = true };
   if (dialog.ShowDialog(this) != true) return;
   import.IsEnabled = false;
   try
   {
    foreach (var source in dialog.FileNames)
    {
     await LocalResourceOperations.ImportAsync("数据包", instance, source, CancellationToken.None, world.Directory);
     await WorldDataPacks.SetEnabledAsync(data, world.Directory, Path.GetFileName(source), true, CancellationToken.None);
    }
    ShowWorldDataPacks(instance, world); Status.Text = "数据包已导入并启用。";
   }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = "导入未完成：" + ex.Message; }
   finally { import.IsEnabled = true; }
  };
 }
}
