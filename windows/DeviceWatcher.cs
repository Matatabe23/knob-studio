using System;
using System.Runtime.InteropServices;

// Forward messages from a Unicode top-level window on its owning UI thread.
sealed class DeviceWatcher : IDisposable {
 const int WM_DEVICECHANGE=0x219, WM_POWERBROADCAST=0x218;
 const int DBT_DEVTYP_DEVICEINTERFACE=5, DBT_DEVNODES_CHANGED=7;
 const int DBT_DEVICEARRIVAL=0x8000, DBT_DEVICEREMOVECOMPLETE=0x8004;
 const int PBT_APMRESUMEAUTOMATIC=0x12, PBT_APMRESUMESUSPEND=7, PBT_APMRESUMECRITICAL=6;

 [StructLayout(LayoutKind.Sequential)]
 struct DeviceInterface {
  public int Size,Type,Reserved;
  public Guid ClassGuid;
  public ushort FirstChar;
 }
 static readonly int NameOffset=Marshal.OffsetOf(typeof(DeviceInterface),"FirstChar").ToInt32();
 [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
 [DllImport("user32.dll",ExactSpelling=true)]
 static extern IntPtr RegisterDeviceNotificationW(IntPtr hwnd,ref DeviceInterface filter,int flags);
 [DllImport("user32.dll")] static extern bool UnregisterDeviceNotification(IntPtr registration);

 readonly Action<bool> onChange;
 IntPtr registration;
 bool disposed;

 public DeviceWatcher(IntPtr hwnd,Action<bool> onChange){
  if(onChange==null)throw new ArgumentNullException("onChange");
  this.onChange=onChange;
  if(hwnd==IntPtr.Zero)return;
  var filter=new DeviceInterface{Size=Marshal.SizeOf(typeof(DeviceInterface)),Type=DBT_DEVTYP_DEVICEINTERFACE};
  HidD_GetHidGuid(out filter.ClassGuid);
  registration=RegisterDeviceNotificationW(hwnd,ref filter,0);
 }

 static bool Matches(IntPtr data){
  if(data==IntPtr.Zero)return false;
  int bytes=Marshal.ReadInt32(data);
  if(bytes<NameOffset+2||bytes>65536||Marshal.ReadInt32(data,4)!=DBT_DEVTYP_DEVICEINTERFACE)return false;
  // dbcc_name starts before the structure's final alignment padding.
  string name=Marshal.PtrToStringUni(IntPtr.Add(data,NameOffset),(bytes-NameOffset)/2);
  return name.IndexOf("VID_1189&PID_8840",StringComparison.OrdinalIgnoreCase)>=0;
 }

 public void OnMessage(int message,IntPtr wp,IntPtr lp){
  if(disposed)return;
  long kind=wp.ToInt64();
  if(message==WM_POWERBROADCAST){
   if(kind==PBT_APMRESUMEAUTOMATIC||kind==PBT_APMRESUMESUSPEND||kind==PBT_APMRESUMECRITICAL)onChange(true);
  }else if(message==WM_DEVICECHANGE){
   if(registration==IntPtr.Zero){
    // The fallback has no path or direction. Revalidate even if a path is reused.
    if(kind==DBT_DEVNODES_CHANGED)onChange(true);
   }else if((kind==DBT_DEVICEARRIVAL||kind==DBT_DEVICEREMOVECOMPLETE)&&Matches(lp)){
    onChange(kind==DBT_DEVICEREMOVECOMPLETE);
   }
  }
 }

 public void Dispose(){
  if(disposed)return;
  disposed=true;
  if(registration!=IntPtr.Zero)UnregisterDeviceNotification(registration);
  registration=IntPtr.Zero;
 }
}
