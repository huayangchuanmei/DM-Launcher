using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
namespace DMLauncher;

internal sealed record ModRepairChange(string? Original,string Download,string Name);
internal static class ModRepairTransaction
{
 internal sealed record Entry(string? Original,string Target,string? Backup,string? OldHash,string NewHash);
 internal sealed record Journal(string State,List<Entry> Entries,List<string>? Recovery=null);
 internal static string Hash(string path){using var file=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(file));}
 static string Relative(string root,string path)
 {
  var relative=Path.GetRelativePath(Path.GetFullPath(root),Path.GetFullPath(path)).Replace('\\','/');
  _=InstancePaths.Inside(root,relative);return relative;
 }
 static void ModPath(string relative)
 {
  const string active="automodpack/client/active/mods/";
  var name=relative.StartsWith("mods/",StringComparison.OrdinalIgnoreCase)?relative[5..]:relative.StartsWith(active,StringComparison.OrdinalIgnoreCase)?relative[active.Length..]:"";
  if(name.Length==0 || name.Contains('/') || !name.EndsWith(".jar",StringComparison.OrdinalIgnoreCase))throw new IOException("备份记录只能修改当前实例的 Mod 文件。");
 }
 internal static string? Latest(string root,bool pendingOnly=false)
 {
  var directory=InstancePaths.Inside(root,".dm-repair-backups");if(!Directory.Exists(directory))return null;
  foreach(var folder in Directory.EnumerateDirectories(directory).OrderByDescending(Path.GetFileName).Take(500))
  {
   var file=InstancePaths.Inside(root,Relative(root,Path.Combine(folder,"journal.json")));if(!File.Exists(file)||new FileInfo(file).Length>1024*1024)continue;
   var journal=JsonSerializer.Deserialize<Journal>(File.ReadAllText(file));
   if(journal?.State is "prepared" or "applying" or "rollback-incomplete" or "restoring" or "restore-incomplete" || !pendingOnly&&journal?.State=="complete")return file;
  }
  return null;
 }
 static void Save(string file,Journal journal)
 {File.WriteAllText(file+".tmp",JsonSerializer.Serialize(journal,new JsonSerializerOptions{WriteIndented=true}));File.Move(file+".tmp",file,true);}
 internal static string Apply(string root,IReadOnlyList<ModRepairChange> changes,CancellationToken token,Action? afterWrite=null)
 {
  if(changes.Count==0)throw new InvalidOperationException("没有需要替换的 Mod。");
  root=Path.GetFullPath(root);var id=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N");
  var directory=InstancePaths.Inside(root,".dm-repair-backups/"+id);Directory.CreateDirectory(directory);
  var manifest=Path.Combine(directory,"journal.json");var entries=new List<Entry>();var targets=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var change in changes)
  {
   token.ThrowIfCancellationRequested();
   var original=change.Original is null?null:Relative(root,change.Original);
   if(original is not null)ModPath(original);
   if(original is not null && !File.Exists(change.Original))throw new IOException("Mod 在修复期间已更改，请重新检测。");
   var folder=original is null?"mods":Path.GetDirectoryName(original)!.Replace('\\','/');
   var target=Relative(root,InstancePaths.Inside(root,folder+"/"+change.Name));
   ModPath(target);
   if(!change.Name.EndsWith(".jar",StringComparison.OrdinalIgnoreCase) || !targets.Add(target))throw new IOException("修复文件名重复或无效。");
   if(File.Exists(InstancePaths.Inside(root,target)) && !string.Equals(original,target,StringComparison.OrdinalIgnoreCase))throw new IOException("目标已有同名文件，已保留："+change.Name);
   var backup=original is null?null:".dm-repair-backups/"+id+"/"+entries.Count+".jar";
   entries.Add(new(original,target,backup,original is null?null:Hash(change.Original!),Hash(change.Download)));
  }
  Save(manifest,new("prepared",entries));var applied=new List<Entry>();
  try
  {
   for(var i=0;i<entries.Count;i++)
   {
    token.ThrowIfCancellationRequested();var entry=entries[i];var target=InstancePaths.Inside(root,entry.Target);
    if(entry.Original is not null)
    {
     var original=InstancePaths.Inside(root,entry.Original);if(Hash(original)!=entry.OldHash)throw new IOException("原 Mod 已更改，停止替换。");
     // Opening exclusively also prevents modification while the game holds a jar open.
     using(var input=new FileStream(original,FileMode.Open,FileAccess.Read,FileShare.None))
     using(var output=new FileStream(InstancePaths.Inside(root,entry.Backup!),FileMode.CreateNew,FileAccess.Write,FileShare.None))input.CopyTo(output);
    }
    var staging=target+".dm-repair-pending";Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    if(File.Exists(staging))throw new IOException("有尚未完成的修复文件，请先检查："+staging);
    try
    {
     File.Copy(changes[i].Download,staging);
     if(Hash(staging)!=entry.NewHash)throw new IOException("修复副本校验失败。");
     token.ThrowIfCancellationRequested();
     applied.Add(entry); // From here on every failure restores this entry.
     if(entry.Original is not null)File.Delete(InstancePaths.Inside(root,entry.Original));
     File.Move(staging,target);
    }
    finally{if(File.Exists(staging))File.Delete(staging);}
    Save(manifest,new("applying",entries));afterWrite?.Invoke();token.ThrowIfCancellationRequested();
   }
   Save(manifest,new("complete",entries));return manifest;
  }
  catch(Exception failure)
  {
   var errors=new List<string>();
   foreach(var entry in applied.AsEnumerable().Reverse())try{Undo(root,entry);}catch(Exception ex){errors.Add(entry.Target+"："+ex.Message);}
   Save(manifest,new(errors.Count==0?"rolled-back":"rollback-incomplete",entries,errors));
   if(errors.Count>0)throw new IOException("修复中断，部分文件无法自动回退。未覆盖其他程序的更改；原文件备份与恢复记录："+manifest+"。"+string.Join("；",errors),failure);
   throw;
  }
 }
 internal static void Restore(string root,string manifest,Action? afterUndo=null)
 {
  var path=InstancePaths.Inside(root,Relative(root,manifest));
  if(!Relative(root,path).StartsWith(".dm-repair-backups/",StringComparison.Ordinal) || new FileInfo(path).Length>1024*1024)throw new IOException("备份记录无法验证。");
  var journal=JsonSerializer.Deserialize<Journal>(File.ReadAllText(path))??throw new IOException("备份记录损坏。");
  if(journal.State is not ("complete" or "prepared" or "applying" or "rollback-incomplete" or "restoring" or "restore-incomplete"))throw new IOException("此修复记录已经恢复。");
  var backupDirectory=Relative(root,Path.GetDirectoryName(path)!)+"/";
  // Check all entries before changing any; don't overwrite subsequent user edits.
  foreach(var e in journal.Entries)
  {
   ModPath(e.Target);if(e.Original is not null)ModPath(e.Original);
   var target=InstancePaths.Inside(root,e.Target);
   var original=e.Original is null?null:InstancePaths.Inside(root,e.Original);
   if(journal.State!="complete" && (original is not null && File.Exists(original)&&Hash(original)==e.OldHash&&(!File.Exists(target)||string.Equals(original,target,StringComparison.OrdinalIgnoreCase)) || original is null&&!File.Exists(target)))continue;
   if(File.Exists(target)&&Hash(target)!=e.NewHash || journal.State=="complete"&&!File.Exists(target))throw new IOException("修复后的文件已被更改，不能直接恢复："+Path.GetFileName(target));
   if(e.Original is not null)
   {
    if(e.Backup is null || !e.Backup.StartsWith(backupDirectory,StringComparison.Ordinal) || Hash(InstancePaths.Inside(root,e.Backup))!=e.OldHash)throw new IOException("原文件备份校验失败。");
    if(!string.Equals(e.Original,e.Target,StringComparison.OrdinalIgnoreCase)&&File.Exists(InstancePaths.Inside(root,e.Original)))throw new IOException("原文件名已被重新使用，不能覆盖。");
   }
  }
  Save(path,journal with{State="restoring"});
  var failures=new List<string>();
  foreach(var e in journal.Entries.AsEnumerable().Reverse())
  {try{Undo(root,e);}catch(Exception ex){failures.Add(e.Target+"："+ex.Message);}afterUndo?.Invoke();}
  if(failures.Count>0){Save(path,journal with{State="restore-incomplete",Recovery=failures});throw new IOException("部分文件未恢复，其他文件已尝试恢复；备份记录保留，可再次恢复："+path+"。"+string.Join("；",failures));}
  foreach(var e in journal.Entries)
  {var staging=InstancePaths.Inside(root,e.Target+".dm-repair-pending");if(File.Exists(staging))File.Delete(staging);}
  Save(path,journal with{State="restored"});
 }
 static void Undo(string root,Entry e)
 {
  var target=InstancePaths.Inside(root,e.Target);
  if(string.Equals(e.Original,e.Target,StringComparison.OrdinalIgnoreCase) && File.Exists(target) && Hash(target)==e.OldHash)return;
  if(e.Original is not null && !File.Exists(target) && File.Exists(InstancePaths.Inside(root,e.Original)) && Hash(InstancePaths.Inside(root,e.Original))==e.OldHash)return;
  if(File.Exists(target))
  {if(Hash(target)!=e.NewHash)throw new IOException("文件在修复期间被其他程序修改，备份已保留。");File.Delete(target);}
  if(e.Original is not null)
  {
   var original=InstancePaths.Inside(root,e.Original);var backup=InstancePaths.Inside(root,e.Backup!);
   if(Hash(backup)!=e.OldHash)throw new IOException("备份校验失败："+backup);
   if(!File.Exists(original))File.Copy(backup,original);
   else if(Hash(original)!=e.OldHash)throw new IOException("原文件已更改，备份已保留。");
  }
 }
}
