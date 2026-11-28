using DMLauncher;
using System.Text.Json;
var root=Directory.CreateTempSubdirectory("dm-collections-");
try {
 var file=Path.Combine(root.FullName,"instances.json");var game=Path.Combine(root.FullName,"game");var metadata=Path.Combine(game,"versions","v","v.json");Directory.CreateDirectory(Path.GetDirectoryName(metadata)!);File.WriteAllText(metadata,"{\"id\":\"v\",\"clientVersion\":\"1.20.1\",\"libraries\":[{\"name\":\"net.minecraftforge:forge:1.20.1-47.4.0\"}]}");
 File.WriteAllText(file,JsonSerializer.Serialize(new{Items=new[]{new{Id="old",Name="旧实例",GameDirectory=game,VersionId="v",Version="v",Loader="原版"}},SelectedId="old"}));
 var library=new InstanceLibrary(file);
 void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 Check(library.Selected!.Version=="1.20.1"&&library.Selected.Loader=="Forge","Named legacy game must resolve real metadata version and loader");
 Check(library.Collections.Count==0&&!library.Selected!.Favorite&&library.Selected.CollectionId is null,"Old JSON migration");
 var collection=library.SaveCollection(null," 生存合集 ","和朋友玩的存档","forest");
 library.MoveToCollection("old",collection.Id);library.SetFavorite("old",true);library.Rename("old","自定义游戏");
 library.SaveCollection(collection.Id,"联机生存","备注修改","friends");
 library=new InstanceLibrary(file);
 Check(library.Collections.Single().Name=="联机生存"&&library.Collections.Single().Note=="备注修改"&&library.Collections.Single().Icon=="friends","Collection persistence");
 Check(library.Selected!.Name=="自定义游戏"&&library.Selected.Favorite&&library.Selected.CollectionId==collection.Id,"Game organization persistence");
 Check(library.Import(game)==0&&library.Selected.Favorite&&library.Selected.CollectionId==collection.Id,"Rescan keeps organization");
 try{library.MoveToCollection("old","missing");throw new Exception("Missing collection accepted");}catch(InvalidDataException){}
 try{library.SaveCollection(null," ","","folder");throw new Exception("Empty name accepted");}catch(InvalidDataException){}
 try{library.SaveCollection(collection.Id,"test","","not-an-icon");throw new Exception("Bad icon accepted");}catch(InvalidDataException){}
 Check(new InstanceLibrary(file).Collections.Single().Name=="联机生存","Invalid save mutated state");
 var nextMetadata=Path.Combine(game,"versions","new","new.json");Directory.CreateDirectory(Path.GetDirectoryName(nextMetadata)!);File.WriteAllText(nextMetadata,"{\"id\":\"new\",\"libraries\":[]}");
 Check(library.ImportDetected(new[]{new GameInstance("detected","扫描新增",game,"new","new","原版")})==1,"Scanner import failed");
 Check(new InstanceLibrary(file).Collections.Count==1&&library.Items.Single(x=>x.Id=="old").CollectionId==collection.Id,"Scanner erased collections");
 try{library.Organize("old","","missing",false);throw new Exception("Invalid atomic organize accepted");}catch(InvalidDataException){}
 Check(library.Selected!.Favorite&&library.Selected.Name=="自定义游戏","Invalid organize changed existing data");
 library.Remove("detected");
 library.DeleteCollection(collection.Id);library=new InstanceLibrary(file);
 Check(library.Collections.Count==0&&library.Selected!.CollectionId is null&&library.Selected.Favorite&&File.Exists(metadata),"Delete collection must preserve games and files");
 library.SetFavorite("old",false);Check(!new InstanceLibrary(file).Selected!.Favorite,"Unfavorite persistence");
 var group=library.SaveCollection(null,"测试","","folder");library.MoveToCollection("old",group.Id);library.Remove("old");
 Check(library.Items.Count==0&&library.Collections.Count==1&&File.Exists(metadata),"Remove game preserves collection and file");
 Console.WriteLine("PASS: legacy migration, collections CRUD, icon validation, move, favorites, rename, rescan preservation, atomic validation, non-destructive deletion");
} finally {root.Delete(true);}
