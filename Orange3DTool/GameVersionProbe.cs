using System;
using System.IO;
using System.IO.Compression;
using System.Text;
namespace PZ3D {
 public static class GameVersionProbe {
  const int Maximum=2*1024*1024;
  sealed class Constant {public int Tag,A,B,Number;public string Text;}
  sealed class Reader {readonly byte[] bytes;public int Position;public int Length{get{return bytes.Length;}}public Reader(byte[] value){bytes=value;}public int U1(){Need(1);return bytes[Position++];}public int U2(){return (U1()<<8)|U1();}public int U4(){uint value=((uint)U2()<<16)|(uint)U2();if(value>int.MaxValue)throw new InvalidDataException();return (int)value;}public void Need(int count){if(count<0||count>bytes.Length-Position)throw new InvalidDataException();}public byte[] Take(int count){Need(count);var value=new byte[count];Buffer.BlockCopy(bytes,Position,value,0,count);Position+=count;return value;}public void Skip(int count){Need(count);Position+=count;}}
  static Constant Get(Constant[] pool,int index,int tag){if(index<=0||index>=pool.Length||pool[index]==null||pool[index].Tag!=tag)throw new InvalidDataException();return pool[index];}
  static string Text(Constant[] pool,int index){return Get(pool,index,1).Text;}
  static string Class(Constant[] pool,int index){return Text(pool,Get(pool,index,7).A);}
  static string ModifiedUtf8(byte[] bytes){var text=new StringBuilder();for(int index=0;index<bytes.Length;){int first=bytes[index++],value;if(first>=1&&first<=127)value=first;else if(first>=192&&first<=223){if(index>=bytes.Length||(bytes[index]&192)!=128)throw new InvalidDataException();value=((first&31)<<6)|(bytes[index++]&63);if(value<128&&!(first==192&&value==0))throw new InvalidDataException();}else if(first>=224&&first<=239){if(index+1>=bytes.Length||(bytes[index]&192)!=128||(bytes[index+1]&192)!=128)throw new InvalidDataException();value=((first&15)<<12)|((bytes[index]&63)<<6)|(bytes[index+1]&63);index+=2;if(value<2048)throw new InvalidDataException();}else throw new InvalidDataException();text.Append((char)value);}return text.ToString();}
  static bool Member(Constant[] pool,int index,int tag,string owner,string name,string descriptor){var member=Get(pool,index,tag);var type=Get(pool,member.B,12);return Class(pool,member.A)==owner&&Text(pool,type.A)==name&&Text(pool,type.B)==descriptor;}
  public static Version Read(string game){string suffix;return ReadWithSuffix(game,out suffix);}
  internal static Version ReadWithSuffix(string game,out string suffix){suffix="";try{string file=Path.Combine(Path.GetFullPath(game),"projectzomboid.jar");LauncherMaintenance.NoReparse(file);if(!File.Exists(file))return null;using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var archive=new ZipArchive(stream,ZipArchiveMode.Read)){ZipArchiveEntry found=null;foreach(var entry in archive.Entries){if(entry.FullName!="zombie/core/Core.class")continue;if(found!=null)return null;found=entry;}if(found==null||found.Length<10||found.Length>Maximum)return null;using(var input=found.Open()){var bytes=new byte[(int)found.Length];int offset=0,count;while(offset<bytes.Length&&(count=input.Read(bytes,offset,bytes.Length-offset))>0)offset+=count;if(offset!=bytes.Length||input.ReadByte()!=-1)return null;return Parse(bytes,out suffix);}}}catch{return null;}}
  static Version Parse(byte[] bytes,out string suffix){suffix="";var r=new Reader(bytes);if(r.U2()!=0xcafe||r.U2()!=0xbabe)throw new InvalidDataException();r.U2();int major=r.U2();if(major<45||major>70)throw new InvalidDataException();int count=r.U2();if(count<2)throw new InvalidDataException();var pool=new Constant[count];for(int index=1;index<count;index++){var c=new Constant{Tag=r.U1()};pool[index]=c;switch(c.Tag){case 1:c.Text=ModifiedUtf8(r.Take(r.U2()));break;case 3:c.Number=unchecked((int)(((uint)r.U2()<<16)|(uint)r.U2()));break;case 4:r.Skip(4);break;case 5:case 6:r.Skip(8);if(++index>=count)throw new InvalidDataException();break;case 7:case 8:case 16:case 19:case 20:c.A=r.U2();break;case 9:case 10:case 11:case 12:case 17:case 18:c.A=r.U2();c.B=r.U2();break;case 15:c.A=r.U1();c.B=r.U2();break;default:throw new InvalidDataException();}}
   foreach(var c in pool){if(c==null)continue;switch(c.Tag){case 7:case 8:case 16:case 19:case 20:Text(pool,c.A);break;case 9:case 10:case 11:Class(pool,c.A);Get(pool,c.B,12);break;case 12:Text(pool,c.A);Text(pool,c.B);break;case 17:case 18:Get(pool,c.B,12);break;case 15:if(c.A<1||c.A>9||c.B<=0||c.B>=pool.Length||pool[c.B]==null||pool[c.B].Tag<9||pool[c.B].Tag>11)throw new InvalidDataException();break;}}
   r.U2();if(Class(pool,r.U2())!="zombie/core/Core")throw new InvalidDataException();int superclass=r.U2();if(superclass!=0)Class(pool,superclass);int interfaces=r.U2();for(int index=0;index<interfaces;index++)Class(pool,r.U2());int fields=r.U2();for(int index=0;index<fields;index++)SkipMember(r,pool);
   int methods=r.U2();Version result=null;bool appendBuild=false;byte[] buildBody=null;
   for(int index=0;index<methods;index++){
    int access=r.U2();string name=Text(pool,r.U2()),descriptor=Text(pool,r.U2());int attributes=r.U2();
    for(int item=0;item<attributes;item++){
     string attribute=Text(pool,r.U2());int length=r.U4();byte[] body=r.Take(length);
     if(name=="<clinit>"&&descriptor=="()V"&&(access&8)!=0&&attribute=="Code"){if(result!=null)throw new InvalidDataException();result=Code(body,pool,out appendBuild,out suffix);}
     if(name=="getGameAndBuildVersion"&&descriptor=="()Ljava/lang/String;"&&(access&8)==0&&attribute=="Code"){if(buildBody!=null)throw new InvalidDataException();buildBody=body;}
    }
   }
   byte[] bootstraps=null;int classAttributes=r.U2();for(int index=0;index<classAttributes;index++){string name=Text(pool,r.U2());byte[] body=r.Take(r.U4());if(name=="BootstrapMethods"){if(bootstraps!=null)throw new InvalidDataException();bootstraps=body;}}
   if(r.Position!=r.Length)throw new InvalidDataException();return FullBuildVersion(result,appendBuild,buildBody,pool,bootstraps);
  }
  // New builds append the hotfix number in this exact getter instead of the
  // GameVersion constructor. Resolve its own StringConcatFactory recipe only;
  // unrelated constants, optional version.txt and Steam build IDs are not versions.
  static Version FullBuildVersion(Version basis,bool appendable,byte[] body,Constant[] pool,byte[] bootstraps){
   if(basis==null||!appendable||body==null||bootstraps==null)return basis;
   byte[] code=CodeBytes(body,pool);var positions=new System.Collections.Generic.List<int>();for(int offset=0;offset<code.Length;offset=Next(code,offset))positions.Add(offset);
   if(positions.Count!=4)return basis;int a=positions[0],b=positions[1],c=positions[2],d=positions[3];
   if(code[a]!=178||!Member(pool,Operand(code,a+1),9,"zombie/core/Core","gameVersion","Lzombie/core/GameVersion;")||code[b]!=184||!Member(pool,Operand(code,b+1),10,"java/lang/String","valueOf","(Ljava/lang/Object;)Ljava/lang/String;")||code[c]!=186||code[d]!=176||code[c+3]!=0||code[c+4]!=0)return basis;
   var dynamic=Get(pool,Operand(code,c+1),18);var type=Get(pool,dynamic.B,12);if(Text(pool,type.B)!="(Ljava/lang/String;)Ljava/lang/String;")return basis;
   var reader=new Reader(bootstraps);int count=reader.U2();if(dynamic.A>=count)return basis;int handle=0;int[] arguments=null;
   for(int index=0;index<count;index++){int method=reader.U2(),length=reader.U2();var values=new int[length];for(int argument=0;argument<length;argument++)values[argument]=reader.U2();if(index==dynamic.A){handle=method;arguments=values;}}
   if(reader.Position!=reader.Length||arguments==null||arguments.Length!=1)return basis;
   var target=Get(pool,handle,15);if(target.A!=6||!Member(pool,target.B,10,"java/lang/invoke/StringConcatFactory","makeConcatWithConstants","(Ljava/lang/invoke/MethodHandles$Lookup;Ljava/lang/String;Ljava/lang/invoke/MethodType;Ljava/lang/String;[Ljava/lang/Object;)Ljava/lang/invoke/CallSite;"))return basis;
   string recipe=Text(pool,Get(pool,arguments[0],8).A);if(recipe.Length<3||recipe[0]!=(char)1||!System.Text.RegularExpressions.Regex.IsMatch(recipe.Substring(1),@"^\.[0-9]{1,5}(?:\.[0-9]{1,5})?$"))return basis;
   Version full;return Version.TryParse(basis+recipe.Substring(1),out full)?full:basis;
  }
  static void SkipMember(Reader r,Constant[] pool){r.U2();Text(pool,r.U2());Text(pool,r.U2());SkipAttributes(r,pool);}
  static void SkipAttributes(Reader r,Constant[] pool){int count=r.U2();for(int index=0;index<count;index++){Text(pool,r.U2());r.Skip(r.U4());}}
  static int Operand(byte[] code,int offset){if(offset<0||offset+1>=code.Length)throw new InvalidDataException();return (code[offset]<<8)|code[offset+1];}
  static int Next(byte[] code,int offset){int op=code[offset],length=1;if(op>201)throw new InvalidDataException();if(op==16||op==18||op>=21&&op<=25||op>=54&&op<=58||op==169||op==188)length=2;else if(op==17||op==19||op==20||op==132||op>=153&&op<=168||op>=178&&op<=184||op==187||op==189||op==192||op==193||op==198||op==199)length=3;else if(op==197)length=4;else if(op==185||op==186||op==200||op==201)length=5;else if(op==196){if(offset+1>=code.Length)throw new InvalidDataException();int widened=code[offset+1];if(widened!=132&&widened!=169&&!(widened>=21&&widened<=25)&&!(widened>=54&&widened<=58))throw new InvalidDataException();length=widened==132?6:4;}else if(op==170||op==171){int aligned=(offset+4)&~3;if(aligned+8>code.Length)throw new InvalidDataException();var reader=new Reader(code);reader.Position=aligned;reader.Skip(4);if(op==170){int low=Signed4(reader),high=Signed4(reader);long slots=(long)high-low+1;if(slots<0||slots>code.Length/4)throw new InvalidDataException();reader.Skip((int)slots*4);}else{int slots=reader.U4();if(slots>code.Length/8)throw new InvalidDataException();reader.Skip(slots*8);}return reader.Position;}if(length>code.Length-offset)throw new InvalidDataException();return offset+length;}
  static int Signed4(Reader r){return unchecked((int)(((uint)r.U2()<<16)|(uint)r.U2()));}
  static bool Integer(byte[] code,int offset,Constant[] pool,out int value){int op=code[offset];value=0;if(op>=2&&op<=8){value=op-3;return true;}if(op==16){value=(sbyte)code[offset+1];return true;}if(op==17){value=(short)Operand(code,offset+1);return true;}if(op==18||op==19){int index=op==18?code[offset+1]:Operand(code,offset+1);if(index<=0||index>=pool.Length||pool[index]==null)throw new InvalidDataException();if(pool[index].Tag==3){value=pool[index].Number;return true;}}return false;}
  static byte[] CodeBytes(byte[] body,Constant[] pool){var r=new Reader(body);r.U2();r.U2();int length=r.U4();if(length==0||length>65535)throw new InvalidDataException();byte[] code=r.Take(length);int handlers=r.U2();for(int index=0;index<handlers;index++){int start=r.U2(),end=r.U2(),handler=r.U2(),type=r.U2();if(start>=end||end>length||handler>=length)throw new InvalidDataException();if(type!=0)Get(pool,type,7);}SkipAttributes(r,pool);if(r.Position!=r.Length)throw new InvalidDataException();return code;}
  static Version Code(byte[] body,Constant[] pool,out bool appendable,out string suffix){
   appendable=false;suffix="";
   byte[] code=CodeBytes(body,pool);var instructions=new System.Collections.Generic.List<int>();
   for(int offset=0;offset<code.Length;offset=Next(code,offset))instructions.Add(offset);
   Version result=null;
   for(int i=0;i+6<instructions.Count;i++){
    int allocation=instructions[i];
    if(code[allocation]!=187||Class(pool,Operand(code,allocation+1))!="zombie/core/GameVersion"||code[instructions[i+1]]!=89)continue;
    int major,minor,patch;
    if(!Integer(code,instructions[i+2],pool,out major)||!Integer(code,instructions[i+3],pool,out minor)||major<0||major>65535||minor<0||minor>65535)continue;
    int labelIndex=i+4;bool typedPatch=Integer(code,instructions[labelIndex],pool,out patch);
    if(typedPatch)labelIndex++;
    if(labelIndex+2>=instructions.Count)continue;
    int label=instructions[labelIndex],construct=instructions[labelIndex+1],store=instructions[labelIndex+2];
    if(code[label]!=18&&code[label]!=19)continue;
    string descriptor=typedPatch?"(IIILjava/lang/String;)V":"(IILjava/lang/String;)V";
    if(code[construct]!=183||!Member(pool,Operand(code,construct+1),10,"zombie/core/GameVersion","<init>",descriptor))continue;
    if(code[store]!=179||!Member(pool,Operand(code,store+1),9,"zombie/core/Core","gameVersion","Lzombie/core/GameVersion;"))continue;
    if(result!=null)return null;
    string text=Text(pool,Get(pool,code[label]==18?code[label+1]:Operand(code,label+1),8).A);
    if(typedPatch){
     // 42.23 represents the numeric patch and the release label separately.
     if(minor>999||patch<0||patch>999||!System.Text.RegularExpressions.Regex.IsMatch(text,@"\A(?:[A-Za-z_+\-][A-Za-z0-9_+.\-]*)?\z"))return null;
     result=new Version(major,minor,patch);suffix=text;
    }else{
     int revision=0;bool numeric=System.Text.RegularExpressions.Regex.IsMatch(text,@"^\.[0-9]{1,5}$")&&int.TryParse(text.Substring(1),out revision)&&revision<=65535;
     appendable=text==""||numeric;result=numeric?new Version(major,minor,revision):new Version(major,minor);
    }
   }
   return result;
  }
 }
}
