package ozl.environment;

import java.io.*;
import java.lang.reflect.*;
import java.nio.file.*;
import java.util.*;
import java.util.jar.*;
import net.bytebuddy.jar.asm.*;

/** Runs the two directory-selection methods from the supplied game JAR without loading or starting PZ. */
public final class NativeVersionFolderProbe {
    private static final String FS="zombie/ZomboidFileSystem", CLONE="ozl/environment/IsolatedDirectoryMethods";
    private static final String PROBE="ozl/environment/NativeVersionFolderProbe", NUMBER=PROBE+"$GameNumber";
    public static final class GameNumber {
        final String label;final int number;
        GameNumber(String label,int number){this.label=label;this.number=number;}
        public int getInt(){return number;}
        public String toString(){return label;}
    }
    public static GameNumber current,minimum;
    public static GameNumber current(){return current;}
    public static GameNumber minimum(){return minimum;}
    public static int parse(String text,int fallback){try{return Integer.parseInt(text.trim());}catch(NumberFormatException invalid){return fallback;}}

    private static Class<?> methods(Path file)throws Exception{
        final ClassWriter out=new ClassWriter(ClassWriter.COMPUTE_FRAMES|ClassWriter.COMPUTE_MAXS);
        out.visit(Opcodes.V1_8,Opcodes.ACC_PUBLIC,CLONE,null,"java/lang/Object",null);
        MethodVisitor ctor=out.visitMethod(Opcodes.ACC_PUBLIC,"<init>","()V",null,null);
        ctor.visitCode();ctor.visitVarInsn(Opcodes.ALOAD,0);ctor.visitMethodInsn(Opcodes.INVOKESPECIAL,"java/lang/Object","<init>","()V",false);
        ctor.visitInsn(Opcodes.RETURN);ctor.visitMaxs(0,0);ctor.visitEnd();
        try(JarFile jar=new JarFile(file.toFile());InputStream in=jar.getInputStream(jar.getJarEntry(FS+".class"))){
            new ClassReader(in).accept(new ClassVisitor(Opcodes.ASM9){
                @Override public MethodVisitor visitMethod(int access,String name,String descriptor,String signature,String[] exceptions){
                    if(!name.equals("getModVersionDirName")&&!name.equals("getGameVersionIntFromName"))return null;
                    return new MethodVisitor(Opcodes.ASM9,out.visitMethod(access,name,descriptor,null,exceptions)){
                        @Override public void visitMethodInsn(int op,String owner,String method,String desc,boolean iface){
                            // Provide only the game's version inputs and integer parser; keep its loop, rank calculation and filesystem calls.
                            if(owner.equals("zombie/core/Core")&&method.equals("getInstance"))return;
                            if(owner.equals("zombie/core/Core")||owner.equals("zombie/gameStates/ChooseGameInfo")){
                                if(!method.equals("getGameVersion")&&!method.equals("getBreakModGameVersion")&&!method.equals("getMinRequiredVersion"))throw new AssertionError(method);
                                super.visitMethodInsn(Opcodes.INVOKESTATIC,PROBE,method.equals("getGameVersion")?"current":"minimum","()L"+NUMBER+";",false);return;
                            }
                            if(owner.equals("zombie/core/GameVersion"))owner=NUMBER;
                            if(owner.equals("zombie/core/math/PZMath")&&method.equals("tryParseInt")){owner=PROBE;method="parse";}
                            if(owner.equals(FS))owner=CLONE;
                            super.visitMethodInsn(op,owner,method,desc,iface);
                        }
                    };
                }
            },ClassReader.SKIP_FRAMES|ClassReader.SKIP_DEBUG);
        }
        out.visitEnd();final byte[] bytes=out.toByteArray();
        return new ClassLoader(NativeVersionFolderProbe.class.getClassLoader()){
            Class<?> define(){return defineClass(CLONE.replace('/','.'),bytes,0,bytes.length);}
        }.define();
    }
    private static Path ordered(final Path root,final String[] names){
        final File dir=new File(root.toString()){@Override public String[] list(){return names.clone();}};
        return (Path)Proxy.newProxyInstance(NativeVersionFolderProbe.class.getClassLoader(),new Class<?>[]{Path.class},(proxy,method,args)->{
            if(method.getName().equals("toFile"))return dir;return method.invoke(root,args);
        });
    }
    private static void check(boolean ok,String message){if(!ok)throw new AssertionError(message);System.out.println("PASS "+message);}
    public static void main(String[] args)throws Exception{
        Path jar=Paths.get(args[0]),root=Files.createDirectories(Paths.get(args[2]));String release=args[1];
        Class<?> fs=methods(jar);Object instance=fs.getConstructor().newInstance();
        Method rank=fs.getMethod("getGameVersionIntFromName",String.class),pick=fs.getMethod("getModVersionDirName",Path.class);
        current=new GameNumber(release,(Integer)rank.invoke(instance,release));minimum=new GameNumber("42.0",(Integer)rank.invoke(instance,"42.0"));
        String low="42.20.9",high="42.20.10";
        check(rank.invoke(instance,low).equals(rank.invoke(instance,high)),release+" directory ranks tie for .9 and .10");
        check(low.equals(pick.invoke(instance,ordered(root,new String[]{high,low}))),release+" native order [.10,.9] chooses .9");
        check(high.equals(pick.invoke(instance,ordered(root,new String[]{low,high}))),release+" native order [.9,.10] chooses .10");
        Files.createDirectories(root.resolve(low));Files.createDirectories(root.resolve(high));Files.createDirectories(root.resolve("42.99"));
        String last=null;String[] listed=root.toFile().list();for(String name:listed)if(name.equals(low)||name.equals(high))last=name;
        String actual=(String)pick.invoke(instance,root);
        check(last!=null&&last.equals(actual),release+" real File.list "+Arrays.toString(listed)+" -> "+actual);
        String sameMinor=release.substring(0,release.lastIndexOf('.'))+".99";
        check(sameMinor.equals(pick.invoke(instance,ordered(root,new String[]{low,sameMinor,"42.99"}))),release+" same-minor patch label .99 is eligible, future minor 42.99 is excluded");
    }
}
