using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Runtime.InteropServices;
partial class Studio {
 System.Threading.Timer clickTimer;
 int clickCode;
 const int EscapeClicker=30001;
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 static uint EmitClick(InputEvent[] events){
  return SendInput(2,events,Marshal.SizeOf(typeof(InputEvent)));
 }
 void StopClicker(){
  if(clickTimer==null)return;
  var stopped=clickTimer;clickTimer=null;stopped.Dispose();
  UnregisterHotKey(win,EscapeClicker);
  Notify("Knob Studio",T("Автокликер остановлен","Autoclicker stopped"),false);
 }
 static InputEvent[] ClickEvents(string button){
  uint down=button=="left"?2u:button=="right"?8u:32u;
  var events=new InputEvent[2];
  events[0].data.mouse.flags=down;
  events[1].data.mouse.flags=down*2;
  return events;
 }
 void ToggleClicker(int code,PcAction a){
  if(clickTimer!=null){bool same=clickCode==code;StopClicker();if(same)return;}
  a.Validate();
  if(!RegisterHotKey(win,EscapeClicker,0x4000,27)){
   Notify(a.Title,T("Клавиша Esc занята. Не удалось запустить.","Esc is in use. Could not start."),true);return;
  }
  clickCode=code;
  var events=ClickEvents(a.Target);
  var targetWindow=GetForegroundWindow();
  int period=int.Parse(a.Args);
  long next=period;
  var clock=System.Diagnostics.Stopwatch.StartNew();
  System.Threading.Timer timer=null;
  Action tick=delegate{
   if(timer!=clickTimer)return;
   if(paused||!connected||busy||editing||record||targetWindow!=GetForegroundWindow()){StopClicker();return;}
   if(EmitClick(events)!=2){
    StopClicker();Notify(a.Title,T("Windows заблокировала клик","Windows blocked the click"),true);
   }
  };
  timer=new System.Threading.Timer(delegate{
   Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
    tick();
    if(timer!=clickTimer)return;
    long now=clock.ElapsedMilliseconds;
    next+=period;
    if(next-now<period/2)next=now+period;
    timer.Change((int)Math.Max(1,next-now),System.Threading.Timeout.Infinite);
   }));
  },null,System.Threading.Timeout.Infinite,System.Threading.Timeout.Infinite);
  clickTimer=timer;
  tick();
  if(clickTimer==null)return;
  timer.Change(period,System.Threading.Timeout.Infinite);
  Notify(a.Title,T("Запущен. Esc или повторное нажатие — стоп.","Started. Esc or press the assigned key again to stop."),false);
 }
 void ClickerDialog(PcAction a){
  var d=new Window{Owner=window,Title=T("Автокликер","Autoclicker"),Width=620,Height=440,Background=C(PanelBg),WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
  d.Content=new Viewbox{Child=ClickerPanel(a,d)};
  d.ShowDialog();
 }
 Canvas ClickerPanel(PcAction a,Window d){
  var c=new Canvas{Width=600,Height=400,Background=C(PanelBg)};
  Txt(c,T("Автокликер","Autoclicker"),25,18,550,24,Light,true);
  Txt(c,T("Название","Label"),25,65,550,14,Soft);
  var title=Input(c,a.Title==""?T("Автокликер","Autoclicker"):a.Title,25,89,550,38);title.MaxLength=36;
  string button=a.Target==""?"left":a.Target;
  var options=Area(c,25,144,550,42);
  string[] codes={"left","right","middle"};
  string[] labels=T("ЛКМ|ПКМ|Средняя","Left|Right|Middle").Split('|');
  Action paint=null;paint=()=>{
   options.Children.Clear();
   for(int i=0;i<3;i++){int j=i;Btn(options,labels[i],i*185,0,180,40,()=>{button=codes[j];paint();},button==codes[j]?Tint:ButtonBg,button==codes[j]?Mint:Light);}
  };paint();
  Txt(c,T("Интервал между кликами, мс (20–60000)","Click interval, ms (20–60000)"),25,202,550,14,Soft);
  var interval=Input(c,a.Args==""?"100":a.Args,25,226,268,38);
  var rate=Txt(c,"",311,234,264,15,Mint,true);
  Action update=delegate{
   int ms;
   rate.Text=int.TryParse(interval.Text,out ms)&&ms>=20&&ms<=60000?
    "≈ "+(1000.0/ms).ToString("0.###")+T(" кликов/с"," clicks/s"):T("От 20 до 60 000 мс","20 to 60,000 ms");
  };
  interval.TextChanged+=delegate{update();};update();
  Txt(c,T("Нажмите клавишу, чтобы кликать под курсором. Для остановки нажмите её ещё раз или Esc. При смене активного окна клики остановятся.","Press the key to click at the cursor. Press it again or Esc to stop. Switching windows also stops the clicks."),25,279,550,14,Soft,false,false,66);
  Btn(c,T("Отмена","Cancel"),285,350,130,38,()=>d.Close());
  Btn(c,T("Назначить","Assign"),425,350,150,38,()=>{
   var action=new PcAction{Kind="click",Title=title.Text.Trim(),Target=button,Args=interval.Text.Trim()};
   try{action.Validate();}catch{MessageBox.Show(d,T("Укажите название и целый интервал от 20 до 60000 мс.","Enter a label and whole interval from 20 to 60000 ms."));return;}
   d.Close();Assign(action);
  },Mint,Ink);
  return c;
 }
}
