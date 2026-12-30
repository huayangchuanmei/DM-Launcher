using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace DMLauncher;

public partial class MainWindow
{
 void PopulateSavedLaunchSettings(StackPanel body, GameInstance? instance = null)
 {
  body.Children.Clear(); body.Children.Add(T(instance is null ? "游戏启动设置" : instance.Name + " · 独立设置", 28, true));
  var options = LauncherSettings.Load(data, instance?.Id);
  body.Children.Add(T(instance is null ? "保存后应用到未设置独立选项的实例。" : LauncherSettings.HasOverride(data, instance.Id) ? "当前实例使用独立选项。" : "当前继承全局设置，保存后将使用独立选项。", 13));
  TextBox Text(string label, string value) { var field = new TextBox { Text = value, Height = 34, MinWidth = 240 }; body.Children.Add(GlobalGameField(label, field)); return field; }
  var isolationModes=new[]{"Off","Modded","NonRelease","ModdedOrNonRelease","All"};
  var isolation=new ComboBox{Style=(Style)FindResource("PreviewCombo"),MinHeight=36};
  System.Windows.Automation.AutomationProperties.SetAutomationId(isolation,"VersionIsolationMode");
  if(instance is null){isolation.ItemsSource=new[]{"关闭","隔离可安装 Mod 的版本","隔离非正式版","隔离可安装 Mod 的版本与非正式版","隔离所有版本"};isolation.SelectedIndex=Math.Max(0,Array.IndexOf(isolationModes,options.DefaultVersionIsolation??"All"));}
  else{isolation.ItemsSource=new[]{"继承全局设置","隔离此版本","不隔离此版本"};isolation.SelectedIndex=options.VersionIsolationOverride switch{"All"=>1,"Off"=>2,_=>0};}
  body.Children.Add(GlobalGameField(instance is null?"默认版本隔离":"版本隔离",isolation));
  body.Children.Add(T("隔离后各版本分别使用自己的模组、存档与配置。切换不会搬移或删除已有文件。",12));
  if(instance is null && options.DefaultVersionIsolation is null)body.Children.Add(T("已有导入版本在首次保存隔离选项前沿用原目录；新建的空版本默认隔离。",12));
  if(instance is not null)
  {
   var directory=T("",12);body.Children.Add(directory);
   void PreviewIsolation(){try{var global=LauncherSettings.Isolation(data,instance.Id).Default;var local=isolation.SelectedIndex switch{1=>"All",2=>"Off",_=>"Inherit"};directory.Text="实际游戏目录："+InstancePaths.PreviewGame(instance with{SettingsDirectory=data},global,local);}catch(Exception ex){directory.Text="目录暂不可用："+ex.Message;}}
   isolation.SelectionChanged+=(_,_)=>PreviewIsolation();PreviewIsolation();
  }
  var name = Text("本地玩家名", options.PlayerName.Length == 0 ? GetLocalPlayerName() : options.PlayerName);
  var java = Text("Java 路径", options.JavaPath);
  var browse=B("浏览 java.exe", () => { var picker = new OpenFileDialog { Filter = "Java|java.exe" }; if (picker.ShowDialog(this) == true) java.Text = picker.FileName; });browse.HorizontalAlignment=HorizontalAlignment.Right;body.Children.Add(browse);
  body.Children.Add(T("Java 路径留空时，自动匹配版本并在缺失时下载。", 12));
  var automatic = new RadioButton { Content="自动配置",IsChecked=options.AutomaticMemory,GroupName="SavedMemoryMode",FontSize=16,Margin=new Thickness(0,8,0,8)};body.Children.Add(automatic);
  var custom=new RadioButton{Content="自定义",IsChecked=!options.AutomaticMemory,GroupName="SavedMemoryMode",FontSize=16,Margin=new Thickness(0,4,0,8)};
  var memory=new TextBox{Text=options.MemoryMb.ToString(),Width=90,Height=34,VerticalContentAlignment=VerticalAlignment.Center};
  var physical=AutomaticMemory.Read();var maximum=Math.Clamp((int)(physical.Total/256*256),512,65536);
  var slider=new Slider{Minimum=512,Maximum=maximum,Value=Math.Clamp(options.MemoryMb,512,maximum),TickFrequency=256,SmallChange=256,LargeChange=1024,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,MinHeight=36,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(18,0,18,0)};
  System.Windows.Automation.AutomationProperties.SetAutomationId(slider,"ManualMemorySlider");
  var row=new Grid();row.ColumnDefinitions.Add(new(){Width=new GridLength(110)});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});custom.VerticalAlignment=VerticalAlignment.Center;row.Children.Add(custom);Grid.SetColumn(slider,1);row.Children.Add(slider);Grid.SetColumn(memory,2);row.Children.Add(memory);body.Children.Add(row);
  var memoryInfo=T("",14);memoryInfo.LineHeight=24;body.Children.Add(memoryInfo);bool syncing=false;
  void RefreshMemory(){var state=AutomaticMemory.Read();var auto=automatic.IsChecked==true;memory.IsEnabled=slider.IsEnabled=!auto;int.TryParse(memory.Text,out var selected);memoryInfo.Text=$"已使用：{(state.Total-state.Available)/1024d:0.0} GB / {state.Total/1024d:0.0} GB\n游戏分配：{(auto?AutomaticMemory.Calculate(state.Total,state.Available):selected)/1024d:0.00} GB"+(auto?"（启动时重新计算）":"（自定义，右侧可输入MB）");}
  slider.ValueChanged+=(_,_)=>{if(syncing)return;syncing=true;memory.Text=((int)slider.Value).ToString();syncing=false;RefreshMemory();};
  memory.TextChanged+=(_,_)=>{if(syncing)return;if(int.TryParse(memory.Text,out var amount)&&amount>=512&&amount<=maximum){syncing=true;slider.Value=amount;syncing=false;}RefreshMemory();};
  automatic.Checked+=(_,_)=>RefreshMemory();custom.Checked+=(_,_)=>RefreshMemory();RefreshMemory();
  var width = Text("窗口宽度", options.Width.ToString()); var height = Text("窗口高度", options.Height.ToString());
  var full = new CheckBox { Content = "全屏启动", IsChecked = options.FullScreen, Margin = new Thickness(0, 8, 0, 8) }; body.Children.Add(full);
  var title = Text("游戏窗口标题", options.WindowTitle);
  var after = new ComboBox { ItemsSource = new[] { "保持启动器", "最小化启动器", "关闭启动器" }, SelectedIndex = options.AfterLaunch, Style = (Style)FindResource("PreviewCombo") }; body.Children.Add(GlobalGameField("启动成功后", after));
  var status = T("", 13); body.Children.Add(status); var save = B("保存设置", () => { }, true); var saveRow=new WrapPanel();body.Children.Add(saveRow);saveRow.Children.Add(save);
  save.Click += async (_, _) =>
  {
   save.IsEnabled = false;
   try
   {
    if (!int.TryParse(memory.Text, out var megabytes) || !int.TryParse(width.Text, out var w) || !int.TryParse(height.Text, out var h)) throw new InvalidDataException("内存和窗口尺寸需为整数。");
    if (java.Text.Trim().Length > 0) await RoomJavaProbe.ReadAsync(java.Text.Trim(), CancellationToken.None);
    var changed = options with { DefaultVersionIsolation=instance is null?isolationModes[isolation.SelectedIndex]:options.DefaultVersionIsolation,VersionIsolationOverride=instance is null?options.VersionIsolationOverride:isolation.SelectedIndex switch{1=>"All",2=>"Off",_=>"Inherit"}, PlayerName = name.Text.Trim(), JavaPath = java.Text.Trim(), MemoryMb = megabytes, AutomaticMemory = automatic.IsChecked == true,
     Width = w, Height = h, FullScreen = full.IsChecked == true, WindowTitle = title.Text.Trim(), AfterLaunch = after.SelectedIndex };
    LauncherSettings.Save(data, changed, instance?.Id); status.Text = "设置已保存，下一次启动生效。";
   }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or TimeoutException) { status.Text = "未保存：" + ex.Message; }
   finally { save.IsEnabled = true; }
  };
  saveRow.Children.Add(B("高级参数与启动前任务",()=>PopulateSavedAdvanced(body,instance)));
  if (instance is not null) saveRow.Children.Add(B("恢复继承全局设置", () => { LauncherSettings.ResetOverride(data, instance.Id); PopulateSavedLaunchSettings(body, instance); }));
 }

 void PopulateSavedJavaManagement(StackPanel body, string? instanceId)
 {
  body.Children.Clear(); body.Children.Add(T("Java 管理", 28, true)); var instance = library?.Items.FirstOrDefault(item => item.Id == instanceId) ?? library?.Selected;
  var status = T("启动时会按游戏要求检测并选择 Java，缺少时自动安装。", 13); body.Children.Add(status);
  var rows = S(); body.Children.Add(rows); var scan = B("扫描本机 Java", () => { }, true); var tools=new WrapPanel();body.Children.Add(tools);tools.Children.Add(scan);
  scan.Click += async (_, _) =>
  {
   scan.IsEnabled = false; rows.Children.Clear();
   try
   {
    var found = await Task.Run(() => RoomJavaDiscovery.FindInstalled(null, CancellationToken.None, RoomJavaDownload.CacheRoot(data)));
    foreach (var item in found)
    {
     try { var actual = await RoomJavaProbe.ReadAsync(item.Executable, CancellationToken.None); rows.Children.Add(T($"Java {actual.Version} · {item.Executable}", 13)); }
     catch (Exception ex) when (ex is IOException or TimeoutException or System.ComponentModel.Win32Exception) { rows.Children.Add(T("无法运行 · " + item.Executable, 12)); }
    }
    if (found.Count == 0) rows.Children.Add(T("未发现本机 Java，启动游戏时将自动安装。", 14));
   }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = ex.Message; }
   finally { scan.IsEnabled = true; }
  };
  tools.Children.Add(B("全局 Java 与内存设置", () => PopulateSavedLaunchSettings(body)));
  if (instance is not null) tools.Children.Add(B("为当前实例指定 Java", () => PopulateSavedLaunchSettings(body, instance)));
  scan.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
 }

 void PopulateSavedNetworkSettings(StackPanel body)
 {
  body.Children.Clear(); body.Children.Add(T("下载与网络", 28, true)); var options = LauncherSettings.Load(data);
  var mode = new ComboBox { ItemsSource = new[] { "自动选择并切换", "镜像优先", "官方源优先" }, SelectedIndex = options.DownloadMode switch { "Mirror" => 1, "Official" => 2, _ => 0 }, Style = (Style)FindResource("PreviewCombo") };
  body.Children.Add(GlobalGameField("游戏下载源", mode)); var count = new TextBox { Text = options.DownloadParallel.ToString(), Height = 34 }; body.Children.Add(GlobalGameField("并发下载数（2–32）", count));
  var status = T("设置对新发起的下载任务生效。", 13); body.Children.Add(status);
  var networkSave=B("保存网络设置", () =>
  {
   try
   {
    if (!int.TryParse(count.Text, out var parallel)) throw new InvalidDataException("并发数需为整数。");
    LauncherSettings.Save(data, options with { DownloadMode = mode.SelectedIndex switch { 1 => "Mirror", 2 => "Official", _ => "Auto" }, DownloadParallel = parallel });
    status.Text = "网络设置已保存。";
   }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = ex.Message; }
  }, true);networkSave.HorizontalAlignment=HorizontalAlignment.Left;body.Children.Add(networkSave);
 }
}
