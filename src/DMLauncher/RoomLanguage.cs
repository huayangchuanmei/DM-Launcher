using System.IO;
using System.Text;

namespace DMLauncher;

internal static class RoomLanguage
{
 internal static void SetChinese(string gameDirectory)
 {
  Directory.CreateDirectory(gameDirectory);
  var path=Path.Combine(gameDirectory,"options.txt");
  var lines=File.Exists(path)?File.ReadAllLines(path).ToList():new List<string>();
  lines.RemoveAll(line=>line.StartsWith("lang:",StringComparison.Ordinal));
  lines.Add("lang:zh_cn");
  var temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try
  {
   File.WriteAllLines(temporary,lines,new UTF8Encoding(false));
   File.Move(temporary,path,true);
  }
  finally{File.Delete(temporary);}
 }
}
