using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Threading;
using Microsoft.Win32;

partial class Studio {
 const string RestoreName=@"Local\KnobStudio.MiniKeyboard.12x2.Show";
 const string OptionsKey=@"HKEY_CURRENT_USER\Software\KnobStudio";
 const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
 const string StartEntry="KnobStudio";
 static string LaunchCommand {
  get{return "\""+System.Reflection.Assembly.GetExecutingAssembly().Location+"\" --startup";}
 }
 static string CurrentEntry(){
  using(var key=Registry.CurrentUser.OpenSubKey(RunPath))
   return key==null?null:key.GetValue(StartEntry) as string;
 }
 static bool StartHidden(){
  return object.Equals(Registry.GetValue(OptionsKey,"StartInTray",0),1);
 }
 static void SaveStartup(bool automatic,bool hidden){
  string previous=CurrentEntry();
  if(automatic && LaunchCommand.Length>260)throw new System.IO.PathTooLongException();
  if(automatic && !String.Equals(previous,LaunchCommand,StringComparison.OrdinalIgnoreCase)){
   using(var key=Registry.CurrentUser.CreateSubKey(RunPath))
    key.SetValue(StartEntry,LaunchCommand,RegistryValueKind.String);
  }else if(!automatic && previous!=null){
   using(var key=Registry.CurrentUser.OpenSubKey(RunPath,true))
    if(key!=null)key.DeleteValue(StartEntry,false);
  }
  if(hidden!=StartHidden())Registry.SetValue(OptionsKey,"StartInTray",hidden?1:0,RegistryValueKind.DWord);
  if(StartHidden()!=hidden || !String.Equals(CurrentEntry(),automatic?LaunchCommand:null,StringComparison.OrdinalIgnoreCase))
   throw new InvalidOperationException();
 }
 static bool ShowRunningInstance(){
  try{using(var signal=EventWaitHandle.OpenExisting(RestoreName))return signal.Set();}
  catch{return false;}
 }
 // The tray uses a small message window. WPF controls are created only on demand.
 sealed class MessageWindow:System.Windows.Forms.NativeWindow {
  readonly Studio studio;
  public MessageWindow(Studio owner){
   studio=owner;
   CreateHandle(new System.Windows.Forms.CreateParams{Caption="Knob Studio USB"});
  }
  protected override void WndProc(ref System.Windows.Forms.Message m){
   bool handled=false;
   if(m.Msg==0xff)studio.OnVolumeInput(m.HWnd,m.Msg,m.WParam,m.LParam,ref handled);
   else if(m.Msg==0x312||m.Msg==0x219||m.Msg==0x218)studio.Hotkey(m.HWnd,m.Msg,m.WParam,m.LParam,ref handled);
   if(!handled)base.WndProc(ref m);
  }
 }
 MessageWindow messages;
 void ExitStudio(){
  if(closed)return;
  closed=true;
  Dispatcher.BeginInvokeShutdown(System.Windows.Threading.DispatcherPriority.Normal);
 }
 void RunStudio(){
  using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,RestoreName)){
   var watch=ThreadPool.RegisterWaitForSingleObject(signal,(state,timedOut)=>{
    if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(Restore));
   },null,Timeout.Infinite,false);
   try{
    SetupBackground();
    if(!inTray)Restore();
    System.Windows.Threading.Dispatcher.Run();
   }finally{
    closed=true;watch.Unregister(null);
    if(usbTimer!=null)usbTimer.Stop();
    if(watcher!=null)watcher.Dispose();
    StopListening();
    if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}
    if(messages!=null)messages.DestroyHandle();
   }
  }
 }
 void StartupSettings(){
  if(editing||!IsEnabled)return;
  StopClicker();record=false;editing=true;
  try{
   var dialog=new Window{Owner=window,WindowStartupLocation=WindowStartupLocation.CenterOwner,
    Title=T("Настройки запуска","Startup settings"),Background=C(PanelBg),ResizeMode=ResizeMode.NoResize,
    Width=Math.Min(604,SystemParameters.WorkArea.Width),Height=Math.Min(432,SystemParameters.WorkArea.Height)};
   dialog.Content=new Viewbox{Child=StartupPanel(dialog,CurrentEntry(),StartHidden())};
   dialog.ShowDialog();
  }catch{Tell(T("Не удалось прочитать параметры запуска Windows.","Could not read Windows startup settings."),true);}
  finally{editing=false;Draw();}
 }
 Canvas StartupPanel(Window d,string entry,bool hidden){
  var c=new Canvas{Width=584,Height=390,Background=C(PanelBg)};
  var toggles=new[]{!String.IsNullOrEmpty(entry),hidden};
  Txt(c,T("Настройки запуска","Startup settings"),25,18,520,23,Light,true);
  var names=new[]{T("Запускать вместе с Windows","Start with Windows"),T("Запускать свёрнутым в трей","Start minimized to tray")};
  var detail=new[]{T("Автоматически при входе в вашу учётную запись.","Automatically start when you sign in."),
   T("Редактор загрузится при двойном щелчке по значку в трее.","The editor loads when you double-click the tray icon.")};
  for(int j=0;j<2;j++){
   int k=j;
   var b=Hit(c,24,65+93*k,536,84,names[k],()=>{});
   var p=(Canvas)b.Content;
   Action paint=()=>{
    p.Children.Clear();
    Box(p,0,0,536,84,12,Bg,Line);
    Txt(p,names[k],16,10,430,16,Light,true);
    Txt(p,detail[k],16,35,428,14,Soft,false,false,46);
    Box(p,468,29,48,26,13,toggles[k]?Mint:"#454D5B");
    Box(p,toggles[k]?493:471,32,20,20,10,toggles[k]?Ink:Light);
    System.Windows.Automation.AutomationProperties.SetName(b,names[k]+" "+(toggles[k]?T("включено","on"):T("выключено","off")));
   };
   b.Click+=delegate{toggles[k]=!toggles[k];paint();};
   paint();
  }
  bool moved=toggles[0]&&!String.Equals(entry,LaunchCommand,StringComparison.OrdinalIgnoreCase);
  Txt(c,moved?T("В автозапуске указана другая копия. Нажмите «Сохранить», чтобы использовать этот EXE.","Startup points to another copy. Save to use this EXE."):
    T("Если переместите EXE, откройте его из новой папки и снова сохраните настройки запуска.","If you move the EXE, open it in the new folder and save these settings again."),27,259,530,14,moved?Gold:Soft,false,false,58);
  Btn(c,T("Отмена","Cancel"),244,325,140,43,()=>d.Close(),ButtonBg,Light);
  Btn(c,T("Сохранить","Save"),395,325,165,43,()=>{
   try{SaveStartup(toggles[0],toggles[1]);d.Close();}
   catch(System.IO.PathTooLongException){MessageBox.Show(d,T("Путь к EXE слишком длинный для автозапуска. Переместите файл в папку с коротким путём.","Path too long for startup. Move the EXE to a shorter path."),"Knob Studio");}
   catch{MessageBox.Show(d,T("Не удалось сохранить параметры. Проверьте права на изменение автозапуска Windows.","Unable to save. Check your Windows startup permissions."),"Knob Studio");}
  },Mint,Ink);
  return c;
 }
}
