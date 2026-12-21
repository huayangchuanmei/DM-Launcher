using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace DMLauncher;
internal sealed record Outfit(string id,string name,string color,bool cape);
internal class OutfitView:FrameworkElement
{
 internal static readonly string Assets=Path.Combine(AppContext.BaseDirectory,"wardrobe");
 static readonly Lazy<double[][][]> Views=new(()=>JsonSerializer.Deserialize<double[][][]>(File.ReadAllText(Path.Combine(Assets,"views.json")))!);
 readonly BitmapSource skin;
 readonly BitmapSource? cape;
 readonly Dictionary<(int,int,int,int,bool),BitmapSource> crops=new();
 protected int angle;
 internal static BitmapSource Read(string file){
  using var input=File.OpenRead(file);
  return Decode(input);
 }
 internal static BitmapSource Decode(Stream stream){
  if(stream.Length>4194304)throw new InvalidDataException("图片不能超过 4 MB");

  var frame=new PngBitmapDecoder(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnDemand).Frames[0];
  if(frame.PixelWidth!=64||frame.PixelHeight is not (32 or 64))throw new InvalidDataException("请选择 64×64 或 64×32 的 PNG");
  var image=new WriteableBitmap(frame);image.Freeze();return image;
 }
 internal OutfitView(BitmapSource source,BitmapSource? cloak,bool drag){
  skin=source;cape=cloak;angle=cape==null?4:28;
  RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.NearestNeighbor);
  if(!drag)return;
  Cursor=System.Windows.Input.Cursors.Hand;
  double start=0;int initial=0;
  MouseLeftButtonDown+=(_,e)=>{start=e.GetPosition(this).X;initial=angle;CaptureMouse();};
  MouseMove+=(_,e)=>{if(IsMouseCaptured){angle=((initial+(int)((e.GetPosition(this).X-start)/4))%48+48)%48;InvalidateVisual();}};
  MouseLeftButtonUp+=(_,_)=>ReleaseMouseCapture();
 }
 protected override void OnRender(DrawingContext dc){
  base.OnRender(dc);
  dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
  double scale=Math.Min(ActualWidth/24,ActualHeight/36);
  if(scale<=0)return;
  dc.PushTransform(new TranslateTransform((ActualWidth-scale*24)/2,(ActualHeight-scale*36)/2));
  dc.PushTransform(new ScaleTransform(scale,scale));
  dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(38,24,53,69)),null,new Point(12,34),9,1.25);
  DrawFaces(dc,Views.Value[angle]);
  dc.Pop();dc.Pop();
 }
 protected void DrawFaces(DrawingContext dc,double[][] faces){
  foreach(var f in faces){
   if(f[3]==0)break;
   int i=(int)f[0],w=(int)f[3],h=(int)f[4];
   var source=i==6?cape:skin;if(source==null)continue;
   double x=f[8],y=f[9];
   dc.PushTransform(new MatrixTransform((f[10]-x)/w,(f[11]-y)/w,(f[12]-x)/h,(f[13]-y)/h,x,y));
   Rect rect=new(0,0,w,h);
   void Draw(int u,int v){
    if(i!=6&&source.PixelHeight==32&&v>=32){if(i==3){u+=8;v-=32;}else if(i==5){u-=16;v-=32;}else return;}
    var key=(u,v,w,h,i==6);
    if(!crops.TryGetValue(key,out var crop))crops[key]=crop=new CroppedBitmap(source,new Int32Rect(u,v,w,h));
    dc.DrawImage(crop,rect);
   }
   Draw((int)f[1],(int)f[2]);
   if(i!=6&&(i==0||source.PixelHeight==64))Draw((int)f[5],(int)f[6]);
   if(f[7]<1)dc.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)((1-f[7])*255),0,0,0)),null,rect);
   dc.Pop();
  }
 }
}
public partial class MainWindow
{
 static readonly HttpClient SkinHttp=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(14),MaxResponseContentBufferSize=4194304,DefaultRequestHeaders={ {"User-Agent","DMLauncher/1.0"} }};
 int plazaPage=1;
 bool plazaNewest;
 string plazaQuery="",plazaSelection="";
 double plazaOffset;
 void ShowWardrobe(StackPanel body,string section){
  body.Children.Clear();
  try{BuildWardrobe(body,section);}catch(Exception e){body.Children.Add(T("无法打开衣柜："+e.Message));}
 }
 void BuildWardrobe(StackPanel body,string section){
  string dir=Path.Combine(data,"wardrobe");Directory.CreateDirectory(dir);
  var active=library?.Selected;
  var offline=LauncherSettings.Active.UseOfflineAccount;
  var current=CurrentIdentity;
  var profile=active==null?dir:OutfitFolder(active,current,offline);
  string local=Path.Combine(profile,"local-skin.png"),cloak=Path.Combine(profile,"local-cape.png");
  if(active!=null&&ValidOfflineName(current)&&!File.Exists(local)&&!File.Exists(Path.Combine(RoleFolder(current,offline),"skin.png"))){
   var legacy=Path.Combine(InstancePaths.Game(active),"CustomSkinLoader","LocalSkin");
   var old=Path.Combine(legacy,"skins",current+".png");
   var oldCape=Path.Combine(legacy,"capes",current+".png");
   if(File.Exists(old)){Directory.CreateDirectory(profile);File.Copy(old,local);if(File.Exists(oldCape))File.Copy(oldCape,cloak,true);}
  }
  string FileFor(Outfit o)=>Path.Combine(o.id.StartsWith("dm")?OutfitView.Assets:dir,o.id+".png");
  var all=JsonSerializer.Deserialize<List<Outfit>>(File.ReadAllText(Path.Combine(OutfitView.Assets,"catalog.json")))!;
  bool importing=section=="本地导入",capes=section=="我的披风";
  var custom=Directory.GetFiles(dir,"u*.png").Concat(Directory.GetFiles(dir,"ls*.png").Where(f=>File.Exists(Path.ChangeExtension(f,"owned"))||File.Exists(Path.ChangeExtension(f,"fav")))).OrderByDescending(File.GetLastWriteTimeUtc).ToArray();
  foreach(var file in custom){
   var id=Path.GetFileNameWithoutExtension(file);
   try{OutfitView.Read(file);all.Add(new(id,File.Exists(file+".name")?File.ReadAllText(file+".name"):"本地皮肤","#e5edf7",false));}catch(IOException){}
  }
  bool Has(Outfit o,string tag)=>File.Exists(Path.Combine(dir,o.id+tag));
  void Toggle(Outfit o,string tag){
   try{var file=Path.Combine(dir,o.id+tag);if(File.Exists(file))File.Delete(file);else File.WriteAllText(file,"1");}
   catch(IOException ex){Status.Text=ex.Message;}
  }
  var root=new Grid();root.ColumnDefinitions.Add(new(){Width=new GridLength(7,GridUnitType.Star)});root.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});
  body.Children.Add(root);
  var gallery=S();root.Children.Add(gallery);
  var side=S();side.Margin=new Thickness(16,0,0,0);var scrollSide=new ScrollViewer{Content=side,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Grid.SetColumn(scrollSide,1);root.Children.Add(scrollSide);
  var toolbar=new DockPanel{Margin=new Thickness(0,0,0,12)};gallery.Children.Add(toolbar);
  var title=T(section,22,true);title.Margin=new Thickness(0,4,12,0);toolbar.Children.Add(title);
  var tabs=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(tabs,Dock.Right);toolbar.Children.Add(tabs);
  var search=new TextBox{Height=34,Padding=new Thickness(6,4,4,2),VerticalContentAlignment=VerticalAlignment.Center,ToolTip="搜索皮肤",Margin=new Thickness(0,0,6,0)};
  var searchBox=new Grid();searchBox.Children.Add(search);
  var placeholder=T("搜索",13);placeholder.IsHitTestVisible=false;placeholder.Margin=new Thickness(10,10,0,0);placeholder.Opacity=.55;searchBox.Children.Add(placeholder);toolbar.Children.Add(searchBox);
  var cards=new UniformGrid{Columns=4};gallery.Children.Add(cards);
  var empty=T("",14);gallery.Children.Add(empty);
  var pager=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};gallery.Children.Add(pager);
  int page=0,filter=0;Outfit? chosen=null;
  if(section=="我的衣柜"){
   var worn=Appearance(current,offline).Name;
   chosen=all.FirstOrDefault(item=>!item.cape&&item.name==worn);
  }
  var note=T("",13);
  static TextBlock Center(string text,int size)=>new(){Text=text,TextAlignment=TextAlignment.Center,FontSize=size,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,5,0,6),TextTrimming=TextTrimming.CharacterEllipsis};
  Button Compact(string text,Action action,bool primary=false){
   var b=B(text,action,primary);b.Margin=new Thickness(2);b.Padding=new Thickness(8,3,8,3);b.MinWidth=0;b.FontSize=13;return b;
  }
  OutfitView Preview(Outfit o,bool big){
   var skin=o.cape?Appearance(current,offline).Skin:OutfitView.Read(FileFor(o));
   return new OutfitView(skin,o.cape?OutfitView.Read(FileFor(o)):null,big){Height=big?265:145};
  }
  void Details(){
   side.Children.Clear();if(chosen is not {} o)return;
   side.Children.Add(Center(o.name,20));side.Children.Add(Center("3D 预览",12));
   side.Children.Add(Preview(o,true));side.Children.Add(Center("↔  拖动旋转",12));
   Button? own=null;
   note.Text="换装只更新启动器，不修改正版账号。游戏内使用需要兼容的模组实例。";
   var wear=B("应用到我的角色",()=>{
    try{
     if(current!=CurrentIdentity||offline!=LauncherSettings.Active.UseOfflineAccount){note.Text="账号已切换，请重新打开衣柜。";return;}
     Wear(current,offline,FileFor(o),o.name,o.cape);
     if(LauncherSettings.Active.HideHomePet)LauncherSettings.Save(data,LauncherSettings.Active with{HideHomePet=false});
     if(!Has(o,".owned"))Toggle(o,".owned");
     Show("启动");
    }catch(Exception ex){note.Text="换装失败："+ex.Message;}
   },true);
   wear.ToolTip="立即更换首页小人、头像和账号页外观，无需安装模组";
   side.Children.Add(wear);
   var apply=B("应用到本机游戏",()=>{});
   if(active!=null&&active.Loader.Split(' ')[0].ToLowerInvariant() is "forge" or "neoforge" or "fabric" or "quilt")side.Children.Add(apply);
   var share=B("启用 DM 联机同步",()=>{});
   if(!o.cape){
    side.Children.Add(share);
    if(!offline && microsoftSession!=null){
     var official=B("同步到正版账号",()=>{});
     side.Children.Add(official);
     official.Click+=async (_,_)=>{
      if(CurrentIdentity!=current||LauncherSettings.Active.UseOfflineAccount)return;
      var choice=MessageBox.Show(this,"将替换 "+current+" 的正版皮肤。请选择手臂模型。\n是 = 标准，否 = 纤细，取消 = 不更改。","确认同步到正版账号",MessageBoxButton.YesNoCancel);
      if(choice==MessageBoxResult.Cancel)return;
      official.IsEnabled=false;
      try{
       var image=RoomSkins.Normalize(File.ReadAllBytes(FileFor(o)));
       using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(60));
       var account=await Accounts.Refresh(timeout.Token);
       if(account.Username!=current||CurrentIdentity!=current||LauncherSettings.Active.UseOfflineAccount||string.IsNullOrEmpty(account.AccessToken))throw new InvalidOperationException();
       await UploadSkin(account.AccessToken,image,choice==MessageBoxResult.No,timeout.Token);
       try{
        if(ValidOfflineName(current)){
         Directory.CreateDirectory(Path.Combine(data,"wardrobe"));
         var cached=Path.Combine(data,"wardrobe","msa-"+current+".png");
         File.WriteAllBytes(cached,image);
         Wear(current,false,cached,o.name,false);
        }
       }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){}
       note.Text="正版皮肤已更新。重新进入服务器查看，本机模组可能优先显示本地皮肤。";
      }catch(InvalidDataException e){note.Text=e.Message;}
      catch(Exception){note.Text="未能确认正版皮肤更新，请检查网络和登录状态。";}
      finally{official.IsEnabled=true;}
     };
    }
    var shared=SharedSkin(current,offline);
    if(File.Exists(shared)){
     side.Children.Add(B("关闭 DM 同步",()=>{File.Delete(shared);Details();note.Text="已关闭，下次启动游戏生效。";}));
    }
   }
   apply.Click+=async (_,_)=>await Apply(false);
   share.Click+=async (_,_)=>await Apply(true);
   async Task Apply(bool sync){
    if(sync && MessageBox.Show(this,"此角色的兼容实例将使用所选皮肤。创建或加入 DM 房间会自动向成员分享角色名和皮肤。可在衣柜关闭。","DM 联机同步",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
    share.IsEnabled=false;
    apply.IsEnabled=false;
    try{
     var baseSkin=local;
     if(!File.Exists(baseSkin)&&!File.Exists(SharedSkin(current,offline)))baseSkin=Path.Combine(RoleFolder(current,offline),"skin.png");
     if(o.cape&&!File.Exists(baseSkin)){note.Text="请先应用一款皮肤，再搭配披风。";return;}
     var player=OfflineSkinInstall.Player(LauncherSettings.Active.UseOfflineAccount,LauncherSettings.Active.PlayerName,microsoftSession?.Username);
     if(library?.Selected is not {} game){note.Text="请先在首页选择模组游戏。";return;}
     if(game.Loader.Split(' ')[0].ToLowerInvariant() is not ("forge" or "neoforge" or "fabric" or "quilt")){note.Text="原版无法加载本地外观，请选择模组实例。";return;}
     if(game!=active||player!=current||offline!=LauncherSettings.Active.UseOfflineAccount){note.Text="角色或实例已切换，请重新打开衣柜。";return;}
     Directory.CreateDirectory(profile);
     var staging=Directory.CreateTempSubdirectory("DM-outfit-");
     try{
      var skin=Path.Combine(staging.FullName,"local-skin.png");
      var cape=Path.Combine(staging.FullName,"local-cape.png");
      File.Copy(o.cape?baseSkin:FileFor(o),skin);
      if(o.cape||File.Exists(cloak))File.Copy(o.cape?FileFor(o):cloak,cape);
      if(sync)File.WriteAllBytes(skin,RoomSkins.Normalize(File.ReadAllBytes(skin)));
      note.Text="正在配置 CustomSkinLoader…";
      await OfflineSkinInstall.ApplyAsync(staging.FullName,game,player,sync:sync||o.cape&&File.Exists(SharedSkin(player,offline)));
      var flag=SharedSkin(player,offline);
      if(sync){Directory.CreateDirectory(Path.GetDirectoryName(flag)!);File.Copy(skin,flag,true);}
      else if(!o.cape && File.Exists(flag))File.Delete(flag);
      if(o.cape){File.Copy(cape,cloak,true);File.Copy(skin,local,true);}
      else{File.Copy(skin,local,true);File.WriteAllText(local+".name",o.name);}
      Wear(player,offline,o.cape?cloak:local,o.name,o.cape);
     }finally{staging.Delete(true);}
     if(!Has(o,".owned"))Toggle(o,".owned");
     if(own!=null)own.Content="移出衣柜";
     if(!o.cape && chosen==o)Details();
     note.Text=sync?"已启用。双方用此实例重启并通过 DM 房间联机后共享角色名和皮肤。":"已为 "+player+" 配置 "+game.Name+"。重启游戏后按 F5 查看，仅本机可见。";
    }catch(Exception ex){note.Text="应用未完成："+ex.Message;}
    finally{apply.IsEnabled=share.IsEnabled=true;}
   }
   own=B(Has(o,".owned")?"移出衣柜":"加入衣柜",()=>{Toggle(o,".owned");if(section=="皮肤广场")Details();else Refresh();});
   side.Children.Add(own);
   side.Children.Add(note);
  }
  if(section=="皮肤广场"){
   gallery.Children.Remove(cards);
   var scroll=new ScrollViewer{Content=cards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Height=Math.Clamp(ActualHeight-300,190,720)};
   gallery.Children.Insert(1,scroll);
   void Resize(object? sender,SizeChangedEventArgs e)=>scroll.Height=Math.Clamp(ActualHeight-300,190,720);
   root.Loaded+=(_,_)=>SizeChanged+=Resize;
   root.Unloaded+=(_,_)=>SizeChanged-=Resize;
   search.Text=plazaQuery;
   placeholder.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
   pager.Margin=new Thickness(0,6,0,0);
   int? last=null;
   int next=plazaPage;
   double restore=plazaOffset;
   string target=plazaSelection;
   void Pages(bool retry=false){
    pager.Children.Clear();
    void Link(string title,int number){
     var b=Compact(title,()=>Restart(number),number==next);
     b.IsEnabled=number>0&&(!last.HasValue||number<=last);
     pager.Children.Add(b);
    }
    Link("‹",next-1);
    int first=Math.Max(1,Math.Min(next-2,(last??int.MaxValue)-4));
    for(int j=first;j<first+5&&j<=(last??int.MaxValue);j++)Link(j.ToString(),j);
    Link("›",next+1);
    var jump=new TextBox{Text=next.ToString(),Width=50,MaxLength=6,VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Center,ToolTip="输入页码后按回车"};
    void Jump(){
     if(int.TryParse(jump.Text,out int n)&&n>0&&n<=999999&&n<=(last??int.MaxValue))Restart(n);
     else empty.Text=last.HasValue?$"请输入 1 至 {last} 的页码":"请输入有效页码";
    }
    jump.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Jump();};
    pager.Children.Add(jump);pager.Children.Add(Compact("跳转",Jump));
    if(retry)pager.Children.Add(Compact("重试",()=>Restart(next)));
   }
   var hot=Compact("热门",()=>{});var latest=Compact("最新",()=>{});
   tabs.Children.Add(hot);tabs.Children.Add(latest);
   bool newest=plazaNewest;
   var loaded=new HashSet<int>();
   CancellationTokenSource life=new();
   var debounce=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(480)};
   root.Unloaded+=(_,_)=>{debounce.Stop();life.Cancel();};
   Border? selectedCard=null;
   void AddTile(Outfit item,BitmapSource bitmap){
    var stack=S();var tile=new Grid();
    tile.Children.Add(new OutfitView(bitmap,null,false){Height=145});
    var fav=Compact(Has(item,".fav")?"♥":"♡",()=>{});
    fav.Click+=(_,_)=>{Toggle(item,".fav");fav.Content=Has(item,".fav")?"♥":"♡";};
    fav.HorizontalAlignment=HorizontalAlignment.Right;fav.VerticalAlignment=VerticalAlignment.Top;fav.FontSize=18;
    tile.Children.Add(fav);
    stack.Children.Add(new Border{Child=tile,Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(item.color)),CornerRadius=new CornerRadius(8)});
    stack.Children.Add(Center(item.name,13));
    var card=new Border{Child=stack,ToolTip=item.name+" · LittleSkin "+item.id[2..],Background=Brushes.White,BorderBrush=Brushes.Transparent,BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(10),Padding=new Thickness(4),Margin=new Thickness(3),Cursor=System.Windows.Input.Cursors.Hand};
    void Select(){
     if(selectedCard!=null)selectedCard.BorderBrush=Brushes.Transparent;
     plazaSelection=item.id;selectedCard=card;card.BorderBrush=blue;chosen=item;note.Text="";Details();
    }
    card.MouseLeftButtonUp+=(_,_)=>{if(!fav.IsMouseOver)Select();};
    cards.Children.Add(card);
    if(chosen==null||item.id==target)Select();
   }
   async Task Fetch(){
    if(life.IsCancellationRequested)return;
    var token=life.Token;Pages();
    empty.Text="正在加载 LittleSkin…";
    int start=cards.Children.Count;
    try{
     var url="https://littleskin.cn/skinlib/list?filter=skin&page="+next+"&sort="+(newest?"time":"likes")+"&keyword="+Uri.EscapeDataString(search.Text.Trim());
     using var doc=JsonDocument.Parse(await SkinHttp.GetByteArrayAsync(url,token));
     token.ThrowIfCancellationRequested();
     if(doc.RootElement.TryGetProperty("last_page",out var max)&&max.ValueKind==JsonValueKind.Number)last=Math.Max(1,max.GetInt32());
     if(last.HasValue&&next>last){Restart(last.Value);return;}
     if(doc.RootElement.GetProperty("next_page_url").ValueKind!=JsonValueKind.String&&doc.RootElement.GetProperty("data").GetArrayLength()>0)last=next;
     Pages();
     empty.Text="正在读取皮肤图片…";
     var entries=doc.RootElement.GetProperty("data").EnumerateArray().Where(x=>x.GetProperty("public").GetBoolean()&&!x.GetProperty("hd").GetBoolean()&&x.GetProperty("type").GetString() is "steve" or "alex")
       .Select(x=>(id:x.GetProperty("tid").GetInt32(),name:x.GetProperty("name").GetString()??"")).Where(x=>x.id>0&&!loaded.Contains(x.id)).ToList();
     async Task<(Outfit,BitmapSource)?> Download((int id,string name) entry){
      var item=new Outfit("ls"+entry.id,entry.name,new[]{"#dff5e9","#dcebfb","#ffe1eb","#eee2fc"}[entry.id%4],false);
      var path=FileFor(item);
      try{
       if(File.Exists(path))return (item,OutfitView.Read(path));
       using var stream=new MemoryStream(await SkinHttp.GetByteArrayAsync("https://littleskin.cn/raw/"+entry.id,token));
       token.ThrowIfCancellationRequested();
       var bitmap=OutfitView.Decode(stream);
       File.WriteAllBytes(path,stream.ToArray());File.WriteAllText(path+".name",entry.name);
       return (item,bitmap);
      }catch(Exception error) when(!token.IsCancellationRequested){empty.Text="纹理加载失败："+error.Message;return null;}
     }
     foreach(var batch in entries.Chunk(3)){
      var results=await Task.WhenAll(batch.Select(Download));
      token.ThrowIfCancellationRequested();
      foreach(var result in results)if(result is {} pair&&loaded.Add(int.Parse(pair.Item1.id[2..])))AddTile(pair.Item1,pair.Item2);
      if(restore>0){scroll.UpdateLayout();scroll.ScrollToVerticalOffset(restore);scroll.UpdateLayout();if(scroll.ScrollableHeight>=restore)restore=0;}
     }
     if(entries.Count>0&&cards.Children.Count==0)throw new IOException("图片暂时无法读取");
     empty.Text=$"LittleSkin · 第 {next} 页 · "+(cards.Children.Count==0?"本页没有匹配的标准皮肤":$"{cards.Children.Count} 款")+" · 仅使用有权使用的公开皮肤";
    }catch(Exception ex)when(!token.IsCancellationRequested){empty.Text="加载失败："+ex.Message;Pages(true);}
    catch(Exception)when(token.IsCancellationRequested){}
   }
   void Restart(int number=1,bool resume=false){
    debounce.Stop();life.Cancel();life=new();
    if(newest!=plazaNewest||search.Text!=plazaQuery){last=null;number=1;}
    if(!resume){restore=plazaOffset=0;target=plazaSelection="";}
    next=plazaPage=number;plazaQuery=search.Text;plazaNewest=newest;
    hot.Background=!newest?blue:Brushes.White;latest.Background=newest?blue:Brushes.White;
    hot.Foreground=!newest?Brushes.White:Brushes.Black;latest.Foreground=newest?Brushes.White:Brushes.Black;
    loaded.Clear();cards.Children.Clear();selectedCard=null;chosen=null;side.Children.Clear();scroll.ScrollToTop();_=Fetch();
   }
   hot.Click+=(_,_)=>{newest=false;Restart();};latest.Click+=(_,_)=>{newest=true;Restart();};
   scroll.ScrollChanged+=(_,e)=>{if(!life.IsCancellationRequested){

    plazaOffset=scroll.VerticalOffset;
   }};
   search.TextChanged+=(_,_)=>{placeholder.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;debounce.Stop();debounce.Start();};
   debounce.Tick+=(_,_)=>Restart();
   search.KeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Enter)Restart();};
   Restart(next,true);return;
  }
  void Refresh(){
   placeholder.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
   var list=all.Where(o=>section switch{"我的衣柜"=>filter switch{1=>Has(o,".fav"),2=>o.id.StartsWith("dm")&&!o.cape,3=>o.id.StartsWith("u"),_=>Has(o,".owned")||Has(o,".fav")||o.id.StartsWith("u")||o.id.StartsWith("dm")&&!o.cape},"本地导入"=>o.id.StartsWith("u"),_=>o.cape==capes})
    .Where(o=>o.name.Contains(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)&&(section=="我的衣柜"||filter!=2||Has(o,".fav"))).ToList();
   if(filter==1&&section!="我的衣柜")list=list.OrderByDescending(o=>o.id.StartsWith("u")?File.GetLastWriteTimeUtc(FileFor(o)).Ticks:all.IndexOf(o)).ToList();
   if(cards.Children.Count==0&&chosen!=null&&list.Contains(chosen))page=list.IndexOf(chosen)/8;
   page=Math.Clamp(page,0,Math.Max(0,(list.Count-1)/8));
   var shown=list.Skip(page*8).Take(8).ToList();
   if(chosen==null||!shown.Contains(chosen))chosen=shown.FirstOrDefault();
   cards.Children.Clear();cards.Rows=Math.Max(1,(shown.Count+3)/4);pager.Children.Clear();tabs.Children.Clear();note.Text="";
   foreach(string option in section=="我的衣柜"?new[]{"全部","已收藏","内置","本地"}:new[]{"推荐","最新","收藏"}){
    int index=tabs.Children.Count;tabs.Children.Add(Compact(option,()=>{filter=index;page=0;Refresh();},index==filter));
   }
   empty.Text=shown.Count==0?(section=="我的衣柜"?"衣柜为空，去皮肤广场选择喜欢的外观。":importing?"导入 64×64 或 64×32 PNG 皮肤，可在本机试穿。":"没有匹配的外观"):"";
   foreach(var o in shown){
    var stack=S();var tile=new Grid();
    var picture=Preview(o,false);tile.Children.Add(picture);
    var fav=Compact(Has(o,".fav")?"♥":"♡",()=>{Toggle(o,".fav");Refresh();});
    fav.HorizontalAlignment=HorizontalAlignment.Right;fav.VerticalAlignment=VerticalAlignment.Top;fav.FontSize=19;fav.Background=Brushes.Transparent;fav.BorderThickness=new Thickness(0);
    fav.Foreground=Has(o,".fav")?Brushes.IndianRed:Brushes.DarkSlateGray;tile.Children.Add(fav);
    stack.Children.Add(new Border{Child=tile,Background=new SolidColorBrush((Color)ColorConverter.ConvertFromString(o.color)),CornerRadius=new CornerRadius(8)});
    stack.Children.Add(Center(o.name,14));
    var border=new Border{Child=stack,Background=Brushes.White,BorderBrush=chosen==o?blue:Brushes.Transparent,BorderThickness=new Thickness(2),CornerRadius=new CornerRadius(10),Padding=new Thickness(4),Margin=new Thickness(3),Cursor=System.Windows.Input.Cursors.Hand};
    border.MouseLeftButtonUp+=(_,e)=>{if(!fav.IsMouseOver){chosen=o;Refresh();}};
    cards.Children.Add(border);
   }
   if(list.Count>8){
    pager.Children.Add(Compact("上一页",()=>{page--;Refresh();}));
    pager.Children.Add(Center($"  {page+1} / {(list.Count+7)/8}  ",14));
    pager.Children.Add(Compact("下一页",()=>{page++;Refresh();}));
   }
   Details();
  }

  if(importing){
   var imports=S();
   gallery.Children.Insert(1,imports);
   void Import(BitmapSource bitmap,string name){
    var dest=Path.Combine(dir,"u"+Guid.NewGuid().ToString("N")+".png");
    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
    using(var stream=File.Create(dest))encoder.Save(stream);
    File.WriteAllText(dest+".name",name);
    if(body.IsLoaded&&body.Children.Contains(root))ShowWardrobe(body,section);
   }
   imports.Children.Add(B("选择 PNG 文件",()=>{
   var pick=new OpenFileDialog{Filter="PNG|*.png"};if(pick.ShowDialog(this)!=true)return;
   try{Import(OutfitView.Read(pick.FileName),Path.GetFileNameWithoutExtension(pick.FileName));}
   catch(Exception ex){empty.Text="导入失败："+ex.Message;}
   },true));
   imports.Children.Add(T("LittleSkin · 仅导入你有权使用的公开皮肤",14,true));
   var row=new DockPanel();
   var tid=new TextBox{Height=36,VerticalContentAlignment=VerticalAlignment.Center,MaxLength=10,ToolTip="材质编号 TID"};
   var load=B("按 TID 导入",()=>{});
   DockPanel.SetDock(load,Dock.Right);row.Children.Add(load);row.Children.Add(tid);imports.Children.Add(row);
   var info=T("输入皮肤编号 TID，例如材质详情页中的数字。",12);imports.Children.Add(info);
   load.Click+=async (_,_)=>{
    if(!int.TryParse(tid.Text,out var id)||id<=0){info.Text="请输入有效的皮肤编号。";return;}
    load.IsEnabled=false;info.Text="正在获取公开皮肤…";
    try{
     using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(18),MaxResponseContentBufferSize=4194304};
     http.DefaultRequestHeaders.UserAgent.ParseAdd("DMLauncher/1.0");
     using var json=JsonDocument.Parse(await http.GetByteArrayAsync("https://littleskin.cn/skinlib/info/"+id));
     var meta=json.RootElement;
     var hash=meta.GetProperty("hash").GetString();
     if(!meta.GetProperty("public").GetBoolean()||meta.GetProperty("tid").GetInt32()!=id||
        meta.GetProperty("type").GetString() is not ("steve" or "alex")||hash?.Length!=64||!hash.All(Uri.IsHexDigit))throw new InvalidDataException("仅支持公开的玩家皮肤。");
     using var png=new MemoryStream(await http.GetByteArrayAsync("https://littleskin.cn/textures/"+hash));
     Import(OutfitView.Decode(png),"LittleSkin "+id+" · "+meta.GetProperty("name").GetString());
    }catch(Exception ex){info.Text="导入失败："+ex.Message;}
    finally{load.IsEnabled=true;}
   };
  }
  search.TextChanged+=(_,_)=>{page=0;Refresh();};Refresh();
 }
}

public partial class MainWindow
{
 string SharedSkin(string player,bool offline)=>Path.Combine(data,"wardrobe","shared",Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(offline+"|"+player))),"local-skin.png");
 string? SharingPlayer()=>File.Exists(SharedSkin(CurrentIdentity,LauncherSettings.Active.UseOfflineAccount))?CurrentIdentity:null;
 internal static async Task UploadSkin(string token,byte[] skin,bool slim,CancellationToken cancellation,HttpMessageHandler? handler=null)
 {
  using var client=new HttpClient(handler??new HttpClientHandler{AllowAutoRedirect=false});
  using var request=new HttpRequestMessage(HttpMethod.Post,"https://api.minecraftservices.com/minecraft/profile/skins");
  request.Headers.Authorization=new("Bearer",token);
  using var body=new MultipartFormDataContent();
  body.Add(new StringContent(slim?"slim":"classic"),"variant");
  var file=new ByteArrayContent(skin);
  file.Headers.ContentType=new("image/png");
  body.Add(file,"file","skin.png");
  request.Content=body;
  using var response=await client.SendAsync(request,cancellation);
  if(!response.IsSuccessStatusCode)throw new InvalidDataException($"正版皮肤更新失败（HTTP {(int)response.StatusCode}）。请检查皮肤格式和账号权限。");
 }
}
