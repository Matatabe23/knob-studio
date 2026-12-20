using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.IO;
using Microsoft.Win32.SafeHandles;
class Hid:IDisposable {
 [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid guid,string en,IntPtr parent,int flags);
 [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr list,IntPtr d,ref Guid guid,int i,ref Info data);
 [DllImport("setupapi.dll",CharSet=CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr list,ref Info data,IntPtr detail,int n,out int len,IntPtr d);
 [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr list);
 [StructLayout(LayoutKind.Sequential)] struct Info { public int size; public Guid guid;public int flags;public IntPtr p; }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern SafeFileHandle CreateFile(string path,uint access,int share,IntPtr attrs,int open,int flags,IntPtr template);
 [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle h,out IntPtr d);
 [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr d);
 [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr p,[Out] ushort[] caps);
 [DllImport("hid.dll")] static extern bool HidD_FlushQueue(SafeFileHandle h);
 [DllImport("hid.dll")] static extern bool HidD_SetNumInputBuffers(SafeFileHandle h,int n);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool WriteFile(SafeFileHandle h,IntPtr buf,int size,out int n,ref NativeOverlapped o);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool ReadFile(SafeFileHandle h,IntPtr buf,int size,out int n,ref NativeOverlapped o);
 [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetOverlappedResult(SafeFileHandle h,ref NativeOverlapped o,out int n,bool wait);
 [DllImport("kernel32.dll")] static extern bool CancelIo(SafeFileHandle h);
 public static List<string> Find(){
  var paths=new List<string>(); Guid g; HidD_GetHidGuid(out g);
  var list=SetupDiGetClassDevs(ref g,null,IntPtr.Zero,18);
  if(list==new IntPtr(-1))throw new IOException();
  IntPtr p=Marshal.AllocHGlobal(4096);
  try{
   var data=new Info(); data.size=Marshal.SizeOf(data);
   for(int i=0;SetupDiEnumDeviceInterfaces(list,IntPtr.Zero,ref g,i,ref data);i++){
    Marshal.WriteInt32(p,IntPtr.Size==8?8:6);int len;
    if(!SetupDiGetDeviceInterfaceDetail(list,ref data,p,4096,out len,IntPtr.Zero))continue;
    var path=Marshal.PtrToStringUni(IntPtr.Add(p,4));
    if(!path.ToLowerInvariant().Contains("vid_1189&pid_8840&mi_0"))continue;
    using(var f=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)){
     IntPtr d;if(f.IsInvalid||!HidD_GetPreparsedData(f,out d))continue;
     try{var c=new ushort[64]; if(HidP_GetCaps(d,c)>0 && c[1]>=0xff00 && c[2]==65 && c[3]==65)paths.Add(path);}
     finally{HidD_FreePreparsedData(d);}
    }
   }
  }finally{Marshal.FreeHGlobal(p);SetupDiDestroyDeviceInfoList(list);}
  return paths;
 }
 SafeFileHandle handle;
 public Hid(string path){
  handle=CreateFile(path,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
  if(handle.IsInvalid)throw new Win32Exception();
  HidD_SetNumInputBuffers(handle,128);HidD_FlushQueue(handle);
 }
 public void Dispose(){handle.Dispose();}
 void Transfer(byte[] buf,bool write,int wait){
  using(var ev=new ManualResetEvent(false)){
   NativeOverlapped ov=new NativeOverlapped();ov.EventHandle=ev.SafeWaitHandle.DangerousGetHandle();
   var ptr=GCHandle.Alloc(buf,GCHandleType.Pinned);
   try{
    int n;var b=ptr.AddrOfPinnedObject();
    bool ok=write?WriteFile(handle,b,65,out n,ref ov):ReadFile(handle,b,65,out n,ref ov);
    if(!ok){
     if(Marshal.GetLastWin32Error()!=997)throw new Win32Exception();
     if(!ev.WaitOne(wait)){CancelIo(handle);GetOverlappedResult(handle,ref ov,out n,true);throw new TimeoutException();}
     if(!GetOverlappedResult(handle,ref ov,out n,true))throw new Win32Exception();
    }
    if(n!=65||buf[0]!=3)throw new InvalidDataException();
   }finally{ptr.Free();}
  }
 }
 public void Send(byte[] packet){if(packet.Length!=65||packet[0]!=3)throw new InvalidDataException();Transfer(packet,true,1200);}
 public byte[] Read(){var b=new byte[65];Transfer(b,false,500);return b;}
 public static byte[] Packet(params byte[] data){byte[] b=new byte[65];b[0]=3;data.CopyTo(b,1);return b;}
 public byte[] Version(){Send(Packet(251,251,251));return Read();}
 public List<byte[]> Fetch(bool modern,int layer){
  Send(Packet(250,(byte)(modern?25:15),(byte)(modern?0:3),(byte)layer));
  var list=new List<byte[]>();for(int i=0;i<(modern?25:24);i++)list.Add(Read());return list;
 }
}
