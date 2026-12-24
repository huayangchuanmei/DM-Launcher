package dm;
import java.io.File;
import java.io.FileNotFoundException;
import java.net.URL;
import java.net.URLClassLoader;
import java.util.ServiceLoader;
import java.util.concurrent.Callable;

public final class JarProbe {
    public static void run(String file) throws Exception {
        check(file, false);
    }

    public static void runInterpreter(String file) throws Exception {
        check(file, true);
    }

    private static void check(String file, boolean interpreter) throws Exception {
        if (interpreter) InterpreterCheck.run();
        else ZeroProbe.check();
        if (file == null || file.isEmpty())
            throw new IllegalArgumentException("JAR path is empty");
        File jarFile = new File(file);
        if (!jarFile.isFile())
            throw new FileNotFoundException("Missing JAR: " + file);
        try (URLClassLoader loader = new URLClassLoader(new URL[]{jarFile.toURI().toURL()}, null)) {
            Callable<?> provider = ServiceLoader.load(Callable.class, loader).iterator().next();
            if (provider.getClass().getClassLoader() != loader || !"DM-42".equals(provider.call()))
                throw new IllegalStateException("Provider check failed");
        }
        System.err.println("[DM] External JAR service OK");
    }
}
