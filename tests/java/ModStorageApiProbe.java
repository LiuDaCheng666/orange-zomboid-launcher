import java.io.BufferedReader;
import java.lang.reflect.Method;
import java.nio.file.Files;
import java.nio.file.Path;

/** Calls the public RC2 ModStorage methods against an isolated user cache. */
public final class ModStorageApiProbe {
    private static String read(Object storage, String name) throws Exception {
        try (BufferedReader reader = (BufferedReader) storage.getClass().getMethod("reader", String.class).invoke(storage, name)) {
            return reader == null ? null : reader.readLine();
        }
    }

    private static void write(Object storage, String name, String value) throws Exception {
        Object writer = storage.getClass().getMethod("writer", String.class).invoke(storage, name);
        try {
            writer.getClass().getMethod("write", String.class).invoke(writer, value);
        } finally {
            writer.getClass().getMethod("close").invoke(writer);
        }
    }

    private static void check(boolean valid, String description) {
        if (!valid) throw new AssertionError(description);
        System.out.println("PASS " + description);
    }

    public static void main(String[] args) throws Exception {
        Path jar = Path.of(args[0]).toRealPath(), cache = Files.createDirectories(Path.of(args[1])).toRealPath();
        if (args.length == 3) {
            Class<?> core = Class.forName("zombie.core.Core");
            check(Path.of(core.getProtectionDomain().getCodeSource().getLocation().toURI()).toRealPath().equals(jar), "loaded the verified game version class");
            Object instance = core.getMethod("getInstance").invoke(null);
            String display;
            try {
                display = (String) core.getMethod("getGameAndBuildVersion").invoke(instance);
            } catch (NoSuchMethodException modern) {
                display = core.getMethod("getGameVersion").invoke(instance).toString();
            }
            check(args[2].equals(display), "actual runtime version " + display);
            return;
        }
        Class<?> fs = Class.forName("zombie.ZomboidFileSystem");
        fs.getMethod("setCacheDir", String.class).invoke(fs.getField("instance").get(null), cache.toString());
        Class<?> api = Class.forName("zombie.Lua.ModStorage");
        check(Path.of(api.getProtectionDomain().getCodeSource().getLocation().toURI()).toRealPath().equals(jar), "loaded the verified RC2 ModStorage class");
        Method factory = api.getMethod("forMod", String.class);
        Object bridge = factory.invoke(null, "OrangeLauncherSession");
        Path legacy = Files.createDirectories(cache.resolve("Lua"));
        Path scope = cache.resolve("mod_storage/orangelaunchersession");
        String name = "OrangeLauncherSession.request.txt";
        Files.writeString(legacy.resolve(name), "old request");
        check("old request".equals(read(bridge, name)), "missing scoped file falls back to the original Lua cache");
        write(bridge, name, "中文存档\n");
        check(Files.readString(scope.resolve(name)).equals("中文存档\n") && "中文存档".equals(read(bridge, name)), "UTF-8 writer/readback uses the lowercase mod scope");
        check(Files.readString(legacy.resolve(name)).equals("old request"), "scoped writer preserves the separate shared copy");
        write(bridge, name, "");
        check(Files.size(scope.resolve(name)) == 0 && read(bridge, name) == null, "empty scoped file masks an older nonempty shared request");
        Files.writeString(scope.resolve(name), "second request\n");
        check("second request".equals(read(factory.invoke(null, "OrangeLauncherSession"), name)), "new scoped request wins on the second launch even with a stale legacy copy");
        write(bridge, name, "");
        String status = "OrangeLauncherSession.status.txt", receipt = "OrangeLauncherWorkshop.txt";
        write(bridge, status, "submitted-server\n");write(bridge, receipt, "111\n");
        check(Files.readString(scope.resolve(status)).equals("submitted-server\n") && Files.readString(scope.resolve(receipt)).equals("111\n"), "status and workshop receipt go into the bridge directory");
        String options = "ModOptions.ini";
        Files.writeString(legacy.resolve(options), "tickbox|ZombieBuddy|autoFixModOrder|true\n");
        write(bridge, options, "scoped shadow");
        Class<?> globals = Class.forName("zombie.Lua.LuaManager$GlobalObject");
        try (BufferedReader vanilla = (BufferedReader) globals.getMethod("getFileReader", String.class, boolean.class).invoke(null, options, false)) {
            check("tickbox|ZombieBuddy|autoFixModOrder|true".equals(vanilla.readLine()) && "scoped shadow".equals(read(bridge, options)), "vanilla ModOptions reader and mod writer use distinct physical files");
        }
    }
}
