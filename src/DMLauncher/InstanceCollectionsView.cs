using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace DMLauncher;

public partial class MainWindow
{
 bool favoriteGamesOnly;
 string gameSearch="";
 readonly HashSet<string> collapsedGameCollections=new();

 void PopulateInstanceRail(StackPanel rail,string activeTab)
 {
  var items=library?.Items??Array.Empty<GameInstance>();
  var title=T($"游戏实例 ({items.Count})",16,true);title.Margin=new Thickness(4,0,0,12);rail.Children.Add(title);
  var tools=new WrapPanel();
  var add=B("＋ 新建合集",()=>ShowCollectionEditor(null));add.FontSize=12;add.Padding=new Thickness(8,4,8,4);add.MinHeight=28;add.Margin=new Thickness(0,0,3,8);tools.Children.Add(add);
  var scan=B("＋",ChooseGameScanFolder);scan.FontSize=12;scan.MinWidth=26;scan.MinHeight=28;scan.Padding=new Thickness(4);scan.Margin=new Thickness(0,0,0,8);scan.ToolTip="扫描文件夹添加游戏";AutomationProperties.SetName(scan,"扫描文件夹添加游戏");tools.Children.Add(scan);rail.Children.Add(tools);
  var search=new TextBox{Text=gameSearch,Height=30,FontSize=12,ToolTip="搜索游戏名称、版本或合集"};AutomationProperties.SetName(search,"搜索我的游戏");var searchHost=new Grid{Margin=new Thickness(0,0,0,8)};searchHost.Children.Add(search);var searchHint=new TextBlock{Text="搜索游戏或合集",FontSize=11,Margin=new Thickness(9,7,0,0),Foreground=Brushes.SlateGray,IsHitTestVisible=false,Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed};searchHost.Children.Add(searchHint);rail.Children.Add(searchHost);
  var filters=new Grid();filters.ColumnDefinitions.Add(new());filters.ColumnDefinitions.Add(new());
  foreach(var favorite in new[]{false,true})
  {
   var filter=B(favorite?$"★ 收藏 ({items.Count(x=>x.Favorite)})":"全部游戏",()=>{favoriteGamesOnly=favorite;ShowInstancePage(activeTab);});filter.FontSize=12;filter.Padding=new Thickness(3);filter.MinHeight=30;filter.Margin=new Thickness(0,0,3,10);filter.Background=favoriteGamesOnly==favorite?new SolidColorBrush(Color.FromRgb(208,227,254)):Brushes.Transparent;Grid.SetColumn(filter,favorite?1:0);filters.Children.Add(filter);
  }
  rail.Children.Add(filters);var list=S();rail.Children.Add(list);
  void Render()
  {
   list.Children.Clear();var groups=library?.Collections??Array.Empty<GameCollection>();
   bool Matches(GameInstance game)=>!favoriteGamesOnly||game.Favorite;
   bool Search(GameInstance game,string groupName)=>gameSearch.Length==0||game.Name.Contains(gameSearch,StringComparison.OrdinalIgnoreCase)||game.Version.Contains(gameSearch,StringComparison.OrdinalIgnoreCase)||groupName.Contains(gameSearch,StringComparison.OrdinalIgnoreCase);
   foreach(var group in groups)
   {
    var members=items.Where(x=>x.CollectionId==group.Id&&Matches(x)&&Search(x,group.Name)).ToArray();
    if((gameSearch.Length>0||favoriteGamesOnly)&&members.Length==0)continue;
    AddGroup(group.Id,group.Name,group.Note,group.Icon,members,group);
   }
   var ungrouped=items.Where(x=>(x.CollectionId is null||!groups.Any(g=>g.Id==x.CollectionId))&&Matches(x)&&Search(x,"未分类")).ToArray();
   if(ungrouped.Length>0)AddGroup("ungrouped","未分类","扫描或安装的新游戏会放在这里。","game",ungrouped,null);
   if(!list.Children.OfType<Expander>().Any())list.Children.Add(T(favoriteGamesOnly?"还没有收藏的游戏":"没有匹配的游戏",12));
  }
  void AddGroup(string id,string name,string note,string icon,GameInstance[] members,GameCollection? collection)
  {
   var header=new Grid();header.ColumnDefinitions.Add(new(){Width=new GridLength(22)});header.ColumnDefinitions.Add(new());
   var symbol=Glyph(CollectionIcons.All.FirstOrDefault(x=>x.Key==icon).Glyph??"\uE8B7",16);symbol.Foreground=blue;header.Children.Add(symbol);
   var label=new TextBlock{Text=$"{name} ({members.Length})",FontWeight=FontWeights.SemiBold,FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(label,1);header.Children.Add(label);
   var children=S();foreach(var game in members)children.Children.Add(GameRailChoice(game,activeTab));
   var groupView=new Expander{Header=header,Content=children,IsExpanded=gameSearch.Length>0||!collapsedGameCollections.Contains(id),HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,3,0,7),ToolTip=note.Length>0?name+"\n"+note:name};
   AutomationProperties.SetAutomationId(groupView,"Collection-"+id);AutomationProperties.SetName(groupView,name);
   groupView.Expanded+=(_,_)=>collapsedGameCollections.Remove(id);groupView.Collapsed+=(_,_)=>collapsedGameCollections.Add(id);
   if(collection is not null)
   {
    var menu=new ContextMenu();var edit=new MenuItem{Header="编辑合集（名称、备注、图标）"};edit.Click+=(_,_)=>ShowCollectionEditor(collection);menu.Items.Add(edit);
    var remove=new MenuItem{Header="删除合集（保留游戏）"};remove.Click+=(_,_)=>{if(MessageBox.Show(this,"合集中的游戏会回到未分类，游戏文件不会删除。","删除合集",MessageBoxButton.OKCancel)==MessageBoxResult.OK)OrganizeAction(()=>library!.DeleteCollection(collection.Id),activeTab);};menu.Items.Add(remove);groupView.ContextMenu=menu;
   }
   list.Children.Add(groupView);
  }
  search.TextChanged+=(_,_)=>{searchHint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;gameSearch=search.Text.Trim();Render();};Render();
  var back=FlatButton("返回首页","\uE72B",()=>Show("启动"));back.Margin=new Thickness(4,20,0,0);rail.Children.Add(back);
 }

 Button GameRailChoice(GameInstance instance,string tab)
 {
  var choice=B(instance.Name,()=>{try{library!.Select(instance.Id);ShowInstancePage(tab);}catch(Exception ex){Status.Text="实例切换失败："+ex.Message;}});
  choice.Style=new Style(typeof(Button),(Style)FindResource("HomeInstancePicker"));choice.Height=44;choice.MinHeight=44;choice.Margin=new Thickness(0,2,0,2);choice.Padding=new Thickness(3);choice.ToolTip=instance.Name+"\n"+instance.Version+" · "+instance.Loader+"\n"+instance.GameDirectory+"\n右键管理游戏";
  choice.Background=library?.Selected?.Id==instance.Id?new SolidColorBrush(Color.FromRgb(208,227,254)):Brushes.Transparent;
  AutomationProperties.SetName(choice,"切换到 "+instance.Name);AutomationProperties.SetAutomationId(choice,"Instance-"+instance.Id);
  var row=new Grid();row.ColumnDefinitions.Add(new(){Width=new GridLength(23)});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=new GridLength(instance.Favorite?16:0)});row.Children.Add(CubeIcon(20));
  var name=new TextBlock{Text=instance.Name,FontSize=13,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(6,0,2,0)};Grid.SetColumn(name,1);row.Children.Add(name);
  if(instance.Favorite){var star=Glyph("\uE735",12);star.Foreground=new SolidColorBrush(Color.FromRgb(177,123,20));Grid.SetColumn(star,2);row.Children.Add(star);}
  choice.Content=row;choice.ContextMenu=GameOrganizationMenu(instance,tab);return choice;
 }

 ContextMenu GameOrganizationMenu(GameInstance game,string tab)
 {
  var menu=new ContextMenu();
  void Action(string title,Action action){var item=new MenuItem{Header=title};item.Click+=(_,_)=>action();menu.Items.Add(item);}
  Action("修改名称与归属",()=>ShowGameOrganizer(game));
  Action(game.Favorite?"取消收藏":"★ 收藏游戏",()=>OrganizeAction(()=>library!.SetFavorite(game.Id,!game.Favorite),tab));
  var move=new MenuItem{Header="移动到合集"};
  var none=new MenuItem{Header="未分类（移出合集）",IsCheckable=true,IsChecked=game.CollectionId is null};none.Click+=(_,_)=>OrganizeAction(()=>library!.MoveToCollection(game.Id,null),tab);move.Items.Add(none);
  foreach(var group in library?.Collections??Array.Empty<GameCollection>())
  {
   var destination=group;var entry=new MenuItem{Header=group.Name,ToolTip=group.Note,IsCheckable=true,IsChecked=game.CollectionId==group.Id};entry.Click+=(_,_)=>OrganizeAction(()=>library!.MoveToCollection(game.Id,destination.Id),tab);move.Items.Add(entry);
  }
  var create=new MenuItem{Header="＋ 新建合集…"};create.Click+=(_,_)=>ShowCollectionEditorCore(null,game.Id);move.Items.Add(new Separator());move.Items.Add(create);menu.Items.Add(move);
  menu.Items.Add(new Separator());Action("移出游戏列表（保留文件）",()=>{if(MessageBox.Show(this,"只移出列表，保留游戏、模组和存档。","移除实例",MessageBoxButton.OKCancel)==MessageBoxResult.OK)OrganizeAction(()=>library!.Remove(game.Id),"概览");});return menu;
 }

 void OrganizeAction(Action action,string tab="概览")
 {
  try{action();ShowInstancePage(tab);Status.Text="游戏列表已保存。";}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){Status.Text="保存失败："+ex.Message;}
 }

 void ShowCollectionEditor(GameCollection? collection)=>ShowCollectionEditorCore(collection,null);
 void ShowCollectionEditorCore(GameCollection? collection,string? moveGameId)
 {
  StyleHeader("游戏管理");var(rail,body)=Workspace();rail.Children.Add(B("返回我的游戏",GameManager));
  body.Children.Add(T("启动 / 游戏管理 / 合集",12));body.Children.Add(T(collection is null?"新建游戏合集":"编辑游戏合集",28,true));body.Children.Add(T("把常玩的游戏归在一起，名称、备注和图标都可以随时修改。",14));
  body.Children.Add(T("合集名称",14,true));var name=new TextBox{Text=collection?.Name??"",MaxLength=100,Height=36,MaxWidth=560,HorizontalAlignment=HorizontalAlignment.Left,MinWidth=280};AutomationProperties.SetAutomationId(name,"CollectionName");body.Children.Add(name);
  body.Children.Add(T("备注",14,true));var note=new TextBox{Text=collection?.Note??"",MaxLength=1000,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=76,Width=640,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalAlignment=HorizontalAlignment.Left};AutomationProperties.SetAutomationId(note,"CollectionNote");body.Children.Add(note);
  var iconKey=collection?.Icon??"folder";body.Children.Add(T("选择合集图标",16,true));var icons=new WrapPanel{MaxWidth=730,HorizontalAlignment=HorizontalAlignment.Left};var iconButtons=new Dictionary<string,Button>();
  void Refresh(){foreach(var entry in iconButtons){entry.Value.Background=entry.Key==iconKey?new SolidColorBrush(Color.FromRgb(208,227,254)):Brushes.Transparent;entry.Value.BorderBrush=entry.Key==iconKey?blue:new SolidColorBrush(Color.FromRgb(184,204,232));}}
  foreach(var icon in CollectionIcons.All)
  {
   var selectedIcon=icon;var button=B(icon.Name,()=>{iconKey=selectedIcon.Key;Refresh();});button.Width=108;button.Height=66;button.Margin=new Thickness(0,0,10,10);button.Padding=new Thickness(6);button.ToolTip=icon.Name;AutomationProperties.SetAutomationId(button,"CollectionIcon-"+icon.Key);AutomationProperties.SetName(button,"合集图标："+icon.Name);
   var content=new StackPanel();var glyph=Glyph(icon.Glyph,24);glyph.HorizontalAlignment=HorizontalAlignment.Center;content.Children.Add(glyph);content.Children.Add(new TextBlock{Text=icon.Name,FontSize=12,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,5,0,0)});button.Content=content;iconButtons.Add(icon.Key,button);icons.Children.Add(button);
  }
  Refresh();body.Children.Add(icons);var feedback=T("",13);body.Children.Add(feedback);var actions=new WrapPanel();
  actions.Children.Add(B("保存合集",()=>{try{library??=new InstanceLibrary(Path.Combine(data,"instances.json"));var saved=library.SaveCollection(collection?.Id,name.Text,note.Text,iconKey);if(moveGameId is not null)library.MoveToCollection(moveGameId,saved.Id);collapsedGameCollections.Remove(saved.Id);favoriteGamesOnly=false;gameSearch="";GameManager();Status.Text="合集已保存。";}catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException){feedback.Text="保存失败："+ex.Message;}},true));actions.Children.Add(B("取消",GameManager));body.Children.Add(actions);
 }

 void ShowGameOrganizer(GameInstance game)
 {
  StyleHeader("游戏管理");var(rail,body)=Workspace();rail.Children.Add(B("返回我的游戏",GameManager));body.Children.Add(T("启动 / 游戏管理 / 游戏信息",12));body.Children.Add(T("整理游戏",28,true));
  body.Children.Add(T("游戏名称",14,true));var name=new TextBox{Text=game.Name,MaxLength=100,Height=36,MaxWidth=620,HorizontalAlignment=HorizontalAlignment.Stretch};AutomationProperties.SetAutomationId(name,"OrganizeGameName");body.Children.Add(name);
  var favorite=new CheckBox{Content="★ 收藏这个游戏",IsChecked=game.Favorite,Margin=new Thickness(0,16,0,18),FontSize=15};AutomationProperties.SetAutomationId(favorite,"OrganizeGameFavorite");body.Children.Add(favorite);
  body.Children.Add(T("所属合集",14,true));var destination=new ComboBox{Height=36,MinWidth=280,MaxWidth=620,HorizontalAlignment=HorizontalAlignment.Left};destination.Items.Add(new ComboBoxItem{Content="未分类",Tag=""});
  foreach(var group in library?.Collections??Array.Empty<GameCollection>())destination.Items.Add(new ComboBoxItem{Content=group.Name,Tag=group.Id,ToolTip=group.Note});destination.SelectedIndex=0;
  foreach(ComboBoxItem item in destination.Items)if(Equals(item.Tag,game.CollectionId))destination.SelectedItem=item;
  AutomationProperties.SetAutomationId(destination,"OrganizeGameCollection");body.Children.Add(destination);body.Children.Add(T("只修改启动器里的名称与分类，游戏目录、版本文件和存档保持原样。",13));var feedback=T("",13);body.Children.Add(feedback);var actions=new WrapPanel();
  actions.Children.Add(B("保存游戏信息",()=>{try{var id=(string?)((ComboBoxItem?)destination.SelectedItem)?.Tag;library!.Organize(game.Id,name.Text,string.IsNullOrEmpty(id)?null:id,favorite.IsChecked==true);if(id is not null)collapsedGameCollections.Remove(id);gameSearch="";favoriteGamesOnly=false;GameManager();Status.Text="游戏信息已保存。";}catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException){feedback.Text="保存失败："+ex.Message;}},true));actions.Children.Add(B("取消",GameManager));body.Children.Add(actions);
 }
}
