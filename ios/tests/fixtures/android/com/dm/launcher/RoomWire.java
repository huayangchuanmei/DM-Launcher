package com.dm.launcher;

import java.io.*;
import java.net.*;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.util.*;

/** R42 manifest framing: .NET Guid.ToByteArray followed by a big-endian payload size. */
final class RoomWire {
    static byte[] sessionBytes(UUID session){
        ByteBuffer bytes=ByteBuffer.allocate(16).order(ByteOrder.LITTLE_ENDIAN);
        long first=session.getMostSignificantBits();bytes.putInt((int)(first>>>32));bytes.putShort((short)(first>>>16));bytes.putShort((short)first);
        bytes.order(ByteOrder.BIG_ENDIAN).putLong(session.getLeastSignificantBits());return bytes.array();
    }
    static byte[] fetch(int port,UUID session)throws IOException{return fetch("127.0.0.1",port,session);}
    static byte[] fetch(String host,int port,UUID session)throws IOException{return fetch(host,port,session,false);}
    static byte[] fetch(String host,int port,UUID session,boolean profile)throws IOException{
        try(Socket socket=new Socket()){
            socket.connect(new InetSocketAddress(host,port),4000);socket.setSoTimeout(4000);
            byte[] query=sessionBytes(session);if(profile)query[0]^=0x20;socket.getOutputStream().write(query);DataInputStream input=new DataInputStream(socket.getInputStream());int size=input.readInt();
            if(size==-1)throw new IOException("房间邀请已失效，请让房主重新生成邀请。");
            if(size<1||size>1024*1024)throw new IOException("房主环境清单大小无效。");
            byte[] data=new byte[size];input.readFully(data);return data;
        }
    }
    static String digest(List<String> hashes)throws Exception{
        List<String> normalized=new ArrayList<>();for(String hash:hashes){if(!hash.matches("[A-Fa-f0-9]{64}"))throw new IOException("模组摘要无效。");normalized.add(hash.toUpperCase(Locale.ROOT));}
        Collections.sort(normalized);MessageDigest digest=MessageDigest.getInstance("SHA-256");for(String hash:normalized)digest.update(hash.getBytes(StandardCharsets.US_ASCII));StringBuilder result=new StringBuilder();for(byte b:digest.digest())result.append(String.format(Locale.ROOT,"%02X",b&255));return result.toString();
    }
    static final class Host implements AutoCloseable{
        interface Handler { void serve(DataInputStream in,DataOutputStream out)throws Exception; }
        volatile Handler skinHandler;
        private final ServerSocket server;
        private final UUID session;
        private final byte[] profile;
        private final byte[] payload;
        private final File gameRoot;
        private volatile boolean closed;
        private final java.util.Set<Socket> clients=java.util.concurrent.ConcurrentHashMap.newKeySet();
        private final java.util.concurrent.ThreadPoolExecutor workers=new java.util.concurrent.ThreadPoolExecutor(4,4,0,java.util.concurrent.TimeUnit.SECONDS,new java.util.concurrent.ArrayBlockingQueue<>(4));
        Host(UUID session,byte[] payload)throws IOException{this(session,payload,null);}
        Host(UUID session,byte[] payload,File gameRoot)throws IOException{this(session,payload,gameRoot,InetAddress.getByName("127.0.0.1"),null);}
        Host(UUID session,byte[] payload,File gameRoot,InetAddress bind,byte[] profile)throws IOException{
            this(session,payload,gameRoot,bind,profile,0);}
        Host(UUID session,byte[] payload,File gameRoot,InetAddress bind,byte[] profile,int port)throws IOException{
            this.session=session;this.payload=payload;this.gameRoot=gameRoot;this.profile=profile;
            server=new ServerSocket(port,4,bind);}
        int port(){return server.getLocalPort();}
        void serve(){while(!closed)try{Socket client=server.accept();clients.add(client);try{workers.execute(()->{try(Socket socket=client){socket.setSoTimeout(2000);byte[] requested=new byte[16];new DataInputStream(socket.getInputStream()).readFully(requested);DataOutputStream output=new DataOutputStream(socket.getOutputStream());byte[] skinId=sessionBytes(session);skinId[0]^=16;
            byte[] profileId=sessionBytes(session);profileId[0]^=0x20;
            if(profile!=null&&MessageDigest.isEqual(requested,profileId)){
                output.writeInt(profile.length);output.write(profile);output.flush();return;
            }
            if(skinHandler!=null&&Arrays.equals(requested,skinId)){
                skinHandler.serve(new DataInputStream(socket.getInputStream()),output);return;
            }
            byte[] transfer=sessionBytes(session);transfer[0]^=(byte)0x80;if(gameRoot!=null&&Arrays.equals(requested,transfer)){socket.setSoTimeout(15000);RoomModSync.serve(gameRoot,payload,new DataInputStream(socket.getInputStream()),output);output.flush();return;}if(!Arrays.equals(requested,sessionBytes(session))){output.writeInt(-1);return;}output.writeInt(payload.length);output.write(payload);output.flush();}catch(Exception ignored){}finally{clients.remove(client);}});}catch(java.util.concurrent.RejectedExecutionException busy){clients.remove(client);client.close();}}catch(IOException e){if(!closed)close();}}
        @Override public void close(){closed=true;try{server.close();}catch(IOException ignored){}for(Socket client:clients)try{client.close();}catch(IOException ignored){}clients.clear();workers.shutdownNow();}
    }
}
