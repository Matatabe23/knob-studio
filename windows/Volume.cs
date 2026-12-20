using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Win32;

partial class Studio {
 const string VolumeSettings=@"HKEY_CURRENT_USER\Software\KnobStudio";
 int volumeFactor=1;
 bool volumeReady,allMedia;
 TextBlock volumeFeedback;
 DispatcherTimer feedbackTimer;
 [StructLayout(LayoutKind.Sequential)] struct RawUsage {
  public ushort page,usage;
  public uint flags;
  public IntPtr target;
 }
 [DllImport("user32.dll",SetLastError=true)]
 static extern bool RegisterRawInputDevices(RawUsage[] usages,uint count,int size);
 [DllImport("user32.dll",SetLastError=true)]
 static extern uint GetRawInputData(IntPtr raw,uint command,[Out] byte[] bytes,ref uint size,uint header);
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
 static extern uint GetRawInputDeviceInfo(IntPtr device,uint command,StringBuilder name,ref uint length);
 [StructLayout(LayoutKind.Sequential)] struct KeyboardStroke {
  public ushort vk,scan;
  public uint flags,time;
  public IntPtr extra;
 }
 [StructLayout(LayoutKind.Sequential)] struct MouseStroke {
  public int dx,dy;
  public uint data,flags,time;
  public IntPtr extra;
 }
 [StructLayout(LayoutKind.Explicit)] struct InputUnion {
  [FieldOffset(0)]public KeyboardStroke keyboard;
  [FieldOffset(0)]public MouseStroke mouse;
 }
 [StructLayout(LayoutKind.Sequential)] struct InputEvent {
  public uint type;
  public InputUnion data;
 }
 [DllImport("user32.dll",SetLastError=true)]
 static extern uint SendInput(uint count,InputEvent[] data,int size);
 void StartVolume(){
  try{
   object saved=Registry.GetValue(VolumeSettings,"VolumeFactor",1);
   if(saved is int&&(int)saved>=1&&(int)saved<=5)volumeFactor=(int)saved;
  }catch{}
  volumeReady=RegisterRawInputDevices(new[]{new RawUsage{page=12,usage=1,flags=0x100,target=win}},1,Marshal.SizeOf(typeof(RawUsage)));
  if(volumeReady)HwndSource.FromHwnd(win).AddHook(OnVolumeInput);
  feedbackTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(850)};
  feedbackTimer.Tick+=delegate{feedbackTimer.Stop();if(volumeFeedback!=null)volumeFeedback.Text="";};
 }
 static bool PadAudio(string name){
  return name!=null&&name.IndexOf("#vid_1189&pid_8840&mi_01&col04#",StringComparison.OrdinalIgnoreCase)>=0;
 }
 static InputEvent[] ExtraVolume(int usage,int multiplier){
  if((usage!=0xe9&&usage!=0xea)||multiplier<2||multiplier>5)return new InputEvent[0];
  InputEvent[] events=new InputEvent[2*(multiplier-1)];
  for(int n=0;n<events.Length;n++){
   events[n].type=1;
   events[n].data.keyboard.vk=(ushort)(usage==0xe9?0xaf:0xae);
   events[n].data.keyboard.flags=(uint)(1+(n%2)*2);
  }
  return events;
 }
 static void ParseAudio(string source,byte[] buf,int offset,int size,int count,Action<int> callback){
  if(!PadAudio(source)||size!=3||offset<0||count<1||count>(buf.Length-offset)/3)return;
  for(int i=0;i<count;i++,offset+=3){
   if(buf[offset]!=5||buf[offset+2]!=0)continue;
   int usage=buf[offset+1];
   if(usage==0xe9||usage==0xea)callback(usage);
  }
 }
 IntPtr OnVolumeInput(IntPtr hwnd,int message,IntPtr wp,IntPtr lp,ref bool handled){
  if(message!=0xff||!connected||busy||paused||(volumeFactor==1&&volumeFeedback==null))return IntPtr.Zero;
  uint header=(uint)(8+2*IntPtr.Size),len=0;
  if(GetRawInputData(lp,0x10000003,null,ref len,header)!=0||len<header+11||len>8192)return IntPtr.Zero;
  var bytes=new byte[len];
  if(GetRawInputData(lp,0x10000003,bytes,ref len,header)!=bytes.Length||BitConverter.ToInt32(bytes,0)!=2)return IntPtr.Zero;
  var src=IntPtr.Size==8?new IntPtr(BitConverter.ToInt64(bytes,8)):new IntPtr(BitConverter.ToInt32(bytes,8));
  if(src==IntPtr.Zero)return IntPtr.Zero;
  var name=new StringBuilder(512);uint capacity=(uint)name.Capacity;
  if(GetRawInputDeviceInfo(src,0x20000007,name,ref capacity)==uint.MaxValue)return IntPtr.Zero;
  ParseAudio(name.ToString(),bytes,(int)header+8,BitConverter.ToInt32(bytes,(int)header),BitConverter.ToInt32(bytes,(int)header+4),AdjustVolume);
  return IntPtr.Zero;
 }
 void AdjustVolume(int usage){
  var events=ExtraVolume(usage,volumeFactor);
  bool ok=events.Length==0||SendInput((uint)events.Length,events,Marshal.SizeOf(typeof(InputEvent)))==events.Length;
  if(volumeFeedback!=null&&IsVisible){
   volumeFeedback.Text=ok?(usage==0xe9?T("Громче","Louder"):T("Тише","Quieter"))+"  ×"+volumeFactor:T("Шаг заблокирован","Step blocked");
   feedbackTimer.Stop();feedbackTimer.Start();
  }
 }
 void SetVolumeFactor(int factor){
  if(factor<1||factor>5)return;
  volumeFactor=factor;Draw();
  try{Registry.SetValue(VolumeSettings,"VolumeFactor",factor,RegistryValueKind.DWord);}
  catch{Tell(T("Шаг изменён до закрытия приложения. Windows не сохранила настройку.","The step changed for this session. Windows could not save it."),true);}
 }
 bool Turning(){return id==16||id==18||id==19||id==21||id==22||id==24;}
 void VolumePanel(){
  var c=editor;var a=Current;
  for(int i=0;i<2;i++){
   int code=i==0?0xe9:0xea;
   bool on=a!=null&&a.Type==2&&a.Codes[0]==code;
   Btn(c,MediaNames[i],23+i*201,224,193,40,()=>Set(new Binding(2,code)),on?Tint:ButtonBg,on?Mint:Light,i==0?"\uE995":"\uE993",14,on?"#397361":Line);
  }
  Box(c,23,279,394,189,12,Bg,Line);
  Txt(c,T("Шаг громкости","Volume step"),39,292,231,17,Light,true);
  volumeFeedback=Txt(c,"",258,296,151,13,Mint,true,true);
  for(int i=1;i<=5;i++){
   int value=i;bool chosen=i==volumeFactor;
   var b=Btn(c,"×"+i,39+(i-1)*74,330,66,42,()=>SetVolumeFactor(value),chosen?Mint:ButtonBg,chosen?Ink:Light,null,16);
   b.IsEnabled=volumeReady||i==1;
  }
  string text=T("Для всех ручек и всех слоёв. Действует сразу, пока Knob Studio открыта или в трее.","All knobs, all layers. Takes effect immediately while Knob Studio is open or in the tray.");
  if(!volumeReady)text=T("Не удалось подключить управление звуком. Перезапустите Knob Studio.","Volume control unavailable. Restart Knob Studio.");
  else if(paused)text=T("Команды ПК на паузе. Возобновите их в трее, чтобы включить ускорение.","PC actions paused. Resume them from the tray to enable the multiplier.");
  Txt(c,text,39,387,361,14,!volumeReady||paused?Gold:Soft,false,false,74);
  Btn(c,T("Другие команды медиа","Other media actions"),23,485,394,45,()=>{allMedia=true;Draw();},ButtonBg,Light,"\uE8FD",14,Line);
 }
}
