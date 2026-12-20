using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

class Binding {
 public PcAction Pc;
 public static Binding Local(int trigger,PcAction pc){return new Binding(9,trigger){Pc=pc};}
 public Binding Wire(){return Pc==null?this:Keys(Codes);}
 public int Type, Delay;
 public int[] Codes;
 public Binding(int type,params int[] codes){Type=type;Codes=codes;}
 public static Binding Keys(int[] codes,int delay=0){return new Binding(1,codes){Delay=delay};}
 public string Line {get{return Type+" "+Delay+" "+string.Join(" ",Codes);}}
 public static bool Same(Binding a,Binding b){return a==b || (a!=null && b!=null && a.Line==b.Line && (a.Pc==b.Pc || a.Pc!=null&&b.Pc!=null&&a.Pc.Pack()==b.Pc.Pack()));}
 public static int[] Mouse={1,2,4,0x100,0x200,0x1100,0x1200,0x2100,0x2200,0x4100,0x4200};
 public static int[] Media={0xe9,0xea,0xe2,0xcd,0xb6,0xb5,0xb7,0x6f,0x70,0x192,0x194,0x18a,0x223,0x224,0x225,0x227,0x152,0x153,0x154,0x155};
 public static int[] Ids=Enumerable.Range(1,15).Concat(Enumerable.Range(16,9)).ToArray();
 public static Binding Decode(byte[] b){
  int n=b[10],d=b[5]+256*b[6];
  if(b[4]==1 && n<=20) {
   var keys=new List<int>();
   for(int i=0;i<Math.Max(1,n);i++){
    int code=b[11+2*i]*256+b[12+2*i];
    if(code!=0)keys.Add(code);
   }
   if(keys.Count==0)keys.Add(0);
   return Keys(keys.ToArray(),d);
  }
  if(b[4]==2)return new Binding(2,b[11]+256*b[12]);
  if(b[4]==3 && b[13]==0 && b[14]==0 && (b[15]==1||b[15]==255||b[15]==0))
   return new Binding(3,b[11]*4096+b[12]+(b[15]==255?512:b[15]*256));
  return new Binding(0,b[4]);
 }
 public bool Valid(bool led){
  if(Codes==null||Codes.Length<1||Delay<0||Delay>6000)return false;
  int k=Codes[0];
  if(led)return Type==8 && Delay==0 && Codes.Length==1 && (k==0||k==5||(k>=17&&k<=116&&(k&15)>0&&(k&15)<=4));
  if(Type==1)return Codes.Length<=18 && Codes.All(x=>x>=0&&x<=65535 && ((x&255)==0 || ((x&255)>=4&&(x&255)<=115))) && (Codes.Length==1 || Codes.All(x=>x>0));
  return Codes.Length==1 && Delay==0 && (Type==2 && (k==0||Media.Contains(k)) || Type==3 && Mouse.Contains(k));
 }
 public byte[] Encode(int layer,int id){
  if(layer<1||layer>3||(!Ids.Contains(id)&&id!=176)||!Valid(id==176))throw new InvalidDataException();
  var b=Hid.Packet((byte)(id==176?254:253),(byte)id,(byte)layer,(byte)Type,(byte)Delay,(byte)(Delay>>8));
  b[10]=1;int k=Codes[0];
  if(Type==1){
   b[10]=(byte)(Codes.Length==1 && (k&255)==0?0:Codes.Length);
   for(int i=0;i<Codes.Length;i++){b[11+i*2]=(byte)(Codes[i]>>8);b[12+i*2]=(byte)Codes[i];}
  }else if(Type==2){b[10]=2;b[11]=(byte)k;b[12]=(byte)(k>>8);}
  else if(Type==3){b[11]=(byte)(k>>12);b[12]=(byte)k;b[15]=(byte)((k&512)!=0?255:(k>>8)&1);}
  else b[12]=(byte)k;
  return b;
 }
}
class Layout {
 public readonly int Buttons,Dials;
 public Layout(int buttons=12,int dials=2){
  if(buttons<1||buttons>15||dials<0||dials>3)throw new InvalidDataException();
  Buttons=buttons;Dials=dials;
 }
 public string Model{get{return Buttons+"+"+Dials;}}
 public bool Supports(int key){return key>=0&&key<=Buttons||key>=16&&key<16+3*Dials;}
 public IEnumerable<int> Active{get{return Binding.Ids.Where(Supports);}}
 public Layout Empty(){return new Layout(Buttons,Dials);}
 public IEnumerable<int> Positions(){for(int l=0;l<3;l++)foreach(int k in Active)yield return l*100+k;}
 public Binding At(int pos){return Map[pos/100,pos%100];}
 public IEnumerable<int> LocalKeys(){return Positions().Where(pos=>At(pos)!=null&&At(pos).Pc!=null);}
 public Layout Hardware(){
  Layout result=Copy();foreach(int p in LocalKeys())result.Map[p/100,p%100]=At(p).Wire();return result;
 }
 public static IEnumerable<int> Triggers(){
  foreach(int m in new[]{0,1,2,4,3,5,6,7})for(int k=104;k<=115;k++)yield return m*256+k;
 }
 public bool Used(int code,int except){
  foreach(int p in Positions()){
   var a=At(p);if(p==except||a==null||(a.Type!=1&&a.Pc==null))continue;
   if(a.Codes.Any(c=>((c&255)|((((c>>8)|(c>>12))&15)<<8))==code))return true;
  }
  return false;
 }
 public void Attach(Layout local){
  if(Model!=local.Model)throw new InvalidDataException();
  foreach(int pos in local.LocalKeys()){
   var binding=local.At(pos);
   if(Binding.Same(At(pos),binding.Wire())&&!Used(binding.Codes[0],pos))Map[pos/100,pos%100]=binding;
  }
 }
 public System.Collections.Generic.Dictionary<int,byte[]> Raw=new Dictionary<int,byte[]>();
 public Binding[,] Map=new Binding[3,25];
 public static int[] All=new[]{0}.Concat(Binding.Ids).ToArray();
 public Layout Copy(){return new Layout(Buttons,Dials){Map=(Binding[,])Map.Clone(),Raw=Raw};}
 public int Diff(Layout other){
  int n=0;for(int l=0;l<3;l++)foreach(int id in All)if(!Binding.Same(Map[l,id],other.Map[l,id]))n++;return n;
 }
 public string[] Export(){
  var lines=new List<string>{"KnobStudio "+Model+" v1"};
  for(int l=0;l<3;l++)foreach(int id in All){
   var a=Map[l,id];if(a==null||a.Pc!=null)continue;
   if(!Supports(id)||!a.Valid(id==0))throw new InvalidDataException();
   lines.Add((l+1)+" "+id+" "+a.Line);
  }
  if(lines.Count==1)throw new InvalidDataException();return lines.ToArray();
 }
 public static Layout Import(string[] lines){
  if(lines.Length<2||lines.Length>76)throw new InvalidDataException();
  var m=System.Text.RegularExpressions.Regex.Match(lines[0],@"^KnobStudio ([1-9]|1[0-5])\+([0-3]) v1$");
  if(!m.Success)throw new InvalidDataException();
  Layout result=new Layout(int.Parse(m.Groups[1].Value),int.Parse(m.Groups[2].Value));
  foreach(var ln in lines.Skip(1)){
   int[] f=ln.Split(' ').Select(x=>int.Parse(x,System.Globalization.NumberStyles.None)).ToArray();
   if(f.Length<5||f[0]<1||f[0]>3||!result.Supports(f[1]))throw new InvalidDataException();
   var a=new Binding(f[2],f.Skip(4).ToArray()){Delay=f[3]};
   if(!a.Valid(f[1]==0)||result.Map[f[0]-1,f[1]]!=null)throw new InvalidDataException();
   result.Map[f[0]-1,f[1]]=a;
  }
  return result;
 }
 public void Merge(Layout from){
  if(Model!=from.Model)throw new InvalidDataException();
  for(int l=0;l<3;l++)foreach(int id in All)if(from.Map[l,id]!=null)Map[l,id]=from.Map[l,id];
 }
}
class WrongPad:Exception{}
class ChangedPad:Exception{}
class Unverified:Exception{}
partial class Device {
 static Layout Read(Hid h){
  var v=h.Version();
  if(v[1]!=251||v[2]<1||v[2]>15||v[3]>3||v[4]>9)throw new WrongPad();
  var p=new Layout(v[2],v[3]);
  // Legacy firmware sends the full 15 + 3 slot table, including unused positions.
  for(int l=0;l<3;l++){
   foreach(var b in h.Fetch(false,l+1)){
    if(b[1]!=250||b[3]!=l+1)throw new InvalidDataException();
    int id=b[2];
    if(p.Model=="12+2"&&v[4]==0&&id>=1&&id<=24)p.Raw.Add(100*l+id,b);
    if(id==0||!p.Supports(id))continue;
    if(p.Map[l,id]!=null)throw new InvalidDataException();
    p.Map[l,id]=Binding.Decode(b);
   }
   if(p.Active.Any(id=>p.Map[l,id]==null))throw new InvalidDataException();
  }
  return p;
 }
 public static Layout Load(string path){using(var h=new Hid(path))return Read(h);}
 public static Layout Write(string path,Layout baseline,Layout edits){
  using(var h=new Hid(path)){
   var before=Read(h);
   if(before.Model!=baseline.Model||before.Model!=edits.Model)throw new ChangedPad();
   var plan=new List<byte[]>[3];var check=before.Empty();
   for(int l=0;l<3;l++){
    plan[l]=new List<byte[]>();
    foreach(int id in Layout.All){
     Binding a=edits.Map[l,id],old=baseline.Map[l,id];
     if(Binding.Same(a,old))continue;
     if(!before.Supports(id)||id!=0 && (old==null||!Binding.Same(before.Map[l,id],old)))throw new ChangedPad();
     if(a==null)throw new InvalidDataException();
     plan[l].Add(a.Encode(l+1,id==0?176:id));
     check.Map[l,id]=a;
    }
   }
   foreach(var layer in plan){
    if(layer.Count==0)continue;
    foreach(var b in layer){h.Send(b);Thread.Sleep(10);}
    h.Send(Hid.Packet(253,254,255));Thread.Sleep(250);
   }
   Layout actual;
   try{actual=Read(h);if(actual.Model!=before.Model)throw new Unverified();}catch{throw new Unverified();}
   for(int l=0;l<3;l++){
    foreach(int id in Binding.Ids)if(check.Map[l,id]!=null&&!Binding.Same(actual.Map[l,id],check.Map[l,id]))throw new Unverified();
    actual.Map[l,0]=edits.Map[l,0];
   }
   return actual;
  }
 }
}
