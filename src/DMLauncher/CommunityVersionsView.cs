using System.Windows.Media;
using System.Windows.Media.Imaging;
﻿using System.IO;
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
  var workspaceGrid=workspacePage?.Parent as Grid;
  var railWidth=workspaceGrid?.ColumnDefinitions[0].Width;
  if(workspaceGrid!=null)workspaceGrid.ColumnDefinitions[0].Width=new GridLength(0);
  void RestoreRail(){if(workspaceGrid!=null&&railWidth.HasValue)workspaceGrid.ColumnDefinitions[0].Width=railWidth.Value;}
  var previous=body.Children.OfType<UIElement>().Select(x=>(element:x,visibility:x.Visibility)).ToArray();foreach(var item in previous)item.element.Visibility=Visibility.Collapsed;
  var details=S();body.Children.Add(details);
  var top=new DockPanel();details.Children.Add(top);
  var back=Quiet("←  返回搜索结果",()=>{RestoreRail();body.Children.Remove(details);foreach(var item in previous)item.element.Visibility=item.visibility;opener.Focus();});
  back.HorizontalAlignment=HorizontalAlignment.Left;
  var compare=resourceContext??library?.Selected;
  var picker=new ComboBox{MaxWidth=290,Height=30,VerticalAlignment=VerticalAlignment.Center,DisplayMemberPath="Name",ToolTip="按实例筛选适用版本"};
  AutomationProperties.SetName(picker,"当前实例");
  picker.ItemsSource=library?.Items;picker.SelectedItem=compare;picker.IsEnabled=resourceContext==null;
  if(compare!=null){DockPanel.SetDock(picker,Dock.Right);top.Children.Add(picker);}
  top.Children.Add(back);
  var identity=S();var identityHeader=new DockPanel{Margin=new Thickness(8,8,8,8)};
  var links=new ContextMenu();var more=Quiet("•••",()=>{});
  more.ToolTip="资源操作";more.VerticalAlignment=VerticalAlignment.Top;
  more.Click+=(_,_)=>{links.PlacementTarget=more;links.IsOpen=true;};
  DockPanel.SetDock(more,Dock.Right);identityHeader.Children.Add(more);
  var projectIcon=ResourceProjectIcon(project,category);DockPanel.SetDock(projectIcon,Dock.Left);identityHeader.Children.Add(projectIcon);
  identityHeader.Children.Add(identity);
  void Line(string value,int size,bool bold=false){
   var line=T(value,size,bold);line.Margin=new Thickness(0,0,0,3);line.TextWrapping=TextWrapping.NoWrap;
   line.TextTrimming=TextTrimming.CharacterEllipsis;line.ToolTip=value;identity.Children.Add(line);
  }
  Line(category=="Mod"?ModTitles.Display(project.Title):project.Title,18,true);Line(project.Description,12);
  Line(string.Join("   ·   ",new[]{project.Author,project.Source,ResourceMetadata(project.Downloads,project.Updated)}.Where(x=>!string.IsNullOrWhiteSpace(x))),13);
  var banner=ResourceSurface(identityHeader);
  var art=category switch{"光影包"=>"mountains-at-dusk","整合包"=>"first-night-camp","Mod"=>"green-mountains-morning",_=>"spring-garden-expedition"};
  var imagePath=Path.Combine(AppContext.BaseDirectory,"assets","themes",art+"-v1.png");
  if(File.Exists(imagePath)){
   var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.DecodePixelWidth=1000;bitmap.UriSource=new Uri(imagePath);bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.EndInit();
   banner.Background=new ImageBrush(bitmap){Stretch=Stretch.UniformToFill};
   var fade=new LinearGradientBrush(Colors.White,Color.FromArgb(38,255,255,255),0d);
   fade.GradientStops.Add(new GradientStop(Color.FromArgb(248,255,255,255),.56));
   banner.Child=null;
   var mask=new Border{Background=fade,Child=identityHeader,CornerRadius=new CornerRadius(11)};
   banner.Padding=new Thickness(0);banner.Child=mask;
   identityHeader.Margin=new Thickness(17,13,17,13);more.Background=Brushes.White;
   banner.SizeChanged+=(_,_)=>identity.MaxWidth=Math.Max(160,banner.ActualWidth*.58-65);
   identity.HorizontalAlignment=HorizontalAlignment.Left;
  }
  details.Children.Add(banner);
  void Link(string name,Action action){var item=new MenuItem{Header=name};item.Click+=(_,_)=>action();links.Items.Add(item);}
  Link("转到 "+project.Source,()=>OpenResourceAddress(project.Address));
  Link("转到 MC 百科",()=>OpenResourceAddress(new Uri("https://www.mcmod.cn/s?key="+Uri.EscapeDataString(project.Title))));
  Link("复制名称",()=>{try{Clipboard.SetText(project.Title);Status.Text="名称已复制。";}catch(System.Runtime.InteropServices.COMException){Status.Text="剪贴板暂不可用，请重试。";}});
  var directLinks=new WrapPanel{Margin=new Thickness(4,8,0,8)};details.Children.Add(directLinks);
  directLinks.Children.Add(B("转到 "+project.Source,()=>OpenResourceAddress(project.Address)));
  directLinks.Children.Add(B("搜索 MC 百科",()=>OpenResourceAddress(new Uri("https://www.mcmod.cn/s?key="+Uri.EscapeDataString(project.Title)))));
  directLinks.Children.Add(B("复制名称",()=>{try{Clipboard.SetText(project.Title);}catch(System.Runtime.InteropServices.COMException){Status.Text="剪贴板暂不可用，请重试。";}}));
  var status=T("正在读取全部资源版本…",13);details.Children.Add(status);
  var bar=new DockPanel{Margin=new Thickness(0,3,0,6)};details.Children.Add(bar);
  var density=Quiet(compactResources?"标准视图":"紧凑视图",()=>{});DockPanel.SetDock(density,Dock.Right);bar.Children.Add(density);
  var filters=new WrapPanel();bar.Children.Add(filters);var groups=S();details.Children.Add(groups);
  var selectedFiles=S();
  IReadOnlyList<CommunityVersion> available=[];var family="全部";CancellationTokenSource? active=null;
  density.Click+=(_,_)=>{compactResources=!compactResources;density.Content=compactResources?"标准视图":"紧凑视图";Render();};
  picker.SelectionChanged+=(_,_)=>{compare=picker.SelectedItem as GameInstance;Render();};
  details.Unloaded+=(_,_)=>active?.Cancel();
  void SelectVersion(CommunityVersion version)
  {
   selectedFiles.Children.Clear();selectedFiles.Margin=new Thickness(38,4,8,8);
   selectedFiles.Children.Add(T($"{string.Join(" / ", version.Loaders)} · {string.Join(" / ", version.GameVersions)} · {version.Channel} · {ResourceMetadata(version.Downloads, version.Updated)}", 12));
   var target=AddCommunityInstallTarget(selectedFiles,category,version,compare);
   foreach(var file in version.Files)selectedFiles.Children.Add(CommunityFileRow(file,category,version,file==version.Files.FirstOrDefault()?target:null));
   if (version.RequiredDependencies > 0 || version.OptionalDependencies > 0)
    selectedFiles.Children.Add(T($"前置模组：必需 {version.RequiredDependencies} · 可选 {version.OptionalDependencies}", 13, true));
   AddDependencyReview(selectedFiles, category, version);
   var related=S();selectedFiles.Children.Add(related);
   foreach(var dependency in version.Dependencies.Where(d=>d.Type=="required").DistinctBy(d=>d.ProjectId??d.VersionId))LoadPrerequisite(dependency,related);
   Reveal(selectedFiles);
  }
  void Render()
  {
   groups.Children.Clear();
   var visible=available.Where(v=>family=="全部"||v.GameVersions.Any(g=>ResourceVersionGroups.Family(g)==family)).ToArray();
   bool Matches(CommunityVersion v)=>compare!=null && v.GameVersions.Contains(compare.Version)
    && (category is not ("Mod" or "整合包") || v.Loaders.Contains(compare.Loader.Split(' ')[0],StringComparer.OrdinalIgnoreCase));
   var matched=visible.Where(Matches).ToArray();
   status.Text=visible.Length==0?"未找到可下载版本。":$"共 {visible.Length} 个发行版本";
   status.Margin=new Thickness(5,2,0,0);
   void Group(string label,CommunityVersion[] entries,bool open,string? platform=null){
    if(entries.Length==0)return;
    var rows=S();var populated=false;
    var header=Quiet("",()=>{});header.HorizontalContentAlignment=HorizontalAlignment.Left;
    var groupPanel=S();groupPanel.Children.Add(header);groupPanel.Children.Add(rows);var groupCard=ResourceSurface(groupPanel);groupCard.Margin=new Thickness(0,5,0,5);groups.Children.Add(groupCard);
    void Toggle(bool animate){
     var caption=new StackPanel{Orientation=Orientation.Horizontal};
     var heading=T(label+"   ·   "+entries.Length+" 个版本"+(open?"   ⌄":"   ›"),15,true);
     heading.Margin=new Thickness(0);caption.Children.Add(heading);
     header.Content=caption;AutomationProperties.SetName(header,label+" "+entries.Length);
     if(!animate)rows.Visibility=open?Visibility.Visible:Visibility.Collapsed;
     if(!open||populated){if(animate)FoldRows(rows,open);return;}
     populated=true;
     int cursor=0;
     void Batch(){
      int end=Math.Min(cursor+40,entries.Length);
      for(;cursor<end;cursor++){
       var entry=entries[cursor];var inline=S();
       void Options(){
        var closing=inline.Children.Count>0;
        if(selectedFiles.Parent is Panel old)old.Children.Remove(selectedFiles);
        if(closing)return;
        inline.Children.Add(selectedFiles);SelectVersion(entry);
       }
       var row=new DockPanel{MinHeight=compactResources?42:56,Margin=new Thickness(20,2,12,2)};
       var stage=ResourceVersionGroups.Stage(entry.Channel);
       var glyph=new TextBlock{Text=stage switch{"正式版"=>"⊙","测试版"=>"◌",_=>"✧"},FontSize=20,Width=30,VerticalAlignment=VerticalAlignment.Center,Foreground=stage switch{"正式版"=>Brushes.MediumPurple,"测试版"=>Brushes.Teal,_=>Brushes.DarkOrange},ToolTip=stage};
       DockPanel.SetDock(glyph,Dock.Left);row.Children.Add(glyph);
       var download=Quiet(category=="整合包"?"创建实例":"↓  下载",()=>{
        if(category=="整合包"||entry.Files.Count!=1){Options();return;}
        if(category=="Mod"&&resourceContext!=null)InstallContextMod(entry,entry.Files[0],resourceContext);
        else DownloadCommunityFileAs(entry.Files[0],category,resourceContext);
       });
       download.ToolTip=category=="整合包"?"选择安装文件":string.Join("\n",entry.Files.Select(x=>x.Name));
       DockPanel.SetDock(download,Dock.Right);row.Children.Add(download);
       if(entry.Files.FirstOrDefault() is {} file){
        var meta=T($"{entry.Updated:yyyy-MM-dd}      {file.Size/1048576d:0.##} MB",12);
        meta.VerticalAlignment=VerticalAlignment.Center;meta.Margin=new Thickness(4,0,9,0);meta.Opacity=.62;
        DockPanel.SetDock(meta,Dock.Right);row.Children.Add(meta);
       }
       var name=entry.DisplayName??entry.Number;
       var text=S();var title=T(name,14,true);title.Margin=new Thickness(0,0,0,3);title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;
       text.Children.Add(title);
       var games=entry.GameVersions;
       var summary=string.Join(" / ",entry.Loaders.Take(3))+" · "+(games.Count>2?$"{games.Count} 个游戏版本":string.Join(" / ",games))+" · "+stage;
       var sub=T(summary,12);sub.Opacity=.62;sub.Margin=new Thickness(0);sub.TextWrapping=TextWrapping.NoWrap;sub.TextTrimming=TextTrimming.CharacterEllipsis;
       text.Children.Add(sub);
       var options=Quiet(name,Options);options.Content=text;options.HorizontalContentAlignment=HorizontalAlignment.Stretch;
       options.Padding=new Thickness(2,compactResources?0:3,2,compactResources?0:3);options.ToolTip=name+" · 点击查看安装选项与依赖";
       AutomationProperties.SetName(options,name+" 安装选项");row.Children.Add(options);
       var surface=SoftRow(row);
       download.Foreground=blue;
       surface.MouseEnter+=(_,_)=>{download.Background=blue;download.Foreground=Brushes.White;};
       surface.MouseLeave+=(_,_)=>{download.Background=Brushes.Transparent;download.Foreground=blue;};
       surface.MouseLeftButtonUp+=(_,e)=>{if(!e.Handled)Options();};
       rows.Children.Add(surface);rows.Children.Add(inline);
      }
      if(cursor<entries.Length){
       Button? moreRows=null;moreRows=Quiet("显示后续版本",()=>{rows.Children.Remove(moreRows!);Batch();});rows.Children.Add(moreRows);
      }
     }
     Batch();if(animate)FoldRows(rows,true);
    }
    header.Click+=(_,_)=>{open=!open;Toggle(true);};Toggle(false);
   }
   if(category is "Mod" or "整合包"){
    var currentLoader=compare?.Loader.Split(' ')[0];
    
    foreach(var group in ResourceVersionGroups.ByLoader(visible,family,compare?.Version,currentLoader)){
     bool current=group.Game==compare?.Version&&string.Equals(group.Loader,currentLoader,StringComparison.OrdinalIgnoreCase);
     Group(group.Loader+"   "+group.Game+(current?"   · 当前实例":""),group.Versions.ToArray(),false,group.Loader);

    }
    return;
   }
   Group("匹配当前游戏版本",matched,false);
   Group(compare==null?"发行版本":"其他版本",visible.Where(x=>!Matches(x)).ToArray(),false);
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
  async void Load(bool refresh=false)
  {
   if(active is not null)return;using var operation=new CancellationTokenSource();active=operation;
   try
   {
    available=await versionLists.Read((project.Source,project.Address,project.ExternalId,resourceContext is not null,gameVersion,loader),refresh,()=>project.Source=="CurseForge"?CurseForgeApi.Versions(project,resourceContext is null?null:gameVersion,resourceContext is null?null:loader,operation.Token):CommunityResourceSearch.ModrinthVersionsAsync(project,resourceContext is null?null:gameVersion,resourceContext is null?null:loader,operation.Token),operation.Token);
    if(operation.IsCancellationRequested)return;
    if(category=="数据包" && project.Source!="CurseForge")
     available=available.Where(v=>v.Loaders.Contains("datapack",StringComparer.OrdinalIgnoreCase)).ToArray();
    available=available.DistinctBy(v=>!string.IsNullOrWhiteSpace(v.Id)?v.Id:string.Join("|",v.Files.Select(file=>file.Address.AbsoluteUri))+"|"+v.Number).ToArray();
    family="全部";filters.Children.Clear();foreach(var name in new[]{"全部"}.Concat(available.SelectMany(v=>v.GameVersions).Select(ResourceVersionGroups.Family).Distinct().OrderByDescending(x=>Version.TryParse(x,out var number)?number:new Version())))
    {var chosen=name;filters.Children.Add(Quiet(chosen,()=>{family=chosen;foreach(var button in filters.Children.OfType<Button>()){var selected=Equals(button.Content,chosen);button.Background=selected?blue:System.Windows.Media.Brushes.Transparent;button.Foreground=selected?System.Windows.Media.Brushes.White:blue;}Render();},chosen=="全部"));}Render();
   }catch(OperationCanceledException) when(operation.IsCancellationRequested){}
   catch(Exception ex) when(ex is IOException or HttpRequestException or JsonException or OperationCanceledException){status.Text="版本读取失败，可刷新重试："+ex.Message;}
   finally{active=null;}
  }
  Link("刷新版本",()=>Load(true));Load();back.BringIntoView();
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
  panel.Children.Add(review);
 }

 ComboBox? AddCommunityInstallTarget(StackPanel panel, string category, CommunityVersion version,GameInstance? preferred=null)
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
  picker.SelectedIndex = Array.FindIndex(compatible, instance => instance.Id == (preferred??library?.Selected)?.Id);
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
  var save = Quiet("下载文件…", () => { });
  var install = Quiet(category == "整合包" ? "下载并创建整合包实例" : "下载并安装", () => { }, true);
  var cancel = B("取消", () => active?.Cancel());
  cancel.Visibility = Visibility.Collapsed;
  if (target is not null || category == "整合包") buttons.Children.Add(install);
  buttons.Children.Add(save); buttons.Children.Add(cancel);
  buttons.Children.Add(Quiet("查看原始文件", () => OpenResourceAddress(file.Address)));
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
   async Task<string> SaveResource(){
    long bytes=0,last=0;
    task.Report($"正在连接 {file.Address.Host} · {file.Size/1048576d:F1} MB");
    return await CommunityResourceDownload.SaveAsync(data,file,operation.Token,n=>{
     bytes+=n;
     long now=Environment.TickCount64;
     if(now-last<350&&bytes<file.Size)return;
     last=now;
     task.Report($"下载 {file.Name} · {bytes/1048576d:F1} / {file.Size/1048576d:F1} MB");
    },retry:host=>task.Report("正在重试下载 · "+host));
   }
   try
   {
    if (apply && category == "整合包")
    {
     state.Text = "正在下载整合包…";
     var saved = await SaveResource();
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
     var saved = await SaveResource();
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
  buttons.Children.Add(Quiet("查看下载进度", () => Show("下载")));
  return ResourceSurface(panel);
 }
}
