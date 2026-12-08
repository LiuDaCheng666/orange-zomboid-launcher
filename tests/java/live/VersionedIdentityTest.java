package ozl.environment;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.*;
import java.util.*;

public final class VersionedIdentityTest {
    static Path put(Path path,String data)throws IOException {
        Files.createDirectories(path.getParent());
        return Files.write(path,data.getBytes(StandardCharsets.UTF_8));
    }
    static String row(String key,String... values) {
        StringBuilder line=new StringBuilder(key);
        for(String value:values)line.append('\t').append(Base64.getEncoder().encodeToString(value.getBytes(StandardCharsets.UTF_8)));
        return line.append('\n').toString();
    }
    static void check(boolean ok,String label) {if(!ok)throw new AssertionError(label);System.out.println("PASS "+label);}
    static LiveEnvironmentManifest read(Path file,Path game,String body)throws Exception {
        put(file,body);
        return LiveEnvironmentManifest.read(file,LiveEnvironmentManifest.sha(file),game);
    }
    static String pin(String id,Path root) {return row("managed",id)+row("selected",id,root.toString());}
    public static void main(String[] args)throws Exception {
        Path dir=Paths.get(args[0]).toAbsolutePath(),game=Files.createDirectories(dir.resolve("game")),user=Files.createDirectories(dir.resolve("user"));
        Path context=dir.resolve("context"),session=context.resolve("session"),file=session.resolve("live.manifest");
        put(session.resolve("mods/default.txt"),"");put(session.resolve("mods/loaded.txt"),"");
        Path selected=dir.resolve("mods/Yaki"),nativeRoot=dir.resolve("server/Yaki"),other=dir.resolve("mods/Unrelated");
        put(selected.resolve("mod.info"),"id=YakiHR\n");
        put(selected.resolve("42.0/mod.info"),"id=YakiHRB42\n");
        put(selected.resolve("42.20/mod.info"),"id=YakiCurrent\n");
        put(selected.resolve("42.23/mod.info"),"id=FutureYaki\n");
        put(nativeRoot.resolve("42.20/mod.info"),"id=YakiCurrent\n");
        put(other.resolve("mod.info"),"id=YakiCurrent\n");
        put(other.resolve("42/mod.info"),"id=Ordinary\n");
        String base="OZLLIVE1\n"+row("game",game.toString())+row("user",user.toString())+row("context",context.toString())+row("choices",session.toString())+row("vanilla","false");
        LiveEnvironmentManifest legacy=read(file,game,base+pin("YakiHRB42",selected));
        check(legacy.selected.containsKey("YakiHRB42"),"original versionless B42 manifest uses the B42 baseline directory");
        put(game.resolve("version.txt"),"42.22.2 release\nrevision=fixture\n");
        check(read(file,game,base+pin("YakiCurrent",selected)).selected.containsKey("YakiCurrent"),"older session manifests recover their installed minor version");
        for(String[] v:new String[][]{{"41.78","YakiHR"},{"42.19","YakiHRB42"},{"42.22.2","YakiCurrent"},{"42.23","FutureYaki"}}) {
            LiveEnvironmentManifest manifest=read(file,game,base+row("game-version",v[0])+pin(v[1],selected));
            check(manifest.selected.get(v[1]).equals(selected),v[0]+" selects only "+v[1]);
        }
        String active=base+row("game-version","42.22.2")+pin("YakiCurrent",selected);
        LiveEnvironmentManifest single=read(file,game,active);
        List<String> roots=new ArrayList<String>(Arrays.asList(nativeRoot.toString(),other.toString()));
        single.filter(roots);
        check(roots.equals(Arrays.asList(other.toString(),selected.toString())),"only the active duplicate is replaced in single player");
        LiveEnvironmentManifest server=read(file,game,active+row("server-components","force-local"));
        roots=new ArrayList<String>(Arrays.asList(selected.toString(),nativeRoot.toString(),other.toString()));
        server.filter(roots,true,Collections.singleton("YakiCurrent"));
        check(roots.equals(Arrays.asList(nativeRoot.toString(),other.toString())),"a server's current ID takes priority; a historical collision stays ordinary");
        Path jar=put(selected.resolve("42.20/payload.jar"),"fixture"),outside=put(other.resolve("42/payload.jar"),"fixture");
        LiveEnvironmentManifest allowed=read(file,game,active+row("jar",jar.toString(),"sample.mod",LiveEnvironmentManifest.sha(jar),"true"));
        check(allowed.allows(jar,"sample.mod")&&!allowed.allows(outside,"sample.mod")&&!allowed.allows(jar,"other.package"),"Java consent stays bound to the selected bytes, path and package");
        put(selected.resolve("common/mod.info"),"id=OtherOwner\njavaJarFile=foreign.jar\n");
        boolean wrongJava=false;try{read(file,game,active);}catch(IOException expected){wrongJava=true;}
        check(wrongJava,"the current common Java fallback cannot belong to another mod ID");
        put(selected.resolve("common/mod.info"),"id=YakiCurrent\n");
        put(selected.resolve("42.20/mod.info"),"id=Foreign\nid=YakiCurrent\n");
        boolean refused=false;try{single.filter(new ArrayList<String>());}catch(IOException expected){refused=true;}
        check(refused,"two different IDs in the selected mod.info cannot reuse a valid pin");
        Path patches=dir.resolve("mods/PatchFolders");
        put(patches.resolve("42.20.10/mod.info"),"id=PatchTen\n");put(patches.resolve("42.20.9/mod.info"),"id=PatchNine\n");
        put(patches.resolve("42.99/mod.info"),"id=FutureMinor\n");
        String last=null;for(String name:patches.toFile().list())if(name.equals("42.20.10")||name.equals("42.20.9"))last=name;
        for(String release:new String[]{"42.22.2","42.23.0"}){
            String wanted="42.20.10".equals(last)?"PatchTen":"PatchNine";
            check(read(file,game,base+row("game-version",release)+pin(wanted,patches)).selected.containsKey(wanted),release+" live identity follows native File.list for equal major/minor folder names");
            Path same=dir.resolve("mods/Patch"+release);String minor=release.substring(0,release.lastIndexOf('.'));
            put(same.resolve(minor+".99/mod.info"),"id=CurrentMinor\n");put(same.resolve("42.99/mod.info"),"id=FutureMinor\n");
            check(read(file,game,base+row("game-version",release)+pin("CurrentMinor",same)).selected.containsKey("CurrentMinor"),release+" current-minor patched folder is eligible");
        }
    }
}
