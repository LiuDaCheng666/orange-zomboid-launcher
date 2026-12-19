package zombie.Lua;
import se.krka.kahlua.vm.LuaClosure;
import se.krka.kahlua.vm.Prototype;
/** Synthetic event boundary. Only exercise the signature and nullable comparisons. */
public final class LuaEventManager {
 public static Prototype existing;
 public static LuaClosure binding;
 public static void reroute(Prototype candidate,LuaClosure callback){
  if(existing.source.equals(candidate.source) && existing.name.equals(candidate.name))binding=callback;
 }
 public static boolean outside(String receiver){return receiver.equals("not a reload");}
}
