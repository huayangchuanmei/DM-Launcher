using System.IO;
using System.Text;

namespace DMLauncher;

internal sealed record RoomJavaInstallation(string Executable, RoomJavaVersion? DeclaredVersion);

internal static class RoomJavaDiscovery
{
 static readonly string[] Vendors = ["Java", "Zulu", "Eclipse Adoptium", "Microsoft", "BellSoft", "Amazon Corretto", "Semeru"];

 internal static IReadOnlyList<RoomJavaInstallation> FindInstalled(int? required, CancellationToken token, string? managedFolder = null)
 {
  var roots = new[]
  {
   Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
   Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)
  };
  var vendors = roots.Where(root => root.Length != 0).Distinct(StringComparer.OrdinalIgnoreCase)
   .SelectMany(root => Vendors.Select(vendor => Path.Combine(root, vendor)));
  if (managedFolder is not null) vendors = vendors.Append(managedFolder);
  var installations=Find(Environment.GetEnvironmentVariable("JAVA_HOME"), vendors, required, token).ToList();
  var candidates=(Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator)
   .Where(folder=>Path.IsPathFullyQualified(folder)).Select(folder=>Path.Combine(folder,"java.exe"));
  var runtime=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),".minecraft","runtime");
  if(Directory.Exists(runtime))
  {
   try{candidates=candidates.Concat(Directory.EnumerateFiles(runtime,"java.exe",new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint}).Take(128)).ToArray();}
   catch(IOException){}
   catch(UnauthorizedAccessException){}
  }
  foreach(var executable in candidates)
  {
   token.ThrowIfCancellationRequested();
   if(File.Exists(executable) && !installations.Any(item=>string.Equals(item.Executable,executable,StringComparison.OrdinalIgnoreCase)))
    installations.Add(new(executable,null));
  }
  return installations;
 }

 internal static IReadOnlyList<RoomJavaInstallation> Find(string? javaHome, IEnumerable<string> vendorFolders,
  int? required, CancellationToken token)
 {
  var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var installations = new List<RoomJavaInstallation>();
  void AddHome(string? home)
  {
   token.ThrowIfCancellationRequested();
   home = home?.Trim().Trim('"');
   if (string.IsNullOrEmpty(home) || !Path.IsPathFullyQualified(home) || home.StartsWith(@"\\", StringComparison.Ordinal)) return;
   try
   {
    var path = Path.GetFullPath(Path.Combine(home, "bin", "java.exe"));
    if (File.Exists(path) && seen.Add(path))
     installations.Add(new(path, ReadRelease(Path.Combine(home, "release"))));
   }
   catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) { }
  }

  AddHome(javaHome);
  foreach (var folder in vendorFolders.Distinct(StringComparer.OrdinalIgnoreCase))
  {
   AddHome(folder);
   try
   {
    if (!Directory.Exists(folder)) continue;
    var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
    foreach (var home in Directory.EnumerateDirectories(folder, "*", options).Take(128))
    {
     var name=Path.GetFileName(home);
     if(name.StartsWith(".replaced-",StringComparison.OrdinalIgnoreCase)||name.StartsWith(".pending-",StringComparison.OrdinalIgnoreCase))continue;
     AddHome(home);
    }
   }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
  }
  return installations.OrderByDescending(item => required.HasValue && item.DeclaredVersion?.Major == required)
   .ThenByDescending(item => item.DeclaredVersion?.Major ?? 0)
   .ThenBy(item => item.Executable, StringComparer.OrdinalIgnoreCase).ToArray();
 }

 static RoomJavaVersion? ReadRelease(string path)
 {
  if (!File.Exists(path)) return null;
  try
  {
   using var file = File.OpenRead(path);
   var bytes = new byte[8193];
   var count = file.ReadAtLeast(bytes, bytes.Length, false);
   if (count == bytes.Length) return null;
   using var reader = new StringReader(Encoding.UTF8.GetString(bytes, 0, count).TrimStart('\uFEFF'));
   const string prefix = "JAVA_VERSION=\"";
   while (reader.ReadLine() is { } line)
    if (line.StartsWith(prefix, StringComparison.Ordinal) && line.EndsWith('"'))
     return RoomJavaProbe.ParseVersion(line[prefix.Length..^1]);
  }
  catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
  return null;
 }
}
