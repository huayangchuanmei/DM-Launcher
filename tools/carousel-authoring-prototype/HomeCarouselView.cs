using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DMLauncher;

public partial class MainWindow
{
 sealed record CarouselPreviewSlide(string Title, string Category, Rect Crop, bool IsAd = false);

 static readonly CarouselPreviewSlide[] CarouselPreviewSlides =
 [
  new("让雪原更有层次", "光影推荐", new Rect(0, 0, 1, 1)),
  new("极光观测", "场景推荐", new Rect(.31, 0, .66, .49)),
  new("山谷探索", "地图推荐", new Rect(.36, .16, .60, .58)),
  new("雪原基地", "建筑推荐", new Rect(0, .27, .50, .53)),
  new("冬夜营地", "广告", new Rect(.51, .40, .47, .46), true)
 ];

 CarouselSettings? carouselPreview;
 bool carouselPreviewIsSample;

 void OpenCarouselPreview(CarouselSettings settings, bool sample)
 {
  if (sample)
  {
   var image = LocalCarouselStore.Import(Path.Combine(assets, "arctic.png")).Image;
   settings = new(CarouselPreviewSlides.Select(slide => new CarouselSlide(slide.Title, [], IsAd: slide.IsAd)
   {
    Image = image, Crop = slide.Crop
   }).ToArray());
  }
  carouselPreviewIsSample = sample;
  carouselPreview = settings with { Slides = settings.Slides.ToArray() };
  Show("启动");
 }

 void AddHomeCarousel(Grid host, FrameworkElement hero, int row = 0)
 {
  var settings = carouselPreview ?? SavedCarousel();
  var slides = settings.Slides.Where(slide => slide.Enabled).ToArray();
  if (slides.Length == 0) return;
  hero.Visibility = Visibility.Collapsed;
  var carousel = CreateHomeCarousel(settings, slides, carouselPreview is not null);
  Grid.SetRow(carousel, row);
  host.Children.Add(carousel);
 }

 Grid CreateHomeCarousel(CarouselSettings settings, CarouselSlide[] slides, bool preview)
 {
  var area = new Grid { Margin = new Thickness(-24, 0, -24, 8) };
  var sceneBase = new Border { Background = new SolidColorBrush(Color.FromRgb(25, 48, 81)), IsHitTestVisible = false };
  area.Children.Add(sceneBase);
  var scene = new Border { IsHitTestVisible = false };
  area.Children.Add(scene);
  area.Children.Add(new Border
  {
   IsHitTestVisible = false,
   Background = new LinearGradientBrush(new GradientStopCollection
   {
    new(Color.FromArgb(170, 10, 32, 69), 0),
    new(Colors.Transparent, .44),
    new(Color.FromArgb(230, 15, 48, 93), 1)
   }, new Point(.2, 0), new Point(.4, 1))
  });
  var imageTarget = new Button
  {
   Opacity = 0, Margin = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand,
   Focusable = false, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent
  };
  area.Children.Add(imageTarget);
  var caption = S();
  caption.Margin = new Thickness(36, 17, 24, 0);
  caption.VerticalAlignment = VerticalAlignment.Top;
  var category = T("", 15, true);
  category.Foreground = new SolidColorBrush(Color.FromRgb(113, 229, 255));
  category.Margin = new Thickness(0, 0, 0, 4);
  caption.Children.Add(category);
  var title = T("", 34, true);
  title.Foreground = Brushes.White;
  title.FontFamily = new FontFamily("SimSun");
  title.Margin = new Thickness(0);
  title.TextWrapping = TextWrapping.NoWrap;
  title.TextTrimming = TextTrimming.CharacterEllipsis;
  caption.Children.Add(title);
  var openTarget = B("查看详情 ›", () => {});
  openTarget.HorizontalAlignment = HorizontalAlignment.Left;
  openTarget.Foreground = Brushes.White;
  openTarget.Background = new SolidColorBrush(Color.FromArgb(205, 17, 47, 88));
  AutomationProperties.SetAutomationId(openTarget, "CarouselOpenTarget");
  caption.Children.Add(openTarget);
  area.Children.Add(caption);

  var controls = new DockPanel
  {
   LastChildFill = true,
   Margin = new Thickness(36, 0, 36, 8),
   MaxWidth = 1320,
   VerticalAlignment = VerticalAlignment.Bottom
  };
  area.Children.Add(controls);
  var images = slides.Select(CarouselImageBrush).ToArray();
  var position = T("", 13);
  position.Foreground = Brushes.White;
  position.VerticalAlignment = VerticalAlignment.Center;
  position.Margin = new Thickness(4, 0, 10, 0);
  AutomationProperties.SetAutomationId(position, "CarouselPosition");
  var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(settings.Interval) };
  var canAutoplay = slides.Length > 1 && settings.Autoplay;
  var current = 0;
  openTarget.Click += (_, _) => OpenCarouselTarget(slides[current]);
  imageTarget.Click += (_, _) => OpenCarouselTarget(slides[current]);
  var paused = false;
  var thumbnails = new List<Button>();
  var outline = new SolidColorBrush(Color.FromArgb(175, 211, 233, 255));

  Button Control(string id, string label, string content, Action action)
  {
   var button = B(content, action);
   button.Margin = new Thickness(4, 0, 4, 0);
   button.Padding = new Thickness(8, 2, 8, 2);
   button.Height = 32;
   button.MinHeight = 32;
   button.VerticalAlignment = VerticalAlignment.Center;
   button.Background = new SolidColorBrush(Color.FromArgb(215, 17, 47, 88));
   button.Foreground = Brushes.White;
   button.BorderBrush = outline;
   button.ToolTip = label;
   AutomationProperties.SetAutomationId(button, id);
   AutomationProperties.SetName(button, label);
   return button;
  }

  void Select(int index, bool reveal)
  {
   current = (index + images.Length) % images.Length;
   var slide = slides[current];
   scene.Background = images[current];
   sceneBase.Visibility = slide.FitEntireImage ? Visibility.Visible : Visibility.Collapsed;
   category.Text = carouselPreviewIsSample && preview
    ? CarouselPreviewSlides[current].Category + " · 示例"
    : (slide.IsAd ? "广告" : "本机推荐") + (preview ? " · 草稿预览" : "");
   title.Text = slide.Title;
   openTarget.Visibility = slide.ClickAction == CarouselClickAction.None ? Visibility.Collapsed : Visibility.Visible;
   openTarget.ToolTip = LocalCarouselStore.TryWebAddress(slide.Url, out var address) ? address.IdnHost : slide.Resource?.Name;
   imageTarget.Visibility = openTarget.Visibility;
   imageTarget.ToolTip = openTarget.ToolTip;
   position.Text = $"{current + 1} / {images.Length}";
   for (var i = 0; i < thumbnails.Count; i++)
    thumbnails[i].BorderBrush = i == current ? Brushes.DeepSkyBlue : outline;
   if (reveal && settings.Thumbnails) thumbnails[current].BringIntoView();
   timer.Stop();
   if (canAutoplay && !paused && area.IsLoaded && SystemParameters.ClientAreaAnimation) timer.Start();
  }

  var previous = Control("CarouselPrevious", "上一张", "❮", () => Select(current - 1, true));
  previous.Visibility = slides.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
  DockPanel.SetDock(previous, Dock.Left);
  controls.Children.Add(previous);
  var trailing = new StackPanel { Orientation = Orientation.Horizontal };
  DockPanel.SetDock(trailing, Dock.Right);
  controls.Children.Add(trailing);
  var next = Control("CarouselNext", "下一张", "❯", () => Select(current + 1, true));
  next.Visibility = previous.Visibility;
  trailing.Children.Add(next);
  Button? pause = null;
  pause = Control("CarouselPause", "暂停轮播", "Ⅱ", () =>
  {
   paused = !paused;
   var label = paused ? "继续轮播" : "暂停轮播";
   pause!.Content = paused ? "▶" : "Ⅱ";
   pause.ToolTip = label;
   AutomationProperties.SetName(pause, label);
   Select(current, false);
  });
  pause.IsEnabled = SystemParameters.ClientAreaAnimation;
  pause.Visibility = canAutoplay ? Visibility.Visible : Visibility.Collapsed;
  if (!pause.IsEnabled) ToolTipService.SetToolTip(pause, "系统已关闭动画效果");
  trailing.Children.Add(pause);
  if (slides.Length > 1) trailing.Children.Add(position);
  trailing.Children.Add(Control("CarouselManage", "管理轮播", "管理轮播 ›", () => Show("外观", "首页轮播")));

  var strip = new StackPanel { Orientation = Orientation.Horizontal };
  for (var i = 0; i < images.Length; i++)
  {
   var index = i;
   var slide = slides[index];
   var thumb = Control($"CarouselSlide{index}", (slide.IsAd ? "广告 · " : "") + slide.Title, "", () => Select(index, true));
   thumb.Width = 130;
   thumb.Height = 56;
   thumb.Padding = new Thickness(0);
   thumb.Background = images[index];
   if (slide.IsAd)
   {
    thumb.Content = new Border
    {
     Width = 86, Height = 50,
     Child = new Border
     {
      VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Right,
      Background = Brushes.SaddleBrown, Padding = new Thickness(5, 1, 5, 1),
      CornerRadius = new CornerRadius(8), Child = new TextBlock { Text = "广告", Foreground = Brushes.White, FontSize = 11 }
     }
    };
   }
   thumbnails.Add(thumb);
   strip.Children.Add(thumb);
  }
  var scroll = new ScrollViewer
  {
   Content = strip, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
   VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false
  };
  scroll.SizeChanged += (_, e) =>
  {
   var width = Math.Max(100, Math.Floor(e.NewSize.Width / thumbnails.Count) - 9);
   foreach (var thumb in thumbnails) thumb.Width = width;
  };
  if (settings.Thumbnails) controls.Children.Add(scroll);
  else controls.Children.Add(new Border());
  timer.Tick += (_, _) =>
  {
   if (IsActive && !area.IsMouseOver && !area.IsKeyboardFocusWithin && SystemParameters.ClientAreaAnimation)
    Select(current + 1, true);
  };
  area.Loaded += (_, _) => Select(current, false);
  area.Unloaded += (_, _) => timer.Stop();
  Select(0, false);
  return area;
 }
}
