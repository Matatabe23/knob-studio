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
 public static byte buttons=12,dials=2,firmware=0;
 public static bool disturbNeighbor=false;
 public byte[] Version(){return Packet(251,buttons,dials,firmware);}
 public static byte[] Packet(params byte[] data){byte[] b=new byte[65];b[0]=3;data.CopyTo(b,1);return b;}
 public void Send(byte[] packet){
  sent.Add(packet);
  if(packet.Length!=65||packet[0]!=3)throw new Exception();
  if(packet[2]==254&&disturbNeighbor)saved[324][64]^=1;
  if(packet[2]==254||packet[2]==176||ignore)return;
  byte[] response=(byte[])packet.Clone();response[1]=250;
  saved[packet[3]*100+packet[2]]=response;
 }
 public List<byte[]> Fetch(bool modern,int layer){
  var responses=new List<byte[]>();
  for(byte id=1;id<=24;id++){
   var b=Packet(250,id,(byte)layer,1);b[10]=1;b[12]=(byte)(3+id);
   if(saved.ContainsKey(layer*100+id))b=(byte[])saved[layer*100+id].Clone();
   responses.Add(b);
  }return responses;
 }
}
class Simulation {
 static void Assert(bool ok){if(!ok)throw new Exception("Test failed");}
 static void Compare(int i,string expected){
  var a=Hid.sent[i];Assert(BitConverter.ToString(a).StartsWith(expected));Assert(a.Skip((expected.Length+1)/3).All(x=>x==0));
 }
 static void Reject<T>(Action operation,int writes=0) where T:Exception {
  int start=Hid.sent.Count;
  try{operation();}catch(T){Assert(Hid.sent.Count==start+writes);return;}
  throw new Exception("Expected "+typeof(T).Name);
 }
 static byte[] AsReply(byte[] packet){
  var b=(byte[])packet.Clone();b[1]=250;return b;
 }
 static void PortableTests(){
  Hid.buttons=12;Hid.dials=2;Hid.saved.Clear();Hid.sent.Clear();
  var original=Device.Load("");
  Assert(Portable.Available(original)&&original.Raw.Count==72);
  var factory=Hid.Packet(253,13,1,1,0,0,0,0,0,1,0,16);
  Assert(Portable.Factory().SequenceEqual(factory)&&Portable.Packet(original).SequenceEqual(factory));
  Assert(Portable.Decode(factory)==null&&Portable.Decode(null)==null);
  for(int volume=1;volume<=5;volume++){
   var onlySettings=Portable.Decode(Portable.Build(original,volume,volume%2==0));
   Assert(onlySettings.Volume==volume&&onlySettings.English==(volume%2==0)&&!onlySettings.Actions.LocalKeys().Any());
  }
  // First/last active positions and first/last supported triggers.
  var local=original.Copy();
  local.Map[0,1]=Binding.Local(104,new PcAction{Kind="happ",Title="VPN",Target="toggle"});
  local.Map[2,21]=Binding.Local(7*256+115,new PcAction{Kind="click",Title="Click",Target="middle",Args="60000"});
  var target=Portable.Build(local,5,true);
  Assert(target.SequenceEqual(Binding.Keys(new[]{15,30,24,30,5,4,5,4,25,35,27,4,10,25,11,31,21,11}).Encode(1,13)));
  var settings=Portable.Decode(target);
  Assert(settings.English&&settings.Volume==5&&settings.Actions.LocalKeys().SequenceEqual(new[]{1,221}));
  Assert(settings.Approved(local)&&settings.Matches(local.Hardware())&&!settings.Approved(local.Hardware()));
  Assert(!settings.Matches(original)&&!settings.Matches(new Layout(15,3)));
  var wrong=local.Copy();
  wrong.Map[0,1]=Binding.Local(104,new PcAction{Kind="happ",Title="VPN",Target="disconnect"});
  Assert(settings.Matches(wrong)&&!settings.Approved(wrong));
  var conflict=local.Copy();conflict.Map[1,2]=Binding.Keys(new[]{4,104});
  Assert(!settings.Matches(conflict));
  Reject<InvalidDataException>(()=>Portable.Build(conflict,1,false));
  conflict=local.Copy();conflict.Map[0,1]=Binding.Local(103,local.At(1).Pc);
  Reject<InvalidDataException>(()=>Portable.Build(conflict,1,false));
  conflict.Map[0,1]=Binding.Local(116,local.At(1).Pc);
  Reject<InvalidDataException>(()=>Portable.Build(conflict,1,false));
  Reject<InvalidDataException>(()=>Portable.Build(local,0,false));
  Reject<InvalidDataException>(()=>Portable.Build(local,6,false));
  Reject<InvalidDataException>(()=>Portable.Build(new Layout(15,3),1,false));
  var privateData=local.Copy();
  privateData.Map[0,2]=Binding.Local(105,new PcAction{Kind="app",Title="Test",Target=@"C:\Test.exe",Args="secret"});
  privateData.Map[0,3]=Binding.Local(106,new PcAction{Kind="api",Title="Test",Target="https://test.invalid",Headers="Authorization: secret"});
  privateData.Map[0,4]=Binding.Local(107,new PcAction{Kind="flow",Title="Test",Body="SHOW secret"});
  privateData.Map[0,5]=Binding.Local(108,new PcAction{Kind="happ",Title="Other",Target="connect"});
  privateData.Map[0,1]=Binding.Local(104,new PcAction{Kind="happ",Title="Private title",Target="toggle",Body="secret"});
  Assert(Portable.Build(privateData,5,true).SequenceEqual(target));
  foreach(var operation in new[]{"toggle","connect","disconnect"})foreach(var button in new[]{"left","right","middle"}){
   var other=local.Copy();
   other.Map[0,1]=Binding.Local(105,new PcAction{Kind="happ",Title="VPN",Target=operation});
   other.Map[2,21]=Binding.Local(106,new PcAction{Kind="click",Title="Click",Target=button,Args="20"});
   var decoded=Portable.Decode(Portable.Build(other,1,false));
   Assert(!decoded.English&&decoded.Volume==1&&decoded.Approved(other));
   foreach(string bad in new[]{"19","60001"}){
    other.At(221).Pc.Args=bad;
    Reject<FormatException>(()=>Portable.Build(other,1,false));
   }
  }
  // Reject every single-bit change, including non-payload bytes and HID modifiers.
  for(int bit=0;bit<target.Length*8;bit++){
   var damaged=(byte[])target.Clone();damaged[bit/8]^=(byte)(1<<(bit%8));
   Assert(Portable.Decode(damaged)==null);
  }
  // Valid checksums with invalid volume, position, trigger, interval, duplicate trigger or duplicate slot.
  foreach(var codes in new[]{
   new[]{15,30,24,4,5,4,4,4,4,4,4,4,4,4,12,19,27,7},
   new[]{15,30,24,6,5,31,5,4,4,4,4,4,4,4,28,16,11,4},
   new[]{15,30,24,6,5,4,5,16,4,4,4,4,4,4,32,30,32,9},
   new[]{15,30,24,6,5,4,4,4,4,6,4,10,5,4,32,24,27,11},
   new[]{15,30,24,6,5,4,5,4,5,6,4,12,5,4,20,22,22,7},
   new[]{15,30,24,6,5,4,5,4,4,14,4,12,5,4,4,6,23,5}}){
   Assert(Portable.Decode(Binding.Keys(codes).Encode(1,13))==null);
  }
  Console.WriteLine("Passed portable format, privacy, trigger conflicts and malformed records");

  Reject<InvalidDataException>(()=>Device.SavePortable("",original,target));
  // Editing Map in memory does not change the actual hardware triggers.
  Reject<ChangedPad>(()=>Device.SavePortable("",local,target));
  Hid.saved[101]=AsReply(local.At(1).Wire().Encode(1,1));
  Hid.saved[321]=AsReply(local.At(221).Wire().Encode(3,21));
  Hid.saved[324]=(byte[])original.Raw[224].Clone();
  var before=Device.Load("");
  Assert(settings.Matches(before));
  foreach(var bad in new[]{new byte[1],new byte[65],Hid.Packet(253,254,255),Binding.Keys(new[]{5}).Encode(1,13),Binding.Keys(new[]{16}).Encode(2,13)})
   Reject<InvalidDataException>(()=>Device.SavePortable("",before,bad));
  Hid.saved[324][64]^=1;
  Reject<ChangedPad>(()=>Device.SavePortable("",before,target));
  Hid.saved[324][64]^=1;
  Hid.firmware=1;Assert(!Portable.Available(Device.Load("")));
  Reject<ChangedPad>(()=>Device.SavePortable("",before,target));
  Hid.firmware=10;
  Reject<WrongPad>(()=>Device.SavePortable("",before,target));
  Hid.firmware=0;Hid.buttons=13;
  Reject<ChangedPad>(()=>Device.SavePortable("",before,target));
  Hid.buttons=12;
  var damagedRecord=AsReply(target);damagedRecord[24]^=1;
  foreach(var bad in new[]{AsReply(Binding.Keys(new[]{5}).Encode(1,13)),damagedRecord}){
   Hid.saved[113]=bad;
   var unknown=Device.Load("");Assert(!Portable.Available(unknown));
   Reject<ChangedPad>(()=>Device.SavePortable("",unknown,factory));
   Reject<ChangedPad>(()=>Device.SavePortable("",before,target));
  }
  Hid.saved.Remove(113);
  var after=Device.SavePortable("",before,target);
  Assert(Hid.sent.Count==2&&Hid.sent[0].SequenceEqual(target));Compare(1,"03-FD-FE-FF");
  Assert(after.Diff(before)==0&&after.Raw.Count==72&&Portable.Packet(after).SequenceEqual(target));
  Assert(before.Raw.Count(x=>x.Value.SequenceEqual(after.Raw[x.Key]))==71);
  Device.SavePortable("",after,target);Assert(Hid.sent.Count==2);
  var restored=Device.SavePortable("",after,factory);
  Assert(Hid.sent.Count==4&&before.Raw.All(x=>x.Value.SequenceEqual(restored.Raw[x.Key])));
  Hid.ignore=true;Reject<Unverified>(()=>Device.SavePortable("",restored,target),2);Hid.ignore=false;
  Hid.disturbNeighbor=true;Reject<Unverified>(()=>Device.SavePortable("",restored,target),2);Hid.disturbNeighbor=false;
  Console.WriteLine("Passed portable readback, 71 unchanged records, factory restore and refusal paths");
 }
 static void Main(){
  var release=new Updater.Release{tag_name="v2.10.0",assets=new[]{new Updater.Asset{
   name="KnobStudio.exe",size=3,digest="sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"}}};
  var asset=Updater.Select(release,new Version("2.9.9.0"));Assert(asset!=null);
  Assert(Updater.Select(release,new Version("2.10.0.0"))==null);
  release.prerelease=true;Assert(Updater.Select(release,new Version("2.9.9.0"))==null);
  string sample=Path.GetTempFileName();
  try{
   File.WriteAllText(sample,"abc");Assert(Updater.Matches(sample,asset));
   File.WriteAllText(sample,"xbc");Assert(!Updater.Matches(sample,asset));
  }finally{File.Delete(sample);}
  Console.WriteLine("Passed update selection and integrity checks");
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
  foreach(byte n in new byte[]{1,3,6,9,12,15})foreach(byte d in new byte[]{0,1,2,3}){
   Hid.buttons=n;Hid.dials=d;
   var pad=Device.Load("");Assert(pad.Positions().Count()==3*(n+3*d));
   var test=pad.Copy();int key=d==0?n:15+3*d;
   test.Map[1,key]=new Binding(2,0xe9);
   var imported=Layout.Import(test.Export());Assert(imported.Model==test.Model);
   Assert(Device.Write("",pad,imported).Diff(test)==0);
  }
  int writes=Hid.sent.Count;
  caught=false;try{Device.Write("",original,p);}catch(ChangedPad){caught=true;}Assert(caught&&Hid.sent.Count==writes);
  Hid.buttons=16;caught=false;try{Device.Load("");}catch(WrongPad){caught=true;}Assert(caught);
  Console.WriteLine("Passed 24 layouts, model change and invalid model");
  PortableTests();
 }
}
