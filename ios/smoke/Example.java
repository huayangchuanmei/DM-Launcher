package fixture;
public final class Example implements java.util.concurrent.Callable<String> {
    public String call() {
        java.util.function.IntUnaryOperator twice = n -> n * 2;
        return "DM-" + twice.applyAsInt(21);
    }
}
