using System.IO;
using System.Text.Json;
namespace DMLauncher;
internal sealed record GameScanProgress(int VisitedFolders,int Found,int Added,int InvalidProfiles,int SkippedFolders,string Current,bool Limited=false);
internal static class LocalGameScanner
{
 static readonly HashSet<string> Skip=new(StringComparer.OrdinalIgnoreCase){"Windows","$RECYCLE.BIN","System Volume Information","Recovery","Config.Msi","node_modules",".git",".svn",".nuget",".cache","Temp","assets","libraries","runtime","runtimes","mods","resourcepacks","shaderpacks","saves","logs","crash-reports","world-backups","pack-file-cache"};
 internal static IReadOnlyList<string> LocalRoots(IEnumerable<GameInstance> known)
 {
  var roots=known.Select(x=>x.GameDirectory).Concat(new[]{Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),".minecraft"),Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")}).Where(Directory.Exists).ToList();
  foreach(var drive in DriveInfo.GetDrives())try{if(drive.DriveType==DriveType.Fixed&&drive.IsReady)roots.Add(drive.RootDirectory.FullName);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){}
  return roots.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 }
 internal static Task<GameScanProgress> ScanAsync(IEnumerable<string> roots,InstanceLibrary library,IProgress<GameScanProgress>? progress,CancellationToken token,int maximumDirectories=250000)
 =>Task.Run(()=>Scan(roots,library,progress,token,maximumDirectories),token);
 static GameScanProgress Scan(IEnumerable<string> roots,InstanceLibrary library,IProgress<GameScanProgress>? progress,CancellationToken token,int limit)
 {
  var queue=new Queue<string>();var visited=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var profiles=new HashSet<string>(StringComparer.OrdinalIgnoreCase);int folders=0,found=0,added=0,invalid=0,skipped=0;var current="";var last=DateTime.MinValue;
  foreach(var root in roots)try{queue.Enqueue(Path.GetFullPath(root));}catch(ArgumentException){skipped++;}
  void Report(bool force=false){if(force||(DateTime.UtcNow-last).TotalMilliseconds>=200){progress?.Report(new(folders,found,added,invalid,skipped,current));last=DateTime.UtcNow;}}
  void ReadProfiles(string gameRoot,IEnumerable<string> directories)
  {
   var batch=new List<GameInstance>();
   foreach(var directory in directories)
   {
    token.ThrowIfCancellationRequested();
    try
    {
     if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0){skipped++;continue;}
     var id=Path.GetFileName(directory);var file=InstancePaths.Inside(gameRoot,"versions/"+id+"/"+id+".json");if(!File.Exists(file)||!profiles.Add(file))continue;
     if(new FileInfo(file).Length>4194304)throw new InvalidDataException("版本描述过大。");
     using var json=JsonDocument.Parse(File.ReadAllText(file));var value=json.RootElement;if(value.GetProperty("id").GetString()!=id)throw new InvalidDataException("版本标识不匹配。");
     var version=InstanceLibrary.MetadataVersion(value,id);var loader=InstanceLibrary.MetadataLoader(value);
     batch.Add(new(Guid.NewGuid().ToString("N"),id,gameRoot,id,version!,loader));found++;
    }catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException or ArgumentException){invalid++;}
   }
   if(batch.Count>0){added+=library.ImportDetected(batch);Report(true);}
  }
  while(queue.Count>0&&folders<limit)
  {
   token.ThrowIfCancellationRequested();current=queue.Dequeue();if(!visited.Add(Path.TrimEndingDirectorySeparator(current)))continue;
   try
   {
    if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0){skipped++;continue;}folders++;
    var info=new DirectoryInfo(current);
    if(info.Name.Equals("versions",StringComparison.OrdinalIgnoreCase)&&info.Parent is not null){ReadProfiles(info.Parent.FullName,Directory.EnumerateDirectories(current));Report();continue;}
    if(info.Parent?.Name.Equals("versions",StringComparison.OrdinalIgnoreCase)==true&&info.Parent.Parent is not null){ReadProfiles(info.Parent.Parent.FullName,new[]{current});Report();continue;}
    var versions=Path.Combine(current,"versions");if(Directory.Exists(versions)&&(File.GetAttributes(versions)&FileAttributes.ReparsePoint)==0)ReadProfiles(current,Directory.EnumerateDirectories(versions));
    foreach(var child in Directory.EnumerateDirectories(current)){token.ThrowIfCancellationRequested();var name=Path.GetFileName(child);if(name.Equals("versions",StringComparison.OrdinalIgnoreCase)||Skip.Contains(name)||name.StartsWith(".dm-",StringComparison.OrdinalIgnoreCase)){skipped++;continue;}queue.Enqueue(child);}
   }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){skipped++;}
   Report();
  }
  var result=new GameScanProgress(folders,found,added,invalid,skipped,current,queue.Count>0);progress?.Report(result);return result;
 }
}
