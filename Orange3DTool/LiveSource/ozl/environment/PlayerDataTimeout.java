package ozl.environment;

import net.bytebuddy.jar.asm.*;

/** Only the multiplayer CreatePlayer -> player data wait. Leave unknown builds alone. */
final class PlayerDataTimeout extends ClassVisitor {
    static final String TARGET = "zombie/iso/IsoWorld";
    private static final String WAITING = "Waiting for the server to send player data";
    private static final String RECEIVED = "Player data received from the server";
    private static final String EXPIRED = "Timed out waiting for the server to send player data";
    private int sends, starts, limits, comparisons, received, expired;

    private PlayerDataTimeout(ClassWriter writer) { super(Opcodes.ASM9, writer); }

    static byte[] patch(byte[] original) {
        ClassReader reader = new ClassReader(original);
        if (!TARGET.equals(reader.getClassName())) return null;
        ClassWriter writer = new ClassWriter(reader, 0);
        PlayerDataTimeout check = new PlayerDataTimeout(writer);
        reader.accept(check, 0);
        // Commit only after the complete method has matched, including both exit paths.
        if (check.sends != 1 || check.starts != 1 || check.limits != 1 ||
                check.comparisons != 1 || check.received != 1 || check.expired != 1) return null;
        return writer.toByteArray();
    }

    @Override public MethodVisitor visitMethod(int access, String name, String desc, String sig, String[] exceptions) {
        MethodVisitor output = super.visitMethod(access, name, desc, sig, exceptions);
        if (!"init".equals(name) || !"()V".equals(desc) || (access & Opcodes.ACC_STATIC) != 0) return output;
        return new MethodVisitor(Opcodes.ASM9, output) {
            private boolean polling, elapsed, comparing;

            @Override public void visitMethodInsn(int opcode, String owner, String method, String descriptor, boolean itf) {
                if (opcode == Opcodes.INVOKESTATIC && "zombie/network/GameClient".equals(owner)
                        && "sendCreatePlayer".equals(method) && "(B)V".equals(descriptor)) sends++;
                elapsed = false;
                super.visitMethodInsn(opcode, owner, method, descriptor, itf);
            }

            @Override public void visitFieldInsn(int opcode, String owner, String field, String descriptor) {
                if (starts == 1 && opcode == Opcodes.GETSTATIC && "zombie/characters/IsoPlayer".equals(owner)
                        && "players".equals(field) && "[Lzombie/characters/IsoPlayer;".equals(descriptor)) polling = true;
                super.visitFieldInsn(opcode, owner, field, descriptor);
            }

            @Override public void visitInsn(int opcode) {
                if (comparing && opcode == Opcodes.LCMP) comparisons++;
                comparing = false;
                elapsed = opcode == Opcodes.LSUB;
                super.visitInsn(opcode);
            }

            @Override public void visitLdcInsn(Object value) {
                if (sends == 1 && WAITING.equals(value)) starts++;
                if (polling && received == 0 && Long.valueOf(30000L).equals(value)) {
                    limits++;
                    if (elapsed) { value = 90000L; comparing = true; }
                }
                if (comparisons == 1 && RECEIVED.equals(value)) received++;
                if (received == 1 && EXPIRED.equals(value)) expired++;
                elapsed = false;
                super.visitLdcInsn(value);
            }
        };
    }
}
