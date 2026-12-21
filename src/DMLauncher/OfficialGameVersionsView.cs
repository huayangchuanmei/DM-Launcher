using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Data;

namespace DMLauncher;

public partial class MainWindow
{
 OfficialGameCatalog? officialGameCatalog;

 void PopulateOfficialGameVersions(StackPanel body)
 {
  body.Children.Add(T("选择 Minecraft 版本后，可安装原版或添加兼容组件。", 14));
  var toolbar = new DockPanel();
  var status = T("正在等待加载官方版本列表。", 13);
  status.VerticalAlignment = VerticalAlignment.Center;
  var refresh = B("刷新版本列表", () => { });
  DockPanel.SetDock(refresh, Dock.Right);
  toolbar.Children.Add(refresh);
  var density=Quiet(compactResources?"标准视图":"紧凑视图",()=>{});
  DockPanel.SetDock(density,Dock.Right);toolbar.Children.Add(density);
  toolbar.Children.Add(status);
  body.Children.Add(toolbar);
  var groups = S();
  body.Children.Add(ResourceSurface(groups));
  var actions = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
  var selection = T("请选择一个版本。", 14);
  body.Children.Add(actions);
  body.Children.Add(selection);
  var lists = new List<ListBox>();
  CancellationTokenSource? loading = null;
  status.Unloaded += (_, _) => loading?.Cancel();

  ListBox VersionList(IEnumerable<OfficialGameVersion> versions, string label)
  {
   var list = new ListBox { ItemsSource = versions.ToArray(),
    MaxHeight = 220, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
    FontSize = 15, Padding = new Thickness(4) };
   var itemStyle = new Style(typeof(ListBoxItem));
   itemStyle.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch));
   itemStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.Normal));
   itemStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8,compactResources?3:10,12,compactResources?3:10)));
   list.ItemContainerStyle = itemStyle;
   ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
   var row = new FrameworkElementFactory(typeof(DockPanel));
   var icon = new FrameworkElementFactory(typeof(Image));
   icon.SetValue(FrameworkElement.WidthProperty, 34d);
   icon.SetValue(FrameworkElement.HeightProperty, 38d);
   icon.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 12, 0));
   icon.SetValue(DockPanel.DockProperty, Dock.Left);
   icon.SetBinding(Image.SourceProperty, new Binding(nameof(OfficialGameVersion.Category)) { Converter = new VersionBlockIconConverter() });
   row.AppendChild(icon);
   var date = new FrameworkElementFactory(typeof(TextBlock));
   date.SetValue(DockPanel.DockProperty, Dock.Right);
   date.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
   date.SetValue(FrameworkElement.MarginProperty, new Thickness(18, 0, 0, 0));
   date.SetValue(TextBlock.ForegroundProperty, new SolidColorBrush(Color.FromRgb(110, 127, 150)));
   date.SetValue(TextBlock.FontSizeProperty, 13d);
   date.SetBinding(TextBlock.TextProperty, new Binding(nameof(OfficialGameVersion.Released)) { StringFormat = "{0:yyyy/MM/dd HH:mm}" });
   row.AppendChild(date);
   var versionName = new FrameworkElementFactory(typeof(TextBlock));
   versionName.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
   versionName.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
   versionName.SetBinding(TextBlock.TextProperty, new Binding(nameof(OfficialGameVersion.Id)));
   row.AppendChild(versionName);
   list.ItemTemplate = new DataTemplate { VisualTree = row };
   AutomationProperties.SetName(list, label);
   lists.Add(list);
   list.SelectionChanged += (_, _) =>
   {
    if (list.SelectedItem is not OfficialGameVersion version) return;
    ShowGameComponentInstall(version.Id);
   };
   return list;
  }

  OfficialGameCatalog? displayed=null;
  density.Click+=(_,_)=>{compactResources=!compactResources;density.Content=compactResources?"标准视图":"紧凑视图";if(displayed!=null)Render(displayed);};
  void Render(OfficialGameCatalog catalog)
  {
   displayed=catalog;groups.Children.Clear();
   actions.Children.Clear();
   lists.Clear();
   selection.Text = "请选择一个版本。";
   var latest = S();
   var title = T("最新版本", 17, true);
   title.Foreground = blue;
   latest.Children.Add(title);
   var ids = new[] { catalog.LatestRelease, catalog.LatestSnapshot }.OfType<string>().Distinct();
   var featured = ids.Select(id => catalog.Versions.FirstOrDefault(version => version.Id == id)).OfType<OfficialGameVersion>();
   latest.Children.Add(VersionList(featured, "最新版本"));
   groups.Children.Add(ResourceSurface(latest));
   foreach (var category in new[] { "正式版", "预览版", "远古版", "愚人节版" })
   {
    var entries = catalog.Versions.Where(version => version.Category == category).ToArray();
    var section = new Expander { Header = $"{category}  ·  {entries.Length}", FontSize = 16,
     FontWeight = FontWeights.SemiBold, Padding = new Thickness(0, 3, 0, 0),
     Content = VersionList(entries, category) };
    groups.Children.Add(section);section.Margin=new Thickness(12,7,12,7);
   }
   status.Text = $"Mojang 官方版本 · 共 {catalog.Versions.Count} 个";
  }

  async void Load()
  {
   if (loading is not null) return;
   using var operation = new CancellationTokenSource();
   loading = operation;
   refresh.IsEnabled = actions.IsEnabled = groups.IsEnabled = false;
   status.Text = "正在加载 Mojang 官方版本列表…";
   try
   {
    var catalog = await RoomGameClient.LoadCatalogAsync(operation.Token);
    if (operation.IsCancellationRequested) return;
    officialGameCatalog = catalog;
    Render(catalog);
   }
   catch (OperationCanceledException) when (operation.IsCancellationRequested) { }
   catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or JsonException or OperationCanceledException)
   { status.Text = officialGameCatalog is null ? "无法加载官方版本，请重试。" : "刷新失败，仍显示上次取得的版本。"; }
   finally
   {
    loading = null;
    refresh.IsEnabled = actions.IsEnabled = groups.IsEnabled = true;
   }
  }
  refresh.Click += (_, _) => Load();
  if (officialGameCatalog is { } cached) Render(cached);
  else status.Loaded += (_, _) => { if (officialGameCatalog is null) Load(); };
 }
}
