namespace DMLauncher;

internal sealed record BrandPalette(string Name,string Primary,string Highlight,string Ink,string Paper)
{
 internal const string DefaultAccent="#6939EB";
 internal static readonly BrandPalette[] All=[
  new("星轨紫",DefaultAccent,"#C0F544","#1D153C","#F7F5FF"),
  new("电光蓝","#315BFF","#23E5CE","#101B38","#F5F8FF"),
  new("日落橙","#E34319","#56DBFF","#142438","#FFF7EF"),
  new("极光绿","#008567","#FFAC42","#092F32","#EEFCF6")
 ];
 internal static BrandPalette? Find(string accent)=>Array.Find(All,p=>p.Primary.Equals(accent,StringComparison.OrdinalIgnoreCase));
 internal static bool IsLegacy(LauncherOptions value)=>
  value.Accent?.ToUpperInvariant() is "#A08ACD" or "#73CECC" or "#F16F9C" or "#344A8A" or "#1677FF" or "#15C9A8" or "#78CD48" or "#98147C"
  || (ThemePresets.Find(value.ThemePreset) is {} preset && preset.Accent.Equals(value.Accent,StringComparison.OrdinalIgnoreCase));
}
