using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using DMLauncher;

static void Check(bool condition, string failure)
{
 if (!condition) throw new InvalidOperationException(failure);
}

using (var quietProcessor = new System.Diagnostics.Process
 { StartInfo = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c echo installer-output") })
{
 var processorLines = new List<string>();
 var exit = await CmlLib.Core.Installer.Forge.Internal.InstallerProcessRunner.Run(quietProcessor,
  new InlineInstallerOutput(processorLines), CancellationToken.None);
 Check(exit == 0 && processorLines.Any(line => line.Contains("installer-output")), "Installer output was not collected");
 Check(quietProcessor.StartInfo.CreateNoWindow && quietProcessor.StartInfo.WindowStyle == System.Diagnostics.ProcessWindowStyle.Hidden,
  "Installer processors must run without opening a console window");
}
using (var cancelProcessor = new System.Diagnostics.Process
 { StartInfo = new System.Diagnostics.ProcessStartInfo("ping.exe", "-n 30 127.0.0.1") })
using (var stopProcessor = new CancellationTokenSource())
{
 var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
 var processing = CmlLib.Core.Installer.Forge.Internal.InstallerProcessRunner.Run(cancelProcessor,
  new InstallerStartedOutput(started), stopProcessor.Token);
 await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
 stopProcessor.Cancel();
 try { await processing; throw new InvalidOperationException("Canceled installer completed successfully"); }
 catch (OperationCanceledException) { }
 Check(cancelProcessor.HasExited, "Canceled installer process is still running");
}
Console.WriteLine("Quiet installer checks passed: hidden console, redirected output and cancellation cleanup.");
var host = IPAddress.Parse("192.168.1.23");
LanWorld? Parse(string text) => LanWorldDiscovery.Parse(Encoding.UTF8.GetBytes(text), host);
var world = Parse("[MOTD]雪原营地[/MOTD][AD]25565[/AD]");
Check(world is { Name: "雪原营地", Endpoint.Port: 25565 } && world.Endpoint.Address.Equals(host), "Valid announcement lost sender or game port");
foreach (var packet in new[]
{
 "[MOTD]world[/MOTD][AD]0[/AD]", "[MOTD]world[/MOTD][AD]65536[/AD]",
 "[MOTD]world[/MOTD][AD]127.0.0.1:25565[/AD]", "[MOTD]world[/MOTD][AD]+25565[/AD]",
 "[MOTD]world[/MOTD][AD]25565[/AD]junk", "[MOTD]world[/MOTD][AD]25565\0[/AD]", "unrelated"
})
 Check(Parse(packet) is null, "Accepted invalid announcement: " + packet);
Check(Parse("[MOTD]a\r\n\u202Eb[/MOTD][AD]25565[/AD]")?.Name == "ab", "Unsafe label characters were retained");

using var listener = new TcpListener(IPAddress.Loopback, 0);
listener.Start();
var endpoint = (IPEndPoint)listener.LocalEndpoint;
Check(await LanWorldDiscovery.ProbeAsync(endpoint, CancellationToken.None) == LanPortStatus.Reachable, "Live TCP port was not detected");
using (await listener.AcceptTcpClientAsync()) { }
listener.Stop();
var closed = await LanWorldDiscovery.ProbeAsync(endpoint, CancellationToken.None);
Check(closed is LanPortStatus.Refused or LanPortStatus.TimedOut, $"Unexpected closed TCP status: {closed}");
try
{
 await LanWorldDiscovery.ProbeAsync(endpoint, new CancellationToken(canceled: true));
 throw new InvalidOperationException("Canceled probe reported a result");
}
catch (OperationCanceledException) { }

var adapter = NetworkInterface.GetAllNetworkInterfaces()
 .Where(nic => nic.OperationalStatus == OperationalStatus.Up && nic.SupportsMulticast && nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
 .SelectMany(nic => nic.GetIPProperties().UnicastAddresses)
 .Select(info => info.Address)
 .First(address => address.AddressFamily == AddressFamily.InterNetwork);
using var sender = new UdpClient(new IPEndPoint(adapter, 0));
sender.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, adapter.GetAddressBytes());
sender.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);
sender.MulticastLoopback = true;
var scan = LanWorldDiscovery.ScanAsync(TimeSpan.FromSeconds(2), CancellationToken.None);
var group = new IPEndPoint(IPAddress.Parse("224.0.2.60"), 4445);
for (var i = 0; i < 3; i++)
{
 await sender.SendAsync(Encoding.UTF8.GetBytes("[MOTD]DM LAN check[/MOTD][AD]43987[/AD]"), group);
 await sender.SendAsync(Encoding.UTF8.GetBytes("[MOTD]unicast fixture[/MOTD][AD]43988[/AD]"), new IPEndPoint(adapter, 4445));
 await Task.Delay(125);
}
var results = await scan;
Check(results.Count(result => result.Name == "DM LAN check" && result.Endpoint.Port == 43987 && result.Endpoint.Address.Equals(adapter)) == 1, "Multicast announcement missing or duplicated");
Check(!results.Any(result => result.Name == "unicast fixture"), "Unicast packet was accepted as a nearby world");
using var cancel = new CancellationTokenSource();
var canceledScan = LanWorldDiscovery.ScanAsync(TimeSpan.FromMinutes(1), cancel.Token);
cancel.Cancel();
try { await canceledScan; throw new InvalidOperationException("Canceled scan returned results"); }
catch (OperationCanceledException) { }
Console.WriteLine("LAN checks passed: packet parsing, TCP port probe, multicast receive, duplicate filtering and cancellation.");

Check(LanRoomDirectory.NormalizeCode("1234 5678") == "12345678"
 && LanRoomDirectory.NormalizeCode("１２３４５６７８") is null, "Room number normalization");
using var game = new TcpListener(IPAddress.Any, 0);
game.Start();
var gamePort = ((IPEndPoint)game.LocalEndpoint).Port;
var profile = new RoomEnvironment("1.21.1", "fabric-loader-0.16.0-1.21.1", "Fabric", "0.16.0", 21, 0, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData([])));
 Check(RoomEnvironment.SameLoaderVersion("Forge", "1.21.4", "1.21.4-54.1.16", "54.1.16")
  && !RoomEnvironment.SameLoaderVersion("Forge", "1.21.4", "1.21.4-54.1.15", "54.1.16"),
  "Forge version comparison must accept its game prefix but reject different releases");
 Check(GameDownloadHandler.Mirror(new Uri("https://resources.download.minecraft.net/ab/abcdef"))?.AbsolutePath == "/assets/ab/abcdef"
  && GameDownloadHandler.Mirror(new Uri("https://libraries.minecraft.net/a/b.jar"))?.AbsolutePath == "/maven/a/b.jar"
  && GameDownloadHandler.Mirror(new Uri("https://meta.fabricmc.net/v2/versions/loader"))?.AbsolutePath == "/fabric-meta/v2/versions/loader"
  && GameDownloadHandler.Mirror(new Uri("https://maven.fabricmc.net/net/fabricmc/a.jar"))?.AbsolutePath == "/maven/net/fabricmc/a.jar"
  && GameDownloadHandler.Mirror(new Uri("https://example.com/a.jar")) is null,
  "Download mirror mappings must preserve paths and leave unrelated services untouched");
 using (var speedAware = new System.Net.Http.HttpClient(new GameDownloadHandler(new SlowHeaderWinnerHandler())))
 {
  var chosen = await speedAware.GetStringAsync("https://libraries.minecraft.net/sample.jar");
  Check(chosen == "mirror-fast", "Download routing chose fast headers followed by a slow body");
 }
 using (var intact = new System.Net.Http.HttpClient(new GameDownloadHandler(new FullPayloadHandler())))
 {
  var received = await intact.GetByteArrayAsync("https://libraries.minecraft.net/payload.jar");
  Check(received.SequenceEqual(FullPayloadHandler.Bytes), "Source sampling lost or duplicated file bytes");
 }
 Console.WriteLine("Source routing checks passed: fast-body selection, complete payload and SSL fallback.");
 using (var fallback = new System.Net.Http.HttpClient(new GameDownloadHandler(new FabricSslFailureHandler())))
 {
  Check(await fallback.GetStringAsync("https://meta.fabricmc.net/v2/versions/loader") == "mirror-ok",
   "Fabric SSL handshake failure must fall back to the mirror");
 }
 if (Environment.GetEnvironmentVariable("DM_TEST_DOWNLOAD_ROUTING") == "1")
 {
  using var accelerated = new System.Net.Http.HttpClient(new GameDownloadHandler()) { Timeout = TimeSpan.FromSeconds(40) };
  using var official = new System.Net.Http.HttpClient();
  const string sample = "https://libraries.minecraft.net/org/lwjgl/lwjgl/3.3.3/lwjgl-3.3.3.jar";
  var baseline = await official.GetByteArrayAsync(sample);
  var routed = await accelerated.GetByteArrayAsync(sample);
  Check(System.Security.Cryptography.SHA256.HashData(baseline).SequenceEqual(System.Security.Cryptography.SHA256.HashData(routed)),
   "Accelerated source returned different library content");
  Console.WriteLine("Official and accelerated library downloads have identical SHA256.");
 }
var room = LanRoomDirectory.Create("雪原营地", gamePort, profile);
using var publishing = new CancellationTokenSource();
var advertisement = LanRoomDirectory.PublishAsync(room, publishing.Token);
var match = await LanRoomDirectory.FindAsync(room.Code, TimeSpan.FromSeconds(2), CancellationToken.None);
Check(match.State == LanRoomLookupState.Found && match.Offer == room && match.Endpoint?.Port == gamePort,
 "Room number did not resolve to the reachable game's port");
var knownRoom = await LanRoomDirectory.FindAsync(room.Code, TimeSpan.FromSeconds(2), CancellationToken.None, room.Session);
Check(knownRoom.State == LanRoomLookupState.Found && knownRoom.Offer == room, "Known room session could not be reopened");
var reusedNumber = await LanRoomDirectory.FindAsync(room.Code, TimeSpan.FromSeconds(2), CancellationToken.None, Guid.NewGuid());
Check(reusedNumber.State == LanRoomLookupState.Changed && reusedNumber.Offer is null && reusedNumber.Endpoint is null,
 "A reused room number exposed a different room or game address");
var nearby = await LanRoomDirectory.ListAsync(TimeSpan.FromSeconds(2), CancellationToken.None);
Check(nearby.Count(offer => offer == room) == 1, "Public room listing missed the room or included duplicate broadcasts");
var conflict = room with { Session = Guid.NewGuid() };
using var conflicting = new CancellationTokenSource();
var other = LanRoomDirectory.PublishAsync(conflict, conflicting.Token);
Check((await LanRoomDirectory.FindAsync(room.Code, TimeSpan.FromSeconds(2), CancellationToken.None)).State == LanRoomLookupState.Ambiguous,
 "Colliding room codes should not pick an arbitrary host");
Check(!(await LanRoomDirectory.ListAsync(TimeSpan.FromSeconds(2), CancellationToken.None)).Any(offer => offer.Code == room.Code),
 "Public list exposed an ambiguous room number");
conflicting.Cancel();
await other;
publishing.Cancel();
await advertisement;
Check((await LanRoomDirectory.FindAsync(room.Code, TimeSpan.FromMilliseconds(350), CancellationToken.None)).State == LanRoomLookupState.Missing,
 "A stopped publisher still resolves");
using var hostStopping = new CancellationTokenSource(TimeSpan.FromSeconds(10));
var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
var watching = LanRoomDirectory.PublishAsync(room, hostStopping.Token, () => ready.TrySetResult());
await ready.Task.WaitAsync(hostStopping.Token);
game.Stop();
try
{
 await watching;
 throw new Exception("Publication did not stop when the game port closed");
}
catch (InvalidOperationException) { }
Console.WriteLine("Room checks passed: real LAN publication, numeric lookup, TCP reachability, collision and closing.");

var fixture = Directory.CreateTempSubdirectory("dm-room-profile-");
try
{
 var reuseData = Path.Combine(fixture.FullName, "reuse-data");
 var originalRoot = Path.Combine(reuseData, "network-instances", "vanilla");
 var anotherRoot = Path.Combine(reuseData, "network-instances", "forge");
 Directory.CreateDirectory(originalRoot);
 var firstLauncher = ReliableGameLauncher.Create(originalRoot);
 var secondLauncher = ReliableGameLauncher.Create(anotherRoot);
 Check(firstLauncher.MinecraftPath.Assets == secondLauncher.MinecraftPath.Assets
  && firstLauncher.MinecraftPath.Library == secondLauncher.MinecraftPath.Library
  && firstLauncher.MinecraftPath.Runtime == secondLauncher.MinecraftPath.Runtime,
  "Loader installations must share assets, libraries and runtime while keeping versions separate");
 Check(firstLauncher.MinecraftPath.Versions != secondLauncher.MinecraftPath.Versions, "Instance version profiles lost isolation");
 var reusableBytes = "existing vanilla asset"u8.ToArray();
 var reusableHash = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(reusableBytes)).ToLowerInvariant();
 foreach (var category in new[] { "assets", "libraries", "runtime" })
 {
  var relative = Path.Combine(category, "fixture", "existing.bin");
  var previous = Path.Combine(originalRoot, relative);
  Directory.CreateDirectory(Path.GetDirectoryName(previous)!);
  await File.WriteAllBytesAsync(previous, reusableBytes);
  var target = Path.Combine(reuseData, "room-game", relative);
  var file = new CmlLib.Core.Files.GameFile("reused-" + category)
   { Path = target, Hash = reusableHash, Size = reusableBytes.Length, Url = "http://127.0.0.1:1/must-not-download" };
  await secondLauncher.GameInstaller.Install([file], null, null, CancellationToken.None);
  Check(File.ReadAllBytes(target).SequenceEqual(reusableBytes), "Existing files were downloaded again: " + category);
  File.Delete(target);
  await File.WriteAllBytesAsync(previous, new byte[reusableBytes.Length]);
  Check(!await new GameFileReuse(reuseData).TryRestoreAsync(file, CancellationToken.None) && !File.Exists(target),
   "Corrupted existing file entered the shared cache");
 }
 var existingClient = Path.Combine(originalRoot, "versions", "1.19.3", "1.19.3.jar");
 Directory.CreateDirectory(Path.GetDirectoryName(existingClient)!);
 await File.WriteAllBytesAsync(existingClient, reusableBytes);
 var restoredClient = Path.Combine(reuseData, "room-game", "version-fixture", "client.jar");
 Check(await new GameFileReuse(reuseData).TryRestoreClientAsync("1.19.3", restoredClient, reusableBytes.Length, reusableHash, CancellationToken.None),
  "Existing Minecraft client was not reused across loader installations");
 Console.WriteLine("Shared file checks passed: existing client, assets, libraries and runtime reused without network; corrupted files rejected.");

 var fastRoot = new CmlLib.Core.MinecraftPath(Path.Combine(fixture.FullName, "install-stage"));
 Directory.CreateDirectory(Path.Combine(fastRoot.Versions, "base"));
 await File.WriteAllTextAsync(fastRoot.GetVersionJsonPath("base"), "{\"id\":\"base\",\"libraries\":[]}");
 await File.WriteAllBytesAsync(fastRoot.GetVersionJarPath("base"), [1, 2, 3]);
 var countedInstall = new CountingVanillaInstaller();
 var fastParameters = CmlLib.Core.MinecraftLauncherParameters.CreateDefault(fastRoot);
 fastParameters.VersionLoader = new CmlLib.Core.VersionLoader.LocalJsonVersionLoader(fastRoot);
 fastParameters.FileExtractors = new CmlLib.Core.FileExtractors.FileExtractorCollection();
 fastParameters.GameInstaller = countedInstall;
 var fastLauncher = new CmlLib.Core.MinecraftLauncher(fastParameters);
 var loaderProbe = new LoaderInstallProbe();
 await new CmlLib.Core.Installer.Forge.Internal.InstallerRunner(fastLauncher).Install("base", loaderProbe,
  new CmlLib.Core.Installer.Forge.ForgeInstallOptions { JavaPath = "already-probed-java", VanillaClientPrepared = true });
 Check(countedInstall.Calls == 0 && loaderProbe.Installed, "Forge prepared vanilla assets twice instead of deferring them to the final install");
 var modernNeoRoot = Path.Combine(fixture.FullName, "modern-neo");
 var modernNeoId = "neoforge-26.1.2.127";
 var modernNeoJson = Path.Combine(modernNeoRoot, "versions", modernNeoId, modernNeoId + ".json");
 Directory.CreateDirectory(Path.GetDirectoryName(modernNeoJson)!);
 var modernNeoProfile = """
 {"id":"neoforge-26.1.2.127","inheritsFrom":"26.1.2","mainClass":"net.neoforged.fml.startup.Client",
 "arguments":{"game":["--fml.neoForgeVersion","26.1.2.127","--fml.mcVersion","26.1.2"]},
 "libraries":[{"name":"net.neoforged.fancymodloader:loader:11.0.15"},{"name":"net.neoforged:bus:8.0.5"}]}
 """;
 await File.WriteAllTextAsync(modernNeoJson, modernNeoProfile);
 var modernNeoInstance = new GameInstance("neo-fixture", "NeoForge", modernNeoRoot, modernNeoId, "26.1.2", "NeoForge");
 var modernNeo = await RoomEnvironment.ReadAsync(modernNeoInstance, CancellationToken.None);
 Check(modernNeo.Loader == "NeoForge" && modernNeo.LoaderVersion == "26.1.2.127" && modernNeo.GameVersion == "26.1.2",
  "Modern NeoForge metadata was misidentified as Unknown or as its internal FML version");
 var mismatchedNeo = modernNeo with { LoaderVersion = "26.1.2.126" };
 Check(await RoomEnvironment.FindCompatibleAsync([modernNeoInstance], mismatchedNeo, CancellationToken.None) is null,
  "NeoForge detection accepted a different loader release");
 var wrongGameProfile = modernNeoProfile.Replace("\"--fml.mcVersion\",\"26.1.2\"", "\"--fml.mcVersion\",\"26.1.1\"");
 await File.WriteAllTextAsync(modernNeoJson, wrongGameProfile);
 Check(await RoomEnvironment.FindCompatibleAsync([modernNeoInstance], modernNeo, CancellationToken.None) is null,
  "NeoForge detection accepted inconsistent game version declarations");
 await File.WriteAllTextAsync(modernNeoJson, modernNeoProfile);
 var existingNeoProfile = Environment.GetEnvironmentVariable("DM_TEST_NEO_PROFILE");
 if (existingNeoProfile is not null)
 {
  await File.WriteAllBytesAsync(modernNeoJson, await File.ReadAllBytesAsync(existingNeoProfile));
  var actualNeo = await RoomEnvironment.ReadAsync(modernNeoInstance, CancellationToken.None);
  Check(actualNeo.GameVersion == "26.1.2" && actualNeo.Loader == "NeoForge" && actualNeo.LoaderVersion == "26.1.2.127",
   "The actual installed NeoForge profile was not identified correctly");
  Console.WriteLine("Actual installed Minecraft 26.1.2 + NeoForge 26.1.2.127 profile verified.");
 }

 var hostPath = Path.Combine(fixture.FullName, "host");
 var guestPath = Path.Combine(fixture.FullName, "guest");
 GameInstance Setup(string path)
 {
  Directory.CreateDirectory(Path.Combine(path, "versions", profile.VersionId));
  Directory.CreateDirectory(Path.Combine(path, "versions", profile.GameVersion));
  Directory.CreateDirectory(Path.Combine(path, "mods"));
  File.WriteAllText(Path.Combine(path, "versions", profile.VersionId, profile.VersionId + ".json"),
   """{"id":"fabric-loader-0.16.0-1.21.1","inheritsFrom":"1.21.1","libraries":[{"name":"net.fabricmc:fabric-loader:0.16.0"}]}""");
  File.WriteAllText(Path.Combine(path, "versions", profile.GameVersion, profile.GameVersion + ".json"),
   """{"id":"1.21.1","javaVersion":{"majorVersion":21}}""");
  return new("fixture", "Fixture", path, profile.VersionId, profile.GameVersion, "Fabric");
 }
 var hostInstance = Setup(hostPath);
 if (Environment.GetEnvironmentVariable("DM_TEST_FORGE_PREPARATION") == "1")
 {
  var forgeGame = Environment.GetEnvironmentVariable("DM_TEST_FORGE_GAME") ?? "1.20.1";
  var forgeLoader = Environment.GetEnvironmentVariable("DM_TEST_FORGE_LOADER") ?? "1.20.1-47.4.0";
  var requiredForge = profile with { Loader = "Forge", LoaderVersion = forgeLoader,
   GameVersion = forgeGame, JavaMajor = 17, ModCount = 0, ModDigest = RoomModManifest.Digest([]) };
  var forgeData = Path.Combine(fixture.FullName, "forge-auto");
  var reuseSource = Environment.GetEnvironmentVariable("DM_TEST_INSTALLED_SOURCE");
  if (reuseSource is not null)
  {
   var testLibrary = new InstanceLibrary(Path.Combine(forgeData, "instances.json"));
   foreach (var previous in Directory.EnumerateDirectories(Path.Combine(reuseSource, "network-instances")))
    if (Directory.Exists(Path.Combine(previous, "versions")))
     try { testLibrary.Import(previous); } catch (InvalidDataException) { }
  }
  var forgeProgress = new Progress<string>(message => Console.WriteLine("Forge preparation: " + message));
  var preparedForge = await InternetRoomPreparation.PrepareAsync(forgeData,
   requiredForge, [], forgeProgress, CancellationToken.None);
  Check(preparedForge is not null && await RoomEnvironment.FindCompatibleAsync([preparedForge], requiredForge, CancellationToken.None) is not null,
   "Exact Forge automatic preparation did not produce a matching instance");
  if (Environment.GetEnvironmentVariable("DM_TEST_FORGE_COMPLETE") == "1")
  {
   var finishing = System.Diagnostics.Stopwatch.StartNew();
   var finalLauncher = ReliableGameLauncher.Create(preparedForge!.GameDirectory, forgeData);
   await ReliableGameLauncher.ReuseInstalledJavaAsync(finalLauncher, preparedForge.VersionId, forgeData, CancellationToken.None);
   Check(!finalLauncher.FileExtractors.OfType<CmlLib.Core.FileExtractors.JavaFileExtractor>().Any(),
    "A working Java 17 installation still triggers a second Java runtime download");
   await finalLauncher.InstallAsync(preparedForge.VersionId, CancellationToken.None);
   Console.WriteLine($"Forge final resources and runtime completed in {finishing.Elapsed.TotalSeconds:F1}s.");
  }
  Console.WriteLine("Official Forge automatic preparation passed.");
 }
 if (Environment.GetEnvironmentVariable("DM_TEST_INTERNET_PREPARATION") == "1")
 {
  var emptyDigest = RoomModManifest.Digest([]);
  var vanilla = profile with { Loader = "Vanilla", LoaderVersion = null, ModCount = 0, ModDigest = emptyDigest };
  var preparationData = Path.Combine(fixture.FullName, "network-preparation");
  var preparedVanilla = await InternetRoomPreparation.PrepareAsync(preparationData, vanilla, [], null, CancellationToken.None);
  Check(preparedVanilla is not null && (await RoomEnvironment.ReadAsync(preparedVanilla, CancellationToken.None)).Loader == "Vanilla",
   "Automatic vanilla room preparation failed");
  var fabricEnvironment = vanilla with { Loader = "Fabric", LoaderVersion = "0.16.0" };
  var preparedFabric = await InternetRoomPreparation.PrepareAsync(preparationData, fabricEnvironment, [], null, CancellationToken.None);
  Check(preparedFabric is not null && (await RoomEnvironment.ReadAsync(preparedFabric, CancellationToken.None)).LoaderVersion == "0.16.0",
   "Automatic Fabric room preparation failed");
  var modCache = Path.Combine(preparationData, "room-mod-cache");
  Directory.CreateDirectory(modCache);
  var modBytes = "automatic room mod fixture"u8.ToArray();
  var modHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(modBytes));
  var cachedMod = new RoomModFile("fixture.jar", modHash)
   { LookupHash = Convert.ToHexString(System.Security.Cryptography.SHA512.HashData(modBytes)) };
  await File.WriteAllBytesAsync(Path.Combine(modCache, modHash.ToLowerInvariant() + ".jar"), modBytes);
  var moddedEnvironment = fabricEnvironment with { ModCount = 1, ModDigest = RoomModManifest.Digest([cachedMod]) };
  var modded = await InternetRoomPreparation.PrepareAsync(preparationData, moddedEnvironment, [cachedMod], null, CancellationToken.None);
  Check(modded is not null && (await RoomEnvironment.ReadAsync(modded, CancellationToken.None)).ModDigest == moddedEnvironment.ModDigest,
   "Automatic mod preparation did not install the verified cached file");
  Console.WriteLine("Automatic room mod staging verified using a content-addressed fixture.");
  Console.WriteLine("Automatic internet room preparation verified with official Vanilla and Fabric metadata.");
 }
 var guestInstance = Setup(guestPath);
 var namedId = "联机整合包 [1.21.1]";
 var namedFolder = Path.Combine(guestPath, "versions", namedId);
 Directory.CreateDirectory(Path.Combine(namedFolder, "mods"));
 File.WriteAllText(Path.Combine(namedFolder, namedId + ".json"),
  System.Text.Json.JsonSerializer.Serialize(new { id = namedId, inheritsFrom = "1.21.1",
   libraries = new[] { new { name = "net.fabricmc:fabric-loader:0.16.0" } } }));
 File.WriteAllText(Path.Combine(namedFolder, "mods", "isolated.jar"), "isolated content");
 var namedInstance = guestInstance with { VersionId = namedId };
 var namedSnapshot = await RoomEnvironment.ReadSnapshotAsync(namedInstance, CancellationToken.None);
 Check(namedSnapshot.Profile.IsValid() && namedSnapshot.Mods.Single().Name == "isolated.jar",
  "Named instances must inspect the same isolated mods directory used by the game");
 var hostMod = Path.Combine(hostPath, "mods", "first.jar");
 var guestMod = Path.Combine(guestPath, "mods", "renamed.jar");
 File.WriteAllText(hostMod, "same Mod");
 File.WriteAllText(guestMod, "same Mod");
 File.WriteAllText(Path.Combine(guestPath, "mods", "ignored.jar.disabled"), "disabled");
 var hostProfile = await RoomEnvironment.ReadAsync(hostInstance, CancellationToken.None);
 var guestProfile = await RoomEnvironment.ReadAsync(guestInstance, CancellationToken.None);
 Check(hostProfile == guestProfile && hostProfile.JavaMajor == 21 && hostProfile.LoaderVersion == "0.16.0", "Profile or inherited Java metadata differs");
 File.WriteAllText(guestMod, "changed Mod");
 guestProfile = await RoomEnvironment.ReadAsync(guestInstance, CancellationToken.None);
 Check(hostProfile.ModCount == guestProfile.ModCount && hostProfile.ModDigest != guestProfile.ModDigest, "Different Mod bytes were not detected");
 var automaticallySelected = await RoomEnvironment.FindCompatibleAsync([guestInstance, hostInstance], hostProfile, CancellationToken.None);
 Check(automaticallySelected == hostInstance, "Auto-selection must skip an instance with different mod content");
 Check(await RoomEnvironment.FindCompatibleAsync([guestInstance], hostProfile, CancellationToken.None) is null,
  "Auto-selection accepted a mismatched environment");
 var hostSnapshot = await RoomEnvironment.ReadSnapshotAsync(hostInstance, CancellationToken.None);
 Check(hostSnapshot.Mods.Single().LookupHash == Convert.ToHexString(System.Security.Cryptography.SHA512.HashData("same Mod"u8)),
  "Room Mod snapshot did not provide an exact lookup hash");
 if (Environment.GetEnvironmentVariable("DM_TEST_PUBLIC_MOD_URL") is { Length: > 0 } modUrl)
 {
  using var web = new HttpClient();
  var bytes = await web.GetByteArrayAsync(modUrl);
  var mod = new RoomModFile("public-fixture.jar", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)))
   { LookupHash = Convert.ToHexString(System.Security.Cryptography.SHA512.HashData(bytes)) };
  var cache = Path.Combine(fixture.FullName, "mod-download");
  var downloaded = await RoomModDownload.DownloadAsync(cache, [mod], null, CancellationToken.None);
  Check(downloaded.Count == 1 && File.ReadAllBytes(downloaded[0]).SequenceEqual(bytes), "Public Mod download did not match the room fingerprint");
  var downloadProfile = hostSnapshot.Profile with { ModCount = 1, ModDigest = RoomModManifest.Digest([mod]) };
  var isolated = await RoomModPreparation.PrepareAsync(cache, Guid.NewGuid(), guestPath, downloadProfile, [mod], CancellationToken.None, downloaded);
  Check(isolated.Directory is not null && Directory.GetFiles(isolated.Directory).Length == 1
   && File.ReadAllBytes(Directory.GetFiles(isolated.Directory).Single()).SequenceEqual(bytes),
   "Verified public Mod did not reach the isolated game directory");
  try
  {
   await RoomModDownload.DownloadAsync(cache, [mod with { Hash = new string('A', 64) }], null, CancellationToken.None);
   throw new Exception("Public Mod with a wrong room fingerprint was accepted");
  }
  catch (InvalidDataException) { }
  Console.WriteLine("Public Mod download passed with real hash lookup and mismatched room digest rejection.");
 }
 var guestSnapshot = await RoomEnvironment.ReadSnapshotAsync(guestInstance, CancellationToken.None);
 var delta = RoomModManifest.Compare(hostSnapshot.Mods, guestSnapshot.Mods);
 Check(delta.Missing.Single().Name == "first.jar" && delta.Extra.Single().Name == "renamed.jar",
  "File-level comparison missed required and extra files");
 var roomData = Path.Combine(fixture.FullName, "prepared");
 var prepSession = Guid.NewGuid();
 var missing = await RoomModPreparation.PrepareAsync(roomData, prepSession, guestPath,
  hostSnapshot.Profile, hostSnapshot.Mods, CancellationToken.None);
 Check(missing.Directory is null && missing.Missing.Single().Name == "first.jar"
  && !Directory.Exists(roomData), "Missing Mod created a partial preparation directory");
 var supplied = Path.Combine(fixture.FullName, "offline-copy.jar");
 File.Copy(hostMod, supplied);
 var fromFile = await RoomModPreparation.PrepareAsync(roomData, Guid.NewGuid(), guestPath, hostSnapshot.Profile,
  hostSnapshot.Mods, CancellationToken.None, [guestMod, supplied, supplied]);
 Check(fromFile.Directory is not null && File.ReadAllText(Path.Combine(fromFile.Directory, "offline-copy.jar")) == "same Mod"
  && Directory.GetFiles(fromFile.Directory).Length == 1 && File.Exists(supplied), "Selected JARs were not filtered by room hash");
 var twice = new[] { hostSnapshot.Mods[0], hostSnapshot.Mods[0] };
 var duplicates = await RoomModPreparation.PrepareAsync(roomData, Guid.NewGuid(), guestPath,
  hostSnapshot.Profile with { ModCount = 2, ModDigest = RoomModManifest.Digest(twice) }, twice, CancellationToken.None, [supplied, supplied]);
 Check(duplicates.Directory is null && duplicates.Missing.Count == 1, "One selected path counted as multiple required files");
 var disabled = Path.Combine(guestPath, "mods", "saved.jar.disabled");
 File.Copy(hostMod, disabled);
 var prepared = await RoomModPreparation.PrepareAsync(roomData, prepSession, guestPath,
  hostSnapshot.Profile, hostSnapshot.Mods, CancellationToken.None);
 Check(prepared.Directory is not null && File.ReadAllText(Path.Combine(prepared.Directory, "saved.jar")) == "same Mod"
  && Directory.GetFiles(prepared.Directory).Length == 1 && File.Exists(disabled) && File.Exists(guestMod),
  "Prepared directory did not reuse the disabled copy in isolation");
 var repeated = await RoomModPreparation.PrepareAsync(roomData, prepSession, guestPath,
  hostSnapshot.Profile, hostSnapshot.Mods, CancellationToken.None);
 Check(repeated.Directory == prepared.Directory, "Retry did not reuse the verified preparation");
 var parallelSession = Guid.NewGuid();
 var parallel = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => RoomModPreparation.PrepareAsync(
  roomData, parallelSession, guestPath, hostSnapshot.Profile, hostSnapshot.Mods, CancellationToken.None)));
 Check(parallel[0].Directory is not null && parallel[0].Directory == parallel[1].Directory
  && !Directory.EnumerateDirectories(Path.Combine(roomData, "room-mods"), ".pending-*").Any(),
  "Parallel preparations did not converge or left temporary files");
 File.WriteAllText(Path.Combine(prepared.Directory!, "extra.jar"), "unrelated");
 try
 {
  await RoomModPreparation.PrepareAsync(roomData, prepSession, guestPath,
   hostSnapshot.Profile, hostSnapshot.Mods, CancellationToken.None);
  throw new Exception("Changed preparation was accepted or overwritten");
 }
 catch (InvalidDataException) { }
 var renamed = hostSnapshot.Mods[0] with { Name = "other.jar" };
 Check(RoomModManifest.Compare(hostSnapshot.Mods, [renamed]).Missing.Count == 0
  && RoomModManifest.Compare(hostSnapshot.Mods, [renamed, renamed]).Extra.Count == 1, "Hashes must account for names and multiplicity separately");
 using var manifestStop = new CancellationTokenSource();
 using var manifestListener = new TcpListener(IPAddress.Any, 0);
 using var manifestGame = new TcpListener(IPAddress.Any, 0);
 manifestListener.Start();
 manifestGame.Start();
 var session = Guid.NewGuid();
 var payload = RoomModManifest.Encode(hostSnapshot.Mods)!;
 var server = RoomModManifest.ServeAsync(manifestListener, session, payload, manifestStop.Token);
 var detailedRoom = LanRoomDirectory.Create("模组清单测试", ((IPEndPoint)manifestGame.LocalEndpoint).Port, hostSnapshot.Profile)
  with { Session = session, ManifestPort = ((IPEndPoint)manifestListener.LocalEndpoint).Port };
 var detailedPublish = LanRoomDirectory.PublishAsync(detailedRoom, manifestStop.Token);
 try
 {
  var detailedLookup = await LanRoomDirectory.FindAsync(detailedRoom.Code, TimeSpan.FromSeconds(2), manifestStop.Token);
  Check(detailedLookup.Offer == detailedRoom && detailedLookup.Endpoint is not null, "LAN lookup dropped the manifest port");
  var address = new IPEndPoint(detailedLookup.Endpoint!.Address, detailedLookup.Offer!.ManifestPort!.Value);
  var manifest = await RoomModManifest.FetchAsync(address, session, hostSnapshot.Profile, CancellationToken.None);
  Check(manifest.SequenceEqual(hostSnapshot.Mods), "LAN manifest round trip changed file entries");
  try
  {
   await RoomModManifest.FetchAsync(address, session, guestSnapshot.Profile, CancellationToken.None);
   throw new Exception("Manifest with a mismatched hash was accepted");
  }
  catch (InvalidDataException) { }
  try
  {
   await RoomModManifest.FetchAsync(address, Guid.NewGuid(), hostSnapshot.Profile, CancellationToken.None);
   throw new Exception("Manifest was returned for the wrong room session");
  }
  catch (EndOfStreamException) { }
 }
 finally
 {
  manifestStop.Cancel();
  await server;
  await detailedPublish;
 }
 Check(File.Exists(hostMod) && File.Exists(guestMod), "Profile scan changed local files");
 var localFabric = Path.Combine(fixture.FullName, "cached-fabric");
 var emptyFabric = await RoomGameClient.CheckCachedFabricAsync(localFabric, "1.21.1", "0.16.0", CancellationToken.None);
 Check(emptyFabric is null && !Directory.Exists(localFabric), "Offline Fabric check must not create a cache");
 var fabricProfile = Path.Combine(localFabric, "room-game", "fabric", "game-1.21.1-loader-0.16.0", "profile.json");
 Directory.CreateDirectory(Path.GetDirectoryName(fabricProfile)!);
 var fabricBytes = new byte[] { 4, 5, 6 };
 var fabricHash = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(fabricBytes));
 var localFabricProfile = $$$$"""
  {"inheritsFrom":"1.21.1","mainClass":"net.fabricmc.loader.impl.launch.knot.KnotClient","libraries":[
   {"name":"net.fabricmc:fabric-loader:0.16.0","url":"https://maven.fabricmc.net/","sha1":"{{{{fabricHash}}}}"},
   {"name":"net.fabricmc:intermediary:1.21.1","url":"https://maven.fabricmc.net/"}
  ]}
  """;
 await File.WriteAllTextAsync(fabricProfile, localFabricProfile.Replace("fabric-loader:0.16.0", "fabric-loader:0.16.1"));
 Check(await RoomGameClient.CheckCachedFabricAsync(localFabric, "1.21.1", "0.16.0", CancellationToken.None) is null,
  "Preflight accepted a profile for a different loader version");
 await File.WriteAllTextAsync(fabricProfile, localFabricProfile);
 var localFabricJar = Path.Combine(localFabric, "room-game", "libraries", "net", "fabricmc", "fabric-loader", "0.16.0", "fabric-loader-0.16.0.jar");
 Directory.CreateDirectory(Path.GetDirectoryName(localFabricJar)!);
 await File.WriteAllBytesAsync(localFabricJar, fabricBytes);
 var partialFabric = await RoomGameClient.CheckCachedFabricAsync(localFabric, "1.21.1", "0.16.0", CancellationToken.None);
 Check(partialFabric is { Valid: 1, Total: 2, MissingChecksums: 1 }, "Older Fabric cache did not report missing checksum evidence");
 await File.WriteAllBytesAsync(localFabricJar, [7, 8, 9]);
 var brokenFabric = await RoomGameClient.CheckCachedFabricAsync(localFabric, "1.21.1", "0.16.0", CancellationToken.None);
 Check(brokenFabric is { Valid: 0, Total: 2 }, "Fabric preflight accepted a same-size corrupted JAR");
 if (Environment.GetEnvironmentVariable("DM_TEST_FABRIC") == "1")
 {
  var testGame = Environment.GetEnvironmentVariable("DM_TEST_FABRIC_GAME") ?? "1.21.1";
  var testLoader = Environment.GetEnvironmentVariable("DM_TEST_FABRIC_LOADER") ?? "0.16.0";
  var fabricData = Path.Combine(fixture.FullName, "fabric-loader");
  var fabric = await RoomGameClient.PrepareFabricAsync(fabricData, testGame, testLoader, null, CancellationToken.None);
  using var profileJson = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(fabric.Profile));
  var loaderJar = Path.Combine(fabricData, "room-game", "libraries", "net", "fabricmc", "fabric-loader", testLoader, $"fabric-loader-{testLoader}.jar");
  Check(profileJson.RootElement.GetProperty("inheritsFrom").GetString() == testGame
   && fabric.LibraryCount >= 8 && File.Exists(loaderJar), "Fabric profile or libraries were not prepared");
  var reuse = await RoomGameClient.PrepareFabricAsync(fabricData, testGame, testLoader, null, CancellationToken.None);
  Check(reuse == fabric, "Fabric did not preserve the exact requested profile");
  var checkedFabric = await RoomGameClient.CheckCachedFabricAsync(fabricData, testGame, testLoader, CancellationToken.None);
  Check(checkedFabric is { MissingChecksums: 0 } && checkedFabric.Valid == fabric.LibraryCount && checkedFabric.Total == fabric.LibraryCount,
   "Fabric preflight must reuse the checksums fetched during preparation");
  Console.WriteLine($"Verified Fabric {testLoader} on Minecraft {testGame} with {fabric.LibraryCount} official libraries.");
  if (Environment.GetEnvironmentVariable("DM_TEST_FABRIC_INSTALL") == "1")
  {
   var requiredFabric = profile with { GameVersion = testGame, LoaderVersion = testLoader,
    JavaMajor = null, ModCount = 0, ModDigest = RoomModManifest.Digest([]) };
   var preparedFabricInstall = await InternetRoomPreparation.PrepareAsync(fabricData, requiredFabric, [],
    new Progress<string>(Console.WriteLine), CancellationToken.None);
   Check(preparedFabricInstall is not null && await RoomEnvironment.FindCompatibleAsync([preparedFabricInstall], requiredFabric, CancellationToken.None) is not null,
    "Fabric installation did not produce the requested game and loader");
   Console.WriteLine($"Verified instance preparation for Minecraft {testGame} + Fabric {testLoader}.");
  }
 }
 Check(RoomGameClient.CanPrepare("1.21.1") && RoomGameClient.CanPrepare("24w33a")
  && !RoomGameClient.CanPrepare("../other") && !RoomGameClient.CanPrepare("1.21."), "Game version cannot be used as a safe cache name");
 var nativeFixture = Path.Combine(fixture.FullName, "native-archives");
 Directory.CreateDirectory(nativeFixture);
 var nativeArchive = Path.Combine(nativeFixture, "natives.jar");
 using (var zip = System.IO.Compression.ZipFile.Open(nativeArchive, System.IO.Compression.ZipArchiveMode.Create))
 {
  using (var dll = new StreamWriter(zip.CreateEntry("native.dll").Open()))
   dll.Write("native fixture");
  zip.CreateEntry("META-INF/ignored.dll");
 }
 var nativeTarget = Path.Combine(nativeFixture, "output");
 Directory.CreateDirectory(nativeTarget);
 await RoomGameClient.ExtractNativeArchiveAsync(nativeArchive, nativeTarget, ["META-INF/"], CancellationToken.None);
 Check(File.ReadAllText(Path.Combine(nativeTarget, "native.dll")) == "native fixture"
  && Directory.GetFiles(nativeTarget, "*", SearchOption.AllDirectories).Length == 1,
  "Native extraction did not preserve the DLL or honor exclusions");
 using (var zip = System.IO.Compression.ZipFile.Open(nativeArchive, System.IO.Compression.ZipArchiveMode.Update))
  zip.CreateEntry("../escape.dll");
 var badNativeTarget = Path.Combine(nativeFixture, "bad-output");
 Directory.CreateDirectory(badNativeTarget);
 var blockedArchive = false;
 try { await RoomGameClient.ExtractNativeArchiveAsync(nativeArchive, badNativeTarget, ["META-INF/"], CancellationToken.None); }
 catch (InvalidDataException) { blockedArchive = true; }
 Check(blockedArchive && !File.Exists(Path.Combine(nativeFixture, "escape.dll")), "Native extraction accepted an escaping path");
 if (Environment.GetEnvironmentVariable("DM_TEST_GAME_NATIVES") == "1")
 {
  var nativeData = Path.Combine(fixture.FullName, "official-native-cache");
  const string legacyVersion = "1.16.5";
  await RoomGameClient.PrepareLibrariesAsync(nativeData, legacyVersion, null, CancellationToken.None);
  var legacyGame = await RoomGameClient.PrepareAsync(nativeData, legacyVersion, null, CancellationToken.None);
  var staged = await RoomGameClient.PrepareWindowsNativesAsync(nativeData, legacyGame, "amd64", CancellationToken.None);
  Check(staged is not null && File.Exists(Path.Combine(staged, "lwjgl.dll"))
   && !Directory.Exists(Path.Combine(staged, "META-INF")), "Official legacy Windows native DLLs were not staged");
  Console.WriteLine($"Official Minecraft {legacyVersion} Windows native libraries were staged.");
 }
 var preflightData = Path.Combine(Path.GetTempPath(), "dm-preflight-" + Guid.NewGuid().ToString("N"));
 try
 {
  var empty = await RoomGameClient.CheckCachedLaunchFilesAsync(preflightData, "1.21.1", CancellationToken.None);
  Check(empty is null && !Directory.Exists(preflightData), "Preflight must not create a missing cache");
  var gameBytes = new byte[] { 1, 2, 3 };
  var hash = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(gameBytes));
  var assetBytes = System.Text.Encoding.UTF8.GetBytes($$$$"""
   {"objects":{"test/sound.ogg":{"hash":"{{{{hash}}}}","size":3},"test/alias.ogg":{"hash":"{{{{hash}}}}","size":3}}}
   """);
  var indexHash = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(assetBytes));
  var metadata = System.Text.Encoding.UTF8.GetBytes($$$$"""
   {"id":"1.21.1","javaVersion":{"majorVersion":21},"assetIndex":{"id":"17","size":{{{{assetBytes.Length}}}},"sha1":"{{{{indexHash}}}}"},
   "downloads":{"client":{"size":3,"sha1":"{{{{hash}}}}"}},"libraries":[
    {"downloads":{"artifact":{"path":"test/game/1/game-1.jar","sha1":"{{{{hash}}}}","size":3,"url":"https://libraries.minecraft.net/test/game/1/game-1.jar"}}}
   ]}
   """);
  var gameRoot = Path.Combine(preflightData, "room-game");
  var versionFolder = Path.Combine(gameRoot, "version-1.21.1-" + Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(metadata)));
  Directory.CreateDirectory(versionFolder);
  await File.WriteAllBytesAsync(Path.Combine(versionFolder, "version.json"), metadata);
  await File.WriteAllBytesAsync(Path.Combine(versionFolder, "client.jar"), gameBytes);
  var incomplete = await RoomGameClient.CheckCachedLaunchFilesAsync(preflightData, "1.21.1", CancellationToken.None);
  Check(incomplete is { ClientValid: true, ValidLibraries: 0, TotalLibraries: 1, JavaMajor: 21 },
   "Preflight must distinguish a verified client from a missing library and read the required Java version");
  Check(incomplete?.Assets is { Total: null } && !Directory.Exists(Path.Combine(gameRoot, "assets")),
   "Missing asset index must be reported without creating cache folders");
  var assetIndex = Path.Combine(gameRoot, "assets", "indexes", "17.json");
  Directory.CreateDirectory(Path.GetDirectoryName(assetIndex)!);
  await File.WriteAllBytesAsync(assetIndex, assetBytes);
  var partialAssets = await RoomGameClient.CheckCachedLaunchFilesAsync(preflightData, "1.21.1", CancellationToken.None);
  Check(partialAssets?.Assets is { Valid: 0, Total: 1 }, "Asset preflight must report missing content and deduplicate aliases");
  var assetKey = hash.ToLowerInvariant();
  var assetPath = Path.Combine(gameRoot, "assets", "objects", assetKey[..2], assetKey);
  Directory.CreateDirectory(Path.GetDirectoryName(assetPath)!);
  await File.WriteAllBytesAsync(assetPath, gameBytes);
  var library = Path.Combine(gameRoot, "libraries", "test", "game", "1", "game-1.jar");
  Directory.CreateDirectory(Path.GetDirectoryName(library)!);
  await File.WriteAllBytesAsync(library, gameBytes);
  var complete = await RoomGameClient.CheckCachedLaunchFilesAsync(preflightData, "1.21.1", CancellationToken.None);
  Check(complete is { ClientValid: true, ValidLibraries: 1, TotalLibraries: 1, Assets: { Valid: 1, Total: 1 } },
   "Preflight rejected valid files");
  await File.WriteAllBytesAsync(library, [4, 5, 6]);
  await File.WriteAllBytesAsync(Path.Combine(versionFolder, "client.jar"), [4, 5, 6]);
  await File.WriteAllBytesAsync(assetPath, [4, 5, 6]);
  var corrupted = await RoomGameClient.CheckCachedLaunchFilesAsync(preflightData, "1.21.1", CancellationToken.None);
  Check(corrupted is { ClientValid: false, ValidLibraries: 0, TotalLibraries: 1, Assets: { Valid: 0, Total: 1 } },
   "Preflight accepted same-size corruption");
  assetBytes[0] = (byte)'[';
  await File.WriteAllBytesAsync(assetIndex, assetBytes);
  var corruptIndex = await RoomGameClient.CheckCachedLaunchFilesAsync(preflightData, "1.21.1", CancellationToken.None);
  Check(corruptIndex?.Assets is { Total: null }, "Preflight accepted a corrupted asset index");
 }
 finally
 {
  if (Directory.Exists(preflightData)) Directory.Delete(preflightData, recursive: true);
 }
 if (Environment.GetEnvironmentVariable("DM_TEST_GAME_CLIENT") == "1")
 {
  var catalog = await RoomGameClient.LoadCatalogAsync(CancellationToken.None);
  Check(catalog.Versions.Any(item => item.Id == catalog.LatestRelease && item.Category == "正式版")
   && catalog.Versions.Any(item => item.Id == catalog.LatestSnapshot && item.Category == "预览版")
   && catalog.Versions.Any(item => item.Category == "远古版")
   && catalog.Versions.Any(item => item.Id == "24w14potato" && item.Category == "愚人节版"),
   "Official catalog did not preserve latest versions or categories");
  var clientData = Path.Combine(fixture.FullName, "game-client");
  var installed = await RoomGameClient.PrepareAsync(clientData, "1.21.1", null, CancellationToken.None);
  var libraries = RoomGameClient.ReadWindowsLibraries(await File.ReadAllBytesAsync(installed.Metadata));
  Check(libraries.Count > 20 && libraries.Any(item => item.Path.Contains("natives-windows", StringComparison.Ordinal))
   && !libraries.Any(item => item.Path.Contains("natives-linux", StringComparison.Ordinal) || item.Path.Contains("natives-macos", StringComparison.Ordinal)),
   "Official Windows library selection included the wrong platform");
  var libraryCount = await RoomGameClient.PrepareLibrariesAsync(clientData, "1.21.1", null, CancellationToken.None);
  var preflight = await RoomGameClient.CheckCachedLaunchFilesAsync(clientData, "1.21.1", CancellationToken.None);
  Check(preflight is { ClientValid: true, JavaMajor: 21 }
   && preflight.ValidLibraries == libraryCount && preflight.TotalLibraries == libraryCount,
   "Preflight must verify the real 1.21.1 client, Java requirement and cached Windows libraries");
  Check(libraryCount == libraries.Count && libraries.All(item => File.Exists(Path.Combine(clientData, "room-game", "libraries", item.Path))),
   "Official Windows libraries were not fully prepared");
  var assets = await RoomGameClient.LoadAssetIndexAsync(installed.Metadata, CancellationToken.None);
  Check(assets.Objects.Count > 100 && assets.Objects.Select(item => item.Hash).Distinct().Count() == assets.Objects.Count,
   "Official asset index was not verified and deduplicated");
  var sample = assets.Objects.First(item => item.Size is > 0 and < 10000);
  var assetCache = Path.Combine(clientData, "room-game", "assets");
  var indexFolder = Path.Combine(assetCache, "indexes");
  Directory.CreateDirectory(indexFolder);
  await File.WriteAllBytesAsync(Path.Combine(indexFolder, assets.Id + ".json"), assets.Bytes);
  var assetsRoot = Path.Combine(assetCache, "objects");
  Directory.CreateDirectory(assetsRoot);
  var downloadedAsset = await RoomGameClient.PrepareAssetAsync(assetsRoot, sample, CancellationToken.None);
  using (var file = File.OpenRead(downloadedAsset))
   Check(file.Length == sample.Size && Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(file)).Equals(sample.Hash, StringComparison.OrdinalIgnoreCase),
    "Minecraft resource object did not match its official index");
  var assetPreflight = await RoomGameClient.CheckCachedLaunchFilesAsync(clientData, "1.21.1", CancellationToken.None);
  Check(assetPreflight?.Assets is { Valid: 1 } verifiedAssets && verifiedAssets.Total == assets.Objects.Count,
   "Preflight must count the actual cached object against the official asset index");
  Console.WriteLine($"Official Minecraft asset preflight verified 1 of {assets.Objects.Count} objects in the partial cache.");
  using (var metadata = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(installed.Metadata)))
  {
   var expected = metadata.RootElement.GetProperty("downloads").GetProperty("client").GetProperty("sha1").GetString();
   using var jar = File.OpenRead(installed.Client);
   Check(string.Equals(expected, Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(jar)), StringComparison.OrdinalIgnoreCase),
    "Official Minecraft client did not match the verified metadata");
  }
  File.WriteAllText(installed.Client, "corrupt local cache");
  var repaired = await RoomGameClient.PrepareAsync(clientData, "1.21.1", null, CancellationToken.None);
  Check(repaired == installed && new FileInfo(repaired.Client).Length > 100000, "Invalid game client was not repaired");
  Console.WriteLine("Official Minecraft client verified and corrupt cache repaired.");
 }
 var javaInstalls = Path.Combine(fixture.FullName, "java-discovery");
 string AddJava(string name, string? version)
 {
  var home = Path.Combine(javaInstalls, name);
  Directory.CreateDirectory(Path.Combine(home, "bin"));
  File.WriteAllText(Path.Combine(home, "bin", "java.exe"), "discovery must not run this file");
  if (version is not null) File.WriteAllText(Path.Combine(home, "release"), $"JAVA_VERSION=\"{version}\"");
  return home;
 }
 var javaHome = AddJava("jdk-17", "17.0.19");
 var compatible = AddJava("jdk-21", "21.0.11");
 var unknown = AddJava("java-custom", null);
 var discovered = RoomJavaDiscovery.Find(javaHome, [javaInstalls, javaInstalls], 21, CancellationToken.None);
 Check(discovered.Count == 3 && discovered[0].Executable == Path.Combine(compatible, "bin", "java.exe")
  && discovered[0].DeclaredVersion is { Major: 21 } && discovered[1].DeclaredVersion is { Major: 17 }
  && discovered[2].Executable == Path.Combine(unknown, "bin", "java.exe") && discovered[2].DeclaredVersion is null,
  "Java discovery did not deduplicate, prioritize the required version, or preserve an unknown installation");
 using (var zipBuffer = new MemoryStream())
 {
  using (var zip = new System.IO.Compression.ZipArchive(zipBuffer, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
  {
   using var entry = zip.CreateEntry("temurin/../escape.exe").Open();
   entry.WriteByte(1);
  }
  zipBuffer.Position = 0;
  var extract = Path.Combine(fixture.FullName, "reject-java-zip");
  Directory.CreateDirectory(extract);
  try
  {
   await RoomJavaDownload.ExtractAsync(zipBuffer, extract, CancellationToken.None);
   throw new Exception("Java archive path traversal was accepted");
  }
  catch (InvalidDataException) { }
 }
 if (Environment.GetEnvironmentVariable("DM_TEST_JAVA_DOWNLOAD") == "1")
 {
  var cacheData = Path.Combine(fixture.FullName, "java-download");
  var runtime = await RoomJavaDownload.InstallAsync(cacheData, 21, null, CancellationToken.None);
  Check(runtime.Version.Major == 21 && File.Exists(runtime.Executable), "Downloaded Java is unavailable");
  var reused = await RoomJavaDownload.InstallAsync(cacheData, 21, null, CancellationToken.None);
  Check(runtime == reused, "Downloaded Java was not reused");
  Console.WriteLine($"Verified official Java download and cache reuse: {runtime.Version.Version}");
 }
}
finally
{
 var path = Path.GetFullPath(fixture.FullName);
 if (Path.GetDirectoryName(path) != Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()))
  || !Path.GetFileName(path).StartsWith("dm-room-profile-", StringComparison.Ordinal)) throw new InvalidOperationException("Unexpected profile fixture path");
 Directory.Delete(path, true);
}
Console.WriteLine("Environment checks passed: inherited Java, exact loader and content-based Mod comparison.");
using (var relay = new TcpListener(IPAddress.Loopback, 0))
using (var relayTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
{
 relay.Start();
 var port = ((IPEndPoint)relay.LocalEndpoint).Port;
 var request = CommunityResourceSearch.SearchCurseForgeAsync(new Uri($"http://127.0.0.1:{port}"),
  "Mod", "fabric api", "1.21.1", "Fabric", relayTimeout.Token);
 using var connection = await relay.AcceptTcpClientAsync(relayTimeout.Token);
 using var stream = connection.GetStream();
 using var reader = new StreamReader(stream, leaveOpen: true);
 var firstLine = await reader.ReadLineAsync(relayTimeout.Token);
 Check(firstLine?.Contains("query=fabric%20api&version=1.21.1&loader=Fabric") == true, "Relay filter request differs");
 while (await reader.ReadLineAsync(relayTimeout.Token) is { Length: > 0 } header)
  Check(!header.StartsWith("x-api-key:", StringComparison.OrdinalIgnoreCase), "Player sent a CurseForge credential");
 var body = """{"items":[{"title":"Fabric API","author":"FabricMC","description":"fixture","address":"https://www.curseforge.com/minecraft/mc-mods/fabric-api"},{"title":"wrong","address":"https://example.com/minecraft/mc-mods/a"}],"total":2}""";
 var response = System.Text.Encoding.UTF8.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {System.Text.Encoding.UTF8.GetByteCount(body)}\r\nConnection: close\r\n\r\n{body}");
 await stream.WriteAsync(response, relayTimeout.Token);
 var found = await request;
 Check(found.Items.Single() is { Title: "Fabric API", Source: "CurseForge" } && found.Total == 2,
  "Relay result was not mapped or accepted an untrusted project URL");
}
if (Environment.GetEnvironmentVariable("DM_TEST_RESOURCE_SEARCH") == "1")
{
 var resources = await CommunityResourceSearch.SearchModrinthAsync("Mod", "sodium", "1.21.1", "Fabric", CancellationToken.None);
 Check(resources.Items.Any(item => item.Title.Equals("Sodium", StringComparison.OrdinalIgnoreCase)
  && item.Address.Host == "modrinth.com") && resources.Total >= resources.Items.Count, "Modrinth search did not return the expected project");
 var sodium = resources.Items.First(item => item.Title.Equals("Sodium", StringComparison.OrdinalIgnoreCase));
 var versions = await CommunityResourceSearch.ModrinthVersionsAsync(sodium, "1.21.1", "Fabric", CancellationToken.None);
 Check(versions.Count > 0 && versions.All(item => item.GameVersions.Contains("1.21.1") && item.Loaders.Contains("fabric"))
  && versions.SelectMany(item => item.Files).Any(file => file.Address.Host == "cdn.modrinth.com"
   && file.Name.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) && file.Size > 0),
  "Modrinth version filters or original files did not match the selected project");
 var sourceFile = versions.SelectMany(item => item.Files).First(CommunityResourceDownload.CanSave);
 var resourceFixture = Directory.CreateTempSubdirectory("dm-resource-download-").FullName;
 try
 {
  var saved = await CommunityResourceDownload.SaveAsync(resourceFixture, sourceFile, CancellationToken.None);
  using (var original = File.OpenRead(saved))
   Check(original.Length == sourceFile.Size && Convert.ToHexString(System.Security.Cryptography.SHA512.HashData(original))
    .Equals(sourceFile.Hash, StringComparison.OrdinalIgnoreCase), "Saved Modrinth file did not match its manifest");
  var reused = await CommunityResourceDownload.SaveAsync(resourceFixture, sourceFile, CancellationToken.None);
  Check(reused == saved && Path.GetFileName(saved) == sourceFile.Name, "Verified resource was not reused with its original filename");
  Check(!CommunityResourceDownload.CanSave(sourceFile with { Name = "..\\outside.jar" })
   && !CommunityResourceDownload.CanSave(sourceFile with { Name = "CON.jar" }), "Unsafe local file name accepted");
  var selected = versions.First(item => item.Files.Contains(sourceFile));
  var gameFolder = Path.Combine(resourceFixture, "instance");
  Directory.CreateDirectory(gameFolder);
  var instance = new GameInstance("target", "Test Fabric", gameFolder, "fabric-test", "1.21.1", "Fabric");
  Check(CommunityResourceInstall.CanInstall("Mod", selected, sourceFile, instance)
   && !CommunityResourceInstall.CanInstall("Mod", selected, sourceFile, instance with { Loader = "Forge" })
   && !CommunityResourceInstall.CanInstall("Mod", selected with { RequiredDependencies = 1 }, sourceFile, instance),
   "Resource install did not enforce loader and dependency checks");
  var installed = await CommunityResourceInstall.InstallAsync("Mod", selected, sourceFile, instance, saved, CancellationToken.None);
  Check(installed == Path.Combine(gameFolder, "mods", sourceFile.Name) && File.Exists(installed) && File.Exists(saved),
   "Verified file was not installed in the chosen instance");
  Check(await CommunityResourceInstall.InstallAsync("Mod", selected, sourceFile, instance, saved, CancellationToken.None) == installed,
   "Repeated install did not reuse the matching existing file");
  Check(selected.Id is not null, "Modrinth version identifier was not retained");
  var exact = new CommunityDependency("required", sodium.Address.Segments.Last(), selected.Id, null);
  var unpinned = new CommunityDependency("optional", exact.ProjectId, null, null);
  var renamedDependency = Path.Combine(gameFolder, "mods", "renamed.jar");
  File.Move(installed, renamedDependency);
  var dependencyChecks = await CommunityResourceSearch.CheckModrinthDependenciesAsync([exact, unpinned], instance, CancellationToken.None);
  Check(dependencyChecks[0].Status == "已启用指定版本" && dependencyChecks[1].Status.Contains("手动确认"), "Exact dependency was not matched by content");
  File.Move(renamedDependency, renamedDependency + ".disabled");
  dependencyChecks = await CommunityResourceSearch.CheckModrinthDependenciesAsync([exact], instance, CancellationToken.None);
  Check(dependencyChecks.Single().Status == "已禁用指定版本", "Disabled dependency was counted as enabled");
  Check(dependencyChecks.Single().Download is null, "Disabled dependency offered a duplicate download");
  var missingInstance = instance with { GameDirectory = Path.Combine(resourceFixture, "empty-instance") };
  Directory.CreateDirectory(missingInstance.GameDirectory);
  dependencyChecks = await CommunityResourceSearch.CheckModrinthDependenciesAsync([exact, unpinned], missingInstance, CancellationToken.None);
  var exactFile = dependencyChecks[0].Download;
  Check(exactFile is not null && exactFile.Hash == sourceFile.Hash && dependencyChecks[1].Download is null,
   "Missing pinned dependency did not expose only the verified original");
  var dependencyFile = await CommunityResourceDownload.SaveAsync(Path.Combine(resourceFixture, "dependency-cache"), exactFile!, CancellationToken.None);
  Check(File.ReadAllBytes(dependencyFile).SequenceEqual(File.ReadAllBytes(saved))
   && !Directory.Exists(Path.Combine(missingInstance.GameDirectory, "mods")),
   "Dependency download modified the checked instance");
  var leaf = dependencyChecks[0].InstallVersion;
  Check(leaf is not null && leaf.Id == selected.Id && CommunityResourceInstall.CanInstall("Mod", leaf, exactFile!, missingInstance),
   "Eligible direct dependency was not prepared for installation");
  var dependencyInstalled = await CommunityResourceInstall.InstallAsync("Mod", leaf!, exactFile!, missingInstance, dependencyFile, CancellationToken.None);
  Check(File.ReadAllBytes(dependencyInstalled).SequenceEqual(File.ReadAllBytes(saved)), "Dependency was not installed as the verified file");
  dependencyChecks = await CommunityResourceSearch.CheckModrinthDependenciesAsync([exact], missingInstance, CancellationToken.None);
  Check(dependencyChecks.Single() is { Status: "已启用指定版本", InstallVersion: null }, "Installed dependency was still shown as missing");
  File.Move(renamedDependency + ".disabled", installed);
  File.WriteAllText(installed, "preserve existing");
  try
  {
   await CommunityResourceInstall.InstallAsync("Mod", selected, sourceFile, instance, saved, CancellationToken.None);
   throw new Exception("Install overwrote a different existing file");
  }
  catch (InvalidDataException) { Check(File.ReadAllText(installed) == "preserve existing", "Existing file changed"); }
  var packFile = Path.Combine(resourceFixture, "sample.zip");
  using (var archive = System.IO.Compression.ZipFile.Open(packFile, System.IO.Compression.ZipArchiveMode.Create))
  using (var writer = new StreamWriter(archive.CreateEntry("pack.mcmeta").Open()))
   writer.Write("""{"pack":{"pack_format":34,"description":"fixture"}}""");
  var packBytes = File.ReadAllBytes(packFile);
  var pack = sourceFile with { Name = "sample.zip", Size = packBytes.Length,
   Hash = Convert.ToHexString(System.Security.Cryptography.SHA512.HashData(packBytes)) };
  var packVersion = selected with { Loaders = ["minecraft"], Files = [pack] };
  var installedPack = await CommunityResourceInstall.InstallAsync("资源包", packVersion, pack, instance, packFile, CancellationToken.None);
  Check(installedPack == Path.Combine(gameFolder, "resourcepacks", "sample.zip")
   && File.ReadAllBytes(installedPack).SequenceEqual(packBytes), "Verified resource pack did not reach the resourcepacks directory");
 }
 finally
 {
  var resolved = Path.GetFullPath(resourceFixture);
  if (Path.GetDirectoryName(resolved) != Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath()))
   || !Path.GetFileName(resolved).StartsWith("dm-resource-download-", StringComparison.Ordinal))
   throw new InvalidOperationException("Unexpected resource fixture path");
  Directory.Delete(resolved, true);
 }
 var noResources = await CommunityResourceSearch.SearchModrinthAsync("光影包", Guid.NewGuid().ToString("N"), null, null, CancellationToken.None);
 Check(noResources.Items.Count == 0 && noResources.Total == 0, "Modrinth empty search was not preserved");
 Console.WriteLine("Modrinth live search passed with version/loader filters and empty results.");
}
Check(RoomJavaProbe.Parse("openjdk version \"21.0.8\" 2025-07-15 LTS") is { Major: 21, Version: "21.0.8" }
 && RoomJavaProbe.Parse("java version \"1.8.0_402\"\r\nJava Runtime") is { Major: 8 }
 && RoomJavaProbe.Parse("Picked up JAVA_TOOL_OPTIONS: openjdk version \"21.0.1\"") is null
 && RoomJavaProbe.Parse("openjdk version \"21garbage\"") is null, "Java version parser accepted or rejected the wrong output");
var testJavaExecutables = Environment.GetEnvironmentVariable("DM_TEST_JAVA_EXECUTABLES") ?? "";
foreach (var javaExecutable in testJavaExecutables.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
{
 var java = await RoomJavaProbe.ReadAsync(javaExecutable, CancellationToken.None);
 Check(java.Major > 0, "Local Java did not return an actual version");
 Console.WriteLine($"Live Java probe passed: {java.Version}");
}
if (testJavaExecutables.Length > 0)
{
 var installed = RoomJavaDiscovery.FindInstalled(21, CancellationToken.None);
 Check(installed.Count > 0 && installed[0].DeclaredVersion is { Major: 21 }, "System scan did not prioritize installed Java 21");
 Console.WriteLine($"System Java discovery passed: {installed.Count} installations");
}

sealed class FabricSslFailureHandler : System.Net.Http.HttpMessageHandler
{
 protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  if (request.RequestUri!.Host == "meta.fabricmc.net")
   throw new System.Net.Http.HttpRequestException("SSL connection failed", new System.Security.Authentication.AuthenticationException("fixture"));
  if (request.RequestUri.Host != "bmclapi2.bangbang93.com") throw new InvalidOperationException("Unexpected fallback host");
  return Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK)
   { Content = new System.Net.Http.StringContent("mirror-ok") });
 }
}

sealed class InlineInstallerOutput(List<string> lines) : IProgress<string>
{
 public void Report(string value) { lock (lines) lines.Add(value); }
}

sealed class InstallerStartedOutput(TaskCompletionSource started) : IProgress<string>
{
 public void Report(string value) => started.TrySetResult();
}

sealed class SlowHeaderWinnerHandler : System.Net.Http.HttpMessageHandler
{
 protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken token)
 {
  System.Net.Http.HttpContent content = request.RequestUri!.Host == "libraries.minecraft.net"
   ? new System.Net.Http.StreamContent(new DelayedDownloadStream())
   : new System.Net.Http.StringContent("mirror-fast");
  return Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content });
 }
}
sealed class DelayedDownloadStream : Stream
{
 readonly MemoryStream source = new("official-slow"u8.ToArray());
 public override bool CanRead => true;
 public override bool CanSeek => false;
 public override bool CanWrite => false;
 public override long Length => source.Length;
 public override long Position { get => source.Position; set => throw new NotSupportedException(); }
 public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
 public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
 { await Task.Delay(300, token); return await source.ReadAsync(buffer, token); }
 public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken token) => ReadAsync(buffer.AsMemory(offset, count), token).AsTask();
 public override void Flush() => throw new NotSupportedException();
 public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
 public override void SetLength(long value) => throw new NotSupportedException();
 public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
 protected override void Dispose(bool disposing) { if (disposing) source.Dispose(); base.Dispose(disposing); }
}

sealed class CountingVanillaInstaller : CmlLib.Core.Installers.IGameInstaller
{
 public int Calls;
 public ValueTask Install(IEnumerable<CmlLib.Core.Files.GameFile> files,
  IProgress<CmlLib.Core.Installers.InstallerProgressChangedEventArgs>? progress,
  IProgress<CmlLib.Core.ByteProgress>? bytes, CancellationToken token)
 { Calls++; return ValueTask.CompletedTask; }
}
sealed class LoaderInstallProbe : CmlLib.Core.Installer.Forge.IForgeInstaller
{
 public bool Installed;
 public string VersionName => "loader-probe";
 public Task Install(CmlLib.Core.MinecraftPath path, CmlLib.Core.Installers.IGameInstaller installer, CmlLib.Core.Installer.Forge.ForgeInstallOptions options)
 { Installed = true; return Task.CompletedTask; }
}


sealed class FullPayloadHandler : System.Net.Http.HttpMessageHandler
{
 public static readonly byte[] Bytes = Enumerable.Range(0, 100000).Select(index => (byte)(index % 251)).ToArray();
 protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken token) =>
  Task.FromResult(new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK)
   { Content = new System.Net.Http.ByteArrayContent(Bytes) });
}
