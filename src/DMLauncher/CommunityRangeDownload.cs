using System.IO;
using System.Net;
using System.Net.Http;

namespace DMLauncher;

internal static partial class CommunityResourceDownload
{
 const int ChunkSize=4*1024*1024;
 static readonly SemaphoreSlim RangeSlots=new(12);
 internal static TimeSpan TransferBudget(long size)=>TimeSpan.FromSeconds(Math.Clamp(size/65536d,480,7200));

 static async Task DownloadPartsAsync(string path,long length,List<Uri> sources,bool pack,HttpClient? client,
  CancellationToken token,Action<int> report,Action<string>? retry)
 {
  using var output=File.OpenHandle(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,FileOptions.Asynchronous|FileOptions.RandomAccess);
  var gate=new object();
  int count=(int)((length+ChunkSize-1)/ChunkSize);
  // Confirm byte ranges before opening parallel requests. Use the probe as the first piece.
  const int probeSize=128*1024;
  await ReadPart(0,probeSize-1,token).ConfigureAwait(false);
  await Parallel.ForEachAsync(Enumerable.Range(0,count),
   new ParallelOptions{MaxDegreeOfParallelism=8,CancellationToken=token},
   (i,ct)=>ReadPart(i==0?probeSize:(long)i*ChunkSize,Math.Min(length,(long)(i+1)*ChunkSize)-1,ct)).ConfigureAwait(false);

  async ValueTask ReadPart(long position,long end,CancellationToken ct)
  {
   byte[] buffer=new byte[81920];
   for(int attempt=0;position<=end;attempt++){
    await RangeSlots.WaitAsync(ct).ConfigureAwait(false);
    try{
     var source=sources[attempt%sources.Count];
     if(attempt>0)retry?.Invoke(source.Host);
     using var response=await FetchAsync(source,ct,client,position,pack,end).ConfigureAwait(false);
     response.EnsureSuccessStatusCode();
     var range=response.Content.Headers.ContentRange;
     if(response.StatusCode!=HttpStatusCode.PartialContent||range?.Unit!="bytes"||range.From!=position||range.To!=end||range.Length!=length)
      throw new InvalidDataException("服务器不支持指定分段");
     using var input=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
     using var idle=CancellationTokenSource.CreateLinkedTokenSource(ct);
     long start=position,at=Environment.TickCount64;
     while(position<=end){
      idle.CancelAfter(TimeSpan.FromSeconds(10));
      int n=await input.ReadAsync(buffer.AsMemory(0,(int)Math.Min(buffer.Length,end-position+1)),idle.Token).ConfigureAwait(false);
      if(n==0)throw new EndOfStreamException();
      await RandomAccess.WriteAsync(output,buffer.AsMemory(0,n),position,ct).ConfigureAwait(false);
      position+=n;
      if(client==null)DownloadRate.Add(n);
      lock(gate)report(n);
      long elapsed=Environment.TickCount64-at;
      if(attempt==0&&elapsed>12000&&position-start<elapsed*48&&end-position>524288)
       throw new IOException("分段低速，重新连接");
     }
    }catch(Exception ex) when(!ct.IsCancellationRequested&&attempt<2&&ex is HttpRequestException or IOException or OperationCanceledException){
     // Resume only the unfinished tail. Invalid Content-Range goes straight to serial mode.
    }finally{RangeSlots.Release();}
   }
  }
 }
}
