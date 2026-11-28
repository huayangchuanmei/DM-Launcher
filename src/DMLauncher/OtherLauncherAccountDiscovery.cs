using System.IO;
using System.Text.Json;
using System.Xml.Linq;

namespace DMLauncher;

internal sealed record OtherLauncherAccount(string Launcher, string Path, string? Name, string? Email, bool HasToken);

internal static class OtherLauncherAccountDiscovery
{
 internal static IReadOnlyList<OtherLauncherAccount> Scan()
 {
  var app=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
  var candidates=new (string launcher,string path)[]
  {
   ("Minecraft 官方启动器",Path.Combine(app,".minecraft","launcher_accounts.json")),
   ("HMCL",Path.Combine(app,".hmcl","accounts.json")),
   ("HMCL",Path.Combine(app,"hmcl","accounts.json")),
   ("PCL2",Path.Combine(app,"PCL","Setup","Account.xml")),
   ("PCL2",Path.Combine(app,"PCL","Setup","Accounts.xml")),
   ("PCL2",Path.Combine(app,"PCL","Account.xml"))
  };
  var found=new List<OtherLauncherAccount>();
  foreach(var (launcher,path) in candidates)
  {
   if(!File.Exists(path))continue;
   try
   {
    if(path.EndsWith(".json",StringComparison.OrdinalIgnoreCase))
    {
     using var doc=JsonDocument.Parse(File.ReadAllText(path));
     var names=new List<string>();var emails=new List<string>();var token=false;
     Walk(doc.RootElement,names,emails,ref token);
     var name=names.FirstOrDefault(x=>x.Length is >=2 and <=64);
     var email=emails.FirstOrDefault(x=>x.Contains('@'));
     found.Add(new(launcher,path,name,email,token));
    }
    else
    {
     var xml=XDocument.Load(path,LoadOptions.None);var text=xml.ToString();
     var email=xml.Descendants().Where(x=>!x.Elements().Any()).Select(x=>x.Value.Trim()).FirstOrDefault(x=>x.Contains('@'));
     var token=text.Contains("token",StringComparison.OrdinalIgnoreCase)||text.Contains("access",StringComparison.OrdinalIgnoreCase);
     found.Add(new(launcher,path,email is null?"检测到本地账号":email,email,token));
    }
   }
   catch { /* 第三方文件可能正在写入，只报告未能读取，不影响启动器。 */ }
  }
  return found;
 }
 static void Walk(JsonElement node,List<string> names,List<string> emails,ref bool token)
 {
  if(node.ValueKind==JsonValueKind.Object)
   foreach(var p in node.EnumerateObject())
   {
    var key=p.Name;
    if(key.Contains("token",StringComparison.OrdinalIgnoreCase)||key.Contains("refresh",StringComparison.OrdinalIgnoreCase))token=true;
    if(p.Value.ValueKind==JsonValueKind.String)
    {
     var value=p.Value.GetString()?.Trim();if(string.IsNullOrEmpty(value))continue;
     if(value.Contains('@'))emails.Add(value);
     else if(key.Contains("name",StringComparison.OrdinalIgnoreCase)||key.Contains("user",StringComparison.OrdinalIgnoreCase)||key.Contains("profile",StringComparison.OrdinalIgnoreCase))names.Add(value);
    }
    Walk(p.Value,names,emails,ref token);
   }
  else if(node.ValueKind==JsonValueKind.Array)foreach(var item in node.EnumerateArray())Walk(item,names,emails,ref token);
 }
}
