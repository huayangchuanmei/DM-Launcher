namespace DMLauncher;
internal sealed record ResourceVersionGroup(string Game,string Loader,string Channel,IReadOnlyList<CommunityVersion> Versions);
internal static class ResourceVersionGroups
{
 internal static string Stage(string channel)=>channel.ToLowerInvariant() switch
 {
  "正式" or "正式版" or "release"=>"正式版",
  "测试" or "测试版" or "beta"=>"测试版",
  "早期" or "预览版" or "alpha" or "早期预览版"=>"预览版",
  _=>channel
 };
 internal static IEnumerable<ResourceVersionGroup> ByLoader(IReadOnlyList<CommunityVersion> versions,string family,string? game,string? loader)
 {
  return Build(versions).Where(g=>family=="全部"||Family(g.Game)==family)
   .GroupBy(g=>(g.Game,g.Loader))
   .OrderByDescending(g=>g.Key.Game==game&&string.Equals(loader,g.Key.Loader,StringComparison.OrdinalIgnoreCase))
   .Select(g=>new ResourceVersionGroup(g.Key.Game,g.Key.Loader,"",
    g.SelectMany(x=>x.Versions).Distinct().OrderByDescending(x=>x.Updated).ToArray()));
 }
 internal static string[] GameChoices(OfficialGameCatalog catalog)=>catalog.Versions.Where(x=>x.Category=="正式版").OrderByDescending(x=>System.Version.TryParse(x.Id,out var value)?value:new System.Version()).Select(x=>x.Id).Distinct().ToArray();
 internal static string Family(string game){var main=game.Split('-')[0];if(main.StartsWith("b")||main.StartsWith("a")||main.StartsWith("rd"))return "远古版";var parts=main.Split('.');return parts.Length>=2?string.Join(".",parts.Take(2)):"快照版";}
 internal static IReadOnlyList<ResourceVersionGroup> Build(IReadOnlyList<CommunityVersion> versions)
 {
  string Channel(string text)=>text switch{"正式" or "release"=>"正式版","测试" or "beta"=>"预览版",_=>"早期预览版"};
  string Loader(string text)=>text.ToLowerInvariant() switch{"fabric"=>"Fabric","forge"=>"Forge","neoforge"=>"NeoForge","quilt"=>"Quilt","minecraft" or "datapack"=>"通用",_=>text};
  return versions.SelectMany(v=>v.GameVersions.DefaultIfEmpty("未标注").SelectMany(game=>v.Loaders.Where(x=>x!="minecraft"||v.Loaders.Count==1).DefaultIfEmpty("通用").Select(loader=>(Game:game,Loader:Loader(loader),Channel:Channel(v.Channel),Version:v))))
   .GroupBy(x=>(x.Game,x.Loader,x.Channel)).OrderByDescending(g=>System.Version.TryParse(g.Key.Game,out var parsed)?parsed:new System.Version()).ThenByDescending(g=>g.Key.Game).ThenBy(g=>g.Key.Channel!="正式版").ThenBy(g=>g.Key.Loader switch{"NeoForge"=>0,"Forge"=>1,"Fabric"=>2,"Quilt"=>3,_=>4})
   .Select(g=>new ResourceVersionGroup(g.Key.Game,g.Key.Loader,g.Key.Channel,g.Select(x=>x.Version).Distinct().ToArray())).ToArray();
 }
}
