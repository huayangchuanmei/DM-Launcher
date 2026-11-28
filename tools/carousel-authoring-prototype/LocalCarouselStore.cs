using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Media.Imaging;

namespace DMLauncher;

internal enum CarouselClickAction { None, Resource, External }

internal sealed record CarouselResource(string InstanceId, string Category, string Name, string? World = null);

internal sealed record CarouselSlide(string Title, byte[] ImageBytes, bool Enabled = true, bool IsAd = false,
 bool FitEntireImage = false, CarouselClickAction ClickAction = CarouselClickAction.None, string? Url = null, CarouselResource? Resource = null)
{
 [JsonIgnore] public BitmapSource Image { get; init; } = null!;
 [JsonIgnore] public Rect Crop { get; init; } = new(0, 0, 1, 1);
}

internal sealed record CarouselSettings(CarouselSlide[] Slides, bool Autoplay = true, int Interval = 6, bool Thumbnails = true)
{
 public static CarouselSettings Empty { get; } = new([]);
}

internal static class LocalCarouselStore
{
 public const int Capacity = 10;
 const int MaxImageBytes = 8 * 1024 * 1024;
 const int MaxTitleLength = 80;
 const long MaxStoreBytes = 120L * 1024 * 1024;

 public static CarouselSettings Load(string path)
 {
  if (!File.Exists(path)) return CarouselSettings.Empty;
  using var file = File.OpenRead(path);
  if (file.Length > MaxStoreBytes) throw new InvalidDataException("轮播配置超过大小上限。");
  var settings = JsonSerializer.Deserialize<CarouselSettings>(file)
   ?? throw new InvalidDataException("轮播配置为空。");
  Validate(settings);
  return settings with { Slides = settings.Slides.Select(slide => slide with { Image = Decode(slide.ImageBytes) }).ToArray() };
 }

 public static void Save(string path, CarouselSettings settings)
 {
  Validate(settings);
  Directory.CreateDirectory(Path.GetDirectoryName(path)!);
  var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
  try
  {
   using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
   {
    JsonSerializer.Serialize(file, settings);
    file.Flush(flushToDisk: true);
   }
   File.Move(temporary, path, overwrite: true);
  }
  finally
  {
   try { File.Delete(temporary); }
   catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
  }
 }

 public static CarouselSlide Import(string path)
 {
  using var file = File.OpenRead(path);
  if (file.Length is <= 0 or > MaxImageBytes) throw new InvalidDataException("图片需大于 0 且不超过 8 MiB。");
  var bytes = new byte[(int)file.Length];
  file.ReadExactly(bytes);
  var title = Path.GetFileNameWithoutExtension(path).Trim();
  if (title.Length == 0) title = "未命名图片";
  if (title.Length > MaxTitleLength) title = title[..MaxTitleLength];
  return new(title, bytes) { Image = Decode(bytes) };
 }

 static void Validate(CarouselSettings settings)
 {
  if (settings.Slides is null || settings.Slides.Length > Capacity || settings.Interval is not (3 or 6 or 10 or 15))
   throw new InvalidDataException("轮播配置无效。");
  if (settings.Slides.Any(slide => slide is null || string.IsNullOrWhiteSpace(slide.Title)
   || slide.Title.Length > MaxTitleLength || slide.ImageBytes is null || slide.ImageBytes.Length is <= 0 or > MaxImageBytes))
   throw new InvalidDataException("每张图片都需要有效的标题和图片内容。");
  if (settings.Slides.Any(slide => slide.ClickAction switch
  {
   CarouselClickAction.None => false,
   CarouselClickAction.External => !TryWebAddress(slide.Url, out _),
   CarouselClickAction.Resource => slide.Resource is not { } resource || string.IsNullOrWhiteSpace(resource.InstanceId)
    || string.IsNullOrWhiteSpace(resource.Category) || string.IsNullOrWhiteSpace(resource.Name),
   _ => true
  }))
   throw new InvalidDataException("轮播跳转目标无效。");
 }

 public static bool TryWebAddress(string? input, out Uri address)
 {
  address = null!;
  if (input is null || input.Length > 2048 || input.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c == '\\')
   || !(input.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || input.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
   || !Uri.TryCreate(input, UriKind.Absolute, out var parsed) || string.IsNullOrEmpty(parsed.Host)
   || parsed.UserInfo.Length != 0) return false;
  address = parsed;
  return true;
 }

 static BitmapSource Decode(byte[] bytes)
 {
  using var stream = new MemoryStream(bytes, writable: false);
  var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
  if (decoder is not (PngBitmapDecoder or JpegBitmapDecoder))
   throw new InvalidDataException("只支持 PNG 和 JPEG 图片。");
  var frame = decoder.Frames[0];
  if (frame.PixelWidth <= 0 || frame.PixelHeight <= 0 || (long)frame.PixelWidth * frame.PixelHeight > 20_000_000)
   throw new InvalidDataException("图片需小于 2000 万像素。");
  stream.Position = 0;
  var bitmap = new BitmapImage();
  bitmap.BeginInit();
  bitmap.CacheOption = BitmapCacheOption.OnLoad;
  bitmap.StreamSource = stream;
  if (frame.PixelWidth >= frame.PixelHeight) bitmap.DecodePixelWidth = Math.Min(frame.PixelWidth, 1600);
  else bitmap.DecodePixelHeight = Math.Min(frame.PixelHeight, 1600);
  bitmap.EndInit();
  bitmap.Freeze();
  return bitmap;
 }
}
