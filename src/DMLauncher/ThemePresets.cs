namespace DMLauncher;
internal sealed record ThemePreset(string Id,string Name,string Category,string File,string Accent,string Surface,string Foreground,bool Dark,double Opacity) {
 internal string ButtonText {
  get {
   // Custom accent editing must keep readable button labels too.
   var rgb=Convert.ToUInt32(Accent[1..],16);
   double Linear(uint channel){var v=channel/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}
   var luminance=.2126*Linear(rgb>>16)+.7152*Linear((rgb>>8)&255)+.0722*Linear(rgb&255);
   var white=1.05/(luminance+.05);
   var darkLuminance=.2126*Linear(20)+.7152*Linear(42)+.0722*Linear(56);
   var dark=(luminance+.05)/(darkLuminance+.05);
   return white>=dark?"#FFFFFF":dark>=4.5?"#142A38":"#000000";
  }
 }
 internal LauncherOptions Apply(LauncherOptions value)=>value with { ThemePreset=Id,ThemeOpacity=Opacity,HomeButtonOpacity=1,BackgroundOpacity=1,GlassEffect=true,EnhancedContrast=false };
}
internal static class ThemePresets {
 internal static byte Alpha(double opacity)=>(byte)Math.Round(Math.Clamp(opacity,0,1)*255);
 internal static ThemePreset? Find(string? id)=>All.FirstOrDefault(x=>x.Id==id);
 internal static readonly IReadOnlyList<ThemePreset> All=new ThemePreset[]{
 new("cream-cloud-island","奶油云岛","可爱","cream-cloud-island-v1.png","#32766B","#FFF9EF","#202020",false,.80),
 new("blockland-expedition","积木远征","卡通","blockland-expedition-v1.png","#286E61","#F5FAEF","#202020",false,.82),
 new("deep-space-station","深空补给站","科幻","deep-space-station-v1.png","#71DCEC","#102335","#F2F2F2",true,.78),
 new("mountains-at-dusk","青山入暮","风景","mountains-at-dusk-v1.png","#F2BE86","#183236","#F2F2F2",true,.76),
 new("fox-at-dusk","狐狸守夜","动物","fox-at-dusk-v1.png","#EAAF70","#172C29","#F2F2F2",true,.78),
 new("first-night-camp","第一夜营地","原版风","first-night-camp-v1.png","#D5AD6E","#263126","#F2F2F2",true,.80),
 new("rainy-night-station","雨夜小站","都市","rainy-night-station-v1.png","#F0BC7A","#142438","#F2F2F2",true,.82),
 new("undersea-post-office","海底邮局","奇想","undersea-post-office-v1.png","#116E79","#EEFCF8","#202020",false,.82),
 new("polar-cabin","极地木屋","治愈","polar-cabin-v1.png","#326895","#F3F8FF","#202020",false,.80),
 new("afternoon-cat-cottage","午后猫屋","动物","afternoon-cat-cottage-v1.png","#886044","#FFF8ED","#202020",false,.82),
 new("meadow-morning","晨光草甸","风景","meadow-morning-v1.png","#386A48","#F7FAEF","#202020",false,.82),
 new("spring-garden-expedition","春日漫游","卡通","spring-garden-expedition-v1.png","#347365","#FFF9EF","#202020",false,.82),
 new("seaside-holiday","海边假日","风景","seaside-holiday-v1.png","#246B8E","#F1FAFF","#202020",false,.82),
 new("green-mountains-morning","青山初晴","国风","green-mountains-morning-v1.png","#356B62","#F5F8EF","#202020",false,.82),
 new("steel-sentinel","钢铁哨兵","酷炫","steel-sentinel-v1.png","#79DCEE","#142334","#F2F2F2",true,.82),
 new("ember-oath","余烬誓约","战士","ember-oath-v1.png","#F0B37B","#302322","#F2F2F2",true,.82),
 new("red-robed-sword-hero","赤衣剑客","国风","red-robed-sword-hero-v1.png","#EFBCA2","#30282A","#F2F2F2",true,.80)
 };
}
