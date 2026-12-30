using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
namespace DMLauncher;
public partial class MainWindow {
 ThemePreset? CurrentTheme {
  get {
   var settings=LauncherSettings.Active;
   var preset=ThemePresets.Find(settings.ThemePreset);
   if(preset is null)return null;
   var palette=BrandPalette.Find(settings.Accent);
   if(palette is null)return preset with{Accent=settings.Accent};
   return preset with{
    Accent=preset.Dark?palette.Highlight:palette.Primary,
    Surface=preset.Dark?palette.Ink:palette.Paper,
    Foreground=preset.Dark?palette.Paper:palette.Ink
   };
  }
 }
 static SolidColorBrush ThemeBrush(string hex,double opacity=1){var color=(Color)ColorConverter.ConvertFromString(hex);color.A=ThemePresets.Alpha(opacity);return new(color);}
 Brush PresetCardBrush(ThemePreset preset,double opacity)=>ThemeBrush(preset.Surface,opacity);
 Brush HomeCardBrush(bool dark,double opacity,Color? accent=null){
  if(CurrentTheme is { } preset)return PresetCardBrush(preset,opacity);
  var c=accent??((SolidColorBrush)blue).Color;
  byte Channel(byte v)=>(byte)Math.Round(dark?v*.75:v+(255-v)*.75);
  return new SolidColorBrush(Color.FromArgb(ThemePresets.Alpha(opacity),Channel(c.R),Channel(c.G),Channel(c.B)));
 }
 readonly Dictionary<(string,int),BitmapImage> themeImages=new();
 Brush PresetForeground=>ThemeBrush(CurrentTheme!.Foreground);
 ImageBrush PresetWallpaper(ThemePreset preset,int decode=1600){if(!themeImages.TryGetValue((preset.Id,decode),out var image)){image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=decode;image.UriSource=new Uri(System.IO.Path.Combine(assets,"themes",preset.File));image.EndInit();image.Freeze();themeImages[(preset.Id,decode)]=image;}return new(image){Stretch=Stretch.UniformToFill};}
 void AddThemeGallery(StackPanel body){
  var gallery=new WrapPanel();body.Children.Add(gallery);
  foreach(var preset in ThemePresets.All){
   var content=new StackPanel();
   try{content.Children.Add(new Border{Width=172,Height=92,CornerRadius=new CornerRadius(8),Background=PresetWallpaper(preset,360)});}catch(IOException){continue;}
   content.Children.Add(new TextBlock{Text=preset.Name+(CurrentTheme?.Id==preset.Id?"  ✓":""),FontSize=14,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,6,0,0)});
   content.Children.Add(new TextBlock{Text=$"{preset.Category} · {(preset.Dark?"深色":"浅色")} · 卡片 {preset.Opacity:P0}",FontSize=12,Margin=new Thickness(0,3,0,0)});
   var button=B(preset.Name,()=>PreviewThemePreset(preset));button.Content=content;button.Padding=new Thickness(8);button.Margin=new Thickness(0,0,10,10);button.Background=Brushes.White;
   System.Windows.Automation.AutomationProperties.SetAutomationId(button,"WallpaperPreset-"+preset.Id);gallery.Children.Add(button);
  }
 }
 void PreviewThemePreset(ThemePreset preset){
  var content=new Grid{Margin=new Thickness(22)};
  content.RowDefinitions.Add(new(){Height=GridLength.Auto});content.RowDefinitions.Add(new());content.RowDefinitions.Add(new(){Height=GridLength.Auto});
  content.Children.Add(T(preset.Name+" · "+preset.Category,22,true));
  var renderer=new HomeAppearancePreview(this);
  var image=new System.Windows.Controls.Image{Source=renderer.Render(preset.Apply(LauncherSettings.Load(data))),Stretch=Stretch.Uniform,Margin=new Thickness(0,6,0,14)};Grid.SetRow(image,1);content.Children.Add(image);
  var footer=new StackPanel();var hint=T($"卡片不透明度 {preset.Opacity:P0}，应用后可在“主题与颜色”调整。",13);hint.Margin=new Thickness(0,0,0,12);footer.Children.Add(hint);
  var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};Window? dialog=null;
  actions.Children.Add(B("取消",()=>dialog?.Close()));
  actions.Children.Add(B("应用此主题",()=>{try{
   _=PresetWallpaper(preset);
   var value=preset.Apply(LauncherSettings.Load(data));LauncherSettings.Save(data,value);ApplyAccent(value.Accent);LoadBackground();dialog?.Close();Show("启动");Status.Text="已应用主题："+preset.Name;
  }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){hint.Text="主题未应用："+ex.Message;}},true));
  foreach(Button button in actions.Children){button.Height=44;button.MinHeight=44;button.MinWidth=110;button.FontSize=16;button.FontWeight=FontWeights.SemiBold;button.Padding=new Thickness(20,9,20,9);button.Margin=new Thickness(10,0,0,0);}
  footer.Children.Add(actions);Grid.SetRow(footer,2);content.Children.Add(footer);
  var work=SystemParameters.WorkArea;
  dialog=new Window{Title="主题预览",Owner=this,Width=Math.Min(840,work.Width-40),Height=Math.Min(650,work.Height-40),MinWidth=Math.Min(440,work.Width-40),MinHeight=Math.Min(380,work.Height-40),WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.CanResize,FontFamily=FontFamily,Background=new SolidColorBrush(Color.FromRgb(242,248,255)),Content=content};
  dialog.Closed+=(_,_)=>renderer.Dispose();SizePopupControls(dialog,false);dialog.Show();
 }

 void ApplyPresetHome(DependencyObject node){

  if(CurrentTheme is not { } p)return;
  var ink=ThemeBrush(p.Foreground);
  if(node is TextBlock text){text.Foreground=ink;text.Opacity=1;}
  if(node is System.Windows.Shapes.Path path){if(path.Stroke!=null)path.Stroke=ink;}
  if(node is TextBox input){input.Background=ThemeBrush(p.Dark?"#0C1B2A":"#FFFFFF",p.Dark?.92:.94);input.Foreground=ink;input.CaretBrush=ink;input.BorderBrush=ThemeBrush(p.Accent,.65);}
  if(node is Button button){
   button.Foreground=ink;
   if(button.Background is SolidColorBrush bg&&bg.Color.A>0){button.Background=ThemeBrush("#FFFFFF",p.Dark?.08:.55);button.BorderBrush=ThemeBrush(p.Foreground,.3);}
  }
  foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())ApplyPresetHome(child);
 }
 void SetPresetPrimary(Button button){if(CurrentTheme is not { } p)return;button.Background=ThemeBrush(p.Accent,LauncherSettings.Active.HomeButtonOpacity);button.Foreground=ThemeBrush(p.ButtonText);button.BorderBrush=ThemeBrush(p.Accent);foreach(var child in LogicalDescendants(button).OfType<TextBlock>())child.Foreground=button.Foreground;}
 static IEnumerable<DependencyObject> LogicalDescendants(DependencyObject parent){foreach(var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>()){yield return child;foreach(var descendant in LogicalDescendants(child))yield return descendant;}}
}
