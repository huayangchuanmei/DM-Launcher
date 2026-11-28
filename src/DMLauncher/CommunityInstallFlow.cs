using System.IO;

namespace DMLauncher;

internal static class CommunityInstallFlow
{
 internal static async Task<IReadOnlyList<CommunityVersion>> PlanAsync(CommunityVersion selected, GameInstance instance,
  Func<CommunityDependency, GameInstance, CancellationToken, Task<CommunityVersion>> resolve,
  IReadOnlyList<(CommunityVersion Version, LocalModFile File)> installed, CancellationToken token)
 {
  var plan = new List<CommunityVersion>();
  var seen = new HashSet<string>();
  var projects = new Dictionary<string, string>();
  async Task Visit(CommunityVersion version)
  {
   token.ThrowIfCancellationRequested();
   var key = version.Id ?? version.Files.FirstOrDefault()?.Hash ?? throw new InvalidDataException("资源缺少版本标识。");
   if (version.ProjectId is { } project)
   {
    if (projects.TryGetValue(project, out var previous) && previous != key) throw new InvalidDataException("必需依赖之间要求了不同版本：" + project);
    projects[project] = key;
   }
   if (!seen.Add(key)) return;
   if (seen.Count > 128) throw new InvalidDataException("依赖项过多，已停止安装。");
   if (version.Files.FirstOrDefault() is not { } file || !CommunityResourceInstall.CanInstall("Mod",
    version with { RequiredDependencies = 0, IncompatibleDependencies = 0 }, file, instance)) throw new InvalidDataException("模组或依赖不兼容所选实例：" + version.Number);
   foreach (var existing in installed.Where(item => item.Version.ProjectId is not null && item.Version.ProjectId == version.ProjectId))
   {
    if (existing.Version.Id != version.Id && !existing.File.Enabled) continue;
    if (existing.Version.Id != version.Id) throw new InvalidDataException("实例已安装此项目的其他版本，请先移除旧版本：" + existing.File.FileName);
    if (!existing.File.Enabled) throw new InvalidDataException("必需模组已禁用，请先启用：" + existing.File.FileName);
   }
   foreach (var dependency in version.Dependencies.Where(item => item.Type == "required"))
    await Visit(await resolve(dependency, instance, token).ConfigureAwait(false)).ConfigureAwait(false);
   plan.Add(version);
  }
  await Visit(selected).ConfigureAwait(false);
  foreach (var dependency in plan.SelectMany(item => item.Dependencies).Where(item => item.Type == "incompatible"))
   if (plan.Concat(installed.Where(item => item.File.Enabled).Select(item => item.Version)).Any(item =>
    dependency.VersionId is not null ? item.Id == dependency.VersionId : dependency.ProjectId is not null && item.ProjectId == dependency.ProjectId))
    throw new InvalidDataException("所选资源与实例中已有模组不兼容：" + (dependency.ProjectId ?? dependency.VersionId));
  return plan;
 }

 static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> Gates = new(StringComparer.OrdinalIgnoreCase);
 internal static async Task InstallAsync(string data, string category, CommunityVersion selected, CommunityVersionFile selectedFile,
  GameInstance instance, string? world, IProgress<string>? progress, CancellationToken token)
 {
  var gate=Gates.GetOrAdd(Path.GetFullPath(InstancePaths.Game(instance)),_=>new(1,1));
  await gate.WaitAsync(token).ConfigureAwait(false);
  try { await InstallCoreAsync(data,category,selected,selectedFile,instance,world,progress,token).ConfigureAwait(false); }
  finally { gate.Release(); }
 }
 static async Task InstallCoreAsync(string data, string category, CommunityVersion selected, CommunityVersionFile selectedFile,
  GameInstance instance, string? world, IProgress<string>? progress, CancellationToken token)
 {
  if (selected.Files.FirstOrDefault() != selectedFile) throw new InvalidDataException("请选择主文件进行安装。");
  IReadOnlyList<CommunityVersion> plan = [selected];
  if (category == "Mod")
  {
   progress?.Report("正在检查必需依赖和已安装模组…");
   var installed = await CommunityResourceSearch.InstalledModrinthVersionsAsync(instance, token).ConfigureAwait(false);
   plan = await PlanAsync(selected, instance, (dependency,target,work)=>dependency.ProjectId?.StartsWith("cf-")==true ? CurseForgeApi.Resolve(dependency,target,work) : CommunityResourceSearch.ResolveDependencyAsync(dependency,target,work), installed, token).ConfigureAwait(false);
  }
  var saved = new string[plan.Count];
  var count = 0;
  await Parallel.ForEachAsync(Enumerable.Range(0, plan.Count), new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = token }, async (index, work) =>
  {
   saved[index] = await CommunityResourceDownload.SaveAsync(data, plan[index].Files[0], work).ConfigureAwait(false);
   progress?.Report($"已下载并校验 {Interlocked.Increment(ref count)} / {plan.Count} 个文件。");
  }).ConfigureAwait(false);
  var created = new List<(string Path, CommunityVersionFile File)>();
  try
  {
   for (var index = 0; index < plan.Count; index++)
   {
    var version = plan[index];
    var file = version.Files[0];
    var folder = category switch { "Mod" => "mods", "光影包" => "shaderpacks", "数据包" => null, _ => "resourcepacks" };
    var destination = folder is null ? Path.Combine(world ?? "", "datapacks", file.Name) : InstancePaths.Inside(InstancePaths.Game(instance), folder + "/" + file.Name);
    var target = await CommunityResourceInstall.InstallAsync(category, version with { RequiredDependencies = 0, IncompatibleDependencies = 0 },
     file, instance, saved[index], token, world, path => created.Add((path, file))).ConfigureAwait(false);
    if (category == "数据包") await WorldDataPacks.SetEnabledAsync(data, world!, file.Name, true, token).ConfigureAwait(false);
   }
  }
  catch
  {
   foreach (var item in created)
    if (File.Exists(item.Path) && await CommunityResourceDownload.VerifyAsync(item.Path, item.File.Hash!, CancellationToken.None).ConfigureAwait(false)) File.Delete(item.Path);
   throw;
  }
  progress?.Report(category == "光影包" ? "光影已安装；需要 Iris 或 OptiFine 支持，并在游戏内启用。" : "安装完成，下次进入游戏时生效。");
 }
}
