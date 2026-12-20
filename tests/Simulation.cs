using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
class Hid:IDisposable {
 public static List<byte[]> sent=new List<byte[]>();
 public static Dictionary<int,byte[]> saved=new Dictionary<int,byte[]>();
 public static bool ignore=false;
 public Hid(string path){}
 public void Dispose(){}
 public byte[] Version(){return Packet(251,12,2,0);}
 public static byte[] Packet(params byte[] data){byte[] b=new byte[65];b[0]=3;data.CopyTo(b,1);return b;}
 public void Send(byte[] packet){
  sent.Add(packet);
  if(packet.Length!=65||packet[0]!=3)throw new Exception();
  if(packet[2]==254||packet[2]==176||ignore)return;
  byte[] response=(byte[])packet.Clone();response[1]=250;
  saved[packet[3]*100+packet[2]]=response;
 }
 public List<byte[]> Fetch(bool modern,int layer){
  var responses=new List<byte[]>();
  for(byte id=1;id<=24;id++){
   var b=Packet(250,id,(byte)layer,1);b[10]=1;b[12]=(byte)(3+id);
   if(saved.ContainsKey(layer*100+id))b=saved[layer*100+id];responses.Add(b);
  }return responses;
 }
}
class Simulation {
 static void Assert(bool ok){if(!ok)throw new Exception("Test failed");}
 static void Compare(int i,string expected){
  var a=Hid.sent[i];Assert(BitConverter.ToString(a).StartsWith(expected));Assert(a.Skip((expected.Length+1)/3).All(x=>x==0));
 }
 static void Main(){
  var original=Device.Load("");var p=original.Copy();
  p.Map[0,1]=Binding.Keys(new[]{5});
  p.Map[0,8]=new Binding(2,0x192);
  p.Map[0,16]=new Binding(2,0xea);
  p.Map[1,0]=new Binding(8,0x51);
  p.Map[1,19]=new Binding(3,0x1200);
  p.Map[2,12]=Binding.Keys(new[]{262,281},300);
  var copy=Layout.Import(p.Export());Assert(copy.Diff(p)==0);
  var after=Device.Write("",original,copy);
  Assert(Hid.sent.Count==9&&after.Diff(p)==0);
  Compare(0,"03-FD-01-01-01-00-00-00-00-00-01-00-05");
  Compare(1,"03-FD-08-01-02-00-00-00-00-00-02-92-01");
  Compare(2,"03-FD-10-01-02-00-00-00-00-00-02-EA-00");
  Compare(3,"03-FD-FE-FF");
  Compare(4,"03-FE-B0-02-08-00-00-00-00-00-01-00-51");
  Compare(5,"03-FD-13-02-03-00-00-00-00-00-01-01-00-00-00-FF");
  Compare(6,"03-FD-FE-FF");
  Compare(7,"03-FD-0C-03-01-2C-01-00-00-00-02-01-06-01-19");
  Compare(8,"03-FD-FE-FF");
  bool caught=false;
  try{Device.Write("",original,p);}catch(ChangedPad){caught=true;}Assert(caught&&Hid.sent.Count==9);
  Hid.ignore=true;var next=p.Copy();next.Map[0,2]=new Binding(2,0xe9);caught=false;
  try{Device.Write("",p,next);}catch(Unverified){caught=true;}Assert(caught);
  foreach(var bad in new[]{"1 99 1 0 1","1 1 2 0 65535","4 8 1 0 4","1 0 8 0 254","2 1 1 99999 17","3 21 3 0 255"}){
   caught=false;try{Layout.Import(new[]{"KnobStudio 12+2 v1",bad});}catch(InvalidDataException){caught=true;}Assert(caught);
  }
  Console.WriteLine("Passed batch writes, key, media, both knobs, LED, mouse, macro, three layers, readback mismatch, conflict detection, profile validation");
  Hid.ignore=false;
  var current=Device.Load("");var edited=current.Copy();
  edited.Map[2,20]=Binding.Local(104,new PcAction{Kind="happ",Title="VPN",Target="toggle"});
  var readback=Device.Write("",current,edited.Hardware());
  readback.Attach(edited);Assert(readback.Diff(edited)==0);
  Compare(Hid.sent.Count-2,"03-FD-14-03-01-00-00-00-00-00-01-00-68");
  Console.WriteLine("Passed simulated PC trigger write and readback");
 }
}
