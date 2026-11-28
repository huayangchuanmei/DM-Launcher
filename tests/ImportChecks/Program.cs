using System.IO.Compression;
using DMLauncher;
var root=Path.Combine(Path.GetTempPath(),"dm-import-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
 string Zip(string name,params (string,string)[] entries){var path=Path.Combine(root,name);using var archive=ZipFile.Open(path,ZipArchiveMode.Create);foreach(var (key,text) in entries){using var writer=new StreamWriter(archive.CreateEntry(key).Open());writer.Write(text);}return path;}
 void Check(bool condition,string message){if(!condition)throw new Exception(message);}
 var missing=Zip("missing.zip",("readme.txt","fixture"));Check(!PackInspection.Read(missing).ManifestFound,"missing manifest");
 var bad=Path.Combine(root,"bad.zip");File.WriteAllText(bad,"not ZIP");Check(!PackInspection.Read(bad).ManifestFound,"bad ZIP");
 Check(!PackInspection.Read(Zip("bad-json.zip",("manifest.json","{"))).ManifestFound,"bad JSON");
 Check(!PackInspection.Read(Zip("large.zip",("manifest.json",new string(' ',1048577)))).ManifestFound,"large manifest");
 Check(!PackInspection.Read(Zip("duplicate.zip",("manifest.json","{}"),("manifest.json","{}"))).ManifestFound,"duplicate manifest");
 var found=Zip("found.mrpack",("modrinth.index.json","{\"name\":\"fixture only\"}"));var before=File.ReadAllBytes(found);Check(PackInspection.Read(found).ManifestFound,"readable root manifest");Check(before.SequenceEqual(File.ReadAllBytes(found)),"archive changed");Check(!File.Exists(Path.Combine(root,"modrinth.index.json")),"archive extracted");
 Check(!PackInspection.Read(Zip("nested.zip",("folder/manifest.json","{}"))).ManifestFound,"nested manifest accepted");
 Check(!PackInspection.Read(Zip("array.zip",("manifest.json","[]"))).ManifestFound,"non-object JSON accepted");
 Check(!PackInspection.Read(Path.Combine(root,"absent.zip")).ManifestFound,"missing file accepted");
 var nonempty=Path.Combine(root,"existing");Directory.CreateDirectory(nonempty);File.WriteAllText(Path.Combine(nonempty,"keep.txt"),"keep");Check(ImportTargetInspection.Read(found,nonempty).Kind=="非空目录","target conflict");
 Check(ImportTargetInspection.Read(nonempty,Path.Combine(nonempty,"child")).Kind=="路径重叠","nested target accepted");
 Check(ImportTargetInspection.Read(Path.GetPathRoot(root)!,nonempty).Kind=="路径重叠","drive root containment");
 var suggested=ImportTargetInspection.Read(found,nonempty).Suggestion;Check(suggested!=null&&!Directory.Exists(suggested),"suggestion created");
 var empty=Path.Combine(root,"empty");Directory.CreateDirectory(empty);Check(ImportTargetInspection.Read(found,empty).Kind=="空目录","empty target");var absent=Path.Combine(root,"absent");Check(ImportTargetInspection.Read(found,absent).Kind=="尚不存在"&&!Directory.Exists(absent),"missing target created");Check(File.ReadAllText(Path.Combine(nonempty,"keep.txt"))=="keep","target changed");
 Console.WriteLine("PASS: archive limits/invalid/duplicate/manifest/no extraction; target conflict/empty/missing/no writes");
}finally{var resolved=Path.GetFullPath(root);if(!resolved.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(resolved).StartsWith("dm-import-check-"))throw new Exception("Unexpected cleanup path");Directory.Delete(resolved,true);}
