using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

// Core Audio, on demand on an MTA worker. Release each session on the same thread.
static class Audio {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Devices {
  void EnumAudioEndpoints();
  void GetDefaultAudioEndpoint(int flow,int role,out Device device);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Device {
  void Activate(ref Guid iid,int context,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object instance);
 }
 [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Endpoint {
  void RegisterControlChangeNotify();void UnregisterControlChangeNotify();void GetChannelCount();
  void SetMasterVolumeLevel();
  void SetMasterVolumeLevelScalar(float value,IntPtr context);
  void GetMasterVolumeLevel();
  void GetMasterVolumeLevelScalar(out float value);
  void SetChannelVolumeLevel();void SetChannelVolumeLevelScalar();
  void GetChannelVolumeLevel();void GetChannelVolumeLevelScalar();
  void SetMute(int mute,IntPtr context);
  void GetMute(out int mute);
 }
 [ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Manager {
  void GetAudioSessionControl();void GetSimpleAudioVolume();
  void GetSessionEnumerator(out Sessions list);
 }
 [ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Sessions {
  void GetCount(out int n);
  void GetSession(int index,[MarshalAs(UnmanagedType.IUnknown)]out object session);
 }
 [ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Control {
  void GetState(out int state);
  void GetDisplayName();void SetDisplayName();void GetIconPath();void SetIconPath();
  void GetGroupingParam();void SetGroupingParam();void RegisterAudioSessionNotification();void UnregisterAudioSessionNotification();
  void GetSessionIdentifier();void GetSessionInstanceIdentifier();
  void GetProcessId(out int pid);
 }
 [ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Simple {
  void SetMasterVolume(float level,IntPtr context);
  void GetMasterVolume(out float level);
  void SetMute(int mute,IntPtr context);
  void GetMute(out int mute);
 }
 static void Release(object obj){if(obj!=null)Marshal.ReleaseComObject(obj);}
 static bool SameProcess(int pid,int selected,string name){
  if(pid<=0)return false;
  if(name.Length==0)return pid==selected;
  try{using(var p=Process.GetProcessById(pid))return (p.ProcessName+".exe").Equals(name,StringComparison.OrdinalIgnoreCase);}
  catch{return false;}
 }
 static int Mute(int current,string op){return op=="mute"||op=="toggle"&&current==0?1:0;}
 static string State(int mute,bool en){return mute==1?(en?"Muted":"Звук выключен"):(en?"Unmuted":"Звук включён");}
 static string Level(float value){return Math.Round(value*100)+"%";}
 static string AdjustSessions(Manager manager,PcAction a,int foreground,bool en,bool readOnly){
  Sessions list=null;int count=0,matched=0,mute=-1;string result=null;
  try{
   manager.GetSessionEnumerator(out list);list.GetCount(out count);
   for(int i=0;i<count;i++){
    object session=null;
    try{
     list.GetSession(i,out session);var control=(Control)session;
     int pid,state;control.GetState(out state);if(state==2)continue;
     control.GetProcessId(out pid);if(!readOnly&&!SameProcess(pid,foreground,a.Body))continue;
     var audio=(Simple)session;
     if(Tools.Level(a.Target)){
      float old;audio.GetMasterVolume(out old);
      float value=Tools.Adjust(old,a.Target,int.Parse(a.Args));
      if(!readOnly)audio.SetMasterVolume(value,IntPtr.Zero);
      result=Level(value);
     }else{
      int current;audio.GetMute(out current);
      if(mute<0)mute=Mute(current,a.Target);
      if(!readOnly)audio.SetMute(mute,IntPtr.Zero);
      result=State(mute,en);
     }
     matched++;
    }catch(COMException){/* A session can disappear while enumerating. */}
    finally{Release(session);}
   }
  }finally{Release(list);}
  if(readOnly)return matched.ToString();
  if(matched==0)throw new ApplicationException(en?"No matching audio session on the default output. Play audio first.":"Нет звука программы на основном устройстве. Запустите воспроизведение.");
  return result;
 }
 public static string Execute(PcAction a,int foreground,bool en,bool readOnly=false){
  a.Validate();
  if(!Tools.Audio(a.Kind))throw new ArgumentException();
  Devices devices=null;Device device=null;object service=null;
  try{
   devices=(Devices)new Enumerator();
   devices.GetDefaultAudioEndpoint(a.Kind=="mic"||a.Kind=="gain"?1:0,1,out device);
   var iid=(a.Kind=="mix"?typeof(Manager):typeof(Endpoint)).GUID;
   device.Activate(ref iid,23,IntPtr.Zero,out service);
   if(a.Kind=="mix")return AdjustSessions((Manager)service,a,foreground,en,readOnly);
   var output=(Endpoint)service;
   if(Tools.Level(a.Target)){
    float value;output.GetMasterVolumeLevelScalar(out value);
    if(!readOnly)output.SetMasterVolumeLevelScalar(Tools.Adjust(value,a.Target,int.Parse(a.Args)),IntPtr.Zero);
    output.GetMasterVolumeLevelScalar(out value);return Level(value);
   }
   int muted;output.GetMute(out muted);
   if(!readOnly)output.SetMute(Mute(muted,a.Target),IntPtr.Zero);
   output.GetMute(out muted);return State(muted,en);
  }catch(COMException){throw new ApplicationException(en?"Audio device unavailable. Check Windows sound settings.":"Устройство звука недоступно. Проверьте параметры Windows.");}
  finally{Release(service);Release(device);Release(devices);}
 }
}
