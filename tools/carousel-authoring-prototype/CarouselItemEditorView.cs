using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace DMLauncher;

public partial class MainWindow
{
 static string CarouselTargetLabel(CarouselSlide slide) => slide.ClickAction switch
 {
  CarouselClickAction.Resource => "资源详情",
  CarouselClickAction.External => "外部网页",
  _ => "无链接"
 };

 static ImageBrush CarouselImageBrush(CarouselSlide slide) => new(slide.Image)
 {
  Viewbox = slide.Crop, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox,
  Stretch = slide.FitEntireImage ? Stretch.Uniform : Stretch.UniformToFill
 };

 void PopulateCarouselItemEditor(StackPanel panel, int index)
 {
  var item = carouselDraft!.Slides[index];
  var resources = new List<CarouselResource>();
  if (library?.Selected is { } instance)
  {
   try { resources.AddRange(ReadCarouselResources(instance)); }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
  }
  if (item.Resource is { } existing && !resources.Contains(existing)) resources.Add(existing);

  panel.Children.Clear();
  panel.Children.Add(T($"外观 / 首页轮播 / 第 {index + 1} 张", 12));
  panel.Children.Add(T("编辑轮播图片", 28, true));
  var columns = new Grid();
  columns.ColumnDefinitions.Add(new());
  columns.ColumnDefinitions.Add(new() { Width = new GridLength(12) });
  columns.ColumnDefinitions.Add(new());
  var visual = S();
  var picture = new Grid { Height = 275, Background = new SolidColorBrush(Color.FromRgb(25, 48, 81)) };
  var adBadge = new Border
  {
   HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
   Background = Brushes.PeachPuff, CornerRadius = new CornerRadius(8), Margin = new Thickness(10),
   Padding = new Thickness(12, 4, 12, 4), Child = new TextBlock { Text = "广告", FontWeight = FontWeights.SemiBold, Foreground = Brushes.DarkRed }
  };
  var photo = new Border();
  AutomationProperties.SetAutomationId(photo, "CarouselPhotoPreview");
  picture.Children.Add(photo);
  picture.Children.Add(adBadge);
  visual.Children.Add(new Border { Child = picture, CornerRadius = new CornerRadius(8), ClipToBounds = true });

  var fit = Choice("CarouselFit", ["居中裁切", "完整适应"], item.FitEntireImage ? 1 : 0);
  var imageOptions = new Grid { Margin = new Thickness(0, 9, 0, 0) };
  imageOptions.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
  imageOptions.ColumnDefinitions.Add(new());
  visual.Children.Add(imageOptions);
  var fields = S();
  var name = new TextBox { Text = item.Title, MaxLength = 80, Height = 34 };
  AutomationProperties.SetAutomationId(name, "CarouselItemTitle");
  AutomationProperties.SetName(name, "轮播图片标题");
  var type = Choice("CarouselContentType", ["推荐", "广告"], item.IsAd ? 1 : 0);
  var action = Choice("CarouselClickAction", ["不跳转", "资源详情", "外部网页"], (int)item.ClickAction);
  var url = new TextBox { Text = item.Url ?? "", MaxLength = 2048, Height = 34 };
  AutomationProperties.SetAutomationId(url, "CarouselUrl");
  AutomationProperties.SetName(url, "外部网页链接");
  var resource = new ComboBox
  {
   ItemsSource = resources.Select(entry => new
   {
    Resource = entry,
    Label = entry.Category + " / " + (entry.World is null ? "" : entry.World + " / ") + entry.Name
   }).ToArray(),
   DisplayMemberPath = "Label", SelectedValuePath = "Resource", SelectedValue = item.Resource,
   Style = (Style)FindResource("PreviewCombo")
  };
  AutomationProperties.SetAutomationId(resource, "CarouselResource");
  AutomationProperties.SetName(resource, "本机资源");
  var target = S();
  var web = S();
  var linkBar = new DockPanel();
  var clear = B("清除链接", () => { url.Clear(); action.SelectedIndex = 0; });
  clear.Margin = new Thickness(0);
  clear.Height = 25; clear.MinHeight = 25; clear.Padding = new Thickness(8, 0, 8, 0);
  AutomationProperties.SetAutomationId(clear, "CarouselClearUrl");
  DockPanel.SetDock(clear, Dock.Right);
  linkBar.Children.Add(clear);
  linkBar.Children.Add(T("链接", 13, true));
  web.Children.Add(linkBar);
  web.Children.Add(url);
  var domain = T("", 13);
  domain.Margin = new Thickness(0, 8, 0, 0);
  web.Children.Add(domain);
  var local = S();
  local.Children.Add(T(resources.Count == 0 ? "当前实例没有可选的本机资源。" : "选择一个已知的本机资源", 13, true));
  resource.IsEnabled = resources.Count != 0;
  local.Children.Add(resource);
  target.Children.Add(web);
  target.Children.Add(local);
  fields.Children.Add(T("标题", 13, true));
  fields.Children.Add(name);
  fields.Children.Add(FormRow("内容类型", type));
  fields.Children.Add(FormRow("点击行为", action));
  fields.Children.Add(target);
  fields.Children.Add(T("资源详情来自本机实例。外部网页在确认目标域名后用系统浏览器打开。", 12));
  columns.Children.Add(JavaPreviewPanel(visual, 12));
  var fieldCard = JavaPreviewPanel(fields, 12);
  Grid.SetColumn(fieldCard, 2);
  columns.Children.Add(fieldCard);
  panel.Children.Add(columns);
  var feedback = T("", 13);
  feedback.Margin = new Thickness(4, 12, 4, 2);
  panel.Children.Add(feedback);
  panel.Children.Add(T("保存此项后会返回列表，再点击「保存轮播」应用到首页。", 12));

  CarouselClickAction ClickAction() => (CarouselClickAction)action.SelectedIndex;
  CarouselSlide Snapshot() => item with
  {
   Title = name.Text.Trim(), FitEntireImage = fit.SelectedIndex == 1, IsAd = type.SelectedIndex == 1,
   ClickAction = ClickAction(), Url = ClickAction() == CarouselClickAction.External ? url.Text.Trim() : null,
   Resource = ClickAction() == CarouselClickAction.Resource ? resource.SelectedValue as CarouselResource : null
  };
  var replace = B("更换图片", () =>
  {
   var picker = new OpenFileDialog { Title = "选择替换图片", Filter = "PNG 和 JPEG 图片|*.png;*.jpg;*.jpeg" };
   if (picker.ShowDialog(this) != true) return;
   try
   {
    var selected = LocalCarouselStore.Import(picker.FileName);
    item = item with { Image = selected.Image, ImageBytes = selected.ImageBytes };
    photo.Background = CarouselImageBrush(Snapshot());
    feedback.Text = "已更新图片预览。";
   }
   catch (Exception ex) when (IsCarouselFileError(ex))
   {
    feedback.Text = ex is InvalidDataException ? ex.Message : "图片无法读取，已保留当前预览。";
   }
  });
  replace.VerticalAlignment = VerticalAlignment.Center;
  imageOptions.Children.Add(replace);
  var fitRow = FormRow("显示模式", fit);
  fitRow.ColumnDefinitions[0].Width = new GridLength(70);
  Grid.SetColumn(fitRow, 1);
  imageOptions.Children.Add(fitRow);

  var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
  Button FooterButton(string id, string text, Action command, bool primary = false)
  {
   var button = B(text, command, primary);
   AutomationProperties.SetAutomationId(button, id);
   footer.Children.Add(button);
   return button;
  }
  void Return() => Show("外观", "首页轮播");
  FooterButton("CarouselBackToList", "返回列表", Return);
  var preview = FooterButton("CarouselTestAction", "预览点击效果", () =>
  {
   var edited = Snapshot();
   feedback.Text = edited.ClickAction switch
   {
    CarouselClickAction.External when LocalCarouselStore.TryWebAddress(edited.Url, out var address) => "预览 · 确认后将打开 " + address.IdnHost,
    CarouselClickAction.Resource when edited.Resource is { } selected => $"预览 · 打开{selected.Category}详情「{selected.Name}」",
    _ => "预览 · 此图片不跳转。"
   };
  });
  var save = FooterButton("CarouselSaveItem", "保存此项", () =>
  {
   carouselDraft!.Slides[index] = Snapshot();
   Return();
  }, true);
  panel.Children.Add(footer);

  void Update()
  {
   var edited = Snapshot();
   web.Visibility = edited.ClickAction == CarouselClickAction.External ? Visibility.Visible : Visibility.Collapsed;
   local.Visibility = edited.ClickAction == CarouselClickAction.Resource ? Visibility.Visible : Visibility.Collapsed;
   var validAddress = LocalCarouselStore.TryWebAddress(edited.Url, out var address);
   domain.Text = validAddress ? "打开前显示目标域名：" + address.IdnHost : "请输入有效的 HTTP 或 HTTPS 地址。";
   preview.IsEnabled = edited.ClickAction switch
   {
    CarouselClickAction.External => validAddress,
    CarouselClickAction.Resource => edited.Resource is not null,
    _ => true
   };
   save.IsEnabled = edited.Title.Length != 0 && preview.IsEnabled;
   adBadge.Visibility = edited.IsAd ? Visibility.Visible : Visibility.Collapsed;
   photo.Background = CarouselImageBrush(edited);
   feedback.Text = "";
  }
  name.TextChanged += (_, _) => Update();
  url.TextChanged += (_, _) => Update();
  foreach (var editor in new[] { type, action, fit, resource }) editor.SelectionChanged += (_, _) => Update();
  Update();
 }

 ComboBox Choice(string id, string[] labels, int selected)
 {
  var choice = new ComboBox { ItemsSource = labels, SelectedIndex = selected, Style = (Style)FindResource("PreviewCombo") };
  AutomationProperties.SetAutomationId(choice, id);
  return choice;
 }

 static IEnumerable<CarouselResource> ReadCarouselResources(GameInstance instance)
 {
  var path = instance.GameDirectory;
  foreach (var entry in LocalModCatalog.Read(path)) yield return new(instance.Id, "Mod", entry.FileName);
  foreach (var entry in LocalResourcePackCatalog.Read(path)) yield return new(instance.Id, "资源包", entry.Name);
  foreach (var entry in LocalShaderCatalog.Read(path)) yield return new(instance.Id, "光影包", entry.Name);
  foreach (var world in LocalWorldCatalog.Read(path))
   foreach (var entry in LocalDataPackCatalog.Read(world.Directory)) yield return new(instance.Id, "数据包", entry.Name, world.Name);
 }

 void OpenCarouselTarget(CarouselSlide slide)
 {
  if (slide.ClickAction == CarouselClickAction.External && LocalCarouselStore.TryWebAddress(slide.Url, out var address))
  {
   if (offlineHomeMode) { Status.Text = "离线浏览模式下无法打开外部网页。"; return; }
   if (MessageBox.Show(this, $"使用系统浏览器打开 {address.IdnHost}？", "打开外部网页",
    MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
   try { Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true }); }
   catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { Status.Text = "无法打开系统浏览器。"; }
  }
  else if (slide.ClickAction == CarouselClickAction.Resource && slide.Resource is { } resource)
  {
   var instance = library?.Items.FirstOrDefault(entry => entry.Id == resource.InstanceId);
   try
   {
    if (instance is not null && ReadCarouselResources(instance).Contains(resource))
    {
     var details = S();
     details.Children.Add(T(resource.Name, 20, true));
     Row(details, "资源类型", resource.Category);
     Row(details, "所属实例", instance.Name);
     if (resource.World is not null) Row(details, "所属世界", resource.World);
     Dialog("本机资源详情", details);
     return;
    }
   }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
   Status.Text = "找不到这项本机资源，请在轮播管理中重新选择。";
  }
 }
}
