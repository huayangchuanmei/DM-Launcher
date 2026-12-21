using System.IO;
using System.Text.Json;

namespace DMLauncher;

internal sealed record DownloadTaskRecord(string Id, string Title, string State, string Message, double? Progress, DateTimeOffset Started, string? Directory = null);

internal static class DownloadTasks
{
 static readonly object Gate = new();
 static readonly Dictionary<string, (List<DownloadTaskRecord> Records, Dictionary<string, CancellationTokenSource> Active)> Stores = new(StringComparer.OrdinalIgnoreCase);
 static readonly Dictionary<string, DateTime> LastSave = new();
 static (List<DownloadTaskRecord> Records, Dictionary<string, CancellationTokenSource> Active) Store(string data)
 {
  if (Stores.TryGetValue(data, out var store)) return store;
  var path = Path.Combine(data, "download-tasks.json"); List<DownloadTaskRecord> records = [];
  try { if (File.Exists(path)) records = JsonSerializer.Deserialize<List<DownloadTaskRecord>>(File.ReadAllText(path)) ?? []; }
  catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
  records = records.Select(item => item.State == "Running" ? item with { State = "Interrupted", Message = "上次运行已中断，可重新发起操作；校验通过的下载会复用。" } : item).ToList();
  store = (records, new()); Stores[data] = store; return store;
 }
 internal static IReadOnlyList<DownloadTaskRecord> Snapshot(string data) { lock (Gate) return Store(data).Records.OrderByDescending(item => item.Started).ToArray(); }
 internal static Scope Start(string data, string title, CancellationTokenSource cancellation)
 {
  lock (Gate)
  {
   if(title.Contains("下载")||title.Contains("安装"))
    AvatarEvents.Signal(title.Contains("模组")||title.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)?"mine":title.Contains("资源包")||title.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)?"paint":"cart");
   var store = Store(data); var id = Guid.NewGuid().ToString("N");
   store.Records.Add(new(id, title, "Running", "正在准备…", null, DateTimeOffset.Now)); store.Active[id] = cancellation;
   Save(data, true); return new(data, id);
  }
 }
 internal static void Cancel(string data, string id) { lock (Gate) if (Store(data).Active.TryGetValue(id, out var source)) source.Cancel(); }
 internal static void CancelAll(string data) { lock (Gate) foreach (var source in Store(data).Active.Values.ToArray()) source.Cancel(); }
 internal static void ClearEnded(string data, string? id = null)
 {
  lock (Gate)
  {
   var store = Store(data);
   if (store.Records.RemoveAll(t => (id == null || t.Id == id) && !store.Active.ContainsKey(t.Id)
       && (t.State is "Completed" or "Canceled" or "Interrupted" or "Failed")) > 0)
    Save(data, true);
  }
 }
 static void Save(string data, bool force)
 {
  if (!force && LastSave.TryGetValue(data, out var last) && (DateTime.UtcNow - last).TotalSeconds < 1) return;
  var records = Store(data).Records;
  if (records.Count > 200) records.RemoveAll(item => item.State != "Running" && !records.OrderByDescending(item => item.Started).Take(200).Any(recent => recent.Id == item.Id));
  try
  {
   System.IO.Directory.CreateDirectory(data); var path = Path.Combine(data, "download-tasks.json");
   File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(records)); File.Move(path + ".tmp", path, true); LastSave[data] = DateTime.UtcNow;
  }
  catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
 }
 internal sealed class Scope(string data, string id) : IDisposable, IProgress<string>
 {
  bool ended;
  void Update(Func<DownloadTaskRecord, DownloadTaskRecord> change, bool finish = false)
  {
   lock (Gate)
   {
    var store = Store(data); var index = store.Records.FindIndex(item => item.Id == id);
    if (index < 0 || ended) return;
    store.Records[index] = change(store.Records[index]);
    if (finish) { ended = true; store.Active.Remove(id); }
    Save(data, finish);
   }
  }
  public void Report(string message) => Update(item => item with { Message = message });
  internal void Percent(double? progress) => Update(item => item with { Progress = progress });
  internal void Complete(string? directory = null) => Update(item => item with { State = "Completed", Message = "已完成", Progress = 100, Directory = directory }, true);
  internal void Fail(Exception ex) => Update(item => item with { State = ex is OperationCanceledException ? "Canceled" : "Failed", Message = ex.Message }, true);
  public void Dispose() { if (!ended) Fail(new OperationCanceledException("操作已结束或取消，已校验的下载会保留。")); }
 }
}
