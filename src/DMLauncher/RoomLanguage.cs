using System.IO;
using System.Text;

namespace DMLauncher;

internal static class RoomLanguage
{
 internal static void SetChinese(string gameDirectory,string version)
 {
  Directory.CreateDirectory(gameDirectory);
  var path=Path.Combine(gameDirectory,"options.txt");
  var lines=File.Exists(path)?File.ReadAllLines(path).ToList():new List<string>();
  if(lines.Any(line=>line.StartsWith("lang:",StringComparison.Ordinal)&&line.Length>5))return;
  lines.RemoveAll(line=>line=="lang:");
  var legacy=System.Text.RegularExpressions.Regex.IsMatch(version,@"^1\.(?:[0-9]|10)(?:\.|$)");
  lines.Add(legacy?"lang:zh_CN":"lang:zh_cn");
  var temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try
  {
   File.WriteAllLines(temporary,lines,new UTF8Encoding(false));
   File.Move(temporary,path,true);
  }
  finally{File.Delete(temporary);}
 }
}
