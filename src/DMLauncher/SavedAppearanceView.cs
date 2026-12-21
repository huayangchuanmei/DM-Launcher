using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DMLauncher;
public partial class MainWindow
{
 Color ThemeSurface(byte alpha,double white=0,double black=0)
 {
  var c=((SolidColorBrush)blue).Color;
  byte Channel(byte value)=>(byte)Math.Clamp(Math.Round((value+(255-value)*white)*(1-black)),0,255);
  return Color.FromArgb(alpha,Channel(c.R),Channel(c.G),Channel(c.B));
 }
 byte SurfaceAlpha(byte opacity)=>(byte)Math.Round((!LauncherSettings.Active.GlassEffect||LauncherSettings.Active.EnhancedContrast?255:opacity)*LauncherSettings.Active.ThemeOpacity);
 void ApplyAccent(string value)
 {
  var color = (Color)ColorConverter.ConvertFromString(value);
  // Inner workspaces remain light: use a deeper related accent there.
  // The home preset retains the original bright accent for dark surfaces.
  if(CurrentTheme?.Dark==true && BrandPalette.Find(value)==null)color=Color.FromRgb((byte)(color.R*.38),(byte)(color.G*.38),(byte)(color.B*.38));
  if(blue is SolidColorBrush current && !current.IsFrozen)current.Color=color;else blue=new SolidColorBrush(color); Resources["Primary"] = blue;
  Resources["HomeNavActive"]=new LinearGradientBrush(ThemeSurface(120,0,.3),ThemeSurface(220,.15),90);
 }
 void PopulateSavedAppearance(StackPanel body, bool background)
 {
  body.Children.Clear(); var saved = LauncherSettings.Load(data);
  body.Children.Add(T(background ? "背景与明暗" : "主题与颜色", 28, true));
  var hex = new TextBox { Text = saved.Accent, MaxLength = 7, Width = 180, HorizontalAlignment = HorizontalAlignment.Left };
  var shade = new Slider { Minimum = .25, Maximum = 1, Value = saved.BackgroundOpacity, Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
  var status = T("设置保存在本机，下次启动继续使用。", 13);
  if (background)
  {
   AddThemeGallery(body);
   body.Children.Add(B("选择背景图片", Upload));
   body.Children.Add(B("恢复默认背景", () => { try { var path=System.IO.Path.Combine(data,"arctic-background"); if(System.IO.File.Exists(path)) System.IO.File.Delete(path); LauncherSettings.Save(data,LauncherSettings.Load(data) with{ThemePreset=""}); LoadBackground(); } catch(Exception ex) { status.Text=ex.Message; } }));
   body.Children.Add(T("背景明暗")); body.Children.Add(shade);
   shade.ValueChanged += (_,_) => Scenery.Opacity = shade.Value;
   body.Children.Add(T("背景始终按窗口比例铺满，最大化和拖动缩放时同步适配。", 13));
  }
  else
  {
   body.Children.Add(T("主题颜色（#RRGGBB）")); body.Children.Add(hex);
   var palette = new WrapPanel();
   foreach(var value in BrandPalette.All.Select(p=>p.Primary))
   { var button=B(value,()=>hex.Text=value); button.Foreground=(Brush)new BrushConverter().ConvertFromString(value)!; palette.Children.Add(button); }
   body.Children.Add(palette);
  }
  body.Children.Add(status);
  body.Children.Add(B("保存设置",()=>
  {
   try
   {
    var color=hex.Text.Trim(); if(color.Length!=7 || color[0]!='#' || !uint.TryParse(color.AsSpan(1),System.Globalization.NumberStyles.HexNumber,null,out _)) throw new ArgumentException("请输入 #RRGGBB 格式的颜色。");
    LauncherSettings.Save(data,LauncherSettings.Load(data) with { Accent=color,BackgroundOpacity=shade.Value });
    ApplyAccent(color);Scenery.Opacity=shade.Value;Show("\u5916\u89c2","\u80cc\u666f\u56fe\u7247"); status.Text="已保存；重新进入页面后控件使用新主题色。";
   }
   catch(Exception ex) { status.Text="保存失败："+ex.Message; }
  },true));
 }
}
