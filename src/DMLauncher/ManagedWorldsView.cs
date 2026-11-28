using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace DMLauncher;

public partial class MainWindow
{
 void PopulateManagedWorlds(StackPanel body, GameInstance instance)
 {
  var root = InstancePaths.Game(instance);
  var status = T("备份和恢复前请退出此世界；恢复会先备份当前世界。", 13); body.Children.Add(status);
  var import = B("导入世界 ZIP", () => { }, true); body.Children.Add(import);
  IReadOnlyList<LocalWorldFolder> worlds;
  try { worlds = LocalWorldCatalog.Read(root); }
  catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = ex.Message; return; }
  var picker = new ComboBox { ItemsSource = worlds, DisplayMemberPath = nameof(LocalWorldFolder.Name), MinWidth = 240, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 12, 0, 12) };
  body.Children.Add(picker); var details = S(); body.Children.Add(details);
  async Task Run(Func<Task> action)
  {
   picker.IsEnabled = import.IsEnabled = false; details.IsEnabled = false; status.Text = "正在处理存档，请稍候…";
   try { await Task.Run(action); ShowInstancePage("世界"); Status.Text = "存档操作完成，原始文件及备份已保留。"; }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = "存档操作失败：" + ex.Message; }
   finally { picker.IsEnabled = import.IsEnabled = details.IsEnabled = true; }
  }
  picker.SelectionChanged += (_, _) =>
  {
   details.Children.Clear(); if (picker.SelectedItem is not LocalWorldFolder world) return;
   details.Children.Add(T(world.Name, 22, true)); details.Children.Add(T(world.Directory, 12));
   var actions = new WrapPanel(); details.Children.Add(actions);
   var backup = B("创建备份", () => { }, true); actions.Children.Add(backup);
   backup.Click += async (_, _) => await Run(async () => { await WorldStorage.BackupAsync(data, world.Directory, CancellationToken.None); });
   actions.Children.Add(B("数据包管理", () => ShowWorldDataPacks(instance, world)));
   actions.Children.Add(B("打开世界目录", () => OpenInstanceFolder(instance with { GameDirectory = world.Directory })));
   details.Children.Add(T("备份记录", 18, true));
   var folder = WorldStorage.BackupFolder(data, world.Directory);
   var backups = Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.zip").OrderByDescending(File.GetLastWriteTimeUtc).ToArray() : [];
   if (backups.Length == 0) details.Children.Add(T("还没有备份。", 13));
   foreach (var file in backups.Take(30))
   {
    var row = new WrapPanel(); row.Children.Add(T(Path.GetFileName(file), 13)); var restore = B("备份当前并恢复", () => { });
    restore.Click += async (_, _) => await Run(() => WorldStorage.RestoreAsync(data, world.Directory, file, CancellationToken.None));
    row.Children.Add(restore); details.Children.Add(JavaPreviewPanel(row, 6));
   }
  };
  if (picker.Items.Count > 0) picker.SelectedIndex = 0; else details.Children.Add(T("此实例还没有世界，可导入世界 ZIP 或进入游戏创建。", 15));
  import.Click += async (_, _) =>
  {
   var dialog = new OpenFileDialog { Filter = "世界归档|*.zip", Title = "选择世界 ZIP" };
   if (dialog.ShowDialog(this) == true) await Run(async () => { await WorldStorage.ImportAsync(instance, dialog.FileName, CancellationToken.None); });
  };
 }
}
