namespace DMLauncher;

// Accessed on the WPF dispatcher. Only cache successful queries, never downloads.
internal sealed class ResourceSessionCache<T>(int limit) where T : class
{
 readonly Dictionary<object,(long At,T Value)> entries = new();
 internal async Task<T> Read(object key, bool refresh, Func<Task<T>> request, CancellationToken token)
 {
  token.ThrowIfCancellationRequested();
  if (!refresh && entries.TryGetValue(key,out var hit) && Environment.TickCount64-hit.At<300_000)
   return hit.Value;
  var value=await request();
  token.ThrowIfCancellationRequested();
  if(entries.Count>=limit && !entries.ContainsKey(key))
   entries.Remove(entries.MinBy(pair=>pair.Value.At).Key);
  entries[key]=(Environment.TickCount64,value);
  return value;
 }
}
public partial class MainWindow
{
 readonly ResourceSessionCache<CommunitySearchResult> searches=new(64);
 readonly ResourceSessionCache<IReadOnlyList<CommunityVersion>> versionLists=new(12);
}
