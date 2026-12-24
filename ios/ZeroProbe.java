package dm;

import java.io.*;
import java.lang.reflect.Method;
import java.util.Locale;

/** Runs before game entry. No account or launch arguments are logged. */
public final class ZeroProbe {
    public static final class Payload {
        public static int run(int value) { return value + 1; }
    }

    private static final class Loader extends ClassLoader {
        Class<?> loadBytes(byte[] bytes) {
            return defineClass(null, bytes, 0, bytes.length);
        }
    }

    public static void check() throws Exception {
        String vm = System.getProperty("java.vm.name", "");
        String spec = System.getProperty("java.specification.version", "");
        System.err.println("[DM] VM=" + vm + " Java=" + spec + " arch=" + System.getProperty("os.arch"));
        if (!spec.equals("1.8") || !vm.toLowerCase(Locale.ROOT).contains("zero"))
            throw new IllegalStateException("DM requires Java 8 Zero. Check the profile runtime.");
        testLoader();
        System.err.println("[DM] Java 8 Zero + dynamic class loading OK");
    }

    static void testLoader() throws Exception {
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        try (InputStream in = ZeroProbe.class.getResourceAsStream("ZeroProbe$Payload.class")) {
            if (in == null) throw new IOException("Missing probe payload");
            byte[] buf = new byte[4096];
            for (int n; (n = in.read(buf)) != -1;) out.write(buf, 0, n);
        }
        Class<?> type = new Loader().loadBytes(out.toByteArray());
        Method method = type.getMethod("run", int.class);
        if (!Integer.valueOf(42).equals(method.invoke(null, 41)))
            throw new IllegalStateException("Dynamic invocation failed");
    }
}
