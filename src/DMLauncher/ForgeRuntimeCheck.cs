using System.IO;
using System.IO.Compression;
using System.Text.Json;
namespace DMLauncher;

internal static class ForgeRuntimeCheck
{
 internal static int Validate(string gameRoot, string versionId, string libraryRoot)
 {
  var file=Path.Combine(gameRoot,"versions",versionId,versionId+".json");
  using var json=JsonDocument.Parse(File.ReadAllText(file));
  if(!json.RootElement.TryGetProperty("arguments",out var args) || !args.TryGetProperty("game",out var game))return 0;
  var values=game.EnumerateArray().Where(x=>x.ValueKind==JsonValueKind.String).Select(x=>x.GetString()!).ToArray();
  string? Value(string key){var i=Array.IndexOf(values,key);return i>=0 && i+1<values.Length?values[i+1]:null;}
  var mc=Value("--fml.mcVersion");var forge=Value("--fml.forgeVersion");var mcp=Value("--fml.mcpVersion");
  if(mc is null || forge is null || mcp is null)return 0;
  var relative=new[]{ $"net/minecraft/client/{mc}-{mcp}/client-{mc}-{mcp}-srg.jar", $"net/minecraft/client/{mc}-{mcp}/client-{mc}-{mcp}-extra.jar", $"net/minecraftforge/forge/{mc}-{forge}/forge-{mc}-{forge}-client.jar" };
  foreach(var item in relative)
  {
   var path=InstancePaths.Inside(libraryRoot,item);
   if(!File.Exists(path))throw new IOException("缺少 Forge 安装时生成的运行文件："+Path.GetFileName(path)+"。普通下载检查无法生成此文件，请重新安装当前 Forge 版本。");
   try{using var zip=ZipFile.OpenRead(path);if(zip.Entries.Count==0)throw new InvalidDataException();}
   catch(InvalidDataException){throw new IOException("Forge 运行文件损坏："+Path.GetFileName(path)+"，请重新安装当前 Forge 版本。");}
  }
  return relative.Length;
 }
}
