package dm.room.agent;
import java.lang.instrument.*;
import java.security.ProtectionDomain;
import org.objectweb.asm.*;
public class RoomAccountAgent {
 public static void premain(String args, Instrumentation inst) throws Exception {
  if(args.startsWith("base64:"))args=new String(java.util.Base64.getDecoder().decode(args.substring(7)),java.nio.charset.StandardCharsets.UTF_8);
  final java.util.Properties config = new java.util.Properties();
  try(java.io.InputStream in = new java.io.FileInputStream(args)){config.load(in);}
  final String target = config.getProperty("class", "net/minecraft/server/MinecraftServer");
  final java.util.Set<String> methods = new java.util.HashSet<String>(java.util.Arrays.asList(config.getProperty("methods", "usesAuthentication,isOnlineMode,isServerInOnlineMode,func_71266_T,method_3828").split(",")));
  inst.addTransformer(new ClassFileTransformer(){
   public byte[] transform(ClassLoader loader,String name,Class<?> redefined,ProtectionDomain domain,byte[] bytes){
    if (!target.equals(name) && !"net/minecraft/server/MinecraftServer".equals(name)) return null;
    try {
     ClassReader reader = new ClassReader(bytes); ClassWriter writer = new ClassWriter(0); final int[] count={0};
     reader.accept(new ClassVisitor(Opcodes.ASM9,writer){
      public MethodVisitor visitMethod(int access,String name,String desc,String sig,String[] exceptions){
       MethodVisitor out=super.visitMethod(access,name,desc,sig,exceptions);
       if (!methods.contains(name)||!"()Z".equals(desc)||(access&(Opcodes.ACC_ABSTRACT|Opcodes.ACC_STATIC|Opcodes.ACC_NATIVE))!=0)return out;
       count[0]++; out.visitCode();out.visitInsn(Opcodes.ICONST_0);out.visitInsn(Opcodes.IRETURN);out.visitMaxs(1,1);out.visitEnd();return null;
      }
     },0);
     if(count[0]==0)throw new IllegalStateException("No compatible room authentication method");
     System.err.println("[DM Room] Mixed-account host adapter applied: "+name+" ("+count[0]+")");
     byte[] result=writer.toByteArray();
     try(java.io.FileOutputStream ready=new java.io.FileOutputStream(config.getProperty("ready"))){ready.write(java.lang.management.ManagementFactory.getRuntimeMXBean().getName().split("@")[0].getBytes(java.nio.charset.StandardCharsets.US_ASCII));}
     return result;
    }catch(Throwable failure){System.err.println("[DM Room] Adapter failed: "+failure);return null;}
   }
  });
 }
}



