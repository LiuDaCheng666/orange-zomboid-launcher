package ozl.environment;

import java.io.*;
import java.nio.file.*;
import java.util.*;
import java.util.jar.*;
import net.bytebuddy.jar.asm.*;

/** Explicit equivalent APIs only; inspect bytes without initializing game classes. */
final class TargetContract {
    static final String TARGET="zombie/ZomboidFileSystem";
    static final String ACTIVE="zombie/modding/ActiveMods";
    static final String MOD="zombie/gameStates/ChooseGameInfo$Mod";
    private static final Map<String,String> METHODS=new LinkedHashMap<String,String>();
    private static final Map<String,Integer> CALLS=new HashMap<String,Integer>();
    static {
        METHODS.put("getAllModFolders","(Ljava/util/List;)V");
        METHODS.put("readDefaultModsTxt","()Lzombie/modding/ActiveMods;");
        METHODS.put("readLoadedDotTxt","()Ljava/util/ArrayList;");
        METHODS.put("saveModsFile","()V");
        CALLS.put("readDefaultModsTxt",1);CALLS.put("readLoadedDotTxt",1);CALLS.put("saveModsFile",2);
    }
    private TargetContract() {}
    static void verifyJar(Path game)throws IOException {
        Path file=SafePaths.canonical(game.resolve("projectzomboid.jar"),true,false);
        try(JarFile jar=new JarFile(file.toFile())){
            verifyEntry(jar,TARGET);verifyEntry(jar,ACTIVE);verifyEntry(jar,MOD);
        }
    }
    private static void verifyEntry(JarFile jar,String name)throws IOException {
            JarEntry entry=jar.getJarEntry(name+".class");if(entry==null)throw new IOException("required frozen environment class missing");
            try(InputStream in=jar.getInputStream(entry);ByteArrayOutputStream out=new ByteArrayOutputStream()){
                byte[] buffer=new byte[8192];int n,total=0;while((n=in.read(buffer))!=-1){total+=n;if(total>8*1024*1024)throw new IOException("oversized discovery class");out.write(buffer,0,n);}verify(name,out.toByteArray());
            }
    }
    static boolean target(String name){return TARGET.equals(name)||ACTIVE.equals(name)||MOD.equals(name);}
    static void verify(String name,byte[] bytes){if(TARGET.equals(name))verify(bytes);else if(ACTIVE.equals(name))verifyListAccessor(bytes,ACTIVE,"getMods","mods",false);else if(MOD.equals(name)){verifyListAccessor(bytes,MOD,"getRequire","require",false);verifyListAccessor(bytes,MOD,"setRequire","require",true);}else throw new IllegalArgumentException("unknown frozen environment target");}
    private static final String CURRENT_IDS_DESC="(Ljava/util/ArrayList;)Ljava/util/ArrayList;";

    // 42.23 resolves renamed dependencies in place. The game still owns this
    // conversion. Both agents must see the original list, never a replacement.
    private static class ListCode extends MethodVisitor {
        final List<String> steps=new ArrayList<String>();
        private Label nullTarget;
        ListCode(){super(Opcodes.ASM9);}
        @Override public void visitVarInsn(int op,int index){steps.add(op==Opcodes.ALOAD&&index==0?"arg0":op==Opcodes.ALOAD&&index==1?"arg1":"unsupported");}
        @Override public void visitInsn(int op){steps.add(op==Opcodes.ARETURN?"areturn":op==Opcodes.RETURN?"return":op==Opcodes.POP?"pop":"unsupported");}
        @Override public void visitFieldInsn(int op,String owner,String name,String desc){steps.add("unsupported");}
        @Override public void visitJumpInsn(int op,Label label){
            if(op!=Opcodes.IFNULL||nullTarget!=null){steps.add("unsupported");return;}
            nullTarget=label;steps.add("ifnull");
        }
        @Override public void visitLabel(Label label){if(label==nullTarget)steps.add("null-target");}
        @Override public void visitMethodInsn(int op,String owner,String name,String desc,boolean itf){
            if(op==Opcodes.INVOKESTATIC&&!itf){
                if(MOD.equals(owner)&&"withCurrentIds".equals(name)&&CURRENT_IDS_DESC.equals(desc)){steps.add("current-ids");return;}
                if("zombie/gameStates/ChooseGameInfo".equals(owner)&&"resolveModIds".equals(name)&&"(Ljava/util/List;)Z".equals(desc)){steps.add("resolve");return;}
            }
            steps.add("unsupported");
        }
        @Override public void visitIntInsn(int op,int operand){steps.add("unsupported");}
        @Override public void visitTypeInsn(int op,String type){steps.add("unsupported");}
        @Override public void visitLdcInsn(Object value){steps.add("unsupported");}
        @Override public void visitInvokeDynamicInsn(String name,String desc,Handle handle,Object... args){steps.add("unsupported");}
        @Override public void visitIincInsn(int index,int delta){steps.add("unsupported");}
        @Override public void visitTableSwitchInsn(int min,int max,Label dflt,Label... labels){steps.add("unsupported");}
        @Override public void visitLookupSwitchInsn(Label dflt,int[] keys,Label[] labels){steps.add("unsupported");}
        @Override public void visitMultiANewArrayInsn(String desc,int dimensions){steps.add("unsupported");}
        @Override public void visitTryCatchBlock(Label start,Label end,Label handler,String type){steps.add("unsupported");}
    }
    private static void verifyListAccessor(byte[] bytes,final String target,final String method,final String field,final boolean setter){
        ClassReader reader=new ClassReader(bytes);if(!target.equals(reader.getClassName()))throw new IllegalArgumentException("wrong mod list class");
        final boolean requirement=MOD.equals(target)&&!setter;
        final ListCode mapping=new ListCode();
        final ListCode accessor=new ListCode(){
            @Override public void visitFieldInsn(int op,String owner,String name,String desc){
                steps.add(op==(setter?Opcodes.PUTFIELD:Opcodes.GETFIELD)&&owner.equals(target)&&name.equals(field)&&desc.equals("Ljava/util/ArrayList;")?"mods":"unsupported");
            }
        };
        final int[] methods={0};
        reader.accept(new ClassVisitor(Opcodes.ASM9){
            @Override public MethodVisitor visitMethod(int access,String name,String descriptor,String signature,String[] exceptions){
                if(requirement&&name.equals("withCurrentIds")&&descriptor.equals(CURRENT_IDS_DESC)
                        &&(access&Opcodes.ACC_STATIC)!=0)return mapping;
                if(!name.equals(method))return null;
                if(!descriptor.equals(setter?"(Ljava/util/ArrayList;)V":"()Ljava/util/ArrayList;")||(access&(Opcodes.ACC_STATIC|Opcodes.ACC_ABSTRACT|Opcodes.ACC_NATIVE))!=0||(access&Opcodes.ACC_PUBLIC)==0||++methods[0]!=1)throw new IllegalArgumentException("unsupported mod list accessor");
                return accessor;
            }
        },ClassReader.SKIP_DEBUG|ClassReader.SKIP_FRAMES);
        boolean direct=accessor.steps.equals(setter?Arrays.asList("arg0","arg1","mods","return"):Arrays.asList("arg0","mods","areturn"));
        boolean renamed=requirement&&accessor.steps.equals(Arrays.asList("arg0","mods","current-ids","areturn"))
                &&mapping.steps.equals(Arrays.asList("arg0","ifnull","arg0","resolve","pop","null-target","arg0","areturn"));
        if(methods[0]!=1||!(direct||renamed))throw new IllegalArgumentException("unsupported mod list field semantics");
    }
    static void verify(byte[] bytes){
        final Set<String> seen=new HashSet<String>();final Map<String,Integer> observed=new HashMap<String,Integer>();
        ClassReader reader=new ClassReader(bytes);if(!TARGET.equals(reader.getClassName()))throw new IllegalArgumentException("wrong discovery class");
        reader.accept(new ClassVisitor(Opcodes.ASM9){
            @Override public MethodVisitor visitMethod(int access,final String name,String descriptor,String signature,String[] exceptions){
                if(!METHODS.containsKey(name))return null;
                if(!METHODS.get(name).equals(descriptor)||!seen.add(name)||(access&(Opcodes.ACC_STATIC|Opcodes.ACC_ABSTRACT|Opcodes.ACC_NATIVE))!=0||name.equals("getAllModFolders")&&(access&Opcodes.ACC_PUBLIC)==0)throw new IllegalArgumentException("unsupported mod discovery method signature");
                if(!CALLS.containsKey(name))return null;observed.put(name,0);
                return new MethodVisitor(Opcodes.ASM9){
                    @Override public void visitMethodInsn(int opcode,String owner,String method,String desc,boolean itf){
                        if(owner.equals("zombie/core/Core")&&method.equals("getMyDocumentFolder")){
                            if(opcode!=Opcodes.INVOKESTATIC||!desc.equals("()Ljava/lang/String;"))throw new IllegalArgumentException("unsupported mod settings path call");
                            observed.put(name,observed.get(name)+1);
                        }
                    }
                };
            }
        },ClassReader.SKIP_DEBUG|ClassReader.SKIP_FRAMES);
        if(!seen.equals(METHODS.keySet())||!observed.equals(CALLS))throw new IllegalArgumentException("unsupported mod settings bytecode contract");
    }
}
