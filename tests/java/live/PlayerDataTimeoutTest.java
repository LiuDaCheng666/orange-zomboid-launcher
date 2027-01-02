package ozl.environment;

import java.io.*;
import java.nio.file.*;
import java.util.*;
import java.util.jar.*;
import net.bytebuddy.jar.asm.*;

/** Reads the installed game as data. Do not load game classes or write to the game directory. */
public final class PlayerDataTimeoutTest {
    private static void check(boolean ok, String message) {
        if (!ok) throw new AssertionError(message);
    }

    private static byte[] replace(byte[] original, final Object from, final Object to) {
        ClassReader reader = new ClassReader(original);
        ClassWriter writer = new ClassWriter(reader, 0);
        final int[] count = {0};
        reader.accept(new ClassVisitor(Opcodes.ASM9, writer) {
            @Override public MethodVisitor visitMethod(int access, String name, String desc, String sig, String[] exceptions) {
                MethodVisitor output = super.visitMethod(access, name, desc, sig, exceptions);
                if (!name.equals("init") || !desc.equals("()V")) return output;
                return new MethodVisitor(Opcodes.ASM9, output) {
                    @Override public void visitLdcInsn(Object value) {
                        if (from.equals(value)) { count[0]++; value = to; }
                        super.visitLdcInsn(value);
                    }
                };
            }
        }, 0);
        check(count[0] == 1, "review installed client fixture for " + from);
        return writer.toByteArray();
    }

    public static void main(String[] args) throws Exception {
        byte[] game;
        try (JarFile jar = new JarFile(Paths.get(args[0], "projectzomboid.jar").toFile());
             InputStream in = jar.getInputStream(jar.getJarEntry("zombie/iso/IsoWorld.class"));
             ByteArrayOutputStream out = new ByteArrayOutputStream()) {
            byte[] b = new byte[8192];
            for (int n; (n = in.read(b)) != -1;) out.write(b, 0, n);
            game = out.toByteArray();
        }
        byte[] expected = replace(game, 30000L, 90000L);
        byte[] before = game.clone();
        byte[] result = PlayerDataTimeout.patch(game);
        check(Arrays.equals(result, expected), "only the new-player wait in IsoWorld.init should change to 90 seconds");
        check(Arrays.equals(game, before), "original bytes must be untouched");
        check(PlayerDataTimeout.patch(result) == null, "already patched");
        check(PlayerDataTimeout.patch(replace(game, 30000L, 120000L)) == null, "preserve future longer timeout");
        for (String marker : new String[]{"Waiting for the server to send player data",
                "Player data received from the server", "Timed out waiting for the server to send player data"}) {
            check(PlayerDataTimeout.patch(replace(game, marker, "unrelated")) == null, "missing marker " + marker);
        }
        System.out.println("PASS IsoWorld.init 30000 -> 90000 only, original, idempotence, changed default and missing markers");
    }
}
