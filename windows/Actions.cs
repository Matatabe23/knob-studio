using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
partial class Studio {
 int layer=0,id=1,tab=0;
 int mods=0;
 bool record=false;
 bool functionKeys=true;
 Layout map=new Layout(),baseMap=new Layout();
 Binding Current{get{return map.Map[layer,id];}}
 int Changes(){return map.Diff(baseMap);}
 string[] MediaNames{get{return T("Громче|Тише|Без звука|Пуск / пауза|Предыдущий трек|Следующий трек|Стоп|Яркость +|Яркость −|Калькулятор|Этот компьютер|Почта|Домашняя страница|Назад|Вперёд|Обновить страницу|Бас +|Бас −|Высокие частоты +|Высокие частоты −","Volume up|Volume down|Mute|Play / pause|Previous track|Next track|Stop|Brightness +|Brightness −|Calculator|This PC|Email|Browser home|Back|Forward|Refresh page|Bass +|Bass −|Treble +|Treble −").Split('|');}}
 string[] MouseNames{get{return T("Левая кнопка|Правая кнопка|Средняя кнопка|Прокрутка вверх|Прокрутка вниз|Ctrl + вверх|Ctrl + вниз|Shift + вверх|Shift + вниз|Alt + вверх|Alt + вниз","Left click|Right click|Middle click|Scroll up|Scroll down|Ctrl + scroll up|Ctrl + scroll down|Shift + scroll up|Shift + scroll down|Alt + scroll up|Alt + scroll down").Split('|');}}
 string[] LightModes{get{return T("Выключить|Постоянный свет|Волна|Двойная волна|При нажатии|Белый свет","Off|Steady|Ripple|Double ripple|On press|White light").Split('|');}}
 static Dictionary<int,string> keys=KeyNames();
 static Dictionary<int,string> KeyNames(){
  var d=new Dictionary<int,string>();
  for(int i=0;i<26;i++)d[i+4]=((char)('A'+i)).ToString();
  for(int i=0;i<10;i++)d[30+i]=((i+1)%10).ToString();
  int n=40;foreach(string s in new[]{"Enter","Esc","Backspace","Tab","Space","−","=","[","]","\\","#",";","'","\u0060",",",".","/","Caps Lock"})d[n++]=s;
  for(int i=0;i<12;i++){d[58+i]="F"+(i+1);d[104+i]="F"+(i+13);}
  n=70;foreach(var s in new[]{"PrtSc","Scroll Lock","Pause","Insert","Home","PgUp","Delete","End","PgDn","→","←","↓","↑","Num Lock","Num /","Num *","Num −","Num +","Num Enter","Num 1","Num 2","Num 3","Num 4","Num 5","Num 6","Num 7","Num 8","Num 9","Num 0","Num .","ISO \\","Menu","Power","Num ="})d[n++]=s;
  return d;
 }
 string[] modLabels={"Ctrl","Shift","Alt","Win","R Ctrl","R Shift","R Alt","R Win"};
 string Chord(int code){
  List<string> parts=new List<string>();
  for(int i=0;i<8;i++)if((code&(256<<i))!=0)parts.Add(modLabels[i]);
  int k=code&255;
  if(k>0)parts.Add(k==44?T("Пробел","Space"):keys.ContainsKey(k)?keys[k]:"HID "+k);
  return parts.Count==0?T("Отключено","Disabled"):string.Join("+",parts);
 }
 string Describe(Binding a){
  if(a==null)return T("Не задано","Unassigned");
  if(a.Pc!=null)return a.Pc.Kind=="happ"?HappTitle(a.Pc.Target):Tools.Custom(a.Pc.Kind)?ToolDescription(a.Pc):a.Pc.Title;
  int k=a.Codes[0];
  switch(a.Type){
   case 1:return string.Join("  →  ",a.Codes.Select(Chord));
   case 2:if(k==0)return T("Отключено","Disabled");if(Binding.Media.Contains(k))return MediaNames[Array.IndexOf(Binding.Media,k)];break;
   case 3:if(Binding.Mouse.Contains(k))return MouseNames[Array.IndexOf(Binding.Mouse,k)];break;
   case 8:return LightModes[k&15];
  }
  return T("Другое назначение","Other action");
 }
 string Short(Binding a,bool wide=false){
  if(a==null)return "—";
  if(a.Pc!=null)return a.Pc.Title;
  if(a.Type==1&&a.Codes.Length>1)return T("Макро ","Macro ")+a.Codes.Length;
  if(a.Type==2&&a.Codes[0]==0||a.Type==1&&a.Codes[0]==0)return T("Выкл.","Off");
  if(!wide && a.Type==2){
   int i=Array.IndexOf(Binding.Media,a.Codes[0]);if(i>=0)return new[]{"Vol +","Vol −","Mute","▶ Ⅱ","Prev","Next","Stop","☀ +","☀ −","Calc","PC","Mail","WWW","Back","Fwd","Reload","Bass +","Bass −","High +","High −"}[i];
  }
  return Describe(a);
 }
 string ControlName(int k){
  if(k==0)return T("Подсветка","Lighting");
  if(k<=15)return T("Клавиша ","Key ")+k.ToString("00");
  return "K"+(1+(k-16)/3)+"   ·   "+T("Влево|Нажатие|Вправо","Turn left|Press|Turn right").Split('|')[(k-16)%3];
 }
 void Select(int k){
  id=k;record=false;mods=0;allMedia=false;
  Binding a=Current;
  allMedia=Turning()&&a!=null&&a.Type==2&&a.Codes[0]!=0xe9&&a.Codes[0]!=0xea;
  tab=a==null?0:a.Pc!=null?4:a.Type==1?(a.Codes.Length>1?3:0):a.Type==2?1:a.Type==3?2:0;
  if(tab==4)toolGroup=Tools.Group(a.Pc.Kind);
  if(tab==0&&a!=null&&a.Type==1)mods=a.Codes[0]>>8;
  Draw();
 }
 void Set(Binding a){
  record=false;
  map.Map[layer,id]=a;
  mods=tab==0 && a!=null && a.Type==1?a.Codes[0]>>8:0;
  Draw();
 }
 void Editor(){
  var c=editor;var a=Current;
  Txt(c,ControlName(id),23,18,172,id>=16?21:23,Light,true);
  bool changed=!Binding.Same(a,baseMap.Map[layer,id]);
  Txt(c,T("Слой ","Layer ")+(layer+1)+(changed?T("   ·   Изменено","   ·   Edited"):""),24,53,290,13,changed?Gold:Soft);
  Btn(c,T("Шаблоны","Presets"),202,22,101,40,Presets,Tint,Mint,null,14,"#397361",T("Готовые действия без фоновой программы","Built-in actions that work without a background app"));
  Btn(c,"",311,22,44,40,()=>{map.Map[layer,id]=baseMap.Map[layer,id];Select(id);},ButtonBg,Soft,"\uE7A7",14,null,T("Вернуть исходное назначение","Revert this action")).IsEnabled=changed;
  Btn(c,"",364,22,52,40,()=>{tab=0;Set(Binding.Keys(new[]{0}));},ButtonBg,Soft,"\uE894",14,null,T("Отключить действие","Disable action"));
  string preview=Describe(a);
  var card=Box(c,23,83,394,66,11,"#14171D",Line);
  card.ToolTip=preview;
  Mark(c,a!=null&&a.Pc!=null?"\uE7F8":a==null||a.Type==1?"\uE765":a.Type==2?"\uE8D6":"\uE962",42,105,22,Mint);
  Txt(c,preview,82,preview.Length>23?103:99,316,preview.Length>23?16:21,Mint,true);
  var tabs=T("Клавиши|Медиа|Мышь|Макрос|ПК","Keys|Media|Mouse|Macro|PC").Split('|');
  Box(c,23,166,394,42,10,Bg);
  for(int j=0;j<5;j++){
   int z=j;
   Btn(c,tabs[j],27+j*77.2,170,77.2,34,()=>{record=false;allMedia=false;tab=z;mods=(tab==0&&Current!=null&&Current.Type==1&&Current.Codes.Length==1)?Current.Codes[0]>>8:0;Draw();},tab==j?"#343A46":"Transparent",tab==j?Light:j==4?Mint:Soft,null,13);
  }
  if(tab==4){Computer();return;}
  bool turn=tab==1&&Turning();
  if(turn&&!allMedia){VolumePanel();return;}
  if(tab==1||tab==2){
   string[] labels=tab==1?MediaNames:MouseNames;
   var codes=tab==1?Binding.Media:Binding.Mouse;
   double dy=tab==1?31:43;
   if(turn)Btn(c,T("Громкость и шаг поворота","Volume and step size"),23,224,394,27,()=>{allMedia=false;Draw();},Tint,Mint,null,13);
   for(int j=turn?2:0;j<codes.Length;j++){
    int code=codes[j];bool on=a!=null&&a.Type==(tab+1)&&a.Codes[0]==code;
    Btn(c,labels[j],23+200*(j%2),224+dy*(j/2),194,dy-4,()=>Set(new Binding(tab+1,code)),on?Tint:ButtonBg,on?Mint:Light,null,tab==1?13:14,on?"#397361":null);
   }
   if(tab==2)Txt(c,T("Команды с Ctrl, Shift и Alt имитируют прокрутку колеса с зажатой клавишей.","Ctrl, Shift and Alt modify the scroll wheel action."),25,487,390,13,Soft,false,false,48);
   return;
  }
  if(tab==3){Macro();return;}
  Txt(c,T("Сочетание клавиш","Keyboard shortcut"),24,225,370,15,Light,true);
  RecordButtons(253);
  Txt(c,T("Модификаторы","Modifiers"),24,314,375,14,Soft,true);
  for(int j=0;j<4;j++){
   int mask=1<<j;bool on=(mods&mask)!=0;
   Btn(c,modLabels[j],23+j*100,340,94,38,()=>{
    mods^=mask;
    int key=a!=null&&a.Type==1&&a.Codes.Length==1?(a.Codes[0]&255):0;
    Set(Binding.Keys(new[]{mods*256+key}));
   },on?Tint:ButtonBg,on?Mint:Light,null,14,on?"#397361":Line);
  }
  Btn(c,"F13–F20",23,394,194,27,()=>{functionKeys=true;Draw();},functionKeys?Tint:ButtonBg,functionKeys?Mint:Soft,null,13);
  Btn(c,T("Сочетания","Shortcuts"),223,394,194,27,()=>{functionKeys=false;Draw();},functionKeys?ButtonBg:Tint,functionKeys?Soft:Mint,null,13);
  string[] names=functionKeys?Enumerable.Range(13,8).Select(n=>"F"+n).ToArray():T("Копировать|Вставить|Вырезать|Отменить|Сохранить|Скриншот","Copy|Paste|Cut|Undo|Save|Screenshot").Split('|');
  int[] quick=functionKeys?Enumerable.Range(104,8).Select(k=>mods*256+k).ToArray():new[]{262,281,283,285,278,10*256+22};
  int columns=functionKeys?4:3;
  double step=functionKeys?100:133;
  for(int j=0;j<quick.Length;j++){
   int k=quick[j];bool on=a!=null&&a.Type==1&&a.Codes.Length==1&&a.Codes[0]==k;
   var b=Btn(c,functionKeys?names[j]:"",23+j%columns*step,425+j/columns*55,step-6,49,()=>Set(Binding.Keys(new[]{k})),on?Tint:ButtonBg,on?Mint:Light,null,14,null,functionKeys?Chord(k)+T(" · Назначьте эту клавишу в нужном приложении"," · Bind this key in your target app"):null);
   if(functionKeys)continue;
   var p=(Canvas)b.Content;
   Txt(p,names[j],3,4,121,13,on?Mint:Light,true,true);
   Txt(p,Chord(k),3,24,121,12,on?Mint:Soft,false,true);
  }
 }
 void RecordButtons(double y){
  var c=editor;
  Btn(c,record?T("Нажмите клавиши…","Press shortcut…"):tab==3?T("Записать шаг","Record step"):T("Записать сочетание","Record shortcut"),23,y,230,45,()=>{record=!record;Draw();Keyboard.Focus(window);},record?Mint:Tint,record?Ink:Mint,"\uE7C8",14,"#397361");
  Btn(c,record?T("Отмена","Cancel"):T("Выбрать","Choose key"),261,y,156,45,()=>{if(record){record=false;Draw();}else Pick();},ButtonBg,Light,record?null:"\uE765",14,Line);
 }
 void Macro(){
  var c=editor;var a=Current;
  bool has=a!=null&&a.Type==1&&a.Codes[0]!=0;
  int[] seq=has?a.Codes:new int[0];
  Txt(c,T("Последовательность","Sequence")+"   "+seq.Length+" / 18",24,222,306,15,Light,true);
  Btn(c,T("Очистить","Clear"),321,218,94,30,()=>Set(Binding.Keys(new[]{0})),"Transparent",Soft,null,13).IsEnabled=has;
  Box(c,23,253,394,90,10,Bg,Line);
  var wrap=new WrapPanel{Width=363};
  var scroll=Add(c,new ScrollViewer{Content=wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},31,261,380,74);
  for(int i=0;i<seq.Length;i++){
   int z=i;string label=Chord(seq[i]);double w=Math.Min(350,48+8*label.Length);
   var item=new Canvas{Width=w+5,Height=35};wrap.Children.Add(item);
   Btn(item,label+"   ×",0,0,w,30,()=>{
    var rest=seq.Where((x,index)=>index!=z).ToArray();
    Set(Binding.Keys(rest.Length==0?new[]{0}:rest,rest.Length==0?0:a.Delay));
   },ButtonBg,Light,null,13,null,T("Удалить шаг ","Remove step ")+(i+1));
  }
  if(has)scroll.ScrollToEnd();
  else Txt(c,T("Добавляйте действия по одному. Чтобы удалить шаг, нажмите на него.","Add one step at a time. Click a step to remove it."),42,277,351,14,Soft,false,true,56);
  if(seq.Length<18)RecordButtons(353);else Txt(c,T("Достигнут предел в 18 шагов","Maximum of 18 steps reached"),24,364,380,14,Gold);
  Txt(c,T("Повторить всё","Repeat all"),24,416,116,14,Soft,true);
  int max=has?18/seq.Length:0;
  bool supported=has&&a.Valid(false);
  for(int n=0;n<3;n++){
   int copies=n==2?max:n+2;
   bool fits=copies>=2&&copies<=max;
   string title=n<2?"×"+copies:T("Заполнить","Fill")+(fits?" ×"+copies:"");
   string tip=record?T("Завершите запись шага.","Finish recording the step first."):
    !has?T("Сначала добавьте шаг.","Add a step first."):
    !fits?T("Для полного повтора нужно больше 18 шагов.","A full repeat would exceed 18 steps."):
    !supported?T("Проверьте шаги и интервал.","Check the steps and delay."):
    seq.Length+" × "+copies+" = "+seq.Length*copies+T(" из 18 шагов. Интервал сохранится."," of 18 steps. The delay stays the same.");
   var repeat=Btn(c,title,142+69*n,408,n==2?137:62,36,()=>RepeatMacro(copies),ButtonBg,Light,null,14,Line,tip);
   repeat.IsEnabled=fits&&!record&&supported;
   ToolTipService.SetShowOnDisabled(repeat,true);
  }
  Txt(c,T("Интервал между шагами","Delay between steps"),24,457,300,14,Soft,true);
  int delay=has?a.Delay:0;
  var delayText=Txt(c,delay+T(" мс"," ms"),322,455,96,16,Mint,true,true);
  var slider=Add(c,new Slider{Minimum=0,Maximum=6000,Value=delay,TickFrequency=10,IsSnapToTickEnabled=true,IsEnabled=has},24,493,387,34);
  slider.ValueChanged+=delegate{if(has){map.Map[layer,id]=Binding.Keys(seq,(int)slider.Value);delayText.Text=((int)slider.Value)+T(" мс"," ms");}};
  slider.IsMouseCaptureWithinChanged+=delegate{if(!slider.IsMouseCaptureWithin)Dispatcher.BeginInvoke(new Action(Draw));};

  slider.KeyUp+=delegate{Draw();};
 }
 void RepeatMacro(int copies){
  var a=Current;
  if(tab!=3||record||a==null||a.Type!=1||!a.Valid(false)||a.Codes[0]==0||copies<2||copies>18/a.Codes.Length)return;
  // Repeat whole sequences in the existing hardware macro buffer, keeping its single delay.
  var expanded=Enumerable.Repeat(a.Codes,copies).SelectMany(sequence=>sequence).ToArray();
  Set(Binding.Keys(expanded,a.Delay));
 }
 void AddKey(int code){
  record=false;
  if(tab==3){
   var a=Current;
   bool has=a!=null&&a.Type==1&&a.Codes[0]!=0;
   if(has&&a.Codes.Length>=18){Draw();return;}
   Set(Binding.Keys(has?a.Codes.Concat(new[]{code}).ToArray():new[]{code},has?a.Delay:0));
  }else Set(Binding.Keys(new[]{code}));
 }
 static int HidCode(Key k){
  int vk=KeyInterop.VirtualKeyFromKey(k);
  if(vk>=65&&vk<=90)return vk-61;
  if(vk>=48&&vk<=57)return vk==48?39:vk-19;
  if(vk>=112&&vk<=135)return vk<124?vk-54:vk-20;
  if(vk>=96&&vk<=105)return vk==96?98:vk-8;
  int[] vks={13,27,8,9,32,189,187,219,221,220,-1,186,222,192,188,190,191,20,44,145,19,45,36,33,46,35,34,39,37,40,38,144,111,106,109,107,110,226,93};
  int[] ids={40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,70,71,72,73,74,75,76,77,78,79,80,81,82,83,84,85,86,87,99,100,101};
  int i=Array.IndexOf(vks,vk);return i<0?0:ids[i];
 }
 void OnKey(object sender,KeyEventArgs e){
  if(!record||busy)return;
  var key=e.Key==Key.System?e.SystemKey:e.Key;
  e.Handled=true;
  if(e.IsRepeat)return;
  int k=HidCode(key);if(k==0)return;
  var held=new[]{Key.LeftCtrl,Key.LeftShift,Key.LeftAlt,Key.LWin,Key.RightCtrl,Key.RightShift,Key.RightAlt,Key.RWin};
  int mask=0;for(int i=0;i<8;i++)if(Keyboard.IsKeyDown(held[i]))mask|=1<<i;
  AddKey(mask*256+k);
 }
 void Pick(){
  var popup=new Window{Owner=window,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title=T("Выбор клавиши","Choose a key"),Background=C(PanelBg),ResizeMode=ResizeMode.NoResize,Width=Math.Min(854,SystemParameters.WorkArea.Width),Height=Math.Min(657,SystemParameters.WorkArea.Height)};
  var c=new Canvas{Width=832,Height=612};popup.Content=new Viewbox{Child=c};int m=mods;
  Action redraw=null;
  redraw=()=>{
   c.Children.Clear();
   Txt(c,T("Выберите модификаторы и клавишу","Choose modifiers and a key"),20,15,780,20,Light,true);
   for(int j=0;j<8;j++){
    int mask=1<<j;bool on=(m&mask)!=0;
    Btn(c,modLabels[j],20+j*99,57,93,35,()=>{m^=mask;redraw();},on?Tint:ButtonBg,on?Mint:Light,null,14,on?"#397361":Line);
   }
   string[] rows={"41 58 59 60 61 62 63 64 65 66 67 68 69","104 105 106 107 108 109 110 111 112 113 114 115","53 30 31 32 33 34 35 36 37 38 39 45 46 42","43 20 26 8 21 23 28 24 12 18 19 47 48 49","57 4 22 7 9 10 11 13 14 15 51 52 40","29 27 6 25 5 17 16 54 55 56 44 82 101","70 71 72 73 74 75 76 77 78 80 81 79","83 84 85 86 87 88 89 90 91 92 93 94","95 96 97 98 99 100 103"};
   for(int r=0;r<rows.Length;r++){
    var items=rows[r].Split(' ').Select(int.Parse).ToArray();
    double width=792.0/items.Sum(k=>keys[k].Length>=8?1.8:keys[k].Length>4?1.35:1);
    double x=20;foreach(int k in items){
     int val=k;double w=width*(keys[k].Length>=8?1.8:keys[k].Length>4?1.35:1);
     Btn(c,Chord(k),x,108+48*r,w-5,41,()=>{popup.Close();AddKey(m*256+val);},ButtonBg,Light,null,13,Line);x+=w;
    }
   }
   Btn(c,T("Только модификаторы","Modifiers only"),20,551,237,42,()=>{popup.Close();AddKey(m*256);},Tint,Mint).IsEnabled=m!=0;
   Btn(c,T("Отмена","Cancel"),672,551,135,42,()=>popup.Close());
  };redraw();popup.ShowDialog();
 }
 void Lighting(){
  var c=editor;var a=Current;int value=a==null?-1:a.Codes[0];int mode=value<0?-1:value&15;int color=value<0?5:value>>4;
  Txt(c,T("Подсветка","Lighting"),23,20,282,23,Light,true);
  Txt(c,T("Слой ","Layer ")+(layer+1),24,54,316,14,Soft);
  Btn(c,T("Вернуть","Revert"),307,26,109,37,()=>Set(baseMap.Map[layer,0])).IsEnabled=!Binding.Same(a,baseMap.Map[layer,0]);
  Txt(c,T("Режим","Mode"),24,103,360,15,Light,true);
  for(int i=0;i<6;i++){
   int k=i;bool on=mode==k;
   Btn(c,LightModes[k],23+i%2*200,137+i/2*54,193,46,()=>Set(new Binding(8,k==0||k==5?k:k+16*Math.Max(color,1))),on?Tint:ButtonBg,on?Mint:Light,null,15,on?"#397361":Line);
  }
  Txt(c,T("Цвет","Color"),24,322,386,15,Light,true);
  string[] palette={"#FF5B67","#FF953C","#FBDD6A","#6CE791","#56DBEF","#5287FF","#B37AFC"};
  var names=T("Красный|Оранжевый|Жёлтый|Зелёный|Голубой|Синий|Фиолетовый","Red|Orange|Yellow|Green|Cyan|Blue|Purple").Split('|');
  for(int j=0;j<7;j++){
   int k=j+1;var b=Hit(c,24+j*56,355,51,50,names[j],()=>Set(new Binding(8,k*16+((mode<=0||mode==5)?1:mode))),names[j]);var p=(Canvas)b.Content;
   if(color==k&&mode>0&&mode<5)Box(p,1,1,47,47,24,"Transparent",Light,2);
   Box(p,7,7,35,35,18,palette[j]);
  }
  Box(c,23,430,394,100,12,Bg);
  Txt(c,T("Контроллер не возвращает состояние подсветки при чтении клавиш. Здесь виден только ваш выбор в приложении. Эффект проверяйте на устройстве.","Key readback does not include lighting. This panel shows your selection in the app. Check the effect on the device."),40,444,356,14,Soft,false,false,80);
 }
}
