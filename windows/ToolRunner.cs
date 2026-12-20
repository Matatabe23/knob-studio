using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;

partial class Studio {
 readonly Dictionary<int,Timer> reminders=new Dictionary<int,Timer>();
 readonly Dictionary<int,Stopwatch> watches=new Dictionary<int,Stopwatch>();
 readonly Dictionary<string,int> counts=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
 readonly SemaphoreSlim audioQueue=new SemaphoreSlim(1,1);
 int audioPending,toolEpoch;
 void StopTools(){
  toolEpoch++;
  foreach(var timer in reminders.Values)timer.Dispose();
  reminders.Clear();watches.Clear();
 }
 void Reminder(int code,PcAction a){
  Timer timer;
  if(reminders.TryGetValue(code,out timer)){
   timer.Dispose();reminders.Remove(code);Notify(a.Title,T("Таймер отменён","Timer cancelled"),false);return;
  }
  int seconds=int.Parse(a.Args);timer=null;
  timer=new Timer(delegate{
   if(Dispatcher.HasShutdownStarted)return;
   Dispatcher.BeginInvoke(new Action(delegate{
    Timer active;
    if(!reminders.TryGetValue(code,out active)||timer!=active)return;
    reminders.Remove(code);timer.Dispose();
    Notify(a.Title,T("Время вышло","Time is up"),false);
    System.Media.SystemSounds.Asterisk.Play();
   }));
  },null,seconds*1000,Timeout.Infinite);
  reminders.Add(code,timer);
  Notify(a.Title,T("Запущен на ","Started for ")+TimeSpan.FromSeconds(seconds).ToString(),false);
 }
 void Watch(int code,PcAction a){
  Stopwatch clock;
  if(watches.TryGetValue(code,out clock)){
   clock.Stop();watches.Remove(code);
   Notify(a.Title,clock.Elapsed.ToString(@"hh\:mm\:ss\.ff"),false);
  }else{
   watches.Add(code,Stopwatch.StartNew());
   Notify(a.Title,T("Секундомер запущен","Stopwatch started"),false);
  }
 }
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr hwnd,int index);
 [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr hwnd);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr hwnd,int command);
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 [StructLayout(LayoutKind.Sequential)]struct NativeRect{public int left,top,right,bottom;}
 static Drawing.Rectangle WindowRect(IntPtr handle){
  NativeRect rect;
  if(handle==IntPtr.Zero||!GetWindowRect(handle,out rect))throw new InvalidOperationException();
  return Drawing.Rectangle.FromLTRB(rect.left,rect.top,rect.right,rect.bottom);
 }
 static Drawing.Rectangle Placement(string op,Drawing.Rectangle area,Drawing.Rectangle current){
  if(op=="left"||op=="right"){
   int half=area.Width/2;
   return new Drawing.Rectangle(area.Left+(op=="left"?0:half),area.Top,op=="left"?half:area.Width-half,area.Height);
  }
  int w=Math.Min(current.Width,area.Width),h=Math.Min(current.Height,area.Height);
  return new Drawing.Rectangle(area.Left+(area.Width-w)/2,area.Top+(area.Height-h)/2,w,h);
 }
 string WindowAction(string op,IntPtr hwnd){
  if(hwnd==IntPtr.Zero||hwnd==win||window!=null&&new System.Windows.Interop.WindowInteropHelper(window).Handle==hwnd)
   throw new ApplicationException(T("Выберите другое окно","Select another window"));
  bool ok;
  if(op=="pin"){
   bool was=(GetWindowLong(hwnd,-20)&8)!=0;
   ok=SetWindowPos(hwnd,new IntPtr(was?-2:-1),0,0,0,0,19);
   if(ok)return was?T("Закрепление снято","Unpinned"):T("Поверх остальных окон","Always on top");
  }else if(op=="minimize"||op=="maximize"){
   ok=ShowWindowAsync(hwnd,op=="minimize"?6:IsZoomed(hwnd)?9:3);
  }else{
   if(IsZoomed(hwnd))throw new ApplicationException(T("Сначала выйдите из полноэкранного режима","Restore the window first"));
   var screen=Forms.Screen.FromHandle(hwnd);
   if(op=="next"){
    var all=Forms.Screen.AllScreens.OrderBy(x=>x.Bounds.Left).ThenBy(x=>x.Bounds.Top).ToArray();
    if(all.Length<2)throw new ApplicationException(T("Второй экран не найден","No second display"));
    screen=all[(Array.FindIndex(all,x=>x.DeviceName==screen.DeviceName)+1)%all.Length];
   }
   var rect=Placement(op,screen.WorkingArea,WindowRect(hwnd));
   ok=SetWindowPos(hwnd,IntPtr.Zero,rect.Left,rect.Top,rect.Width,rect.Height,20);
  }
  if(!ok)throw new ApplicationException(T("Окно не поддерживает это действие","Window action unavailable"));
  return null;
 }
 static string Screenshot(PcAction a,IntPtr hwnd){
  var all=Forms.SystemInformation.VirtualScreen;
  var rect=a.Target=="active"?Drawing.Rectangle.Intersect(all,WindowRect(hwnd)):
   a.Target=="all"?all:Forms.Screen.FromHandle(hwnd).Bounds;
  if(rect.Width<=0||rect.Height<=0||(long)rect.Width*rect.Height>64000000)throw new IOException();
  string dir=a.Body==""?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"Knob Studio"):Tools.Folder(a.Body);
  Directory.CreateDirectory(dir);
  string file=Path.Combine(dir,"Knob-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".png");
  using(var image=new Drawing.Bitmap(rect.Width,rect.Height)){
   using(var g=Drawing.Graphics.FromImage(image))g.CopyFromScreen(rect.Location,Drawing.Point.Empty,rect.Size);
   using(var output=File.Open(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    image.Save(output,Drawing.Imaging.ImageFormat.Png);
  }
  return file;
 }
 static void OpenTarget(string value){
  using(var process=Process.Start(new ProcessStartInfo(value){UseShellExecute=true})){}
 }
 static void OpenTools(PcAction a){
  if(a.Kind=="settings"||a.Kind=="soundpanel"){OpenTarget("ms-settings:"+a.Target);return;}
  var items=a.Kind=="bundle"?Tools.Items(a.Body):new[]{a.Target};
  var targets=items.Select(s=>{
   if(s.StartsWith("http",StringComparison.OrdinalIgnoreCase))return Tools.Website(s);
   string folder=Tools.Folder(s);
   if(!Directory.Exists(folder))throw new DirectoryNotFoundException();
   return folder;
  }).ToArray();
  foreach(string target in targets)OpenTarget(target);
 }
 [StructLayout(LayoutKind.Sequential)]struct MemoryInfo{
  public uint length,load;
  public ulong total,available,page,freePage,virtualBytes,freeVirtual,extra;
 }
 [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref MemoryInfo info);
 string StatusText(string op){
  if(op=="time")return DateTime.Now.ToString("F");
  if(op=="battery"){
   var power=Forms.SystemInformation.PowerStatus;
   float n=power.BatteryLifePercent;
   return n<0||n>1||power.BatteryChargeStatus.HasFlag(Forms.BatteryChargeStatus.NoSystemBattery)?
    T("Батарея не обнаружена","Battery unavailable"):Math.Round(100*n)+"%  ·  "+(power.PowerLineStatus==Forms.PowerLineStatus.Online?T("От сети","Plugged in"):T("От батареи","On battery"));
  }
  double gb=1073741824d;
  if(op=="disk"){
   var disk=new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
   return disk.Name+"  "+T("Свободно ","Free ")+Math.Round(disk.AvailableFreeSpace/gb,1)+" / "+Math.Round(disk.TotalSize/gb,1)+" GB";
  }
  var memory=new MemoryInfo{length=(uint)Marshal.SizeOf(typeof(MemoryInfo))};
  if(!GlobalMemoryStatusEx(ref memory))throw new IOException();
  return T("Занято ","Used ")+memory.load+"%  ·  "+T("Свободно ","Free ")+Math.Round(memory.available/gb,1)+" GB";
 }
 async Task TypeText(IntPtr hwnd,string text,int epoch){
  if(text.Length>256||text.Any(char.IsControl))throw new FormatException("1 – 256");
  for(int n=0;n<40;n++){
   if(epoch!=toolEpoch||closed||busy||editing||paused||!connected||hwnd==IntPtr.Zero||GetForegroundWindow()!=hwnd)throw new ApplicationException(T("Ввод отменён","Typing cancelled"));
   if(new[]{16,17,18,91,92}.All(k=>GetAsyncKeyState(k)>=0)){
    var events=new InputEvent[2*text.Length];
    for(int i=0;i<events.Length;i++){
     events[i].type=1;events[i].data.keyboard.scan=text[i/2];events[i].data.keyboard.flags=i%2==0?4u:6u;
    }
    if(SendInput((uint)events.Length,events,Marshal.SizeOf(typeof(InputEvent)))!=events.Length)
     throw new ApplicationException(T("Windows заблокировала ввод","Input blocked by Windows"));
    return;
   }
   await Task.Delay(20);
  }
  throw new ApplicationException(T("Отпустите Ctrl, Shift, Alt и Win","Release Ctrl, Shift, Alt and Win"));
 }
 async Task RunTool(int code,PcAction a,IntPtr foreground,int pid){
  a.Validate();
  switch(a.Kind){
   case "timer":Reminder(code,a);return;
   case "watch":Watch(code,a);return;
   case "counter":
    int n;counts.TryGetValue(a.Title,out n);
    n=a.Target=="reset"?0:n+(a.Target=="plus"?1:a.Target=="minus"?-1:0);
    counts[a.Title]=n;Notify(a.Title,n.ToString(),false);return;
   case "status":Notify(a.Title,StatusText(a.Target),false);return;
   case "window":
    string result=WindowAction(a.Target,foreground);if(result!=null)Notify(a.Title,result,false);return;
   case "shot":
    string file=await Task.Run(()=>Screenshot(a,foreground));Notify(a.Title,file,false);return;
   case "text":
    string expanded=Tools.Expand(a.Body,DateTime.Now);
    if(a.Target=="type"){await TypeText(foreground,expanded,toolEpoch);return;}
    Clipboard.SetText(expanded);Notify(a.Title,T("Скопировано","Copied"),false);return;
   case "clipboard":
    string original=Clipboard.GetText();
    if(original.Length==0||original.Length>1000000)throw new ApplicationException(T("Буфер пуст или текст слишком большой","Clipboard empty or text too large"));
    string converted=Tools.Transform(original,a.Target);
    if(string.IsNullOrEmpty(converted))throw new ApplicationException(T("Пустой результат","Empty result"));
    Clipboard.SetText(converted);Notify(a.Title,T("Текст в буфере обновлён","Clipboard text updated"),false);return;
   case "site":case "folder":case "bundle":case "settings":case "soundpanel":
    await Task.Run(()=>OpenTools(a));return;
   default:throw new FormatException("Action");
  }
 }
 async void DispatchTool(int code,PcAction a){
  var hwnd=GetForegroundWindow();int pid;GetWindowThreadProcessId(hwnd,out pid);
  int epoch=toolEpoch;bool audio=Tools.Audio(a.Kind);
  bool step=audio&&(a.Target=="up"||a.Target=="down");
  bool rapid=step||a.Kind=="counter";
  var now=DateTime.UtcNow;
  if(!rapid&&last.ContainsKey(code)&&(now-last[code]).TotalMilliseconds<350)return;
  if(audio?audioPending>=24:running.Count>=5||running.Contains(code))return;
  last[code]=now;
  try{
   if(audio){
    audioPending++;
    await audioQueue.WaitAsync();
    try{
     if(epoch!=toolEpoch||!connected||paused||busy||closed||editing)return;
     var state=await Task.Run(()=>Audio.Execute(a,pid,eng));
     if(!step)Notify(a.Title,state,false);
     else if(tray!=null)tray.Text="Knob Studio  ·  "+a.Title+"  "+state;
    }finally{audioQueue.Release();}
   }else{
    running.Add(code);await RunTool(code,a,hwnd,pid);
   }
  }catch(Exception e){
   Notify(a.Title,e is ApplicationException?e.Message:T("Не удалось выполнить действие. Проверьте путь, параметры и права доступа.","Action failed. Check paths, options and permissions."),true);
  }finally{if(audio)audioPending--;else running.Remove(code);}
 }
}
