using DMLauncher;
var root=Path.Combine(Path.GetTempPath(),"dm-background-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
try{
 LocalBackgroundImage.Save(root,new byte[]{1,2,3});var file=Path.Combine(root,"arctic-background");if(!File.ReadAllBytes(file).SequenceEqual(new byte[]{1,2,3}))throw new Exception("initial save");
 try{LocalBackgroundImage.Save(root,Array.Empty<byte>());throw new Exception("empty accepted");}catch(ArgumentException){}if(File.ReadAllBytes(file).Length!=3)throw new Exception("empty changed file");
 LocalBackgroundImage.Save(root,new byte[]{4,5});if(!File.ReadAllBytes(file).SequenceEqual(new byte[]{4,5}))throw new Exception("replace");
 var blocked=Path.Combine(root,"blocked");Directory.CreateDirectory(Path.Combine(blocked,"arctic-background"));try{LocalBackgroundImage.Save(blocked,new byte[]{6});throw new Exception("directory replaced");}catch(IOException){}catch(UnauthorizedAccessException){}if(!Directory.Exists(Path.Combine(blocked,"arctic-background"))||Directory.GetFiles(blocked).Length!=0)throw new Exception("failed save left temp/changed directory");
 Console.WriteLine("PASS: save/replace, empty refusal, failed replacement preserved, temp cleanup");
}finally{var path=Path.GetFullPath(root);if(!path.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(path).StartsWith("dm-background-check-"))throw new Exception("Unexpected cleanup");Directory.Delete(path,true);}
