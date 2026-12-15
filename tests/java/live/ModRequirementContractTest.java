package ozl.environment;

import net.bytebuddy.jar.asm.*;
import static net.bytebuddy.jar.asm.Opcodes.*;

/** Both launch modes must accept the old field and the 42.23 rename-aware getter. */
public final class ModRequirementContractTest {
    private static final String MOD = "zombie/gameStates/ChooseGameInfo$Mod";
    private static final String LIST = "Ljava/util/ArrayList;";
    private static final String MAP = "(" + LIST + ")" + LIST;

    private static byte[] fixture(String variation) {
        ClassWriter writer = new ClassWriter(ClassWriter.COMPUTE_FRAMES);
        writer.visit(V1_8, ACC_PUBLIC, MOD, null, "java/lang/Object", null);
        writer.visitField(ACC_PRIVATE, "require", LIST, null, null).visitEnd();
        MethodVisitor get = writer.visitMethod(ACC_PUBLIC, "getRequire", "()" + LIST, null, null);
        get.visitCode();
        get.visitVarInsn(ALOAD, 0);
        get.visitFieldInsn(GETFIELD, MOD, "other-field".equals(variation) ? "incompatible" : "require", LIST);
        if (!"direct".equals(variation)) {
            get.visitMethodInsn(INVOKESTATIC, "foreign".equals(variation) ? "unrelated/Mod" : MOD,
                    "other-helper".equals(variation) ? "copy" : "withCurrentIds", MAP, false);
        }
        get.visitInsn(ARETURN);
        get.visitMaxs(0, 0);
        get.visitEnd();

        MethodVisitor set = writer.visitMethod(ACC_PUBLIC, "setRequire", "(" + LIST + ")V", null, null);
        set.visitCode();
        set.visitVarInsn(ALOAD, 0);
        set.visitVarInsn(ALOAD, 1);
        if ("changed-setter".equals(variation)) set.visitMethodInsn(INVOKESTATIC, MOD, "withCurrentIds", MAP, false);
        set.visitFieldInsn(PUTFIELD, MOD, "require", LIST);
        set.visitInsn(RETURN);
        set.visitMaxs(0, 0);
        set.visitEnd();

        if (!"direct".equals(variation) && !"missing".equals(variation)) {
            MethodVisitor helper = writer.visitMethod(ACC_PRIVATE | ACC_STATIC, "withCurrentIds", MAP, null, null);
            Label end = new Label();
            helper.visitCode();
            helper.visitVarInsn(ALOAD, 0);
            helper.visitJumpInsn(IFNULL, end);
            helper.visitVarInsn(ALOAD, 0);
            helper.visitMethodInsn(INVOKESTATIC, "zombie/gameStates/ChooseGameInfo",
                    "other-mapping".equals(variation) ? "changeList" : "resolveModIds", "(Ljava/util/List;)Z", false);
            helper.visitInsn(POP);
            helper.visitLabel(end);
            if ("replaced".equals(variation)) helper.visitInsn(ACONST_NULL);
            else helper.visitVarInsn(ALOAD, 0);
            helper.visitInsn(ARETURN);
            helper.visitMaxs(0, 0);
            helper.visitEnd();
        }
        writer.visitEnd();
        return writer.toByteArray();
    }

    public static void main(String[] args) {
        for (String shape : new String[]{"direct", "current"}) {
            TargetContract.verify(MOD, fixture(shape));
            LiveTargetContract.verify(MOD, fixture(shape));
        }
        for (String invalid : new String[]{"other-field", "foreign", "other-helper", "missing",
                "other-mapping", "replaced", "changed-setter"}) {
            try {
                TargetContract.verify(MOD, fixture(invalid));
            } catch (IllegalArgumentException expected) {
                continue;
            }
            throw new AssertionError("Unsupported dependency contract accepted: " + invalid);
        }
        System.out.println("PASS dependency contract: legacy, 42.23, seven incompatible variants");
    }
}
