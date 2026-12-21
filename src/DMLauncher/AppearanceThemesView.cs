using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Media;
namespace DMLauncher;
public partial class MainWindow
{
 void PopulateAppearanceThemes(StackPanel body)
 {
  var saved=LauncherSettings.Load(data);
  var actualPreview=new HomeAppearancePreview(this);
  body.Children.Clear();
  var columns=new Grid{Margin=new Thickness(0)};columns.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});columns.ColumnDefinitions.Add(new(){Width=new GridLength(1.05,GridUnitType.Star)});var settings=new StackPanel();
  var companion=new CheckBox{Content="在首页显示我的角色",IsChecked=!saved.HideHomePet,Margin=new Thickness(0,6,0,10)};
  settings.Children.Add(companion);
  var physics=new CheckBox{Content="允许抛掷反弹",IsChecked=saved.AvatarPhysics};
  settings.Children.Add(physics);
  var recall=B("召回我的角色",()=>{
   try{
    foreach(int mode in new[]{0,1}){
     var path=AvatarFile(mode);
     if(System.IO.File.Exists(path))System.IO.File.Delete(path);
    }
    companion.IsChecked=true;
    LauncherSettings.Save(data,LauncherSettings.Load(data) with{HideHomePet=false});
    MessageBox.Show("已恢复当前主题下我的角色的默认位置、大小和朝向。");
   }catch(Exception ex)when(ex is System.IO.IOException or UnauthorizedAccessException){MessageBox.Show(ex.Message);}
  });
  settings.Children.Add(recall);
  var routine=new CheckBox{Content="按本地时间和主题安排角色活动",IsChecked=saved.AvatarRoutine};
  settings.Children.Add(routine);
  int[] intervals=[0,15,30,45,60];
  var reminders=new ComboBox{
   ItemsSource=intervals.Select(m=>m==0?"温馨提醒 · 关闭":$"温馨提醒 · 每 {m} 分钟").ToArray(),
   SelectedIndex=Array.IndexOf(intervals,intervals.Contains(saved.AvatarReminderMinutes)?saved.AvatarReminderMinutes:30),
   Margin=new Thickness(0,6,0,6),ToolTip="首页和桌面角色会在空闲时显示约 8 秒的无声气泡，天气提示不使用定位。"
  };
  AutomationProperties.SetName(reminders,"我的角色温馨提醒间隔");
  settings.Children.Add(reminders);
  var clips=new ComboBox{ItemsSource=AvatarClip.All.Values.ToArray(),DisplayMemberPath="Title",SelectedIndex=0,MinWidth=130};
  var previewAction=B("回首页预览动作",()=>{
   if(clips.SelectedItem is not AvatarClip chosen)return;
   nextPetAction=chosen.Name;Show("启动");
  });
  var actionRow=new WrapPanel();actionRow.Children.Add(clips);actionRow.Children.Add(previewAction);settings.Children.Add(actionRow);
  settings.Children.Add(JavaText("主题配色",20,true));var presets=new UniformGrid{Columns=4};settings.Children.Add(presets);
  var hex=new TextBox{Text=saved.Accent,Height=32,MaxLength=7};AutomationProperties.SetAutomationId(hex,"ThemeHexPreview");var colorRow=new DockPanel();var pickColor=B("◉",()=>OpenThemeColorPicker(hex));pickColor.Padding=new Thickness(8,2,8,2);pickColor.Margin=new Thickness(6,0,0,0);DockPanel.SetDock(pickColor,Dock.Right);colorRow.Children.Add(pickColor);colorRow.Children.Add(hex);settings.Children.Add(JavaText("自定义主题色",18,true));settings.Children.Add(new Viewbox{Child=BuildInlineThemeColorPicker(hex),Stretch=Stretch.Uniform,MaxHeight=280,HorizontalAlignment=HorizontalAlignment.Left});settings.Children.Add(new Expander{Header="颜色代码（高级）",Content=colorRow,Margin=new Thickness(0,8,0,8)});var effects=new StackPanel{Margin=new Thickness(0,18,0,0)};var opacity=new Slider{Minimum=0,Maximum=100,Value=saved.ThemeOpacity*100,TickFrequency=1,IsSnapToTickEnabled=true};AutomationProperties.SetAutomationId(opacity,"ThemeOpacity");var opacityLabel=JavaText("",12);effects.Children.Add(GlobalGameField("卡片不透明度",opacity,null,46));effects.Children.Add(opacityLabel);var buttonOpacity=new Slider{Minimum=0,Maximum=100,Value=saved.HomeButtonOpacity*100,TickFrequency=1,IsSnapToTickEnabled=true};AutomationProperties.SetAutomationId(buttonOpacity,"HomeButtonOpacity");var buttonOpacityLabel=JavaText("",12);effects.Children.Add(GlobalGameField("首页按钮不透明度",buttonOpacity,null,46));effects.Children.Add(buttonOpacityLabel);var mode=new ComboBox{ItemsSource=new[]{CurrentTheme?.Dark==true?"深色（跟随主题）":"浅色（跟随主题）"},SelectedIndex=0,IsEnabled=false,Height=32,Style=(Style)FindResource("PreviewCombo")};effects.Children.Add(GlobalGameField("界面模式",mode,null,46));effects.Children.Add(JavaText("界面效果",18,true));var glass=PreviewSwitch("玻璃效果",saved.GlassEffect);var animation=PreviewSwitch("动画效果",saved.InterfaceAnimation);AutomationProperties.SetAutomationId(animation,"ThemeAnimationPreview");var reduced=PreviewSwitch("减少动态效果",saved.ReducedMotion);AutomationProperties.SetAutomationId(reduced,"ThemeReducedMotion");foreach(var control in new[]{glass,animation,reduced}){control.Margin=new Thickness(0,3,0,3);effects.Children.Add(control);}var contrast=new ComboBox{ItemsSource=new[]{"自动增强","增强遮罩"},IsEnabled=CurrentTheme is null,SelectedIndex=saved.EnhancedContrast?1:0,Height=32,Style=(Style)FindResource("PreviewCombo")};effects.Children.Add(GlobalGameField("正文对比度",contrast,null,46));var error=JavaText("",12);error.Foreground=Brushes.DarkOrange;settings.Children.Add(error);var left=JavaPreviewPanel(settings,12);columns.Children.Add(left);
  var previewBody=new StackPanel();previewBody.Children.Add(JavaText("真实首页预览",20,true));previewBody.Children.Add(JavaText("按当前窗口比例和所选游戏生成，与实际首页共用界面。",12));
  var realPreview=new System.Windows.Controls.Image{Stretch=Stretch.Uniform};AutomationProperties.SetAutomationId(realPreview,"ActualHomePreview");realPreview.Unloaded+=(_,_)=>actualPreview.Dispose();
  previewBody.Children.Add(new Border{Child=realPreview,Margin=new Thickness(0,16,0,0),BorderBrush=new SolidColorBrush(Color.FromRgb(186,209,240)),BorderThickness=new Thickness(1)});
  var contentColor=new TextBox{Text=saved.ContentColor,MaxLength=7,Width=100};var cardColor=new TextBox{Text=saved.CardColor,MaxLength=7,Width=100};
  var contentOpacity=new Slider{Minimum=0,Maximum=100,Value=saved.ContentOpacity*100,Width=180};var cardOpacity=new Slider{Minimum=0,Maximum=100,Value=saved.CardOpacity*100,Width=180};
  settings.Children.Add(JavaText("内容区外观",18,true));
  foreach(var (label,field) in new[]{("大底色",contentColor),("卡片底色",cardColor)}){var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(field);row.Children.Add(B("选择颜色",()=>OpenThemeColorPicker(field)));settings.Children.Add(GlobalGameField(label,row,null,46));}
  settings.Children.Add(GlobalGameField("大底色不透明度",contentOpacity,null,46));settings.Children.Add(GlobalGameField("卡片不透明度",cardOpacity,null,46));
  var previewTabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,0)};
  var resourcePreview=new Border{Visibility=Visibility.Collapsed,Padding=new Thickness(18),CornerRadius=new CornerRadius(8),Margin=new Thickness(0,12,0,0)};
  var previewContent=new StackPanel();resourcePreview.Child=previewContent;previewContent.Children.Add(JavaText("搜索 Mod",17,true));
  var searchCard=new Border{Margin=new Thickness(0,12,0,8),Padding=new Thickness(12),CornerRadius=new CornerRadius(8),Child=JavaText("搜索资源关键词     游戏版本 · 加载器 · 标签 · 来源",12)};previewContent.Children.Add(searchCard);
  var sampleCards=new List<Border>{searchCard};foreach(var title in new[]{"Fabric API     ·     支持库","钠 | Sodium     ·     性能优化","Iris Shaders     ·     装饰"}){var sample=new Border{Padding=new Thickness(12),Margin=new Thickness(0,4,0,4),CornerRadius=new CornerRadius(8),Child=JavaText(title,13)};sampleCards.Add(sample);previewContent.Children.Add(sample);}
  var homeTab=B("首页",()=>{realPreview.Visibility=Visibility.Visible;resourcePreview.Visibility=Visibility.Collapsed;});var resourceTab=B("资源页",()=>{realPreview.Visibility=Visibility.Collapsed;resourcePreview.Visibility=Visibility.Visible;});previewTabs.Children.Add(homeTab);previewTabs.Children.Add(resourceTab);previewBody.Children.Insert(2,previewTabs);previewBody.Children.Add(resourcePreview);
  void RefreshSurfacePreview(){resourcePreview.Background=SurfaceBrush(contentColor.Text,contentOpacity.Value/100);foreach(var sample in sampleCards)sample.Background=SurfaceBrush(cardColor.Text,cardOpacity.Value/100);}
  contentColor.TextChanged+=(_,_)=>RefreshSurfacePreview();cardColor.TextChanged+=(_,_)=>RefreshSurfacePreview();contentOpacity.ValueChanged+=(_,_)=>RefreshSurfacePreview();cardOpacity.ValueChanged+=(_,_)=>RefreshSurfacePreview();RefreshSurfacePreview();
  var font=new ComboBox{ItemsSource=new[]{"90%","100%","110%","120%"},SelectedIndex=Math.Clamp((saved.FontPercent-90)/10,0,3),Height=34};
  previewBody.Children.Add(JavaText("软件字体大小",14,true));previewBody.Children.Add(font);
  previewBody.Children.Add(effects);
  var right=JavaPreviewPanel(previewBody,12);right.Margin=new Thickness(10,8,0,0);Grid.SetColumn(right,1);columns.Children.Add(right);body.Children.Add(columns);
  var palette=BrandPalette.All;var presetButtons=new List<Button>();var presetChecks=new List<Border>();
  var pendingPreview=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
  pendingPreview.Tick+=(_,_)=>{if(System.Windows.Input.Mouse.LeftButton==System.Windows.Input.MouseButtonState.Pressed)return;pendingPreview.Stop();Update();};
  realPreview.Unloaded+=(_,_)=>pendingPreview.Stop();
  void Update(){
   var value=hex.Text;
   if(value.Length!=7||value[0]!='#'||!uint.TryParse(value.AsSpan(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out _)){error.Text="请输入 #RRGGBB 格式的颜色，预览保留上次有效值。";return;}
   error.Text="";opacityLabel.Text=$"{opacity.Value:0}% (0% 完全透明, 100% 不透明)";buttonOpacityLabel.Text=$"{buttonOpacity.Value:0}%";
   if(System.Windows.Input.Mouse.LeftButton==System.Windows.Input.MouseButtonState.Pressed){pendingPreview.Stop();pendingPreview.Start();return;}
   try{realPreview.Source=actualPreview.Render(saved with{Accent=value,ThemeOpacity=opacity.Value/100,HomeButtonOpacity=buttonOpacity.Value/100,GlassEffect=glass.IsChecked==true});}
   catch(Exception ex) when(ex is System.IO.IOException or ArgumentException or InvalidOperationException){error.Text="预览暂不可用："+ex.Message;}
   for(var i=0;i<presetButtons.Count;i++){var selected=string.Equals(value,palette[i].Primary,StringComparison.OrdinalIgnoreCase);presetButtons[i].BorderBrush=selected?ThemeBrush(palette[i].Primary):Brushes.Transparent;presetChecks[i].Visibility=selected?Visibility.Visible:Visibility.Collapsed;}
  }

  foreach(var (name,start,end,ink,paper) in palette){var content=new StackPanel();var swatch=new Grid{Width=70,Height=34,Tag="ThemeColorSwatch"};swatch.Children.Add(new Border{CornerRadius=new CornerRadius(7),Background=new LinearGradientBrush(new GradientStopCollection{new(ThemeBrush(start).Color,0),new(ThemeBrush(start).Color,.72),new(ThemeBrush(end).Color,.72),new(ThemeBrush(end).Color,1)},0)});var check=new Border{Width=16,Height=16,CornerRadius=new CornerRadius(8),BorderBrush=Brushes.White,BorderThickness=new Thickness(1),Background=ThemeBrush(ink),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(2),Child=new TextBlock{Text="✓",Foreground=Brushes.White,FontSize=10,HorizontalAlignment=HorizontalAlignment.Center}};presetChecks.Add(check);swatch.Children.Add(check);content.Children.Add(swatch);content.Children.Add(new TextBlock{Text=name,FontSize=13,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,4,0,0)});var button=B(name,()=>hex.Text=start);button.ToolTip=$"{name}  {start}  /  {end}";button.Background=Brushes.Transparent;button.BorderThickness=new Thickness(2);button.Content=content;button.Padding=new Thickness(3);button.Margin=new Thickness(2);button.Height=70;AutomationProperties.SetAutomationId(button,"ThemePreset-"+name);AutomationProperties.SetName(button,name);presetButtons.Add(button);presets.Children.Add(button);}
  if(reduced.IsChecked==true){animation.IsChecked=false;animation.IsEnabled=false;}
  buttonOpacity.ValueChanged+=(_,_)=>Update();opacity.ValueChanged+=(_,_)=>Update();hex.TextChanged+=(_,_)=>Update();glass.Checked+=(_,_)=>Update();glass.Unchecked+=(_,_)=>Update();contrast.SelectionChanged+=(_,_)=>Update();reduced.Checked+=(_,_)=>{animation.IsChecked=false;animation.IsEnabled=false;};reduced.Unchecked+=(_,_)=>animation.IsEnabled=true;
  void Reset(LauncherOptions value){contentColor.Text=value.ContentColor;cardColor.Text=value.CardColor;contentOpacity.Value=value.ContentOpacity*100;cardOpacity.Value=value.CardOpacity*100;font.SelectedIndex=Math.Clamp((value.FontPercent-90)/10,0,3);buttonOpacity.Value=value.HomeButtonOpacity*100;hex.Text=value.Accent;opacity.Value=value.ThemeOpacity*100;glass.IsChecked=value.GlassEffect;reduced.IsChecked=value.ReducedMotion;animation.IsChecked=value.InterfaceAnimation&&!value.ReducedMotion;contrast.SelectedIndex=value.EnhancedContrast?1:0;Update();}
  Update();var footer=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,8,0,0)};
  footer.Children.Add(B("恢复默认",()=>Reset(new LauncherOptions())));footer.Children.Add(B("取消",()=>Reset(saved)));
  var save=B("保存并应用到首页",()=>
  {
   try
   {
    if(hex.Text.Length!=7||hex.Text[0]!='#'||!uint.TryParse(hex.Text.AsSpan(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out _))throw new ArgumentException("请输入 #RRGGBB 格式的颜色。");
    foreach(var color in new[]{contentColor.Text,cardColor.Text})if(color.Length!=7||color[0]!='#'||!uint.TryParse(color.AsSpan(1),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out _))throw new ArgumentException("底色请输入 #RRGGBB 格式。");
    var value=LauncherSettings.Load(data) with{AvatarReminderMinutes=intervals[Math.Max(0,reminders.SelectedIndex)],AvatarRoutine=routine.IsChecked==true,AvatarPhysics=physics.IsChecked==true,HideHomePet=companion.IsChecked!=true,ContentColor=contentColor.Text,CardColor=cardColor.Text,ContentOpacity=contentOpacity.Value/100,CardOpacity=cardOpacity.Value/100,FontPercent=90+font.SelectedIndex*10,HomeButtonOpacity=buttonOpacity.Value/100,ThemeOpacity=opacity.Value/100,Accent=hex.Text.Trim(),GlassEffect=glass.IsChecked==true,InterfaceAnimation=animation.IsChecked==true&&reduced.IsChecked!=true,ReducedMotion=reduced.IsChecked==true,EnhancedContrast=contrast.SelectedIndex==1};
    LauncherSettings.Save(data,value);ApplyAccent(value.Accent);saved=value;ApplyFontScale(value.FontPercent);
    if(!value.InterfaceAnimation||value.ReducedMotion)Surface.BeginAnimation(OpacityProperty,null);
    Show("启动");Status.Text="外观已保存并应用，下次启动继续使用。";
   }catch(Exception ex) when(ex is System.IO.IOException or System.IO.InvalidDataException or UnauthorizedAccessException or ArgumentException){error.Text="未保存："+ex.Message;}
  },true);footer.Children.Add(save);foreach(var button in footer.Children.OfType<Button>()){button.Height=42;button.MinHeight=42;button.FontSize=14;button.Padding=new Thickness(16,8,16,8);button.Margin=new Thickness(4,0,4,0);}SetWorkspaceFooter(footer);
 }
 StackPanel BuildInlineThemeColorPicker(TextBox target)
 {
  Color original;try{original=(Color)ColorConverter.ConvertFromString(target.Text);}catch{original=Color.FromRgb(22,119,255);}
  var panel=S();
  var image=new System.Windows.Controls.Image{Width=360,Height=200,Stretch=Stretch.Fill,Cursor=System.Windows.Input.Cursors.Cross};
  panel.Children.Add(T("在色盘上点击或拖动选色",14));panel.Children.Add(image);
  var brightness=new Slider{Minimum=0,Maximum=1,Value=Math.Max(original.R,Math.Max(original.G,original.B))/255d,Margin=new Thickness(0,12,0,8)};
  panel.Children.Add(T("明度",13));panel.Children.Add(brightness);
  var swatch=new Border{Height=40,CornerRadius=new CornerRadius(6)};panel.Children.Add(swatch);
  var label=T("",14,true);panel.Children.Add(label);
  double hue=0,saturation=0;var chosen=original;
  double max=Math.Max(original.R,Math.Max(original.G,original.B)),min=Math.Min(original.R,Math.Min(original.G,original.B)),delta=max-min;
  saturation=max==0?0:delta/max;
  if(delta>0){hue=max==original.R?60*((original.G-original.B)/delta%6):max==original.G?60*((original.B-original.R)/delta+2):60*((original.R-original.G)/delta+4);if(hue<0)hue+=360;}
  Color Hsv(double h,double sat,double value){double c=value*sat,x=c*(1-Math.Abs(h/60%2-1)),m=value-c;var rgb=h switch{<60=>(c,x,0d),<120=>(x,c,0d),<180=>(0d,c,x),<240=>(0d,x,c),<300=>(x,0d,c),_=>(c,0d,x)};return Color.FromRgb((byte)Math.Round((rgb.Item1+m)*255),(byte)Math.Round((rgb.Item2+m)*255),(byte)Math.Round((rgb.Item3+m)*255));}
  void Refresh(){chosen=Hsv(hue,saturation,brightness.Value);label.Text=$"#{chosen.R:X2}{chosen.G:X2}{chosen.B:X2}";swatch.Background=new SolidColorBrush(chosen);}
  void Render(){const int w=360,h=200;var bytes=new byte[w*h*4];for(int y=0;y<h;y++)for(int x=0;x<w;x++){var color=Hsv(x*359d/(w-1),1-y/(h-1d),brightness.Value);var i=(y*w+x)*4;bytes[i]=color.B;bytes[i+1]=color.G;bytes[i+2]=color.R;bytes[i+3]=255;}image.Source=System.Windows.Media.Imaging.BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,bytes,w*4);Refresh();}
  void Pick(System.Windows.Input.MouseEventArgs e){var point=e.GetPosition(image);hue=Math.Clamp(point.X/image.ActualWidth,0,1)*359;saturation=1-Math.Clamp(point.Y/image.ActualHeight,0,1);Refresh();}
  image.MouseLeftButtonDown+=(_,e)=>{image.CaptureMouse();Pick(e);};image.MouseMove+=(_,e)=>{if(image.IsMouseCaptured)Pick(e);};image.MouseLeftButtonUp+=(_,_)=>image.ReleaseMouseCapture();
  brightness.ValueChanged+=(_,_)=>Render();Render();
  panel.Children.Add(B("使用此颜色",()=>target.Text=label.Text,true));return panel;
 }
 void OpenThemeColorPicker(TextBox target)
 {
  Color original;try{original=(Color)ColorConverter.ConvertFromString(target.Text);}catch{original=Color.FromRgb(22,119,255);}
  var panel=S();
  var image=new System.Windows.Controls.Image{Width=360,Height=200,Stretch=Stretch.Fill,Cursor=System.Windows.Input.Cursors.Cross};
  panel.Children.Add(T("在色盘上点击或拖动选色",14));panel.Children.Add(image);
  var brightness=new Slider{Minimum=0,Maximum=1,Value=Math.Max(original.R,Math.Max(original.G,original.B))/255d,Margin=new Thickness(0,12,0,8)};
  panel.Children.Add(T("明度",13));panel.Children.Add(brightness);
  var swatch=new Border{Height=40,CornerRadius=new CornerRadius(6)};panel.Children.Add(swatch);
  var label=T("",14,true);panel.Children.Add(label);
  double hue=0,saturation=0;var chosen=original;
  double max=Math.Max(original.R,Math.Max(original.G,original.B)),min=Math.Min(original.R,Math.Min(original.G,original.B)),delta=max-min;
  saturation=max==0?0:delta/max;
  if(delta>0){hue=max==original.R?60*((original.G-original.B)/delta%6):max==original.G?60*((original.B-original.R)/delta+2):60*((original.R-original.G)/delta+4);if(hue<0)hue+=360;}
  Color Hsv(double h,double sat,double value){double c=value*sat,x=c*(1-Math.Abs(h/60%2-1)),m=value-c;var rgb=h switch{<60=>(c,x,0d),<120=>(x,c,0d),<180=>(0d,c,x),<240=>(0d,x,c),<300=>(x,0d,c),_=>(c,0d,x)};return Color.FromRgb((byte)Math.Round((rgb.Item1+m)*255),(byte)Math.Round((rgb.Item2+m)*255),(byte)Math.Round((rgb.Item3+m)*255));}
  void Refresh(){chosen=Hsv(hue,saturation,brightness.Value);label.Text=$"#{chosen.R:X2}{chosen.G:X2}{chosen.B:X2}";swatch.Background=new SolidColorBrush(chosen);}
  void Render(){const int w=360,h=200;var bytes=new byte[w*h*4];for(int y=0;y<h;y++)for(int x=0;x<w;x++){var color=Hsv(x*359d/(w-1),1-y/(h-1d),brightness.Value);var i=(y*w+x)*4;bytes[i]=color.B;bytes[i+1]=color.G;bytes[i+2]=color.R;bytes[i+3]=255;}image.Source=System.Windows.Media.Imaging.BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,bytes,w*4);Refresh();}
  void Pick(System.Windows.Input.MouseEventArgs e){var point=e.GetPosition(image);hue=Math.Clamp(point.X/image.ActualWidth,0,1)*359;saturation=1-Math.Clamp(point.Y/image.ActualHeight,0,1);Refresh();}
  image.MouseLeftButtonDown+=(_,e)=>{image.CaptureMouse();Pick(e);};image.MouseMove+=(_,e)=>{if(image.IsMouseCaptured)Pick(e);};image.MouseLeftButtonUp+=(_,_)=>image.ReleaseMouseCapture();
  brightness.ValueChanged+=(_,_)=>Render();Render();
  Window? picker=null;panel.Children.Add(B("使用此颜色",()=>{target.Text=label.Text;picker?.Close();},true));picker=Dialog("自定义主题色",panel);
 }

}
