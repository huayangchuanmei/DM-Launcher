using DMLauncher;
var root = Path.Combine(Path.GetTempPath(), "dm-check-" + Guid.NewGuid());
Directory.CreateDirectory(root);
try {
 var game = Path.Combine(root, "game");
 var version = Path.Combine(game, "versions", "custom");
 Directory.CreateDirectory(version);
 File.WriteAllText(Path.Combine(version,"custom.json"), "{\"id\":\"custom\",\"inheritsFrom\":\"1.21.1\",\"libraries\":[{\"name\":\"net.fabricmc:fabric-loader:0.16.9\"}]}");
 var library = new InstanceLibrary(Path.Combine(root,"library.json"));
 var added = library.Import(game);
 if(added != 1 || library.Items.Single().Version != "1.21.1" || library.Items.Single().Loader != "Fabric") throw new Exception("Version identification failed");
 if(library.Import(game) != 0) throw new Exception("Duplicate import");
 library.Select(library.Items.Single().Id);
 var reload = new InstanceLibrary(Path.Combine(root,"library.json"));
 if(reload.Selected?.Id != library.Selected?.Id) throw new Exception("Selection persistence failed");
 File.WriteAllText(Path.Combine(version,"custom.json"), "invalid");
 try { reload.Import(game); throw new Exception("Invalid metadata accepted"); } catch (InvalidDataException) { }
 if(reload.Items.Count != 1) throw new Exception("Failed import changed library");
 reload.Remove(reload.Items.Single().Id);
 if(!File.Exists(Path.Combine(version,"custom.json"))) throw new Exception("Removal deleted game files");
 Console.WriteLine("PASS: discovery, loader, duplicates, persistence, invalid metadata, non-destructive removal");
} finally { Directory.Delete(root,true); }
