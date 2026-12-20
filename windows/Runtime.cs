using System;
using System.IO;
using System.ComponentModel;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Interop;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Forms=System.Windows.Forms;
using Microsoft.Win32;

class LocalStore {
 const string key=@"HKEY_CURRENT_USER\Software\KnobStudio";
 public static byte[] Encode(Layout all){
  var data=all.LocalKeys().Select(p=>new Entry{Key=p,Code=all.At(p).Codes[0],Action=all.At(p).Pc}).ToArray();
  var bytes=Encoding.UTF8.GetBytes(new JavaScriptSerializer{MaxJsonLength=4000000}.Serialize(data));
  return ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);
 }
 public class Entry{public int Key,Code;public PcAction Action;}
 public static Layout Decode(byte[] protectedData,Layout model){
  var result=model.Empty();if(protectedData==null)return result;
  string json=Encoding.UTF8.GetString(ProtectedData.Unprotect(protectedData,null,DataProtectionScope.CurrentUser));
  var list=new JavaScriptSerializer{MaxJsonLength=4000000,RecursionLimit=10}.Deserialize<Entry[]>(json);
  if(list.Length>72)throw new InvalidDataException();
  foreach(var item in list){
   if(!result.Positions().Contains(item.Key)||!Layout.Triggers().Contains(item.Code))throw new InvalidDataException();
   item.Action.Validate();result.Map[item.Key/100,item.Key%100]=Binding.Local(item.Code,item.Action);
  }
  return result;
 }
 static string Name(Layout model){return model.Model=="12+2"?"Commands":"Commands-"+model.Model;}
 public static Layout Load(Layout model){return Decode(Registry.GetValue(key,Name(model),null) as byte[],model);}
 public static void Save(Layout model,byte[] data){Registry.SetValue(key,Name(model),data,RegistryValueKind.Binary);}
}
partial class Studio {
 [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 IntPtr win;
 Dictionary<int,PcAction> listening=new Dictionary<int,PcAction>();
 Dictionary<int,DateTime> last=new Dictionary<int,DateTime>();
 HashSet<int> running=new HashSet<int>();
 Forms.NotifyIcon tray;
 bool paused,editing;
 DateTime lastVpn;
 void SetupBackground(){
   messages=new MessageWindow(this);
   win=messages.Handle;
   StartVolume();
   tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location),Text="Knob Studio",Visible=true};
   tray.DoubleClick+=delegate{Restore();};
   Dispatcher.BeginInvoke(new Action(CheckUpdates));
   TrayMenu();
   WatchUsb();
   Dispatcher.BeginInvoke(new Action(Scan));
 }
 Updater.Package update;
 bool installing;
 string UpdateTitle(){
  return installing?T("Установка…","Installing…"):T("Обновить до ","Update to ")+update.VersionText;
 }
 async void InstallUpdate(){
  if(update==null||installing||busy||editing||!IsEnabled||closed)return;
  if(Changes()!=0||record){
   Tell(T("Сначала завершите запись сочетания и примените или отмените правки на контроллере. Затем нажмите «Обновить» ещё раз.","Finish recording and apply or discard your pending edits before updating."));
   return;
  }
  StopClicker();
  installing=busy=writing=true;
  Draw();TrayMenu();
  try{
   await Task.Run(()=>update.Install());
   ExitStudio();
  }catch{
   installing=busy=writing=false;
   Draw();TrayMenu();
   Tell(T("Не удалось установить обновление. Проверьте доступ на запись в папку EXE. Проверенная копия при скачивании сохранена здесь: ","Update failed. Check write access to the EXE folder. Download location: ")+update.FilePath,true);
  }
 }
 bool checking;
 async void CheckUpdates(){
  if(checking||installing||closed)return;
  checking=true;
  try{
   var version=typeof(Studio).Assembly.GetName().Version;
   string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
   update=await Task.Run(()=>Updater.Download(version,root));
   if(closed)return;
   if(update!=null){
    Draw();
    if(inTray)Notify("Knob Studio",UpdateTitle(),false);
   }
   else if(manualUpdate)Notify("Knob Studio",T("Установлена последняя версия","Already up to date"),false);
  }catch{if(manualUpdate)Notify("Knob Studio",T("Не удалось проверить или скачать обновление","Update check or download failed"),true);}
  finally{checking=false;manualUpdate=false;TrayMenu();}
 }
 bool manualUpdate;
 void TrayMenu(){
  if(tray==null)return;
  var menu=new Forms.ContextMenuStrip();
  menu.Items.Add(T("Открыть Knob Studio","Open Knob Studio"),null,delegate{Restore();});
  menu.Items.Add(T("Настройки запуска","Startup settings"),null,delegate{Restore();StartupSettings();});
  menu.Items.Add(paused?T("Включить команды ПК","Resume PC actions"):T("Приостановить команды ПК","Pause PC actions"),null,delegate{PauseCommands();});
  if(update!=null)menu.Items.Add(UpdateTitle(),null,delegate{Restore();InstallUpdate();});
  else menu.Items.Add(T("Проверить обновления","Check for updates"),null,delegate{manualUpdate=true;CheckUpdates();});
  menu.Items.Add(T("Выход","Exit"),null,delegate{if(window==null)ExitStudio();else window.Close();});
  menu.Enabled=!installing;
  var old=tray.ContextMenuStrip;tray.ContextMenuStrip=menu;if(old!=null)old.Dispose();
 }
 void PauseCommands(){paused=!paused;RefreshKeys();TrayMenu();Draw();}
 void Restore(){
  StopClicker();
  if(closed)return;
  CreateEditor();
  inTray=false;Draw();
  window.Show();window.WindowState=WindowState.Normal;window.Activate();
 }
 void ToTray(){
  if(tray==null)return;
  record=false;inTray=true;window.Hide();Draw();
  tray.ShowBalloonTip(2200,"Knob Studio",T("Дважды нажмите значок в трее, чтобы открыть окно.","Double-click the tray icon to reopen."),Forms.ToolTipIcon.Info);
 }
 static uint OsMods(int code){
  int m=code>>8;return (uint)(0x4000|((m&1)<<1)|((m&2)<<1)|((m&4)>>2));
 }
 bool Register(int code){return RegisterHotKey(win,code,OsMods(code),(uint)(124+(code&255)-104));}
 void StopListening(){StopTools();StopClicker();foreach(int code in listening.Keys)UnregisterHotKey(win,code);listening.Clear();}
 bool CanUse(int code){
  if(listening.ContainsKey(code)||win==IntPtr.Zero)return true;
  if(!Register(code))return false;
  UnregisterHotKey(win,code);return true;
 }
 void RefreshKeys(){
  StopListening();
  if(!connected||paused||invalidated||closed||win==IntPtr.Zero)return;
  var failed=new List<string>();
  foreach(int pos in baseMap.LocalKeys()){
   var a=baseMap.At(pos);int code=a.Codes[0];
   if(!baseMap.Used(code,pos)&&Register(code))listening.Add(code,a.Pc);
   else failed.Add(Chord(code));
  }
  if(failed.Count>0)Notify(T("Сочетание занято","Shortcut busy"),string.Join(", ",failed.ToArray()),true);
 }
 IntPtr Hotkey(IntPtr h,int message,IntPtr wp,IntPtr lp,ref bool handled){
  if(watcher!=null)watcher.OnMessage(message,wp,lp);
  if(message!=0x312)return IntPtr.Zero;
  if(wp.ToInt32()==EscapeClicker){StopClicker();handled=true;return IntPtr.Zero;}
  int code=wp.ToInt32();PcAction action;
  if(!listening.TryGetValue(code,out action))return IntPtr.Zero;
  handled=true;
  if(!closed&&!busy&&!record&&!paused&&connected&&!editing&&IsEnabled){
   Dispatcher.BeginInvoke(new Action(delegate{
    PcAction active;
    if(!closed&&!busy&&!record&&!paused&&connected&&!editing&&IsEnabled&&listening.TryGetValue(code,out active)&&active==action)
     DispatchAction(code,action);
   }));
  }
  return IntPtr.Zero;
 }
 void Notify(string title,string text,bool error){
  if(tray==null)return;
  if(string.IsNullOrWhiteSpace(text))text=T("Выполнено","Done");
  tray.ShowBalloonTip(3500,title,text.Length>220?text.Substring(0,220)+"…":text,error?Forms.ToolTipIcon.Warning:Forms.ToolTipIcon.Info);
 }
 string Failure(Exception e){
  if(e is FileNotFoundException)return T("Приложение или файл не найден. Проверьте путь и установку.","Application or file missing. Check the path and installation.");
  if(e is WebException)return T("Не удалось получить ответ API. Проверьте адрес и соединение.","No API response. Check the URL and connection.")+"  "+((WebException)e).Status;
  if(e is InvalidDataException||e is InvalidOperationException)return T("Проверьте JSON, размер ответа и путь к полю.","Check JSON, response size and field path.");
  if(e is FormatException)return T("Проверьте параметры команды. ","Check action parameters. ")+e.Message;
  if(e is ApplicationException)return e.Message;
  if(e is Win32Exception)return T("Ошибка запуска Windows. Код ","Windows launch error ")+((Win32Exception)e).NativeErrorCode;
  return T("Проверьте параметры, права доступа и формат ответа.","Check settings, permissions and response format.");
 }
 async void DispatchAction(int code,PcAction a){
  if(Tools.Custom(a.Kind)){DispatchTool(code,a);return;}
  if(a.Kind=="click"){ToggleClicker(code,a);return;}
  DateTime now=DateTime.UtcNow;
  bool vpn=a.Kind=="happ"||a.Kind=="flow"&&a.Body.ToUpperInvariant().Contains("HAPP ");
  if(running.Contains(code)||running.Count>=5||last.ContainsKey(code)&&(now-last[code]).TotalMilliseconds<450||vpn&&(now-lastVpn).TotalSeconds<3)return;
  if(vpn)lastVpn=now;
  running.Add(code);last[code]=now;
  try{
   string result=await Task.Run(()=>a.Run(eng));
   if(a.Kind=="api"&&string.IsNullOrEmpty(a.Field))result=result.Split(' ')[0]+" "+result.Split(' ')[1];
   if(a.Kind!="app")Notify(a.Title,result,false);
  }catch(Exception e){Notify(a.Title,Failure(e),true);}
  finally{running.Remove(code);}
 }
 void Assign(PcAction a){
  try{a.Validate();}catch(Exception e){Tell(Failure(e),true);return;}
  int pos=layer*100+id;
  int code=Current!=null&&Current.Pc!=null?Current.Codes[0]:0;
  if(code==0||map.Used(code,pos)||!CanUse(code))
   code=Layout.Triggers().FirstOrDefault(n=>!map.Used(n,pos)&&!baseMap.Used(n,pos)&&CanUse(n));
  if(code==0){Tell(T("Нет свободных сочетаний F13–F24.","No available F13–F24 shortcuts."),true);return;}
  toolGroup=Tools.Group(a.Kind);tab=4;Set(Binding.Local(code,a));
 }
 bool CheckAssigned(){
  foreach(int pos in map.LocalKeys()){
   var a=map.At(pos);int code=a.Codes[0];
   if(map.Used(code,pos)||!CanUse(code)){
    Tell(T("Сочетание уже занято. Откройте команду и назначьте её повторно. ","Shortcut already in use. Open and reassign the action. ")+a.Pc.Title+"   ·   "+Chord(code),true);return false;
   }
  }
  return true;
 }
}
