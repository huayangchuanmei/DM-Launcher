using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowModrinthVersions(StackPanel body, CommunityResource project, string category, string? gameVersion, string? loader, Button opener, GameInstance? resourceContext=null)
 {
  var previous=body.Children.OfType<UIElement>().Select(x=>(element:x,visibility:x.Visibility)).ToArray();foreach(var item in previous)item.element.Visibility=Visibility.Collapsed;
  var details=S();body.Children.Add(details);
  var back=B("← 返回搜索结果",()=>{body.Children.Remove(details);foreach(var item in previous)item.element.Visibility=item.visibility;opener.Focus();});details.Children.Add(back);
  var identity=S();var identityHeader=new DockPanel();var projectIcon=ResourceProjectIcon(project);DockPanel.SetDock(projectIcon,Dock.Left);identityHeader.Children.Add(projectIcon);identityHeader.Children.Add(identity);identity.Children.Add(T(project.Title,24,true));identity.Children.Add(T(project.Description,13));identity.Children.Add(T(project.Author+" · "+project.Source,12));
  var projectMeta = T(ResourceMetadata(project.Downloads, project.Updated), 12); projectMeta.Foreground = System.Windows.Media.Brushes.Gray; identity.Children.Add(projectMeta);
  var links=new WrapPanel();links.Children.Add(B("转到 "+project.Source,()=>OpenResourceAddress(project.Address)));
  links.Children.Add(B("转到 MC 百科",()=>OpenResourceAddress(new Uri("https://www.mcmod.cn/s?key="+Uri.EscapeDataString(project.Title)))));
  links.Children.Add(B("复制名称",()=>{try{Clipboard.SetText(project.Title);Status.Text="名称已复制。";}catch(System.Runtime.InteropServices.COMException){Status.Text="剪贴板暂不可用，请重试。";}}));identity.Children.Add(links);details.Children.Add(JavaPreviewPanel(identityHeader,14));
  var status=T("正在读取全部资源版本…",13);details.Children.Add(status);
  var filters=new WrapPanel();details.Children.Add(JavaPreviewPanel(filters,10));var groups=S();details.Children.Add(groups);var selectedFiles=S();details.Children.Add(selectedFiles);
  IReadOnlyList<CommunityVersion> available=[];var family="全部";CancellationTokenSource? active=null;
  details.Unloaded+=(_,_)=>active?.Cancel();
  void SelectVersion(CommunityVersion version)
  {
   selectedFiles.Children.Clear();selectedFiles.Children.Add(T(version.Number,20,true));
   selectedFiles.Children.Add(T($"{string.Join(" / ", version.Loaders)} · {string.Join(" / ", version.GameVersions)} · {version.Channel} · {ResourceMetadata(version.Downloads, version.Updated)}", 12));
   var target=AddCommunityInstallTarget(selectedFiles,category,version);
   foreach(var file in version.Files)selectedFiles.Children.Add(CommunityFileRow(file,category,version,file==version.Files.FirstOrDefault()?target:null));
   if (version.RequiredDependencies > 0 || version.OptionalDependencies > 0)
    selectedFiles.Children.Add(T($"前置模组：必需 {version.RequiredDependencies} · 可选 {version.OptionalDependencies}", 13, true));
   AddDependencyReview(selectedFiles, category, version);
   selectedFiles.BringIntoView();
  }
  void Render()
  {
   groups.Children.Clear();selectedFiles.Children.Clear();
   foreach(var group in ResourceVersionGroups.Build(available).Where(x=>family=="全部"||ResourceVersionGroups.Family(x.Game)==family))
   {
    var rows=S();var expand=new Expander{Header=group.Loader+" "+group.Game+(group.Channel=="正式版"?"":" · "+group.Channel)+$"（{group.Versions.Count}）",Content=rows,FontSize=16};
    var populated=false;expand.Expanded+=(_,_)=>
    {
     if(populated)return;populated=true;
     var prerequisites=S();
     var required=group.Versions.SelectMany(v=>v.Dependencies).Where(d=>d.Type=="required").DistinctBy(d=>d.ProjectId??d.VersionId).ToArray();
     if(required.Length>0){rows.Children.Add(T("前置资源",15,true));rows.Children.Add(prerequisites);}
     foreach(var dependency in required)LoadPrerequisite(dependency,prerequisites);
     rows.Children.Add(T("版本列表",15,true));
     foreach(var entry in group.Versions)
     {
      var row=new Grid { MinHeight=78, Margin=new Thickness(0,2,0,2) }; row.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(52) }); row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
      row.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto }); row.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
      var options=B("安装选项",()=>SelectVersion(entry)); Grid.SetColumn(options,2); row.Children.Add(options);
      var info=S(); info.Children.Add(T($"{(entry.Loaders.Count > 0 ? string.Join(" / ", entry.Loaders) : "未知加载器")} · {(entry.GameVersions.Count > 0 ? string.Join(" / ", entry.GameVersions) : "未知版本")}", 12));
      info.Children.Add(T(ResourceMetadata(entry.Downloads, entry.Updated) + (entry.RequiredDependencies > 0 ? $" · 前置 {entry.RequiredDependencies}" : ""), 12));
      var marker = CubeIcon(30, entry.Channel=="正式" ? System.Windows.Media.Brushes.SteelBlue : System.Windows.Media.Brushes.DarkOrange); marker.HorizontalAlignment=HorizontalAlignment.Center; marker.VerticalAlignment=VerticalAlignment.Center; Grid.SetColumn(marker,0); row.Children.Add(marker);
      var download=B(entry.DisplayName??entry.Number,()=>{if(entry.Files.FirstOrDefault() is {} file){if(category=="Mod" && resourceContext is not null)InstallContextMod(entry,file,resourceContext);else DownloadCommunityFileAs(file,category,resourceContext);}});download.HorizontalContentAlignment=HorizontalAlignment.Left;download.ToolTip=string.Join("\n",entry.Files.Select(x=>x.Name));
      Grid.SetColumn(download,1); row.Children.Add(download); Grid.SetColumn(info,1); Grid.SetRow(info,1); row.Children.Add(info); rows.Children.Add(row);
     }
    };groups.Children.Add(JavaPreviewPanel(expand,10));
   }
  }
  async void LoadPrerequisite(CommunityDependency dependency,StackPanel target)
  {
   var pending=T("正在读取前置资源…",12);target.Children.Add(pending);
   try
   {
    var resource=await CommunityResourceSearch.DependencyProjectAsync(dependency,CancellationToken.None);
    target.Children.Remove(pending);
    target.Children.Add(ResourceResultRow(resource,button=>ShowModrinthVersions(body,resource,"Mod",gameVersion,loader,button,resourceContext)));
   }
   catch(Exception ex) when(ex is IOException or HttpRequestException or JsonException or OperationCanceledException)
   {pending.Text="前置资源读取失败，请刷新版本重试。";}
  }
  async void Load()
  {
   if(active is not null)return;using var operation=new CancellationTokenSource();active=operation;
   try
   {
    available=await(project.Source=="CurseForge"?CurseForgeApi.Versions(project,resourceContext is null?null:gameVersion,resourceContext is null?null:loader,operation.Token):CommunityResourceSearch.ModrinthVersionsAsync(project,resourceContext is null?null:gameVersion,resourceContext is null?null:loader,operation.Token));
    if(operation.IsCancellationRequested)return;
    status.Text=available.Count==0?"没有可直接下载的版本，可查看原站。":$"共 {available.Count} 个版本；点击版本下载，或选择安装选项。";
    filters.Children.Clear();foreach(var name in new[]{"全部"}.Concat(ResourceVersionGroups.Build(available).Select(x=>ResourceVersionGroups.Family(x.Game)).Distinct()))
    {var chosen=name;filters.Children.Add(B(chosen,()=>{family=chosen;foreach(var button in filters.Children.OfType<Button>()){var selected=Equals(button.Content,chosen);button.Background=selected?blue:System.Windows.Media.Brushes.Transparent;button.Foreground=selected?System.Windows.Media.Brushes.White:blue;}Render();},chosen=="全部"));}Render();
   }catch(OperationCanceledException) when(operation.IsCancellationRequested){}
   catch(Exception ex) when(ex is IOException or HttpRequestException or JsonException or OperationCanceledException){status.Text="版本读取失败，可刷新重试："+ex.Message;}
   finally{active=null;}
  }
  links.Children.Add(B("刷新版本",Load));Load();back.BringIntoView();
 }

 async void InstallContextMod(CommunityVersion version,CommunityVersionFile file,GameInstance instance)
 {
  using var operation=new CancellationTokenSource();using var task=DownloadTasks.Start(data,"安装 "+file.Name,operation);
  try
  {
   var progress=new Progress<string>(message=>{task.Report(message);Status.Text=message;});
   await CommunityInstallFlow.InstallAsync(data,"Mod",version,file,instance,null,progress,operation.Token);
   task.Complete(InstancePaths.Game(instance));Status.Text="已安装到 "+instance.Name+" 的 mods 文件夹。";
  }
  catch(Exception ex) when(ex is IOException or HttpRequestException or UnauthorizedAccessException or OperationCanceledException or JsonException){task.Fail(ex);Status.Text="安装未完成："+ex.Message;}
 }

 async void DownloadCommunityFileAs(CommunityVersionFile file,string category,GameInstance? resourceContext=null)
 {
  var picker=new Microsoft.Win32.SaveFileDialog{FileName=file.Name,Filter="资源文件|*"+Path.GetExtension(file.Name),AddExtension=true};
  try
  {
   if((resourceContext??library?.Selected) is {} selected && category!="整合包")
   {var root=InstancePaths.Game(selected);var folder=Path.Combine(root,category switch{"Mod"=>"mods","光影包"=>"shaderpacks",_=>"resourcepacks"});if(Directory.Exists(folder))picker.InitialDirectory=folder;}
   if(picker.ShowDialog(this)!=true)return;
   using var operation=new CancellationTokenSource();using var task=DownloadTasks.Start(data,"下载 "+file.Name,operation);
   try{var cached=await CommunityResourceDownload.SaveAsync(data,file,operation.Token);operation.Token.ThrowIfCancellationRequested();await CommunityResourceDownload.ExportAsync(cached,picker.FileName,operation.Token);task.Complete(Path.GetDirectoryName(picker.FileName));ShowDownloadComplete(file.Name,picker.FileName);}
   catch(Exception ex) when(ex is IOException or HttpRequestException or UnauthorizedAccessException or OperationCanceledException or TimeoutException){task.Fail(ex);Status.Text="下载未完成："+ex.Message;}
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Status.Text=ex.Message;}
 }

 void AddDependencyReview(StackPanel panel, string category, CommunityVersion version)
 {
  var content = S();
  var rows = S();
  ComboBox? dependencyTarget = null;
  void Render(IEnumerable<CommunityDependencyCheck> checks)
  {
   rows.Children.Clear();
   foreach (var check in checks)
   {
    var row = new DockPanel();
    var dependencyIcon = CubeIcon(26, System.Windows.Media.Brushes.SteelBlue);
    dependencyIcon.Margin = new Thickness(4, 0, 10, 0);
    DockPanel.SetDock(dependencyIcon, Dock.Left);
    row.Children.Add(dependencyIcon);
    if (check.Dependency.ProjectAddress is { } address)
    {
     var open = B("查看依赖原站", () => OpenResourceAddress(address));
     DockPanel.SetDock(open, Dock.Right);
     row.Children.Add(open);
    }
    var label = T($"{check.Dependency.Label} · {check.Name} · {check.Status}", 13);
    label.Margin = new Thickness(0);
    label.VerticalAlignment = VerticalAlignment.Center;
    row.Children.Add(label);
    rows.Children.Add(JavaPreviewPanel(row, 7));
    if (check.Download is { } file)
     rows.Children.Add(CommunityFileRow(file, category, check.InstallVersion ?? version,
      check.InstallVersion is null ? null : dependencyTarget, followTargetSelection: false));
   }
  }
  void RenderDeclarations() => Render(version.Dependencies.Select(item =>
   new CommunityDependencyCheck(item, item.FileName ?? item.ProjectId ?? item.VersionId ?? "未命名依赖",
    item.Type == "embedded" ? "已包含在发布文件中" : item.VersionId is null ? "未指定版本" : "待核对指定版本")));
  RenderDeclarations();
  var instances = (library?.Items ?? []).Where(instance =>
   version.GameVersions.Contains(instance.Version, StringComparer.OrdinalIgnoreCase)
   && version.Loaders.Contains(instance.Loader, StringComparer.OrdinalIgnoreCase)
   && Directory.Exists(instance.GameDirectory)).ToArray();
  if (category == "Mod" && instances.Length > 0 && version.Dependencies.Any(item => item.VersionId is not null && item.Type != "embedded"))
  {
   var picker = new ComboBox { Style = (Style)FindResource("PreviewCombo"), Width = 270, Margin = new Thickness(0, 0, 8, 0) };
   dependencyTarget = picker;
   AutomationProperties.SetName(picker, "依赖核对实例");
   foreach (var instance in instances)
    picker.Items.Add(new ComboBoxItem { Content = $"{instance.Name} · {instance.Version}", Tag = instance, ToolTip = instance.GameDirectory });
   picker.SelectedIndex = 0;
   var actions = new WrapPanel();
   actions.Children.Add(picker);
   var check = B("核对指定依赖", () => { });
   actions.Children.Add(check);
   content.Children.Add(actions);
   var feedback = T("仅核对当前版本直接声明的依赖，文件保持原样。", 12);
   content.Children.Add(feedback);
   CancellationTokenSource? active = null;
   content.Unloaded += (_, _) => active?.Cancel();
   picker.SelectionChanged += (_, _) =>
   {
    RenderDeclarations();
    feedback.Text = "已更换核对实例。";
   };
   check.Click += async (_, _) =>
   {
    if (active is not null || !picker.IsEnabled || (picker.SelectedItem as ComboBoxItem)?.Tag is not GameInstance target) return;
    using var operation = new CancellationTokenSource();
    active = operation;
    check.IsEnabled = picker.IsEnabled = false;
    feedback.Text = "正在读取指定版本并校验本机文件…";
    try
    {
     var result = await CommunityResourceSearch.CheckModrinthDependenciesAsync(version.Dependencies, target, operation.Token);
     if (operation.IsCancellationRequested) return;
     Render(result);
     var downloadable = result.Count(item => item.Download is not null);
     feedback.Text = downloadable == 0 ? "已核对当前版本声明的直接依赖。"
      : $"有 {downloadable} 项缺失的指定依赖可下载。符合条件的文件可安装到核对实例。";
    }
    catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException or JsonException
     or InvalidDataException or OperationCanceledException)
    { if (!operation.IsCancellationRequested) feedback.Text = "暂时无法核对依赖，可重试。"; }
    finally { active = null; check.IsEnabled = picker.IsEnabled = true; }
   };
  }
  content.Children.Add(new ScrollViewer { Content = rows, MaxHeight = 240, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
  var review = new Expander { Header = "查看依赖明细", Content = content };
  panel.Children.Add(JavaPreviewPanel(review, 8));
 }

 ComboBox? AddCommunityInstallTarget(StackPanel panel, string category, CommunityVersion version)
 {
  if (!CommunityResourceInstall.SupportsCategory(category) || version.Files.FirstOrDefault() is not { } file) return null;
  var instances = library?.Items ?? [];
  var compatible = instances.Where(instance => CommunityResourceInstall.CanInstall(category, version with { RequiredDependencies = 0, IncompatibleDependencies = 0 }, file, instance)).ToArray();
  if (compatible.Length == 0)
  {
   panel.Children.Add(T("没有匹配的本机实例，可先下载文件。", 12));
   return null;
  }
  panel.Children.Add(T("选择安装实例", 15, true));
  var picker = new ComboBox { Style = (Style)FindResource("PreviewCombo"), HorizontalAlignment = HorizontalAlignment.Left,
   MinWidth = 250, MaxWidth = 460, Margin = new Thickness(0, 0, 0, 8) };
  AutomationProperties.SetName(picker, "资源安装实例");
  foreach (var instance in compatible)
   picker.Items.Add(new ComboBoxItem { Content = $"{instance.Name} · {instance.Version} · {instance.Loader}", Tag = instance });
  panel.Children.Add(picker);
  var path = T("安装前请选定实例。", 12);
  path.TextWrapping = TextWrapping.NoWrap;
  path.TextTrimming = TextTrimming.CharacterEllipsis;
  panel.Children.Add(path);
  picker.SelectionChanged += (_, _) =>
  {
   if ((picker.SelectedItem as ComboBoxItem)?.Tag is not GameInstance instance) return;
   var shared = instances.Count(other => string.Equals(other.GameDirectory, instance.GameDirectory, StringComparison.OrdinalIgnoreCase)) > 1;
   path.Text = (shared ? "多个实例共用此游戏目录 · " : "游戏目录 · ") + instance.GameDirectory;
   path.ToolTip = path.Text;
  };
  if (category == "数据包")
  {
   var worlds = new ComboBox { Style = (Style)FindResource("PreviewCombo"), MinWidth = 250,
    DisplayMemberPath = nameof(LocalWorldFolder.Name), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
   AutomationProperties.SetName(worlds, "数据包安装世界");
   picker.Tag = worlds;
   panel.Children.Add(T("选择目标世界", 14, true));
   panel.Children.Add(worlds);
   picker.SelectionChanged += (_, _) =>
   {
    worlds.ItemsSource = (picker.SelectedItem as ComboBoxItem)?.Tag is GameInstance chosen
     ? LocalWorldCatalog.Read(InstancePaths.Game(chosen)) : [];
    if (worlds.Items.Count > 0) worlds.SelectedIndex = 0;
   };
  }
  picker.SelectedIndex = Array.FindIndex(compatible, instance => instance.Id == library?.Selected?.Id);
  if (picker.SelectedIndex < 0 && picker.Items.Count > 0) picker.SelectedIndex = 0;
  return picker;
 }

 Border CommunityFileRow(CommunityVersionFile file, string category, CommunityVersion version, ComboBox? target, bool followTargetSelection = true)
 {
  var panel = S();
  panel.Children.Add(T($"{file.Name} · {file.Size / (1024d * 1024):0.##} MB", 14, true));
  var state = T("文件下载后将校验完整性。", 12);
  panel.Children.Add(state);
  var buttons = new WrapPanel();
  panel.Children.Add(buttons);
  CancellationTokenSource? active = null;
  var save = B("下载文件…", () => { });
  var install = B(category == "整合包" ? "下载并创建整合包实例" : "下载并安装", () => { }, true);
  var cancel = B("取消", () => active?.Cancel());
  cancel.Visibility = Visibility.Collapsed;
  if (target is not null || category == "整合包") buttons.Children.Add(install);
  buttons.Children.Add(save); buttons.Children.Add(cancel);
  buttons.Children.Add(B("查看原始文件", () => OpenResourceAddress(file.Address)));
  async Task Run(bool apply)
  {
   if (active is not null) return;
   var chosen = (target?.SelectedItem as ComboBoxItem)?.Tag as GameInstance;
   var world = ((target?.Tag as ComboBox)?.SelectedItem as LocalWorldFolder)?.Directory;
   if (apply && category != "整合包" && chosen is null) { state.Text = "请选择安装实例。"; return; }
   if (apply && category == "数据包" && world is null) { state.Text = "请选择一个已有世界。"; return; }
   using var operation = new CancellationTokenSource(); active = operation;
   using var task = DownloadTasks.Start(data, (apply ? "安装 " : "下载 ") + file.Name, operation);
   install.IsEnabled = save.IsEnabled = false; cancel.Visibility = Visibility.Visible;
   if (target is not null) target.IsEnabled = false;
   var progress = new Progress<string>(message => { task.Report(message); if (!operation.IsCancellationRequested) state.Text = message; });
   try
   {
    if (apply && category == "整合包")
    {
     state.Text = "正在下载整合包…";
     var saved = await CommunityResourceDownload.SaveAsync(data, file, operation.Token);
     var imported = await ModpackInstaller.InstallAsync(data, saved, progress, operation.Token);
     library ??= new InstanceLibrary(Path.Combine(data, "instances.json"));
     library.Import(imported.GameDirectory);
     var item = library.Items.First(item => item.GameDirectory == imported.GameDirectory && item.VersionId == imported.VersionId);
     library.Rename(item.Id, imported.Name); library.Select(item.Id);
     state.Text = "整合包安装完成，已设为当前游戏。";
     task.Complete(imported.GameDirectory);ShowDownloadComplete(imported.Name,imported.GameDirectory);
    }
    else if (apply) { await CommunityInstallFlow.InstallAsync(data, category, version, file, chosen!, world, progress, operation.Token); task.Complete(InstancePaths.Game(chosen!));ShowDownloadComplete(file.Name,InstancePaths.Game(chosen!)); }
    else
    {
     state.Text = "正在下载并校验…";
     var saved = await CommunityResourceDownload.SaveAsync(data, file, operation.Token);
     state.Text = "已保存：" + saved;
     task.Complete(Path.GetDirectoryName(saved));
    }
   }
   catch (OperationCanceledException ex) { task.Fail(ex); state.Text = "操作已取消，已校验的下载会保留。"; }
   catch (Exception ex) when (ex is IOException or HttpRequestException or UnauthorizedAccessException or InvalidDataException or TimeoutException or JsonException)
   { task.Fail(ex); state.Text = "操作失败：" + ex.Message; }
   finally { active = null; install.IsEnabled = save.IsEnabled = true; cancel.Visibility = Visibility.Collapsed; if (target is not null) target.IsEnabled = true; }
  }
  save.Click += (_, _) => DownloadCommunityFileAs(file,category);
  install.Click += async (_, _) => await Run(true);
  buttons.Children.Add(B("查看下载进度", () => Show("下载")));
  return JavaPreviewPanel(panel, 9);
 }
}
