package ozl.environment;

import java.io.ByteArrayInputStream;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.util.HashMap;
import java.util.Map;

public final class ServerLoginTest {
    private static final String NONCE = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private static final String SLOT = "OZLSessionLogin";

    public static final class Table {
        private final Map<Object,Object> fields = new HashMap<>();
        public Object rawget(Object key) { return fields.get(key); }
        public void rawset(Object key,Object value) { fields.put(key,value); }
    }
    private static void require(boolean ok) { if (!ok) throw new AssertionError("login contract"); }
    private static Table target(Table env) {
        Table slot = new Table();
        slot.rawset("nonce",NONCE);
        slot.rawset("host","127.0.0.1");
        slot.rawset("port","16261");
        slot.rawset("relay","1");
        env.rawset(SLOT,slot);
        return slot;
    }
    private static ServerLogin decode(String text) throws IOException {
        return ServerLogin.read(new ByteArrayInputStream(text.getBytes(StandardCharsets.UTF_8)),NONCE);
    }
    public static void main(String[] args) throws Exception {
        String wire="OZL-LOGIN-1\n"+NONCE+"\n127.0.0.1\n16261\n1\n隔离玩家\n\n\n";
        for(String invalid : new String[]{"", wire+"extra",wire.substring(0,wire.length()-1),wire.replace(NONCE,"b"+NONCE.substring(1)),
                wire.replace("16261","65536"),wire.replace("玩家","玩家\r"),wire.replace("玩家",new String(new char[13000]))}){
            try { decode(invalid); throw new AssertionError("invalid login accepted"); } catch(IOException expected) {}
        }
        for (String key : new String[]{"host","port","nonce","relay"}) {
            Table env=new Table(),slot=target(env);
            slot.rawset(key,"other");
            ServerLogin input=decode(wire);
            require(input.deliver(env,Table.class) && env.rawget(SLOT)==null && slot.rawget("user")==null);
            Table next=target(env);
            require(input.deliver(env,Table.class) && next.rawget("user")==null);
        }
        ServerLogin input=args.length==0 ? decode(wire) : ServerLogin.read(System.in,NONCE);
        Table env=new Table();
        require(!input.deliver(null,Table.class) && !input.deliver(env,Table.class));
        Table slot=target(env);
        require(input.deliver(env,Table.class) && env.rawget(SLOT)==null);
        require(Boolean.TRUE.equals(slot.rawget("ready")) && "隔离玩家".equals(slot.rawget("user")));
        String user="",server="";
        if (args.length>0) {
            user=new String(new char[1024]).replace('\0','橘');
            server=new String(new char[1024]).replace('\0','服');
        }
        require(user.equals(slot.rawget("userPassword")) && server.equals(slot.rawget("serverPassword")));
        Table second=target(env);
        require(input.deliver(env,Table.class) && second.rawget("userPassword")==null);
        System.out.println("PASS "+(args.length==0?"empty":"UTF-8 6 KiB")+" passwords, target binding, invalid frames and single delivery");
    }
}
