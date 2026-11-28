using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DMLauncher;
using System.Text.Json;
using System.Windows.Automation;
class Program {
 [STAThread] static int Main(){
  var app=new Application();
  int failures=0;
  var fixtureRoot=Path.Combine(Path.GetTempPath(),"dm-home-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(fixtureRoot);
  var window=CreateTestWindow(Path.Combine(fixtureRoot,"app"));var root=(FrameworkElement)window.Content;
  var fixtureFile=Path.Combine(fixtureRoot,"instances.json");
  var first=new GameInstance("normal","极地生存",fixtureRoot,"fabric-1.21.1","1.21.1","Fabric");
  var second=new GameInstance("long",string.Concat(Enumerable.Repeat("和朋友一起探索雪原的超长实例名称",5)),fixtureRoot,"long","1.21.1","NeoForge");
  var missing=new GameInstance("missing","目录丢失的实例",Path.Combine(fixtureRoot,"missing"),"missing","1.21.1","Fabric");
  var libraryField=typeof(MainWindow).GetField("library",BindingFlags.NonPublic|BindingFlags.Instance)!;
  libraryField.SetValue(window,new InstanceLibrary(Path.Combine(fixtureRoot,"empty.json")));
  foreach(var page in new[]{"Home","HomeInstalled","HomeLongName","HomeMissingDirectory","GameManagerEmpty","GameManagerInstalled","GameManagerLongName","GameManagerMissingDirectory","LocalMods","LocalModsEmpty","LocalModsLongName","LocalModsMissing","LocalWorlds","LocalWorldsLongName","LocalWorldsEmpty","LocalWorldsMissing","ResourcePacks","ResourcePacksLongName","ResourcePacksEmpty","ResourcePacksMissing","Shaders","ShadersLongName","ShadersEmpty","ShadersMissing","DataPacks","DataPacksLongName","DataPacksEmpty","DataPacksMissing","InstanceSettings","InstanceSettingsLongName","InstanceSettingsMissing","GlobalGameSettings","GlobalGameSettingsManual","JavaManagement","JavaManagementEmpty","JavaManagementLongName","JavaManagementManual","JavaManagementManualLongName","NetworkSettings","NetworkSettingsLan","NetworkSettingsCross","NetworkComponent","NetworkComponentInfo","ConnectionDiagnostics","ConnectionDiagnosticsReport","StorageManagement","StorageManagementMissing","StorageMigration","StorageMigrationTarget","StorageMigrationProgress","StorageMigrationProgressDetails","CacheCleanup","CacheCleanupSelected","DiagnosticLogs","DiagnosticLogsEmpty","CrashDetails","CrashDetailsEmpty","CrashDetailsLongName","MaintenanceUpdates","MaintenanceUpdatesFromCrash","InstallWizardVersions","InstallWizardComponents","InstallWizardConfiguration","InstallWizardConfirmation","InstallWizardFabric","ImportPackMissing","ImportPackFound","ImportTargetConflict","ImportTargetEmpty","AppearanceThemes","AppearanceThemesCustom","AppearanceBackground","AppearanceBackgroundStaged","AppearanceBackgroundInvalid","FirstRunSetup","FirstRunSetupChecked","FirstRunSetupMissing","OfflineHomeEmpty","OfflineHomeInstalled","OfflineHomeLongName","OfflineHomeMissing","ResourceCenterInitial","ResourceCenterUnavailable","ResourceCenterEmpty","ResourceCenterShaders","AccountInitial","AccountExpiredPreview","AccountPermissionUnknown","AccountPermissionRestricted","GlobalLaunchDefaults","MemoryAllocation","MemoryAllocationManual","LocalSkin","AdvancedLaunch","RuntimeCompatibility","DownloadPreferences","ResourcePreferences","MaintenanceUpdatesPreferences","ShowImport"}){
   if(page=="HomeInstalled"||page=="HomeLongName"||page=="HomeMissingDirectory"){
    File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=new[]{first,second,missing},SelectedId=page=="HomeLongName"?second.Id:page=="HomeMissingDirectory"?missing.Id:first.Id}));
    libraryField.SetValue(window,new InstanceLibrary(fixtureFile));
   }
   if(page.StartsWith("GameManager")){
    if(page=="GameManagerEmpty")libraryField.SetValue(window,new InstanceLibrary(Path.Combine(fixtureRoot,"empty.json")));
    else{File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=new[]{first,second,missing},SelectedId=page=="GameManagerLongName"?second.Id:page=="GameManagerMissingDirectory"?missing.Id:first.Id}));libraryField.SetValue(window,new InstanceLibrary(fixtureFile));}
   }
   if(page.StartsWith("LocalMods")){
    var modsDirectory=Path.Combine(fixtureRoot,"mods");Directory.CreateDirectory(modsDirectory);
    foreach(var filename in new[]{"core-example.jar","building-"+new string('a',120)+".jar","map-example.jar","legacy-example.jar.disabled"})File.WriteAllText(Path.Combine(modsDirectory,filename),"fixture only");
    var emptyGame=Path.Combine(fixtureRoot,"empty-game");Directory.CreateDirectory(emptyGame);
    var active=page=="LocalModsEmpty"?first with{GameDirectory=emptyGame}:page=="LocalModsMissing"?missing:page=="LocalModsLongName"?second:first;
    File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=new[]{active},SelectedId=active.Id}));libraryField.SetValue(window,new InstanceLibrary(fixtureFile));
   }
   if(page.StartsWith("LocalWorlds")){
    var saves=Path.Combine(fixtureRoot,"saves");
    foreach(var folder in new[]{"01-雪原营地","02-建造试验场"}){var world=Path.Combine(saves,folder);Directory.CreateDirectory(world);File.WriteAllText(Path.Combine(world,"level.dat"),"fixture only; not NBT");}
    var scene=Path.Combine(AppContext.BaseDirectory,"assets","arctic.png");if(File.Exists(scene))File.Copy(scene,Path.Combine(saves,"01-雪原营地","icon.png"),true);
    File.WriteAllText(Path.Combine(saves,"02-建造试验场","icon.png"),"invalid PNG fixture");
    if(page=="LocalWorldsLongName"){var world=Path.Combine(saves,"00-"+new string('界',80));Directory.CreateDirectory(world);File.WriteAllText(Path.Combine(world,"level.dat"),"fixture");}
    var emptyGame=Path.Combine(fixtureRoot,"empty-world-game");Directory.CreateDirectory(emptyGame);
    var active=page=="LocalWorldsEmpty"?first with{GameDirectory=emptyGame}:page=="LocalWorldsMissing"?missing:first;
    File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=new[]{active},SelectedId=active.Id}));libraryField.SetValue(window,new InstanceLibrary(fixtureFile));
   }
   if(page.StartsWith("ResourcePacks")){
    var packs=Path.Combine(fixtureRoot,"resourcepacks");Directory.CreateDirectory(packs);File.WriteAllText(Path.Combine(packs,"A-北境纹理.zip"),"fixture candidate");File.WriteAllText(Path.Combine(packs,"B-柔光方块.zip"),"fixture candidate");var folder=Path.Combine(packs,"C-清晰像素");Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"pack.mcmeta"),"fixture candidate");File.WriteAllText(Path.Combine(fixtureRoot,"options.txt"),"unchanged fixture configuration");
    if(page=="ResourcePacksLongName")File.WriteAllText(Path.Combine(packs,"00-"+new string('a',140)+".zip"),"fixture candidate");
    var emptyGame=Path.Combine(fixtureRoot,"empty-pack-game");Directory.CreateDirectory(emptyGame);
    var active=page=="ResourcePacksEmpty"?first with{GameDirectory=emptyGame}:page=="ResourcePacksMissing"?missing:page=="ResourcePacksLongName"?second:first;
    File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=new[]{active},SelectedId=active.Id}));libraryField.SetValue(window,new InstanceLibrary(fixtureFile));
   }
   if(page.StartsWith("Shaders")){
    var packs=Path.Combine(fixtureRoot,"shaderpacks");Directory.CreateDirectory(packs);File.WriteAllText(Path.Combine(packs,"Northern.zip"),"fixture candidate");File.WriteAllText(Path.Combine(packs,"Meadow.ZIP"),"fixture candidate");Directory.CreateDirectory(Path.Combine(packs,"Unpacked","shaders"));
    if(page=="ShadersLongName")File.WriteAllText(Path.Combine(packs,"00-"+new string('a',140)+".zip"),"fixture candidate");
    var emptyGame=Path.Combine(fixtureRoot,"empty-shader-game");Directory.CreateDirectory(emptyGame);
    var active=page=="ShadersEmpty"?first with{GameDirectory=emptyGame}:page=="ShadersMissing"?missing:page=="ShadersLongName"?second:first;
    File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=new[]{active},SelectedId=active.Id}));libraryField.SetValue(window,new InstanceLibrary(fixtureFile));
   }
   if(page.StartsWith("InstanceSettings")){
    var active=page=="InstanceSettingsLongName"?second:page=="InstanceSettingsMissing"?missing:first;
    File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=new[]{first,second,missing},SelectedId=active.Id}));libraryField.SetValue(window,new InstanceLibrary(fixtureFile));
   }
   typeof(MainWindow).GetField("offlineHomeMode",BindingFlags.NonPublic|BindingFlags.Instance)?.SetValue(window,false);
   if(page=="LocalSkin"||page=="AdvancedLaunch"||page=="RuntimeCompatibility"){typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"设置","游戏"});root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"启动与内存设置")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,page=="LocalSkin"?"皮肤":"高级")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
   else if(page=="GlobalLaunchDefaults"||page.StartsWith("MemoryAllocation"))typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"设置","游戏"});
   else if(page.StartsWith("Account")){
    typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"设置","账号"});
    var method=typeof(MainWindow).GetMethod(page.StartsWith("AccountPermission")?"PopulateMultiplayerPermissions":"PopulateAccountStatus",BindingFlags.NonPublic|BindingFlags.Instance);if(method!=null){var panel=(StackPanel)Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28).Content;method.Invoke(window,page.StartsWith("AccountPermission")?new object[]{panel,page.EndsWith("Restricted"),false}:new object[]{panel,page=="AccountExpiredPreview"});}
   }
   else if(page.StartsWith("ResourceCenter")){
    File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=new[]{first,second},SelectedId=first.Id}));libraryField.SetValue(window,new InstanceLibrary(fixtureFile));typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"资源",page.EndsWith("Shaders")?"光影包":"Mod"});
    if(page.EndsWith("Empty")){var method=typeof(MainWindow).GetMethod("PopulateResourceCenter",BindingFlags.NonPublic|BindingFlags.Instance);if(method!=null){var panel=(StackPanel)Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28).Content;method.Invoke(window,new object[]{panel,"Mod",true});}}
   }
   else if(page.StartsWith("OfflineHome")){
    File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=page.EndsWith("Empty")?Array.Empty<GameInstance>():new[]{first,second,missing},SelectedId=page.EndsWith("LongName")?second.Id:page.EndsWith("Missing")?missing.Id:first.Id}));libraryField.SetValue(window,new InstanceLibrary(fixtureFile));
    var method=typeof(MainWindow).GetMethod("ShowOfflineHome",BindingFlags.NonPublic|BindingFlags.Instance);if(method==null){Console.WriteLine("MISSING: offline home");failures++;typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"启动",null});}else method.Invoke(window,null);
   }
   else if(page.StartsWith("FirstRunSetup")){libraryField.SetValue(window,new InstanceLibrary(Path.Combine(fixtureRoot,"empty.json")));typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"启动",null});}
   else if(page.StartsWith("AppearanceBackground")){
    typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"外观","背景图片"});
    if(page.EndsWith("Staged")||page.EndsWith("Invalid")){var method=typeof(MainWindow).GetMethod("PopulateAppearanceBackground",BindingFlags.NonPublic|BindingFlags.Instance);if(method!=null){var panel=(StackPanel)Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28).Content;method.Invoke(window,new object?[]{panel,page.EndsWith("Invalid")?new byte[]{1,2,3}:File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"assets","arctic.png"))});}}
   }
   else if(page.StartsWith("AppearanceThemes"))typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"外观","主题与颜色"});
   else if(page.StartsWith("ImportPack")||page.StartsWith("ImportTarget")){
    var pack=Path.Combine(fixtureRoot,page+".zip");using(var zip=System.IO.Compression.ZipFile.Open(pack,System.IO.Compression.ZipArchiveMode.Create)){using var writer=new StreamWriter(zip.CreateEntry(page=="ImportPackMissing"?"readme.txt":"manifest.json").Open());writer.Write("{}");}
    var result=PackInspection.Read(pack);var method=typeof(MainWindow).GetMethod(page.StartsWith("ImportTarget")?"ShowImportTarget":"ShowPackInspection",BindingFlags.NonPublic|BindingFlags.Instance);
    if(method is null){typeof(MainWindow).GetMethod("ShowImport",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,null);Console.WriteLine("MISSING: pack inspection UI");failures++;}
    else if(page.StartsWith("ImportTarget")){var target=Path.Combine(fixtureRoot,page=="ImportTargetConflict"?"target-existing":"target-empty");Directory.CreateDirectory(target);if(page=="ImportTargetConflict")File.WriteAllText(Path.Combine(target,"keep.txt"),"keep");method.Invoke(window,new object[]{result,target});}
    else method.Invoke(window,new object[]{result});
   }
   else if(page.StartsWith("InstallWizard")){libraryField.SetValue(window,new InstanceLibrary(Path.Combine(fixtureRoot,"empty.json")));typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"启动",null});}
   else if(page.StartsWith("DiagnosticLogs")||page.StartsWith("CrashDetails")||page.StartsWith("MaintenanceUpdates")){
    File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=page.EndsWith("Empty")?Array.Empty<GameInstance>():new[]{first,second},SelectedId=page.EndsWith("LongName")?second.Id:first.Id}));libraryField.SetValue(window,new InstanceLibrary(fixtureFile));
    typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"设置","诊断"});
   }
   else if(page.StartsWith("StorageManagement")||page.StartsWith("StorageMigration")||page.StartsWith("CacheCleanup")){
    typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"设置","存储"});
    if(page.EndsWith("Missing")){var storageMethod=typeof(MainWindow).GetMethod("PopulateStorageManagement",BindingFlags.NonPublic|BindingFlags.Instance);if(storageMethod!=null){var panel=(StackPanel)Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28).Content;storageMethod.Invoke(window,new object?[]{panel,Path.Combine(fixtureRoot,"missing-storage-"+new string('a',100))});}}
   }
   else if(page.StartsWith("ConnectionDiagnostics")){typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"设置","诊断"});root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"查看连接诊断")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}
   else if(page=="ResourcePreferences")typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"资源","光影包"});
   else if(page=="DownloadPreferences")typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"下载","失败"});
   else if(page.StartsWith("NetworkSettings")||page.StartsWith("NetworkComponent"))typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"设置","网络"});
   else if(page.StartsWith("JavaManagement")){
    var items=page=="JavaManagementEmpty"?Array.Empty<GameInstance>():new[]{first,second};
    File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=items,SelectedId=page.EndsWith("LongName")?second.Id:first.Id}));libraryField.SetValue(window,new InstanceLibrary(fixtureFile));
    typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"设置","Java"});
   }
   else if(page.StartsWith("GlobalGameSettings"))typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"设置","游戏"});
   else if(page.StartsWith("InstanceSettings"))typeof(MainWindow).GetMethod("ShowInstancePage",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object[]{"设置"});
   else if(page.StartsWith("DataPacks")){
    var worldDirectory=Path.Combine(fixtureRoot,"saves",page=="DataPacksLongName"?"世界-"+new string('界',32):page=="DataPacksEmpty"?"empty-data-world":page=="DataPacksMissing"?"missing-data-world":"data-world");
    if(page!="DataPacksMissing"){
     Directory.CreateDirectory(worldDirectory);File.WriteAllText(Path.Combine(worldDirectory,"level.dat"),"world fixture unchanged");
     if(page!="DataPacksEmpty"){var packs=Path.Combine(worldDirectory,"datapacks");Directory.CreateDirectory(packs);File.WriteAllText(Path.Combine(packs,"Explore.ZIP"),"candidate");File.WriteAllText(Path.Combine(packs,"Recipes.zip"),"candidate");var folder=Path.Combine(packs,"Ruins");Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"pack.mcmeta"),"candidate");if(page=="DataPacksLongName")File.WriteAllText(Path.Combine(packs,"00-"+new string('a',90)+".zip"),"candidate");}
    }
    var active=page=="DataPacksLongName"?first with{Name=second.Name}:first;
    File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=new[]{active,second},SelectedId=active.Id}));libraryField.SetValue(window,new InstanceLibrary(fixtureFile));
    var world=new LocalWorldFolder(Path.GetFileName(worldDirectory),worldDirectory,DateTime.UtcNow,null);
    typeof(MainWindow).GetMethod("ShowWorldDataPacks",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object[]{active,world});
   }
   else if(page.StartsWith("Shaders"))typeof(MainWindow).GetMethod("ShowInstancePage",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object[]{"光影"});
   else if(page.StartsWith("ResourcePacks"))typeof(MainWindow).GetMethod("ShowInstancePage",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object[]{"资源包"});
   else if(page.StartsWith("LocalWorlds"))typeof(MainWindow).GetMethod("ShowInstancePage",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object[]{"世界"});
   else if(page.StartsWith("LocalMods"))typeof(MainWindow).GetMethod("ShowInstancePage",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object[]{"模组"});
   else if(page.StartsWith("GameManager"))typeof(MainWindow).GetMethod("GameManager",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,null);
   else if(page.StartsWith("Home"))typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"启动",null});
   else typeof(MainWindow).GetMethod(page,BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,null);
   root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
   if(page=="GlobalGameSettingsManual"){
    Descendants(root).OfType<CheckBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="GlobalMemoryAuto").IsChecked=false;
    Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="GlobalMemoryValue").Text="8";
    Descendants(root).OfType<CheckBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="GlobalFullscreen").IsChecked=true;root.UpdateLayout();
   }
   if(page.StartsWith("JavaManagement")&&!page.Contains("Manual")){
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="Java 运行环境")){Console.WriteLine("MISSING: Java management page");failures++;}
    var auto=Descendants(root).OfType<CheckBox>().SingleOrDefault(x=>AutomationProperties.GetAutomationId(x)=="JavaAutoPreview");
    if(auto is null){Console.WriteLine("MISSING: Java auto preview");failures++;}
    else {auto.IsChecked=false;root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text.Contains("仅本页预览，未保存"))){Console.WriteLine("FAILED: Java preview disclosure");failures++;}auto.IsChecked=true;root.UpdateLayout();}
    var picker=Descendants(root).OfType<ComboBox>().SingleOrDefault(x=>AutomationProperties.GetAutomationId(x)=="JavaInstancePreview");
    if(picker is not null){if(page=="JavaManagementEmpty"&&picker.IsEnabled){Console.WriteLine("FAILED: empty Java instance picker enabled");failures++;}if(page=="JavaManagement"){var before=((InstanceLibrary)libraryField.GetValue(window)!).Selected!.Id;picker.SelectedIndex=1;root.UpdateLayout();if(((InstanceLibrary)libraryField.GetValue(window)!).Selected!.Id!=before){Console.WriteLine("FAILED: Java preview changed saved instance");failures++;}picker.SelectedIndex=0;root.UpdateLayout();}}
    if(Descendants(root).OfType<TextBlock>().Any(x=>x.Text.Contains("已检测"))){Console.WriteLine("FAILED: assumed Java detection");failures++;}
    var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: Java footer");failures++;}
   }
   if(page.Contains("JavaManagementManual")){
    var entry=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"为当前实例手动指定 →"));
    if(!entry.IsEnabled){Console.WriteLine("MISSING: Java manual entry");failures++;}
    else{
     entry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
     if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="为实例指定 Java")){Console.WriteLine("MISSING: Java manual page");failures++;}
     var path=Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="JavaOverridePath");path.Text="C:/preview-only/javaw.exe";
     Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"恢复自动匹配")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
     if(path.Text.Length!=0||path.IsEnabled){Console.WriteLine("FAILED: Java restore preview");failures++;}
     Descendants(root).OfType<RadioButton>().Single(x=>Equals(x.Content,"手动指定")).IsChecked=true;root.UpdateLayout();
     if(!path.IsEnabled||Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存实例设置")).IsEnabled){Console.WriteLine("FAILED: Java manual controls");failures++;}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: Java override footer");failures++;}
    }
   }
   if(page.StartsWith("NetworkSettings")){
    var modes=Descendants(root).OfType<RadioButton>().Where(x=>AutomationProperties.GetAutomationId(x).StartsWith("NetworkMode")).ToArray();
    if(modes.Length!=3){Console.WriteLine("MISSING: network modes");failures++;}
    else{
     modes[1].IsChecked=true;root.UpdateLayout();var discard=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"放弃更改"));
     if(!discard.IsEnabled){Console.WriteLine("FAILED: network dirty state");failures++;}discard.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
     if(modes[0].IsChecked!=true||discard.IsEnabled){Console.WriteLine("FAILED: network discard");failures++;}
     if(page=="NetworkSettingsLan")modes[1].IsChecked=true;if(page=="NetworkSettingsCross")modes[2].IsChecked=true;root.UpdateLayout();if(modes.Count(x=>x.IsChecked==true)!=1){Console.WriteLine("FAILED: network modes not exclusive");failures++;}
     if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存设置")).IsEnabled){Console.WriteLine("FAILED: network save enabled");failures++;}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: network footer");failures++;}
    }
   }
   if(page.StartsWith("NetworkComponent")){
    var modes=Descendants(root).OfType<RadioButton>().Where(x=>AutomationProperties.GetAutomationId(x).StartsWith("NetworkMode")).ToArray();modes[1].IsChecked=true;
    var entry=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"查看组件"));
    if(!entry.IsEnabled){Console.WriteLine("MISSING: network component entry");failures++;}
    else{
     entry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
     if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="联机组件")){Console.WriteLine("MISSING: network component page");failures++;}
     if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"安装组件")).IsEnabled){Console.WriteLine("FAILED: unverified component install enabled");failures++;}
     if(page=="NetworkComponentInfo"){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"检查安装信息")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text.Contains("组件来源尚未配置"))){Console.WriteLine("FAILED: missing component source feedback");failures++;}}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: component footer");failures++;}
    }
   }
   if(page.StartsWith("ConnectionDiagnostics")){
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="连接诊断")){Console.WriteLine("MISSING: connection diagnostics page");failures++;}
    var preview=Descendants(root).OfType<Button>().SingleOrDefault(x=>Equals(x.Content,"预览脱敏报告"));
    if(preview is null){Console.WriteLine("MISSING: diagnostics preview");failures++;}
    else{
     if(Descendants(root).OfType<TextBlock>().Count(x=>x.Text=="未检测")!=5){Console.WriteLine("FAILED: unknown diagnostic results");failures++;}
     if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"重新检测")).IsEnabled){Console.WriteLine("FAILED: diagnostic action enabled");failures++;}
     if(page.EndsWith("Report")){preview.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="脱敏报告预览")){Console.WriteLine("FAILED: diagnostic report preview");failures++;}if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"导出报告")).IsEnabled){Console.WriteLine("FAILED: preview report export enabled");failures++;}}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: diagnostics footer");failures++;}
    }
   }
   if(page.StartsWith("StorageManagement")){
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="存储管理")){Console.WriteLine("MISSING: storage overview");failures++;}
    else{
     if(Descendants(root).OfType<TextBlock>().Count(x=>x.Text=="未统计")!=4){Console.WriteLine("FAILED: storage assumed sizes");failures++;}
     foreach(var title in new[]{"重新扫描"})if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,title)).IsEnabled){Console.WriteLine("FAILED: storage action prematurely enabled "+title);failures++;}
     if(page.EndsWith("Missing")&&(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"打开目录")).IsEnabled||Directory.Exists(Path.Combine(fixtureRoot,"missing-storage-"+new string('a',100))))){Console.WriteLine("FAILED: missing storage directory behavior");failures++;}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: storage footer");failures++;}
    }
   }
   if(page.StartsWith("StorageMigration")&&!page.Contains("Progress")){
    var entry=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"迁移数据…"));
    if(!entry.IsEnabled){Console.WriteLine("MISSING: storage migration entry");failures++;}
    else{
     entry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
     var target=Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="MigrationTargetPreview");
     if(page.EndsWith("Target"))target.Text=Path.Combine(fixtureRoot,"uncreated-target-"+new string('a',100));root.UpdateLayout();
     if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"开始复制")).IsEnabled){Console.WriteLine("FAILED: migration copy enabled");failures++;}
     if(Descendants(root).OfType<TextBlock>().Count(x=>x.Text=="未检查")!=5){Console.WriteLine("FAILED: migration assumed checks");failures++;}
     if(target.Text.Length>0&&Directory.Exists(target.Text)){Console.WriteLine("FAILED: migration target created by preview");failures++;}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: migration footer");failures++;}
    }
   }
   if(page.StartsWith("StorageMigrationProgress")){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"迁移数据…")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    var target=Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="MigrationTargetPreview");target.Text=Path.Combine(fixtureRoot,"progress-preview-target");var preview=Descendants(root).OfType<Button>().SingleOrDefault(x=>Equals(x.Content,"预览迁移进度"));
    if(preview==null){Console.WriteLine("MISSING: migration progress preview");failures++;}
    else{
     preview.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
     if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="迁移进度预览")){Console.WriteLine("FAILED: migration progress title");failures++;}
     if(Descendants(root).OfType<ProgressBar>().Any(x=>x.Value!=0||x.IsIndeterminate)){Console.WriteLine("FAILED: fake migration progress");failures++;}
     foreach(var title in new[]{"安全取消","切换目录"})if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,title)).IsEnabled){Console.WriteLine("FAILED: migration task action enabled");failures++;}
     if(page.EndsWith("Details")){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"查看任务详情")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="迁移任务详情")){Console.WriteLine("FAILED: migration task details");failures++;}}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: migration progress footer");failures++;}
    }
   }
   if(page.StartsWith("CacheCleanup")){
    var entry=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"查看可清理项"));if(!entry.IsEnabled){Console.WriteLine("MISSING: cache cleanup entry");failures++;}
    else{
     entry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
     var options=Descendants(root).OfType<CheckBox>().Where(x=>AutomationProperties.GetAutomationId(x).StartsWith("CleanupCategory")).ToArray();var all=Descendants(root).OfType<CheckBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="CleanupAll");
     if(options.Length!=4||options[3].IsEnabled||options.Any(x=>x.IsChecked==true)){Console.WriteLine("FAILED: cleanup default/in-use state");failures++;}
     all.IsChecked=true;root.UpdateLayout();if(options.Take(3).Any(x=>x.IsChecked!=true)||options[3].IsChecked==true){Console.WriteLine("FAILED: cleanup select all");failures++;}all.IsChecked=null;root.UpdateLayout();if(options.Any(x=>x.IsChecked==true)){Console.WriteLine("FAILED: cleanup header toggle clears all");failures++;}
     if(page.EndsWith("Selected")){options[0].IsChecked=true;options[1].IsChecked=true;root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text.StartsWith("已选 2 类"))){Console.WriteLine("FAILED: cleanup selected count");failures++;}}
     if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"清理所选")).IsEnabled||Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"查看文件清单")).IsEnabled){Console.WriteLine("FAILED: unscanned cleanup action enabled");failures++;}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: cleanup footer");failures++;}
    }
   }
   if(page.StartsWith("DiagnosticLogs")){
    var search=Descendants(root).OfType<TextBox>().SingleOrDefault(x=>AutomationProperties.GetAutomationId(x)=="DiagnosticLogSearch");if(search==null){Console.WriteLine("MISSING: diagnostic logs overview");failures++;}
    else{
     search.Text="test-filter";root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="日志尚未读取，筛选尚未执行。")){Console.WriteLine("FAILED: log search disclosure");failures++;}search.Text="";root.UpdateLayout();
     var picker=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="DiagnosticLogInstance");if(page.EndsWith("Empty")&&picker.IsEnabled){Console.WriteLine("FAILED: empty log picker enabled");failures++;}if(!page.EndsWith("Empty")){var before=((InstanceLibrary)libraryField.GetValue(window)!).Selected!.Id;picker.SelectedIndex=1;root.UpdateLayout();if(((InstanceLibrary)libraryField.GetValue(window)!).Selected!.Id!=before){Console.WriteLine("FAILED: log preview changed default instance");failures++;}picker.SelectedIndex=0;root.UpdateLayout();}
     foreach(var title in new[]{"打开日志目录","预览脱敏报告"})if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,title)).IsEnabled){Console.WriteLine("FAILED: unread logs action enabled");failures++;}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: diagnostic logs footer");failures++;}
    }
   }
   if(page.StartsWith("CrashDetails")){
    var entry=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"崩溃记录"));if(!entry.IsEnabled){Console.WriteLine("MISSING: crash details entry");failures++;}
    else{
     entry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
     if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="退出码 · 未读取")){Console.WriteLine("FAILED: crash exit code unknown");failures++;}
     foreach(var title in new[]{"查看启动日志","预览脱敏报告"})if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,title)).IsEnabled){Console.WriteLine("FAILED: missing crash record action enabled");failures++;}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: crash footer");failures++;}
    }
   }
   if(page.StartsWith("MaintenanceUpdates")){
    if(page.EndsWith("FromCrash")){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"崩溃记录")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();}
    var entry=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"维护更新"));if(!entry.IsEnabled){Console.WriteLine("MISSING: maintenance entry");failures++;}
    else{
     entry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
     if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="维护与更新")){Console.WriteLine("FAILED: maintenance title");failures++;}
     foreach(var title in new[]{"检查更新","检查配置"})if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,title)).IsEnabled){Console.WriteLine("FAILED: maintenance unchecked action enabled");failures++;}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: maintenance footer");failures++;}
    }
   }
   if(page.StartsWith("InstallWizard")){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"安装游戏")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    var version=Descendants(root).OfType<RadioButton>().SingleOrDefault(x=>AutomationProperties.GetAutomationId(x)=="InstallVersion-1.21.1");
    if(version is null){Console.WriteLine("MISSING: install wizard");failures++;}
    else{
     if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"下一步")).IsEnabled){Console.WriteLine("FAILED: install version initially selected");failures++;}version.IsChecked=true;root.UpdateLayout();
     void Next(){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"下一步")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();}
     if(page!="InstallWizardVersions")Next();
     if(page=="InstallWizardConfiguration"||page=="InstallWizardConfirmation"){
      Descendants(root).OfType<RadioButton>().Single(x=>AutomationProperties.GetAutomationId(x)=="InstallLoader-Fabric").IsChecked=true;root.UpdateLayout();
      var change=Descendants(root).OfType<Button>().SingleOrDefault(x=>Equals(x.Content,"更改 Fabric 版本…"));if(change!=null){change.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="FabricVersionPreview").SelectedIndex=0;}Next();
      var name=Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="InstallInstanceName");name.Text=" ";root.UpdateLayout();if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"下一步")).IsEnabled){Console.WriteLine("FAILED: empty install name allowed");failures++;}name.Text="测试独立实例";
      var memory=Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="InstallMemoryValue");var automatic=Descendants(root).OfType<CheckBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="InstallMemoryAuto");if(memory.IsEnabled){Console.WriteLine("FAILED: automatic install memory input");failures++;}automatic.IsChecked=false;memory.Text="6";root.UpdateLayout();if(!memory.IsEnabled){Console.WriteLine("FAILED: manual install memory input");failures++;}
      if(page=="InstallWizardConfirmation"){Next();if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"开始安装")).IsEnabled){Console.WriteLine("FAILED: unverified install enabled");failures++;}if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="测试独立实例")){Console.WriteLine("FAILED: install summary lost name");failures++;}}
     }
     if(page=="InstallWizardFabric"){
      Descendants(root).OfType<RadioButton>().Single(x=>AutomationProperties.GetAutomationId(x)=="InstallLoader-Fabric").IsChecked=true;root.UpdateLayout();
      var change=Descendants(root).OfType<Button>().SingleOrDefault(x=>Equals(x.Content,"更改 Fabric 版本…"));if(change is null){Console.WriteLine("MISSING: Fabric version detail");failures++;}
      else{if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"下一步")).IsEnabled){Console.WriteLine("FAILED: Fabric missing version allowed");failures++;}change.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();var combo=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="FabricVersionPreview");if(combo.SelectedIndex!=-1){Console.WriteLine("FAILED: Fabric version preselected");failures++;}combo.SelectedIndex=0;root.UpdateLayout();if(!Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"下一步")).IsEnabled){Console.WriteLine("FAILED: Fabric preview selection");failures++;}}
     }
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: wizard footer "+page);failures++;}
     if(((InstanceLibrary)libraryField.GetValue(window)!).Items.Count!=0){Console.WriteLine("FAILED: wizard created instance");failures++;}
    }
   }
   if(page.StartsWith("ImportTarget")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"开始导入"))){
    if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"开始导入")).IsEnabled){Console.WriteLine("FAILED: target preview import enabled");failures++;}var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: import target footer");failures++;}
   }
   if(page.StartsWith("ImportPack")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"重新选择文件"))){var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: import pack footer");failures++;}}
   if(page=="ImportPackFound")
   {
    var confirmPack = Descendants(root).OfType<Button>().SingleOrDefault(x => Equals(x.Content, "确认并导入"));
    if (confirmPack is null || confirmPack.IsEnabled
     || !Descendants(root).OfType<TextBlock>().Any(x => x.Text.Contains("manifest.json"))
     || !Descendants(root).OfType<Button>().Any(x => Equals(x.Content, "检查目录")))
    { Console.WriteLine("FAILED: import review should expose manifest and directory check only"); failures++; }
   }
   if(page.StartsWith("AppearanceThemes")){
    var input=Descendants(root).OfType<TextBox>().SingleOrDefault(x=>AutomationProperties.GetAutomationId(x)=="ThemeHexPreview");if(input==null){Console.WriteLine("MISSING: appearance themes page");failures++;}
    else{
     var originalRoot=((Grid)window.FindName("Root")).Background;var originalScenery=((Border)window.FindName("Scenery")).Background;
     if(Descendants(root).OfType<Button>().Count(x=>AutomationProperties.GetAutomationId(x).StartsWith("ThemePreset-"))!=8){Console.WriteLine("FAILED: theme preset count");failures++;}
     var preview=Descendants(root).OfType<Border>().Single(x=>AutomationProperties.GetAutomationId(x)=="ThemePreviewAccent");input.Text="#73CECC";root.UpdateLayout();var brush=preview.Background;input.Text="invalid";root.UpdateLayout();if(!ReferenceEquals(brush,preview.Background)){Console.WriteLine("FAILED: invalid hex changed preview");failures++;}
     var reduced=Descendants(root).OfType<CheckBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="ThemeReducedMotion");var animation=Descendants(root).OfType<CheckBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="ThemeAnimationPreview");reduced.IsChecked=true;root.UpdateLayout();if(animation.IsEnabled||animation.IsChecked==true){Console.WriteLine("FAILED: reduced motion preview");failures++;}
     Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"恢复默认")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();if(input.Text!="#1677FF"||reduced.IsChecked==true){Console.WriteLine("FAILED: theme preview restore");failures++;}
     if(page.EndsWith("Custom")){input.Text="#73CECC";reduced.IsChecked=true;root.UpdateLayout();}
     if(!ReferenceEquals(originalRoot,((Grid)window.FindName("Root")).Background)||!ReferenceEquals(originalScenery,((Border)window.FindName("Scenery")).Background)){Console.WriteLine("FAILED: theme preview changed application background");failures++;}
     if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存外观")).IsEnabled){Console.WriteLine("FAILED: theme save prematurely enabled");failures++;}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: theme footer");failures++;}
    }
   }
   if(page.StartsWith("AppearanceBackground")){
    var image=Descendants(root).OfType<RadioButton>().SingleOrDefault(x=>Equals(x.Content,"本地图片"));if(image is null){Console.WriteLine("MISSING: appearance background page");failures++;}
    else{
     var original=((Border)window.FindName("Scenery")).Background;var save=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存背景图片"));if(save.IsEnabled!=page.EndsWith("Staged")){Console.WriteLine("FAILED: staged background save state");failures++;}
     Descendants(root).OfType<RadioButton>().Single(x=>Equals(x.Content,"纯色")).IsChecked=true;root.UpdateLayout();if(save.IsEnabled){Console.WriteLine("FAILED: preview color save enabled");failures++;}image.IsChecked=true;
     var slogan=Descendants(root).OfType<CheckBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="BackgroundSloganPreview");slogan.IsChecked=false;root.UpdateLayout();if(Descendants(root).OfType<TextBlock>().Single(x=>AutomationProperties.GetAutomationId(x)=="BackgroundPreviewSlogan").Visibility!=Visibility.Collapsed){Console.WriteLine("FAILED: background slogan toggle");failures++;}slogan.IsChecked=true;
     if(page.EndsWith("Staged")){Descendants(root).OfType<Slider>().Single(x=>AutomationProperties.GetAutomationId(x)=="BackgroundBlurPreview").Value=8;Descendants(root).OfType<Slider>().Single(x=>AutomationProperties.GetAutomationId(x)=="BackgroundShadePreview").Value=35;root.UpdateLayout();var surface=Descendants(root).OfType<Border>().Single(x=>AutomationProperties.GetAutomationId(x)=="BackgroundPreviewSurface");if(surface.Effect is not System.Windows.Media.Effects.BlurEffect effect||effect.Radius!=4||Math.Abs(Descendants(root).OfType<Border>().Single(x=>AutomationProperties.GetAutomationId(x)=="BackgroundPreviewShade").Opacity-.35)>.001){Console.WriteLine("FAILED: background blur/shade preview");failures++;}}
     if(!ReferenceEquals(original,((Border)window.FindName("Scenery")).Background)){Console.WriteLine("FAILED: background preview changed application");failures++;}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: background footer");failures++;}
    }
   }
   if(page.StartsWith("FirstRunSetup")){
    var entry=Descendants(root).OfType<Button>().SingleOrDefault(x=>Equals(x.Content,"首次配置引导"));if(entry==null){Console.WriteLine("MISSING: first run entry");failures++;}
    else{
     entry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
     if(page!="FirstRunSetup"){var path=page.EndsWith("Missing")?Path.Combine(fixtureRoot,"uncreated-first-run-"+new string('a',80)):fixtureRoot;typeof(MainWindow).GetMethod("ShowFirstRunSetup",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{path,FirstRunDirectoryProbe.Read(path)});root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(Directory.Exists(Path.Combine(fixtureRoot,"uncreated-first-run-"+new string('a',80)))){Console.WriteLine("FAILED: setup created missing directory");failures++;}}
     if(!Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"下一步")).IsEnabled){Console.WriteLine("FAILED: setup cannot continue using current storage");failures++;}
     var card=Descendants(root).OfType<Border>().Single(x=>AutomationProperties.GetAutomationId(x)=="FirstRunSetupCard");if(card.TranslatePoint(new Point(0,card.ActualHeight),root).Y>738){Console.WriteLine("OVERFLOW: first run card");failures++;}
    }
   }
   if(page.StartsWith("OfflineHome")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"返回普通首页"))){
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text.Contains("未检测互联网连接"))){Console.WriteLine("FAILED: offline mode mistaken for detection");failures++;}
    foreach(var button in Descendants(root).OfType<Button>().Where(x=>Equals(x.Content,"启动本地游戏")||Equals(x.Content,"在线查询")||Equals(x.Content,"安装游戏")))if(button.IsEnabled){Console.WriteLine("FAILED: offline unavailable action enabled");failures++;}
    var surface=(FrameworkElement)window.FindName("Surface");foreach(var border in Descendants(surface).OfType<Border>().Where(x=>AutomationProperties.GetAutomationId(x).StartsWith("OfflinePanel")))if(border.TranslatePoint(new Point(0,border.ActualHeight),root).Y>738){Console.WriteLine("OVERFLOW: offline panels");failures++;}
   }
   if(page.StartsWith("ResourceCenter")){
    var search=Descendants(root).OfType<TextBox>().SingleOrDefault(x=>AutomationProperties.GetAutomationId(x)=="ResourceSearchInput");if(search==null){Console.WriteLine("MISSING: resource search states");failures++;}
    else{
     var loader=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="ResourceLoaderFilter");if(page.EndsWith("Shaders")&&loader.IsEnabled){Console.WriteLine("FAILED: shader loader filter enabled");failures++;}
     if(page.EndsWith("Unavailable")){Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="ResourceSourceFilter").SelectedIndex=1;search.Text="test-query";Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"搜索")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="暂时无法查询资源")){Console.WriteLine("FAILED: unavailable search shown as empty");failures++;}}
     if(page.EndsWith("Empty")&&!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="没有找到匹配的资源")){Console.WriteLine("FAILED: resource empty layout");failures++;}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: resource footer");failures++;}
    }
   }
   if(page.StartsWith("Account")){
    var title=page.StartsWith("AccountPermission")?"重新检查权限":page=="AccountExpiredPreview"?"重新登录":"微软账号登录";var action=Descendants(root).OfType<Button>().SingleOrDefault(x=>Equals(x.Content,title));if(action==null){Console.WriteLine("MISSING: account states");failures++;}
    else{
     if(action.IsEnabled){Console.WriteLine("FAILED: unconnected account action enabled");failures++;}
     if(Descendants(root).OfType<PasswordBox>().Any()||Descendants(root).OfType<TextBox>().Any()){Console.WriteLine("FAILED: account page collects credentials");failures++;}
     if(Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="有效"||x.Text=="已检测到")){Console.WriteLine("FAILED: assumed account authorization");failures++;}
     var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: account footer");failures++;}
    }
   }
   if(page=="GlobalLaunchDefaults"||page.StartsWith("MemoryAllocation")){
    var entry=Descendants(root).OfType<Button>().SingleOrDefault(x=>Equals(x.Content,"启动与内存设置"));if(entry==null){Console.WriteLine("MISSING: global launch settings entry");failures++;}
    else{
     entry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
     if(page=="GlobalLaunchDefaults"){var mode=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="LaunchWindowMode");var width=Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="LaunchWindowWidth");mode.SelectedIndex=2;root.UpdateLayout();if(width.IsEnabled){Console.WriteLine("FAILED: launch fullscreen dimensions");failures++;}mode.SelectedIndex=1;root.UpdateLayout();var title=Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="LaunchDefaultTitle");title.Text="预览标题";Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"内存")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"启动行为")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="LaunchDefaultTitle").Text!="预览标题"){Console.WriteLine("FAILED: launch tabs lost draft");failures++;}}
     else{Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"内存")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();var value=Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="MemoryHeapPreview");if(value.IsEnabled){Console.WriteLine("FAILED: auto heap input enabled");failures++;}if(page.EndsWith("Manual")){Descendants(root).OfType<RadioButton>().Single(x=>Equals(x.Content,"自定义")).IsChecked=true;value.Text="NaN";root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text.StartsWith("请输入1–32"))){Console.WriteLine("FAILED: invalid heap preview feedback");failures++;}value.Text="8";root.UpdateLayout();if(!value.IsEnabled){Console.WriteLine("FAILED: manual heap input disabled");failures++;}}
     }
     if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存设置")).IsEnabled){Console.WriteLine("FAILED: launch defaults save enabled");failures++;}var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: launch/memory footer");failures++;}
    }
   }
   if(page=="LocalSkin"){if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="本地身份与皮肤")||Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存设置")).IsEnabled){Console.WriteLine("FAILED: local skin state");failures++;}var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: local skin");failures++;}}
   if(page=="AdvancedLaunch"){if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"检查参数")).IsEnabled||Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存设置")).IsEnabled){Console.WriteLine("FAILED: advanced actions enabled");failures++;}var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: advanced launch");failures++;}}
   if(page=="AdvancedLaunch")
   {
    void ClickTask(string label)
    {
     Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,label)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    }
    TextBox TaskField(string id)=>Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)==id);
    ClickTask("配置任务…");
    var saveTask=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存到草稿"));
    TaskField("BeforeTaskTimeout").Text="0";
    if(saveTask.IsEnabled){Console.WriteLine("FAILED: before-launch accepted invalid timeout");failures++;}
    TaskField("BeforeTaskTimeout").Text="45";
    var enabled=Descendants(root).OfType<CheckBox>().Single(x=>Equals(x.Content,"本机任务草稿"));
    enabled.IsChecked=true;
    if(saveTask.IsEnabled){Console.WriteLine("FAILED: before-launch accepted missing executable");failures++;}
    var fixture=Path.Combine(fixtureRoot,"BeforeLaunch.exe");File.WriteAllText(fixture,"fixture; never executed");
    TaskField("BeforeTaskExecutable").Text=fixture;
    if(!saveTask.IsEnabled){Console.WriteLine("FAILED: before-launch valid draft not accepted");failures++;}
    root.UpdateLayout();
    var preview=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);preview.Render(root);
    var output=new PngBitmapEncoder();output.Frames.Add(BitmapFrame.Create(preview));SavePng(output,"docs/design/catalog/verification/layout-BeforeLaunchTask.png");
    ClickTask("保存到草稿");ClickTask("配置任务…");
    if(TaskField("BeforeTaskTimeout").Text!="45"){Console.WriteLine("FAILED: before-launch draft lost");failures++;}
    TaskField("BeforeTaskTimeout").Text="60";ClickTask("取消");ClickTask("配置任务…");
    if(TaskField("BeforeTaskTimeout").Text!="45"){Console.WriteLine("FAILED: before-launch cancel committed");failures++;}
    ClickTask("取消");
   }
   if(page=="RuntimeCompatibility"){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"运行时与兼容选项 →")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    var wrapper=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="LaunchWrapperPreview");wrapper.SelectedIndex=1;
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"恢复自动")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
    if(wrapper.SelectedIndex!=0||Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存设置")).IsEnabled){Console.WriteLine("FAILED: compatibility draft reset");failures++;}
    var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: compatibility footer");failures++;}
   }
   if(page=="DownloadPreferences"){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"全部任务")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="暂无下载任务")
     || Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"清除已完成记录")).IsEnabled)
    {Console.WriteLine("FAILED: download empty state");failures++;}
    var center=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);center.Render(root);
    var centerEncoder=new PngBitmapEncoder();centerEncoder.Frames.Add(BitmapFrame.Create(center));SavePng(centerEncoder,"docs/design/catalog/verification/layout-DownloadCenter.png");
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"失败")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"下载设置")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    var speed=Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="DownloadSpeedPreview");var mode=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="DownloadLimitMode");
    mode.SelectedIndex=1;speed.Text="0";root.UpdateLayout();if(!speed.IsEnabled||!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="请输入大于 0 的限速值。")){Console.WriteLine("FAILED: download limit feedback");failures++;}
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"恢复默认")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(speed.IsEnabled||speed.Text!="10"){Console.WriteLine("FAILED: download defaults");failures++;}
    mode.SelectedIndex=1;root.UpdateLayout();var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: download settings");failures++;}
   }
   if(page=="ResourcePreferences"){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"资源偏好")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    var snapshots=Descendants(root).OfType<CheckBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="ResourceSnapshotPreview");snapshots.IsChecked=true;
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"恢复默认")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
    if(snapshots.IsChecked!=false||Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存设置")).IsEnabled){Console.WriteLine("FAILED: resource preferences defaults");failures++;}
    var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: resource preferences");failures++;}
   }
   if(page=="MaintenanceUpdatesPreferences"){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"启动器偏好")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    if(Descendants(root).OfType<Button>().Any(x=>(Equals(x.Content,"检查更新")||Equals(x.Content,"保存偏好"))&&x.IsEnabled)){Console.WriteLine("FAILED: launcher preferences disabled actions");failures++;}
    var scroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(scroll.ExtentHeight>scroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: launcher preferences");failures++;}
   }
   var bitmap=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);bitmap.Render(root);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));SavePng(encoder,"docs/design/catalog/verification/layout-"+page+".png");
   if(page.Contains("JavaManagementManual")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"取消"))){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"取消")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    var returned=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="JavaInstancePreview");if(returned.SelectedIndex!=(page.EndsWith("LongName")?1:0)){Console.WriteLine("FAILED: Java override return lost instance");failures++;}
   }
   if(page.StartsWith("NetworkComponent")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"返回网络设置"))){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回网络设置")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    if(Descendants(root).OfType<RadioButton>().Single(x=>AutomationProperties.GetAutomationId(x)=="NetworkMode1").IsChecked!=true){Console.WriteLine("FAILED: component return lost mode draft");failures++;}
   }
   if(page=="ConnectionDiagnosticsReport"&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"返回连接诊断"))){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回连接诊断")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="连接诊断")){Console.WriteLine("FAILED: report return");failures++;}}
   if(page.StartsWith("StorageMigration")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"取消"))){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"取消")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="存储管理")){Console.WriteLine("FAILED: migration cancel return");failures++;}}
   if(page.StartsWith("StorageMigrationProgress")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"返回迁移确认"))){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回迁移确认")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="MigrationTargetPreview").Text!=Path.Combine(fixtureRoot,"progress-preview-target")){Console.WriteLine("FAILED: progress return lost target");failures++;}}
   if(page.StartsWith("CacheCleanup")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"返回存储管理"))){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回存储管理")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="存储管理")){Console.WriteLine("FAILED: cleanup return");failures++;}}
   if(page.StartsWith("CrashDetails")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"返回日志列表"))){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回日志列表")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();var picker=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="DiagnosticLogInstance");if(picker.SelectedIndex!=(page.EndsWith("Empty")?-1:page.EndsWith("LongName")?1:0)){Console.WriteLine("FAILED: crash return lost instance");failures++;}}
   if(page.StartsWith("MaintenanceUpdates")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"返回诊断"))){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"查看组件")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回维护更新")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="维护与更新")){Console.WriteLine("FAILED: component return maintenance");failures++;}
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回诊断")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="DiagnosticLogInstance").SelectedIndex!=0){Console.WriteLine("FAILED: maintenance return context");failures++;}
   }
   if(page=="InstallWizardConfirmation"&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"开始安装"))){
    void Back(){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"上一步")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();}
    Back();if(Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="InstallInstanceName").Text!="测试独立实例"||Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="InstallMemoryValue").Text!="6"){Console.WriteLine("FAILED: wizard back lost draft");failures++;}
    Back();Back();Descendants(root).OfType<RadioButton>().Single(x=>AutomationProperties.GetAutomationId(x)=="InstallVersion-1.20.1").IsChecked=true;Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"下一步")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(Descendants(root).OfType<RadioButton>().Single(x=>AutomationProperties.GetAutomationId(x)=="InstallLoader-原版").IsChecked!=true){Console.WriteLine("FAILED: version change kept stale loader");failures++;}
   }
   if(page=="InstallWizardVersions"&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"取消"))){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"取消")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"＋ 安装版本")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="选择游戏版本")||Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"下一步")).IsEnabled){Console.WriteLine("FAILED: manager wizard entry/reset");failures++;}}
   if(page=="InstallWizardFabric"&&Descendants(root).OfType<ComboBox>().Any(x=>AutomationProperties.GetAutomationId(x)=="FabricVersionPreview")){
    void Layout(){root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();}
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"上一步")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="Fabric 版本：0.16.9")){Console.WriteLine("FAILED: Fabric return lost version");failures++;}
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"更改 Fabric 版本…")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout();var combo=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="FabricVersionPreview");
    Descendants(root).OfType<RadioButton>().Single(x=>x.Content is string label&&label.StartsWith("原版（")).IsChecked=true;Layout();if(combo.SelectedIndex!=-1||combo.IsEnabled){Console.WriteLine("FAILED: vanilla kept Fabric version");failures++;}
    Descendants(root).OfType<RadioButton>().Single(x=>x.Content is string label&&label.StartsWith("Fabric ·")).IsChecked=true;Layout();if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"下一步")).IsEnabled){Console.WriteLine("FAILED: returning Fabric reused cleared version");failures++;}
   }
   if(page=="ImportTargetConflict"){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"使用此目录")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    if(Directory.Exists(Path.Combine(fixtureRoot,"target-existing-2"))||File.ReadAllText(Path.Combine(fixtureRoot,"target-existing","keep.txt"))!="keep"){Console.WriteLine("FAILED: suggested import target changed files");failures++;}
   }
   if(page=="ImportPackMissing"){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"查看识别详情")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回识别结果")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="无法识别此整合包")){Console.WriteLine("FAILED: pack details return");failures++;}
   }
   if(page=="ShowImport"){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"整合包文件")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="识别本地整合包")){Console.WriteLine("FAILED: pack import tab entry");failures++;}
   }
   if(page=="AppearanceBackgroundStaged"){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"取消")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存背景图片")).IsEnabled){Console.WriteLine("FAILED: background cancel kept staged image");failures++;}
   }
   if(page=="FirstRunSetupChecked")
   {
    void ClickSetup(string title)
    {
     Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,title)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    }
    void CaptureSetup(string name)
    {
     var bitmap=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);bitmap.Render(root);
     var output=new PngBitmapEncoder();output.Frames.Add(BitmapFrame.Create(bitmap));SavePng(output,"docs/design/catalog/verification/layout-"+name+".png");
    }
    ClickSetup("下一步");CaptureSetup("FirstRunGameSource");
    Descendants(root).OfType<RadioButton>().Single(x=>Equals(x.Content,"导入已有游戏")).IsChecked=true;
    ClickSetup("上一步");ClickSetup("下一步");
    if(Descendants(root).OfType<RadioButton>().Single(x=>Equals(x.Content,"导入已有游戏")).IsChecked!=true)
    {Console.WriteLine("FAILED: first run source choice lost when going back");failures++;}
    ClickSetup("下一步");CaptureSetup("FirstRunCompleted");
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="尚未登录")){Console.WriteLine("FAILED: setup completion account status");failures++;}
    ClickSetup("进入首页");
    if(Descendants(root).OfType<Border>().Any(x=>AutomationProperties.GetAutomationId(x)=="FirstRunSetupCard"))
    {Console.WriteLine("FAILED: completed setup did not return home");failures++;}
   }
   if(page.StartsWith("FirstRunSetup")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"稍后设置"))){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"稍后设置")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();if(Descendants(root).OfType<Border>().Any(x=>AutomationProperties.GetAutomationId(x)=="FirstRunSetupCard")||((InstanceLibrary)libraryField.GetValue(window)!).Items.Count!=0){Console.WriteLine("FAILED: setup dismissal changed instances/left overlay");failures++;}}
   if(page.StartsWith("OfflineHome")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"发现附近世界"))){
    if(page=="OfflineHomeInstalled"){var picker=Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="选择游戏实例");var menu=(ContextMenu)typeof(MainWindow).GetMethod("BuildHomeInstanceMenu",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object[]{picker})!;menu.Items.OfType<MenuItem>().ElementAt(1).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"返回普通首页"))){Console.WriteLine("FAILED: instance switch left offline mode");failures++;}}

    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"发现附近世界")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"开始扫描")).IsEnabled){Console.WriteLine("FAILED: LAN scan is unavailable");failures++;}
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回离线首页")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"返回普通首页"))){Console.WriteLine("FAILED: LAN return lost offline mode");failures++;}
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回普通首页")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"返回普通首页"))){Console.WriteLine("FAILED: normal home return kept offline UI");failures++;}
   }
   if(page.StartsWith("ResourceCenter")&&Descendants(root).OfType<TextBox>().Any(x=>AutomationProperties.GetAutomationId(x)=="ResourceSearchInput")){
    var search=Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="ResourceSearchInput");search.Text="keep-keyword";var version=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="ResourceVersionFilter");version.SelectedIndex=1;Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"清除筛选")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();if(version.SelectedIndex!=0||search.Text!="keep-keyword"){Console.WriteLine("FAILED: clear resource filters");failures++;}
   }
   if(page=="ResourceCenterShaders"){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"管理本地资源")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text.EndsWith(" / 光影"))){Console.WriteLine("FAILED: resource local shader destination");failures++;}
   }
   if(page=="ResourceCenterInitial")
   {
    void ClickResource(string label)
    {
     Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,label)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    }
    void CaptureResource(string name)
    {
     var bitmap=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);bitmap.Render(root);
     var output=new PngBitmapEncoder();output.Frames.Add(BitmapFrame.Create(bitmap));SavePng(output,"docs/design/catalog/verification/layout-"+name+".png");
    }
    ClickResource("预览版本与依赖");CaptureResource("ResourceVersionPreview");
    var targets=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetName(x)=="目标实例");
    targets.SelectedIndex=2;
    if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"下一步：确认依赖")).IsEnabled)
    {Console.WriteLine("FAILED: incompatible example target accepted");failures++;}
    targets.SelectedIndex=0;
    Descendants(root).OfType<RadioButton>().Single(x=>AutomationProperties.GetName(x)=="选择 v2.3.1").IsChecked=true;
    ClickResource("下一步：确认依赖");
    var optional=Descendants(root).OfType<CheckBox>().Single(x=>AutomationProperties.GetName(x)=="选择配套素材包");
    optional.IsChecked=true;root.UpdateLayout();CaptureResource("ResourceInstallPreview");
    var total=Descendants(root).OfType<TextBlock>().Single(x=>AutomationProperties.GetAutomationId(x)=="ResourcePreviewTotal");
    if(!total.Text.Contains("43 MB")||Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"确认下载并安装")).IsEnabled)
    {Console.WriteLine("FAILED: resource total or preview install safety");failures++;}
    ClickResource("返回版本选择");
    if(Descendants(root).OfType<RadioButton>().Single(x=>AutomationProperties.GetName(x)=="选择 v2.3.1").IsChecked!=true)
    {Console.WriteLine("FAILED: resource version selection lost");failures++;}
   }
   if(page.StartsWith("AccountPermission")&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"返回账号页"))){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回账号页")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"查看多人权限"))){Console.WriteLine("FAILED: permissions return account");failures++;}}
   if(page=="AccountExpiredPreview"){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"查看多人权限")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回账号页")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="登录会话已过期")){Console.WriteLine("FAILED: expired account preview return");failures++;}
   }
   if(page=="AccountInitial"){
    typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"启动",null});((Button)window.FindName("Account")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="账号与游戏身份")){Console.WriteLine("FAILED: header account entry");failures++;}
    void ClickAccount(string label)
    {
     Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,label)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    }
    void CaptureAccount(string name)
    {
     var bitmap=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);bitmap.Render(root);
     var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));SavePng(encoder,"docs/design/catalog/verification/layout-"+name+".png");
    }
    ClickAccount("预览浏览器授权");CaptureAccount("AccountAuthorizationPreview");
    if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"重新打开登录页")).IsEnabled
     || Descendants(root).OfType<PasswordBox>().Any()){Console.WriteLine("FAILED: authorization preview exposed login");failures++;}
    ClickAccount("关闭预览");
    ClickAccount("预览资格缺失");CaptureAccount("AccountEntitlementPreview");
    if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"加入已验证房间")).IsEnabled
     || !Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="未检测到 · 预览")){Console.WriteLine("FAILED: entitlement preview permitted verified join");failures++;}
    ClickAccount("返回账号概览");
   }
   if(page=="GlobalLaunchDefaults"&&Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"恢复默认"))){Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"恢复默认")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();if(Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="LaunchDefaultTitle").Text!=""){Console.WriteLine("FAILED: launch restore defaults");failures++;}}
   if(page=="MemoryAllocationManual"){
    void Layout(){root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();}Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"启动行为")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout();Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"内存")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout();if(Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="MemoryHeapPreview").Text!="8"){Console.WriteLine("FAILED: memory tabs lost draft");failures++;}Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"取消")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Layout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="游戏设置")){Console.WriteLine("FAILED: memory cancel return");failures++;}
   }
   if(page=="ResourcePreferences"){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"取消")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="资源 / 光影包")){Console.WriteLine("FAILED: resource preferences return category");failures++;}
   }
   if(page.StartsWith("Home")){
    var input=Descendants(root).OfType<TextBox>().Single(x=>Equals(x.ToolTip,"输入8位房间号"));
    var point=input.TranslatePoint(new Point(input.ActualWidth/2,input.ActualHeight/2),root);
    DependencyObject? hit=null;
    VisualTreeHelper.HitTest(root,
     visual=>visual is UIElement element&&!element.IsHitTestVisible?HitTestFilterBehavior.ContinueSkipSelfAndChildren:HitTestFilterBehavior.Continue,
     result=>{hit=result.VisualHit;return HitTestResultBehavior.Stop;},new PointHitTestParameters(point));
    while(hit!=null&&hit!=input)hit=VisualTreeHelper.GetParent(hit);
    if(hit!=input){Console.WriteLine("BLOCKED: glass backdrop intercepts room input");failures++;}
   }
   if(page=="HomeInstalled"||page=="HomeLongName"||page=="HomeMissingDirectory"){
    var launchPanel=Descendants(root).OfType<Border>().SingleOrDefault(x=>AutomationProperties.GetAutomationId(x)=="HomeLaunchPanel");
    var joinPanel=Descendants(root).OfType<Border>().SingleOrDefault(x=>AutomationProperties.GetAutomationId(x)=="HomeJoinPanel");
    var recentPanel=Descendants(root).OfType<Border>().SingleOrDefault(x=>AutomationProperties.GetAutomationId(x)=="HomeRecentPanel");
    if(launchPanel is null||joinPanel is null||recentPanel is null||
     !(joinPanel.ActualWidth>launchPanel.ActualWidth&&launchPanel.ActualWidth>recentPanel.ActualWidth)||
     !(launchPanel.ActualHeight>joinPanel.ActualHeight&&joinPanel.ActualHeight>recentPanel.ActualHeight)||
     !(launchPanel.TranslatePoint(new Point(0,0),root).Y<joinPanel.TranslatePoint(new Point(0,0),root).Y))
    {Console.WriteLine("FAILED: H0 installed home panel proportions");failures++;}
    var picker=Descendants(root).OfType<Button>().SingleOrDefault(x=>AutomationProperties.GetName(x)=="选择游戏实例");
    if(picker==null){Console.WriteLine("MISSING: installed-home instance selector");failures++;}
    var start=Descendants(root).OfType<Button>().Single(x=>x.Content is string label&&label.Contains("启动本地游戏"));
    var selected=((InstanceLibrary)libraryField.GetValue(window)!).Selected!;
    if(start.IsEnabled != Directory.Exists(selected.GameDirectory)){Console.WriteLine("FAILED: game launch availability differs from selected directory");failures++;}
    var name=Descendants(root).OfType<TextBlock>().FirstOrDefault(x=>x.Text==selected.Name);
    if(name==null||name.TranslatePoint(new Point(name.ActualWidth,0),root).X>350){Console.WriteLine("OVERFLOW: instance name escapes its panel");failures++;}
   }
   if(page.StartsWith("GameManager")&&page!="GameManagerEmpty"){
    var nav=(StackPanel)window.FindName("Nav");
    var active=(Button)nav.Children[0];
    if(active.FontWeight!=FontWeights.SemiBold||active.BorderBrush==Brushes.Transparent||
     nav.Children.OfType<Button>().Skip(1).Any(x=>x.FontWeight==FontWeights.SemiBold))
    {Console.WriteLine("FAILED: M0 active primary navigation");failures++;}
    var selected=((InstanceLibrary)libraryField.GetValue(window)!).Selected!;
    var heading=Descendants(root).OfType<TextBlock>().FirstOrDefault(x=>x.Text==selected.Name&&x.FontSize>=23);
    if(heading==null||heading.ActualHeight>36||heading.TranslatePoint(new Point(heading.ActualWidth,0),root).X>1068){Console.WriteLine("OVERFLOW: game-manager title");failures++;}
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="背景示意 · 非存档截图")){Console.WriteLine("MISSING: honest world preview label");failures++;}
   }
   foreach(var text in Descendants(root).OfType<TextBlock>()){
    if(text.Visibility!=Visibility.Visible||string.IsNullOrEmpty(text.Text)||text.ActualHeight==0)continue;
    var formatted=new FormattedText(text.Text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch),text.FontSize,Brushes.Black,1);
    if(text.ActualHeight+.5<formatted.Height){Console.WriteLine($"CLIPPED {page}: {text.Text} actual={text.ActualHeight:F2} expected={formatted.Height:F2}");failures++;}
   }
   if(page=="LocalMods"){
    var toggles=Descendants(root).OfType<System.Windows.Controls.Primitives.ToggleButton>().ToArray();
    if(toggles.Length!=4||toggles.Count(x=>x.IsChecked==true)!=3||toggles.Any(x=>x.IsEnabled)){Console.WriteLine("FAILED: readonly mod file states");failures++;}
    var search=Descendants(root).OfType<TextBox>().Single(x=>Equals(x.ToolTip,"搜索本地模组"));search.Text="legacy";root.UpdateLayout();
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text.StartsWith("显示 1 / 4"))){Console.WriteLine("FAILED: mod search");failures++;}
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"已启用 3")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="没有匹配的模组文件")){Console.WriteLine("FAILED: mod filter with query");failures++;}
    search.Text="";root.UpdateLayout();
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text.StartsWith("显示 3 / 4"))){Console.WriteLine("FAILED: enabled mods count");failures++;}
   }
   if(page=="LocalWorlds"){
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"预览恢复确认")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    root.UpdateLayout();
    var restoreCard=Descendants(root).OfType<Border>().Single(x=>AutomationProperties.GetAutomationId(x)=="WorldRestorePreview");
    if(Descendants(restoreCard).OfType<Button>().Single(x=>Equals(x.Content,"备份并恢复")).IsEnabled)
    {Console.WriteLine("FAILED: world restore allowed without verified backup");failures++;}
    var restoreBitmap=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);restoreBitmap.Render(root);
    var restoreEncoder=new PngBitmapEncoder();restoreEncoder.Frames.Add(BitmapFrame.Create(restoreBitmap));SavePng(restoreEncoder,"docs/design/catalog/verification/layout-WorldRestorePreview.png");
    Descendants(restoreCard).OfType<Button>().Single(x=>Equals(x.Content,"取消")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    root.UpdateLayout();
    var backup=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"创建备份"));if(backup.IsEnabled){Console.WriteLine("UNEXPECTED: backup enabled before runtime checks");failures++;}
    Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="选择世界 02-建造试验场").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="02-建造试验场"&&x.FontSize==23)){Console.WriteLine("FAILED: world selection detail");failures++;}
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="尚未读取备份记录")){Console.WriteLine("FAILED: truthful backup state");failures++;}
   }
   if(page=="ResourcePacks"){
    foreach(var filename in new[]{"A-北境纹理.zip","B-柔光方块.zip"}){Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="加入顺序草稿 "+filename).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();}
    Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="上移 B-柔光方块.zip").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
    var firstLabel=Descendants(root).OfType<TextBlock>().Single(x=>x.Text=="A-北境纹理.zip");var secondLabel=Descendants(root).OfType<TextBlock>().Single(x=>x.Text=="B-柔光方块.zip");
    if(secondLabel.TranslatePoint(new Point(),root).Y>=firstLabel.TranslatePoint(new Point(),root).Y){Console.WriteLine("FAILED: resource-pack draft reordering");failures++;}
    if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存顺序")).IsEnabled){Console.WriteLine("UNEXPECTED: pack configuration save enabled");failures++;}
    var pageScroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);
    if(pageScroll.ExtentHeight>pageScroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: resource-pack draft page pushes footer below viewport");failures++;}
    var draftBitmap=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);draftBitmap.Render(root);var draftEncoder=new PngBitmapEncoder();draftEncoder.Frames.Add(BitmapFrame.Create(draftBitmap));SavePng(draftEncoder,"docs/design/catalog/verification/layout-ResourcePacksDraft.png");
    Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="下移 B-柔光方块.zip").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
    var afterDownFirst=Descendants(root).OfType<TextBlock>().Single(x=>x.Text=="A-北境纹理.zip");var afterDownSecond=Descendants(root).OfType<TextBlock>().Single(x=>x.Text=="B-柔光方块.zip");
    if(afterDownFirst.TranslatePoint(new Point(),root).Y>=afterDownSecond.TranslatePoint(new Point(),root).Y){Console.WriteLine("FAILED: resource-pack move down");failures++;}
    Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="移出草稿 A-北境纹理.zip").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="顺序草稿（1）")){Console.WriteLine("FAILED: remove resource pack from draft");failures++;}
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"放弃更改")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="顺序草稿（0）")||File.ReadAllText(Path.Combine(fixtureRoot,"options.txt"))!="unchanged fixture configuration"){Console.WriteLine("FAILED: pack draft reset / no game writes");failures++;}
   }
   if(page=="Shaders"){
    var radio=Descendants(root).OfType<RadioButton>().ToArray();if(radio.Length!=4||radio.Any(x=>x.IsEnabled||x.IsChecked==true)){Console.WriteLine("UNEXPECTED: shader choice enabled or assumed active");failures++;}
    var pageScroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(pageScroll.ExtentHeight>pageScroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: shader footer");failures++;}
    var search=Descendants(root).OfType<TextBox>().Single(x=>Equals(x.ToolTip,"搜索本地光影"));search.Text="Northern";root.UpdateLayout();
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text.StartsWith("显示 1 / 3"))||!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="不使用光影")){Console.WriteLine("FAILED: shader search / default row");failures++;}
    search.Text="missing-name";root.UpdateLayout();if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="没有匹配的光影文件")){Console.WriteLine("FAILED: shader search empty state");failures++;}
   }
   if(page=="DataPacks"){
    var switches=Descendants(root).OfType<CheckBox>().ToArray();if(switches.Length!=3||switches.Any(x=>x.IsEnabled||x.IsChecked!=null)){Console.WriteLine("UNEXPECTED: datapack active states assumed");failures++;}
    if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"备份并应用更改")).IsEnabled){Console.WriteLine("UNEXPECTED: datapack apply enabled");failures++;}
    var pageScroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(pageScroll.ExtentHeight>pageScroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: datapack footer");failures++;}
    Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="返回世界管理").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="data-world"&&x.FontSize==23)){Console.WriteLine("FAILED: returning from datapacks lost selected world");failures++;}
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"数据包管理")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetAutomationId(x)=="Instance-long").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
    if(Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="data-world · 数据包")||!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="启动 / "+second.Name+" / 世界")){Console.WriteLine("FAILED: datapack context survived different instance selection");failures++;}
   }
   if(page=="InstanceSettings"){
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="实例独立设置")){Console.WriteLine("MISSING: instance settings page");failures++;}
    var memoryOverride=Descendants(root).OfType<Button>().SingleOrDefault(x=>AutomationProperties.GetName(x)=="覆盖 内存分配");
    if(memoryOverride==null){Console.WriteLine("MISSING: per-instance override control");failures++;}
    else{
     var originalOptions=File.ReadAllText(Path.Combine(fixtureRoot,"options.txt"));
     memoryOverride.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
     var memory=Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="InstanceSetting-memory");memory.Text="8192";
     Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="覆盖 游戏窗口标题").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
     if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存实例设置")).IsEnabled){Console.WriteLine("UNEXPECTED: settings persistence enabled");failures++;}
     var pageScroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(pageScroll.ExtentHeight>pageScroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: instance settings footer");failures++;}
     var draftBitmap=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);draftBitmap.Render(root);var draftEncoder=new PngBitmapEncoder();draftEncoder.Frames.Add(BitmapFrame.Create(draftBitmap));SavePng(draftEncoder,"docs/design/catalog/verification/layout-InstanceSettingsDraft.png");
     Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="恢复继承 内存分配").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
     if(Descendants(root).OfType<TextBox>().Any(x=>AutomationProperties.GetAutomationId(x)=="InstanceSetting-memory")||!Descendants(root).OfType<TextBox>().Any(x=>AutomationProperties.GetAutomationId(x)=="InstanceSetting-title")){Console.WriteLine("FAILED: restore one override affected other fields");failures++;}
     Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"取消")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
     if(Descendants(root).OfType<TextBox>().Any(x=>AutomationProperties.GetAutomationId(x).StartsWith("InstanceSetting-"))||File.ReadAllText(Path.Combine(fixtureRoot,"options.txt"))!=originalOptions){Console.WriteLine("FAILED: settings cancel / no game writes");failures++;}
    }
   }
   if(page=="GlobalGameSettings"){
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="游戏设置")){Console.WriteLine("MISSING: global game settings page");failures++;}
    if(!Descendants(root).OfType<CheckBox>().Any(x=>AutomationProperties.GetAutomationId(x)=="GlobalMemoryAuto")){Console.WriteLine("MISSING: global automatic memory control");failures++;}
    var automatic=Descendants(root).OfType<CheckBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="GlobalMemoryAuto");var memory=Descendants(root).OfType<TextBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="GlobalMemoryValue");var unit=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="GlobalMemoryUnit");var fullscreen=Descendants(root).OfType<CheckBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="GlobalFullscreen");var size=Descendants(root).OfType<ComboBox>().Single(x=>AutomationProperties.GetAutomationId(x)=="GlobalWindowSize");
    if(memory.IsEnabled||unit.IsEnabled){Console.WriteLine("FAILED: automatic memory manual controls");failures++;}automatic.IsChecked=false;if(!memory.IsEnabled||!unit.IsEnabled){Console.WriteLine("FAILED: manual memory preview");failures++;}memory.Text="8";fullscreen.IsChecked=true;if(size.IsEnabled){Console.WriteLine("FAILED: fullscreen disables window size");failures++;}
    if(Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"保存设置")).IsEnabled){Console.WriteLine("UNEXPECTED: global settings save enabled");failures++;}
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"放弃更改")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.UpdateLayout();
    if(automatic.IsChecked!=true||memory.Text!="4"||fullscreen.IsChecked!=false||!size.IsEnabled){Console.WriteLine("FAILED: discard global game preview");failures++;}
    var pageScroll=Descendants(root).OfType<ScrollViewer>().First(x=>x.Padding.Left==28);if(pageScroll.ExtentHeight>pageScroll.ViewportHeight+1){Console.WriteLine("OVERFLOW: global game settings footer");failures++;}
   }
   if(page=="HomeMissingDirectory"&&!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="游戏目录不可用")){Console.WriteLine("MISSING: unavailable-directory feedback");failures++;}
   if(page=="HomeInstalled"){
    var picker=Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="选择游戏实例");
    var menu=(ContextMenu)typeof(MainWindow).GetMethod("BuildHomeInstanceMenu",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object[]{picker})!;
    var choice=menu.Items.OfType<MenuItem>().Single(x=>AutomationProperties.GetName(x)==second.Name);
    choice.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
    if(new InstanceLibrary(fixtureFile).Selected?.Id!=second.Id){Console.WriteLine("FAILED: selecting an instance did not persist");failures++;}
   }
  }
  typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"启动",null});
  var roomInput=Descendants(root).OfType<TextBox>().Single(x=>Equals(x.ToolTip,"输入8位房间号"));
  var findRoom=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"查找房间"));
  roomInput.Text="abcdefgh";findRoom.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="请输入8位数字房间号。"&&x.FontSize>=12)){Console.WriteLine("MISSING: inline room-number error");failures++;}
  roomInput.Text="١٢٣٤٥٦٧٨";findRoom.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="请输入8位数字房间号。"&&x.FontSize>=12)){Console.WriteLine("FAILED: non-ASCII digits accepted");failures++;}
  roomInput.Text="123";
  if(Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="请输入8位数字房间号。")){Console.WriteLine("STALE: room error survives editing");failures++;}
  foreach(var category in new[]{"Mod","整合包","资源包","光影包","数据包"}){
   typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"启动",null});
   Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)==category).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
   if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="资源 / "+category)){Console.WriteLine("FAILED: resource shortcut "+category);failures++;}
  }
  typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"启动",null});
  Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="背景").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="背景与可读性")){Console.WriteLine("FAILED: background shortcut destination");failures++;}
  libraryField.SetValue(window,new InstanceLibrary(Path.Combine(fixtureRoot,"empty.json")));
  typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"启动",null});
  var manageEntry=Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetName(x)=="管理我的游戏");manageEntry.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="启动 / 游戏管理")){Console.WriteLine("FAILED: empty-home management entry");failures++;}
  File.WriteAllText(fixtureFile,JsonSerializer.Serialize(new{Items=new[]{first,second,missing},SelectedId=first.Id}));libraryField.SetValue(window,new InstanceLibrary(fixtureFile));typeof(MainWindow).GetMethod("GameManager",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,null);
  root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  Descendants(root).OfType<Button>().Single(x=>AutomationProperties.GetAutomationId(x)=="Instance-long").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(new InstanceLibrary(fixtureFile).Selected?.Id!=second.Id){Console.WriteLine("FAILED: sidebar selection persistence");failures++;}
  root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  var modsTab=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"模组"));
  if(!modsTab.IsEnabled){Console.WriteLine("FAILED: mods tab unavailable");failures++;}
  modsTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  if(!Descendants(root).OfType<TextBox>().Any(x=>Equals(x.ToolTip,"搜索本地模组"))){Console.WriteLine("FAILED: mods tab navigation");failures++;}
  var worldsTab=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"世界"));worldsTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="尚未读取备份记录")){Console.WriteLine("FAILED: world tab navigation");failures++;}
  Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"资源包")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="顺序预览 · 当前游戏启用配置尚未读取")){Console.WriteLine("FAILED: resource pack tab navigation");failures++;}
  Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"光影")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  if(!Descendants(root).OfType<TextBox>().Any(x=>Equals(x.ToolTip,"搜索本地光影"))){Console.WriteLine("FAILED: shader tab navigation");failures++;}
  typeof(MainWindow).GetMethod("ShowInstancePage",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object[]{"世界"});root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"数据包管理")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text.EndsWith(" · 数据包")&&x.FontSize==22)){Console.WriteLine("FAILED: selected-world datapack entry");failures++;}
  typeof(MainWindow).GetMethod("GameManager",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,null);root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"设置")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="实例独立设置")){Console.WriteLine("FAILED: instance settings tab navigation");failures++;}
  typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"资源",null});
  if(Environment.GetEnvironmentVariable("DM_TEST_OFFICIAL_CATALOG")=="1"){
   var method=typeof(MainWindow).Assembly.GetType("DMLauncher.RoomGameClient")!.GetMethod("LoadCatalogAsync",BindingFlags.NonPublic|BindingFlags.Static)!;
   var load=(Task)method.Invoke(null,new object[]{CancellationToken.None})!;
   load.GetAwaiter().GetResult();
   typeof(MainWindow).GetField("officialGameCatalog",BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(window,load.GetType().GetProperty("Result")!.GetValue(load));
   typeof(MainWindow).GetMethod("Show",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(window,new object?[]{"资源",null});
  }
  root.Measure(new Size(1120,760));root.Arrange(new Rect(0,0,1120,760));root.UpdateLayout();
  var resourceLabels=Descendants(root).OfType<Button>().Select(x=>x.Content as string).Where(x=>x is "原版游戏" or "Mod" or "整合包" or "数据包" or "资源包" or "光影包").ToArray();
  if(!resourceLabels.SequenceEqual(new[]{"原版游戏","Mod","整合包","数据包","资源包","光影包"})||
    !Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="资源 / 原版游戏")||
    !Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="社区资源")){Console.WriteLine("FAILED: original game resource sidebar");failures++;}
  var latestGames=Descendants(root).OfType<ListBox>().SingleOrDefault(x=>AutomationProperties.GetName(x)=="最新版本");
  if(latestGames is not null){
   var officialImage=new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);officialImage.Render(root);
   var officialEncoder=new PngBitmapEncoder();officialEncoder.Frames.Add(BitmapFrame.Create(officialImage));
   SavePng(officialEncoder,"docs/design/catalog/verification/layout-OfficialGameVersions.png");
   latestGames.SelectedIndex=0;root.UpdateLayout();
   if(!Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"开始下载")&&x.IsEnabled)||
      !Descendants(root).OfType<Expander>().Any(x=>Equals(x.Header,"Fabric"))||
      Descendants(root).OfType<Button>().Any(x=>Equals(x.Content,"选择组件并安装")))
    {Console.WriteLine("FAILED: selecting a game version must navigate directly to component installation");failures++;}
   if(Environment.GetEnvironmentVariable("DM_TEST_COMPONENT_UI")=="1")
   {
    typeof(MainWindow).GetMethod("ShowGameComponentInstall",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(window,new object[]{"1.21.1"});
    root.UpdateLayout();
    var fabric=Descendants(root).OfType<Expander>().Single(x=>Equals(x.Header,"Fabric"));
    fabric.IsExpanded=true;
    WaitForComponent(()=>Descendants(fabric).OfType<RadioButton>().Any()||Descendants(fabric).OfType<TextBlock>().Any(x=>x.Text.StartsWith("查询失败")));
    root.UpdateLayout();
    var downloadButton=Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"开始下载"));
    var downloadBottom=downloadButton.TranslatePoint(new Point(0,downloadButton.ActualHeight),root).Y;
    if(downloadBottom>root.ActualHeight||downloadButton.ActualHeight<=0)
     {Console.WriteLine("FAILED: fixed download action is outside the visible window");failures++;}
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"查看下载进度")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    root.UpdateLayout();
    if(!Descendants(root).OfType<TextBlock>().Any(x=>x.Text=="暂时没有下载任务。"&&x.IsVisible))
     {Console.WriteLine("FAILED: download progress action did not open the task view");failures++;}
    Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"返回组件选择")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    root.UpdateLayout();
    var option=Descendants(fabric).OfType<RadioButton>().FirstOrDefault();
    if(option is null){Console.WriteLine("FAILED: Fabric versions unavailable for component interaction test");failures++;}
    else
    {
     option.IsChecked=true;root.UpdateLayout();
     if(fabric.IsExpanded||!fabric.Header.ToString()!.Contains(option.Tag.ToString()!))
      {Console.WriteLine("FAILED: selecting a component did not collapse and summarize it");failures++;}
     Descendants(root).OfType<Button>().Single(x=>Equals(x.Content,"清除组件选择")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     if(!Descendants(root).OfType<RadioButton>().Any(x=>x.IsChecked==true&&Equals(x.Content,"原版，不添加加载器")))
      {Console.WriteLine("FAILED: clearing components did not restore vanilla");failures++;}
    }
   }
  }
  failures+=CheckPlayerCarouselBoundary(fixtureRoot);
  failures+=CheckLanRoomLobby(window,root,fixtureRoot);
  foreach(var size in new[]{new Size(1600,900),new Size(1120,1000),new Size(1920,1080),new Size(1120,760)})
  {
   root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
   var scenery=(FrameworkElement)window.FindName("Scenery");
   if(Math.Abs(root.ActualWidth-size.Width)>1||Math.Abs(root.ActualHeight-size.Height)>1||
      Math.Abs(scenery.ActualWidth-size.Width)>1||Math.Abs(scenery.ActualHeight-size.Height)>1)
    {Console.WriteLine($"FAILED: window background does not fill resized viewport {size}");failures++;}
  }
  window.Close();app.Shutdown();var resolvedFixture=Path.GetFullPath(fixtureRoot);var tempBase=Path.GetFullPath(Path.GetTempPath());if(!resolvedFixture.StartsWith(tempBase,StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(resolvedFixture).StartsWith("dm-home-check-",StringComparison.Ordinal))throw new InvalidOperationException("Unexpected fixture cleanup path");Directory.Delete(resolvedFixture,true);Console.WriteLine($"Text layout / backdrop input findings: {failures}");return failures==0?0:1;
 }
 static int CheckLanRoomLobby(MainWindow window, FrameworkElement root, string fixtureRoot)
 {
  var show = typeof(MainWindow).GetMethod("Show", BindingFlags.NonPublic | BindingFlags.Instance)!;
  show.Invoke(window, new object?[] { "联机", null });
  root.Measure(new Size(1120,760)); root.Arrange(new Rect(0,0,1120,760)); root.UpdateLayout();
  var lobbyCapture = new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);
  lobbyCapture.Render(root);
  var lobbyEncoder = new PngBitmapEncoder(); lobbyEncoder.Frames.Add(BitmapFrame.Create(lobbyCapture));
  SavePng(lobbyEncoder, "docs/design/catalog/verification/layout-LanRoomLobby.png");
  var codeInput = Descendants(root).OfType<TextBox>().Single(x => AutomationProperties.GetName(x) == "搜索房间名称或输入房间号");
  codeInput.Text = "123";
  Descendants(root).OfType<Button>().Single(x => AutomationProperties.GetAutomationId(x) == "LanRoomSearch").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var searchFeedback = Descendants(root).OfType<TextBlock>().Single(x => AutomationProperties.GetAutomationId(x) == "LanLobbyStatus");
  var validSearch = searchFeedback.Text == "请输入 8 位数字房间号。";
  var hostInstancePath = Path.Combine(fixtureRoot, "room-host-layout-instances.json");
  var hostInstance = new GameInstance("host-layout", "极地生存", fixtureRoot, "fixture-fabric", "1.21.1", "Fabric");
  File.WriteAllText(hostInstancePath, JsonSerializer.Serialize(new { Items = new[] { hostInstance }, SelectedId = hostInstance.Id }));
  typeof(MainWindow).GetField("library", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, new InstanceLibrary(hostInstancePath));
  Descendants(root).OfType<Button>().Single(x => AutomationProperties.GetAutomationId(x) == "LanRoomHost").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  root.UpdateLayout();
  var buttons = Descendants(root).OfType<Button>().ToArray();
  var create = buttons.Single(x => Equals(x.Content, "创建局域网房间"));
  var detect = buttons.SingleOrDefault(x => Equals(x.Content, "检测端口"));
  if (detect is null || create.IsEnabled) { Console.WriteLine("FAILED: room preflight must gate creation"); return 1; }
  detect.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var labels = Descendants(root).OfType<TextBlock>().Select(x => x.Text).ToArray();
  var hostInstances = Descendants(root).OfType<ComboBox>().Single(x => AutomationProperties.GetName(x) == "房主游戏实例");
  var lobbyValid = labels.Contains("请输入游戏显示的端口（1–65535）。") && validSearch
   && !Descendants(root).OfType<PasswordBox>().Any() && !buttons.Any(x => Equals(x.Content, "复制房间号"))
   && hostInstances.Items.OfType<ComboBoxItem>().Any(option => Equals(option.Content, "仅分享地址"));
  var gamePortInput = Descendants(root).OfType<TextBox>().Single(x => AutomationProperties.GetName(x) == "游戏端口");
  using (var socket = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0))
  {
   socket.Start();
   gamePortInput.Text = ((System.Net.IPEndPoint)socket.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture);
   ClickAsync(detect);
   AwaitUi(() => detect.IsEnabled);
   lobbyValid &= create.IsEnabled;
   gamePortInput.Text = "";
   lobbyValid &= !create.IsEnabled;
  }
  root.UpdateLayout();
  var hostCapture = new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);
  hostCapture.Render(root);
  var hostEncoder = new PngBitmapEncoder(); hostEncoder.Frames.Add(BitmapFrame.Create(hostCapture));
  SavePng(hostEncoder, "docs/design/catalog/verification/layout-LanRoomHost.png");
  var assembly = typeof(MainWindow).Assembly;
  var profile = Activator.CreateInstance(assembly.GetType("DMLauncher.RoomEnvironment")!,
   new object?[] { "1.21.1", "fixture-fabric", "Fabric", "0.16.0", 21, 2, new string('A', 64) });
  var offer = Activator.CreateInstance(assembly.GetType("DMLauncher.LanRoomOffer")!,
   new object?[] { "12345678", Guid.NewGuid(), "测试房间", 25565, profile });
  const BindingFlags privateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
  var hostField = typeof(MainWindow).GetField("hostedLanRoom", privateInstance)!;
  var publishingField = typeof(MainWindow).GetField("lanRoomPublishing", privateInstance)!;
  using (var publishing = new CancellationTokenSource())
  {
   try
   {
    hostField.SetValue(window, offer);
    publishingField.SetValue(window, publishing);
    show.Invoke(window, new object?[] { "联机", "我的房间" });
    root.Measure(new Size(1120,760)); root.Arrange(new Rect(0,0,1120,760)); root.UpdateLayout();
    var hostLabels = Descendants(root).OfType<TextBlock>().Select(x => x.Text).ToArray();
    if (!hostLabels.Contains("1234 5678") || !hostLabels.Contains("房间已发布") || !hostLabels.Contains("Fabric 0.16.0")
     || !hostLabels.Contains("访客状态未接入"))
    { Console.WriteLine("FAILED: published host view"); return 1; }
    var roomCapture = new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);
    roomCapture.Render(root);
    var roomEncoder = new PngBitmapEncoder(); roomEncoder.Frames.Add(BitmapFrame.Create(roomCapture));
    SavePng(roomEncoder, "docs/design/catalog/verification/layout-PublishedLanRoom.png");
    ClickStage("成员管理");CaptureRoomState("layout-LanRoomMembers.png");
    ClickStage("预览移出确认");CaptureRoomState("layout-LanRoomRemoveMember.png");
    if (Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "移出成员")).IsEnabled)
    { Console.WriteLine("FAILED: sample member could be removed"); return 1; }
    ClickStage("预览访客提示");CaptureRoomState("layout-LanRoomGuestRemoved.png");
    if (!ReferenceEquals(hostField.GetValue(window), offer) || publishing.IsCancellationRequested)
    { Console.WriteLine("FAILED: removed guest preview changed live room"); return 1; }
    ClickStage("返回成员管理");ClickStage("返回房间详情");
    ClickStage("房间设置");CaptureRoomState("layout-LanRoomSettings.png");
    ClickStage("预览更改密码");CaptureRoomState("layout-LanRoomPassword.png");
    if (Descendants(root).OfType<PasswordBox>().Any() ||
     Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "保存并重新验证")).IsEnabled)
    { Console.WriteLine("FAILED: password preview accepted credentials"); return 1; }
    ClickStage("取消");ClickStage("返回房间详情");
    Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "邀请朋友")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    root.UpdateLayout();
    if (!Descendants(root).OfType<TextBlock>().Any(x => x.Text == "邀请朋友一起玩"))
    { Console.WriteLine("FAILED: host invitation view"); return 1; }
    CaptureRoomState("layout-LanRoomInvitation.png");
    Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "返回房间详情")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    root.UpdateLayout();
    var stop = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "停止分享"));
    stop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    root.UpdateLayout();
    CaptureRoomState("layout-LanRoomStopConfirm.png");
    Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "继续分享")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    if (publishing.IsCancellationRequested) { Console.WriteLine("FAILED: canceling stop ended sharing"); return 1; }
    stop.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    root.UpdateLayout();
    Descendants(root).OfType<Button>().Single(x => AutomationProperties.GetAutomationId(x) == "ConfirmLanRoomStop").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    if (!publishing.IsCancellationRequested) { Console.WriteLine("FAILED: host stop did not cancel publication"); return 1; }
   }
   finally
   {
    hostField.SetValue(window, null);
    publishingField.SetValue(window, null);
   }
  }
  var endedField = typeof(MainWindow).GetField("endedLanRoom", privateInstance)!;
  endedField.SetValue(window, offer);
  typeof(MainWindow).GetField("lanHostStatus", privateInstance)!.SetValue(window, "已停止分享房间。");
  show.Invoke(window, new object?[] { "联机", "我的房间" });
  root.UpdateLayout();
  if (!Descendants(root).OfType<TextBlock>().Any(x => x.Text == "房间分享已结束"))
  { Console.WriteLine("FAILED: ended room view"); return 1; }
  CaptureRoomState("layout-LanRoomEnded.png");
  Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "重新检查并发布")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  root.UpdateLayout();
  if (!Descendants(root).OfType<TextBox>().Any(x => x.Text == "25565")
   || Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "创建局域网房间")).IsEnabled)
  { Console.WriteLine("FAILED: republish skipped preflight or lost port"); return 1; }
  var addressOnly = Activator.CreateInstance(assembly.GetType("DMLauncher.LanRoomOffer")!,
   new object?[] { "12345679", Guid.NewGuid(), "仅地址测试", 25565, null });
  endedField.SetValue(window, addressOnly);
  show.Invoke(window, new object?[] { "联机", "我的房间" });
  root.UpdateLayout();
  ClickStage("重新检查并发布");
  var republishSource = Descendants(root).OfType<ComboBox>().Single(x => AutomationProperties.GetName(x) == "房主游戏实例");
  if ((republishSource.SelectedItem as ComboBoxItem)?.Content as string != "仅分享地址")
  { Console.WriteLine("FAILED: republishing address-only room selected an instance"); return 1; }
  var otherHostInstance = hostInstance with { Id = "other-host", Name = "另一个实例" };
  File.WriteAllText(hostInstancePath, JsonSerializer.Serialize(new { Items = new[] { hostInstance, otherHostInstance }, SelectedId = otherHostInstance.Id }));
  typeof(MainWindow).GetField("library", privateInstance)!.SetValue(window, new InstanceLibrary(hostInstancePath));
  typeof(MainWindow).GetField("publishedLanRoomInstanceId", privateInstance)!.SetValue(window, hostInstance.Id);
  endedField.SetValue(window, offer);
  show.Invoke(window, new object?[] { "联机", "我的房间" });
  root.UpdateLayout();
  ClickStage("重新检查并发布");
  republishSource = Descendants(root).OfType<ComboBox>().Single(x => AutomationProperties.GetName(x) == "房主游戏实例");
  if ((republishSource.SelectedItem as ComboBoxItem)?.Tag is not GameInstance restoredSource || restoredSource.Id != hostInstance.Id)
  { Console.WriteLine("FAILED: republish changed the original game instance"); return 1; }
  var result = Activator.CreateInstance(assembly.GetType("DMLauncher.LanRoomLookup")!,
   new[] { Enum.Parse(assembly.GetType("DMLauncher.LanRoomLookupState")!, "Found"), offer, new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 25565) });
  typeof(MainWindow).GetField("locatedLanRoom", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, result);
  var game = Path.Combine(fixtureRoot, "room-layout");
  var versionPath = Path.Combine(game, "versions", "fixture-fabric");
  Directory.CreateDirectory(versionPath);
  File.WriteAllText(Path.Combine(versionPath, "fixture-fabric.json"),
   """{"id":"fixture-fabric","inheritsFrom":"1.21.1","libraries":[{"name":"net.fabricmc:fabric-loader:0.16.0"}],"javaVersion":{"majorVersion":21}}""");
  var instancePath = Path.Combine(fixtureRoot, "room-layout-instances.json");
  var instance = new GameInstance("layout", "极地生存", game, "fixture-fabric", "1.21.1", "Fabric");
  File.WriteAllText(instancePath, JsonSerializer.Serialize(new { Items = new[] { instance }, SelectedId = instance.Id }));
  typeof(MainWindow).GetField("library", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(window, new InstanceLibrary(instancePath));
  show.Invoke(window, new object?[] { "联机", "环境准备" });
  root.Measure(new Size(1120,760)); root.Arrange(new Rect(0,0,1120,760)); root.UpdateLayout();
  var details = Descendants(root).OfType<TextBlock>().Select(x => x.Text).ToArray();
  if (!lobbyValid || !details.Contains("加入前，准备好你的世界") || !details.Contains("1.21.1")
   || !details.Contains("Fabric 0.16.0") || !details.Contains("Java 21") || !details.Contains("2 个"))
  { Console.WriteLine("FAILED: LAN lobby or environment layout"); return 1; }
  var feedback = Descendants(root).OfType<TextBlock>().Single(x => AutomationProperties.GetAutomationId(x) == "RoomEnvironmentStatus");
  var check = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "检查本机环境"));
  ClickAsync(check);
  AwaitUi(() => check.IsEnabled);
  root.UpdateLayout();
  var values = Descendants(root).OfType<TextBlock>().Select(x => x.Text).ToArray();
  if (!check.IsEnabled || !feedback.Text.Contains("有差异") || !values.Contains("本机 0 个") || !values.Contains("声明一致"))
  { Console.WriteLine($"FAILED: checked environment values ({feedback.Text}, enabled={check.IsEnabled}) · {string.Join(" | ", values)}"); return 1; }
  var viewport = Descendants(root).OfType<ScrollViewer>().First(x => x.Padding.Left == 28);
  if (viewport.ExtentHeight > viewport.ViewportHeight + 1)
  { Console.WriteLine("OVERFLOW: room environment layout"); return 1; }
  var capture = new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);
  capture.Render(root);
  var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(capture));
  SavePng(encoder, "docs/design/catalog/verification/layout-GuestEnvironment.png");
  var locatedField = typeof(MainWindow).GetField("locatedLanRoom", privateInstance)!;
  using (var stageSocket = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0))
  {
   stageSocket.Start();
   var readyRoom = Activator.CreateInstance(assembly.GetType("DMLauncher.LanRoomLookup")!,
    new[] { Enum.Parse(assembly.GetType("DMLauncher.LanRoomLookupState")!, "Found"), offer, stageSocket.LocalEndpoint });
   locatedField.SetValue(window, readyRoom);
   ClickStage("查看准备状态");
   if (!Descendants(root).OfType<TextBlock>().Any(x => x.Text == "有差异 · 房主 2 个，本机 0 个"))
   { Console.WriteLine("FAILED: join preparation lost actual environment check"); return 1; }
   bool HasJoinStep(string id, string state) => Descendants(root).OfType<FrameworkElement>().Any(x =>
    AutomationProperties.GetAutomationId(x) == id && AutomationProperties.GetHelpText(x) == state);
   if (!HasJoinStep("RoomJoinStep0", "已找到") || !HasJoinStep("RoomJoinStep1", "待验证")
    || !HasJoinStep("RoomJoinStep2", "当前步骤"))
   { Console.WriteLine("FAILED: join preparation timeline states"); return 1; }
   CaptureRoomState("layout-RoomJoinPreparation.png");
   if (!Descendants(root).OfType<Button>().Any(x => Equals(x.Content, "准备游戏客户端") && x.IsEnabled)
    || !Descendants(root).OfType<Button>().Any(x => Equals(x.Content, "准备 Fabric 0.16.0") && x.IsEnabled)
    || !Descendants(root).OfType<TextBlock>().Any(x => AutomationProperties.GetAutomationId(x) == "RoomGameClientStatus"))
   { Console.WriteLine("FAILED: official game client preparation unavailable for a declared version"); return 1; }
   var preflightButton = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "检查启动文件"));
   var preflightStatus = Descendants(root).OfType<TextBlock>().Single(x => AutomationProperties.GetAutomationId(x) == "RoomLaunchPreflightStatus");
   if (!preflightStatus.Text.Contains("游戏资源"))
   { Console.WriteLine("FAILED: game asset preflight is missing from the preparation page"); return 1; }
   ClickAsync(preflightButton); AwaitUi(() => preflightButton.IsEnabled);
   if (!preflightStatus.Text.Contains("请先准备游戏客户端"))
   { Console.WriteLine($"FAILED: local preflight did not report the missing cache ({preflightStatus.Text})"); return 1; }
   var fabricStatus = Descendants(root).OfType<TextBlock>().Single(x => AutomationProperties.GetAutomationId(x) == "RoomFabricPreflightStatus");
   if (!fabricStatus.Text.Contains("Fabric 0.16.0") || !fabricStatus.Text.Contains("请先准备 Fabric"))
   { Console.WriteLine($"FAILED: Fabric preflight did not report the exact missing loader ({fabricStatus.Text})"); return 1; }
   var javaCheck = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "选择并检测 Java"));
   var javaStatus = Descendants(root).OfType<TextBlock>().Single(x => AutomationProperties.GetAutomationId(x) == "RoomJavaRuntimeStatus");
   if (!javaCheck.IsEnabled || !javaStatus.Text.Contains("房主声明 Java 21") || !javaStatus.Text.Contains("待验证"))
   { Console.WriteLine("FAILED: Java check missing or host declaration misrepresented"); return 1; }
   ClickStage("前往网络检测");
   var advance = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "前往游戏确认"));
   if (advance.IsEnabled) { Console.WriteLine("FAILED: join network passed before probe"); return 1; }
   var probe = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "检测游戏端口"));
   ClickAsync(probe); AwaitUi(() => probe.IsEnabled);
   if (!advance.IsEnabled) { Console.WriteLine("FAILED: join network did not detect live port"); return 1; }
   CaptureRoomState("layout-RoomJoinNetwork.png");
   ClickStage("前往游戏确认");
   if (!Descendants(root).OfType<TextBlock>().Any(x => x.Text == "请在游戏内确认入房结果"))
   { Console.WriteLine("FAILED: missing manual game confirmation"); return 1; }
   if (!HasJoinStep("RoomJoinStep1", "待验证") || !HasJoinStep("RoomJoinStep2", "未准备")
    || !HasJoinStep("RoomJoinStep3", "检测通过") || !HasJoinStep("RoomJoinStep4", "当前步骤"))
   { Console.WriteLine("FAILED: reachable port must not imply verified identity or prepared environment"); return 1; }
   CaptureRoomState("layout-RoomJoinConfirmation.png");
   ClickStage("返回网络检测");
   stageSocket.Stop();
   probe = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "检测游戏端口"));
   advance = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "前往游戏确认"));
   ClickAsync(probe); AwaitUi(() => probe.IsEnabled);
   if (advance.IsEnabled) { Console.WriteLine("FAILED: closed port allowed game confirmation"); return 1; }
   var javaVersion = Activator.CreateInstance(assembly.GetType("DMLauncher.RoomJavaVersion")!, 17, "17.0.19");
   typeof(MainWindow).GetMethod("ShowRoomJoinPreparation", privateInstance)!.Invoke(window, new[] { null, null, javaVersion });
   root.UpdateLayout();
   var detectedJava = Descendants(root).OfType<TextBlock>().Single(x => AutomationProperties.GetAutomationId(x) == "RoomJavaRuntimeStatus");
   if (!detectedJava.Text.Contains("17.0.19") || !detectedJava.Text.Contains("主版本有差异"))
   { Console.WriteLine("FAILED: Java mismatch was not shown"); return 1; }
   ClickStage("前往网络检测");
   ClickStage("返回上一步");
   if (!Descendants(root).OfType<TextBlock>().Any(x => x.Text == detectedJava.Text))
   { Console.WriteLine("FAILED: returning from network dropped the detected Java result"); return 1; }
   CaptureRoomState("layout-RoomJavaVersionCheck.png");
  }
  var addressResult = Activator.CreateInstance(assembly.GetType("DMLauncher.LanRoomLookup")!,
   new[] { Enum.Parse(assembly.GetType("DMLauncher.LanRoomLookupState")!, "Found"), addressOnly,
    new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 25565) });
  locatedField.SetValue(window, addressResult);
  show.Invoke(window, new object?[] { "联机", "环境准备" });
  root.UpdateLayout();
  if (!Descendants(root).OfType<Button>().Any(x => Equals(x.Content, "前往网络检测")))
  { Console.WriteLine("FAILED: address-only environment screen has no onward route"); return 1; }
  CaptureRoomState("layout-RoomJoinAddressOnly.png");
  ClickStage("前往网络检测");
  if (!Descendants(root).OfType<Button>().Any(x => Equals(x.Content, "检测游戏端口")))
  { Console.WriteLine("FAILED: address-only route did not reach the probe"); return 1; }
  ClickStage("返回上一步");
  ClickStage("返回房间详情");
  ClickStage("检测连接");
  if (!Descendants(root).OfType<Button>().Any(x => Equals(x.Content, "检测游戏端口")))
  { Console.WriteLine("FAILED: guest connection action did not open the probe directly"); return 1; }
  ClickStage("返回上一步");
  using (var manifestListener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0))
  using (var manifestStop = new CancellationTokenSource())
  {
   manifestListener.Start();
   var manifestEndpoint = (System.Net.IPEndPoint)manifestListener.LocalEndpoint;
   var manifestSession = Guid.NewGuid();
   var hostHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("host mod"u8));
   var lookupHash = Convert.ToHexString(System.Security.Cryptography.SHA512.HashData("host mod"u8));
   var manifestDigest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.ASCII.GetBytes(hostHash)));
   var manifestProfile = Activator.CreateInstance(profile!.GetType(),
    new object?[] { "1.21.1", "fixture-fabric", "Fabric", "0.16.0", 21, 1, manifestDigest });
   var manifestOffer = Activator.CreateInstance(offer!.GetType(),
    new object?[] { "12345680", manifestSession, "模组差异测试", 25565, manifestProfile });
   offer.GetType().GetProperty("ManifestPort")!.SetValue(manifestOffer, manifestEndpoint.Port);
   var manifestLookup = Activator.CreateInstance(result!.GetType(),
    new[] { Enum.Parse(assembly.GetType("DMLauncher.LanRoomLookupState")!, "Found"), manifestOffer, manifestEndpoint });
   var manifestServer = (Task)assembly.GetType("DMLauncher.RoomModManifest")!.GetMethod("ServeAsync", BindingFlags.NonPublic | BindingFlags.Static)!
    .Invoke(null, new object[] { manifestListener, manifestSession,
     JsonSerializer.SerializeToUtf8Bytes(new[] { new { Name = "required.jar", Hash = hostHash, LookupHash = lookupHash } }), manifestStop.Token })!;
   try
   {
    Directory.CreateDirectory(Path.Combine(game, "mods"));
    var extra = Path.Combine(game, "mods", "extra.jar");
    File.WriteAllText(extra, "local mod");
    locatedField.SetValue(window, manifestLookup);
    show.Invoke(window, new object?[] { "联机", "环境准备" });
    root.UpdateLayout();
    var manifestCheck = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "检查本机环境"));
    ClickAsync(manifestCheck);
    AwaitUi(() => manifestCheck.IsEnabled);
    var showDifference = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "查看模组差异"));
    if (showDifference.Visibility != Visibility.Visible) { Console.WriteLine("FAILED: missing detailed Mod action"); return 1; }
    ClickStage("查看模组差异");
    var scroll = Descendants(root).OfType<ScrollViewer>().First(x => x.Padding.Left == 28);
    scroll.ScrollToEnd();
    root.UpdateLayout();
    var modLabels = Descendants(root).OfType<TextBlock>().Select(x => x.Text).ToArray();
    if (!modLabels.Contains("required.jar") || !modLabels.Contains("extra.jar") || !modLabels.Contains("需要禁用") || !File.Exists(extra))
    { Console.WriteLine("FAILED: incorrect Mod difference details or source file changed"); return 1; }
    CaptureRoomState("layout-RoomModDifferences.png");
    ClickStage("查看准备状态");
    var prepareMods = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "准备独立模组目录"));
    var prepFeedback = Descendants(root).OfType<TextBlock>().Single(x =>
     AutomationProperties.GetAutomationId(x) == "RoomLocalModPreparationStatus");
    ClickAsync(prepareMods);
    AwaitUi(() => prepareMods.IsEnabled);
    if (!prepFeedback.Text.Contains("缺 1 个") || !prepFeedback.Text.Contains("required.jar"))
    { Console.WriteLine("FAILED: preparation did not explain missing Mod"); return 1; }
    var supplyMods = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "选择缺失模组文件…"));
    if (supplyMods.Visibility != Visibility.Visible || !supplyMods.IsEnabled)
    { Console.WriteLine("FAILED: missing Mod has no file selection action"); return 1; }
    if (!Descendants(root).OfType<Button>().Any(x => Equals(x.Content, "从 Modrinth 补齐")
     && x.IsEnabled && x.Visibility == Visibility.Visible))
    { Console.WriteLine("FAILED: missing Mod with lookup hash has no download action"); return 1; }
    CaptureRoomState("layout-RoomMissingModFile.png");
    var disabled = Path.Combine(game, "mods", "backup.jar.disabled");
    File.WriteAllText(disabled, "host mod");
    ClickAsync(prepareMods);
    AwaitUi(() => prepareMods.IsEnabled);
    var directoryCopy = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "复制独立目录路径"));
    if (directoryCopy.Visibility != Visibility.Visible || supplyMods.Visibility != Visibility.Collapsed || !prepFeedback.Text.Contains("独立模组目录已校验")
     || !File.Exists(extra) || !File.Exists(disabled))
    { Console.WriteLine("FAILED: isolated preparation did not finish or changed the original"); return 1; }
    CaptureRoomState("layout-RoomLocalModPreparation.png");
   }
   finally { manifestStop.Cancel(); manifestServer.GetAwaiter().GetResult(); }
  }
  locatedField.SetValue(window, result);
  show.Invoke(window, new object?[] { "联机", "房间详情" });
  root.Measure(new Size(1120,760)); root.Arrange(new Rect(0,0,1120,760)); root.UpdateLayout();
  var exit = Descendants(root).OfType<Button>().SingleOrDefault(x => AutomationProperties.GetAutomationId(x) == "LanGuestLeave");
  if (exit is null) { Console.WriteLine("FAILED: guest room leave action missing"); return 1; }
  exit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  root.UpdateLayout();
  var dialog = Descendants(root).OfType<Border>().Single(x => AutomationProperties.GetAutomationId(x) == "LanGuestLeaveDialog");
  var leaveCapture = new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);
  leaveCapture.Render(root);
  var leaveEncoder = new PngBitmapEncoder(); leaveEncoder.Frames.Add(BitmapFrame.Create(leaveCapture));
  SavePng(leaveEncoder, "docs/design/catalog/verification/layout-LanGuestLeave.png");
  Descendants(dialog).OfType<Button>().Single(x => Equals(x.Content, "继续查看")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  root.UpdateLayout();
  var appData = (string)typeof(MainWindow).GetField("data", privateInstance)!.GetValue(window)!;
  var historyPath = Path.Combine(appData, "recent-lan-rooms.json");
  if (File.Exists(historyPath) || Descendants(root).OfType<Border>().Any(x => AutomationProperties.GetAutomationId(x) == "LanGuestLeaveDialog"))
  { Console.WriteLine("FAILED: guest leave cancel"); return 1; }
  exit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  root.UpdateLayout();
  Descendants(root).OfType<Button>().Single(x => AutomationProperties.GetAutomationId(x) == "LanGuestConfirmLeave").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if (typeof(MainWindow).GetField("locatedLanRoom", privateInstance)!.GetValue(window) is not null)
  { Console.WriteLine("FAILED: guest leave did not clear current room"); return 1; }
  root.Measure(new Size(1120,760)); root.Arrange(new Rect(0,0,1120,760)); root.UpdateLayout();
  var recentLabels = Descendants(root).OfType<TextBlock>().Select(x => x.Text).ToArray();
  if (!recentLabels.Contains("最近房间") || !recentLabels.Contains("测试房间") || !recentLabels.Contains("待重新查询")
   || !recentLabels.Any(x => x.Contains("已保存到最近房间")))
  { Console.WriteLine("FAILED: confirmed leave did not show saved room history"); return 1; }
  typeof(MainWindow).GetField("locatedLanRoom", privateInstance)!.SetValue(window, result);
  typeof(MainWindow).GetMethod("LeaveLocatedLanRoom", privateInstance)!.Invoke(window, null);
  root.Measure(new Size(1120,760)); root.Arrange(new Rect(0,0,1120,760)); root.UpdateLayout();
  using (var file = JsonDocument.Parse(File.ReadAllText(historyPath)))
  {
   var rows = file.RootElement.EnumerateArray().ToArray();
   if (rows.Length != 1 || rows[0].GetProperty("Code").GetString() != "12345678" || rows[0].TryGetProperty("Endpoint", out _))
   { Console.WriteLine("FAILED: room history contains unexpected data"); return 1; }
  }
  var restart = CreateTestWindow(appData);
  show.Invoke(restart, new object?[] { "联机", "最近房间" });
  var restartedRoot = (FrameworkElement)restart.Content;
  restartedRoot.Measure(new Size(1120,760)); restartedRoot.Arrange(new Rect(0,0,1120,760)); restartedRoot.UpdateLayout();
  var restored = Descendants(restartedRoot).OfType<TextBlock>().Any(x => x.Text == "测试房间");
  restart.Close();
  if (!restored) { Console.WriteLine("FAILED: recent room not restored after restart"); return 1; }
  var recentCapture = new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);
  recentCapture.Render(root);
  var recentEncoder = new PngBitmapEncoder(); recentEncoder.Frames.Add(BitmapFrame.Create(recentCapture));
  SavePng(recentEncoder, "docs/design/catalog/verification/layout-LanRecentRooms.png");
  var recentLookup = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "查找房间"));
  ClickAsync(recentLookup);
  AwaitUi(() => recentLookup.IsEnabled);
  root.UpdateLayout();
  var unavailable = Descendants(root).OfType<TextBlock>().Select(x => x.Text).ToArray();
  if (!unavailable.Contains("未找到房间") || !unavailable.Contains("这个房间暂时无法加入。")
   || !Descendants(root).OfType<Button>().Any(x => Equals(x.Content, "重新查询"))
   || !File.Exists(historyPath))
  { Console.WriteLine("FAILED: recent room miss did not stay in history"); return 1; }
  var unavailableCapture = new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);
  unavailableCapture.Render(root);
  var unavailableEncoder = new PngBitmapEncoder(); unavailableEncoder.Frames.Add(BitmapFrame.Create(unavailableCapture));
  SavePng(unavailableEncoder, "docs/design/catalog/verification/layout-LanRecentUnavailable.png");
  recentLookup.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if (!Equals(recentLookup.Content, "展开")) { Console.WriteLine("FAILED: recent lookup warning did not collapse"); return 1; }
  recentLookup.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var retryLookup = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "重新查询"));
  ClickAsync(retryLookup);
  var retryStarted = !retryLookup.IsEnabled;
  AwaitUi(() => retryLookup.IsEnabled);
  if (!retryStarted || !retryLookup.IsEnabled || !File.Exists(historyPath))
  { Console.WriteLine("FAILED: recent room retry"); return 1; }
  var remove = Descendants(root).OfType<Button>().FirstOrDefault(x => AutomationProperties.GetAutomationId(x) == "RecentRoomRemove");
  if (remove is null) { Console.WriteLine("FAILED: recent room remove action"); return 1; }
  var previousHistory = File.ReadAllText(historyPath);
  remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  root.UpdateLayout();
  var removeCapture = new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);
  removeCapture.Render(root);
  var removeEncoder = new PngBitmapEncoder(); removeEncoder.Frames.Add(BitmapFrame.Create(removeCapture));
  SavePng(removeEncoder, "docs/design/catalog/verification/layout-LanRecentRemove.png");
  Descendants(root).OfType<Button>().Single(x => AutomationProperties.GetAutomationId(x) == "RecentRoomCancelRemove").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if (File.ReadAllText(historyPath) != previousHistory) { Console.WriteLine("FAILED: canceled removal changed history"); return 1; }
  var another = Activator.CreateInstance(assembly.GetType("DMLauncher.LanRoomOffer")!,
   new object?[] { "87654321", Guid.NewGuid(), "另一个房间", 25565, null });
  assembly.GetType("DMLauncher.RecentRoomHistory")!.GetMethod("Remember", privateInstance | BindingFlags.Static)!
   .Invoke(null, new[] { appData, another });
  remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  root.UpdateLayout();
  Descendants(root).OfType<Button>().Single(x => AutomationProperties.GetAutomationId(x) == "RecentRoomConfirmRemove").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  using (var remaining = JsonDocument.Parse(File.ReadAllText(historyPath)))
   if (remaining.RootElement.GetArrayLength() != 1 || remaining.RootElement[0].GetProperty("Code").GetString() != "87654321")
   { Console.WriteLine("FAILED: removal did not preserve the other record"); return 1; }
  if (Environment.GetEnvironmentVariable("DM_TEST_RESOURCE_SEARCH") == "1")
  {
   show.Invoke(window, new object?[] { "资源", "Mod" });
   root.UpdateLayout();
   var source = Descendants(root).OfType<ComboBox>().Single(x => AutomationProperties.GetAutomationId(x) == "ResourceSourceFilter");
   if (!source.Items.Cast<string>().SequenceEqual(new[] { "全部", "CurseForge", "Modrinth" }))
   { Console.WriteLine("FAILED: unexpected community source list"); return 1; }
   Descendants(root).OfType<TextBox>().Single(x => AutomationProperties.GetAutomationId(x) == "ResourceSearchInput").Text = "sodium";
   Descendants(root).OfType<ComboBox>().Single(x => AutomationProperties.GetAutomationId(x) == "ResourceVersionFilter").SelectedItem = "1.21.1";
   Descendants(root).OfType<ComboBox>().Single(x => AutomationProperties.GetAutomationId(x) == "ResourceLoaderFilter").SelectedItem = "Fabric";
   var resourceSearch = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "搜索"));
   ClickAsync(resourceSearch);
   AwaitUi(() => resourceSearch.IsEnabled);
   root.UpdateLayout();
   if (!Descendants(root).OfType<TextBlock>().Any(x => x.Text == "Sodium")
    || !Descendants(root).OfType<TextBlock>().Any(x => x.Text.Contains("当前仅 Modrinth")))
   { Console.WriteLine("FAILED: live resource results or partial provider status"); return 1; }
   CaptureRoomState("layout-ModrinthResourceResults.png");
   var sodiumVersions = Descendants(root).OfType<Button>().Single(x => AutomationProperties.GetName(x) == "查看 Sodium 的版本");
   ClickAsync(sodiumVersions);
   root.UpdateLayout();
   var refreshVersions = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "刷新版本"));
   AwaitUi(() => refreshVersions.IsEnabled);
   root.UpdateLayout();
   var resourceVersions = Descendants(root).OfType<ComboBox>().Single(x => AutomationProperties.GetName(x) == "Modrinth 资源版本");
   if (resourceVersions.SelectedIndex < 0 || resourceVersions.SelectedItem.ToString()!.StartsWith("CommunityVersion", StringComparison.Ordinal)
    || !Descendants(root).OfType<Button>().Any(x => Equals(x.Content, "浏览器下载") && x.Visibility == Visibility.Visible))
   { Console.WriteLine("FAILED: real Modrinth version or download link was not shown"); return 1; }
   CaptureRoomState("layout-ModrinthResourceVersions.png");
   var downloadResource = Descendants(root).OfType<Button>().First(x => Equals(x.Content, "下载并校验"));
   ClickAsync(downloadResource);
   AwaitUi(() => downloadResource.IsEnabled);
   root.UpdateLayout();
   if (!Descendants(root).OfType<TextBlock>().Any(x => x.Text == "文件已下载并通过校验")
    || !Descendants(root).OfType<Button>().Any(x => Equals(x.Content, "打开下载目录") && x.Visibility == Visibility.Visible))
   { Console.WriteLine("FAILED: resource file did not finish a verified download"); return 1; }
   CaptureRoomState("layout-ModrinthVerifiedDownload.png");
   var installTarget = Descendants(root).OfType<ComboBox>().Single(x => AutomationProperties.GetName(x) == "资源安装实例");
   if (installTarget.SelectedIndex != -1) { Console.WriteLine("FAILED: target instance selected automatically"); return 1; }
   installTarget.SelectedIndex = 0;
   root.UpdateLayout();
   var install = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "安装到所选实例"));
   if (install.Visibility != Visibility.Visible) { Console.WriteLine("FAILED: verified resource cannot be installed"); return 1; }
   ClickAsync(install);
   AwaitUi(() => install.IsEnabled);
   root.UpdateLayout();
   if (!Descendants(root).OfType<TextBlock>().Any(x => x.Text.StartsWith("已安装到「", StringComparison.Ordinal)))
   { Console.WriteLine("FAILED: verified resource did not install"); return 1; }
   CaptureRoomState("layout-ModrinthInstalledResource.png");
   ClickStage("返回搜索结果");
   if (Descendants(root).OfType<TextBox>().Single(x =>
    AutomationProperties.GetAutomationId(x) == "ResourceSearchInput").Text != "sodium")
   { Console.WriteLine("FAILED: returning from versions lost the search"); return 1; }
   var emptyDependencyTarget = Path.Combine(fixtureRoot, "dependency-check-empty");
   Directory.CreateDirectory(emptyDependencyTarget);
   var dependencyInstance = new GameInstance("dependency-check", "依赖核对测试", emptyDependencyTarget, "fixture-fabric", "1.21.1", "Fabric");
   var dependencyLibrary = Path.Combine(fixtureRoot, "dependency-check-instances.json");
   File.WriteAllText(dependencyLibrary, JsonSerializer.Serialize(new { Items = new[] { dependencyInstance }, SelectedId = dependencyInstance.Id }));
   typeof(MainWindow).GetField("library", privateInstance)!.SetValue(window, new InstanceLibrary(dependencyLibrary));
   Descendants(root).OfType<TextBox>().Single(x => AutomationProperties.GetAutomationId(x) == "ResourceSearchInput").Text = "iris shaders";
   ClickAsync(resourceSearch);
   AwaitUi(() => resourceSearch.IsEnabled);
   root.UpdateLayout();
   var irisVersions = Descendants(root).OfType<Button>().Single(x => AutomationProperties.GetName(x) == "查看 Iris Shaders 的版本");
   ClickAsync(irisVersions);
   root.UpdateLayout();
   refreshVersions = Descendants(root).OfType<Button>().Single(x => Equals(x.Content, "刷新版本"));
   AwaitUi(() => refreshVersions.IsEnabled);
   root.UpdateLayout();
   var review = Descendants(root).OfType<Expander>().SingleOrDefault(x => Equals(x.Header, "查看依赖明细"));
   if (review is null) { Console.WriteLine("FAILED: declared Iris dependencies are hidden"); return 1; }
   review.IsExpanded = true;
   CaptureRoomState("layout-ModrinthDependencyReview.png");
   var checkDependencies = Descendants(review).OfType<Button>().Single(x => Equals(x.Content, "核对指定依赖"));
   ClickAsync(checkDependencies);
   AwaitUi(() => checkDependencies.IsEnabled);
   root.UpdateLayout();
   var dependencyDownload = Descendants(review).OfType<Button>().FirstOrDefault(x => Equals(x.Content, "下载并校验"));
   if (dependencyDownload is null) { Console.WriteLine("FAILED: missing Iris dependency has no verified download action"); return 1; }
   ClickAsync(dependencyDownload);
   AwaitUi(() => dependencyDownload.IsEnabled);
   if (!Descendants(review).OfType<TextBlock>().Any(x => x.Text == "文件已下载并通过校验"))
   { Console.WriteLine("FAILED: Iris dependency was not downloaded and verified"); return 1; }
   CaptureRoomState("layout-ModrinthDependencyDownload.png");
   var installDependency = Descendants(review).OfType<Button>().Single(x => Equals(x.Content, "安装到所选实例"));
   if (installDependency.Visibility != Visibility.Visible)
   { Console.WriteLine("FAILED: verified standalone dependency has no install action"); return 1; }
   ClickAsync(installDependency);
   AwaitUi(() => installDependency.IsEnabled);
   if (!Descendants(review).OfType<TextBlock>().Any(x => x.Text == "已安装到「依赖核对测试」"))
   { Console.WriteLine("FAILED: dependency did not install into the checked instance"); return 1; }
   CaptureRoomState("layout-ModrinthDependencyInstalled.png");
   ClickAsync(checkDependencies);
   AwaitUi(() => checkDependencies.IsEnabled);
   if (!Descendants(review).OfType<TextBlock>().Any(x => x.Text.Contains("已启用指定版本")))
   { Console.WriteLine("FAILED: installed dependency was not verified on recheck"); return 1; }
  }
  return 0;

  void ClickAsync(Button button)
  {
   var context = SynchronizationContext.Current;
   SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(root.Dispatcher));
   try { button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
   finally { SynchronizationContext.SetSynchronizationContext(context); }
  }

  void CaptureRoomState(string name)
  {
   root.Measure(new Size(1120,760)); root.Arrange(new Rect(0,0,1120,760)); root.UpdateLayout();
   var bitmap = new RenderTargetBitmap(1120,760,96,96,PixelFormats.Pbgra32);
   bitmap.Render(root);
   var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
   SavePng(encoder, "docs/design/catalog/verification/" + name);
  }
  void ClickStage(string label)
  {
   Descendants(root).OfType<Button>().Single(x => Equals(x.Content, label)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   root.Measure(new Size(1120,760)); root.Arrange(new Rect(0,0,1120,760)); root.UpdateLayout();
  }

  static void AwaitUi(Func<bool> done)
  {
   var frame = new System.Windows.Threading.DispatcherFrame();
   var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
   var deadline = Environment.TickCount64 + 7000;
   timer.Tick += (_, _) => { if (done() || Environment.TickCount64 >= deadline) frame.Continue = false; };
   timer.Start();
   System.Windows.Threading.Dispatcher.PushFrame(frame);
   timer.Stop();
  }
 }
 static void WaitForComponent(Func<bool> done)
 {
  var frame = new System.Windows.Threading.DispatcherFrame();
  var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
  var deadline = Environment.TickCount64 + 30000;
  timer.Tick += (_, _) => { if (done() || Environment.TickCount64 >= deadline) frame.Continue = false; };
  timer.Start();
  System.Windows.Threading.Dispatcher.PushFrame(frame);
  timer.Stop();
 }
 static MainWindow CreateTestWindow(string dataDirectory) => (MainWindow)Activator.CreateInstance(typeof(MainWindow),
  BindingFlags.NonPublic | BindingFlags.Instance, null, new object[] { dataDirectory }, CultureInfo.InvariantCulture)!;

 static int CheckPlayerCarouselBoundary(string fixtureRoot)
 {
  var data = Path.Combine(fixtureRoot, "player-carousel-boundary");
  Directory.CreateDirectory(data);
  var oldDraft = Path.Combine(data, "home-carousel.json");
  const string privateTitle = "operator-only-carousel-fixture";
  var image = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "assets", "arctic.png"));
  var draft = JsonSerializer.Serialize(new { Slides = new[] { new { Title = privateTitle, ImageBytes = image, Enabled = true } }, Interval = 6, Autoplay = true, Thumbnails = true });
  File.WriteAllText(oldDraft, draft);
  var window = CreateTestWindow(data);
  var root = (FrameworkElement)window.Content;
  const BindingFlags privateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
  var show = typeof(MainWindow).GetMethod("Show", privateInstance)!;
  var failures = 0;
  void Check(bool condition, string reason) { if (!condition) { Console.WriteLine("FAILED: " + reason); failures++; } }
  void Layout() { root.Measure(new Size(1120,760)); root.Arrange(new Rect(0,0,1120,760)); root.UpdateLayout(); }
  void VerifyScreen()
  {
   Layout();
   Check(!Descendants(root).OfType<TextBlock>().Any(x => x.Text.Contains(privateTitle)), "player displayed a private carousel draft");
   Check(!Descendants(root).OfType<Button>().Any(x => (x.Content as string) is "首页轮播" or "管理轮播" or "保存轮播" or "添加本机图片"
    || AutomationProperties.GetAutomationId(x).StartsWith("Carousel")), "player exposed carousel editing or draft preview");
  }
  VerifyScreen();
  show.Invoke(window, new object?[] { "外观", "首页轮播" });
  VerifyScreen();
  typeof(MainWindow).GetMethod("ShowOfflineHome", privateInstance)!.Invoke(window, null);
  VerifyScreen();
  Check(File.ReadAllText(oldDraft) == draft, "player changed the existing private draft");
  Check(typeof(MainWindow).GetMethod("PopulateCarouselManagement", privateInstance) is null
   && typeof(MainWindow).GetMethod("PopulateCarouselItemEditor", privateInstance) is null
   && typeof(MainWindow).Assembly.GetType("DMLauncher.LocalCarouselStore") is null, "carousel authoring code was packaged in the player");
  window.Close();
  return failures;
 }
 static void SavePng(PngBitmapEncoder encoder,string file){
  var directory=Path.GetFullPath("docs/design/catalog/verification");Directory.CreateDirectory(directory);var target=Path.GetFullPath(file);
  if(!target.StartsWith(directory+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected render path");
  var temporary=Path.Combine(directory,Path.GetFileNameWithoutExtension(target)+"-"+Guid.NewGuid().ToString("N")+".png");using(var output=File.Create(temporary))encoder.Save(output);
  try{File.Move(temporary,target,true);}catch(Exception ex)when((ex is IOException or UnauthorizedAccessException)&&File.Exists(target)){Console.WriteLine("Snapshot busy; fresh render saved: "+Path.GetFileName(temporary));}
 }
 static IEnumerable<DependencyObject> Descendants(DependencyObject root){for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);yield return child;foreach(var nested in Descendants(child))yield return nested;}}
}
