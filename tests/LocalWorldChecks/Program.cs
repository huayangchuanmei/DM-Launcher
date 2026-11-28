using DMLauncher;
var root=Path.Combine(Path.GetTempPath(),"dm-world-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
 if(LocalWorldCatalog.Read(root).Count!=0||Directory.Exists(Path.Combine(root,"saves")))throw new Exception("Empty scan wrote files");
 var saves=Path.Combine(root,"saves");var first=Path.Combine(saves,"Snow World");var second=Path.Combine(saves,"Build World");Directory.CreateDirectory(first);Directory.CreateDirectory(second);File.WriteAllText(Path.Combine(first,"level.dat"),"fixture");File.WriteAllText(Path.Combine(second,"level.dat"),"fixture");
 var nested=Path.Combine(saves,"wrapper","nested");Directory.CreateDirectory(nested);File.WriteAllText(Path.Combine(nested,"level.dat"),"fixture");
 var list=LocalWorldCatalog.Read(root);
 if(list.Count!=2||!list.Any(x=>x.Name=="Snow World"&&x.Directory==first))throw new Exception("World folder discovery mismatch");
 if(!File.Exists(Path.Combine(first,"level.dat"))||Directory.Exists(Path.Combine(root,"backups")))throw new Exception("Scan modified world files");
 try{LocalWorldCatalog.Read(Path.Combine(root,"missing"));throw new Exception("Missing game path accepted");}catch(DirectoryNotFoundException){}
 Console.WriteLine("PASS: absent saves, level.dat markers, non-recursion, names, no writes, missing game path");
}finally{var path=Path.GetFullPath(root);if(!path.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(path).StartsWith("dm-world-check-"))throw new Exception("Unexpected cleanup path");Directory.Delete(path,true);}
