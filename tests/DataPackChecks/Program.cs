using DMLauncher;
var root=Path.Combine(Path.GetTempPath(),"dm-data-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
 try{LocalDataPackCatalog.Read(root);throw new Exception("Missing world marker accepted");}catch(DirectoryNotFoundException){}
 File.WriteAllText(Path.Combine(root,"level.dat"),"world fixture");if(LocalDataPackCatalog.Read(root).Count!=0||Directory.Exists(Path.Combine(root,"datapacks")))throw new Exception("Empty read created files");
 var packs=Path.Combine(root,"datapacks");Directory.CreateDirectory(packs);File.WriteAllText(Path.Combine(packs,"Explore.ZIP"),"candidate");File.WriteAllText(Path.Combine(packs,"notes.txt"),"ignore");var folder=Path.Combine(packs,"Recipes");Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"pack.mcmeta"),"candidate");Directory.CreateDirectory(Path.Combine(packs,"unrelated"));
 var items=LocalDataPackCatalog.Read(root);if(items.Count!=2||items.Count(x=>x.IsDirectory)!=1)throw new Exception("Datapack candidates mismatch");
 if(File.ReadAllText(Path.Combine(root,"level.dat"))!="world fixture")throw new Exception("World modified");
 Console.WriteLine("PASS: world marker, absent datapacks, ZIP case, marked folders, ignored files, world unchanged");
}finally{var path=Path.GetFullPath(root);if(!path.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(path).StartsWith("dm-data-check-"))throw new Exception("Unexpected cleanup path");Directory.Delete(path,true);}
