using System.ComponentModel;
using System.Net;
using System.Net.Sockets;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowRoomJoinPreparation(RoomEnvironment? actual,
  Func<IReadOnlyList<string>, CancellationToken, Task<RoomModPreparationResult>>? prepareLocalMods = null,
  RoomJavaVersion? checkedJava = null)
 {
  if (locatedLanRoom is not { Offer: { } room, Endpoint: { } endpoint }) return;
  ShowWorkspace("联机", "环境准备", panel =>
  {
   RenderRoomJoinHeader(panel, room, "环境准备", "联机环境准备", 0);
   var requirements = S();
   requirements.Children.Add(T("房间要求与本机对照", 17, true));
   var host = room.Environment;
   LanRoomInfoRow(requirements, "游戏版本", host is null ? "房主未分享" : $"{host.GameVersion} · 本机 {actual?.GameVersion ?? "待检查"}");
   LanRoomInfoRow(requirements, "加载器", host is null ? "房主未分享" : $"{RoomLoaderLabel(host)} · 本机 {(actual is null ? "待检查" : RoomLoaderLabel(actual))}");
   var javaRequirement = host?.JavaMajor;
   var java = LanRoomInfoRow(requirements, "Java 运行环境", DescribeRoomJava(javaRequirement, checkedJava));
   AutomationProperties.SetAutomationId(java, "RoomJavaRuntimeStatus");
   LanRoomInfoRow(requirements, "Mod 内容", host is null ? "房主未分享"
    : actual is null ? $"房主 {host.ModCount} 个 · 本机待检查"
    : actual.ModCount == host.ModCount && string.Equals(actual.ModDigest, host.ModDigest, StringComparison.OrdinalIgnoreCase)
      ? $"{actual.ModCount} 个 · 内容一致" : $"有差异 · 房主 {host.ModCount} 个，本机 {actual.ModCount} 个");
   panel.Children.Add(requirements);
   var progress = S();
   progress.Margin = new Thickness(0, 10, 0, 0);
   var clientStatus = LanRoomInfoRow(progress, "原版客户端", host is null ? "房主未分享游戏版本" : "可下载并校验官方客户端");
   LanRoomInfoRow(progress, "模组补齐", "缺项可从 Modrinth 查找，或选择本机文件");
   panel.Children.Add(progress);
   panel.Children.Add(RoomJoinNotice("可以先检测网络端口。进入游戏前，请确认所用实例满足房间要求。"));
   var actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
   actions.Children.Add(B("返回环境检查", () => Show("联机", "环境准备")));
   actions.Children.Add(B("查看下载队列", () => Show("下载")));
   if (host is not null && RoomGameClient.CanPrepare(host.GameVersion))
   {
    var fabricVersion = host.Loader == "Fabric" && RoomGameClient.CanPrepare(host.LoaderVersion) ? host.LoaderVersion : null;
    AddGameClientPreparation(actions, clientStatus, host.GameVersion, fabricVersion: fabricVersion);
    var preflight = LanRoomInfoRow(progress, "启动文件检查", "检查本机缓存中的客户端、Windows 运行库和游戏资源");
    AutomationProperties.SetAutomationId(preflight, "RoomLaunchPreflightStatus");
    var fabricStatus = fabricVersion is null ? null : LanRoomInfoRow(progress, "Fabric 检查", $"待检查 Fabric {fabricVersion} 和依赖");
    if (fabricStatus is not null) AutomationProperties.SetAutomationId(fabricStatus, "RoomFabricPreflightStatus");
    var check = B("检查启动文件", () => { });
    check.Click += async (_, _) =>
    {
     using var operation = new CancellationTokenSource();
     RoutedEventHandler cancel = (_, _) => operation.Cancel();
     preflight.Unloaded += cancel;
     check.IsEnabled = false;
     preflight.ToolTip = preflight.Text = "正在校验本机启动文件…";
     if (fabricStatus is not null) fabricStatus.ToolTip = fabricStatus.Text = "正在校验本机 Fabric 文件…";
     try
     {
      try
      {
       var result = await Task.Run(() => RoomGameClient.CheckCachedLaunchFilesAsync(data, host.GameVersion, operation.Token), operation.Token);
       if (operation.IsCancellationRequested) return;
       var versionStatus = result?.JavaMajor is int major ? $" · 此游戏版本要求 Java {major}" : "";
       var assetStatus = result?.Assets switch
       {
        { Total: int total } assets => $" · 游戏资源 {assets.Valid}/{total}",
        { } => " · 资源索引待补齐",
        _ => ""
       };
       preflight.Text = result is null ? "未找到可验证的版本描述，请先准备游戏客户端。"
        : $"原版客户端{(result.ClientValid ? "已校验" : "缺失或损坏")} · 运行库 {result.ValidLibraries}/{result.TotalLibraries}{assetStatus}{versionStatus}";
       preflight.ToolTip = preflight.Text;
      }
      catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
      {
       preflight.ToolTip = preflight.Text = "无法读取缓存，请重试或重新准备游戏文件。";
      }
      if (fabricStatus is not null && fabricVersion is not null)
      {
       var fabric = await Task.Run(() => RoomGameClient.CheckCachedFabricAsync(data, host.GameVersion, fabricVersion, operation.Token), operation.Token);
       if (operation.IsCancellationRequested) return;
       fabricStatus.ToolTip = fabricStatus.Text = fabric switch
       {
        null => $"未找到可验证的 Fabric {fabricVersion} 配置，请先准备 Fabric。",
        { MissingChecksums: > 0 } => $"Fabric {fabricVersion} · 依赖 {fabric.Valid}/{fabric.Total} · 缺少校验值，请重新准备 Fabric。",
        _ => $"Fabric {fabricVersion} · 依赖 {fabric.Valid}/{fabric.Total} 已校验"
       };
      }
     }
     catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
     catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
     {
      if (fabricStatus is not null) fabricStatus.ToolTip = fabricStatus.Text = "无法读取 Fabric 缓存，请重新准备 Fabric。";
     }
     finally
     {
      preflight.Unloaded -= cancel;
      check.IsEnabled = true;
     }
    };
    actions.Children.Add(check);
   }
   var javaCheck = B("选择并检测 Java", () => { });
   javaCheck.ToolTip = "选择已安装的 Java，或下载房间需要的版本";
   CancellationTokenSource? javaOperation = null;
   var cancelJava = B("取消 Java 下载", () => javaOperation?.Cancel());
   cancelJava.Visibility = Visibility.Collapsed;
   Action? download = javaRequirement is int required && RoomJavaDownload.CanInstall(required)
    ? () => CheckJava((progress, token) => RoomJavaDownload.InstallAsync(data, required, progress, token), downloading: true)
    : null;
   javaCheck.Click += (_, _) => OpenRoomJavaMenu(javaCheck, javaRequirement, executable =>
    CheckJava(async (_, token) => new InstalledRoomJava(executable, await RoomJavaProbe.ReadAsync(executable, token)),
     downloading: false), download);
   async void CheckJava(Func<IProgress<string>, CancellationToken, Task<InstalledRoomJava>> run, bool downloading)
   {
    if (javaOperation is not null) return;
    using var operation = new CancellationTokenSource();
    javaOperation = operation;
    RoutedEventHandler cancel = (_, _) => operation.Cancel();
    java.Unloaded += cancel;
    javaCheck.IsEnabled = false;
    cancelJava.Visibility = downloading ? Visibility.Visible : Visibility.Collapsed;
    checkedJava = null;
    java.ToolTip = java.Text = "正在检测本机 Java…";
    var progress = new Progress<string>(message =>
    {
     if (javaOperation == operation && !operation.IsCancellationRequested) java.ToolTip = java.Text = message;
    });
    try
    {
     var detected = await run(progress, operation.Token);
     if (operation.IsCancellationRequested) return;
     checkedJava = detected.Version;
     java.Text = DescribeRoomJava(javaRequirement, detected.Version);
     java.ToolTip = java.Text + Environment.NewLine + detected.Executable;
    }
    catch (OperationCanceledException) when (operation.IsCancellationRequested) { java.ToolTip = java.Text = "已取消 Java 操作。"; }
    catch (TimeoutException) { java.ToolTip = java.Text = "Java 操作超时，请重试。"; }
    catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException
     or Win32Exception or InvalidOperationException or HttpRequestException or JsonException)
    {
     java.Text = downloading ? "无法下载或校验 Java，可重试或改选本机安装。"
      : "无法读取所选 Java 的版本。请确认选择的是已安装的 java.exe。";
     java.ToolTip = java.Text;
    }
    finally
    {
     java.Unloaded -= cancel;
     javaOperation = null;
     javaCheck.IsEnabled = true;
     cancelJava.Visibility = Visibility.Collapsed;
    }
   }
   actions.Children.Add(javaCheck);
   actions.Children.Add(cancelJava);
   var next = B("前往网络检测", () => ShowRoomJoinNetwork(room, endpoint,
    () => ShowRoomJoinPreparation(actual, prepareLocalMods, checkedJava)), prepareLocalMods is null);
   if (prepareLocalMods is not null) AddLocalModPreparation(panel, actions, next, prepareLocalMods);
   actions.Children.Add(next);
   panel.Children.Add(actions);
  });
 }

 enum GamePreparation { Client, Assets, Libraries, Fabric }

 void AddGameClientPreparation(WrapPanel actions, TextBlock status, string version, Action<bool>? onBusy = null, string? fabricVersion = null)
 {
  AutomationProperties.SetAutomationId(status, "RoomGameClientStatus");
  CancellationTokenSource? active = null;
  var download = B("准备游戏客户端", () => { });
  var assets = B("补齐游戏资源", () => { });
  assets.ToolTip = "下载并校验官方语言、音效等资源，可能需要数百 MB";
  var libraries = B("补齐运行库", () => { });
  libraries.ToolTip = "下载并校验 Windows 版 Minecraft 官方运行库";
  var fabric = fabricVersion is null ? null : B("准备 Fabric " + fabricVersion, () => { });
  var cancel = B("取消游戏下载", () => active?.Cancel());
  cancel.Visibility = Visibility.Collapsed;
  download.Click += (_, _) => Prepare(GamePreparation.Client);
  assets.Click += (_, _) => Prepare(GamePreparation.Assets);
  libraries.Click += (_, _) => Prepare(GamePreparation.Libraries);
  if (fabric is not null) fabric.Click += (_, _) => Prepare(GamePreparation.Fabric);
  async void Prepare(GamePreparation task)
  {
   if (active is not null) return;
   using var operation = new CancellationTokenSource();
   active = operation;
   RoutedEventHandler unload = (_, _) => operation.Cancel();
   status.Unloaded += unload;
   download.IsEnabled = assets.IsEnabled = libraries.IsEnabled = false;
   if (fabric is not null) fabric.IsEnabled = false;
   onBusy?.Invoke(true);
   cancel.Visibility = Visibility.Visible;
   var progress = new Progress<string>(message =>
   {
    if (active == operation && !operation.IsCancellationRequested) status.ToolTip = status.Text = message;
   });
   try
   {
    if (task == GamePreparation.Fabric && fabricVersion is not null)
    {
     var result = await RoomGameClient.PrepareFabricAsync(data, version, fabricVersion, progress, operation.Token);
     if (operation.IsCancellationRequested) return;
     status.Text = $"Fabric {fabricVersion} 与 {result.LibraryCount} 个依赖已校验。";
     status.ToolTip = result.Profile;
    }
    else if (task == GamePreparation.Libraries)
    {
     var count = await RoomGameClient.PrepareLibrariesAsync(data, version, progress, operation.Token);
     if (operation.IsCancellationRequested) return;
     status.ToolTip = status.Text = $"Minecraft {version} 客户端与 {count} 个 Windows 运行库已校验。";
    }
    else if (task == GamePreparation.Assets)
    {
     var count = await RoomGameClient.PrepareAssetsAsync(data, version, progress, operation.Token);
     if (operation.IsCancellationRequested) return;
     status.ToolTip = status.Text = $"Minecraft {version} 客户端与 {count} 个资源已校验。";
    }
    else
    {
     var result = await RoomGameClient.PrepareAsync(data, version, progress, operation.Token);
     if (operation.IsCancellationRequested) return;
     status.Text = $"Minecraft {version} 客户端与版本描述已校验，依赖文件待准备。";
     status.ToolTip = result.Client;
    }
   }
   catch (OperationCanceledException) when (operation.IsCancellationRequested)
   { status.ToolTip = status.Text = "已取消游戏下载。"; }
   catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or HttpRequestException or TimeoutException or JsonException)
   {
    status.ToolTip = status.Text = task switch
    {
     GamePreparation.Libraries => "无法下载或校验运行库。重试时可复用已校验文件。",
     GamePreparation.Assets => "无法下载或校验游戏资源。重试时可复用已校验文件。",
     GamePreparation.Fabric => "无法下载或校验该版本的 Fabric，可重试。",
     _ => "无法下载或校验该版本的客户端，请重试。"
    };
   }
   finally
   {
    status.Unloaded -= unload;
    active = null;
    download.IsEnabled = assets.IsEnabled = libraries.IsEnabled = true;
    if (fabric is not null) fabric.IsEnabled = true;
    onBusy?.Invoke(false);
    cancel.Visibility = Visibility.Collapsed;
   }
  }
  actions.Children.Add(download);
  actions.Children.Add(assets);
  actions.Children.Add(libraries);
  if (fabric is not null) actions.Children.Add(fabric);
  actions.Children.Add(cancel);
 }

 async void OpenRoomJavaMenu(Button opener, int? required, Action<string> check, Action? download)
 {
  using var operation = new CancellationTokenSource();
  var menu = new ContextMenu
  {
   PlacementTarget = opener,
   Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
   MaxHeight = 380
  };
  RoutedEventHandler close = (_, _) => operation.Cancel();
  menu.Closed += close;
  var scanning = new MenuItem { Header = "正在查找已安装的 Java…", IsEnabled = false };
  menu.Items.Add(scanning);
  menu.Items.Add(new Separator());
  var browse = new MenuItem { Header = "浏览其他位置并检测…" };
  browse.Click += (_, _) =>
  {
   var picker = new OpenFileDialog { Title = "选择已安装 Java 的 java.exe", Filter = "Java 可执行文件|java.exe", CheckFileExists = true };
   if (picker.ShowDialog(this) == true) check(picker.FileName);
  };
  menu.Items.Add(browse);
  if (download is not null)
  {
   var install = new MenuItem { Header = $"下载 Java {required} · Eclipse Temurin", ToolTip = "安装到启动器目录并验证实际版本" };
   install.Click += (_, _) => download();
   menu.Items.Add(install);
  }
  opener.ContextMenu = menu;
  menu.IsOpen = true;
  try
  {
   var installations = await Task.Run(() => RoomJavaDiscovery.FindInstalled(required, operation.Token, RoomJavaDownload.CacheRoot(data)), operation.Token);
   if (operation.IsCancellationRequested || !menu.IsOpen) return;
   if (installations.Count == 0)
   {
    scanning.Header = "常用位置未找到 Java";
    return;
   }
   menu.Items.Remove(scanning);
   for (var i = 0; i < installations.Count; i++)
   {
    var installation = installations[i];
    var folder = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(installation.Executable)));
    var declared = installation.DeclaredVersion is { } version ? $"声明 {version.Version}" : "版本待检测";
    var match = required is int major && installation.DeclaredVersion?.Major == major ? " · 主版本匹配" : "";
    var item = new MenuItem { Header = $"检测 {folder} · {declared}{match}", ToolTip = installation.Executable };
    item.Click += (_, _) => check(installation.Executable);
    menu.Items.Insert(i, item);
   }
  }
  catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
  finally { menu.Closed -= close; }
 }

 static string DescribeRoomJava(int? required, RoomJavaVersion? detected)
 {
  var requirement = required is int major ? $"房主声明 Java {major}" : "房主未声明 Java 版本";
  if (detected is null) return requirement + " · 本机运行环境待验证";
  var match = required is null ? "待确认要求" : detected.Major == required ? "主版本一致" : "主版本有差异";
  return $"{requirement} · 本机 {detected.Version} · {match}";
 }

 void AddLocalModPreparation(StackPanel panel, WrapPanel actions, Button next,
  Func<IReadOnlyList<string>, CancellationToken, Task<RoomModPreparationResult>> prepareLocalMods)
 {
  var status = T("可整理已在本机的模组到独立目录。该目录仍需配合游戏实例使用。", 13);
  AutomationProperties.SetAutomationId(status, "RoomLocalModPreparationStatus");
  panel.Children.Add(status);
  var start = B("准备独立模组目录", () => { }, true);
  var copy = B("复制独立目录路径", () => { });
  copy.Visibility = Visibility.Collapsed;
  var cancel = B("取消准备", () => { });
  cancel.Visibility = Visibility.Collapsed;
  var supply = B("选择缺失模组文件…", () => { });
  supply.Visibility = Visibility.Collapsed;
  var download = B("从 Modrinth 补齐", () => { });
  download.Visibility = Visibility.Collapsed;
  IReadOnlyList<RoomModFile> missing = [];
  var additionalFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  CancellationTokenSource? running = null;
  string? preparedPath = null;
  cancel.Click += (_, _) => running?.Cancel();
  copy.Click += (_, _) => { if (preparedPath is not null) CopyLanRoomValue(preparedPath); };
  start.Click += (_, _) => Prepare();
  download.Click += (_, _) => Prepare(downloadMissing: true);
  supply.Click += (_, _) =>
  {
   if (running is not null) return;
   var picker = new OpenFileDialog { Title = "选择要核对的模组文件", Filter = "Minecraft 模组|*.jar",
    CheckFileExists = true, Multiselect = true };
   if (picker.ShowDialog(this) != true) return;
   additionalFiles.UnionWith(picker.FileNames);
   Prepare();
  };
  async void Prepare(bool downloadMissing = false)
  {
   if (running is not null) return;
   using var operation = new CancellationTokenSource();
   running = operation;
   RoutedEventHandler unload = (_, _) => operation.Cancel();
   status.Unloaded += unload;
   start.IsEnabled = next.IsEnabled = supply.IsEnabled = download.IsEnabled = false;
   cancel.Visibility = Visibility.Visible;
   copy.Visibility = Visibility.Collapsed;
   preparedPath = null;
   status.Text = "正在查找本机模组并校验独立副本…";
   try
   {
    if (downloadMissing)
    {
     var progress = new Progress<string>(message =>
     {
      if (running == operation && !operation.IsCancellationRequested) status.Text = message;
     });
     additionalFiles.UnionWith(await RoomModDownload.DownloadAsync(data, missing, progress, operation.Token));
    }
    var selectedFiles = additionalFiles.ToArray();
    var result = await Task.Run(() => prepareLocalMods(selectedFiles, operation.Token), operation.Token);
    missing = result.Missing;
    download.Visibility = missing.Any(RoomModDownload.CanLookup) ? Visibility.Visible : Visibility.Collapsed;
    preparedPath = result.Directory;
    if (preparedPath is not null)
    {
     status.Text = "独立模组目录已校验。原实例保留，额外模组未复制。";
     copy.Visibility = Visibility.Visible;
     supply.Visibility = Visibility.Collapsed;
    }
    else
    {
     var first = result.Missing[0].Name;
     status.Text = $"仍缺 {result.Missing.Count} 个所需模组，包括 {first}。"
      + (downloadMissing ? " 可选择本机文件补齐。" : "");
     supply.Visibility = Visibility.Visible;
    }
   }
   catch (OperationCanceledException) when (operation.IsCancellationRequested)
   {
    status.Text = "已取消整理。";
   }
   catch (Exception ex) when (downloadMissing && (ex is HttpRequestException or TimeoutException or JsonException or InvalidDataException))
   {
    status.Text = "模组下载或校验失败，可重试或选择本机文件。";
   }
   catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
   {
    status.Text = "无法准备独立模组目录。请检查文件是否已更改、目录权限及可用空间。";
   }
   finally
   {
    status.Unloaded -= unload;
    running = null;
    start.IsEnabled = next.IsEnabled = supply.IsEnabled = download.IsEnabled = true;
    cancel.Visibility = Visibility.Collapsed;
   }
  }
  actions.Children.Add(start);
  actions.Children.Add(supply);
  actions.Children.Add(download);
  actions.Children.Add(cancel);
  actions.Children.Add(copy);
 }

 void ShowRoomJoinNetwork(LanRoomOffer room, IPEndPoint endpoint, Action returnToSource) =>
  ShowWorkspace("联机", "房间详情", panel =>
  {
   RenderRoomJoinHeader(panel, room, "网络检测", "检测朋友的世界能否连接", 1);
   var content = new Grid();
   content.ColumnDefinitions.Add(new() { Width = new GridLength(3, GridUnitType.Star) });
   content.ColumnDefinitions.Add(new() { Width = new GridLength(2, GridUnitType.Star) });
   var rows = S();
   rows.Margin = new Thickness(0, 0, 20, 0);
   rows.Children.Add(T("连接线路", 17, true));
   LanRoomInfoRow(rows, "当前范围", "仅局域网");
   var state = T("当前端口待检测。", 14, true);
   state.Margin = new Thickness(0, 11, 0, 0);
   AutomationProperties.SetAutomationId(state, "RoomJoinNetworkStatus");
   rows.Children.Add(state);
   LanRoomInfoRow(rows, "跨网络直连", "待接入");
   LanRoomInfoRow(rows, "中继连接", "待接入");
   content.Children.Add(rows);
   var details = S();
   details.Margin = new Thickness(16, 0, 0, 0);
   details.Children.Add(T("游戏地址", 17, true));
   details.Children.Add(T(endpoint.ToString(), 14));
   details.Children.Add(RoomJoinNotice("端口可达只表示网络连通。游戏身份和进房结果由 Minecraft 验证。"));
   var aside = new Border { Child = details, BorderBrush = new SolidColorBrush(Color.FromRgb(214, 225, 243)),
    BorderThickness = new Thickness(1, 0, 0, 0) };
   Grid.SetColumn(aside, 1);
   content.Children.Add(aside);
   panel.Children.Add(content);
   panel.Children.Add(Divider(18, 8));
   var actions = new WrapPanel();
   var probe = B("检测游戏端口", () => { }, true);
   var next = B("前往游戏确认", () => ShowRoomJoinConfirmation(room, endpoint,
    () => ShowRoomJoinNetwork(room, endpoint, returnToSource)));
   next.IsEnabled = false;
   actions.Children.Add(probe);
   actions.Children.Add(next);
   actions.Children.Add(B("返回上一步", returnToSource));
   panel.Children.Add(actions);
   probe.Click += async (_, _) =>
   {
    if (!probe.IsEnabled) return;
    using var operation = new CancellationTokenSource();
    RoutedEventHandler cancel = (_, _) => operation.Cancel();
    state.Unloaded += cancel;
    probe.IsEnabled = next.IsEnabled = false;
    state.Text = "正在检测游戏端口…";
    try
    {
     var outcome = await LanWorldDiscovery.ProbeAsync(endpoint, operation.Token);
     if (operation.IsCancellationRequested) return;
     next.IsEnabled = outcome == LanPortStatus.Reachable;
     state.Text = outcome switch
     {
      LanPortStatus.Reachable => "局域网游戏端口可达。",
      LanPortStatus.Refused => "游戏端口拒绝连接，请房主确认世界已开放。",
      LanPortStatus.TimedOut => "检测超时，请检查网络和房主状态。",
      _ => "无法到达游戏端口。"
     };
    }
    catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
    catch (SocketException) { state.Text = "暂时无法检测端口，请重试。"; }
    finally { state.Unloaded -= cancel; probe.IsEnabled = true; }
   };
  });

 void ShowRoomJoinConfirmation(LanRoomOffer room, IPEndPoint endpoint, Action retryNetwork) =>
  ShowWorkspace("联机", "房间详情", panel =>
  {
   RenderRoomJoinHeader(panel, room, "游戏确认", "在游戏中确认连接", 2);
   var rows = S();
   LanRoomInfoRow(rows, "游戏启动", "检查所选实例后自动启动并连接");
   LanRoomInfoRow(rows, "网络检测", "检测时局域网端口可达");
   LanRoomInfoRow(rows, "游戏连接", "请在游戏内确认入房结果");
   LanRoomInfoRow(rows, "游戏地址", endpoint.ToString());
   panel.Children.Add(rows);
   panel.Children.Add(RoomJoinNotice("在游戏的「多人游戏 → 直接连接」输入下方可复制的地址。"));
   panel.Children.Add(RoomBackgroundPreview());
   var actions = new WrapPanel { Margin = new Thickness(0, 11, 0, 0) };
   var feedback = T("使用首页当前选择的游戏实例，启动前核对房间要求。", 13);
   panel.Children.Add(feedback);
   var join = B("启动并加入房间", () => { }, true);
   join.Click += async (_, _) =>
   {
    if (library?.Selected is not { } instance)
    {
     feedback.Text = "请先在首页导入并选择游戏实例。";
     return;
    }
    join.IsEnabled = false;
    using var operation = new CancellationTokenSource();
    RoutedEventHandler cancel = (_, _) => operation.Cancel();
    feedback.Unloaded += cancel;
    try
    {
     if (room.Environment is not { } required)
     {
      feedback.Text = "房主尚未分享游戏环境，请房主重新发布含版本和模组信息的房间。";
      return;
     }
     feedback.Text = "正在核对游戏版本、加载器和模组…";
     var actual = await RoomEnvironment.ReadAsync(instance, operation.Token);
     if (actual.GameVersion != required.GameVersion || actual.Loader != required.Loader
      || actual.LoaderVersion != required.LoaderVersion || actual.ModCount != required.ModCount
      || !string.Equals(actual.ModDigest, required.ModDigest, StringComparison.OrdinalIgnoreCase))
     {
      feedback.Text = "所选实例与房间环境有差异，请先完成环境准备或选择匹配的实例。";
      return;
     }
     if (await LanWorldDiscovery.ProbeAsync(endpoint, operation.Token) != LanPortStatus.Reachable)
     {
      feedback.Text = "房间当前无法连接，请确认房主仍在分享世界。";
      return;
     }
     operation.Token.ThrowIfCancellationRequested();
     feedback.Unloaded -= cancel;
     ShowLocalGameLaunch(instance, endpoint);
    }
    catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
    catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or SocketException or JsonException)
    {
     feedback.Text = "无法检查房间环境，请重试或重新选择实例。";
    }
    finally
    {
     feedback.Unloaded -= cancel;
     join.IsEnabled = true;
    }
   };
   actions.Children.Add(join);
   actions.Children.Add(B("复制游戏地址", () => CopyLanRoomValue(endpoint.ToString()), true));
   actions.Children.Add(B("返回网络检测", retryNetwork));
   actions.Children.Add(B("返回房间详情", () => Show("联机", "房间详情")));
   panel.Children.Add(actions);
  });

 void RenderRoomJoinHeader(StackPanel panel, LanRoomOffer room, string stage, string title, int current)
 {
  panel.Children.Clear();
  panel.Children.Add(T($"联机  /  加入房间  /  {stage}", 13));
  var heading = T(title, 28, true);
  heading.Margin = new Thickness(0, 0, 0, 4);
  panel.Children.Add(heading);
  var identity = T($"{room.Name} · {room.Code[..4]} {room.Code[4..]}", 16);
  identity.TextTrimming = TextTrimming.CharacterEllipsis;
  identity.TextWrapping = TextWrapping.NoWrap;
  identity.ToolTip = identity.Text;
  panel.Children.Add(identity);
  var steps = new Grid { Margin = new Thickness(0, 6, 0, 17) };
  var muted = new SolidColorBrush(Color.FromRgb(134, 153, 187));
  var track = new Grid { VerticalAlignment = VerticalAlignment.Top, Height = 2,
   Margin = new Thickness(0, 13, 0, 0), IsHitTestVisible = false };
  track.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
  track.ColumnDefinitions.Add(new() { Width = new GridLength(8, GridUnitType.Star) });
  track.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
  var line = new Border { Background = muted };
  Grid.SetColumn(line, 1);
  track.Children.Add(line);
  steps.Children.Add(track);
  var markers = new System.Windows.Controls.Primitives.UniformGrid { Columns = 5 };
  steps.Children.Add(markers);
  var names = new[] { "房间查找", "游戏身份", "环境准备", "网络检测", "游戏确认" };
  var states = new[] { "已找到", "待验证", "未准备", "待检测", "待确认" };
  if (current == 2) states[3] = "检测通过";
  states[current + 2] = "当前步骤";
  for (var i = 0; i < names.Length; i++)
  {
   var active = i == current + 2;
   var completed = i == 0 || (current == 2 && i == 3);
   var emphasis = active || completed;
   var circle = new Grid { Width = 28, Height = 28, HorizontalAlignment = HorizontalAlignment.Center };
   circle.Children.Add(new Ellipse { Fill = active ? blue : new SolidColorBrush(Color.FromRgb(239, 245, 253)),
    Stroke = emphasis ? blue : muted, StrokeThickness = 2 });
   if (emphasis)
    circle.Children.Add(new TextBlock { Text = completed ? "✓" : (i + 1).ToString(),
     Foreground = active ? Brushes.White : blue, HorizontalAlignment = HorizontalAlignment.Center,
     VerticalAlignment = VerticalAlignment.Center, FontSize = 15, FontWeight = FontWeights.SemiBold });
   var step = S();
   AutomationProperties.SetAutomationId(step, "RoomJoinStep" + i);
   AutomationProperties.SetName(step, names[i]);
   AutomationProperties.SetHelpText(step, states[i]);
   step.Children.Add(circle);
   step.Children.Add(new TextBlock { Text = names[i], HorizontalAlignment = HorizontalAlignment.Center,
    Margin = new Thickness(0, 5, 0, 0), Foreground = active ? blue : Foreground,
    FontSize = 14, FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal });
   step.Children.Add(new TextBlock { Text = states[i], HorizontalAlignment = HorizontalAlignment.Center,
    Foreground = new SolidColorBrush(Color.FromRgb(65, 85, 117)), FontSize = 12 });
   markers.Children.Add(step);
  }
  panel.Children.Add(steps);
  panel.Children.Add(Divider(0, 12));
 }

 Border RoomJoinNotice(string message)
 {
  var row = new DockPanel();
  var icon = Glyph("\uE946", 17);
  icon.Foreground = blue;
  icon.Margin = new Thickness(0, 0, 10, 0);
  row.Children.Add(icon);
  var text = T(message, 13);
  text.Margin = new Thickness(0);
  text.VerticalAlignment = VerticalAlignment.Center;
  row.Children.Add(text);
  var notice = JavaPreviewPanel(row, 9, true);
  notice.Margin = new Thickness(0, 12, 0, 10);
  return notice;
 }
}
