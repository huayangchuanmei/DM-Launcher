using System.IO;
using System.Text.Json;

namespace DMLauncher;

internal sealed record RoomEnvironment(string GameVersion, string VersionId, string Loader, string? LoaderVersion,
 int? JavaMajor, int ModCount, string ModDigest)
{
 internal bool IsValid() =>
  IsVersionToken(GameVersion) && IsVersionToken(VersionId)
  && Loader is "Vanilla" or "Fabric" or "Forge" or "NeoForge" or "Quilt" or "OptiFine" or "Unknown"
  && (LoaderVersion is null || IsVersionToken(LoaderVersion))
  && (JavaMajor is null or (> 0 and <= 100))
  && ModCount >= 0 && ModDigest is { Length: 64 } && ModDigest.All(char.IsAsciiHexDigit);

 internal static async Task<RoomEnvironment> ReadAsync(GameInstance instance, CancellationToken cancellationToken) =>
  (await ReadSnapshotAsync(instance, cancellationToken).ConfigureAwait(false)).Profile;

 internal static async Task<GameInstance?> FindCompatibleAsync(IEnumerable<GameInstance> instances,
  RoomEnvironment required, CancellationToken token)
 {
  if (!required.IsValid()) throw new InvalidDataException("房间环境无效。");
  foreach (var instance in instances)
  {
   token.ThrowIfCancellationRequested();
   RoomEnvironment actual;
   try
   {
    var metadata=(await ReadSnapshotAsync(instance,token,false).ConfigureAwait(false)).Profile;
    if(metadata.GameVersion!=required.GameVersion||metadata.Loader!=required.Loader||!SameLoaderVersion(required.Loader,required.GameVersion,metadata.LoaderVersion,required.LoaderVersion))continue;
    actual=await ReadAsync(instance,token).ConfigureAwait(false);
   }
   catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException) { continue; }
   if (actual.GameVersion == required.GameVersion && actual.Loader == required.Loader
    && SameLoaderVersion(required.Loader, required.GameVersion, actual.LoaderVersion, required.LoaderVersion) && actual.ModCount == required.ModCount
    && string.Equals(actual.ModDigest, required.ModDigest, StringComparison.OrdinalIgnoreCase))
    return instance;
  }
  return null;
 }

 internal static bool SameLoaderVersion(string loader, string game, string? first, string? second)
 {
  string? Normalize(string? value) => loader == "Forge" && value?.StartsWith(game + "-", StringComparison.Ordinal) == true
   ? value[(game.Length + 1)..] : loader == "OptiFine" && value?.StartsWith(game + "_", StringComparison.Ordinal) == true
    ? value[(game.Length + 1)..] : value;
  return Normalize(first) == Normalize(second);
 }

 internal static async Task<(RoomEnvironment Profile, IReadOnlyList<RoomModFile> Mods)> ReadSnapshotAsync(
  GameInstance instance, CancellationToken cancellationToken, bool includeMods = true)
 {
  string? loader = null;
  string? loaderVersion = null;
  int? java = null;
  var gameVersion = instance.Version;
  var id = instance.VersionId;
  var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  while (true)
  {
   cancellationToken.ThrowIfCancellationRequested();
   if (!IsVersionToken(id) || !visited.Add(id) || visited.Count > 8)
    throw new InvalidDataException("实例版本标识或继承链无效。");
   var path = Path.Combine(instance.GameDirectory, "versions", id, id + ".json");
   if (visited.Count > 1 && !File.Exists(path)) break;
   using var file = File.OpenRead(path);
   if (file.Length > 4 * 1024 * 1024) throw new InvalidDataException("实例版本描述文件过大。");
   using var document = await JsonDocument.ParseAsync(file, cancellationToken: cancellationToken).ConfigureAwait(false);
   var root = document.RootElement;
   gameVersion=InstanceLibrary.MetadataVersion(root,gameVersion);
   if (Text(root, "id") != id) throw new InvalidDataException("实例版本描述文件中的标识不一致。");
   if (java is null && root.TryGetProperty("javaVersion", out var runtime) && runtime.ValueKind == JsonValueKind.Object
    && runtime.TryGetProperty("majorVersion", out var major) && major.ValueKind == JsonValueKind.Number && major.TryGetInt32(out var number))
    java = number;
   if (loader is null && root.TryGetProperty("libraries", out var libs) && libs.ValueKind == JsonValueKind.Array)
   {
    foreach (var library in libs.EnumerateArray())
    {
     var coordinate = Text(library, "name")?.Split(':', 4);
     if (coordinate is not { Length: >= 3 }) continue;
     var known = (coordinate[0], coordinate[1]) switch
     {
      ("net.fabricmc", "fabric-loader") => "Fabric",
      ("net.minecraftforge", "forge" or "fmlloader") => "Forge",
      ("net.neoforged", "neoforge") => "NeoForge",
      ("org.quiltmc", "quilt-loader") => "Quilt",
      ("optifine", "OptiFine") => "OptiFine",
      _ => null
     };
     if (known is null) continue;
     loader = known;
     loaderVersion = coordinate[2];
     break;
    }
   }
   var declaredNeo = ReadNeoForgeVersion(root);
   if (declaredNeo is not null)
   {
    if (loader is not null && (loader != "NeoForge" || loaderVersion != declaredNeo))
     throw new InvalidDataException("NeoForge 启动参数与运行库声明的版本不一致。");
    loader = "NeoForge";
    loaderVersion = declaredNeo;
   }
   var parent = Text(root, "inheritsFrom");
   if (parent is null)
   {
    if (Text(root, "mainClass") == "net.minecraft.client.main.Main")
     loader ??= "Vanilla";
    break;
   }
   gameVersion = parent;
   id = parent;
  }

  var mods = new List<RoomModFile>();
  var gameDirectory = InstancePaths.Game(instance);
  foreach (var mod in includeMods ? RoomEffectiveMods.Read(gameDirectory) : Array.Empty<LocalModFile>())
  {
   cancellationToken.ThrowIfCancellationRequested();
   mods.Add(await RoomModManifest.ReadModAsync(mod, cancellationToken).ConfigureAwait(false));
  }
  var profile = new RoomEnvironment(gameVersion, instance.VersionId, loader ?? "Unknown", loaderVersion, java,
   mods.Count, RoomModManifest.Digest(mods));
  if (!profile.IsValid()) throw new InvalidDataException("实例中的版本或 Java 声明无法用于房间检查。");
  return (profile, mods);
 }

 static string? ReadNeoForgeVersion(JsonElement root)
 {
  var mainClass = Text(root, "mainClass");
  var recognized = mainClass?.StartsWith("net.neoforged.fml.", StringComparison.Ordinal) == true;
  if (root.TryGetProperty("libraries", out var libraries) && libraries.ValueKind == JsonValueKind.Array)
   recognized |= libraries.EnumerateArray().Any(item => Text(item, "name") is { } name
    && (name.StartsWith("net.neoforged:neoforge:", StringComparison.Ordinal)
     || name.StartsWith("net.neoforged.fancymodloader:loader:", StringComparison.Ordinal)));
  if (!recognized || !root.TryGetProperty("arguments", out var arguments) || arguments.ValueKind != JsonValueKind.Object
   || !arguments.TryGetProperty("game", out var game) || game.ValueKind != JsonValueKind.Array) return null;
  string? ReadFlag(string flag)
  {
   string? found = null;
   for (var index = 0; index < game.GetArrayLength(); index++)
   {
    if (game[index].ValueKind != JsonValueKind.String || game[index].GetString() != flag) continue;
    if (found is not null || index + 1 >= game.GetArrayLength() || game[index + 1].ValueKind != JsonValueKind.String)
     throw new InvalidDataException("NeoForge 版本启动参数无效。");
    found = game[index + 1].GetString();
    if (!IsVersionToken(found)) throw new InvalidDataException("NeoForge 版本启动参数无效。");
   }
   return found;
  }
  var version = ReadFlag("--fml.neoForgeVersion");
  var minecraft = ReadFlag("--fml.mcVersion");
  var declaredGame = InstanceLibrary.MetadataVersion(root, "");
  if (version is not null && minecraft is not null && declaredGame.Length>0 && minecraft != declaredGame)
   throw new InvalidDataException("NeoForge 声明的游戏版本与继承版本不一致。");
  return version;
 }

 static bool IsVersionToken(string? value) => value is { Length: > 0 and <= 200 } && value is not ("." or "..")
  && value.Trim() == value && !value.EndsWith('.')
  && !value.Any(c => char.IsControl(c) || c is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|');

 static string? Text(JsonElement root, string property) =>
  root.ValueKind == JsonValueKind.Object && root.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
   ? value.GetString() : null;
}
