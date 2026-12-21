using System.IO;
using System.Net;
using System.Net.Sockets;

namespace DMLauncher;

// The extra tunnel exposes only the tracked Minecraft listener, never an arbitrary guest-selected port.
internal sealed class RoomGameRelay : IDisposable
{
 TcpListener? listener;
 public bool Start(int local,int game,CancellationToken token)
 {
  if(local==game)return false;
  listener=new TcpListener(IPAddress.Loopback,local);
  try{listener.Start(16);}
  catch(SocketException){listener.Stop();return false;}
  _=Accept(listener,game,token);
  return true;
 }
 static async Task Accept(TcpListener host,int game,CancellationToken token)
 {
  var slots=new SemaphoreSlim(32);
  try{
   while(!token.IsCancellationRequested){
    var incoming=await host.AcceptTcpClientAsync(token);
    if(!slots.Wait(0)){incoming.Dispose();continue;}
    _=Forward(incoming,game,slots,token);
   }
  }catch(Exception e)when(e is OperationCanceledException or SocketException or ObjectDisposedException){}
 }
 static async Task Forward(TcpClient incoming,int game,SemaphoreSlim slots,CancellationToken token)
 {
  using var client=incoming;
  using var server=new TcpClient();
  try{
   await server.ConnectAsync(IPAddress.Loopback,game,token);
   client.NoDelay=server.NoDelay=true;
   var left=client.GetStream();var right=server.GetStream();
   using var linked=CancellationTokenSource.CreateLinkedTokenSource(token);
   var send=left.CopyToAsync(right,linked.Token);
   var receive=right.CopyToAsync(left,linked.Token);
   await Task.WhenAny(send,receive);
   linked.Cancel();
   await Task.WhenAll(send,receive);
  }catch(Exception e)when(e is OperationCanceledException or SocketException or IOException or ObjectDisposedException){}
  finally{slots.Release();}
 }
 public void Dispose()=>listener?.Stop();
}
