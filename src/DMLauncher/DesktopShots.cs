using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using Microsoft.Win32;
using Microsoft.VisualBasic.FileIO;

namespace DMLauncher;
public partial class MainWindow
{
 static BitmapImage ShotBitmap(string file,int width){
  using var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
  var image=new BitmapImage();
  image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=width;
  image.StreamSource=input;image.EndInit();image.Freeze();return image;
 }
 void RecentShots(StackPanel body,GameInstance instance){
  var header=new DockPanel();
  var all=B("查看全部 ›",()=>{});all.Foreground=blue;all.Visibility=Visibility.Collapsed;
  DockPanel.SetDock(all,Dock.Right);header.Children.Add(all);
  var label=T("最近截屏",19,true);label.VerticalAlignment=VerticalAlignment.Center;
  var galleryIcon=Glyph("\uEB9F",23);galleryIcon.Foreground=blue;galleryIcon.Margin=new Thickness(0,0,9,0);
  header.Children.Add(galleryIcon);label.Margin=new Thickness(0);header.Children.Add(label);body.Children.Add(header);
  var strip=new UniformGrid{Rows=1,Height=154,Margin=new Thickness(0,10,0,16)};
  body.Children.Add(strip);
  var files=new List<FileInfo>();
  string dir=InstancePaths.Inside(InstancePaths.Game(instance),"screenshots");
  void Read(){
   files.Clear();
   if(!Directory.Exists(dir))return;
   files.AddRange(new DirectoryInfo(dir).EnumerateFiles("*.png")
    .Where(f=>!f.Attributes.HasFlag(FileAttributes.ReparsePoint)).OrderByDescending(f=>f.LastWriteTimeUtc));
  }
  Button Tile(FileInfo file,Window owner){
   var image=new Image{Stretch=Stretch.UniformToFill};
   var grid=new Grid{Height=142,ClipToBounds=true,Background=Brushes.Black};grid.Children.Add(image);
   grid.SizeChanged+=(_,_)=>grid.Clip=new RectangleGeometry(new Rect(grid.RenderSize),10,10);
   var stamp=T(file.LastWriteTime.ToString("yyyy-MM-dd HH:mm"),12);stamp.Foreground=Brushes.White;
   grid.Children.Add(new Border{Child=stamp,Background=new SolidColorBrush(Color.FromArgb(145,0,0,0)),Padding=new Thickness(7,3,7,3),VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Left});
   var b=B("",()=>Preview(owner,file));b.Content=grid;b.Padding=new Thickness(0);b.Margin=new Thickness(3);b.Height=146;
   b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.VerticalContentAlignment=VerticalAlignment.Stretch;
   b.ToolTip=file.Name;
   b.Loaded+=async (_,_)=>{
    if(image.Source!=null)return;
    try{image.Source=await Task.Run(()=>ShotBitmap(file.FullName,520));}
    catch(Exception){stamp.Text="图片暂不可读";}
   };
   return b;
  }
  void Refresh(){
   strip.Children.Clear();
   try{Read();}catch(Exception ex){label.Text="无法读取截屏";label.ToolTip=ex.Message;all.Visibility=Visibility.Collapsed;return;}
   all.Visibility=files.Count>0?Visibility.Visible:Visibility.Collapsed;
   label.Text="最近截屏"+(files.Count>0?"   "+files.Count:"");
   foreach(var file in files.Take(3))strip.Children.Add(Tile(file,this));
   if(files.Count==0){
    var caption=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
    var camera=Glyph("\uE722",32);camera.Foreground=Brushes.White;camera.HorizontalAlignment=HorizontalAlignment.Center;
    camera.Margin=new Thickness(0,8,0,5);caption.Children.Add(camera);
    foreach(var line in new[]{T("记录你的冒险时刻",23,true),T("在游戏中按 F2，留下第一张截屏",15)}){
     line.Foreground=Brushes.White;line.HorizontalAlignment=HorizontalAlignment.Center;caption.Children.Add(line);
    }
    var art=new ImageBrush(new BitmapImage(new Uri("pack://application:,,,/DMLauncher;component/assets/shot_sunset.png"))){Stretch=Stretch.UniformToFill};
    strip.Children.Add(new Border{CornerRadius=new CornerRadius(12),Background=art,Child=new Border{CornerRadius=new CornerRadius(12),Background=new SolidColorBrush(Color.FromArgb(105,12,10,40)),Child=caption}});
   }
  }
  var style=(Style)new ResourceDictionary{Source=new Uri("/DMLauncher;component/ShotStyles.xaml",UriKind.Relative)}["ShotAction"];
  SolidColorBrush Ink(uint rgb)=>new(Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
  var purple=Ink(0x6939eb);var dark=Ink(0x17223b);
  TextBlock Text(string value,double size=14,bool bold=false)=>new(){Text=value,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=dark,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  Button ActionButton(string text,string icon,Action run,Brush? fg=null,Brush? bg=null){
   var button=new Button{Style=style,Foreground=fg??dark,Background=bg??Brushes.Transparent};
   var row=new StackPanel{Orientation=Orientation.Horizontal};
   if(icon.Length>0){FrameworkElement glyph=icon=="\uE8B7"?FolderIcon(17):Glyph(icon,17);if(glyph is TextBlock symbol)symbol.Foreground=button.Foreground;glyph.Margin=new Thickness(0,0,text.Length==0?0:7,0);row.Children.Add(glyph);}
   if(text.Length>0){var label=Text(text,14,true);label.Foreground=button.Foreground;row.Children.Add(label);}
   button.Content=row;button.Click+=(_,_)=>run();
   System.Windows.Automation.AutomationProperties.SetName(button,text);
   return button;
  }
  void Guard(Window owner,Action run){
   try{run();}catch(Exception ex){MessageBox.Show(owner,ex.Message,"截屏操作失败");}
  }
  void SaveShot(Window owner,FileInfo file){
   var picker=new SaveFileDialog{FileName=file.Name,Filter="PNG 图片|*.png"};
   if(picker.ShowDialog(owner)==true&&!string.Equals(picker.FileName,file.FullName,StringComparison.OrdinalIgnoreCase))
    File.Copy(file.FullName,picker.FileName,true);
  }
  void Reveal(FileInfo file)=>System.Diagnostics.Process.Start("explorer.exe","/select,\""+file.FullName+"\"");
  void Recycle(FileInfo file)=>FileSystem.DeleteFile(file.FullName,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);
  void Preview(Window owner,FileInfo first){
   AvatarEvents.Signal("camera");
   int index=files.IndexOf(first);if(index<0)return;
   var win=new Window{Owner=owner,Title="截屏预览",WindowStyle=WindowStyle.None,WindowState=WindowState.Maximized,Background=Ink(0x09090c),ShowInTaskbar=false};
   var layout=new DockPanel{Margin=new Thickness(12)};
   var info=Text("",15,true);info.Foreground=Brushes.White;info.HorizontalAlignment=HorizontalAlignment.Center;
   var top=new Grid{Margin=new Thickness(0,0,0,10)};
   var exit=ActionButton("返回相册","\uE72B",win.Close,Brushes.White);exit.HorizontalAlignment=HorizontalAlignment.Left;
   var close=ActionButton("","\uE711",win.Close,Brushes.White);close.HorizontalAlignment=HorizontalAlignment.Right;close.ToolTip="关闭";
   top.Children.Add(exit);top.Children.Add(info);top.Children.Add(close);
   DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
   var tools=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Center};
   var dock=new Border{Child=tools,Background=Ink(0x24242c),CornerRadius=new CornerRadius(24),Padding=new Thickness(7,5,7,5),HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,12,0,4)};
   DockPanel.SetDock(dock,Dock.Bottom);layout.Children.Add(dock);
   var pic=new Image{Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
   var scroll=new ScrollViewer{Content=pic,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   Button Arrow(string icon,string name){
    var b=ActionButton("",icon,()=>{},Brushes.White);b.Padding=new Thickness(0);b.ToolTip=name;
    System.Windows.Automation.AutomationProperties.SetName(b,name);
    var arrowContent=(UIElement)b.Content;b.Content=null;
    var circle=new Border{Width=44,Height=44,Background=Ink(0x282830),CornerRadius=new CornerRadius(22),Child=arrowContent};
    b.Content=circle;b.VerticalAlignment=VerticalAlignment.Center;if(files.Count==1)b.Visibility=Visibility.Collapsed;return b;
   }
   var prev=Arrow("\uE76B","上一张");var next=Arrow("\uE76C","下一张");
   DockPanel.SetDock(next,Dock.Right);layout.Children.Add(prev);layout.Children.Add(next);layout.Children.Add(scroll);
   var percent=Text("",14,true);percent.Foreground=Brushes.White;
   double zoom=1;
   void Resize(){
    if(pic.Source is not BitmapSource img||scroll.ActualWidth<20||scroll.ActualHeight<20)return;
    var ratio=zoom*Math.Min(scroll.ActualWidth/img.PixelWidth,scroll.ActualHeight/img.PixelHeight);
    pic.Width=img.PixelWidth*ratio;pic.Height=img.PixelHeight*ratio;
    percent.Text=zoom.ToString("0%");
   }
   void Zoom(double factor){zoom=Math.Clamp(zoom*factor,1,8);Resize();}
   void Move(int by){
    if(index+by<0||index+by>=files.Count)return;
    index+=by;zoom=1;scroll.ScrollToHome();
    prev.Visibility=next.Visibility=files.Count==1?Visibility.Collapsed:Visibility.Visible;prev.IsEnabled=index>0;next.IsEnabled=index+1<files.Count;
    info.Text=$"{index+1} / {files.Count}     ·     {files[index].LastWriteTime:yyyy-MM-dd HH:mm:ss}";
    pic.Source=null;
    Guard(win,()=>{pic.Source=ShotBitmap(files[index].FullName,0);Resize();});
   }
   prev.Click+=(_,_)=>Move(-1);next.Click+=(_,_)=>Move(1);
   void Copy()=>Guard(win,()=>Clipboard.SetImage((BitmapSource)pic.Source));
   tools.Children.Add(ActionButton("","\uE71F",()=>Zoom(1/1.2),Brushes.White));
   tools.Children.Add(percent);
   tools.Children.Add(ActionButton("","\uE8A3",()=>Zoom(1.2),Brushes.White));
   tools.Children.Add(ActionButton("另存为","\uE896",()=>Guard(win,()=>SaveShot(win,files[index])),Brushes.White));
   tools.Children.Add(ActionButton("复制图片","\uE8C8",Copy,Ink(0xcab5ff)));
   tools.Children.Add(ActionButton("打开位置","\uE8B7",()=>Guard(win,()=>Reveal(files[index])),Brushes.White));
   tools.Children.Add(ActionButton("删除","\uE74D",()=>Guard(win,()=>{
    if(MessageBox.Show(win,"将此截屏移到回收站？","删除截屏",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
    Recycle(files[index]);files.RemoveAt(index);
    if(files.Count==0)win.Close();else{index=Math.Min(index,files.Count-1);Move(0);}
   }),Ink(0xff8787)));
   scroll.SizeChanged+=(_,_)=>Resize();
   scroll.PreviewMouseWheel+=(_,e)=>{Zoom(e.Delta>0?1.2:1/1.2);e.Handled=true;};
   win.PreviewKeyDown+=(_,e)=>{
    if(e.Key==Key.Escape)win.Close();else if(e.Key==Key.Left)Move(-1);else if(e.Key==Key.Right)Move(1);
    else if(e.Key==Key.C&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control))Copy();else return;e.Handled=true;
   };
   win.Content=layout;win.Loaded+=(_,_)=>Move(0);win.ShowDialog();
   if(owner==this)Refresh();
  }
  all.Click+=(_,_)=>{
   var work=SystemParameters.WorkArea;
   var album=new Window{Owner=this,Title=instance.Name+" · 游戏截屏",Width=Math.Min(1050,Math.Min(work.Width*.96,Math.Max(720,ActualWidth*.91))),
    MaxHeight=work.Height*.88,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,
    Background=Brushes.Transparent,WindowStyle=WindowStyle.None,AllowsTransparency=true,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false};
   var page=new DockPanel();
   album.Content=new Border{Child=page,CornerRadius=new CornerRadius(16),Background=Brushes.White,BorderThickness=new Thickness(1),BorderBrush=Ink(0xd9d3ed)};
   var head=new DockPanel{Margin=new Thickness(22,16,16,14)};
   head.MouseLeftButtonDown+=(_,e)=>{if(e.ButtonState==MouseButtonState.Pressed)album.DragMove();};
   DockPanel.SetDock(head,Dock.Top);page.Children.Add(head);
   var right=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
   DockPanel.SetDock(right,Dock.Right);head.Children.Add(right);
   var icon=Glyph("\uEB9F",33);icon.Foreground=purple;icon.Margin=new Thickness(0,0,12,0);head.Children.Add(icon);
   var titles=new StackPanel();var titleLine=new StackPanel{Orientation=Orientation.Horizontal};
   titleLine.Children.Add(Text("游戏截屏",22,true));
   var total=Text("",14,true);total.Foreground=purple;
   titleLine.Children.Add(new Border{Child=total,Padding=new Thickness(10,2,10,2),Background=Ink(0xeee9ff),CornerRadius=new CornerRadius(14),Margin=new Thickness(12,3,0,3)});
   titles.Children.Add(titleLine);var subtitle=Text(instance.Name,13);subtitle.Foreground=Ink(0x666c80);titles.Children.Add(subtitle);head.Children.Add(titles);
   var bottom=new DockPanel{Margin=new Thickness(20,9,20,9),MinHeight=36};
   var footer=new Border{Child=bottom,Background=Ink(0xf1eeff),CornerRadius=new CornerRadius(0,0,15,15)};
   DockPanel.SetDock(footer,Dock.Bottom);page.Children.Add(footer);
   var list=new StackPanel{VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(16,0,16,10)};
   var scroll=new ScrollViewer{Content=list,MaxHeight=Math.Max(120,album.MaxHeight-155),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   page.Children.Add(scroll);
   bool multi=false,newest=true;
   var chosen=new HashSet<FileInfo>();
   var marks=new Dictionary<FileInfo,(Border frame,Border badge)>();
   var selectedCount=Text("",16,true);selectedCount.Foreground=purple;
   var batch=new WrapPanel();
   var selectAll=ActionButton("全选","",()=>{});
   var menus=new List<Button>();
   var thumbCache=new Dictionary<FileInfo,BitmapImage>();
   void Update(){
    foreach(var menu in menus)menu.Visibility=multi?Visibility.Hidden:Visibility.Visible;
    selectedCount.Text=$"已选 {chosen.Count} 张";batch.IsEnabled=chosen.Count>0;
    foreach(var pair in marks){
     bool on=chosen.Contains(pair.Key);
     pair.Value.frame.BorderBrush=on?purple:Brushes.Transparent;
     var badge=pair.Value.badge;
     badge.Visibility=multi?Visibility.Visible:Visibility.Collapsed;
     badge.Background=on?purple:new SolidColorBrush(Color.FromArgb(90,0,0,0));
     badge.Child.Visibility=on?Visibility.Visible:Visibility.Hidden;
    }
   }
   void Toggle(FileInfo file){if(!chosen.Add(file))chosen.Remove(file);Update();}
   int shown=0;
   DateTime? day=null;
   WrapPanel? row=null;
   void Remove(IEnumerable<FileInfo> items){
    var group=items.ToArray();
    if(group.Length==0||MessageBox.Show(album,$"将这 {group.Length} 张截屏移到回收站？","删除截屏",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
    try{foreach(var f in group){Recycle(f);files.Remove(f);chosen.Remove(f);}}
    finally{if(files.Count==0)album.Close();else Draw();}
   }
   void CopyFiles()=>Guard(album,()=>{
    if(chosen.Count==0)return;
    var group=new System.Collections.Specialized.StringCollection();
    group.AddRange(chosen.Select(f=>f.FullName).ToArray());Clipboard.SetFileDropList(group);
    selectedCount.Text=$"已复制 {chosen.Count} 张";
   });
   batch.Children.Add(ActionButton("复制文件","\uE8C8",CopyFiles,Brushes.White,purple));
   batch.Children.Add(ActionButton("另存为","\uE8B7",()=>Guard(album,()=>{
    var picker=new OpenFolderDialog{Title="保存截屏到文件夹"};
    if(picker.ShowDialog(album)!=true)return;
    foreach(var f in chosen){
     string target=Path.Combine(picker.FolderName,f.Name);
     for(int i=1;File.Exists(target);i++)target=Path.Combine(picker.FolderName,$"{Path.GetFileNameWithoutExtension(f.Name)} ({i}).png");
     File.Copy(f.FullName,target);
    }
    selectedCount.Text=$"已保存 {chosen.Count} 张";
   }),dark,Brushes.White));
   batch.Children.Add(ActionButton("删除","\uE74D",()=>Guard(album,()=>Remove(chosen)),Ink(0xb32036),Ink(0xffe1e6)));
   selectAll.Click+=(_,_)=>{if(chosen.Count==files.Count)chosen.Clear();else chosen.UnionWith(files);Update();};
   void SetMode(bool value){
    multi=value;chosen.Clear();right.Children.Clear();bottom.Children.Clear();
    if(multi){
     right.Children.Add(selectAll);
     right.Children.Add(ActionButton("取消多选","",()=>SetMode(false),purple,Ink(0xeee9ff)));
     DockPanel.SetDock(batch,Dock.Right);bottom.Children.Add(batch);bottom.Children.Add(selectedCount);
    }else{
     var open=ActionButton("打开文件夹","\uE8B7",()=>Guard(album,()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir){UseShellExecute=true})));
     open.BorderBrush=Ink(0xd4cfe5);right.Children.Add(open);
     right.Children.Add(ActionButton("多选","",()=>SetMode(true),Brushes.White,purple));
     bottom.Children.Add(Text("单击预览，右键查看更多操作",13));
    }
    right.Children.Add(ActionButton("","\uE711",album.Close));
    Update();
   }
   FrameworkElement Card(FileInfo f,double width){
    var cell=new StackPanel{Width=width,Margin=new Thickness(5,0,5,10)};
    var photo=new Grid{Background=Ink(0xeae7fb)};
    var img=new Image{Stretch=Stretch.UniformToFill};
    photo.Children.Add(img);
    var check=Glyph("\uE73E",14);check.Foreground=Brushes.White;check.HorizontalAlignment=HorizontalAlignment.Center;
    var badge=new Border{Child=check,CornerRadius=new CornerRadius(13),BorderThickness=new Thickness(2),BorderBrush=Brushes.White,
     Width=25,Height=25,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(10)};
    photo.Children.Add(badge);
    var frame=new Border{BorderThickness=new Thickness(3),CornerRadius=new CornerRadius(12),Child=photo};
    marks[f]=(frame,badge);
    photo.SizeChanged+=(_,_)=>photo.Clip=new RectangleGeometry(new Rect(photo.RenderSize),9,9);
    var tile=new Button{Style=style,Padding=new Thickness(0),Margin=new Thickness(0),BorderThickness=new Thickness(0),Content=frame,ToolTip=f.Name};
    frame.Width=width;frame.Height=width*9/16;
    tile.Click+=(_,_)=>{
     if(multi){Toggle(f);return;}
     int before=files.Count;Preview(album,f);
     if(files.Count==0)album.Close();else if(before!=files.Count)Draw();
    };
    cell.Children.Add(tile);
    var line=new DockPanel{Margin=new Thickness(6,0,0,0)};
    var menu=new ContextMenu();
    void Item(string label,Action run){
     var item=new MenuItem{Header=label};item.Click+=(_,_)=>Guard(album,run);menu.Items.Add(item);
    }
    Item("复制图片",()=>Clipboard.SetImage(ShotBitmap(f.FullName,0)));
    Item("另存为",()=>SaveShot(album,f));Item("打开位置",()=>Reveal(f));Item("删除",()=>Remove([f]));
    tile.ContextMenu=menu;tile.ContextMenuOpening+=(_,e)=>e.Handled=multi;
    var more=ActionButton("","\uE712",()=>{menu.PlacementTarget=tile;menu.IsOpen=true;});
    menus.Add(more);DockPanel.SetDock(more,Dock.Right);line.Children.Add(more);
    var clock=Glyph("\uE823",14);clock.Foreground=Ink(0x646982);clock.Margin=new Thickness(0,0,7,0);line.Children.Add(clock);
    line.Children.Add(Text(f.LastWriteTime.ToString("HH:mm:ss"),14,true));cell.Children.Add(line);
    if(thumbCache.TryGetValue(f,out var bitmap))img.Source=bitmap;
    else img.Loaded+=async (_,_)=>{
     try{
      var bmp=await Task.Run(()=>ShotBitmap(f.FullName,520));
      if(!img.IsLoaded)return;
      if(thumbCache.Count>=48)thumbCache.Remove(thumbCache.Keys.First());
      thumbCache[f]=bmp;img.Source=bmp;
     }catch(Exception){tile.ToolTip="图片暂不可读";}
    };
    return cell;
   }
   void Append(){
    int end=Math.Min(files.Count,shown+24);
    var width=Math.Floor((album.Width-36-SystemParameters.VerticalScrollBarWidth)/(album.Width<690?2:3))-10;
    for(;shown<end;shown++){
     var f=files[shown];
     if(day!=f.LastWriteTime.Date){
      day=f.LastWriteTime.Date;
      var group=new DockPanel{Margin=new Thickness(5,4,5,8),MinHeight=36};
      if(shown==0){
       var sort=ActionButton(newest?"最新优先":"最早优先","\uE70D",()=>{newest=!newest;files.Reverse();Draw();});
       DockPanel.SetDock(sort,Dock.Right);group.Children.Add(sort);
      }
      group.Children.Add(Text(day.Value.ToString("yyyy 年 M 月 d 日"),17,true));list.Children.Add(group);
      row=new WrapPanel();list.Children.Add(row);
     }
     row!.Children.Add(Card(f,width));
    }
    Update();
   }
   void Draw(){
    total.Text=files.Count+" 张";list.Children.Clear();marks.Clear();menus.Clear();shown=0;day=null;
    scroll.ScrollToTop();Append();
   }
   scroll.ScrollChanged+=(_,_)=>{if(shown<files.Count&&scroll.VerticalOffset+160>=scroll.ScrollableHeight)Append();};
   album.PreviewKeyDown+=(_,e)=>{
    if(e.Key==Key.Escape){if(multi)SetMode(false);else album.Close();}
    else if(multi&&e.Key==Key.C&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control))CopyFiles();
    else if(multi&&e.Key==Key.A&&Keyboard.Modifiers.HasFlag(ModifierKeys.Control)){chosen.UnionWith(files);Update();}
    else return;e.Handled=true;
   };
   SetMode(false);Draw();album.ShowDialog();Refresh();
  };
  Refresh();
 }
}
