using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace DMLauncher;

public partial class MainWindow
{
 void ShowResourcesForInstance(GameInstance instance,string category)
 =>ShowWorkspace("资源",category,body=>PopulateResourceCenter(body,category,false,instance));

 void PopulateManagedResources(StackPanel body, GameInstance instance, string category)
 {
  var root = InstancePaths.Game(instance);
  var status = T("更改会在下次启动游戏时生效。", 13);
  var toolbar = new WrapPanel(); body.Children.Add(toolbar);
  toolbar.Children.Add(B("获取" + (category == "Mod" ? "模组" : category), () => ShowResourcesForInstance(instance,category), true));
  var import = B("导入本地文件", () => { }); toolbar.Children.Add(import);
  var folder = category switch { "Mod" => "mods", "光影包" => "shaderpacks", _ => "resourcepacks" };
  toolbar.Children.Add(B("打开目录", () => { Directory.CreateDirectory(Path.Combine(root, folder)); OpenInstanceFolder(instance with { GameDirectory = Path.Combine(root, folder) }); }));
  toolbar.Children.Add(B("刷新", () => ShowInstancePage(category switch { "Mod" => "模组", "光影包" => "光影", _ => "资源包" })));
  body.Children.Add(status);
  var search = new TextBox { Height = 36, Margin = new Thickness(0, 8, 0, 12), ToolTip = "按文件名搜索" }; body.Children.Add(search);
  var filters = new WrapPanel();
  var summary = T("", 14);
  bool? enabledFilter = null;
  if (category == "Mod")
  {
   search.ToolTip = "搜索本地模组";
   body.Children.Add(filters);
   body.Children.Add(summary);
  }
  var rows = S(); body.Children.Add(rows);
  IReadOnlyList<LocalModFile> mods = [];
  IReadOnlyList<LocalResourcePackCandidate> packs = [];
  IReadOnlyList<LocalShaderCandidate> shaders = [];
  var enabledPacks = new List<string>();
  try
  {
   if (category == "Mod") mods = LocalModCatalog.Read(root);
   else if (category == "资源包")
   {
    packs = LocalResourcePackCatalog.Read(root);
    enabledPacks = LocalResourceOperations.EnabledResourcePacks(instance).Where(name => name.StartsWith("file/", StringComparison.Ordinal)).Select(name => name[5..]).ToList();
    enabledPacks.RemoveAll(name => !packs.Any(pack => pack.Name == name));
   }
   else shaders = LocalShaderCatalog.Read(root);
  }
  catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException or UnauthorizedAccessException) { status.Text = "读取失败：" + ex.Message; }
  void Render()
  {
   rows.Children.Clear(); var query = search.Text.Trim(); var count = 0;
   if (category == "Mod")
   {
    filters.Children.Clear();
    var enabled = mods.Count(m => m.Enabled);
    void Filter(string label, bool? value) => filters.Children.Add(B(label, () => { enabledFilter = value; Render(); }, enabledFilter == value));
    Filter($"全部 {mods.Count}", null);
    Filter($"已启用 {enabled}", true);
    Filter($"已禁用 {mods.Count-enabled}", false);
    foreach (var mod in mods.Where(mod => (enabledFilter == null || mod.Enabled == enabledFilter) && mod.FileName.Contains(query, StringComparison.OrdinalIgnoreCase)))
    {
     var row = new DockPanel(); var toggle = new CheckBox { Content = "启用", IsChecked = mod.Enabled, VerticalAlignment = VerticalAlignment.Center };
     DockPanel.SetDock(toggle, Dock.Right); row.Children.Add(toggle);
     row.Children.Add(T(mod.FileName + (mod.Enabled ? "" : " · 已禁用"), 14));
     toggle.Click += (_, _) =>
     {
      try { LocalResourceOperations.ToggleMod(instance, mod, toggle.IsChecked == true); mods = LocalModCatalog.Read(root); Render(); status.Text = "模组状态已保存，下次启动生效。"; }
      catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { toggle.IsChecked = mod.Enabled; status.Text = ex.Message; }
     };
     rows.Children.Add(JavaPreviewPanel(row, 7)); count++;
    }
    summary.Text = $"显示 {count} / {mods.Count} 款模组";
    if (count == 0 && mods.Count > 0) { rows.Children.Add(T("没有匹配的模组文件", 16)); return; }
   }
   else if (category == "资源包")
    foreach (var pack in packs.OrderBy(pack => enabledPacks.Contains(pack.Name) ? enabledPacks.IndexOf(pack.Name) : int.MaxValue).Where(pack => pack.Name.Contains(query, StringComparison.OrdinalIgnoreCase)))
    {
     var row = new DockPanel(); var actions = new WrapPanel(); DockPanel.SetDock(actions, Dock.Right); row.Children.Add(actions);
     var check = new CheckBox { Content = "启用", IsChecked = enabledPacks.Contains(pack.Name), Margin = new Thickness(8) }; actions.Children.Add(check);
     check.Click += (_, _) => { if (check.IsChecked == true) { if (!enabledPacks.Contains(pack.Name)) enabledPacks.Add(pack.Name); } else enabledPacks.Remove(pack.Name); Render(); };
     if (enabledPacks.Contains(pack.Name))
     {
      actions.Children.Add(B("↑", () => { var index = enabledPacks.IndexOf(pack.Name); if (index > 0) (enabledPacks[index - 1], enabledPacks[index]) = (enabledPacks[index], enabledPacks[index - 1]); Render(); }));
      actions.Children.Add(B("↓", () => { var index = enabledPacks.IndexOf(pack.Name); if (index + 1 < enabledPacks.Count) (enabledPacks[index + 1], enabledPacks[index]) = (enabledPacks[index], enabledPacks[index + 1]); Render(); }));
     }
     row.Children.Add(T(pack.Name, 14)); rows.Children.Add(JavaPreviewPanel(row, 7)); count++;
    }
   else
   {
    foreach (var shader in shaders.Where(shader => shader.Name.Contains(query, StringComparison.OrdinalIgnoreCase)))
    {
     var row = new DockPanel(); var apply = B("使用此光影", () =>
     {
      try { LocalResourceOperations.SelectShader(instance, shader.Name); status.Text = "光影设置已保存，下次启动或重新加载时生效。"; }
      catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = ex.Message; }
     }, true);
     DockPanel.SetDock(apply, Dock.Right); row.Children.Add(apply); row.Children.Add(T(shader.Name, 14)); rows.Children.Add(JavaPreviewPanel(row, 7)); count++;
    }
   }
   if (count == 0) rows.Children.Add(T("暂无匹配文件，可通过上方按钮获取或导入。", 16));
  }
  search.TextChanged += (_, _) => Render(); Render();
  if (category == "资源包")
  {
   body.Children.Add(T("列表后方的资源包优先级更高；游戏原有设置会保留，保存前自动备份 options.txt。", 12));
   body.Children.Add(B("保存启用状态与顺序", () =>
   {
    try { LocalResourceOperations.SaveResourcePacks(instance, enabledPacks); status.Text = "资源包设置已保存。"; }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = ex.Message; }
   }, true));
  }
  if (category == "光影包")
  {
   status.Text = LocalResourceOperations.HasShaderSupport(instance) ? "已发现光影支持文件，可选择光影。" : "尚未发现 Iris、Oculus 或 OptiFine 支持文件。";
   var controls = new WrapPanel(); body.Children.Add(controls);
   controls.Children.Add(B("获取光影支持组件", () => ShowResourceQuery("Mod", instance.Loader == "Forge" ? "oculus" : "iris"), true));
   controls.Children.Add(B("关闭光影", () => { try { LocalResourceOperations.SelectShader(instance, null); status.Text = "已保存关闭光影设置。"; } catch (Exception ex) { status.Text = ex.Message; } }));
  }
  body.Children.Add(B("启动游戏", () => ShowLocalGameLaunch(instance), true));
  import.Click += async (_, _) =>
  {
   var picker = new OpenFileDialog { Title = "导入" + category, Filter = category == "Mod" ? "模组|*.jar" : "资源压缩包|*.zip", Multiselect = true };
   if (picker.ShowDialog(this) != true) return;
   import.IsEnabled = false;
   try
   {
    foreach (var path in picker.FileNames) await LocalResourceOperations.ImportAsync(category, instance, path, CancellationToken.None);
    ShowInstancePage(category switch { "Mod" => "模组", "光影包" => "光影", _ => "资源包" }); Status.Text = "文件已导入，原文件保留。";
   }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status.Text = "导入失败：" + ex.Message; }
   finally { import.IsEnabled = true; }
  };
 }

 void ShowResourceQuery(string category, string query)
 {
  ShowWorkspace("资源", category, body =>
  {
   PopulateResourceCenter(body, category);
   var search = FindResourceInput(body); if (search is not null) search.Text = query;
  });
 }

 static TextBox? FindResourceInput(DependencyObject parent)
 {
  if (parent is TextBox input && System.Windows.Automation.AutomationProperties.GetAutomationId(input) == "ResourceSearchInput") return input;
  foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
   if (FindResourceInput(child) is { } found) return found;
  return null;
 }
}
