using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace DMLauncher;

public partial class MainWindow
{
 CarouselSettings? savedCarousel;
 CarouselSettings? carouselDraft;
 string carouselFeedback = "";
 string CarouselPath => Path.Combine(data, "home-carousel.json");

 CarouselSettings SavedCarousel()
 {
  if (savedCarousel is not null) return savedCarousel;
  try { return savedCarousel = LocalCarouselStore.Load(CarouselPath); }
  catch (Exception ex) when (IsCarouselFileError(ex))
  {
   carouselFeedback = "本机轮播读取失败，首页已使用静态背景。";
   return savedCarousel = CarouselSettings.Empty;
  }
 }

 static bool IsCarouselFileError(Exception ex) => ex is IOException or UnauthorizedAccessException
  or FileFormatException or InvalidDataException or NotSupportedException or JsonException or ArgumentException
  or System.Runtime.InteropServices.COMException;

 void ImportCarouselFiles(string[] paths)
 {
  var draft = carouselDraft ?? SavedCarousel();
  var remaining = LocalCarouselStore.Capacity - draft.Slides.Length;
  if (paths.Length > remaining)
  {
   carouselFeedback = $"还可添加 {remaining} 张，本次选择了 {paths.Length} 张，请减少后重试。";
   return;
  }
  var slides = draft.Slides.ToList();
  var errors = new List<string>();
  foreach (var path in paths)
  {
   try { slides.Add(LocalCarouselStore.Import(path)); }
   catch (Exception ex) when (IsCarouselFileError(ex))
   {
    var reason = ex is InvalidDataException ? ex.Message : "图片无法读取或解码。";
    errors.Add(Path.GetFileName(path) + "：" + reason);
   }
  }
  carouselDraft = draft with { Slides = slides.ToArray() };
  carouselFeedback = $"已添加 {slides.Count - draft.Slides.Length} 张到草稿。" + (errors.Count == 0 ? "" : "\n" + string.Join("\n", errors));
 }

 void PopulateCarouselManagement(StackPanel panel)
 {
  if (carouselDraft is null)
  {
   var saved = SavedCarousel();
   carouselDraft = saved with { Slides = saved.Slides.ToArray() };
  }
  var slides = carouselDraft.Slides;
  var header = panel.Children.OfType<TextBlock>().Last();
  header.Text = "首页轮播管理";
  const string dragFormat = "DMLauncher.CarouselRow";

  void Refresh() => Show("外观", "首页轮播");
  void Move(int from, int to)
  {
   if (from == to || from < 0 || to < 0 || from >= slides.Length || to >= slides.Length) return;
   var ordered = slides.ToList();
   ordered.RemoveAt(from);
   ordered.Insert(to, slides[from]);
   carouselDraft = carouselDraft! with { Slides = ordered.ToArray() };
   carouselFeedback = "已调整草稿顺序。";
   Refresh();
  }
  Button ActionButton(string id, string title, Action action, bool primary = false)
  {
   var button = B(title, action, primary);
   button.Height = 30;
   button.MinHeight = 30;
   button.Margin = new Thickness(4, 0, 0, 0);
   button.Padding = new Thickness(8, 2, 8, 2);
   AutomationProperties.SetAutomationId(button, id);
   return button;
  }

  var toolbar = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
  var actions = new StackPanel { Orientation = Orientation.Horizontal };
  DockPanel.SetDock(actions, Dock.Right);
  toolbar.Children.Add(actions);
  var add = ActionButton("CarouselAdd", "添加本机图片", () =>
  {
   var picker = new OpenFileDialog { Title = "选择轮播图片", Multiselect = true, Filter = "PNG 和 JPEG 图片|*.png;*.jpg;*.jpeg" };
   if (picker.ShowDialog(this) != true) return;
   ImportCarouselFiles(picker.FileNames);
   Refresh();
  });
  add.IsEnabled = slides.Length < LocalCarouselStore.Capacity;
  actions.Children.Add(add);
  var samplePreview = slides.Length == 0 && SavedCarousel().Slides.Length == 0;
  actions.Children.Add(ActionButton("CarouselPreview", samplePreview ? "预览示例" : "预览轮播", () =>
  {
   try { OpenCarouselPreview(carouselDraft!, samplePreview); }
   catch (Exception ex) when (IsCarouselFileError(ex)) { carouselFeedback = "示例图片读取失败。"; Refresh(); }
  }));
  if (carouselPreview is not null)
   actions.Children.Add(ActionButton("CarouselExit", "结束预览", () => { carouselPreview = null; Show("启动"); }));
  var count = T($"已添加 {slides.Length} / {LocalCarouselStore.Capacity} 张" + (add.IsEnabled ? "" : "  ·  已达上限"), 15, true);
  count.Margin = new Thickness(8, 0, 4, 0);
  count.VerticalAlignment = VerticalAlignment.Center;
  toolbar.Children.Add(count);
  panel.Children.Add(toolbar);

  var table = S();
  var tableHeader = CarouselRow();
  AddLabel(tableHeader, "#", 0);
  AddLabel(tableHeader, "缩略图", 2);
  AddLabel(tableHeader, "标题", 3);
  AddLabel(tableHeader, "启用", 4);
  AddLabel(tableHeader, "跳转目标", 5);
  AddLabel(tableHeader, "操作", 6);
  table.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(220, 232, 250)), Child = tableHeader });
  var rows = S();
  if (slides.Length == 0)
  {
   var empty = T("还没有轮播图片。添加 PNG 或 JPEG 后，可以调整顺序并预览。", 14);
   empty.Margin = new Thickness(12, 22, 12, 22);
   rows.Children.Add(empty);
  }
  for (var i = 0; i < slides.Length; i++)
  {
   var index = i;
   var slide = slides[index];
   var row = CarouselRow();
   AddLabel(row, $"{index + 1}", 0);
   var grip = new TextBlock { Text = "⠿", FontSize = 18, Cursor = Cursors.SizeNS, VerticalAlignment = VerticalAlignment.Center, ToolTip = "拖动调整顺序" };
   Point? dragStart = null;
   grip.MouseLeftButtonDown += (_, e) => dragStart = e.GetPosition(grip);
   grip.MouseLeave += (_, _) => dragStart = null;
   grip.MouseMove += (_, e) =>
   {
    if (e.LeftButton != MouseButtonState.Pressed) { dragStart = null; return; }
    if (dragStart is not Point origin || Math.Abs(e.GetPosition(grip).Y - origin.Y) < SystemParameters.MinimumVerticalDragDistance) return;
    dragStart = null;
    DragDrop.DoDragDrop(grip, new DataObject(dragFormat, index), DragDropEffects.Move);
   };
   Grid.SetColumn(grip, 1);
   row.Children.Add(grip);
   row.AllowDrop = true;
   row.Drop += (_, e) =>
   {
    if (e.Data.GetData(dragFormat) is int from) { Move(from, index); e.Handled = true; }
   };
   var thumb = new Border
   {
    Height = 26, Margin = new Thickness(2, 2, 10, 2), CornerRadius = new CornerRadius(5),
    Background = new ImageBrush(slide.Image) { Stretch = Stretch.UniformToFill }
   };
   Grid.SetColumn(thumb, 2);
   row.Children.Add(thumb);
   var title = new TextBox { Text = slide.Title, MaxLength = 80, FontSize = 13, Margin = new Thickness(0, 2, 8, 2), Padding = new Thickness(5, 1, 5, 1), Height = 27 };
   AutomationProperties.SetName(title, $"第 {index + 1} 张图片标题");
   title.TextChanged += (_, _) => slides[index] = slides[index] with { Title = title.Text };
   var titleCell = new DockPanel();
   if (slide.IsAd)
   {
    var badge = new Border
    {
     Background = Brushes.PeachPuff, CornerRadius = new CornerRadius(6), Padding = new Thickness(4, 1, 4, 1),
     Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
     Child = new TextBlock { Text = "广告", Foreground = Brushes.DarkRed, FontSize = 11 }
    };
    DockPanel.SetDock(badge, Dock.Right);
    titleCell.Children.Add(badge);
   }
   titleCell.Children.Add(title);
   Grid.SetColumn(titleCell, 3);
   row.Children.Add(titleCell);
   var enabled = new CheckBox { IsChecked = slide.Enabled, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
   AutomationProperties.SetAutomationId(enabled, $"CarouselEnabled{index}");
   AutomationProperties.SetName(enabled, $"启用第 {index + 1} 张图片");
   enabled.Checked += (_, _) => slides[index] = slides[index] with { Enabled = true };
   enabled.Unchecked += (_, _) => slides[index] = slides[index] with { Enabled = false };
   Grid.SetColumn(enabled, 4);
   row.Children.Add(enabled);
   AddLabel(row, CarouselTargetLabel(slide), 5);
   var rowActions = new StackPanel { Orientation = Orientation.Horizontal };
   var up = ActionButton($"CarouselUp{index}", "↑", () => Move(index, index - 1));
   var down = ActionButton($"CarouselDown{index}", "↓", () => Move(index, index + 1));
   AutomationProperties.SetName(up, $"上移第 {index + 1} 张图片");
   AutomationProperties.SetName(down, $"下移第 {index + 1} 张图片");
   up.IsEnabled = index > 0;
   down.IsEnabled = index < slides.Length - 1;
   rowActions.Children.Add(up);
   rowActions.Children.Add(down);
   rowActions.Children.Add(ActionButton($"CarouselEdit{index}", "编辑", () => PopulateCarouselItemEditor(panel, index)));
   var delete = ActionButton($"CarouselDelete{index}", "删除", () =>
   {
    carouselDraft = carouselDraft! with { Slides = slides.Where((_, position) => position != index).ToArray() };
    carouselFeedback = "已从草稿移除图片。";
    Refresh();
   });
   delete.Foreground = new SolidColorBrush(Color.FromRgb(167, 40, 38));
   rowActions.Children.Add(delete);
   Grid.SetColumn(rowActions, 6);
   row.Children.Add(rowActions);
   rows.Children.Add(new Border { Child = row, BorderBrush = new SolidColorBrush(Color.FromRgb(211, 224, 246)), BorderThickness = new Thickness(0, 0, 0, 1) });
  }
  table.Children.Add(new ScrollViewer { Content = rows, MaxHeight = 342, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
  panel.Children.Add(new Border { Child = table, BorderBrush = new SolidColorBrush(Color.FromRgb(192, 211, 241)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), ClipToBounds = true });

  var options = new WrapPanel { Margin = new Thickness(8, 9, 0, 7) };
  var auto = new CheckBox { Content = "自动播放", IsChecked = carouselDraft.Autoplay, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
  options.Children.Add(auto);
  var intervalLabel = T("切换间隔", 13);
  intervalLabel.Margin = new Thickness(0, 0, 5, 0);
  intervalLabel.VerticalAlignment = VerticalAlignment.Center;
  options.Children.Add(intervalLabel);
  var interval = new ComboBox { ItemsSource = new[] { 3, 6, 10, 15 }, SelectedItem = carouselDraft.Interval, ItemStringFormat = "{0} 秒", Width = 83, Margin = new Thickness(0, 0, 16, 0), ToolTip = "切换间隔（秒）" };
  interval.IsEnabled = auto.IsChecked == true;
  options.Children.Add(interval);
  var thumbnails = new CheckBox { Content = "显示缩略图", IsChecked = carouselDraft.Thumbnails, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
  options.Children.Add(thumbnails);
  var hint = T("0 张使用静态背景，1 张时停止自动切换。", 12);
  hint.Margin = new Thickness(0);
  hint.VerticalAlignment = VerticalAlignment.Center;
  options.Children.Add(hint);
  panel.Children.Add(options);
  void UpdateAutoplay()
  {
   interval.IsEnabled = auto.IsChecked == true;
   carouselDraft = carouselDraft! with { Autoplay = interval.IsEnabled };
  }
  auto.Checked += (_, _) => UpdateAutoplay();
  auto.Unchecked += (_, _) => UpdateAutoplay();
  interval.SelectionChanged += (_, _) =>
  {
   if (interval.SelectedItem is int seconds) carouselDraft = carouselDraft! with { Interval = seconds };
  };
  void UpdateThumbnails() => carouselDraft = carouselDraft! with { Thumbnails = thumbnails.IsChecked == true };
  thumbnails.Checked += (_, _) => UpdateThumbnails();
  thumbnails.Unchecked += (_, _) => UpdateThumbnails();

  var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
  var feedback = T(carouselFeedback, 12);
  feedback.Margin = new Thickness(8, 0, 8, 4);
  panel.Children.Add(feedback);
  footer.Children.Add(ActionButton("CarouselCancel", "取消", () =>
  {
   carouselDraft = null;
   carouselPreview = null;
   carouselFeedback = "已放弃草稿。";
   Refresh();
  }));
  footer.Children.Add(ActionButton("CarouselSave", "保存轮播", () =>
  {
   try
   {
    var snapshot = carouselDraft! with { Slides = slides.Select(slide => slide with { Title = slide.Title.Trim() }).ToArray() };
    LocalCarouselStore.Save(CarouselPath, snapshot);
    savedCarousel = snapshot;
    carouselDraft = null;
    carouselPreview = null;
    carouselFeedback = "轮播已保存到本机。";
    Refresh();
   }
   catch (Exception ex) when (IsCarouselFileError(ex))
   {
    feedback.Text = ex is InvalidDataException ? ex.Message : "保存失败，已保留上次设置和本次草稿。";
   }
  }, true));
  panel.Children.Add(footer);
 }

 static Grid CarouselRow()
 {
  var row = new Grid { MinHeight = 32, Background = Brushes.Transparent, Margin = new Thickness(7, 0, 0, 0) };
  foreach (var width in new[] { 25, 23, 126, 0, 48, 76, 166 })
   row.ColumnDefinitions.Add(new() { Width = width == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(width) });
  return row;
 }

 static void AddLabel(Grid row, string text, int column)
 {
  var label = new TextBlock { Text = text, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };
  Grid.SetColumn(label, column);
  row.Children.Add(label);
 }
}
