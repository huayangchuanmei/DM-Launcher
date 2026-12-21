using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.ProcessBuilder;
using CmlLib.Core.Version;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowLocalGameLaunch(GameInstance instance, System.Net.IPEndPoint? server = null, Action<System.Diagnostics.Process>? onGameStarted = null, bool repairValidation = false)
 {
  ShowWorkspace("游戏管理", null, panel => PopulateLocalGameLaunch(panel,instance,server,onGameStarted,repairValidation));
 }

 void PopulateLocalGameLaunch(StackPanel panel, GameInstance instance, System.Net.IPEndPoint? server = null, Action<System.Diagnostics.Process>? onGameStarted = null, bool repairValidation = false, CancellationToken guestCancellation = default, Action? guestLaunchFailed = null, Action? guestFinished = null)
  =>PopulateLocalGameLaunchWithResources(panel,instance,server,onGameStarted,repairValidation,guestCancellation,guestLaunchFailed,guestFinished,null);

 void PopulateLocalGameLaunchWithResources(StackPanel panel, GameInstance instance, System.Net.IPEndPoint? server = null, Action<System.Diagnostics.Process>? onGameStarted = null, bool repairValidation = false, CancellationToken guestCancellation = default, Action? guestLaunchFailed = null, Action? guestFinished = null,RoomResourceRoute? resources=null,bool shareWorld=false)
 {
  instance=instance with{SettingsDirectory=data};
  panel.Children.Clear();
   var cube=CubeIcon(54);
   cube.HorizontalAlignment=HorizontalAlignment.Center;
   cube.Margin=new Thickness(0,18,0,14);
   var lift=new TranslateTransform();
   cube.RenderTransform=lift;
   panel.Children.Add(cube);
   var heading=T("正在启动 "+instance.Name,24,true);
   heading.HorizontalAlignment=HorizontalAlignment.Center;
   panel.Children.Add(heading);
   if(internetOperation is not null)
    panel.Children.Add(B("断开网络房间",()=>internetOperation?.Cancel()));
   void AnimateLaunch(bool active)
   {
    var motion=active&&LauncherSettings.Active.InterfaceAnimation&&!LauncherSettings.Active.ReducedMotion;
    lift.BeginAnimation(TranslateTransform.YProperty,motion?new DoubleAnimation(0,-9,TimeSpan.FromMilliseconds(700)){
     AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}
    }:null);
    if(!active)heading.Text=instance.Name;
   }
   var progress = T("正在自动检测游戏环境…");
   panel.Children.Add(progress);
   var start = B("正在启动…", () => { }, true);
   start.IsEnabled = false;
   panel.Children.Add(start);
   var bar = new ProgressBar { Height = 10, Margin = new Thickness(0, 12, 0, 8), Maximum = 100 };
   panel.Children.Add(bar);
   var percentage = T("启动进度 0.0% · 按启动步骤估算", 16, true);
   panel.Children.Add(percentage);
   var logText=new TextBox{IsReadOnly=true,Height=122,FontSize=12,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
   var details=new Expander{Header="启动详情 · 最近日志",Content=logText,Visibility=Visibility.Collapsed};
   panel.Children.Add(details);
   void SetProgress(double value)
   {
    bar.Value = Math.Clamp(value, 0, 100);
    percentage.Text = $"启动进度 {bar.Value:F1}% · 按启动步骤估算";
   }
   CancellationTokenSource? active = null;
   var cancel = B("取消启动", () => active?.Cancel());
   panel.Children.Add(cancel);
   Button? confirmReady=null;
   if(repairValidation)
   {
    panel.Children.Add(T("验证会实际启动所选游戏。加载窗口出现不代表已进入主菜单；看到主菜单后请确认。",14));
    confirmReady=B("游戏已进入主菜单，确认验证通过",()=>
    {
     try{GameRepairService.RecordStartupVerified(instance);progress.Text="启动验证通过：已确认进入主菜单。";confirmReady!.IsEnabled=false;}
     catch(Exception ex){progress.Text="保存验证结果失败："+RedactDiagnostic(ex.Message);}
    },true);confirmReady.IsEnabled=false;panel.Children.Add(confirmReady);
   }
   async void Launch()
   {
    using var operation = CancellationTokenSource.CreateLinkedTokenSource(guestCancellation);
    using var task = DownloadTasks.Start(data, "启动 " + instance.Name, operation);
    active = operation;
    var token = operation.Token;
    cancel.IsEnabled = true;
    details.Visibility=Visibility.Collapsed;
    logText.Clear();
    heading.Text="正在启动 "+instance.Name;
    gamesActive++;AnimateLaunch(true);
    SetProgress(0);
    RoutedEventHandler unload = (_, _) => operation.Cancel();
    // Startup remains accessible in the task center after navigation.
    System.Diagnostics.Process? running = null;
    using var skinLife=new CancellationTokenSource();
    Task? skinExchange=null;
    var processStarted = false;
    try
    {
     await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
     token.ThrowIfCancellationRequested();
     progress.Text = "正在检测 Java 并准备游戏文件…";
     MSession? accountSession=null;
     if(!LauncherSettings.Active.UseOfflineAccount && Accounts.HasAccount){try{accountSession=await Accounts.Refresh(token,reuse:true);microsoftSession=accountSession;}catch(OperationCanceledException){throw;}catch(Exception){throw new InvalidOperationException("微软游戏会话无法刷新，请前往设置中的账号页重新登录。");}}
     var chatCheck = accountSession != null && (server != null || shareWorld)
      ? RoomChatCheck.Check(accountSession.AccessToken, token) : null;
     var launcher = ReliableGameLauncher.Create(instance.GameDirectory, data);
     var preferences = LauncherSettings.Load(data, instance.Id);
     var version = await ReliableGameLauncher.GetVersionAsync(launcher,instance.VersionId, token);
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
      executable = (await RoomJavaDownload.InstallAsync(data, major, downloadProgress, token,resources)).Executable;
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
     using var launchGuard=GameRepairGuard.AcquireLaunch(gameDirectory);
     ForgeRuntimeCheck.Validate(instance.GameDirectory,instance.VersionId,ReliableGameLauncher.LibraryRoot(instance.GameDirectory,data));
     RoomLanguage.SetChinese(gameDirectory,instance.Version);
     if(preferences.BeforeLaunchEnabled){progress.Text="正在执行启动前任务…";await BeforeLaunchRunner.Run(preferences,token);}
     RoomAccountHost.Preparation? roomAccount = null;
     if (server is null)
     {
      progress.Text = "正在准备离线与正版混合联机组件…";
      roomAccount = await RoomAccountHost.PrepareAsync(data, instance, token);
     }
     var chatStatus = RoomChatStatus.Unknown;
     if(chatCheck != null && accountSession != null){
      chatStatus = await chatCheck;
      token.ThrowIfCancellationRequested();
      if(chatStatus == RoomChatStatus.Unauthorized){
       progress.Text = "正在重新验证微软游戏会话…";
       var refreshed = await Accounts.Refresh(token,reuse:false);
       if(!string.Equals(refreshed.UUID,accountSession.UUID,StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException("账号已切换，请重新加入房间。");
       accountSession = microsoftSession = refreshed;
       chatStatus = await RoomChatCheck.Check(refreshed.AccessToken,token);
       token.ThrowIfCancellationRequested();
       if(chatStatus == RoomChatStatus.Unauthorized)
        throw new InvalidOperationException("Minecraft 会话验证失败，请在账号页重新登录后再联机。");
      }
      if(chatStatus == RoomChatStatus.Restricted){
       MessageBox.Show(this,"Minecraft 返回此账号的在线聊天权限已关闭。仍可继续联机，但可能无法使用 T 键或收到玩家消息。请在 Xbox 隐私设置中核对通信权限，家庭账号请联系组织者。","联机聊天受限",MessageBoxButton.OK,MessageBoxImage.Information);
       token.ThrowIfCancellationRequested();
      }
     }
     var process = await ReliableGameLauncher.InstallAndBuildProcessAsync(launcher,version, new MLaunchOption
     {
      ExtraJvmArguments=BeforeLaunchRunner.Arguments(preferences.ExtraJvmArguments).Concat(server is null && shareWorld ? new[]{new MArgument("-javaagent:"+System.IO.Path.Combine(AppContext.BaseDirectory,"components","room-account","dm-auto-lan.jar"))}:Array.Empty<MArgument>()).Concat(roomAccount is null ? Array.Empty<MArgument>() : new[] { new MArgument(roomAccount.Argument) }).ToArray(),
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
     if(server!=null)LaunchLibraryCompatibility.EnsureRoomEndpoint(process.StartInfo,instance,server);
     LaunchLibraryCompatibility.Normalize(process.StartInfo,ReliableGameLauncher.LibraryRoot(instance.GameDirectory,data));
     if((server==null || resources!=null) && SharingPlayer() is {} sharing && sharing==(accountSession?.Username??LauncherSettings.Active.PlayerName))
     {
      try{
       if(RoomEffectiveMods.Read(gameDirectory).Any(m=>m.FileName.Contains("CustomSkinLoader",StringComparison.OrdinalIgnoreCase))){
        OfflineSkinInstall.Configure(Path.GetDirectoryName(SharedSkin(sharing,LauncherSettings.Active.UseOfflineAccount))!,gameDirectory,sharing,true);
        if(server!=null && resources!=null && RoomSkins.Open(gameDirectory,sharing) is {} roomSkins)skinExchange=roomSkins.Join(resources,skinLife.Token);
       }
      }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException){progress.Text="皮肤同步配置失败，继续启动游戏。";}
     }
     else if(server!=null && resources!=null)
     {
      try{
       if(RoomEffectiveMods.Read(gameDirectory).Any(m=>m.FileName.Contains("CustomSkinLoader",StringComparison.OrdinalIgnoreCase))){
        OfflineSkinInstall.ConfigureRoom(gameDirectory);
        if(RoomSkins.Open(gameDirectory,accountSession?.Username??LauncherSettings.Active.PlayerName) is {} roomSkins)skinExchange=roomSkins.Join(resources,skinLife.Token);
       }
      }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException){progress.Text="皮肤同步配置失败，继续启动游戏。";}
     }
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
     using var launchLog = new GameProcessLog(process, gameDirectory, RedactDiagnostic);
     var activity=new LaunchActivity();
     var resourceWarningOffered=0;
     void CheckWarning(string line){if(line.Contains("Missing metadata in pack mod:",StringComparison.Ordinal)&&Interlocked.Exchange(ref resourceWarningOffered,1)==0)OfferLaunchRepair(instance,"检测到 Mod 缺少资源说明，可能停在加载警告页。请先退出游戏，再点击一键检测并修复。此警告不等同于游戏崩溃。");}
     if(!repairValidation && server==null){
      try{DesktopShaderState.MatchAtLaunch(instance,gameDirectory,preferences);}
      catch(Exception ex){launchLog.Write("跳过光影重新匹配："+ex.Message);}
     }
     var shaderRun=new DesktopShaderRun(gameDirectory);
     launchLog.Observed=line=>{activity.Observe(line);CheckWarning(line);shaderRun.Observe(line);};
     if (!process.Start()) throw new InvalidOperationException("无法创建游戏进程。");
     processStarted = true;
     if(server is not null)onGameStarted?.Invoke(process);
     GameRepairGuard.Track(process,gameDirectory);
     launchGuard.Dispose();
     launchLog.Begin(process);
     if(chatCheck != null)launchLog.Write("Minecraft 在线聊天权限检查："+chatStatus);
     progress.Text = "游戏进程已启动，等待游戏窗口。";
     var clock=System.Diagnostics.Stopwatch.StartNew();
     details.Visibility=Visibility.Visible;
     bar.IsIndeterminate=LauncherSettings.Active.InterfaceAnimation&&!LauncherSettings.Active.ReducedMotion;
     long reported=-1;
     var windowSeen=false;
     while (!process.HasExited)
     {
      token.ThrowIfCancellationRequested();
      process.Refresh();
      if (process.MainWindowHandle != IntPtr.Zero)
      {
       windowSeen=true;AvatarEvents.Signal("portal");
       launchLog.Observed=line=>{CheckWarning(line);shaderRun.Observe(line);};
       details.Visibility=Visibility.Collapsed;
       bar.IsIndeterminate=false;
       AnimateLaunch(false);
       SetProgress(100);
       percentage.Text = "启动进度 100.0% · 游戏窗口已打开";
       progress.Text = "游戏窗口已打开。";
       task.Complete(instance.GameDirectory);
       if (preferences.WindowTitle.Length > 0) SetGameWindowTitle(process.MainWindowHandle, preferences.WindowTitle);
       cancel.IsEnabled = false;
       if(confirmReady is not null)confirmReady.IsEnabled=true;
       progress.Unloaded -= unload;
       if(server is null)onGameStarted?.Invoke(process);
       if (onGameStarted is null && preferences.AfterLaunch == 1) WindowState = WindowState.Minimized;
       if (onGameStarted is null && preferences.AfterLaunch == 2) Close();
       await process.WaitForExitAsync();
       break;
      }
      long seconds=(long)clock.Elapsed.TotalSeconds;
      if(seconds!=reported)
      {
       reported=seconds;
       var state=activity.Snapshot(details.IsExpanded);
       progress.Text=state.Stage+" · 等待游戏窗口";
       percentage.Text=$"已用时 {seconds} 秒"+(state.Silent>=30?$" · {state.Silent} 秒没有新日志，可展开详情查看":"");
       if(state.Text!=null && state.Text!=logText.Text)
       {
        logText.Text=state.Text;
        logText.ScrollToEnd();
       }
       task.Report(progress.Text+" · "+percentage.Text);
      }
      await Task.Delay(300, token);
     }
     process.WaitForExit(); AvatarEvents.Signal(process.ExitCode==0?"return":"soot"); // Flush asynchronous stdout/stderr callbacks.
     launchLog.Write("进程退出码：" + process.ExitCode);
     if(confirmReady is not null)confirmReady.IsEnabled=false;
     if(repairValidation)File.AppendAllText(Path.Combine(gameDirectory,"logs","dm-repair-report.txt"),Environment.NewLine+DateTimeOffset.Now+" 验证进程退出码："+process.ExitCode+"（退出码为 0 也不能单独证明进入主菜单）。"+Environment.NewLine);
     progress.Text = process.ExitCode == 0 ? "游戏已退出。" : $"游戏退出，错误码 {process.ExitCode}。错误输出已保存到 logs/dm-launch.log，可点击一键检测并修复。";
     if(!repairValidation && shaderRun.Finish(instance) is {} shaderResult){progress.Text+=" · "+shaderResult;launchLog.Write(shaderResult);}
     if(ShouldOfferLaunchRepair(process.ExitCode,windowSeen,token.IsCancellationRequested))OfferLaunchRepair(instance,windowSeen?"游戏异常退出，退出码："+process.ExitCode:"游戏在打开窗口前已退出，退出码："+process.ExitCode);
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
     guestLaunchFailed?.Invoke();
    }
    catch (Exception ex)
    {
     AvatarEvents.Signal("scratch");
     if(!processStarted)guestLaunchFailed?.Invoke();
     task.Fail(ex);progress.Text = "游戏启动失败：" + ex.Message;
     if(server is null && !token.IsCancellationRequested)OfferLaunchRepair(instance,ex.Message);
    }
    finally
    {
     gamesActive--;AnimateLaunch(false);
     bar.IsIndeterminate=false;
     if(bar.Value<100)
     {
      percentage.Text=token.IsCancellationRequested?"启动已取消":"启动已结束，未检测到游戏窗口";
      bar.Value=0;
     }
     skinLife.Cancel();
     if(skinExchange!=null)await skinExchange;
     progress.Unloaded -= unload;active = null;running?.Dispose();cancel.IsEnabled = false;bar.IsIndeterminate = false;
     start.Content = server is null ? "重新启动游戏" : "请重新加入房间以再次启动";
     start.IsEnabled = server is null;
     guestFinished?.Invoke();
    }
   }
   start.Click += (_, _) => { start.IsEnabled = false; Launch(); };
   Launch();
   panel.Children.Add(B("返回首页", () => Show("启动")));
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
