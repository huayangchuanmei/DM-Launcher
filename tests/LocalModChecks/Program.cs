using DMLauncher;
var root=Path.Combine(Path.GetTempPath(),"dm-mod-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
 if(LocalModCatalog.Read(root).Count!=0||Directory.Exists(Path.Combine(root,"mods")))throw new Exception("Empty scan changed files");
 var mods=Path.Combine(root,"mods");Directory.CreateDirectory(mods);
 File.WriteAllText(Path.Combine(mods,"map.JAR"),"abc");File.WriteAllText(Path.Combine(mods,"legacy.jar.disabled"),"12345");File.WriteAllText(Path.Combine(mods,"notes.txt"),"ignore");Directory.CreateDirectory(Path.Combine(mods,"nested"));File.WriteAllText(Path.Combine(mods,"nested","other.jar"),"ignore");
 var entries=LocalModCatalog.Read(root);
 if(entries.Count!=2||entries.Count(x=>x.Enabled)!=1||entries.Single(x=>x.Enabled).Size!=3)throw new Exception("Mod file discovery mismatch");
 if(!File.Exists(Path.Combine(mods,"legacy.jar.disabled")))throw new Exception("Scan changed enabled state");
 try{LocalModCatalog.Read(Path.Combine(root,"missing"));throw new Exception("Missing game directory accepted");}catch(DirectoryNotFoundException){}
 Console.WriteLine("PASS: missing mods, enabled/disabled files, case, size, non-recursion, no writes, missing game directory");
}finally{
 var resolved=Path.GetFullPath(root);if(!resolved.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(resolved).StartsWith("dm-mod-check-"))throw new Exception("Unexpected cleanup path");Directory.Delete(resolved,true);
}
