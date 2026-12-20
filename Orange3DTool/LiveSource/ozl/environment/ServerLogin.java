package ozl.environment;

import java.io.IOException;
import java.io.InputStream;
import java.lang.reflect.Method;
import java.nio.ByteBuffer;
import java.nio.charset.StandardCharsets;
import java.util.Arrays;

/** The launcher's single child-stdin frame, consumed only by its own session UI. */
final class ServerLogin {
    private static final String SLOT = "OZLSessionLogin";
    private String[] fields;

    private ServerLogin(String[] values) { fields = values; }

    static ServerLogin read(InputStream input, String nonce) throws IOException {
        byte[] data = new byte[12288];
        try {
            int size = 0;
            while (size < data.length) {
                int count = input.read(data, size, data.length - size);
                if (count < 0) break;
                size += count;
            }
            if (size == data.length) throw new IOException("login frame too large");
            String[] values = StandardCharsets.UTF_8.newDecoder().decode(ByteBuffer.wrap(data,0,size)).toString().split("\n",-1);
            if (values.length != 9 || !values[8].isEmpty() || !"OZL-LOGIN-1".equals(values[0]) ||
                !values[1].matches("[a-f0-9]{32}") || !values[1].equals(nonce) ||
                values[2].isEmpty() || !values[3].matches("[1-9][0-9]{0,4}") ||
                Integer.parseInt(values[3]) > 65535 || !values[4].matches("[01]") || values[5].trim().isEmpty())
                throw new IOException("invalid login frame");
            for (int i=2;i<=7;i++) {
                String v = values[i];
                if (v.length() > (i>=6 ? 1024 : 256)) throw new IOException("invalid login field");
                for (int j=0;j<v.length();j++)
                    if (v.charAt(j)<32 || v.charAt(j)==127) throw new IOException("invalid login field");
            }
            return new ServerLogin(values);
        } finally {
            Arrays.fill(data,(byte)0);
        }
    }

    synchronized boolean deliver(Object env, Class<?> table) throws ReflectiveOperationException {
        if (fields == null) return true;
        if (env == null) return false;
        Method get = table.getMethod("rawget",Object.class);
        Method set = table.getMethod("rawset",Object.class,Object.class);
        Object slot = get.invoke(env,SLOT);
        if (slot == null) return false; // Other script directories load first.
        String[] values = fields;
        fields = null;
        try {
            set.invoke(env,SLOT,null);
            if (!table.isInstance(slot)) return true;
            String[] binding = {"nonce","host","port","relay"};
            for (int i=0;i<binding.length;i++)
                if (!values[i+1].equals(get.invoke(slot,binding[i]))) return true;
            // Unlink the empty slot before filling the bridge-local table.
            set.invoke(slot,"user",values[5]);
            set.invoke(slot,"userPassword",values[6]);
            set.invoke(slot,"serverPassword",values[7]);
            set.invoke(slot,"ready",Boolean.TRUE);
            return true;
        } finally {
            Arrays.fill(values,null);
        }
    }
}
