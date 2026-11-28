using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace DMLauncher;
public partial class MainWindow
{
 StackPanel PackImportWorkspace(){StyleHeader("游戏管理");var current=(Button)Nav.Children[0];current.Foreground=blue;current.BorderBrush=blue;var (rail,body)=Workspace();rail.Children.Add(B("我的实例",GameManager));rail.Children.Add(B("安装游戏",ShowInstallWizard));rail.Children.Add(B("导入实例",ShowImport,true));return body;}
 void ShowPackImport()
 {
  var body = PackImportWorkspace(); body.Children.Add(T("导入整合包", 28, true));
  body.Children.Add(T("选择 Modrinth MRPACK 或 CurseForge ZIP 文件，自动准备对应游戏、加载器、模组和配置，并创建独立新实例。", 14));
  body.Children.Add(B("选择整合包文件", SelectPackFile, true));
  body.Children.Add(B("搜索在线整合包", () => Show("资源", "整合包")));
  body.Children.Add(T("CurseForge ZIP 使用本机已配置的 API 密钥取得文件记录，并校验下载。", 12));
 }
 void SelectPackFile()
 {
  var picker = new OpenFileDialog { Title = "选择整合包", Filter = "整合包|*.mrpack;*.zip", CheckFileExists = true };
  if (picker.ShowDialog(this) == true) ShowPackInspection(PackInspection.Read(picker.FileName));
 }
 void ShowPackInspection(PackInspectionResult result) => ShowPackImportReview(result);
 void ShowPackImportReview(PackInspectionResult result)
 {
  var body = PackImportWorkspace(); body.Children.Add(T("安装本地整合包", 28, true));
  body.Children.Add(T(result.Source, 13));
  ModpackManifest manifest;
  try { var curse=CurseForgePack.Read(result.Source);manifest=curse is null?ModpackManifest.Read(result.Source):new ModpackManifest(curse.Name,curse.Game,curse.Loader,curse.LoaderVersion,[]); }
  catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
  { body.Children.Add(T("无法安装此归档：" + ex.Message, 14)); body.Children.Add(B("重新选择", SelectPackFile)); return; }
  body.Children.Add(T(manifest.Name, 22, true));
  body.Children.Add(T($"Minecraft {manifest.Minecraft} · {manifest.Loader} {manifest.LoaderVersion} · {manifest.Files.Count} 个下载文件", 14));
  body.Children.Add(T("创建独立新实例，已有游戏目录和原始归档会保留。", 13));
  var status = T("准备就绪。", 14); body.Children.Add(status);
  var install = B("开始安装整合包", () => { }, true); body.Children.Add(install);
  CancellationTokenSource? active = null;
  body.Children.Add(B("取消", () => active?.Cancel())); body.Children.Add(B("查看下载进度", () => Show("下载")));
  install.Click += async (_, _) =>
  {
   if (active is not null) return;
   using var operation = new CancellationTokenSource(); active = operation;
   using var task = DownloadTasks.Start(data, "安装整合包 " + manifest.Name, operation); install.IsEnabled = false;
   var progress = new Progress<string>(message => { task.Report(message); status.Text = message; });
   try
   {
    var instance = await ModpackInstaller.InstallAsync(data, result.Source, progress, operation.Token);
    library ??= new InstanceLibrary(Path.Combine(data, "instances.json")); library.Import(instance.GameDirectory);
    var imported = library.Items.First(item => item.GameDirectory == instance.GameDirectory && item.VersionId == instance.VersionId);
    library.Rename(imported.Id, instance.Name); library.Select(imported.Id); task.Complete(instance.GameDirectory);
    status.Text = "安装完成，已设为当前游戏。";
   }
   catch (Exception ex) when (ex is IOException or System.Net.Http.HttpRequestException or OperationCanceledException or UnauthorizedAccessException or System.Text.Json.JsonException)
   { task.Fail(ex); status.Text = "安装未完成：" + ex.Message; }
   finally { active = null; install.IsEnabled = true; }
  };
 }
 void ShowPackInspectionDetails(PackInspectionResult result) => ShowPackImportReview(result);
 void ShowImportTarget(PackInspectionResult result, string target) => ShowPackImportReview(result);
}
