using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using CmlLib.Core.Installer.Forge;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowGameComponentInstall(string gameVersion)
 {
  ShowWorkspace("资源", "原版游戏", panel =>
  {
   panel.Children.Clear();
   panel.Children.Add(B("← 返回游戏版本", () => Show("资源", "原版游戏")));
   panel.Children.Add(T("安装 Minecraft " + gameVersion, 28, true));
   var name = new TextBox { Text = "Minecraft " + gameVersion };
   panel.Children.Add(T("实例名称"));
   panel.Children.Add(name);
   var status = T("可以直接安装原版，也可以展开下方组件选择版本。");
   string loader = "Vanilla";
   string? loaderVersion = null;
   var summary = T("已选组件 · 原版");
   var selectors = new List<RadioButton>();
   var sections = new List<Expander>();
   var sectionKinds = new Dictionary<Expander, string>();
   var suggestedName = name.Text;
   void RefreshSelection()
   {
    var nextName = loader == "Vanilla" ? "Minecraft " + gameVersion : $"{gameVersion}-{loader}_{loaderVersion}";
    if (name.Text == suggestedName) name.Text = nextName;
    suggestedName = nextName;
    summary.Text = loader == "Vanilla" ? "已选组件 · 原版" : $"已选组件 · {loader} {loaderVersion}";
    foreach (var section in sections)
    {
     var kind = sectionKinds[section];
     section.Header = kind == loader ? $"{kind}    {loaderVersion}" : $"{kind}    未选择";
     section.IsExpanded = false;
    }
   }
   var vanilla = new RadioButton { Content = "原版，不添加加载器", IsChecked = true, GroupName = "install-loader", Margin = new Thickness(8) };
   selectors.Add(vanilla);
   vanilla.Checked += (_, _) => { loader = "Vanilla"; loaderVersion = null; RefreshSelection(); };
   panel.Children.Add(vanilla);
   panel.Children.Add(B("清除组件选择", () => { vanilla.IsChecked = true; RefreshSelection(); }));
   foreach (var kind in new[] { "Forge", "NeoForge", "Fabric", "OptiFine" })
   {
    var choices = S();
    var expander = new Expander { Header = kind, Content = choices, Margin = new Thickness(0, 8, 0, 8), FontSize = 17 };
    sections.Add(expander);
    sectionKinds.Add(expander, kind);
    panel.Children.Add(JavaPreviewPanel(expander, 12));
    var loaded = false;
    expander.Expanded += async (_, _) =>
    {
     if (loaded) return;
     loaded = true;
     choices.Children.Add(T("正在查询兼容版本…"));
     try
     {
      var versions = new List<(string Id, string Label)>();
      if (kind == "Fabric")
      {
       using var http = new HttpClient(new GameDownloadHandler()) { Timeout = TimeSpan.FromSeconds(25) };
       var bytes = await http.GetByteArrayAsync("https://meta.fabricmc.net/v2/versions/loader/" + Uri.EscapeDataString(gameVersion));
       using var document = JsonDocument.Parse(bytes);
       foreach (var item in document.RootElement.EnumerateArray())
       {
        var entry = item.GetProperty("loader");
        var id = entry.GetProperty("version").GetString()!;
        versions.Add((id, id + (entry.GetProperty("stable").GetBoolean() ? " · 稳定版" : " · 测试版")));
       }
      }
      else if (kind == "Forge")
      {
       var installer = new ForgeInstaller(ReliableGameLauncher.Create(Path.Combine(data, "component-catalog")));
       foreach (var version in await installer.GetForgeVersions(gameVersion))
        versions.Add((version.ForgeVersionName, version.ForgeVersionName));
      }
      else if (kind == "NeoForge")
      {
       var installer = new CmlLib.Core.Installer.NeoForge.NeoForgeInstaller(ReliableGameLauncher.Create(Path.Combine(data, "component-catalog")));
       foreach (var version in await installer.GetNeoForgeVersions(gameVersion))
        versions.Add((version.NeoForgeVersionName, version.NeoForgeVersionName));
      }
      else if (kind == "OptiFine")
       foreach (var version in await RoomOptifineInstaller.VersionsAsync(gameVersion, CancellationToken.None))
        versions.Add((version.Edition, version.Edition + (version.Preview ? " · 预览版" : "")));
      choices.Children.Clear();
      if (versions.Count == 0)
       choices.Children.Add(T("此游戏版本暂无兼容版本。"));
      foreach (var entry in versions)
      {
       var option = new RadioButton { Content = ComponentVersionContent(kind, entry.Label), Tag = entry.Id, GroupName = "install-loader", Margin = new Thickness(8), FontSize = 15 };
       selectors.Add(option);
       option.Checked += (_, _) => { loader = kind; loaderVersion = entry.Id; RefreshSelection(); };
       choices.Children.Add(option);
      }
     }
     catch (Exception ex) { choices.Children.Clear(); choices.Children.Add(T("查询失败：" + ex.Message)); loaded = false; }
    };
   }
   panel.Children.Add(summary);
   var taskPanel = S();
   taskPanel.Children.Add(T("下载任务", 28, true));
   taskPanel.Children.Add(T("暂时没有下载任务。"));
   taskPanel.Visibility = Visibility.Collapsed;
   CancellationTokenSource? active = null;
   var install = B("开始下载", () => { }, true);
   var cancel = B("取消安装", () => active?.Cancel());
   cancel.IsEnabled = false;
   var footer = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
   var viewProgress = B("查看下载进度", () => { });
   var viewSelection = B("返回组件选择", () => { });
   footer.Children.Add(install);
   footer.Children.Add(viewProgress);
   footer.Children.Add(viewSelection);
   footer.Children.Add(cancel);
   void ShowTasks(bool show)
   {
    panel.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
    taskPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
   }
   viewProgress.Click += (_, _) => ShowTasks(true);
   viewSelection.Click += (_, _) => ShowTasks(false);
   var mounted = false;
   RoutedEventHandler mount = (_, _) =>
   {
    if (mounted || panel.Parent is not ScrollViewer outer) return;
    mounted = true;
    outer.Content = null;
    outer.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
    var layout = new Grid();
    layout.RowDefinitions.Add(new RowDefinition());
    layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
    var pages = new Grid();
    pages.Children.Add(new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
    pages.Children.Add(new ScrollViewer { Content = taskPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
    // Collapse the scroll containers along with their content to preserve hit testing.
    foreach (ScrollViewer page in pages.Children)
     page.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("Visibility") { Source = page.Content });
    layout.Children.Add(pages);
    Grid.SetRow(footer, 1);
    layout.Children.Add(footer);
    outer.Content = layout;
   };
   panel.Loaded += mount;
   install.Click += async (_, _) =>
   {
    if (active is not null) return;
    var instanceName = name.Text.Trim();
    if (instanceName.Length is 0 or > 100 || instanceName.Any(char.IsControl))
    { MessageBox.Show(this, "请输入 1–100 个可见字符作为实例名称。"); return; }
    using var operation = new CancellationTokenSource();
    using var task = DownloadTasks.Start(data, "安装 " + instanceName, operation);
    active = operation;
    install.IsEnabled = false;
    cancel.IsEnabled = true;
    foreach (var selector in selectors) selector.IsEnabled = false;
    foreach (var section in sections) section.IsEnabled = false;
    name.IsEnabled = false;
    taskPanel.Children.Clear();
    taskPanel.Children.Add(T("下载与安装", 28, true));
    taskPanel.Children.Add(T(instanceName, 20, true));
    taskPanel.Children.Add(T(summary.Text, 15));
    var bar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 10, Margin = new Thickness(0, 16, 0, 8), IsIndeterminate = true };
    var percentage = T("正在准备安装信息…", 16, true);
    taskPanel.Children.Add(bar);
    taskPanel.Children.Add(percentage);
    var speedLabel=T("↓ "+DownloadRate.Current,14);
    taskPanel.Children.Add(speedLabel);
    var rateTimer=new System.Windows.Threading.DispatcherTimer { Interval=TimeSpan.FromSeconds(1) };
    rateTimer.Tick+=(_,_)=>speedLabel.Text="↓ "+DownloadRate.Current;
    rateTimer.Start();
    taskPanel.Children.Add(status);
    ShowTasks(true);
    var steps = T("① 准备游戏与加载器 → ② 下载资源与运行库 → ③ 注册游戏实例", 14);
    taskPanel.Children.Add(steps);
    RoutedEventHandler unload = (_, _) => operation.Cancel();
    // Tasks remain active when navigating to the global download center.
    try
    {
     var expected = new RoomEnvironment(gameVersion, gameVersion, loader, loaderVersion, null, 0, RoomModManifest.Digest([]));
     var feedback = new Progress<string>(message => { task.Report(message); if (!operation.IsCancellationRequested) status.Text = message; });
     var instance = await InternetRoomPreparation.PrepareAsync(data, expected, [], feedback, operation.Token)
      ?? throw new InvalidOperationException("此组合暂不支持自动安装。");
     status.Text = "正在下载游戏资源和运行库…";
     steps.Text = "✓ 游戏与加载器已准备 · 正在下载资源与运行库";
     var launcher = ReliableGameLauncher.Create(instance.GameDirectory, data);
     await ReliableGameLauncher.EnsureInstalledJavaAsync(launcher, instance.VersionId, data, feedback, operation.Token);
     var fileProgress = new Progress<(int Completed, int Total)>(item =>
     {
      if (active != operation || operation.IsCancellationRequested) return;
      bar.IsIndeterminate = item.Total <= 0;
      if (item.Total > 0)
      {
       bar.Value = Math.Clamp(100d * item.Completed / item.Total, 0, 100);
       task.Percent(bar.Value);
       percentage.Text = $"文件准备 {bar.Value:F1}% · {item.Completed}/{item.Total}";
      }
     });
     launcher.FileProgressChanged += (_, item) =>
     {
      ((IProgress<string>)feedback).Report($"正在处理 {item.Name}");
      ((IProgress<(int, int)>)fileProgress).Report((item.ProgressedTasks, item.TotalTasks));
     };
     await launcher.InstallAsync(instance.VersionId, operation.Token);
     library ??= new InstanceLibrary(Path.Combine(data, "instances.json"));
     library.Import(instance.GameDirectory);
     var imported = library.Items.First(item => item.GameDirectory == instance.GameDirectory && item.VersionId == instance.VersionId);
     library.Rename(imported.Id, instanceName);
     library.Select(imported.Id);
     task.Complete(instance.GameDirectory);
     status.Text = "安装完成，已设为首页当前游戏。";
     bar.IsIndeterminate = false;
     bar.Value = 100;
     percentage.Text = "安装完成 100%";
     steps.Text = "✓ 游戏与加载器 · ✓ 资源与运行库 · ✓ 注册实例";
     taskPanel.Children.Add(B("返回首页启动", () => Show("启动"), true));
    }
    catch (OperationCanceledException ex) { task.Fail(ex); status.Text = "已取消安装。"; percentage.Text = "已取消"; }
    catch (Exception ex) { task.Fail(ex); status.Text = "安装失败：" + ex.Message; percentage.Text = "安装失败，可重试"; }
    finally
    {
     rateTimer.Stop();speedLabel.Visibility=Visibility.Collapsed;
     footer.Unloaded -= unload;
     active = null;
     bar.IsIndeterminate = false;
     install.IsEnabled = true;
     cancel.IsEnabled = false;
     foreach (var selector in selectors) selector.IsEnabled = true;
     foreach (var section in sections) section.IsEnabled = true;
     name.IsEnabled = true;
    }
   };
  });
 }
}
