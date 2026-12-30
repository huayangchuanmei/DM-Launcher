using System.IO;
using System.Text.Json;

namespace DMLauncher;

internal sealed record LauncherOptions
{
 public string? DefaultVersionIsolation {get;init;}
 public string VersionIsolationOverride {get;init;}="Inherit";
 public bool GameWelcomeSeen { get; init; }
 public string ExtraJvmArguments { get; init; } = "";
 public string ExtraGameArguments { get; init; } = "";
 public bool BeforeLaunchEnabled { get; init; }
 public string BeforeLaunchExecutable { get; init; } = "";
 public string BeforeLaunchArguments { get; init; } = "";
 public int BeforeLaunchTimeout { get; init; } = 60;
 public string PlayerName { get; init; } = "";
 public bool UseOfflineAccount { get; init; }
 public string JavaPath { get; init; } = "";
 public int MemoryMb { get; init; } = 4096;
 public bool AutomaticMemory { get; init; } = true;
 public int Width { get; init; } = 1280;
 public int Height { get; init; } = 720;
 public bool FullScreen { get; init; }
 public int AfterLaunch { get; init; }
 public string WindowTitle { get; init; } = "";
 public string DownloadMode { get; init; } = "Auto";
 public int DownloadParallel { get; init; } = 8;
 public double BackgroundOpacity { get; init; } = 1;
 public int FontPercent {get;init;}=100;
 public double HomeButtonOpacity { get; init; } = .7;
 public double ThemeOpacity { get; init; } = 1;
 public string ContentColor { get; init; } = "#F2F6F9";
 public double ContentOpacity { get; init; } = 1;
 public string CardColor { get; init; } = "#FFFFFF";
 public double CardOpacity { get; init; } = 1;
 public string ThemePreset { get; init; } = "cream-cloud-island";
 public string Accent { get; init; } = BrandPalette.DefaultAccent;
 public bool GlassEffect {get;init;}=true;
 public bool InterfaceAnimation {get;init;}=true;
 public int AvatarReminderMinutes {get;init;}=30;
 public bool AvatarRoutine {get;init;}=true;
 public bool AvatarPhysics {get;init;}=true;
 public bool HideHomePet {get;init;}
 public bool ReducedMotion {get;init;}
 public bool EnhancedContrast {get;init;}
 public string RoomDirectoryUrl { get; init; } = "";
 public string CurseForgeRelay { get; init; } = "";
 public string MicrosoftClientId { get; init; } = "";
}

internal static class LauncherSettings
{
 sealed record State(LauncherOptions Global, Dictionary<string, LauncherOptions> Instances,int PaletteVersion=0);
 static readonly object Gate = new();
 internal static LauncherOptions Active { get; private set; } = new();
 static State Read(string data)
 {
  var path = Path.Combine(data, "launcher-settings.json");
  if (!File.Exists(path)) return new(new(), new());
  try
  {
   var state = JsonSerializer.Deserialize<State>(File.ReadAllText(path)) ?? throw new JsonException("设置为空。");
   LauncherOptions Normalize(LauncherOptions value)
   {
    if(value.JavaPath.Length>0 && !File.Exists(value.JavaPath)) value=value with { JavaPath="" };
    if(state.PaletteVersion==0 && BrandPalette.IsLegacy(value)) value=value with{Accent=BrandPalette.DefaultAccent};
    Validate(value); return value;
   }
   return new(Normalize(state.Global),state.Instances.ToDictionary(x=>x.Key,x=>Normalize(x.Value)));
  }
  catch(Exception ex) when(ex is JsonException or InvalidDataException or NullReferenceException or ArgumentException)
  {
   File.Move(path,path+".invalid-"+DateTime.UtcNow.ToString("yyyyMMddHHmmssfff"),true);
   return new(new(),new());
  }
 }
 internal static LauncherOptions Load(string data, string? instance = null)
 {
  lock (Gate)
  {
   var state = Read(data); Validate(state.Global); Active = state.Global;
   var chosen = instance is not null && state.Instances.TryGetValue(instance, out var custom) ? custom : state.Global;
   Validate(chosen); return chosen;
  }
 }
 internal static (string? Default,string Override) Isolation(string data,string id)
 {
  lock(Gate){var state=Read(data);return(state.Global.DefaultVersionIsolation,state.Instances.TryGetValue(id,out var custom)?custom.VersionIsolationOverride:"Inherit");}
 }
 internal static bool HasOverride(string data, string id) { lock (Gate) return Read(data).Instances.ContainsKey(id); }
 internal static void Save(string data, LauncherOptions options, string? instance = null)
 {
  Validate(options);
  lock (Gate)
  {
   var state = Read(data);
   if (instance is null) state = state with { Global = options }; else state.Instances[instance] = options;
   Write(data, state); Active = state.Global;
  }
 }
 internal static void ResetOverride(string data, string instance)
 { lock (Gate) { var state = Read(data); state.Instances.Remove(instance); Write(data, state); } }
 static void Write(string data, State state)
 {
  Directory.CreateDirectory(data); var path = Path.Combine(data, "launcher-settings.json");
  File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(state with{PaletteVersion=1}, new JsonSerializerOptions { WriteIndented = true })); File.Move(path + ".tmp", path, true);
 }
 internal static void Validate(LauncherOptions options)
 {
  if(options.DefaultVersionIsolation is not (null or "Off" or "Modded" or "NonRelease" or "ModdedOrNonRelease" or "All") || options.VersionIsolationOverride is not ("Inherit" or "Off" or "All"))throw new InvalidDataException("版本隔离选项无效。");
  if(options.ExtraJvmArguments.Length>16384 || options.ExtraGameArguments.Length>16384 || options.BeforeLaunchArguments.Length>16384 || options.BeforeLaunchTimeout is <1 or >600)throw new InvalidDataException("启动参数过长或任务等待时间超出 1–600 秒。");
  if(options.BeforeLaunchEnabled && (!Path.IsPathFullyQualified(options.BeforeLaunchExecutable) || !File.Exists(options.BeforeLaunchExecutable) || !options.BeforeLaunchExecutable.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("请选择启动前任务的本机 EXE 文件。");
  if (options.PlayerName.Length != 0 && (options.PlayerName.Length is < 3 or > 16 || !options.PlayerName.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')))
   throw new InvalidDataException("本地玩家名需为 3–16 位英文字母、数字或下划线。");
  if (options.MemoryMb is < 512 or > 65536 || options.Width is < 320 or > 16384 || options.Height is < 240 or > 16384
   || options.AfterLaunch is < 0 or > 2 || options.DownloadParallel is < 2 or > 32 || options.BackgroundOpacity is < .25 or > 1
   || !double.IsFinite(options.HomeButtonOpacity) || options.HomeButtonOpacity is < 0 or > 1
   || !double.IsFinite(options.ThemeOpacity) || options.ThemeOpacity is < 0 or > 1
   || !double.IsFinite(options.BackgroundOpacity) || options.DownloadMode is not ("Auto" or "Mirror" or "Official") || options.WindowTitle.Length > 120
   || options.Accent.Length!=7 || options.Accent[0]!='#' || !uint.TryParse(options.Accent.AsSpan(1),System.Globalization.NumberStyles.HexNumber,null,out _))
   throw new InvalidDataException("内存、窗口、背景或下载设置超出支持范围。");
  if (options.JavaPath.Length != 0 && (!Path.IsPathFullyQualified(options.JavaPath) || !File.Exists(options.JavaPath)
   || !string.Equals(Path.GetFileName(options.JavaPath), "java.exe", StringComparison.OrdinalIgnoreCase))) throw new InvalidDataException("请选择有效的 java.exe。");
  if (options.CurseForgeRelay.Length != 0 && (!Uri.TryCreate(options.CurseForgeRelay, UriKind.Absolute, out var relay)
   || relay.UserInfo.Length != 0 || relay.Scheme != "https" && !(relay.IsLoopback && relay.Scheme == "http"))) throw new InvalidDataException("CurseForge 服务地址无效。");
 }
 internal static int Memory(LauncherOptions options)
 {
  if (!options.AutomaticMemory) return options.MemoryMb;
  return AutomaticMemory.Current();
 }
}
