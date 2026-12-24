package dm;

import java.lang.management.ManagementFactory;

/** Reports interpreter settings without claiming iOS code-signing compatibility. */
public final class InterpreterCheck {
    public static void run() throws Exception {
        java.util.List<String> flags = ManagementFactory.getRuntimeMXBean().getInputArguments();
        System.err.println("[DM] VM=" + System.getProperty("java.vm.name"));
        System.err.println("[DM] arch=" + System.getProperty("os.arch") + " flags=" + flags);
        if (!flags.contains("-Xint"))
            throw new IllegalStateException("Missing -Xint");
        ZeroProbe.testLoader();
        System.err.println("[DM] Interpreter flag and dynamic class loading OK");
    }

    public static void main(String[] args) throws Exception { run(); }
}
