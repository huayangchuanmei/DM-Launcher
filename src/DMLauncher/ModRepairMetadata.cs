using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace DMLauncher;

internal sealed record ModRequirement(string Id,string Range,bool Conflict=false);
internal sealed record RepairMod(string Id,string Version,string Loader,string Path,bool Nested,IReadOnlyList<ModRequirement> Requires);
internal static class ModRepairMetadata
{
 const int MaxMetadata=1024*1024;
 internal static IReadOnlyList<RepairMod> Read(string path)
 {
  using var stream=File.OpenRead(path);using var zip=new ZipArchive(stream,ZipArchiveMode.Read);
  var result=new List<RepairMod>();long budget=32*1024*1024;ReadZip(zip,path,false,0,result,ref budget);return result;
 }
 static string Text(ZipArchiveEntry entry)
 {
  if(entry.Length>MaxMetadata)throw new InvalidDataException("Mod 元数据过大。");
  using var reader=new StreamReader(entry.Open());return reader.ReadToEnd();
 }
 static void ReadZip(ZipArchive zip,string path,bool nested,int depth,List<RepairMod> result,ref long budget)
 {
  if(depth>4 || result.Count>512 || zip.Entries.Count>50000)throw new InvalidDataException("Mod 内嵌文件层级或数量过多。");
  var children=new List<string>();
  if(zip.GetEntry("fabric.mod.json") is {} fabric)
  {
   using var doc=JsonDocument.Parse(Text(fabric));var root=doc.RootElement;
   var requirements=new List<ModRequirement>();
   foreach(var key in new[]{"depends","breaks"})
    if(root.TryGetProperty(key,out var deps))foreach(var item in deps.EnumerateObject())
    {
     var range=item.Value.ValueKind==JsonValueKind.String?item.Value.GetString()!:item.Value.ValueKind==JsonValueKind.Array?string.Join(" || ",item.Value.EnumerateArray().Select(x=>x.GetString())):"<unsupported>";
     requirements.Add(new(item.Name,range,key=="breaks"));
    }
   var id=root.GetProperty("id").GetString()!;var version=root.GetProperty("version").GetString()!;
   result.Add(new(id,version,"Fabric",path,nested,requirements));
   if(root.TryGetProperty("provides",out var provides))foreach(var p in provides.EnumerateArray())result.Add(new(p.GetString()!,version,"Fabric",path,true,[]));
   if(root.TryGetProperty("jars",out var jars))foreach(var jar in jars.EnumerateArray())children.Add(jar.GetProperty("file").GetString()!);
  }
  else if((zip.GetEntry("META-INF/neoforge.mods.toml")??zip.GetEntry("META-INF/mods.toml")) is {} toml)
  {
   var content=Text(toml);var loader=toml.FullName.Contains("neoforge")?"NeoForge":"Forge";
   var sections=Regex.Matches(content,@"(?m)^\s*\[\[([^\]\r\n]+)\]\]\s*(?:#[^\r\n]*)?\r?$");
   var mods=new List<(string Id,string Version)>();var deps=new Dictionary<string,List<ModRequirement>>();
   for(var i=0;i<sections.Count;i++)
   {
    var name=sections[i].Groups[1].Value;var start=sections[i].Index+sections[i].Length;
    var block=content[start..(i+1<sections.Count?sections[i+1].Index:content.Length)];
    string? Field(string key)=>Regex.Match(block,@"(?m)^\s*"+Regex.Escape(key)+@"\s*=\s*[""']([^""'\r\n]*)[""']").Groups[1] is {Success:true} g?g.Value:null;
    if(name=="mods" && Field("modId") is {} id)mods.Add((id,Field("version")??"<unknown>"));
    if(name.StartsWith("dependencies.") && Field("modId") is {} dependency && Field("side")!="SERVER")
    {
     var required=Regex.IsMatch(block,@"(?m)^\s*mandatory\s*=\s*true\b")||Field("type")=="required";
     var conflict=Field("type")=="incompatible";
     if(required||conflict){var owner=name[13..];if(!deps.TryGetValue(owner,out var list))deps[owner]=list=[];list.Add(new(dependency,Field("versionRange")??"*",conflict));}
    }
   }
   var manifest=zip.GetEntry("META-INF/MANIFEST.MF") is {} mf?Text(mf):"";
   var jarVersion=Regex.Match(manifest,@"(?m)^Implementation-Version:\s*([^\r\n]+)").Groups[1].Value;
   foreach(var mod in mods)result.Add(new(mod.Id,mod.Version=="${file.jarVersion}" && jarVersion.Length>0?jarVersion:mod.Version,loader,path,nested,deps.GetValueOrDefault(mod.Id)??[]));
  }
  if(zip.GetEntry("META-INF/jarjar/metadata.json") is {} jarjar)
  {
   using var doc=JsonDocument.Parse(Text(jarjar));if(doc.RootElement.TryGetProperty("jars",out var jars))
    foreach(var jar in jars.EnumerateArray())if(jar.TryGetProperty("path",out var child))children.Add(child.GetString()!);
  }
  foreach(var child in children.Distinct())
  {
   var entry=zip.GetEntry(child);if(entry is null)throw new InvalidDataException("缺少声明的内嵌 Mod："+child);
   budget-=entry.Length;if(budget<0)throw new InvalidDataException("内嵌 Mod 解压大小超过检测限制。");
   using var memory=new MemoryStream();using(var input=entry.Open())
   {var buffer=new byte[81920];int count;long copied=0;while((count=input.Read(buffer))>0){copied+=count;if(copied>entry.Length)throw new InvalidDataException("内嵌 Mod 长度无效。");memory.Write(buffer,0,count);}}
   memory.Position=0;using var inner=new ZipArchive(memory,ZipArchiveMode.Read);ReadZip(inner,path,true,depth+1,result,ref budget);
  }
 }
 internal static IReadOnlyList<string> Problems(IEnumerable<RepairMod> source,string minecraft,string loader,string? loaderVersion,int java)
 {
  var mods=source.ToArray();var problems=new List<string>();
  var versions=mods.GroupBy(x=>x.Id).ToDictionary(g=>g.Key,g=>g.Select(x=>x.Version).ToArray());
  versions["minecraft"]=[minecraft];versions["java"]=[java.ToString()];
  if(loaderVersion is not null)versions[loader.ToLowerInvariant() is "fabric"?"fabricloader":loader.ToLowerInvariant()]=[loaderVersion];
  foreach(var duplicate in mods.Where(x=>!x.Nested).GroupBy(x=>x.Id).Where(g=>g.Count()>1))problems.Add("重复 Mod："+duplicate.Key+"（"+string.Join("、",duplicate.Select(x=>System.IO.Path.GetFileName(x.Path)))+"）");
  foreach(var mod in mods)
  {
   // Connector intentionally loads Fabric mods in Forge; do not reject by loader alone.
   if(mod.Loader!=loader && !(loader=="Forge" && mods.Any(x=>x.Id=="connector")))
   {
    problems.Add($"{mod.Id} 是 {mod.Loader} 模组，当前加载器为 {loader}，不能直接加载。请在模组管理中禁用它，或更换为支持 {loader} 的版本；原文件已保留。");
    continue;
   }
   foreach(var dep in mod.Requires)
   {
    if(dep.Id=="fabricloader" && loader=="Forge" && mods.Any(x=>x.Id=="connector"))continue;
    if(!versions.TryGetValue(dep.Id,out var candidates)){if(!dep.Conflict)problems.Add($"{mod.Id} 缺少前置 {dep.Id}，要求 {dep.Range}。");continue;}
    var results=candidates.Select(v=>ModVersionRange.Matches(v,dep.Range)).ToArray();
    if(dep.Conflict && results.Contains(true))problems.Add($"{mod.Id} 与 {dep.Id} {dep.Range} 冲突。");
    else if(dep.Conflict && results.Contains(null))problems.Add($"无法核对 {mod.Id} 与 {dep.Id} 的冲突约束 {dep.Range}，未自动更改 Mod。");
    else if(!dep.Conflict && !results.Contains(true))problems.Add($"{mod.Id} 要求 {dep.Id} {dep.Range}，已安装 {string.Join('/',candidates)}"+(results.Contains(null)?"；无法可靠解析版本约束。":"；版本不匹配。"));
   }
  }
  return problems.Distinct().ToArray();
 }
}
