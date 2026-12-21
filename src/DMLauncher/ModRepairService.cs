using System.IO;
namespace DMLauncher;

internal interface IModRepairCatalog
{
 Task<IReadOnlyList<(CommunityVersion Version,LocalModFile File)>> IdentifyAsync(IReadOnlyList<LocalModFile> files,CancellationToken token);
 Task<CommunityVersion> ResolveAsync(CommunityDependency dependency,GameInstance instance,CancellationToken token);
 Task<IReadOnlyList<CommunityVersion>> VersionsAsync(string project,GameInstance instance,CancellationToken token);
 Task<IReadOnlyList<CommunityVersion>> FindAsync(string id,GameInstance instance,CancellationToken token);
 Task<string> DownloadAsync(string data,CommunityVersionFile file,CancellationToken token);
}
internal sealed class ModRepairCatalog:IModRepairCatalog
{
 public Task<IReadOnlyList<(CommunityVersion Version,LocalModFile File)>> IdentifyAsync(IReadOnlyList<LocalModFile> files,CancellationToken token)=>CommunityResourceSearch.IdentifyModrinthFilesAsync(files,token);
 public Task<CommunityVersion> ResolveAsync(CommunityDependency d,GameInstance instance,CancellationToken token)=>CommunityResourceSearch.ResolveDependencyAsync(d,instance,token);
 public Task<IReadOnlyList<CommunityVersion>> VersionsAsync(string project,GameInstance instance,CancellationToken token)=>CommunityResourceSearch.ModrinthVersionsAsync(new(project,"","",new Uri("https://modrinth.com/project/"+project)),instance.Version,instance.Loader,token);
 public async Task<IReadOnlyList<CommunityVersion>> FindAsync(string id,GameInstance instance,CancellationToken token)
 {
  var search=await CommunityResourceSearch.SearchModrinthAsync("Mod",id,instance.Version,instance.Loader,token).ConfigureAwait(false);
  var versions=new List<CommunityVersion>();
  foreach(var item in search.Items.Take(3))versions.AddRange((await CommunityResourceSearch.ModrinthVersionsAsync(item,instance.Version,instance.Loader,token).ConfigureAwait(false)).Take(8));
  return versions;
 }
 public Task<string> DownloadAsync(string data,CommunityVersionFile file,CancellationToken token)=>CommunityResourceDownload.SaveAsync(data,file,token);
}
internal sealed record ModRepairResult(int Changes,string? Backup,IReadOnlyList<string> Problems,IReadOnlyList<string>? Actions=null);
internal static class ModRepairService
{
 internal static async Task<ModRepairResult> RunAsync(string data,GameInstance instance,string? loaderVersion,int java,IProgress<string>? progress,CancellationToken token,IModRepairCatalog? catalog=null)
 {
  catalog??=new ModRepairCatalog();var root=InstancePaths.Game(instance);var files=RoomEffectiveMods.Read(root);
  var issues=new List<string>();var local=new List<RepairMod>();
  var snapshot=files.ToDictionary(f=>f.FullPath,f=>ModRepairTransaction.Hash(f.FullPath),StringComparer.OrdinalIgnoreCase);
  foreach(var file in files)
  {
   token.ThrowIfCancellationRequested();
   try{var metadata=ModRepairMetadata.Read(file.FullPath);if(metadata.Count==0)issues.Add("无法识别 Mod 元数据："+file.FileName+"，请确认其支持当前加载器。");local.AddRange(metadata);}
   catch(Exception ex) when(ex is IOException or InvalidDataException or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException){issues.Add("无法读取 Mod："+file.FileName+"（"+ex.Message+"）。请从原来源重新下载此文件。");}
  }
  if(files.Count==0)return new(0,null,[]);
  progress?.Report($"已扫描 {files.Count} 个 Mod，正在核对资源平台和依赖…");
  IReadOnlyList<(CommunityVersion Version,LocalModFile File)> recognized;
  try{recognized=await catalog.IdentifyAsync(files,token).ConfigureAwait(false);}
  catch(OperationCanceledException) when(token.IsCancellationRequested){throw;}
  catch(Exception ex) when(ex is System.Net.Http.HttpRequestException or IOException or OperationCanceledException)
  {
   issues.Add("资源平台暂时无法访问，未修改原 Mod；联网后可重试。原因："+ex.Message);
   return new(0,null,issues.Concat(ModRepairMetadata.Problems(local,instance.Version,instance.Loader,loaderVersion,java)).Distinct().ToArray());
  }
  var original=new Dictionary<string,(CommunityVersion Version,LocalModFile File)>();
  foreach(var item in recognized)
  {
   if(item.Version.ProjectId is not {} project)continue;
   if(!original.TryAdd(project,item))issues.Add("同一个 Mod 项目存在多个文件："+project+"，请在模组管理中保留需要的一个。");
  }
  if(issues.Count>0)return new(0,null,issues.Concat(ModRepairMetadata.Problems(local,instance.Version,instance.Loader,loaderVersion,java)).Distinct().ToArray());
  var chosen=original.ToDictionary(x=>x.Key,x=>x.Value.Version);
  var downloads=new Dictionary<string,string>();var metadataByVersion=new Dictionary<string,IReadOnlyList<RepairMod>>();long preparedBytes=0;
  var pins=new Dictionary<string,string>();var visited=new HashSet<string>();var queue=new Queue<string>(chosen.Keys);
  bool Connector=instance.Loader=="Forge" && local.Any(x=>x.Id=="connector");
  bool CanResolveDependencies(RepairMod mod)=>
   (mod.Loader==instance.Loader || Connector && mod.Loader=="Fabric") &&
   !mod.Requires.Any(dep=>dep.Id=="minecraft" && !dep.Conflict && ModVersionRange.Matches(instance.Version,dep.Range)==false);
  bool Compatible(CommunityVersion v)=>v.GameVersions.Contains(instance.Version)&&v.Loaders.Contains(instance.Loader.ToLowerInvariant())&&v.Files.FirstOrDefault() is {} f&&CommunityResourceDownload.CanSave(f)&&f.Name.EndsWith(".jar",StringComparison.OrdinalIgnoreCase);
  async Task<IReadOnlyList<RepairMod>> Metadata(CommunityVersion version)
  {
   if(version.Id is null || version.ProjectId is null || !Compatible(version))throw new IOException("资源版本与游戏/加载器不兼容，无法自动替换。");
   if(metadataByVersion.TryGetValue(version.Id,out var cached))return cached;
   var file=version.Files[0];progress?.Report("正在准备并校验前置："+file.Name);
   preparedBytes+=file.Size;if(preparedBytes>1024L*1024*1024 || metadataByVersion.Count>=64)throw new IOException("本次需要检查的前置文件过多或超过 1 GiB，停止自动替换；已下载的校验缓存可复用。");
   var path=await catalog.DownloadAsync(data,file,token).ConfigureAwait(false);
   if(new FileInfo(path).Length!=file.Size || !await CommunityResourceDownload.VerifyAsync(path,file.Hash!,token).ConfigureAwait(false))throw new IOException("前置文件下载校验失败："+file.Name);
   var read=ModRepairMetadata.Read(path);if(read.Count==0)throw new IOException("下载文件不包含可识别的 Mod 元数据："+file.Name);
   downloads[version.Id]=path;return metadataByVersion[version.Id]=read;
  }
  foreach(var item in original.Values)
   if(!Compatible(item.Version) && !(Connector && local.Any(x=>x.Path==item.File.FullPath && x.Loader=="Fabric")))
   {
    var candidate=(await catalog.VersionsAsync(item.Version.ProjectId!,instance,token).ConfigureAwait(false)).FirstOrDefault(Compatible);
    if(candidate is null)issues.Add("未找到适合当前游戏与加载器的版本："+item.File.FileName);
    else{chosen[candidate.ProjectId!]=candidate;queue.Enqueue(candidate.ProjectId!);}
   }
  async Task Expand()
  {
   while(queue.TryDequeue(out var project))
   {
    token.ThrowIfCancellationRequested();var current=chosen[project];var key=project+"/"+current.Id;
    if(!visited.Add(key))continue;if(visited.Count>128 || chosen.Count>128)throw new IOException("前置依赖数量过多，已停止自动修复。");
    foreach(var dep in current.Dependencies)
    {
     if(dep.Type=="incompatible")
     {if(dep.ProjectId is {} conflict && chosen.TryGetValue(conflict,out var present) && (dep.VersionId is null||dep.VersionId==present.Id))issues.Add("Mod 项目冲突："+project+" 与 "+conflict+"，请在模组管理中选择要保留的功能。");continue;}
     if(dep.Type!="required")continue;
     if(dep.ProjectId is {} known && chosen.TryGetValue(known,out var existing) && dep.VersionId is null && Compatible(existing))continue;
     var resolved=await catalog.ResolveAsync(dep,instance,token).ConfigureAwait(false);
     if(resolved.ProjectId is not {} target || resolved.Id is not {} id || !Compatible(resolved)){issues.Add("缺少兼容的必需前置："+(dep.ProjectId??dep.FileName??"未知前置"));continue;}
     if(dep.VersionId is not null)
     {
      if(pins.TryGetValue(target,out var pinned)&&pinned!=id){issues.Add("前置版本要求冲突："+target+" 同时被要求 "+pinned+" 和 "+id+"，没有修改原 Mod。");continue;}
      pins[target]=id;
     }
     if(!chosen.TryGetValue(target,out var selected)||selected.Id!=id){chosen[target]=resolved;queue.Enqueue(target);}
    }
   }
  }
  await Expand().ConfigureAwait(false);
  if(issues.Count>0)return new(0,null,issues);
  // Validate both the platform dependency graph and the actual jar's declared mod IDs/ranges.
  async Task<List<RepairMod>> Effective()
  {
   var replaced=original.Where(x=>chosen[x.Key].Id!=x.Value.Version.Id).Select(x=>x.Value.File.FullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
   var effective=local.Where(x=>!replaced.Contains(x.Path)).ToList();
   foreach(var item in chosen.Where(x=>!original.TryGetValue(x.Key,out var old)||old.Version.Id!=x.Value.Id))effective.AddRange(await Metadata(item.Value).ConfigureAwait(false));
   return effective;
  }
  var effective=await Effective().ConfigureAwait(false);var searched=new HashSet<string>();
  for(var pass=0;pass<32;pass++)
  {
   var builtins=new HashSet<string>{"minecraft","java","fabricloader","forge","neoforge","quilt_loader"};
   var needed=effective.Where(CanResolveDependencies).SelectMany(x=>x.Requires).Where(d=>!d.Conflict&&!builtins.Contains(d.Id))
    .GroupBy(d=>d.Id).FirstOrDefault(group=>!searched.Contains(group.Key) && group.Any(d=>!effective.Any(x=>x.Id==d.Id&&ModVersionRange.Matches(x.Version,d.Range)==true)));
   if(needed is null)break;searched.Add(needed.Key);
   var installedId=effective.FirstOrDefault(x=>x.Id==needed.Key);
   var installedProject=installedId is null?null:original.FirstOrDefault(x=>x.Value.File.FullPath==installedId.Path).Key;
   var candidates=installedProject is null?await catalog.FindAsync(needed.Key,instance,token).ConfigureAwait(false):await catalog.VersionsAsync(installedProject,instance,token).ConfigureAwait(false);
   foreach(var candidate in candidates.Where(Compatible).Take(24))
   {
    if(candidate.ProjectId is null || candidate.Id is null || pins.TryGetValue(candidate.ProjectId,out var pinned)&&pinned!=candidate.Id)continue;
    var read=await Metadata(candidate).ConfigureAwait(false);
    if(!read.Any(x=>x.Id==needed.Key && needed.All(d=>ModVersionRange.Matches(x.Version,d.Range)==true)))continue;
    if(installedId is not null && installedProject!=candidate.ProjectId)continue; // Can't prove replacement identity.
    chosen[candidate.ProjectId]=candidate;queue.Enqueue(candidate.ProjectId);await Expand().ConfigureAwait(false);effective=await Effective().ConfigureAwait(false);break;
   }
  }
  foreach(var selected in chosen.Values)
   foreach(var dependency in selected.Dependencies.Where(d=>d.Type is "required" or "incompatible"))
   {
    var found=dependency.ProjectId is {} project ? chosen.GetValueOrDefault(project) : chosen.Values.FirstOrDefault(v=>v.Id==dependency.VersionId);
    var matches=found is not null && (dependency.VersionId is null || found.Id==dependency.VersionId);
    if(dependency.Type=="incompatible" && matches)issues.Add("最终依赖图存在 Mod 冲突："+selected.ProjectId+" 与 "+(dependency.ProjectId??dependency.VersionId));
    if(dependency.Type=="required" && !matches)issues.Add("最终依赖图未满足 "+selected.ProjectId+" 的前置："+(dependency.ProjectId??dependency.VersionId??dependency.FileName));
   }
  issues.AddRange(ModRepairMetadata.Problems(effective,instance.Version,instance.Loader,loaderVersion,java));
  // A disabled file is an explicit user choice; never silently reactivate it under a new name.
  var disabledIds=new HashSet<string>();
  var disabledFiles=LocalModCatalog.Read(root).Where(x=>!x.Enabled).ToList();var activeRoot=Path.Combine(root,"automodpack","client","active");
  if(Directory.Exists(activeRoot))disabledFiles.AddRange(LocalModCatalog.Read(activeRoot).Where(x=>!x.Enabled));
  foreach(var file in disabledFiles)
   try{foreach(var mod in ModRepairMetadata.Read(file.FullPath))disabledIds.Add(mod.Id);}catch(Exception ex) when(ex is IOException or InvalidDataException or System.Text.Json.JsonException){ }
  var changes=new List<ModRepairChange>();
  foreach(var pair in chosen)
  {
   if(original.TryGetValue(pair.Key,out var old)&&old.Version.Id==pair.Value.Id)continue;
   var read=await Metadata(pair.Value).ConfigureAwait(false);
   if(read.Any(x=>disabledIds.Contains(x.Id))){issues.Add("所需前置已被禁用，请先在模组管理确认是否启用："+pair.Value.Files[0].Name);continue;}
   changes.Add(new(old.File?.FullPath,downloads[pair.Value.Id!],pair.Value.Files[0].Name));
  }
  if(issues.Count>0)return new(0,null,issues.Distinct().ToArray());
  if(changes.Count==0)return new(0,null,[]);
  var now=RoomEffectiveMods.Read(root);
  if(now.Count!=snapshot.Count || now.Any(x=>!snapshot.TryGetValue(x.FullPath,out var hash)||hash!=ModRepairTransaction.Hash(x.FullPath)))throw new IOException("Mod 列表在检测期间发生变化，请关闭游戏后重新检测。");
  progress?.Report($"依赖核对完成，正在备份并安装 {changes.Count} 个 Mod…");
  var backup=ModRepairTransaction.Apply(root,changes,token);
  try
  {
   token.ThrowIfCancellationRequested();var final=new List<RepairMod>();foreach(var file in RoomEffectiveMods.Read(root))final.AddRange(ModRepairMetadata.Read(file.FullPath));
   var remaining=ModRepairMetadata.Problems(final,instance.Version,instance.Loader,loaderVersion,java);
   if(remaining.Count>0){ModRepairTransaction.Restore(root,backup);return new(0,null,remaining.Prepend("修复后复检未通过，已恢复原 Mod。").ToArray());}
  }
  catch{ModRepairTransaction.Restore(root,backup);throw;}
  return new(changes.Count,backup,[],changes.Select(c=>c.Original is null?"已补齐前置："+c.Name:"已替换不兼容版本："+Path.GetFileName(c.Original)+" → "+c.Name).ToArray());
 }
}
