package dm;
public class ProbeTest {
    public static void main(String[] args) throws Exception {
        ZeroProbe.testLoader();
        System.setProperty("java.specification.version","1.8");
        System.setProperty("java.vm.name","OpenJDK 64-Bit Server VM");
        try {
            ZeroProbe.check();
            throw new AssertionError("Accepted standard VM");
        } catch (IllegalStateException expected) {}
        System.setProperty("java.vm.name","OpenJDK 64-Bit Zero VM");
        ZeroProbe.check();
        if (args.length > 0) JarProbe.run(args[0]);
        System.out.println("PASS: simulated VM names, real class loading");
    }
}
