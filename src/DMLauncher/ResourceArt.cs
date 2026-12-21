using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace DMLauncher;
internal static class ResourceArt
{
 internal static int Category(string category)=>category switch{
  "原版游戏"=>0,"整合包"=>2,"数据包"=>3,"资源包"=>4,"光影包"=>5,_=>1
 };
 static readonly DrawingImage[] Assets = Enumerable.Range(0,12).Select(Build).ToArray();
 internal static Image Icon(int index,int size)=>new(){Source=Assets[index],Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center};
 static DrawingImage Build(int index)
 {
  var drawing=new DrawingGroup();
  using(var dc=drawing.Open())
  {
   dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,32,32));
   switch(index)
   {
    case 0:
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#47ac76")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#33000000")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#47ac76")),null,new Rect(2,1,28,27),8,8);
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22ffffff")),null,Geometry.Parse("M3 10Q3 2 11 2H22Q28 2 29 7L3 18Z"));
     dc.PushTransform(new TranslateTransform(4,3));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffffff")),null,Geometry.Parse("M3 5h18v9h-4v-3h-4v5H9v-4H3Z M4 16h3v3H4Z"));
     dc.Pop();
     break;
    case 1:
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#5978d1")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#33000000")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#5978d1")),null,new Rect(2,1,28,27),8,8);
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22ffffff")),null,Geometry.Parse("M3 10Q3 2 11 2H22Q28 2 29 7L3 18Z"));
     dc.PushTransform(new TranslateTransform(4,3));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffffff")),null,Geometry.Parse("M4 5h6a3 3 0 1 1 5 0h5v6a3 3 0 1 0 0 5v4H4v-5a3 3 0 1 0 0-5Z"));
     dc.Pop();
     break;
    case 2:
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#d78738")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#33000000")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#d78738")),null,new Rect(2,1,28,27),8,8);
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22ffffff")),null,Geometry.Parse("M3 10Q3 2 11 2H22Q28 2 29 7L3 18Z"));
     dc.PushTransform(new TranslateTransform(4,3));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffffff")),null,Geometry.Parse("M2 6l10-4 10 4-10 5ZM3 9l8 4v9l-8-4zm18 0v9l-8 4v-9Z"));
     dc.Pop();
     break;
    case 3:
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#916bc7")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#33000000")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#916bc7")),null,new Rect(2,1,28,27),8,8);
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22ffffff")),null,Geometry.Parse("M3 10Q3 2 11 2H22Q28 2 29 7L3 18Z"));
     dc.PushTransform(new TranslateTransform(4,3));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffffff")),null,Geometry.Parse("M10 3H6v5l-4 4 4 4v5h4v-2H8v-4l-3-3 3-3V5h2ZM14 3h4v5l4 4-4 4v5h-4v-2h2v-4l3-3-3-3V5h-2Z"));
     dc.Pop();
     break;
    case 4:
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#31a0b2")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#33000000")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#31a0b2")),null,new Rect(2,1,28,27),8,8);
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22ffffff")),null,Geometry.Parse("M3 10Q3 2 11 2H22Q28 2 29 7L3 18Z"));
     dc.PushTransform(new TranslateTransform(4,3));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffffff")),null,Geometry.Parse("M2 18l6-9 4 5 4-7 6 11ZM5 5a2 2 0 1 0 4 0 2 2 0 1 0-4 0"));
     dc.Pop();
     break;
    case 5:
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#e7a239")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#33000000")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#e7a239")),null,new Rect(2,1,28,27),8,8);
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22ffffff")),null,Geometry.Parse("M3 10Q3 2 11 2H22Q28 2 29 7L3 18Z"));
     dc.PushTransform(new TranslateTransform(4,3));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffffff")),null,Geometry.Parse("M12 1l3 8 8 3-8 3-3 8-3-8-8-3 8-3Z"));
     dc.Pop();
     break;
    case 6:
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#8a765d")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#33000000")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#8a765d")),null,new Rect(2,1,28,27),8,8);
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22ffffff")),null,Geometry.Parse("M3 10Q3 2 11 2H22Q28 2 29 7L3 18Z"));
     dc.PushTransform(new TranslateTransform(4,3));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffffff")),null,Geometry.Parse("M3 7l13-4 5 5-12 5ZM3 10l6 6 12-5v3L9 19l-6-6Z"));
     dc.Pop();
     break;
    case 7:
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#cd6241")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#33000000")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#cd6241")),null,new Rect(2,1,28,27),8,8);
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22ffffff")),null,Geometry.Parse("M3 10Q3 2 11 2H22Q28 2 29 7L3 18Z"));
     dc.PushTransform(new TranslateTransform(4,3));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffffff")),null,Geometry.Parse("M2 5h13l6 5-5 1-4 5 4 4H6l2-5-6-6Z"));
     dc.Pop();
     break;
    case 8:
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#426195")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#33000000")),null,new Rect(2,3,28,28),8,8);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#426195")),null,new Rect(2,1,28,27),8,8);
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#22ffffff")),null,Geometry.Parse("M3 10Q3 2 11 2H22Q28 2 29 7L3 18Z"));
     dc.PushTransform(new TranslateTransform(4,3));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffffff")),null,Geometry.Parse("M2 6h20l-5 6h-3l-1 5 4 3H6l4-4V11H5Z"));
     dc.Pop();
     break;
    case 9:
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#116458")),null,Geometry.Parse("M2 9 16 2 30 9V24L16 31 2 24Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#56c4aa")),null,Geometry.Parse("M2 8 16 1 30 8 16 15Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2a9e88")),null,Geometry.Parse("M2 8 16 15V29L2 22Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#167968")),null,Geometry.Parse("M16 15 30 8V22L16 29Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#bcf4dc")),null,Geometry.Parse("M11 3.5 25 10.5 21 12.5 7 5.5Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#8edcc3")),null,Geometry.Parse("M21 12.5 25 10.5V16L21 18Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#cfffee")),null,Geometry.Parse("M5 16 11 19V21L5 18Z"));
     break;
    case 10:
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#a95c17")),null,Geometry.Parse("M11 4H21V12L29 25Q31 30 25 30H7Q1 30 3 25L11 12Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffda93")),null,Geometry.Parse("M11 4H20V12L28 25Q29 28 25 28H7Q3 28 4 25L12 12Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#e78919")),null,Geometry.Parse("M9 17Q13 15 17 17T24 18L28 25Q29 28 25 28H7Q3 28 4 25Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffb339")),null,Geometry.Parse("M9 17Q13 15 17 17L13 28H7Q3 28 4 25Z"));
     dc.DrawGeometry(null,new Pen(Brushes.Cornsilk,2),Geometry.Parse("M14 6V12L8 23"));
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#cf7721")),null,new Rect(8,1,16,5),2,2);
     dc.DrawRoundedRectangle(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffbf57")),null,new Rect(8,1,16,3),1.5,1.5);
     dc.DrawEllipse(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#ffe7ad")),null,new Point(19,22),1.6,1.6);
     break;
    case 11:
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6148ac")),null,Geometry.Parse("M2 19 16 12 30 19V24L16 31 2 24Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#9274da")),null,Geometry.Parse("M2 19 16 26V31L2 24Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#b197ef")),null,Geometry.Parse("M2 19 16 12 30 19 16 26Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#7656c5")),null,Geometry.Parse("M2 8 16 1 30 8V13L16 20 2 13Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#a287ee")),null,Geometry.Parse("M2 8 16 15V20L2 13Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#c6b3ff")),null,Geometry.Parse("M2 8 16 1 30 8 16 15Z"));
     dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString("#eee6ff")),null,Geometry.Parse("M2 8 16 1 19 2.5 5 9.5Z"));
     break;
   }
  }
  var image=new DrawingImage(drawing);image.Freeze();return image;
 }
}
