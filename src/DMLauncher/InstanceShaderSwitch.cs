using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace DMLauncher;
public partial class MainWindow
{
 readonly HashSet<string> shaderWork=new(StringComparer.OrdinalIgnoreCase);
 void AddShaderControls(Panel footer,GameInstance game){
  string root=InstancePaths.Game(game);
  var state=DesktopShaderState.Read(root);
  string current;
  try{current=DesktopShaderState.Current(root);}catch(Exception e){footer.Children.Add(T(e.Message));return;}
  bool active;
  try{active=current.Length>0 && current!="OFF" && LocalResourceOperations.HasShaderSupport(game);}
  catch(Exception e){footer.Children.Add(T(e.Message));return;}
  var mode=state?.Pack==current?state.Mode:active?"Manual":"Auto";
  var modes=new Dictionary<string,string>{
   ["Auto"]="智能匹配",["Low"]="极致流畅",["Balanced"]="自然均衡",["Shadows"]="高清光影",
   ["complementary-reimagined"]="Complementary Reimagined",["complementary-unbound"]="Complementary Unbound",["bsl-shaders"]="BSL",["Manual"]="自定义光影包"
  };
  DesktopGpu? gpu=null;
  DesktopGpu Probe()=>gpu??=DesktopGpu.Detect(LauncherSettings.Load(data,game.Id));
  var toggle=B("一键启动光影",()=>{});
  var content=new StackPanel{Orientation=Orientation.Horizontal};
  content.Children.Add(new TextBlock{Text="✦  一键启动光影",FontSize=15,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center});
  content.Children.Add(new Border{Width=38,Height=21,Margin=new Thickness(10,0,0,0),CornerRadius=new CornerRadius(12),
   Background=active?blue:Brushes.Gray,Child=new Border{Width=15,Height=15,Margin=new Thickness(3),CornerRadius=new CornerRadius(9),Background=Brushes.White,HorizontalAlignment=active?HorizontalAlignment.Right:HorizontalAlignment.Left}});
  toggle.Content=content;toggle.Background=Brushes.Transparent;toggle.BorderBrush=Brushes.Transparent;
  toggle.ToolTip=(active?current+" · 点击关闭，保留光影文件":"点击开启光影")+"\n"+(state?.Pack==current?state.Status:"");
  var select=B(modes.GetValueOrDefault(mode??"","智能匹配")+"  ⌄",()=>{});
  select.Foreground=blue;select.BorderBrush=Brushes.Transparent;
  footer.Children.Add(toggle);footer.Children.Add(select);
  async Task Apply(string choice,bool disable=false){
   if(choice=="Manual"&&!disable){
    if(current.Length==0 && !string.IsNullOrEmpty(state?.Previous) && GameRepairGuard.ActiveGames([root]).Count==0){
     try{LocalResourceOperations.SelectShader(game,state.Previous);ShowInstancePage("概览");return;}
     catch(Exception){Status.Text="上次的光影不可用，请重新选择。";}
    }
    ShowInstancePage("光影");return;
   }
   if(!shaderWork.Add(root))return;
   toggle.IsEnabled=select.IsEnabled=false;
   var message=T("正在检查光影组件和游戏版本…",15);
   var progress=new ProgressBar{Height=7,IsIndeterminate=true,Margin=new Thickness(0,14,0,4)};
   var panel=new StackPanel{Margin=new Thickness(24)};
   panel.Children.Add(T(disable?"正在关闭光影":"正在准备光影",20,true));
   panel.Children.Add(message);panel.Children.Add(progress);
   var busy=new Window{Owner=this,Content=panel,Width=440,SizeToContent=SizeToContent.Height,
    WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,
    Title="DM Launcher · 光影"};
   bool working=true;
   busy.Closing+=(_,e)=>e.Cancel=working;
   void Finish(){working=false;busy.Close();}
   busy.Show();
   async Task Report(string text){
    Status.Text=message.Text=text;
    await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
   }
   try{
    await Report("检查游戏状态和加载器…");
    if(GameRepairGuard.ActiveGames([root]).Count!=0)throw new IOException("请先退出游戏再调整光影。");
    if(!Directory.Exists(game.GameDirectory))throw new IOException("游戏目录不可用。");
    var previous=DesktopShaderState.Current(root);
    if(disable){
     LocalResourceOperations.SelectShader(game,null);
     new DesktopShaderState(choice,"",previous,"已关闭").Save(root);
     Status.Text="光影已关闭，文件已保留";return;
    }
    using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(10));
    async Task<string> Install(string slug,bool pack){
     await Report("匹配兼容版本 · "+slug);
     var release=await CommunityResourceSearch.ShaderRelease(slug,game,pack,timeout.Token);
     await Report("下载并校验 "+release.Files[0].Name);
     await CommunityInstallFlow.InstallAsync(data,pack?"光影包":"Mod",release,release.Files[0],game,null,null,timeout.Token);
     return release.Files[0].Name;
    }
    if(!LocalResourceOperations.HasShaderSupport(game)){
     var slug=game.Loader.ToLowerInvariant() switch{
      "fabric" or "quilt" or "neoforge"=>"iris","forge"=>"oculus",
      _=>throw new IOException("当前实例缺少兼容加载器。请通过「安装版本」安装支持此游戏版本的 Fabric 或 Forge 实例，再开启光影。")};
     var mod=LocalModCatalog.Read(root).FirstOrDefault(m=>!m.Enabled&&m.FileName.StartsWith(slug+"-",StringComparison.OrdinalIgnoreCase));
     if(mod!=null)LocalResourceOperations.ToggleMod(game,mod,true);
     else await Install(slug,false);
    }
    await Report("正在匹配显卡并准备光影包…");
    var tier=choice=="Auto"?Probe().Tier:choice;
    string name;
    if(tier is "Low" or "Balanced" or "Shadows"){
     if(Version.TryParse(game.Version,out var version)&&version<new Version(1,12))throw new IOException("内置光影需要 1.12 或更新版本，请手动选择适配包。");
     name=DesktopShaderState.Install(root,tier);
    }else name=await Install(tier,true);
    if(GameRepairGuard.ActiveGames([root]).Count!=0||DesktopShaderState.Current(root)!=previous)
     throw new IOException("游戏或光影配置已经变化，请退出游戏后重新选择。");
    await Report("正在保存光影设置，下次启动游戏生效…");
    LocalResourceOperations.SelectShader(game,name);
    var backup=previous==name?state?.Previous??"":previous;
    new DesktopShaderState(choice,name,backup,"待启动验证").Save(root);
    Status.Text="已选择 "+modes[tier]+" · "+name+"，待启动验证";
   }catch(Exception ex){Finish();MessageBox.Show(this,ex.Message,"光影切换未完成");}
   finally{
    if(working)Finish();
    shaderWork.Remove(root);toggle.IsEnabled=select.IsEnabled=true;
    if(toggle.IsLoaded && library?.Selected?.Id==game.Id)ShowInstancePage("概览");
   }
  }
  toggle.Click+=async (_,_)=>await Apply(mode??"Auto",active);
  select.Click+=(_,_)=>{
   var hw=Probe();var menu=new ContextMenu{PlacementTarget=select,Placement=PlacementMode.Bottom};
   menu.Items.Add(new MenuItem{Header=$"{hw.Name} · 显存 {hw.MemoryMb} MB · {hw.Width} × {hw.Height}",IsEnabled=false});
   if(state?.Pack==current)menu.Items.Add(new MenuItem{Header=state.Status,IsEnabled=false});
   foreach(var pair in modes){
    if(pair.Key=="complementary-reimagined")menu.Items.Add(new Separator());
    var label=pair.Value+(pair.Key=="Auto"?" · 推荐"+modes[hw.Tier]:pair.Key is "Low" or "Balanced" or "Shadows"?" · 内置 MakeUp":pair.Key=="Manual"?"":" · 在线安装");
    var item=new MenuItem{Header=label,IsChecked=pair.Key==mode};
    item.Click+=async (_,_)=>await Apply(pair.Key);menu.Items.Add(item);
   }
   var retry=new MenuItem{Header="重新检测并匹配"};retry.Click+=async (_,_)=>{gpu=null;await Apply("Auto");};menu.Items.Add(retry);
   menu.IsOpen=true;
  };
 }
}
