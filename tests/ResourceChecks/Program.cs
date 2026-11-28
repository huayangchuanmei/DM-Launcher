using DMLauncher;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
static async Task Reject(Func<Task> action, string message)
{
 try { await action(); } catch (InvalidDataException) { return; }
 throw new Exception(message);
}
static void Zip(string file, params (string Name, string Text)[] entries)
{
 Directory.CreateDirectory(Path.GetDirectoryName(file)!);
 using var archive = ZipFile.Open(file, ZipArchiveMode.Create);
 foreach (var item in entries) { using var writer = new StreamWriter(archive.CreateEntry(item.Name).Open()); writer.Write(item.Text); }
}
var fixture = Directory.CreateTempSubdirectory("dm-resource-completion-");
try
{
 Check(RoomEnvironment.SameLoaderVersion("OptiFine", "1.19.3", "1.19.3_HD_U_I3", "HD_U_I3"), "OptiFine loader version normalization failed");
 var root = Path.Combine(fixture.FullName, "game"); Directory.CreateDirectory(root);
 var instance = new GameInstance("test", "Test", root, "fabric-1.21.1", "1.21.1", "Fabric");
 var zip = Path.Combine(fixture.FullName, "shader.zip"); Zip(zip, ("shaders/test.fsh", "shader"));
 var bytes = await File.ReadAllBytesAsync(zip);
 var file = new CommunityVersionFile("shader.zip", bytes.Length, new Uri("https://cdn.modrinth.com/data/AAAAAAAA/versions/BBBBBBBB/shader.zip"), true, Convert.ToHexString(SHA512.HashData(bytes)));
 var version = new CommunityVersion("1", "release", ["1.21.1"], ["iris"], [file], 0, 0, 0);
 Check(CommunityResourceInstall.CanInstall("光影包", version, file, instance), "Shader download cannot install into a compatible instance");
 var shader = await CommunityResourceInstall.InstallAsync("光影包", version, file, instance, zip, CancellationToken.None);
 Check(File.Exists(shader) && shader == Path.Combine(root, "shaderpacks", "shader.zip"), "Shader installed in the wrong folder");
 var datapackZip = Path.Combine(fixture.FullName, "datapack.zip"); Zip(datapackZip, ("pack.mcmeta", "{\"pack\":{\"pack_format\":48,\"description\":\"test\"}}"));
 var datapackBytes = File.ReadAllBytes(datapackZip);
 var datapack = file with { Name = "datapack.zip", Size = datapackBytes.Length, Hash = Convert.ToHexString(SHA512.HashData(datapackBytes)) };
 var datapackVersion = version with { Loaders = ["datapack"], Files = [datapack] };
 var world = Path.Combine(root, "saves", "TestWorld"); Directory.CreateDirectory(world); File.WriteAllBytes(Path.Combine(world, "level.dat"), [1, 2]);
 var datapackTarget = await CommunityResourceInstall.InstallAsync("数据包", datapackVersion, datapack, instance, datapackZip, CancellationToken.None, world);
 Check(datapackTarget == Path.Combine(world, "datapacks", "datapack.zip"), "Datapack did not install into the selected world");
 var outside = Path.Combine(fixture.FullName, "other-world"); Directory.CreateDirectory(outside); File.WriteAllBytes(Path.Combine(outside, "level.dat"), [1]);
 await Reject(() => CommunityResourceInstall.InstallAsync("数据包", datapackVersion, datapack, instance, datapackZip, CancellationToken.None, outside), "Datapack escaped the selected instance");
 foreach (var bad in new[] { "../outside", "a/../../outside", "CON.txt", "a\\file", "a/./b", "C:/outside" })
 {
  var rejected = false; try { InstancePaths.Inside(root, bad); } catch (InvalidDataException) { rejected = true; }
  Check(rejected, "Unsafe path accepted: " + bad);
 }
 CommunityVersion Mod(string id, string project, params CommunityDependency[] dependencies)
 {
  var artifact = new CommunityVersionFile(id + ".jar", 1, new Uri("https://cdn.modrinth.com/data/" + project + "/versions/" + id + "/mod.jar"), true, new string('a', 128));
  return new("fixture", "release", ["1.21.1"], ["fabric"], [artifact], dependencies.Count(item => item.Type == "required"), 0,
   dependencies.Count(item => item.Type == "incompatible")) { Id = id, ProjectId = project, Dependencies = dependencies };
 }
 var grand = Mod("GRAND001", "PROJECT3");
 var child = Mod("CHILD001", "PROJECT2", new CommunityDependency("required", "PROJECT3", "GRAND001", null));
 var main = Mod("MAIN0001", "PROJECT1", new CommunityDependency("required", "PROJECT2", null, null));
 Task<CommunityVersion> Resolve(CommunityDependency item, GameInstance target, CancellationToken token) => Task.FromResult(item.ProjectId == "PROJECT2" ? child : grand);
 var plan = await CommunityInstallFlow.PlanAsync(main, instance, Resolve, [], CancellationToken.None);
 Check(plan.Count == 3 && plan[0].Id == grand.Id && plan[2].Id == main.Id, "Required dependencies were not resolved recursively");
 var conflict = main with { Dependencies = [new CommunityDependency("required", "PROJECT2", null, null), new("incompatible", "PROJECT3", null, null)] };
 await Reject(async () => { await CommunityInstallFlow.PlanAsync(conflict, instance, Resolve, [], CancellationToken.None); }, "Incompatible dependency was accepted");
 await Reject(async () => { await CommunityInstallFlow.PlanAsync(main, instance, Resolve, [(child, new LocalModFile("child.disabled", "unused", false, 1))], CancellationToken.None); }, "Disabled required dependency was silently accepted");
 var content = "modpack file"u8.ToArray(); var contentHash = Convert.ToHexString(SHA512.HashData(content));
 var manifestText = System.Text.Json.JsonSerializer.Serialize(new
 {
  formatVersion = 1, game = "minecraft", versionId = "test", name = "Test Pack",
  dependencies = new Dictionary<string, string> { ["minecraft"] = "1.21.1", ["fabric-loader"] = "0.16.0" },
  files = new[] { new { path = "mods/fixture.jar", fileSize = content.Length, hashes = new { sha512 = contentHash }, downloads = new[] { "https://cdn.modrinth.com/data/AAAAAAAA/versions/BBBBBBBB/mod.jar" } } }
 });
 var packPath = Path.Combine(fixture.FullName, "test.mrpack");
 Zip(packPath, ("modrinth.index.json", manifestText), ("overrides/config/test.txt", "base"), ("client-overrides/config/test.txt", "client"), ("server-overrides/server.txt", "server"));
 var manifest = ModpackManifest.Read(packPath);
 Check(manifest.Loader == "Fabric" && manifest.LoaderVersion == "0.16.0" && manifest.Files.Count == 1, "MRPACK requirements not parsed");
 var stage = Path.Combine(fixture.FullName, "stage"); Directory.CreateDirectory(stage);
 ModpackInstaller.ExtractOverrides(packPath, stage, CancellationToken.None);
 Check(File.ReadAllText(Path.Combine(stage, "config", "test.txt")) == "client" && !File.Exists(Path.Combine(stage, "server.txt")), "Client overrides or server exclusion failed");
 var malicious = Path.Combine(fixture.FullName, "bad.mrpack"); Zip(malicious, ("modrinth.index.json", manifestText), ("overrides/../../outside.txt", "bad"));
 await Reject(() => { ModpackInstaller.ExtractOverrides(malicious, stage, CancellationToken.None); return Task.CompletedTask; }, "ZIP traversal escaped staging");
 var cache = Path.Combine(fixture.FullName, "pack-file-cache"); Directory.CreateDirectory(cache); File.WriteAllBytes(Path.Combine(cache, contentHash.ToLowerInvariant()), content);
 var cached = await ModpackInstaller.DownloadAsync(fixture.FullName, manifest.Files[0], CancellationToken.None);
 Check(File.ReadAllBytes(cached).SequenceEqual(content), "Verified pack cache was not reused");
 var worldBackup = await WorldStorage.BackupAsync(fixture.FullName, world, CancellationToken.None);
 File.WriteAllBytes(Path.Combine(world, "level.dat"), [9, 9]);
 await WorldStorage.RestoreAsync(fixture.FullName, world, worldBackup, CancellationToken.None);
 Check(File.ReadAllBytes(Path.Combine(world, "level.dat")).SequenceEqual(new byte[] { 1, 2 }), "World backup/restore changed original content");
 var importedWorld = await WorldStorage.ImportAsync(instance, worldBackup, CancellationToken.None);
 Check(File.Exists(Path.Combine(importedWorld, "level.dat")) && File.Exists(Path.Combine(world, "level.dat")), "World import replaced an existing world");
 var modRoot = Path.Combine(root, "mods"); Directory.CreateDirectory(modRoot);
 var localModPath = Path.Combine(modRoot, "local.jar"); File.WriteAllBytes(localModPath, [1]);
 LocalResourceOperations.ToggleMod(instance, new LocalModFile("local.jar", localModPath, true, 1), false);
 Check(File.Exists(localModPath + ".disabled") && !File.Exists(localModPath), "Mod was not disabled");
 LocalResourceOperations.ToggleMod(instance, new LocalModFile("local.jar.disabled", localModPath + ".disabled", false, 1), true);
 Check(File.Exists(localModPath), "Mod was not re-enabled");
 Directory.CreateDirectory(Path.Combine(root, "resourcepacks")); File.Copy(datapackZip, Path.Combine(root, "resourcepacks", "pack.zip"));
 File.WriteAllText(Path.Combine(root, "options.txt"), "renderDistance:12\nmusic:0.5\n");
 LocalResourceOperations.SaveResourcePacks(instance, ["pack.zip"]);
 Check(LocalResourceOperations.EnabledResourcePacks(instance).Contains("file/pack.zip") && File.ReadAllText(Path.Combine(root, "options.txt")).Contains("renderDistance:12"), "Saving resource order lost other game options");
 var nbtWorld = Path.Combine(root, "saves", "NbtWorld"); Directory.CreateDirectory(Path.Combine(nbtWorld, "datapacks")); File.Copy(datapackZip, Path.Combine(nbtWorld, "datapacks", "数据包.zip"));
 using (var nbt = new MemoryStream())
 {
  void Text(string value) { var encoded = System.Text.Encoding.UTF8.GetBytes(value); nbt.WriteByte((byte)(encoded.Length >> 8)); nbt.WriteByte((byte)encoded.Length); nbt.Write(encoded); }
  nbt.WriteByte(10); Text(""); nbt.WriteByte(10); Text("Data"); nbt.WriteByte(8); Text("LevelName"); Text("Keep this world name");
  nbt.WriteByte(10); Text("DataPacks"); nbt.WriteByte(9); Text("Enabled"); nbt.WriteByte(8); nbt.Write(new byte[] { 0, 0, 0, 1 }); Text("vanilla");
  nbt.WriteByte(9); Text("Disabled"); nbt.WriteByte(8); nbt.Write(new byte[4]); nbt.WriteByte(0); nbt.WriteByte(0); nbt.WriteByte(0);
  using var output = File.Create(Path.Combine(nbtWorld, "level.dat")); using var gzip = new GZipStream(output, CompressionLevel.Fastest); gzip.Write(nbt.ToArray());
 }
 await WorldDataPacks.SetEnabledAsync(fixture.FullName, nbtWorld, "数据包.zip", true, CancellationToken.None);
 Check(WorldDataPacks.Enabled(nbtWorld).Contains("file/数据包.zip") && WorldDataPacks.Enabled(nbtWorld).Contains("vanilla"), "Datapack enabling changed the vanilla pack or lost Unicode names");
 await WorldDataPacks.SetEnabledAsync(fixture.FullName, nbtWorld, "数据包.zip", false, CancellationToken.None);
 Check(!WorldDataPacks.Enabled(nbtWorld).Contains("file/数据包.zip"), "Datapack disabling did not save");
 using (var input = File.OpenRead(Path.Combine(nbtWorld, "level.dat")))
 using (var gzip = new GZipStream(input, CompressionMode.Decompress))
 using (var output = new MemoryStream()) { gzip.CopyTo(output); Check(System.Text.Encoding.UTF8.GetString(output.ToArray()).Contains("Keep this world name"), "Editing datapacks changed unrelated NBT fields"); }
 Check(Directory.EnumerateFiles(WorldStorage.BackupFolder(fixture.FullName, nbtWorld), "*.zip").Count() == 2, "Datapack changes did not create world backups");
 using (var cancellation = new CancellationTokenSource())
 {
  using (var task = DownloadTasks.Start(fixture.FullName, "Fixture download", cancellation)) { task.Report("fixture progress"); task.Percent(42); task.Complete(root); }
  Check(DownloadTasks.Snapshot(fixture.FullName).First().State == "Completed", "Download task completion was lost");
 }
 var settings = new LauncherOptions { PlayerName = "FixturePlayer", MemoryMb = 3072, AutomaticMemory = false, Width = 1600, Height = 900 };
 LauncherSettings.Save(fixture.FullName, settings);
 Check(LauncherSettings.Load(fixture.FullName).MemoryMb == 3072 && LauncherSettings.Memory(settings) == 3072, "Saved launch options were not applied");
 LauncherSettings.Save(fixture.FullName, settings with { MemoryMb = 2048 }, instance.Id);
 Check(LauncherSettings.Load(fixture.FullName, instance.Id).MemoryMb == 2048 && LauncherSettings.Load(fixture.FullName).MemoryMb == 3072, "Instance options changed global defaults");
 LauncherSettings.ResetOverride(fixture.FullName, instance.Id);
 Check(LauncherSettings.Load(fixture.FullName, instance.Id).MemoryMb == 3072, "Resetting instance options did not restore inheritance");
 await Reject(() => { LauncherSettings.Save(fixture.FullName, settings with { PlayerName = "bad name!" }); return Task.CompletedTask; }, "Invalid player name accepted");
 if (Environment.GetEnvironmentVariable("DM_TEST_RESOURCES_LIVE") == "1")
 {
  foreach (var category in new[] { "Mod", "整合包", "资源包", "光影包", "数据包" })
  {
   var results = await CommunityResourceSearch.SearchModrinthAsync(category, "", null, null, CancellationToken.None);
   Check(results.Items.Count > 0, "No live results for " + category); Console.WriteLine($"Live {category} search: {results.Total} results.");
  }
  var irisSearch = await CommunityResourceSearch.SearchModrinthAsync("Mod", "iris", "1.21.1", "Fabric", CancellationToken.None);
  var irisProject = irisSearch.Items.First(item => item.Title.Equals("Iris Shaders", StringComparison.OrdinalIgnoreCase));
  var iris = (await CommunityResourceSearch.ModrinthVersionsAsync(irisProject, "1.21.1", "Fabric", CancellationToken.None)).First(item => item.Files.Count > 0);
  var liveRoot = Path.Combine(fixture.FullName, "live-game"); Directory.CreateDirectory(liveRoot);
  var liveInstance = instance with { Id = "live", GameDirectory = liveRoot };
  await CommunityInstallFlow.InstallAsync(fixture.FullName, "Mod", iris, iris.Files[0], liveInstance, null, new Progress<string>(Console.WriteLine), CancellationToken.None);
  Check(LocalModCatalog.Read(liveRoot).Count >= 2, "Iris required dependencies were not installed");
  Console.WriteLine("Live Iris installation with recursive dependencies passed.");
 }
 if (Environment.GetEnvironmentVariable("DM_TEST_COMPLETE_INSTALLERS") == "1")
 {
  var installData = Path.Combine(fixture.FullName, "installer-data");
  var sourceData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DMLauncher");
  var known = new InstanceLibrary(Path.Combine(installData, "instances.json"));
  if (Directory.Exists(Path.Combine(sourceData, "network-instances")))
   foreach (var source in Directory.EnumerateDirectories(Path.Combine(sourceData, "network-instances")))
    try { if (Directory.Exists(Path.Combine(source, "versions"))) known.Import(source); } catch (InvalidDataException) { }
  var progress = new Progress<string>(Console.WriteLine);
  var requirement = new RoomEnvironment("1.19.3", "1.19.3", "OptiFine", "HD_U_I3", null, 0, RoomModManifest.Digest([]));
  var optifine = await InternetRoomPreparation.PrepareAsync(installData, requirement, [], progress, CancellationToken.None);
  Check(optifine is not null && await RoomEnvironment.FindCompatibleAsync([optifine], requirement, CancellationToken.None) is not null, "OptiFine did not install the requested version");
  var optiLauncher = ReliableGameLauncher.Create(optifine!.GameDirectory, installData);
  await ReliableGameLauncher.ReuseInstalledJavaAsync(optiLauncher, optifine.VersionId, installData, CancellationToken.None);
  await optiLauncher.InstallAsync(optifine.VersionId, CancellationToken.None);
  Console.WriteLine("Live OptiFine 1.19.3 HD_U_I3 complete installation passed.");
  var minimalPack = Path.Combine(fixture.FullName, "vanilla-live.mrpack");
  Zip(minimalPack, ("modrinth.index.json", "{\"formatVersion\":1,\"game\":\"minecraft\",\"versionId\":\"1\",\"name\":\"Live Pack Fixture\",\"dependencies\":{\"minecraft\":\"1.19.3\"},\"files\":[]}"), ("overrides/options.txt", "renderDistance:8\n"));
  var installedPack = await ModpackInstaller.InstallAsync(installData, minimalPack, progress, CancellationToken.None);
  Check(installedPack.Name == "Live Pack Fixture" && File.ReadAllText(Path.Combine(installedPack.GameDirectory, "options.txt")).Contains("renderDistance:8"), "MRPACK installation lost the bundled configuration");
  Check((await ModpackInstaller.InstallAsync(installData, minimalPack, progress, CancellationToken.None)).GameDirectory == installedPack.GameDirectory, "Repeating a pack installation created a duplicate instance");
  Console.WriteLine("Live MRPACK game installation and existing-pack reuse passed.");
  var cfWhole=Path.Combine(fixture.FullName,"cf-whole.zip");
  Zip(cfWhole,("manifest.json",System.Text.Json.JsonSerializer.Serialize(new{manifestType="minecraftModpack",manifestVersion=1,name="CF Whole",minecraft=new{version="1.19.3",modLoaders=Array.Empty<object>()},files=Array.Empty<object>(),overrides="overrides"})),("overrides/options.txt","test:value"));
  var cfInstalled=await ModpackInstaller.InstallAsync(installData,cfWhole,progress,CancellationToken.None);
  Check(File.ReadAllText(Path.Combine(cfInstalled.GameDirectory,"options.txt"))=="test:value","CurseForge installed overrides missing");
  Check((await ModpackInstaller.InstallAsync(installData,cfWhole,progress,CancellationToken.None)).GameDirectory==cfInstalled.GameDirectory,"CurseForge repeated install duplicated game");
  Console.WriteLine("Live CurseForge ZIP complete game install, configuration and repeat reuse passed.");

  if (Environment.GetEnvironmentVariable("DM_TEST_GAME_WINDOW") == "1")
  {
   var java = RoomJavaDiscovery.FindInstalled(17, CancellationToken.None, RoomJavaDownload.CacheRoot(installData)).First(item => item.DeclaredVersion?.Major == 17).Executable;
   ReliableGameLauncher.UseExistingJava(optiLauncher);
   using var game = await optiLauncher.BuildProcessAsync(optifine.VersionId, new CmlLib.Core.ProcessBuilder.MLaunchOption
   { Session = CmlLib.Core.Auth.MSession.CreateOfflineSession("DM_WindowTest"), JavaPath = java, MaximumRamMb = 2048, ScreenWidth = 854, ScreenHeight = 480 }, CancellationToken.None);
   game.StartInfo.CreateNoWindow = true; game.StartInfo.UseShellExecute = false; game.StartInfo.WorkingDirectory = optifine.GameDirectory;
   game.StartInfo.RedirectStandardError = game.StartInfo.RedirectStandardOutput = true;
   game.Start(); var stdout = game.StandardOutput.ReadToEndAsync(); var stderr = game.StandardError.ReadToEndAsync();
   var deadline = DateTime.UtcNow.AddSeconds(100); var appeared = false;
   try
   {
    while (!game.HasExited && DateTime.UtcNow < deadline)
    { game.Refresh(); if (game.MainWindowHandle != IntPtr.Zero) { appeared = true; break; } await Task.Delay(250); }
    Check(appeared, "OptiFine game window did not appear: " + (game.HasExited ? await stderr : "timeout"));
    Console.WriteLine("Actual OptiFine Minecraft game window opened successfully.");
   }
   finally { if (!game.HasExited) game.Kill(true); await game.WaitForExitAsync(); await Task.WhenAll(stdout, stderr); }
  }
 }
 var recovery=Path.Combine(fixture.FullName,"corrupt-settings");Directory.CreateDirectory(recovery);
 File.WriteAllText(Path.Combine(recovery,"launcher-settings.json"),"{broken");
 Check(LauncherSettings.Load(recovery).DownloadMode=="Auto"&&Directory.EnumerateFiles(recovery,"*.invalid-*").Count()==1,"Corrupt settings recovery lost original evidence");
 var diagnostic=MainWindow.RedactDiagnostic("access_token=top-secret Bearer some.jwt.token refresh_token=other-secret");
 Check(!diagnostic.Contains("top-secret")&&!diagnostic.Contains("some.jwt.token")&&!diagnostic.Contains("other-secret"),"Diagnostic credentials were not redacted");
 if(Environment.GetEnvironmentVariable("DM_CF_SETUP_KEY") is {Length:>0} cfKey)
 {
  CurseForgeApi.SaveKey(cfKey);
  foreach(var category in new[]{"Mod","整合包","资源包","数据包","光影包"})
  {
   var found=await CurseForgeApi.Search(category,"",null,null,CancellationToken.None);
   Check(found.Items.Count>0,"CurseForge default list empty: "+category);
   IReadOnlyList<CommunityVersion> versions=[];
   foreach(var candidate in found.Items.Take(10)){versions=await CurseForgeApi.Versions(candidate,null,null,CancellationToken.None);if(versions.Count>0)break;}
   Check(versions.Count>0,"CurseForge versions empty: "+category);
   Console.WriteLine("CurseForge live "+category+": "+found.Items.Count+" results, "+versions.Count+" versions");
   if(category=="光影包") { var saved=await CommunityResourceDownload.SaveAsync(fixture.FullName,versions[0].Files[0],CancellationToken.None);Check(File.Exists(saved),"CurseForge download missing");Console.WriteLine("CurseForge shader actual download and SHA1 verified."); }
  }
 }
 var cfArchive=Path.Combine(fixture.FullName,"cf-fixture.zip");
 Zip(cfArchive,("manifest.json","{\"manifestType\":\"minecraftModpack\",\"manifestVersion\":1,\"name\":\"CF Fixture\",\"minecraft\":{\"version\":\"1.19.3\",\"modLoaders\":[]},\"files\":[],\"overrides\":\"custom\"}"),("custom/options.txt","test:value"));
 var cfManifest=CurseForgePack.Read(cfArchive)!;Check(cfManifest.Game=="1.19.3","CurseForge manifest game mismatch");
 var convertedCf=await CurseForgePack.ConvertAsync(fixture.FullName,cfArchive,cfManifest,null,CancellationToken.None);
 Check(ModpackManifest.Read(convertedCf).Name=="CF Fixture","Converted CurseForge pack is invalid");
 using(var checkZip=ZipFile.OpenRead(convertedCf))Check(checkZip.GetEntry("overrides/options.txt") is not null,"Custom override directory was lost");
 Check(convertedCf==await CurseForgePack.ConvertAsync(fixture.FullName,cfArchive,cfManifest,null,CancellationToken.None),"CurseForge repeated conversion did not reuse cache");
 if(Environment.GetEnvironmentVariable("DM_CF_PACK_LIVE")=="1")
 {
  var found=await CurseForgeApi.Search("Mod","sodium","1.21.1","Fabric",CancellationToken.None);
  var versions=await CurseForgeApi.Versions(found.Items.First(),"1.21.1","Fabric",CancellationToken.None);
  var project=int.Parse(found.Items.First().ExternalId!);var fileId=int.Parse(versions[0].Id![3..]);
  var archive=Path.Combine(fixture.FullName,"cf-live.zip");
  Zip(archive,("manifest.json",System.Text.Json.JsonSerializer.Serialize(new{manifestType="minecraftModpack",manifestVersion=1,name="CF Live",minecraft=new{version="1.21.1",modLoaders=new[]{new{id="fabric-0.16.10",primary=true}}},files=new[]{new{projectID=project,fileID=fileId,required=true}},overrides="overrides"})),("overrides/options.txt","test:true"));
  var converted=await CurseForgePack.ConvertAsync(fixture.FullName,archive,CurseForgePack.Read(archive)!,new Progress<string>(Console.WriteLine),CancellationToken.None);
  Check(ModpackManifest.Read(converted).Files.Count==1,"Live CurseForge file resolution failed");Console.WriteLine("Live CurseForge manifest file lookup, download, SHA1/SHA512 conversion and override preservation passed.");
 }
 var badCf=Path.Combine(fixture.FullName,"cf-escape.zip");
 using(var valid=ZipFile.OpenRead(cfArchive)){using var reader=new StreamReader(valid.GetEntry("manifest.json")!.Open());Zip(badCf,("manifest.json",reader.ReadToEnd()),("custom/../escape.txt","bad"));}
 await Reject(async()=>{await CurseForgePack.ConvertAsync(fixture.FullName,badCf,CurseForgePack.Read(badCf)!,null,CancellationToken.None);},"CurseForge traversal was accepted");
 if(Environment.GetEnvironmentVariable("DM_TEST_DISTRIBUTION")=="1")
 {
  var missingKey=Path.Combine(fixture.FullName,"fresh-profile","curseforge-key.bin");
  var resolver=typeof(CurseForgeApi).GetMethod("ReadKey",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
  Check(resolver is not null,"Distribution key resolver missing");
  var shared=resolver!.Invoke(null,[missingKey]) as string;
  Check(!string.IsNullOrWhiteSpace(shared),"A fresh profile requires a personal CurseForge key");
  Directory.CreateDirectory(Path.GetDirectoryName(missingKey)!);
  File.WriteAllBytes(missingKey,System.Security.Cryptography.ProtectedData.Protect(System.Text.Encoding.UTF8.GetBytes("fixture-personal-key"),null,System.Security.Cryptography.DataProtectionScope.CurrentUser));
  Check((string?)resolver.Invoke(null,[missingKey])=="fixture-personal-key","Personal key override was ignored");
  File.WriteAllText(missingKey,"damaged");Check((string?)resolver.Invoke(null,[missingKey])==shared,"Damaged personal key did not fall back to shared access");File.Delete(missingKey);

  using var request=new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get,"https://api.curseforge.com/v1/mods/search?gameId=432&pageSize=1");request.Headers.Add("x-api-key",shared);
  using var http=new System.Net.Http.HttpClient();using var response=await http.SendAsync(request);Check(response.IsSuccessStatusCode,"Bundled shared key API request failed");
  Check(!File.Exists(missingKey),"Shared access unexpectedly wrote a personal key");
  Console.WriteLine("Fresh-profile shared CurseForge API access passed without a personal key.");
 }
 var grouped=ResourceVersionGroups.Build(new[]{version with{GameVersions=["1.21.1","1.21.2"],Loaders=["fabric","neoforge"],Channel="release"},version with{GameVersions=["26.3"],Loaders=["neoforge"],Channel="beta"}});
 Check(grouped.Count==5&&grouped[0].Game=="26.3"&&grouped[0].Channel=="预览版","Resource version groups missing or sorted incorrectly");
 Check(ResourceVersionGroups.Family("1.21.1")=="1.21"&&ResourceVersionGroups.Family("26.1.2")=="26.1","Resource game families are incorrect");
 var exportSource=Path.Combine(fixture.FullName,"export-source.jar");var exportTarget=Path.Combine(fixture.FullName,"chosen-name.jar");File.WriteAllText(exportSource,"verified-content");File.WriteAllText(exportTarget,"old");
 using(var canceled=new CancellationTokenSource()){canceled.Cancel();try{await CommunityResourceDownload.ExportAsync(exportSource,exportTarget,canceled.Token);}catch(OperationCanceledException){}Check(File.ReadAllText(exportTarget)=="old","Canceled export damaged existing file");}
 await CommunityResourceDownload.ExportAsync(exportSource,exportTarget,CancellationToken.None);Check(File.ReadAllText(exportTarget)=="verified-content","Selected save location was not written");
 Check(ResourceVersionGroups.Family("26.3-rc-1")=="26.3","Preview game version has a separate family tab");
 if(Environment.GetEnvironmentVariable("DM_TEST_RESOURCE_BROWSE")=="1")
 {
  var result=await CurseForgeApi.Search("Mod","sodium",null,null,CancellationToken.None);
  var project=result.Items.First(x=>x.Title.Equals("Sodium",StringComparison.OrdinalIgnoreCase));
  var versions=await CurseForgeApi.Versions(project,null,null,CancellationToken.None);
  Check(versions.Count>50,"CurseForge version browsing is still truncated to first page");
  var groups=ResourceVersionGroups.Build(versions);Check(groups.Any(x=>x.Loader=="Fabric")&&groups.Any(x=>x.Loader=="NeoForge"),"CurseForge loader groups are incomplete");
  Console.WriteLine($"Live CurseForge pagination passed: {versions.Count} versions across {groups.Count} game/loader/channel groups.");
 }
 var cleanChoices=ResourceVersionGroups.GameChoices(new OfficialGameCatalog(null,null,new[]{new OfficialGameVersion("1.20.1","正式版",null),new OfficialGameVersion("26.3-snapshot-1","预览版",null),new OfficialGameVersion("1.21.10","正式版",null),new OfficialGameVersion("1.21.2","正式版",null)}));
 Check(cleanChoices.SequenceEqual(new[]{"1.21.10","1.21.2","1.20.1"}),"Resource game choices include snapshots or are not numerically sorted");
 var scanRoot=Path.Combine(fixture.FullName,"scan-root");
 var vanillaRoot=Path.Combine(scanRoot,"Launcher",".minecraft");var fabricRoot=Path.Combine(scanRoot,"OtherGame");
 foreach(var item in new[]{(vanillaRoot,"1.20.1","{\"id\":\"1.20.1\",\"libraries\":[]}"),(fabricRoot,"fabric-profile","{\"id\":\"fabric-profile\",\"inheritsFrom\":\"1.21.1\",\"libraries\":[{\"name\":\"net.fabricmc:fabric-loader:0.16.10\"}]}"),(fabricRoot,"broken","{bad")})
 {var folder=Path.Combine(item.Item1,"versions",item.Item2);Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,item.Item2+".json"),item.Item3);}
 var named=Path.Combine(scanRoot,"NamedGame","versions","我的生存");Directory.CreateDirectory(named);File.WriteAllText(Path.Combine(named,"我的生存.json"),"{\"id\":\"我的生存\",\"clientVersion\":\"1.20.4\",\"libraries\":[]}");
 var ignored=Path.Combine(scanRoot,"assets","fake-game","versions","fake");Directory.CreateDirectory(ignored);File.WriteAllText(Path.Combine(ignored,"fake.json"),"{\"id\":\"fake\"}");
 var scanLibrary=new InstanceLibrary(Path.Combine(fixture.FullName,"scanned-instances.json"));
 var scanResult=await LocalGameScanner.ScanAsync(new[]{scanRoot,vanillaRoot},scanLibrary,null,CancellationToken.None);
 Check(scanResult.Added==3&&scanLibrary.Items.Count==3&&scanResult.InvalidProfiles==1,"Nested game scanning or invalid-profile isolation failed");
 Check(scanLibrary.Items.Any(x=>x.Loader=="Fabric"&&x.Version=="1.21.1"),"Scanner lost loader or inherited game version");
 Check(scanLibrary.Items.Any(x=>x.Name=="我的生存"&&x.Version=="1.20.4"),"Scanner treated a PCL display name as a game version");
 var preserved=scanLibrary.Items[0];scanLibrary.Rename(preserved.Id,"保留我的名称");scanLibrary.Select(preserved.Id);
 var rescan=await LocalGameScanner.ScanAsync(new[]{scanRoot},scanLibrary,null,CancellationToken.None);
 Check(rescan.Added==0&&scanLibrary.Items.Count==3&&scanLibrary.Selected!.Name=="保留我的名称","Rescan duplicated instances or changed saved selection");
 var limited=await LocalGameScanner.ScanAsync(new[]{scanRoot},scanLibrary,null,CancellationToken.None,1);Check(limited.Limited,"Bounded scan did not report unfinished scope");
 using(var canceledScan=new CancellationTokenSource()){canceledScan.Cancel();try{await LocalGameScanner.ScanAsync(new[]{scanRoot},scanLibrary,null,canceledScan.Token);throw new Exception("Scanner ignored cancellation");}catch(OperationCanceledException){}}
 Console.WriteLine("Local game scan checks passed: nested roots, deduplication, invalid profiles, loader identification, limits and cancellation.");
 if(Environment.GetEnvironmentVariable("DM_TEST_REAL_GAME_SCAN") is {Length:>0} realGameRoot)
 {
  var detected=new InstanceLibrary(Path.Combine(fixture.FullName,"real-scan-library.json"));
  var real=await LocalGameScanner.ScanAsync(new[]{realGameRoot},detected,null,CancellationToken.None,2000);
  Check(real.Added>0,"Real local game root scan found no instances");
  Console.WriteLine($"Real game root scan passed using isolated library: {real.Found} found, {real.Added} added, {real.InvalidProfiles} invalid profiles, limited={real.Limited}.");
 }
 Console.WriteLine("Resource checks passed.");
}
finally { fixture.Delete(true); }

