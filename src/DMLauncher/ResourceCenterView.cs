using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateResourceCenter(StackPanel body,string category,bool emptyLayoutPreview=false,GameInstance? resourceContext=null)
 {
  if(resourceContext is not null)resourceContext=InstanceLibrary.ResolveMetadata(resourceContext);
  body.Children.Clear();body.Children.Add(JavaText("资源 / "+category,12));body.Children.Add(JavaText("资源中心",28,true));body.Children.Add(JavaText(emptyLayoutPreview?"空结果布局预览 · 此状态未发起真实查询。":"搜索、筛选并获取游戏资源，丰富你的游戏体验。",13));
  var search=new TextBox{Height=40,FontSize=16,MaxLength=256,Text=emptyLayoutPreview?"极地建筑工具":"",ToolTip="搜索资源关键词"};AutomationProperties.SetAutomationId(search,"ResourceSearchInput");var host=new Grid();host.Children.Add(search);var placeholder=new TextBlock{Text="搜索资源关键词",FontSize=15,Foreground=new SolidColorBrush(Color.FromRgb(111,130,154)),Margin=new Thickness(12,10,0,0),IsHitTestVisible=false,Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed};host.Children.Add(placeholder);var searchRow=new Grid{Margin=new Thickness(0,14,0,0)};searchRow.ColumnDefinitions.Add(new());searchRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});searchRow.Children.Add(host);var searchButton=B("搜索",()=>{},true);searchButton.Height=40;searchButton.Margin=new Thickness(10,0,0,0);Grid.SetColumn(searchButton,1);searchRow.Children.Add(searchButton);body.Children.Add(searchRow);
  var updatingVersionCatalog=false;var versions=new[]{"不限"}.Concat(officialGameCatalog is {} cachedCatalog?ResourceVersionGroups.GameChoices(cachedCatalog):Array.Empty<string>()).ToArray();var version=new ComboBox{ItemsSource=versions,SelectedIndex=emptyLayoutPreview&&versions.Length>1?1:0,IsEditable=true,IsTextSearchEnabled=true,Width=150,Height=34,Style=(Style)FindResource("PreviewCombo"),ToolTip="正式游戏版本；快照或其他版本可手动输入"};AutomationProperties.SetAutomationId(version,"ResourceVersionFilter");var applicable=category is "Mod" or "整合包";var loader=new ComboBox{ItemsSource=applicable?new[]{"不限","Fabric","Forge","NeoForge","原版"}:new[]{"不限"},SelectedIndex=emptyLayoutPreview&&applicable?1:0,IsEnabled=applicable,Width=120,Height=34,Style=(Style)FindResource("PreviewCombo"),ToolTip=applicable?"按加载器筛选，实际兼容性需查询":"此分类不使用加载器筛选"};AutomationProperties.SetAutomationId(loader,"ResourceLoaderFilter");var source=new ComboBox{ItemsSource=!CurseForgeApi.Available && CommunityResourceSearch.CurseForgeRelay() is null?new[]{"Modrinth"}:new[]{"全部","Modrinth","CurseForge"},SelectedIndex=0,Width=125,Height=34,Style=(Style)FindResource("PreviewCombo")};AutomationProperties.SetAutomationId(source,"ResourceSourceFilter");var filters=new Grid();for(var i=0;i<3;i++)filters.ColumnDefinitions.Add(new());filters.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var editors=new[]{version,loader,source};var names=new[]{"游戏版本","加载器","来源"};for(var i=0;i<3;i++){var group=new StackPanel{Orientation=Orientation.Horizontal};var label=JavaText(names[i],13,true);label.VerticalAlignment=VerticalAlignment.Center;label.Margin=new Thickness(0,0,8,0);group.Children.Add(label);group.Children.Add(editors[i]);Grid.SetColumn(group,i);filters.Children.Add(group);}var reset=B("重置条件",()=>{});reset.Margin=new Thickness(8,0,0,0);Grid.SetColumn(reset,3);filters.Children.Add(reset);body.Children.Add(JavaPreviewPanel(filters,10));
  var area=new StackPanel{Height=285,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,24,0,0)};var icon=new System.Windows.Shapes.Path{Data=Geometry.Parse("M28,2 A26,26 0 1 1 27.99,2 M47,47 L65,65"),Width=68,Height=68,Stretch=Stretch.Uniform,Stroke=new SolidColorBrush(Color.FromRgb(101,149,218)),StrokeThickness=4,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round};icon.HorizontalAlignment=HorizontalAlignment.Center;icon.Margin=new Thickness(0,12,0,12);area.Children.Add(icon);var title=JavaText("",26,true);title.HorizontalAlignment=HorizontalAlignment.Center;area.Children.Add(title);var description=JavaText("",14);description.HorizontalAlignment=HorizontalAlignment.Center;description.TextAlignment=TextAlignment.Center;description.Margin=new Thickness(0,10,0,18);area.Children.Add(description);var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};var clear=B("清除筛选",()=>{},true);actions.Children.Add(clear);actions.Children.Add(B("修改关键词",()=>{search.Focus();search.SelectAll();}));actions.Children.Add(B(category=="整合包"?"本地导入":"管理本地资源",()=>{if(category=="整合包")ShowPackImport();else ShowInstancePage(category switch{"Mod"=>"模组","光影包"=>"光影","数据包"=>"世界",_=>"资源包"});}));area.Children.Add(actions);body.Children.Add(area);var results=S();results.Visibility=Visibility.Collapsed;body.Children.Add(results);var status=JavaText("",12);status.Margin=new Thickness(0,12,0,0);body.Children.Add(status);
  var preferences = B("下载设置", () => Show("设置", "网络"));
  preferences.HorizontalAlignment = HorizontalAlignment.Right;
  preferences.Margin = new Thickness(0, 4, 0, 0);
  var tools = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };

  tools.Children.Add(preferences);
  body.Children.Add(tools);
  if(resourceContext is not null)
  {
   version.Text=resourceContext.Version;if(applicable&&loader.Items.Contains(resourceContext.Loader))loader.SelectedItem=resourceContext.Loader;
   body.Children.Insert(2,T("当前实例："+resourceContext.Name+" · "+resourceContext.Version+" · "+resourceContext.Loader,13));
  }
  var relay = CommunityResourceSearch.CurseForgeRelay();
  CancellationTokenSource? active = null;
  var searchMotion=new TranslateTransform();icon.RenderTransform=searchMotion;
  void AnimateSearch(bool running)
  {
   searchMotion.BeginAnimation(TranslateTransform.XProperty,null);
   searchMotion.BeginAnimation(TranslateTransform.YProperty,null);
   if(!running||!LauncherSettings.Active.InterfaceAnimation||LauncherSettings.Active.ReducedMotion)return;
   searchMotion.BeginAnimation(TranslateTransform.XProperty,new System.Windows.Media.Animation.DoubleAnimation(-12,12,TimeSpan.FromMilliseconds(650)){AutoReverse=true,RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever,EasingFunction=new System.Windows.Media.Animation.SineEase()});
   searchMotion.BeginAnimation(TranslateTransform.YProperty,new System.Windows.Media.Animation.DoubleAnimation(-3,4,TimeSpan.FromMilliseconds(430)){AutoReverse=true,RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever});
  }
  icon.Unloaded+=(_,_)=>AnimateSearch(false);
  status.Unloaded += (_, _) => active?.Cancel();

  void State(string heading, string note, string summary)
  {
   results.Visibility = Visibility.Collapsed;
   results.Children.Clear();
   area.Visibility = Visibility.Visible;
   title.Text = heading;
   description.Text = note;
   status.Text = summary;
   AnimateSearch(heading=="正在查询资源");
  }

  void ResetView()
  {
   active?.Cancel();
   State("尚未查询资源", "选择分类、来源和筛选条件后搜索。", "输入关键词搜索，或留空浏览热门资源");
  }

  void Clear()
  {
   version.SelectedIndex = loader.SelectedIndex = source.SelectedIndex = 0;
   ResetView();
  }

  async void Search()
  {
   if (active is not null) return;
   var selectedSource = (string)source.SelectedItem;
   if (selectedSource == "CurseForge" && relay is null && !CurseForgeApi.Available)
   {
    State("暂时无法查询资源", "CurseForge 搜索服务待配置。可以改选 Modrinth 搜索。", "CurseForge · 当前不可用");
    return;
   }

   using var operation = new CancellationTokenSource();
   active = operation;
   searchButton.IsEnabled = false;
   State("正在查询资源", "正在从所选来源读取搜索结果。", "搜索中");
   var keyword = search.Text;
   var selectedVersion = version.Text.Trim();
   var selectedLoader = loader.SelectedItem as string;
   var useModrinth = selectedSource != "CurseForge";
   var useCurseForge = (relay is not null || CurseForgeApi.Available) && selectedSource != "Modrinth";

   async Task<CommunitySearchResult?> Fetch(Func<Task<CommunitySearchResult>> request)
   {
    try { return await request(); }
    catch (Exception ex) when (!operation.IsCancellationRequested
     && (ex is HttpRequestException or IOException or InvalidDataException or JsonException or OperationCanceledException))
    { return null; }
   }

   try
   {
    var modrinth = useModrinth ? Fetch(() => CommunityResourceSearch.SearchModrinthAsync(
     category, keyword, selectedVersion, selectedLoader, operation.Token)) : Task.FromResult<CommunitySearchResult?>(null);
    var curseForge = useCurseForge ? Fetch(() => CurseForgeApi.Available ? CurseForgeApi.Search(category,keyword,selectedVersion,selectedLoader,operation.Token) : CommunityResourceSearch.SearchCurseForgeAsync(
     relay!, category, keyword, selectedVersion, selectedLoader, operation.Token)) : Task.FromResult<CommunitySearchResult?>(null);
    await Task.WhenAll(modrinth, curseForge);
    if (operation.IsCancellationRequested) return;
    var available = new List<CommunitySearchResult>();
    var unavailable = new List<string>();
    if (modrinth.Result is { } fromModrinth) available.Add(fromModrinth);
    else if (useModrinth) unavailable.Add("Modrinth");
    if (curseForge.Result is { } fromCurseForge) available.Add(fromCurseForge);
    else if (useCurseForge) unavailable.Add("CurseForge");
    var scope = selectedSource == "全部" && relay is null && !CurseForgeApi.Available ? "全部 · 当前仅 Modrinth，CurseForge 待接入" : selectedSource;
    if (unavailable.Count > 0) scope += " · " + string.Join("、", unavailable) + " 查询失败";
    if (available.Count == 0)
    {
     State("暂时无法查询资源", "连接所选来源失败。请稍后重试。", scope);
     return;
    }
    var items = available.SelectMany(result => result.Items).ToArray();
    if (items.Length == 0)
    {
     State("没有找到匹配的资源", "已响应的来源没有匹配项，可放宽筛选条件。", scope);
     return;
    }
    area.Visibility = Visibility.Collapsed;
    results.Visibility = Visibility.Visible;
    foreach (var item in items)
     results.Children.Add(ResourceResultRow(item, opener => ShowModrinthVersions(body, item, category, selectedVersion, selectedLoader, opener, resourceContext)));
    status.Text = $"{scope} · 显示 {items.Length} 条，共 {available.Sum(result => (long)result.Total)} 条匹配";
   }
   catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
   finally
   {
    AnimateSearch(false);
    active = null;
    searchButton.IsEnabled = true;
   }
  }

  clear.Click += (_, _) => Clear();
  reset.Click += (_, _) => Clear();
  searchButton.Click += (_, _) => Search();
  search.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { Search(); e.Handled = true; } };
  search.TextChanged += (_, _) =>
  {
   placeholder.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
   ResetView();
  };
  version.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Enter){Search();e.Handled=true;}};
  var catalogLoaded=false;
  version.Loaded+=async(_,_)=>
  {
   if(catalogLoaded)return;catalogLoaded=true;
   try
   {
    officialGameCatalog??=await RoomGameClient.LoadCatalogAsync(CancellationToken.None);
    updatingVersionCatalog=true;var selected=version.Text;version.ItemsSource=new[]{"不限"}.Concat(ResourceVersionGroups.GameChoices(officialGameCatalog)).Distinct().ToArray();version.Text=selected.Length>0?selected:"不限";updatingVersionCatalog=false;
   }catch(Exception ex) when(ex is IOException or HttpRequestException or OperationCanceledException){version.ToolTip="版本目录加载失败，仍可手动输入版本号。";}
  };
  version.SelectionChanged += (_, _) => {if(!updatingVersionCatalog)ResetView();};
  loader.SelectionChanged += (_, _) => ResetView();
  source.SelectionChanged += (_, _) => ResetView();
  if (emptyLayoutPreview) State("没有找到匹配的资源", "尝试缩短关键词或放宽版本与加载器筛选。", "测试空结果状态 · 未发起真实查询");
  else
  {
   ResetView();
   var started=false;
   void StartPopular(){if(started || !status.IsLoaded)return;started=true;Search();}
   status.Loaded+=(_,_)=>StartPopular();
   body.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(StartPopular));
  }
 }

 Border ResourceResultRow(CommunityResource item, Action<Button>? viewVersions)
 {
  var row = new DockPanel();
  var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
  if (viewVersions is not null)
  {
   var versions = B("查看版本", () => { }, true);
   versions.Click += (_, _) => viewVersions(versions);
   AutomationProperties.SetName(versions, "查看 " + item.Title + " 的版本");
   actions.Children.Add(versions);
  }

  DockPanel.SetDock(actions, Dock.Right);
  row.Children.Add(actions);
  var icon=ResourceProjectIcon(item);DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);
  var details = S();
  var name = T(item.Title, 17, true);
  name.Margin = new Thickness(0, 0, 0, 4);
  details.Children.Add(name);
  var author = T(string.IsNullOrWhiteSpace(item.Author) ? item.Source : item.Author + " · " + item.Source, 12);
  author.Margin = new Thickness(0, 0, 0, 4);
  details.Children.Add(author);
  var metadata = T(ResourceMetadata(item.Downloads, item.Updated), 12);
  metadata.Foreground = System.Windows.Media.Brushes.Gray;
  metadata.Margin = new Thickness(0, 0, 0, 4);
  details.Children.Add(metadata);
  var summary = T(item.Description, 13);
  summary.MaxHeight = 38;
  summary.TextTrimming = TextTrimming.CharacterEllipsis;
  summary.ToolTip = item.Description;
  summary.Margin = new Thickness(0);
  details.Children.Add(summary);
  row.Children.Add(details);
  var card=JavaPreviewPanel(row,10);card.Cursor=System.Windows.Input.Cursors.Hand;
  if(viewVersions is not null)card.MouseLeftButtonUp+=(_,_)=>{var opener=actions.Children.OfType<Button>().First();viewVersions(opener);};
  return card;
 }

 static string ResourceMetadata(long downloads, DateTimeOffset? updated)
 {
  var parts = new List<string>();
  if (downloads > 0) parts.Add("下载 " + (downloads >= 10000 ? (downloads / 10000d).ToString("0.#") + " 万次" : downloads + " 次"));
  if (updated is { } date)
  {
   var days = Math.Max(0, (DateTimeOffset.Now - date).TotalDays);
   var relative = days < 1 ? "今天" : days < 2 ? "昨天" : days < 30 ? $"{Math.Max(1, (int)days)} 天前"
    : days < 365 ? $"{Math.Max(1, (int)(days / 30))} 个月前" : date.LocalDateTime.ToString("yyyy-MM-dd");
   parts.Add("更新于 " + relative);
  }
  return string.Join(" · ", parts);
 }

 FrameworkElement ResourceProjectIcon(CommunityResource project)
 {
  var box=new Grid{Width=48,Height=48,Margin=new Thickness(0,0,14,0),VerticalAlignment=VerticalAlignment.Top};
  var fallback=new TextBlock{Text="▣",Foreground=blue,FontSize=34};box.Children.Add(fallback);
  var image=new Image{Width=48,Height=48};box.Children.Add(image);
  image.Loaded+=async(_,_)=>{var source=await ResourceProjectImages.LoadAsync(project.IconAddress);if(source is not null){image.Source=source;fallback.Visibility=Visibility.Collapsed;}};
  return box;
 }

 void OpenResourceAddress(Uri address)
 {
  try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true }); }
  catch (System.ComponentModel.Win32Exception) { Status.Text = "无法打开浏览器。"; }
 }
}
