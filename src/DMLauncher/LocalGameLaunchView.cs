using System.IO;
using System.Windows;
using System.Windows.Controls;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.ProcessBuilder;
using CmlLib.Core.Version;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowLocalGameLaunch(GameInstance instance, System.Net.IPEndPoint? server = null, Action<System.Diagnostics.Process>? onGameStarted = null)
 {
  ShowWorkspace("游戏管理", null, panel =>
  {
   panel.Children.Add(T("启动 " + instance.Name, 24, true));
   if (internetOperation is not null)
    panel.Children.Add(B("断开网络房间", () => internetOperation?.Cancel()));
   panel.Children.Add(T(server is null
    ? "本地单人模式使用玩家名称。需要正版认证的服务器仍需微软账号登录。"
    : "正在启动并连接房间。当前使用本地玩家身份，服务器会检查是否允许加入。"));
   var progress = T("正在自动检测游戏环境…");
   panel.Children.Add(progress);
   var start = B("正在启动…", () => { }, true);
   start.IsEnabled = false;
   panel.Children.Add(start);
   var bar = new ProgressBar { Height = 10, Margin = new Thickness(0, 12, 0, 8), Maximum = 100 };
   panel.Children.Add(bar);
   var percentage = T("启动进度 0.0% · 按启动步骤估算", 16, true);
   panel.Children.Add(percentage);
   void SetProgress(double value)
   {
    bar.Value = Math.Clamp(value, 0, 100);
    percentage.Text = $"启动进度 {bar.Value:F1}% · 按启动步骤估算";
   }
   CancellationTokenSource? active = null;
   var cancel = B("取消启动", () => active?.Cancel());
   panel.Children.Add(cancel);
   async void Launch()
   {
    using var operation = new CancellationTokenSource();
    using var task = DownloadTasks.Start(data, "启动 " + instance.Name, operation);
    active = operation;
    var token = operation.Token;
    cancel.IsEnabled = true;
    SetProgress(0);
    RoutedEventHandler unload = (_, _) => operation.Cancel();
    // Startup remains accessible in the task center after navigation.
    System.Diagnostics.Process? running = null;
    try
    {
     progress.Text = "正在检测 Java 并准备游戏文件…";
     MSession? accountSession=null;
     if(!LauncherSettings.Active.UseOfflineAccount && Accounts.HasAccount){progress.Text="正在验证微软游戏会话…";try{accountSession=await Accounts.Refresh(token);microsoftSession=accountSession;}catch(OperationCanceledException){throw;}catch(Exception){throw new InvalidOperationException("微软游戏会话无法刷新，请前往设置中的账号页重新登录。");}}
     var launcher = ReliableGameLauncher.Create(instance.GameDirectory, data);
     var preferences = LauncherSettings.Load(data, instance.Id);
     var version = await launcher.GetVersionAsync(instance.VersionId, token);
     SetProgress(10);
     var required = version.GetInheritedProperty(value => value.JavaVersion)?.MajorVersion;
     var major = int.TryParse(required, out var parsedMajor) ? parsedMajor : 8;
     string? executable = null;
     if (preferences.JavaPath.Length > 0)
     {
      var configured = await RoomJavaProbe.ReadAsync(preferences.JavaPath, token);
      if (configured.Major != major) throw new InvalidDataException($"此游戏需要 Java {major}，指定路径提供 Java {configured.Major}。");
      executable = preferences.JavaPath;
     }
     var installations = await Task.Run(() => RoomJavaDiscovery.FindInstalled(major, token, RoomJavaDownload.CacheRoot(data)));
     foreach (var installation in installations)
     {
      if (executable is not null) break;
      try
      {
       var detected = await RoomJavaProbe.ReadAsync(installation.Executable, token);
       if (detected.Major == major) { executable = installation.Executable; break; }
      }
      catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or TimeoutException or InvalidDataException) { }
     }
     if (executable is null)
     {
      progress.Text = "正在自动安装游戏运行环境，首次准备可能需要几分钟…";
      var downloadProgress = new Progress<string>(message => progress.Text = message);
      executable = (await RoomJavaDownload.InstallAsync(data, major, downloadProgress, token)).Executable;
     }
     SetProgress(20);
     ReliableGameLauncher.UseExistingJava(launcher);

     var preparing = true;
     var feedback = new Progress<(string Message, int Completed, int Total)>(update =>
     {
      if (active != operation || token.IsCancellationRequested || !preparing) return;
      progress.Text = update.Message;
      task.Report(update.Message);
      if (update.Total > 0)
       SetProgress(Math.Max(bar.Value, 20 + 65d * Math.Clamp((double)update.Completed / update.Total, 0, 1)));
     });
     launcher.FileProgressChanged += (_, args) => ((IProgress<(string, int, int)>)feedback).Report(($"正在准备 {args.Name} · {args.ProgressedTasks}/{args.TotalTasks}", args.ProgressedTasks, args.TotalTasks));
     var isolated = Path.Combine(instance.GameDirectory, "versions", instance.VersionId);
     var gameDirectory = InstancePaths.Game(instance);
     if(server is not null)RoomLanguage.SetChinese(gameDirectory);
     if(preferences.BeforeLaunchEnabled){progress.Text="正在执行启动前任务…";await BeforeLaunchRunner.Run(preferences,token);}
     var process = await launcher.InstallAndBuildProcessAsync(instance.VersionId, new MLaunchOption
     {
      ExtraJvmArguments=BeforeLaunchRunner.Arguments(preferences.ExtraJvmArguments),
      ExtraGameArguments=BeforeLaunchRunner.Arguments(preferences.ExtraGameArguments),
      Session = accountSession ?? MSession.CreateOfflineSession(LauncherSettings.Active.UseOfflineAccount && LauncherSettings.Active.PlayerName.Length>0 ? LauncherSettings.Active.PlayerName : preferences.PlayerName.Length > 0 ? preferences.PlayerName : GetLocalPlayerName()),
      JavaPath = executable,
      MaximumRamMb = LauncherSettings.Memory(preferences),
      ScreenWidth = preferences.Width,
      ScreenHeight = preferences.Height,
      FullScreen = preferences.FullScreen,
      ServerIp = server?.Address.ToString(),
      ServerPort = server?.Port ?? 25565,
      QuickPlayPath = Path.Combine(gameDirectory, "dm-quickplay.json"),
      ArgumentDictionary = new Dictionary<string, string> { ["game_directory"] = gameDirectory }
     }, token);
     preparing = false;
     SetProgress(90);
     running = process;
     token.ThrowIfCancellationRequested();
     process.StartInfo.CreateNoWindow = true;
     process.StartInfo.WorkingDirectory = gameDirectory;
     process.StartInfo.UseShellExecute = false;
     process.StartInfo.Environment.Remove("JAVA_TOOL_OPTIONS");
     process.StartInfo.Environment.Remove("_JAVA_OPTIONS");
     process.StartInfo.Environment.Remove("JDK_JAVA_OPTIONS");
     if (!process.Start()) throw new InvalidOperationException("无法创建游戏进程。");
     progress.Text = "游戏进程已启动，等待游戏窗口。";
     SetProgress(95);
     while (!process.HasExited)
     {
      token.ThrowIfCancellationRequested();
      process.Refresh();
      if (process.MainWindowHandle != IntPtr.Zero)
      {
       SetProgress(100);
       percentage.Text = "启动进度 100.0% · 游戏窗口已打开";
       progress.Text = "游戏窗口已打开。";
       task.Complete(instance.GameDirectory);
       if (preferences.WindowTitle.Length > 0) SetGameWindowTitle(process.MainWindowHandle, preferences.WindowTitle);
       cancel.IsEnabled = false;
       progress.Unloaded -= unload;
       onGameStarted?.Invoke(process);
       if (onGameStarted is null && preferences.AfterLaunch == 1) WindowState = WindowState.Minimized;
       if (onGameStarted is null && preferences.AfterLaunch == 2) Close();
       await process.WaitForExitAsync();
       break;
      }
      await Task.Delay(300, token);
     }
     progress.Text = process.ExitCode == 0 ? "游戏已退出。" : $"游戏退出，错误码 {process.ExitCode}。请查看实例目录中的 logs/latest.log。";
     process.Dispose();
    }
    catch (OperationCanceledException) when (token.IsCancellationRequested)
    {
     task.Fail(new OperationCanceledException("启动已取消。"));
     if (running is not null)
     {
      try { if (!running.HasExited) running.Kill(entireProcessTree: true); }
      catch (InvalidOperationException) { }
      catch (System.ComponentModel.Win32Exception) { }
     }
     progress.Text = "已取消启动。";
    }
    catch (Exception ex) { task.Fail(ex); progress.Text = "游戏启动失败：" + ex.Message; }
    finally { progress.Unloaded -= unload; active = null; running?.Dispose(); cancel.IsEnabled = false; bar.IsIndeterminate = false; start.Content = "重新启动游戏"; start.IsEnabled = true; }
   }
   start.Click += (_, _) => { start.IsEnabled = false; Launch(); };
   Launch();
   panel.Children.Add(B("返回首页", () => Show("启动")));
  });
 }

 [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowTextW", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
 static extern bool SetGameWindowTitle(IntPtr window, string title);

 string GetLocalPlayerName()
 {
  Directory.CreateDirectory(data);
  var file = Path.Combine(data, "local-player-name.txt");
  if (File.Exists(file))
  {
   var saved = File.ReadAllText(file).Trim();
   if (saved.Length is > 0 and <= 16 && saved.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')) return saved;
   throw new InvalidDataException("本地玩家名称无效，请修正数据目录中的 local-player-name.txt。");
  }
  var name = "DM_" + Guid.NewGuid().ToString("N")[..12];
  try
  {
   using var stream = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
   using var writer = new StreamWriter(stream);
   writer.Write(name);
  }
  catch (IOException) when (File.Exists(file))
  {
   return GetLocalPlayerName();
  }
  return name;
 }
}
