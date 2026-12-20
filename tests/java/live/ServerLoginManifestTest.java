package ozl.environment;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.nio.file.Paths;
import java.nio.file.StandardOpenOption;
import java.util.Base64;

public final class ServerLoginManifestTest {
    private static String line(String key,String value) {
        return key+"\t"+Base64.getEncoder().encodeToString(value.getBytes(StandardCharsets.UTF_8))+"\n";
    }
    public static void main(String[] args) throws Exception {
        Path base=Paths.get(args[0]).toAbsolutePath();
        Path game=Files.createDirectories(base.resolve("game"));
        Path user=Files.createDirectories(base.resolve("user"));
        Path context=Files.createDirectories(base.resolve("context"));
        String nonce="aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        for(String mode : new String[]{"follow-server","force-local","no-input","no-server","duplicate","malformed"}){
            Path choices=Files.createDirectories(context.resolve("runtime").resolve(mode));
            Files.createDirectories(choices.resolve("mods"));
            Files.createFile(choices.resolve("mods/default.txt"));
            Files.createFile(choices.resolve("mods/loaded.txt"));
            String data="OZLLIVE1\n"+line("game",game.toString())+line("game-version","42.23.0")+
                line("user",user.toString())+line("context",context.toString())+line("choices",choices.toString())+line("vanilla","false");
            if(!mode.equals("no-server"))data+=line("server-components",mode.equals("force-local")?mode:"follow-server");
            if(!mode.equals("no-input"))data+=line("server-input",mode.equals("malformed")?"bad":nonce);
            if(mode.equals("duplicate"))data+=line("server-input",nonce);
            Path path=Files.write(choices.resolve("live.manifest"),data.getBytes(StandardCharsets.UTF_8),StandardOpenOption.CREATE_NEW);
            boolean reject=mode.equals("no-server")||mode.equals("duplicate")||mode.equals("malformed");
            try {
                LiveEnvironmentManifest m=LiveEnvironmentManifest.read(path,LiveEnvironmentManifest.sha(path),game);
                if(reject||(mode.equals("no-input")?m.serverInput!=null:!nonce.equals(m.serverInput)))throw new AssertionError(mode);
            } catch(IOException e) { if(!reject)throw e; }
            System.out.println("PASS manifest "+mode);
        }
    }
}
