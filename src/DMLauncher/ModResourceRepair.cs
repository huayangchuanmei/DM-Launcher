using System.IO;
using System.IO.Compression;
using System.Text.Json;
namespace DMLauncher;

internal static class ModResourceRepair
{
 internal static int? ReadFormat(GameInstance instance)
 {
  foreach(var id in new[]{instance.VersionId,instance.Version}.Distinct())
  {
   var path=InstancePaths.Inside(instance.GameDirectory,"versions/"+id+"/"+id+".jar");if(!File.Exists(path))continue;
   using var zip=ZipFile.OpenRead(path);var entry=zip.GetEntry("version.json");if(entry is null||entry.Length>1024*1024)continue;
   using var stream=entry.Open();using var doc=JsonDocument.Parse(stream);var value=doc.RootElement;
   if(!value.TryGetProperty("id",out var version)||version.ValueKind!=JsonValueKind.String||version.GetString()!=instance.Version
    ||!value.TryGetProperty("pack_version",out var packs))continue;
   // Older Mojang manifests expose a scalar format; current ones use
   // { resource, data, ... }. Do not call GetProperty on the scalar form.
   if(packs.ValueKind==JsonValueKind.Number&&packs.TryGetInt32(out var legacy)&&legacy>0)return legacy;
   if(packs.ValueKind==JsonValueKind.Object&&packs.TryGetProperty("resource",out var resource)&&resource.TryGetInt32(out var number)&&number>0)return number;
  }
  return null;
 }
 internal static string? Prepare(string source,int? format,string staging,List<string> issues)
 {
  bool normalize;using(var raw=File.OpenRead(source)){var header=new byte[10];normalize=raw.Read(header)==10 && header[0]==80&&header[1]==75&&(header[6]&8)!=0&&header[8]==0&&header[9]==0;}
  var hasPack=false;
  using(var zip=ZipFile.OpenRead(source))
  {
   if(zip.GetEntry("META-INF/mods.toml") is null&&zip.GetEntry("META-INF/neoforge.mods.toml") is null)return null;
   if(zip.GetEntry("pack.mcmeta") is {} existing)
   {
    hasPack=true;
    try{if(existing.Length>1024*1024)throw new InvalidDataException();using var stream=existing.Open();using var doc=JsonDocument.Parse(stream);if(!doc.RootElement.TryGetProperty("pack",out var pack)||!pack.TryGetProperty("pack_format",out _))issues.Add(Path.GetFileName(source)+"：资源说明不完整，需要模组作者修正。");}
    catch(Exception ex)when(ex is JsonException or InvalidDataException){issues.Add(Path.GetFileName(source)+"：资源说明格式损坏，已保留原内容，请更新此 Mod。");}
    if(!normalize)return null;
   }
   if(format is null){issues.Add(Path.GetFileName(source)+"：缺少资源说明，无法从客户端确认资源格式版本，未自动修改。");return null;}
   if(zip.Entries.Any(e=>e.FullName.StartsWith("META-INF/",StringComparison.OrdinalIgnoreCase)&&new[]{".SF",".RSA",".DSA",".EC"}.Contains(Path.GetExtension(e.FullName).ToUpperInvariant())))
   {issues.Add(Path.GetFileName(source)+"：缺少资源说明，但文件带签名，不能直接修改，请更新此 Mod。");return null;}
  }
  Directory.CreateDirectory(staging);var output=Path.Combine(staging,Guid.NewGuid().ToString("N")+".jar");
  using(var input=ZipFile.OpenRead(source))using(var file=new FileStream(output,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))using(var zip=new ZipArchive(file,ZipArchiveMode.Create))
  {
   long expanded=0;
   foreach(var entry in input.Entries){expanded+=entry.Length;if(expanded>1024L*1024*1024)throw new IOException("Mod 解压大小超过修复限制。");using var from=entry.Open();using var to=zip.CreateEntry(entry.FullName,CompressionLevel.Optimal).Open();from.CopyTo(to);}
   if(!hasPack)using(var writer=new StreamWriter(zip.CreateEntry("pack.mcmeta",CompressionLevel.Optimal).Open()))writer.Write(JsonSerializer.Serialize(new{pack=new{pack_format=format.Value,description="Mod resources"}}));
  }
  using(var check=ZipFile.OpenRead(output))using(var stream=check.GetEntry("pack.mcmeta")!.Open())using(var doc=JsonDocument.Parse(stream))
   if(doc.RootElement.GetProperty("pack").GetProperty("pack_format").GetInt32()!=format)throw new IOException("资源说明修复副本校验失败。");
  return output;
 }
 internal static ModRepairResult Run(GameInstance instance,CancellationToken token)
 {
  var root=InstancePaths.Game(instance);var issues=new List<string>();var changes=new List<ModRepairChange>();var format=ReadFormat(instance);
  var staging=InstancePaths.Inside(root,".dm-resource-repair");Directory.CreateDirectory(staging);
  var copies=new List<string>();
  try
  {
   foreach(var mod in RoomEffectiveMods.Read(root))
   {token.ThrowIfCancellationRequested();var copy=Prepare(mod.FullPath,format,staging,issues);if(copy is not null){copies.Add(copy);changes.Add(new(mod.FullPath,copy,mod.FileName));}}
   if(changes.Count==0)return new(0,null,issues);
   var backup=ModRepairTransaction.Apply(root,changes,token);
   return new(changes.Count,backup,issues,changes.Select(c=>"已补齐资源说明："+c.Name).ToArray());
  }
  finally{foreach(var copy in copies)File.Delete(copy);}
 }
}
