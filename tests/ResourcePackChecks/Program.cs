using DMLauncher;
var root=Path.Combine(Path.GetTempPath(),"dm-pack-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
 if(LocalResourcePackCatalog.Read(root).Count!=0||Directory.Exists(Path.Combine(root,"resourcepacks")))throw new Exception("Empty read wrote files");
 var packs=Path.Combine(root,"resourcepacks");Directory.CreateDirectory(packs);File.WriteAllText(Path.Combine(packs,"Texture.ZIP"),"candidate fixture");File.WriteAllText(Path.Combine(packs,"notes.txt"),"ignore");var folder=Path.Combine(packs,"Folder Pack");Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"pack.mcmeta"),"fixture");Directory.CreateDirectory(Path.Combine(packs,"unrelated"));
 var list=LocalResourcePackCatalog.Read(root);if(list.Count!=2||list.Count(x=>x.IsDirectory)!=1)throw new Exception("Candidate discovery mismatch");
 if(File.ReadAllText(Path.Combine(packs,"Texture.ZIP"))!="candidate fixture")throw new Exception("Read modified package");
 try{LocalResourcePackCatalog.Read(Path.Combine(root,"missing"));throw new Exception("Missing game path accepted");}catch(DirectoryNotFoundException){}
 Console.WriteLine("PASS: empty directory, ZIP case, marked folders, ignored files, no writes, missing game directory");
}finally{var resolved=Path.GetFullPath(root);if(!resolved.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(resolved).StartsWith("dm-pack-check-"))throw new Exception("Unexpected cleanup path");Directory.Delete(resolved,true);}
