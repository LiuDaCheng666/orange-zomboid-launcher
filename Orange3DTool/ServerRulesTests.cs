using System;using System.Collections.Generic;using System.Linq;using System.Text;
namespace PZ3D {static class ServerRulesTests {
 static void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);}
 static byte[] Rules(params string[] values){var b=new List<byte>{255,255,255,255,69,(byte)(values.Length/2),0};foreach(string v in values)b.AddRange(Encoding.UTF8.GetBytes(v+"\0"));return b.ToArray();}
 public static void Run(){
  Func<byte[],string> read=ServerPublicRules.Description;
  Check(read(Rules("description:2/2","服<LINE>","description:1/2","<RGB:1,0.5,0>中文"))=="<RGB:1,0.5,0>中文服<LINE>","fragmented rule values reassemble numerically without added characters");
  Check(read(Rules("description","Direct"))=="Direct","plain description supported");
  Check(read(Rules("description:2/3","Incomplete"))==null,"missing segments cannot look complete");
  Check(read(Rules("description:1/2","A","description:1/2","B"))==null,"duplicate chunks refused");
  Check(read(Rules("other","x"))==null,"absent description distinct from empty");
  Check(read(Rules("description","ok").Take(12).ToArray())==null,"truncation rejected");

  // The server may advertise a shorter prefix and the full text in the same reply.
  Check(read(Rules("description:1/2","新人","description:1/3","新人","description:2/2","最多4人","description:2/3","最多4人","description:3/3","组队"))=="新人最多4人组队","interleaved two and three part descriptions");
  Check(read(Rules("description:3/3","C","description:2/3","B","description:1/3","A","description:2/2","B","description:1/2","A"))=="ABC","order independent");
  Check(read(Rules("description:1/1","OLD","description:1/2","NEW","description:2/2","!"))==null,"conflicting descriptions refused");
  Check(read(Rules("description:1/1","A","description:2/2","B"))==null,"never borrow a missing segment");
  Check(read(Rules("description:1/2","A","description:1/3","A","description:2/3","B","description:3/3","C"))==null,"incomplete alternate rejected");
  Check(read(Rules("description:1/1","A","DESCRIPTION:01/01","A"))==null,"numeric alias rejected");
  Check(read(Rules("description:1/257","A"))==null,"too many segments");
  Check(read(Rules("description:0/1","A"))==null,"zero index");
  Check(read(Rules("description:1/2",new string('A',65536),"description:2/2","B"))==null,"combined description length bounded");
  Check(read(Rules("PublicDescription","Direct","description:2/3","part"))=="Direct","direct rule still takes precedence");
  Check(read(Rules("description:1/1","A").Concat(new byte[]{0}).ToArray())==null,"trailing data rejected");
  var invalid=Rules("description:1/1","A");invalid[invalid.Length-2]=255;
  Check(read(invalid)==null,"invalid UTF-8 rejected");
  Console.WriteLine("PASS server rules description: 18 fixtures");
 }
 public static int Main(){try{Run();return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
}}
