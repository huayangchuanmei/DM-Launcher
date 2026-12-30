namespace DMLauncher;
public partial class MainWindow
{
 Guid? automaticCrossOwner;
 CancellationTokenSource? automaticCrossOperation;
 string? unifiedPublicationCode;
 bool preparingUnifiedCode;
 string? PublishedFallback(LanRoomOffer room)=>automaticCrossOwner==room.Session&&automaticCrossOperation is not null
  &&ReferenceEquals(peerRoomOperation,automaticCrossOperation)&&peerRoomOperation?.IsCancellationRequested==false
  &&hostedPeerInvitation is{} invite&&invite.GamePort==room.GamePort&&invite.Environment==room.Environment?invite.Encode():null;
 string PublishedRoomCode(LanRoomOffer room)=>automaticCrossOwner==room.Session&&unifiedPublicationCode is{} code?code:room.Code;
 bool PublishedRoomCodePending(LanRoomOffer room)=>automaticCrossOwner==room.Session&&preparingUnifiedCode;
 bool PublishedCrossReady(LanRoomOffer room)=>automaticCrossOwner==room.Session&&automaticCrossOperation is not null&&ReferenceEquals(peerRoomOperation,automaticCrossOperation)&&hostedPeerInvitation?.GamePort==room.GamePort&&peerLease is not null&&peerRoomOperation?.IsCancellationRequested==false;
 string PublishedCrossStatus(LanRoomOffer room)
 {
  if(PublishedCrossReady(room))return "已就绪 · 自动准备";
  if(automaticCrossOwner==room.Session&&automaticCrossOperation is not null&&!ReferenceEquals(peerRoomOperation,automaticCrossOperation)&&peerRoomOperation is not null)return "此房间的跨网络连接已停止";
  if(automaticCrossOwner==room.Session&&peerRoomOperation is not null)
   return hostedPeerInvitation?.GamePort==room.GamePort&&!PeerDirectoryClient.IsConfigured?"已准备 · 使用完整邀请":"正在自动准备跨网络连接…";
  if(!PeerDirectoryClient.IsConfigured)return automaticCrossOwner==room.Session?peerRoomState:"未开启跨网络连接";
  return automaticCrossOwner==room.Session?peerRoomState:"跨网络尚未准备";
 }
 void RetryPublishedCross(LanRoomOffer room)
 {
  if(hostedLanRoom?.Session!=room.Session||lanRoomPublishing?.IsCancellationRequested!=false)return;
  if(peerRoomOperation is not null)return;
  var instance=library?.Items.FirstOrDefault(x=>x.Id==publishedLanRoomInstanceId);
  if(instance is null)return;
  automaticCrossOwner=room.Session;preparingUnifiedCode=PeerDirectoryClient.IsConfigured;
  RunPeerRoom(instance,room.Name,room.GamePort,null);
  automaticCrossOperation=peerRoomOperation;
  SynchronizePublishedRoom();
  PeerRoomChanged?.Invoke();
 }
 void SynchronizePublishedRoom()
 {
  if(hostedLanRoom is not{} room||automaticCrossOwner!=room.Session)return;
  if(automaticCrossOperation is not null&&ReferenceEquals(peerRoomOperation,automaticCrossOperation)&&hostedPeerInvitation?.GamePort==room.GamePort&&peerLease is{} lease&&LanRoomDirectory.NormalizeCode(lease.Code) is{} code)
  {
   unifiedPublicationCode=code;preparingUnifiedCode=false;
   hostedLanRoom=room with{Code=code};
  }
  if(peerRoomOperation is null)preparingUnifiedCode=false;
  // Published controls also observe PeerRoomChanged; avoid rebuilding the page
  // every heartbeat, which would collapse the user's advanced settings.
 }
 void StopPublishedCross(Guid session)
 {
  if(automaticCrossOwner==session&&automaticCrossOperation is not null&&ReferenceEquals(peerRoomOperation,automaticCrossOperation))automaticCrossOperation.Cancel();
 }
}
