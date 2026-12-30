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
  body.Children.Clear();body.Children.Add(JavaText(emptyLayoutPreview?"空结果布局预览":"搜索 "+category,17,true));
  var search=new TextBox{Height=40,FontSize=16,MaxLength=256,Text=emptyLayoutPreview?"极地建筑工具":"",ToolTip="搜索资源关键词"};AutomationProperties.SetAutomationId(search,"ResourceSearchInput");var host=new Grid();host.Children.Add(search);var placeholder=new TextBlock{Text="搜索资源关键词",FontSize=15,Foreground=new SolidColorBrush(Color.FromRgb(111,130,154)),Margin=new Thickness(12,10,0,0),IsHitTestVisible=false,Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed};host.Children.Add(placeholder);var searchRow=new Grid{Margin=new Thickness(0,14,0,0)};searchRow.ColumnDefinitions.Add(new());searchRow.ColumnDefinitions.Add(new(){Width=GridLength.Auto});searchRow.Children.Add(host);var searchButton=B("搜索",()=>{},true);searchButton.Height=40;searchButton.Margin=new Thickness(10,0,0,0);Grid.SetColumn(searchButton,1);searchRow.Children.Add(searchButton);body.Children.Add(searchRow);
  var updatingVersionCatalog=false;var versions=new[]{"不限"}.Concat(officialGameCatalog is {} cachedCatalog?ResourceVersionGroups.GameChoices(cachedCatalog):Array.Empty<string>()).ToArray();var version=new ComboBox{ItemsSource=versions,SelectedIndex=emptyLayoutPreview&&versions.Length>1?1:0,IsEditable=true,IsTextSearchEnabled=true,Width=150,Height=34,Style=(Style)FindResource("PreviewCombo"),ToolTip="正式游戏版本；快照或其他版本可手动输入"};AutomationProperties.SetAutomationId(version,"ResourceVersionFilter");var applicable=category is "Mod" or "整合包";var loader=new ComboBox{ItemsSource=applicable?new[]{"不限","Fabric","Forge","NeoForge","原版"}:new[]{"不限"},SelectedIndex=emptyLayoutPreview&&applicable?1:0,IsEnabled=applicable,Width=120,Height=34,Style=(Style)FindResource("PreviewCombo"),ToolTip=applicable?"按加载器筛选，实际兼容性需查询":"此分类不使用加载器筛选"};AutomationProperties.SetAutomationId(loader,"ResourceLoaderFilter");var source=new ComboBox{ItemsSource=!CurseForgeApi.Available && CommunityResourceSearch.CurseForgeRelay() is null?new[]{"Modrinth"}:new[]{"全部","Modrinth","CurseForge"},SelectedIndex=0,Width=125,Height=34,Style=(Style)FindResource("PreviewCombo")};AutomationProperties.SetAutomationId(source,"ResourceSourceFilter");var tagChoices=category switch{
   "Mod"=>new[]{("全部",""),("世界元素","worldgen"),("科技","technology"),("游戏机制","game-mechanics"),("冒险","adventure"),("实用","utility"),("性能优化","optimization"),("装饰","decoration"),("支持库","library")},
   "整合包"=>new[]{("全部",""),("冒险","adventure"),("科技","technology"),("魔法","magic"),("多人","multiplayer"),("轻量","lightweight"),("性能优化","optimization")},
   "资源包"=>new[]{("全部",""),("原版风","vanilla-like"),("写实风","realistic"),("简洁","simplistic"),("装饰","decoration"),("实用","utility")},
   "光影包"=>new[]{("全部",""),("原版风","vanilla-like"),("幻想风","fantasy"),("写实风","realistic"),("PBR","pbr"),("反射","reflections")},
   _=>new[]{("全部",""),("世界元素","worldgen"),("游戏机制","game-mechanics"),("冒险","adventure"),("实用","utility")}};
  var tag=new ComboBox{ItemsSource=tagChoices.Select(x=>x.Item1).ToArray(),SelectedIndex=0,Width=110,Height=34,Style=(Style)FindResource("PreviewCombo")};AutomationProperties.SetAutomationId(tag,"ResourceTagFilter");
  var filters=new Grid();for(var i=0;i<4;i++)filters.ColumnDefinitions.Add(new());filters.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var editors=new[]{version,loader,tag,source};var names=new[]{"游戏版本","加载器","标签","来源"};for(var i=0;i<4;i++){var group=new StackPanel{Orientation=Orientation.Horizontal};var label=JavaText(names[i],13,true);label.VerticalAlignment=VerticalAlignment.Center;label.Margin=new Thickness(0,0,8,0);group.Children.Add(label);group.Children.Add(editors[i]);Grid.SetColumn(group,i);filters.Children.Add(group);}var reset=B("重置条件",()=>{});reset.Margin=new Thickness(8,0,0,0);Grid.SetColumn(reset,4);filters.Children.Add(reset);body.Children.Add(filters);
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
  var page=0;
  var paging=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,16,0,8),Visibility=Visibility.Collapsed};
  var previous=B("上一页",()=>{});var pageLabel=JavaText("第 1 页",13);pageLabel.Margin=new Thickness(12,8,12,0);var next=B("下一页",()=>{});
  paging.Children.Add(previous);paging.Children.Add(pageLabel);paging.Children.Add(next);body.Children.Add(paging);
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
   page=0;paging.Visibility=Visibility.Collapsed;
   active?.Cancel();
   State("尚未查询资源", "选择分类、来源和筛选条件后搜索。", "输入关键词搜索，或留空浏览热门资源");
  }

  void Clear()
  {
   version.SelectedIndex = loader.SelectedIndex = source.SelectedIndex = tag.SelectedIndex = 0;
   ResetView();
  }

  async void Search(bool refresh=true)
  {
   active?.Cancel();
   paging.Visibility=Visibility.Collapsed;
   var selectedSource = (string)source.SelectedItem;
   if (selectedSource == "CurseForge" && relay is null && !CurseForgeApi.Available)
   {
    State("暂时无法查询资源", "CurseForge 搜索服务待配置。可以改选 Modrinth 搜索。", "CurseForge · 当前不可用");
    return;
   }

   using var operation = new CancellationTokenSource();
   active = operation;
   searchButton.Content = "重新搜索";
   State("正在查询资源", "正在从所选来源读取搜索结果。", "搜索中");
   var keyword = category=="Mod"?ModTitles.Query(search.Text):search.Text;
   var selectedVersion = version.Text.Trim();
   var selectedLoader = loader.SelectedItem as string;
   var selectedTag=tagChoices[Math.Max(0,tag.SelectedIndex)].Item2;
   var useModrinth = selectedSource != "CurseForge";
   var useCurseForge = (relay is not null || CurseForgeApi.Available) && selectedSource != "Modrinth";

   async Task<CommunitySearchResult?> Fetch(string site,Func<Task<CommunitySearchResult>> request)
   {
    try { return await searches.Read((site,category,keyword,selectedVersion,selectedLoader,selectedTag,page),refresh,request,operation.Token); }
    catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or JsonException or OperationCanceledException)
    { return null; }
   }

   try
   {
    var pending=new Dictionary<string,Task<CommunitySearchResult?>>();
    if(useModrinth)pending["Modrinth"]=Fetch("Modrinth",()=>CommunityResourceSearch.SearchModrinthAsync(
      category,keyword,selectedVersion,selectedLoader,operation.Token,page*15,selectedTag));
    if(useCurseForge)pending["CurseForge"]=Fetch("CurseForge",()=>CurseForgeApi.Available
      ? CurseForgeApi.Search(category,keyword,selectedVersion,selectedLoader,operation.Token,page*15,selectedTag)
      : selectedTag.Length>0 ? Task.FromException<CommunitySearchResult>(new InvalidDataException("此 CurseForge 中继不支持标签筛选")) : CommunityResourceSearch.SearchCurseForgeAsync(relay!,category,keyword,selectedVersion,selectedLoader,operation.Token,page*15));
    var unavailable=new List<string>();
    var seen=new HashSet<Uri>();
    long total=0;
    int successful=0;
    bool hasNext=false;
    while(pending.Count>0)
    {
     await Task.WhenAny(pending.Values);
     if(operation.IsCancellationRequested)return;
     var entry=pending.First(pair=>pair.Value.IsCompleted);
     pending.Remove(entry.Key);
     var result=await entry.Value;
     if(result is null)unavailable.Add(entry.Key);
     else
     {
      successful++;
      hasNext |= result.Total>(page+1)*15;
      total+=result.Total;
      foreach(var item in result.Items)
      {
       if(!seen.Add(item.Address))continue;
       if(seen.Count==1)
       {
        AnimateSearch(false);
        area.Visibility=Visibility.Collapsed;
        results.Visibility=Visibility.Visible;
       }
       results.Children.Add(ResourceResultRow(item,opener=>ShowModrinthVersions(body,item,category,selectedVersion,selectedLoader,opener,resourceContext),category));
       if(seen.Count%6==0)
       {
        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
        if(operation.IsCancellationRequested)return;
       }
      }
     }
     var scope=selectedSource;
     if(unavailable.Count>0)scope+=" · "+string.Join("、",unavailable)+" 查询失败";
     if(pending.Count>0)scope+=" · 正在读取 "+pending.Keys.First();
     status.Text=$"{scope} · 显示 {seen.Count} 条，共 {total} 条匹配";
     if(pending.Count==0&&successful>0){pageLabel.Text=$"第 {page+1} 页";previous.IsEnabled=page>0;next.IsEnabled=hasNext;paging.Visibility=Visibility.Visible;}
     if(pending.Count==0 && seen.Count==0)
     {
      if(successful==0)State("暂时无法查询资源","连接所选来源失败。请稍后重试。",scope);
      else State("没有找到匹配的资源","已响应的来源没有匹配项，可放宽筛选条件。",scope);
     }
    }
   }
   finally
   {
    if(active==operation)
    {
     AnimateSearch(false);
     active=null;
     searchButton.Content="搜索";
    }
   }
  }

  clear.Click += (_, _) => Clear();
  previous.Click+=(_,_)=>{if(page>0){page--;Search(false);}};
  next.Click+=(_,_)=>{page++;Search(false);};
  reset.Click += (_, _) => Clear();
  searchButton.Click += (_, _) => {page=0;Search();};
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
  tag.SelectionChanged += (_, _) => ResetView();
  source.SelectionChanged += (_, _) => ResetView();
  if (emptyLayoutPreview) State("没有找到匹配的资源", "尝试缩短关键词或放宽版本与加载器筛选。", "测试空结果状态 · 未发起真实查询");
  else
  {
   ResetView();
   var started=false;
   void StartPopular(){if(started || !status.IsLoaded)return;started=true;Search(false);}
   status.Loaded+=(_,_)=>StartPopular();
   body.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded,new Action(StartPopular));
  }
 }

 Border ResourceResultRow(CommunityResource item, Action<Button>? viewVersions,string category="Mod")
 {
  var row = new DockPanel();
  var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
  if (viewVersions is not null)
  {
   var versions = Quiet("查看版本  ›", () => { });
   versions.Click += (_, _) => viewVersions(versions);
   AutomationProperties.SetName(versions, "查看 " + item.Title + " 的版本");
   actions.Children.Add(versions);
  }

  DockPanel.SetDock(actions, Dock.Right);
  row.Children.Add(actions);
  var icon=ResourceProjectIcon(item,category);DockPanel.SetDock(icon,Dock.Left);row.Children.Add(icon);
  var details = S();
  var name = T(category=="Mod"?ModTitles.Display(item.Title):item.Title, 14);
  name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=name.Text;
  name.Margin = new Thickness(0, 0, 0, 2);
  details.Children.Add(name);
  if(item.Tags.Count>0){var tags=new WrapPanel{Margin=new Thickness(0,0,0,3)};foreach(var tagName in item.Tags.Where(t=>t is not ("fabric" or "forge" or "neoforge" or "quilt")).Take(4)){var label=tagName switch{"optimization"=>"性能优化","library"=>"支持库","adventure"=>"冒险","utility"=>"实用","decoration"=>"装饰","technology"=>"科技","magic"=>"魔法","multiplayer"=>"多人","lightweight"=>"轻量",_=>tagName};tags.Children.Add(new Border{Background=new SolidColorBrush(Color.FromRgb(238,235,247)),CornerRadius=new CornerRadius(4),Margin=new Thickness(0,0,5,0),Padding=new Thickness(5,1,5,1),Child=JavaText(label,11)});}details.Children.Add(tags);}
  var author = T(string.IsNullOrWhiteSpace(item.Author) ? item.Source : item.Author + " · " + item.Source, 12);
  author.Margin = new Thickness(0, 0, 0, 2);
  author.Text+="   ·   "+ResourceMetadata(item.Downloads,item.Updated);author.Opacity=.78;author.TextWrapping=TextWrapping.NoWrap;author.TextTrimming=TextTrimming.CharacterEllipsis;

  var summary = T(item.Description, 12);
  summary.TextWrapping=TextWrapping.NoWrap;summary.Opacity=.85;
  summary.TextTrimming = TextTrimming.CharacterEllipsis;
  summary.ToolTip = item.Description;
  summary.Margin = new Thickness(0);
  if(!compactResources)details.Children.Add(summary);details.Children.Add(author);
  row.Children.Add(details);
  var card=SoftRow(row,icon);card.Cursor=System.Windows.Input.Cursors.Hand;card.Margin=new Thickness(0,4,0,4);
  if(viewVersions is not null)card.MouseLeftButtonUp+=(_,_)=>{var opener=actions.Children.OfType<Button>().First();viewVersions(opener);};
  return card;
 }

 static string ResourceMetadata(long downloads, DateTimeOffset? updated)
 {
  var parts = new List<string>();
  if (downloads > 0) parts.Add("下载 " + (downloads >= 100000000 ? (downloads/100000000d).ToString("0.##")+" 亿次" : downloads >= 10000 ? (downloads / 10000d).ToString("0.#") + " 万次" : downloads + " 次"));
  if (updated is { } date)
  {
   var days = Math.Max(0, (DateTimeOffset.Now - date).TotalDays);
   var relative = days < 1 ? "今天" : days < 2 ? "昨天" : days < 30 ? $"{Math.Max(1, (int)days)} 天前"
    : days < 365 ? $"{Math.Max(1, (int)(days / 30))} 个月前" : date.LocalDateTime.ToString("yyyy-MM-dd");
   parts.Add("更新于 " + relative);
  }
  return string.Join(" · ", parts);
 }

 FrameworkElement ResourceProjectIcon(CommunityResource project,string category)
 {
  var box=new Grid{Width=44,Height=44,Margin=new Thickness(0,0,14,0),VerticalAlignment=VerticalAlignment.Top};
  var fallback=ResourceArt.Icon(ResourceArt.Category(category),34);box.Children.Add(fallback);
  var image=new Image{Width=44,Height=44};image.Clip=new System.Windows.Media.RectangleGeometry(new Rect(0,0,44,44),8,8);box.Children.Add(image);
  image.Loaded+=async(_,_)=>{var source=await ResourceProjectImages.LoadAsync(project.IconAddress);if(source is not null){image.Source=source;fallback.Visibility=Visibility.Collapsed;}};
  return box;
 }

 void OpenResourceAddress(Uri address)
 {
  try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true }); }
  catch (System.ComponentModel.Win32Exception) { Status.Text = "无法打开浏览器。"; }
 }
}
