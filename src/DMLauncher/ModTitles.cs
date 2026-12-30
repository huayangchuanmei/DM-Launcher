namespace DMLauncher;

internal static class ModTitles
{
 static readonly Dictionary<string,string> Names=new(StringComparer.OrdinalIgnoreCase)
 {
  ["Sodium"]="钠", ["Lithium"]="锂", ["FerriteCore"]="铁氧体磁芯",
  ["Entity Culling"]="实体渲染机制优化", ["Mod Menu"]="模组菜单",
  ["Create"]="机械动力", ["AppleSkin"]="苹果皮", ["JourneyMap"]="旅行地图",
  ["Just Enough Items"]="物品管理器", ["Just Enough Items (JEI)"]="物品管理器",
  ["Mouse Tweaks"]="鼠标手势", ["Inventory Profiles Next"]="一键背包整理",
  ["Xaero's Minimap"]="Xaero 的小地图", ["Xaero's World Map"]="Xaero 的世界地图",
  ["Waystones"]="传送石碑", ["Biomes O' Plenty"]="超多生物群系",
  ["The Twilight Forest"]="暮色森林", ["Botania"]="植物魔法",
  ["Applied Energistics 2"]="应用能源 2", ["Mekanism"]="通用机械",
  ["Tinkers' Construct"]="匠魂", ["Dynamic FPS"]="动态帧率",
  ["ImmediatelyFast"]="即时渲染优化", ["Sodium Extra"]="钠 · 扩展"
 };
 internal static string Display(string title)=>Names.TryGetValue(title.Trim(),out var zh)?zh+"  |  "+title:title;
 internal static string Query(string keyword)=>Names.FirstOrDefault(x=>x.Value==keyword.Trim()).Key??keyword;
}
