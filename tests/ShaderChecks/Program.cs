using DMLauncher;
var root=Path.Combine(Path.GetTempPath(),"dm-shader-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
 if(LocalShaderCatalog.Read(root).Count!=0||Directory.Exists(Path.Combine(root,"shaderpacks")))throw new Exception("Empty read wrote files");
 var packs=Path.Combine(root,"shaderpacks");Directory.CreateDirectory(packs);File.WriteAllText(Path.Combine(packs,"Snow.ZIP"),"candidate");File.WriteAllText(Path.Combine(packs,"notes.txt"),"ignore");Directory.CreateDirectory(Path.Combine(packs,"Folder Pack","shaders"));Directory.CreateDirectory(Path.Combine(packs,"unrelated"));
 var list=LocalShaderCatalog.Read(root);if(list.Count!=2||list.Count(x=>x.IsDirectory)!=1)throw new Exception("Shader candidates mismatch");
 if(File.ReadAllText(Path.Combine(packs,"Snow.ZIP"))!="candidate")throw new Exception("Read modified package");
 try{LocalShaderCatalog.Read(Path.Combine(root,"missing"));throw new Exception("Missing game path accepted");}catch(DirectoryNotFoundException){}
 Console.WriteLine("PASS: absent shaderpacks, ZIP case, folder markers, ignored files, no writes, missing game directory");
}finally{var path=Path.GetFullPath(root);if(!path.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(path).StartsWith("dm-shader-check-"))throw new Exception("Unexpected cleanup path");Directory.Delete(path,true);}
