using System;
using System.IO;
using System.Linq;
using System.Threading;

// One confirmed spare position on the 12+2, firmware byte 0.
// 18 unmodified A-Z / 1-6 HID keys, 5 bits each. No text, URLs, paths or script input.
sealed class Portable {
 public int Volume;
 public bool English;
 public Layout Actions=new Layout();
 static readonly int[] positions=new Layout().Positions().ToArray();
 static readonly int[] triggers=Layout.Triggers().ToArray();
 static readonly string[] vpn={"toggle","connect","disconnect"};
 static readonly string[] mouse={"left","right","middle"};
 static ushort Check(byte[] data){
  int crc=65535;
  for(int n=0;n<9;n++){
   crc^=data[n]<<8;
   for(int i=0;i<8;i++)crc=((crc<<1)^((crc&32768)!=0?0x1021:0))&65535;
  }
  return (ushort)crc;
 }
 public static byte[] Factory(){return Binding.Keys(new[]{16}).Encode(1,13);}
 public static byte[] Packet(Layout layout){
  byte[] raw;
  if(layout.Model!="12+2"||layout.Raw.Count!=72||!layout.Raw.TryGetValue(13,out raw))return null;
  var result=(byte[])raw.Clone();result[1]=253;return result;
 }
 public static bool Available(Layout layout){
  var packet=Packet(layout);
  return packet!=null&&(packet.SequenceEqual(Factory())||Decode(packet)!=null);
 }
 public static byte[] Build(Layout layout,int volume,bool english){
  if(layout.Model!="12+2"||volume<1||volume>5)throw new InvalidDataException();
  byte[] data={75,83,(byte)(16+volume+(english?8:0)),0,0,0,0,0,0,0,0};
  foreach(int pos in layout.LocalKeys()){
   var binding=layout.At(pos);var a=binding.Pc;
   if(a.Kind!="happ"&&a.Kind!="click")continue;
   int offset=a.Kind=="happ"?3:5;
   if(data[offset]!=0)continue; // first of each kind, in layer and key order
   a.Validate();
   int t=Array.IndexOf(triggers,binding.Codes[0]);
   if(t<0||layout.Used(binding.Codes[0],pos))throw new InvalidDataException();
   int option=Array.IndexOf(offset==3?vpn:mouse,a.Target);
   data[offset]=(byte)((option+1)*64+Array.IndexOf(positions,pos));
   data[offset+1]=(byte)t;
   if(offset==5){
    int ms=int.Parse(a.Args);data[7]=(byte)ms;data[8]=(byte)(ms>>8);
   }
  }
  ushort crc=Check(data);data[9]=(byte)crc;data[10]=(byte)(crc>>8);
  int[] keys=Enumerable.Repeat(4,18).ToArray();
  for(int i=0;i<88;i++)keys[i/5]+=((data[i/8]>>(i%8))&1)<<(i%5);
  return Binding.Keys(keys).Encode(1,13);
 }
 public static Portable Decode(byte[] packet){
  if(packet==null||packet.Length!=65||packet[10]!=18)return null;
  var keys=new int[18];
  for(int i=0;i<18;i++){
   keys[i]=packet[12+2*i];if(keys[i]<4||keys[i]>35)return null;
  }
  if(keys[17]>11||!Binding.Keys(keys).Encode(1,13).SequenceEqual(packet))return null;
  var b=new byte[11];
  for(int i=0;i<88;i++)b[i/8]|=(byte)((((keys[i/5]-4)>>(i%5))&1)<<(i%8));
  if(b[0]!=75||b[1]!=83||b[2]>>4!=1||Check(b)!=b[9]+256*b[10])return null;
  var result=new Portable{Volume=b[2]&7,English=(b[2]&8)!=0};
  if(result.Volume<1||result.Volume>5)return null;
  int interval=b[7]+256*b[8];
  foreach(int offset in new[]{3,5}){
   if(b[offset]==0){
    if(b[offset+1]!=0||offset==5&&interval!=0)return null;
    continue;
   }
   int option=(b[offset]>>6)-1,index=b[offset]&63,t=b[offset+1];
   if(option<0||index>=positions.Length||t>=triggers.Length)return null;
   int pos=positions[index];
   if(result.Actions.At(pos)!=null||result.Actions.Used(triggers[t],pos))return null;
   if(offset==5&&(interval<20||interval>60000))return null;
   var action=offset==3?new PcAction{Title="Happ VPN",Kind="happ",Target=vpn[option]}:
     new PcAction{Title=result.English?"Autoclicker":"Автокликер",Kind="click",Target=mouse[option],Args=interval.ToString()};
   result.Actions.Map[pos/100,pos%100]=Binding.Local(triggers[t],action);
  }
  return result;
 }
 public bool Matches(Layout layout){
  if(layout.Model!="12+2")return false;
  foreach(int p in Actions.LocalKeys()){
   var a=Actions.At(p);
   if(layout.At(p)==null||!Binding.Same(a.Wire(),layout.At(p).Wire())||layout.Used(a.Codes[0],p))return false;
  }
  return true;
 }
 public bool Approved(Layout layout){
  if(!Matches(layout))return false;
  foreach(int p in Actions.LocalKeys()){
   var a=Actions.At(p).Pc;var local=layout.At(p).Pc;
   if(local==null||local.Kind!=a.Kind||local.Target!=a.Target||local.Args!=a.Args)return false;
  }
  return true;
 }
}

partial class Device {
 public static Layout SavePortable(string path,Layout baseline,byte[] target){
  if(target==null||!Portable.Available(baseline))throw new ChangedPad();
  var settings=Portable.Decode(target);
  if(!target.SequenceEqual(Portable.Factory())&&(settings==null||!settings.Matches(baseline)))throw new InvalidDataException();
  using(var h=new Hid(path)){
   var before=Read(h);
   if(settings!=null&&!settings.Matches(before))throw new ChangedPad();
   if(!Portable.Available(before)||before.Raw.Any(x=>!baseline.Raw[x.Key].SequenceEqual(x.Value)))throw new ChangedPad();
   if(target.SequenceEqual(Portable.Packet(before)))return before;
   h.Send(target);Thread.Sleep(25);
   h.Send(Hid.Packet(253,254,255));Thread.Sleep(450);
   Layout after;
   try{after=Read(h);}catch{throw new Unverified();}
   if(!Portable.Available(after)||!target.SequenceEqual(Portable.Packet(after))||
      before.Raw.Any(x=>x.Key!=13&&!after.Raw[x.Key].SequenceEqual(x.Value)))throw new Unverified();
   return after;
  }
 }
}
