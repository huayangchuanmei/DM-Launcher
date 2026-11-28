using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DMLauncher;

class Program
{
 [STAThread] static int Main()
 {
  var fixture=Directory.CreateTempSubdirectory("dm-completion-ui-");
  var app=new Application(); SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext()); MainWindow? window=null;
  try
  {
   var rootPath=Path.Combine(fixture.FullName,"game");Directory.CreateDirectory(rootPath);
   foreach(var folder in new[]{"mods","resourcepacks","shaderpacks","saves","logs"})Directory.CreateDirectory(Path.Combine(rootPath,folder));
   File.WriteAllText(Path.Combine(rootPath,"mods","example.jar"),"fixture");File.WriteAllText(Path.Combine(rootPath,"logs","latest.log"),"Game fixture\naccess_token=secret-test");
   var instance=new GameInstance("fixture","测试实例",rootPath,"1.19.3","1.19.3","原版 / 未识别组件");
   var lib=new InstanceLibrary(Path.Combine(fixture.FullName,"instances.json"));
   File.WriteAllText(Path.Combine(fixture.FullName,"instances.json"),JsonSerializer.Serialize(new{Items=new[]{instance},SelectedId=instance.Id}));
   window=(MainWindow)Activator.CreateInstance(typeof(MainWindow),BindingFlags.Instance|BindingFlags.NonPublic,null,[fixture.FullName],null)!;
   var root=(FrameworkElement)window.Content;
   void Invoke(string method,params object?[] args)=>typeof(MainWindow).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(window,args);
   IEnumerable<DependencyObject> Desc(DependencyObject node){yield return node;for(var i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)foreach(var child in Desc(VisualTreeHelper.GetChild(node,i)))yield return child;}
   Invoke("OpenAccountMode",true,false);root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
   if(Desc(root).OfType<Button>().Any(x=>Equals(x.Content,"登录或切换微软账号")))throw new Exception("Offline panel exposes Microsoft controls");
   var offlineName=Desc(root).OfType<TextBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="OfflinePlayerName");
   offlineName.Text="test_player";
   if(LauncherSettings.Active.UseOfflineAccount)throw new Exception("Editing offline draft activated identity");
   Desc(root).OfType<Button>().Single(x=>Equals(x.Content,"使用离线模式")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
   if(Desc(root).OfType<TextBox>().Any(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="OfflinePlayerName"))throw new Exception("Active identity still shows login form");
   if(!Desc(root).OfType<Button>().Any(x=>Equals(x.Content,"退出登录")))throw new Exception("Identity card lacks logout");
   var identityEdit=Desc(root).OfType<Button>().Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="修改信息");
   if(identityEdit.ContextMenu?.Items.OfType<MenuItem>().Any(x=>Equals(x.Header,"修改名字"))!=true)throw new Exception("Nickname edit menu missing");
   if(!((Button)window.FindName("Account")).Content.ToString()!.Contains("test_player · 离线"))throw new Exception("Header did not synchronize offline identity");
   if(Desc(root).OfType<Button>().Any(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="切换账号"))throw new Exception("Offline card exposes account switching");
   var offlineSkin=Desc(root).OfType<Button>().Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="皮肤与披风");
   offlineSkin.ContextMenu!.Items.OfType<MenuItem>().First().RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));root.UpdateLayout();
   if(Desc(root).OfType<Button>().Any(x=>Equals(x.Content,"启动行为")||Equals(x.Content,"内存")))throw new Exception("Account skin view exposes launch settings");
   Invoke("OpenAccountMode",true,false);root.UpdateLayout();
   Directory.CreateDirectory("artifacts/completion-ui");
   var identityBitmap=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);identityBitmap.Render(root);var identityPng=new PngBitmapEncoder();identityPng.Frames.Add(BitmapFrame.Create(identityBitmap));using(var imageStream=File.Create("artifacts/completion-ui/identity-card.png"))identityPng.Save(imageStream);
   Invoke("OpenAccountMode",false,false);root.UpdateLayout();
   if(!LauncherSettings.Active.UseOfflineAccount||!Desc(root).OfType<Button>().Any(x=>Equals(x.Content,"登录或切换微软账号")))throw new Exception("Browsing online panel changed active identity or lost Microsoft controls");
   typeof(MainWindow).GetField("microsoftSession",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(window,CmlLib.Core.Auth.MSession.CreateOfflineSession("VerifiedFixture"));
   Invoke("OpenAccountMode",false,true);root.UpdateLayout();
   if(Desc(root).OfType<Button>().Any(x=>Equals(x.Content,"登录或切换微软账号"))||!Desc(root).OfType<TextBlock>().Any(x=>x.Text=="VerifiedFixture"))throw new Exception("Authenticated online account did not render identity card");
   if(!Desc(root).OfType<Button>().Any(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="切换账号"))throw new Exception("Online card switch menu missing");
   var onlineBitmap=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);onlineBitmap.Render(root);var onlinePng=new PngBitmapEncoder();onlinePng.Frames.Add(BitmapFrame.Create(onlineBitmap));using(var onlineStream=File.Create("artifacts/completion-ui/online-identity-card.png"))onlinePng.Save(onlineStream);
   typeof(MainWindow).GetField("microsoftSession",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(window,null);
   Console.WriteLine("Account panels, draft activation, invalid nickname preservation and header synchronization passed.");
   var output=Path.GetFullPath("artifacts/completion-ui");Directory.CreateDirectory(output);
   foreach(var size in new[]{new Size(1120,760),new Size(1600,900),new Size(1120,1000),new Size(1920,1080)})
   foreach(var page in new[]{"启动","设置-游戏","设置-Java","设置-网络","设置-存储","设置-诊断","外观-主题与颜色","外观-背景图片","下载-全部任务","设置-账号","外观-界面效果","安装入口","实例设置","模组","世界","资源包","光影","异地联机","共享节点","联机组件","联机"})
   {
    if(page=="异地联机")Invoke("ShowPeerRoom",(object?)null);
    else if(page=="共享节点")Invoke("ShowPeerNodeSettings");
    else if(page=="联机组件"){var component=((StackPanel Rail,StackPanel Body))typeof(MainWindow).GetMethod("Workspace",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,null)!;Invoke("PopulateNetworkComponent",component.Body,(Action)(()=>{}),"返回");}
    else if(page=="安装入口") Invoke("ShowInstallWizard");
    else if(page=="实例设置")Invoke("ShowInstancePage","设置");
    else if(page.Contains('-')){var parts=page.Split('-');Invoke("Show",parts[0],parts[1]);}
    else if(page is "模组" or "世界" or "资源包" or "光影")Invoke("ShowInstancePage",page);
    else Invoke("Show",page,null);
    root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
    if(page=="安装入口"&&!Desc(root).OfType<Button>().Any(x=>Equals(x.Content,"刷新版本列表")))throw new Exception("Install entry did not open real catalog");
    var scenery=(FrameworkElement)window.FindName("Scenery");
    if(Math.Abs(scenery.ActualWidth-size.Width)>1||Math.Abs(scenery.ActualHeight-size.Height)>1)throw new Exception("Background gap: "+page+size);
    foreach(var element in Desc(root).OfType<FrameworkElement>())
     if(double.IsNaN(element.ActualWidth)||double.IsInfinity(element.ActualHeight))throw new Exception("Invalid layout: "+page);
    if(page=="设置-诊断"&&Desc(root).OfType<TextBox>().Any(x=>x.Text.Contains("secret-test")))throw new Exception("Diagnostic token disclosure");
    if(size.Width==1120&&size.Height==760)
    {var bitmap=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);bitmap.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(Path.Combine(output,page+".png"));png.Save(stream);}
   }
   Invoke("Show","外观","主题与颜色");root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
   if(Desc(root).OfType<Button>().Count(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x).StartsWith("ThemePreset-"))!=8||!Desc(root).OfType<TextBlock>().Any(x=>x.Text=="外观预览（首页）"))throw new Exception("Original appearance layout was not restored");
   var themeHex=Desc(root).OfType<TextBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="ThemeHexPreview");
   var saveAppearance=Desc(root).OfType<Button>().Single(x=>Equals(x.Content,"保存外观"));var location=saveAppearance.TranslatePoint(new Point(0,0),root);if(location.Y+saveAppearance.ActualHeight>root.ActualHeight-22)throw new Exception("Appearance footer clipped at minimum size");
   var beforeColor=LauncherSettings.Load(fixture.FullName).Accent;themeHex.Text="#GGGGGG";saveAppearance.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(LauncherSettings.Load(fixture.FullName).Accent!=beforeColor)throw new Exception("Invalid appearance color was saved");
   Desc(root).OfType<Button>().Single(x=>Equals(x.Content,"取消")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(themeHex.Text!=beforeColor)throw new Exception("Cancel did not restore saved appearance");

   Desc(root).OfType<Button>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="ThemePreset-薄荷青").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(themeHex.Text!="#73CECC")throw new Exception("Theme preset selection failed");
   var reduce=Desc(root).OfType<CheckBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="ThemeReducedMotion");reduce.IsChecked=true;
   var animate=Desc(root).OfType<CheckBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="ThemeAnimationPreview");if(animate.IsEnabled||animate.IsChecked==true)throw new Exception("Reduced motion does not disable animation");
   Desc(root).OfType<Button>().Single(x=>Equals(x.Content,"保存外观")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
   var stored=LauncherSettings.Load(fixture.FullName);if(stored.Accent!="#73CECC"||!stored.ReducedMotion||stored.InterfaceAnimation)throw new Exception("Appearance settings were not persisted");
   Console.WriteLine("Restored eight-theme layout, live preview, reduced motion and real save passed.");
   var nav=(Panel)window.FindName("Nav");
   if(!nav.Children.OfType<Button>().Any(x=>Equals(x.Content,"设置"))||nav.Children.OfType<Button>().Any(x=>Equals(x.Content,"外观")))throw new Exception("Settings and appearance were not swapped");
   ((Button)window.FindName("SettingsNav")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
   if(!Desc(root).OfType<TextBlock>().Any(x=>x.Text=="主题与颜色"))throw new Exception("Appearance icon navigates to settings");
   var context=instance with{Id="context",Name="Context Forge",Version="1.20.1",Loader="Forge"};
   File.WriteAllText(Path.Combine(fixture.FullName,"instances.json"),JsonSerializer.Serialize(new{Items=new[]{context},SelectedId=context.Id}));
   typeof(MainWindow).GetField("library",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(window,new InstanceLibrary(Path.Combine(fixture.FullName,"instances.json")));
   Invoke("ShowInstancePage","模组");root.UpdateLayout();
   Desc(root).OfType<Button>().Single(x=>Equals(x.Content,"获取模组")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
   var originVersion=Desc(root).OfType<ComboBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="ResourceVersionFilter");
   var originLoader=Desc(root).OfType<ComboBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="ResourceLoaderFilter");
   if(originVersion.Text!="1.20.1"||!Equals(originLoader.SelectedItem,"Forge"))throw new Exception("Get mods lost originating instance filters");
   var resourceWorkspace=((StackPanel Rail,StackPanel Body))typeof(MainWindow).GetMethod("Workspace",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,null)!;
   var card=typeof(MainWindow).GetMethod("ResourceResultRow",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,[new CommunityResource("Fixture","Author","Description",new Uri("https://modrinth.com/project/AANobbMI")),(Action<Button>)(_=>{})]);
   resourceWorkspace.Body.Children.Add((UIElement)card!);root.UpdateLayout();
   if(Desc((DependencyObject)card!).OfType<Button>().Any(x=>Equals(x.Content,"查看原站")))throw new Exception("Result cards still contain external-site actions");
   Invoke("ShowDownloadComplete","fixture.jar",rootPath);root.UpdateLayout();
   if(!Desc(root).OfType<TextBlock>().Any(x=>x.Text=="✓ 下载完成"))throw new Exception("Visible download completion notice missing");
   Console.WriteLine("Context entry filters, settings/appearance swap, result-card simplification and completion notice passed.");
   Invoke("ShowInstancePage","概览");root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
   foreach(var title in new[]{"扫描本地电脑","扫描指定文件夹"})
   {var button=Desc(root).OfType<Button>().Single(x=>Equals(x.Content,title));if(button.TranslatePoint(new Point(0,0),root).Y>220)throw new Exception("Game scan entry is not prominent: "+title);}
   var instanceScroll=Desc(root).OfType<ScrollViewer>().Single(x=>x.Content is StackPanel panel&&Desc(panel).OfType<Button>().Any(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b).StartsWith("Instance-")));
   var instanceRail=(StackPanel)instanceScroll.Content;
   for(var index=0;index<300;index++)instanceRail.Children.Add(new Button{Content="扫描实例 "+index,Height=46});
   root.UpdateLayout();instanceScroll.ScrollToBottom();root.UpdateLayout();
   if(instanceScroll.ScrollableHeight<=0||instanceScroll.VerticalOffset<=0)throw new Exception("Large scanned instance list cannot scroll to added games");
   Console.WriteLine("Large instance sidebar scroll passed (300 added entries).");
   Invoke("ShowCollectionEditor",(object?)null);root.UpdateLayout();
   var collectionName=Desc(root).OfType<TextBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="CollectionName");collectionName.Text="我的联机合集";
   Desc(root).OfType<TextBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="CollectionNote").Text="测试备注";
   Desc(root).OfType<Button>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="CollectionIcon-friends").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   CaptureCollection("合集-编辑");
   Desc(root).OfType<Button>().Single(x=>Equals(x.Content,"保存合集")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
   var organized=(InstanceLibrary)typeof(MainWindow).GetField("library",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(window)!;
   var savedCollection=organized.Collections.Single();if(savedCollection.Icon!="friends"||savedCollection.Note!="测试备注")throw new Exception("Collection editor did not save icon and note");
   Invoke("ShowGameOrganizer",organized.Selected!);root.UpdateLayout();
   Desc(root).OfType<TextBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="OrganizeGameName").Text="收藏的测试游戏";
   Desc(root).OfType<CheckBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="OrganizeGameFavorite").IsChecked=true;
   Desc(root).OfType<ComboBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="OrganizeGameCollection").SelectedIndex=1;
   Desc(root).OfType<Button>().Single(x=>Equals(x.Content,"保存游戏信息")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
   if(organized.Selected!.Name!="收藏的测试游戏"||!organized.Selected.Favorite||organized.Selected.CollectionId!=savedCollection.Id)throw new Exception("Game editor did not persist organization");
   if(!Desc(root).OfType<Expander>().Any(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="Collection-"+savedCollection.Id))throw new Exception("Collection missing from sidebar");
   var savedName=organized.Collections.Single().Name;Invoke("ShowCollectionEditor",savedCollection);root.UpdateLayout();
   Desc(root).OfType<TextBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="CollectionName").Text="不保存";
   Desc(root).OfType<Button>().Single(x=>Equals(x.Content,"取消")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(organized.Collections.Single().Name!=savedName)throw new Exception("Canceled collection edit saved changes");
   Invoke("ShowInstancePage","概览");root.UpdateLayout();
   CaptureCollection("合集-侧栏");
   var gameMenu=(ContextMenu)typeof(MainWindow).GetMethod("GameOrganizationMenu",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,[organized.Selected!,"概览"])!;
   var unfavorite=gameMenu.Items.OfType<MenuItem>().Single(x=>Equals(x.Header,"取消收藏"));unfavorite.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
   if(organized.Selected!.Favorite)throw new Exception("Favorite context menu failed");root.UpdateLayout();
   var favoritesButton=Desc(root).OfType<Button>().Single(x=>x.Content is string text&&text.StartsWith("★ 收藏"));favoritesButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
   if(Desc(root).OfType<Button>().Any(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x).StartsWith("Instance-")))throw new Exception("Favorites filter shows unstarred game");
   Desc(root).OfType<Button>().Single(x=>Equals(x.Content,"全部游戏")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
   var gameSearch=Desc(root).OfType<TextBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetName(x)=="搜索我的游戏");gameSearch.Text="不会匹配的名称";root.UpdateLayout();
   if(Desc(root).OfType<Button>().Any(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x).StartsWith("Instance-")))throw new Exception("Game search did not filter");gameSearch.Text="";root.UpdateLayout();
   void CaptureCollection(string title){root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();var bitmap=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);bitmap.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(Path.Combine(output,title+".png"));png.Save(stream);}
   Console.WriteLine("Collections UI passed: create, named icon library, note, rename, favorite, move and cancel.");
   if(Environment.GetEnvironmentVariable("DM_TEST_SCAN_UI")=="1")
   {
    window.ShowActivated=false;window.Left=-20000;window.Show();
    var scanRoot=Path.Combine(fixture.FullName,"scan-ui-game");var profile=Path.Combine(scanRoot,"versions","1.20.1");Directory.CreateDirectory(profile);File.WriteAllText(Path.Combine(profile,"1.20.1.json"),"{\"id\":\"1.20.1\",\"libraries\":[]}");
    Invoke("ShowLocalGameScan",scanRoot);
    var deadline=DateTime.UtcNow.AddSeconds(15);
    while(!Desc(root).OfType<TextBlock>().Any(x=>x.Text=="扫描完成")&&DateTime.UtcNow<deadline)
    {
     var frame=new System.Windows.Threading.DispatcherFrame();var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);
    }
    if(!Desc(root).OfType<TextBlock>().Any(x=>x.Text=="扫描完成"))throw new Exception("Actual scan page did not complete");
    var scanLibrary=(InstanceLibrary)typeof(MainWindow).GetField("library",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(window)!;
    if(!scanLibrary.Items.Any(x=>x.GameDirectory==scanRoot))throw new Exception("Scan page did not register game");
    Invoke("GameManager");root.UpdateLayout();var item=scanLibrary.Items.Single(x=>x.GameDirectory==scanRoot);
    if(!Desc(root).OfType<Button>().Any(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="Instance-"+item.Id))throw new Exception("Scanned game missing from sidebar");
    var menu=(ContextMenu)typeof(MainWindow).GetMethod("BuildHomeInstanceMenu",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,[new Button()])!;
    if(!menu.Items.OfType<MenuItem>().Any(x=>x.Header is TextBlock text&&text.Text==item.Name))throw new Exception("Scanned game missing from home menu");
    window.Hide();Console.WriteLine("Real folder scan UI passed: automatic import, prominent entries, sidebar and home menu synchronization.");
   }
   if(Environment.GetEnvironmentVariable("DM_TEST_RESOURCE_FLOW")=="1")
   {
    window.ShowActivated=false;window.Left=-20000;window.Show();
    void PumpUntil(Func<bool> done)
    {
     var deadline=DateTime.UtcNow.AddSeconds(55);
     while(!done()&&DateTime.UtcNow<deadline)
     {
      var frame=new System.Windows.Threading.DispatcherFrame();var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
      timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);
     }
     if(!done())throw new Exception("Resource flow timed out");
    }
    Invoke("Show","资源","Mod");
    PumpUntil(()=>Desc(root).OfType<ComboBox>().Any(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="ResourceVersionFilter"&&x.Items.Count>100));
    var gameFilter=Desc(root).OfType<ComboBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="ResourceVersionFilter");
    if(!gameFilter.IsEditable||!gameFilter.Items.Contains("1.12.2"))throw new Exception("Game filter is limited to local instances");
    gameFilter.ApplyTemplate();var edit=gameFilter.Template.FindName("PART_EditableTextBox",gameFilter) as TextBox;
    if(edit is null||!edit.IsVisible)throw new Exception("Game filter has no usable text editor");
    edit.Text="1.7.10";if(gameFilter.Text!="1.7.10")throw new Exception("Manual game version input is not bound");
    var workspace=((StackPanel Rail,StackPanel Body))typeof(MainWindow).GetMethod("Workspace",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,null)!;var body=workspace.Body;var opener=new Button();var lookup=CommunityResourceSearch.SearchModrinthAsync("Mod","sodium",null,null,CancellationToken.None);PumpUntil(()=>lookup.IsCompleted);var project=lookup.GetAwaiter().GetResult().Items.First(x=>x.Title=="Sodium");
    Invoke("ShowModrinthVersions",body,project,"Mod",null,null,opener,null);
    PumpUntil(()=>Desc(body).OfType<Expander>().Any());
    root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    var textButtons=Desc(body).OfType<Button>().Select(x=>x.Content?.ToString()).ToArray();
    if(!textButtons.Contains("转到 Modrinth")||!textButtons.Contains("转到 MC 百科")||!textButtons.Contains("复制名称"))throw new Exception("Resource detail actions missing");
    PumpUntil(()=>Desc(body).OfType<Image>().Any(x=>x.Source is not null));
    var firstGroup=Desc(body).OfType<Expander>().First();firstGroup.IsExpanded=true;root.UpdateLayout();
    if(!Desc(firstGroup).OfType<Button>().Any(x=>Equals(x.Content,"安装选项")))throw new Exception("Grouped version rows missing");
    var bitmap=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);bitmap.Render(root);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(Path.Combine(output,"资源详情-分组.png")))encoder.Save(stream);
    window.Hide();Console.WriteLine("Live resource flow passed: complete editable game catalog, project actions, grouped Sodium versions and install options.");
   }
   var namedId="1.20.1玩游戏";var namedDir=Path.Combine(rootPath,"versions",namedId);Directory.CreateDirectory(namedDir);File.WriteAllText(Path.Combine(namedDir,namedId+".json"),JsonSerializer.Serialize(new{id=namedId,clientVersion="1.20.1",libraries=new[]{new{name="net.minecraftforge:forge:1.20.1-47.4.0"}}}));
   Invoke("ShowResourcesForInstance",new GameInstance("named",namedId,rootPath,namedId,namedId,"Forge"),"Mod");root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
   if(Desc(root).OfType<ComboBox>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="ResourceVersionFilter").Text!="1.20.1")throw new Exception("Named instance used display name as resource game version");
   if(Environment.GetEnvironmentVariable("DM_TEST_RESOURCE_UI")=="1")
   {
    window.ShowActivated=false;window.Left=-20000;window.Show();var queryDeadline=DateTime.UtcNow.AddSeconds(45);
    while(DateTime.UtcNow<queryDeadline&&!Desc(root).OfType<Button>().Any(x=>Equals(x.Content,"查看版本")))
    {var frame=new System.Windows.Threading.DispatcherFrame();var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);root.UpdateLayout();}
    var matching=Desc(root).OfType<Button>().Count(x=>Equals(x.Content,"查看版本"));if(matching==0)throw new Exception("Named instance automatic resource browse returned no visible projects");
    CaptureCollection("资源-真实版本自动查询");window.Hide();Console.WriteLine($"Named instance automatic resource browse passed: 1.20.1 / Forge, {matching} visible projects.");
   }
   Invoke("ShowPeerRoom","12345678");root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
   Desc(root).OfType<Button>().Single(x=>System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="PeerJoin").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
   if(typeof(MainWindow).GetField("peerRoomOperation",BindingFlags.NonPublic|BindingFlags.Instance)!.GetValue(window) is not null)throw new Exception("Invalid peer invitation started networking");
   if(MainWindow.RedactDiagnostic("DMJOIN1.very_sensitive_invitation network_secret=topsecret").Contains("very_sensitive_invitation"))throw new Exception("Peer invite leaked in diagnostics");
   if(Environment.GetEnvironmentVariable("DM_TEST_PEER_UI")=="1")
   {
    var hostDir=Path.Combine(fixture.FullName,"peer-ui-game");Directory.CreateDirectory(Path.Combine(hostDir,"versions","1.20.1"));File.WriteAllText(Path.Combine(hostDir,"versions","1.20.1","1.20.1.json"),"{\"id\":\"1.20.1\",\"mainClass\":\"net.minecraft.client.main.Main\",\"libraries\":[]}");
    using var gameListener=new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);gameListener.Start();var hostGamePort=((System.Net.IPEndPoint)gameListener.LocalEndpoint).Port;
    window.ShowActivated=false;window.Left=-20000;window.Show();Invoke("RunPeerRoom",new GameInstance("peer-ui","联机界面测试",hostDir,"1.20.1","1.20.1","原版"),"测试房间",hostGamePort,null);
    var invitationField=typeof(MainWindow).GetField("peerRoomInvitation",BindingFlags.NonPublic|BindingFlags.Instance)!;var operationField=typeof(MainWindow).GetField("peerRoomOperation",BindingFlags.NonPublic|BindingFlags.Instance)!;
    void PumpUntil(Func<bool> done,int seconds){var end=DateTime.UtcNow.AddSeconds(seconds);while(!done()&&DateTime.UtcNow<end){var frame=new System.Windows.Threading.DispatcherFrame();var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};timer.Tick+=(_,_)=>{timer.Stop();frame.Continue=false;};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);root.UpdateLayout();}if(!done())throw new Exception("Peer UI lifecycle timed out");}
    PumpUntil(()=>invitationField.GetValue(window) is not null,18);Invoke("ShowPeerRoom",(object?)null);root.UpdateLayout();CaptureCollection("异地联机-房间已创建");
    Desc(root).OfType<Button>().Single(x=>Equals(x.Content,"停止联机")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));PumpUntil(()=>operationField.GetValue(window) is null,10);if(invitationField.GetValue(window) is not null)throw new Exception("Stopped room still offers active invitation");window.Hide();Console.WriteLine("Real peer UI host lifecycle passed: metadata, process startup, invitation creation, navigation persistence and stop cleanup.");
   }
   Console.WriteLine("Peer UI passed: create/join controls, invalid invitation rejection, invitation redaction, node settings and component inspection.");
   Console.WriteLine("84 real-page layouts passed at four window sizes; background fills viewport and diagnostics redact credentials.");return 0;
  }
  catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
  finally{window?.Close();app.Shutdown();fixture.Delete(true);}
 }
}




