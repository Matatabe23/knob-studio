using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using Microsoft.Win32;

partial class Studio {
 bool storeFailed;
 void OnPortableRead(Layout loaded){
  volumeFactor=localFactor;
  var saved=Portable.Decode(Portable.Packet(loaded));
  if(saved==null)return;
  volumeFactor=saved.Volume;
  try{
   if(Registry.GetValue(OptionsKey,"Language",null)==null){eng=saved.English;TrayMenu();}
  }catch{}
  if(!saved.Matches(loaded)){
   notice=T("Сочетания изменились. Проверьте раздел «Память»","Shortcuts changed. Check Memory.");
  }else if(!saved.Approved(loaded)){
   notice=T("Команды с устройства ждут подтверждения в «Памяти»","Device actions need approval in Memory");
   if(inTray)Notify("Knob Studio",notice,false);
  }else notice=T("Настройки считаны с контроллера   ·   Громкость ×","Device settings loaded   ·   Volume ×")+volumeFactor;
 }
 string PortableSummary(Portable saved){
  if(saved==null)return T("Нет сохранённого набора","No saved settings");
  string line=T("Громкость ×","Volume ×")+saved.Volume+"   ·   "+(saved.English?"EN":"RU");
  foreach(int pos in saved.Actions.LocalKeys()){
   var a=saved.Actions.At(pos).Pc;
   line+="\n"+T("Слой ","Layer ")+(1+pos/100)+"   ·   "+ControlName(pos%100)+"   →   ";
   if(a.Kind=="happ")line+=HappTitle(a.Target);
   else line+=T("Автокликер","Autoclicker")+"   ·   "+(a.Target=="left"?T("ЛКМ","Left"):a.Target=="right"?T("ПКМ","Right"):T("Средняя","Middle"))+"   ·   "+a.Args+T(" мс"," ms");
  }
  return line;
 }
 void MemoryDialog(){
  if(editing||busy)return;
  StopClicker();record=false;editing=true;
  int action=0;
  try{
   var d=new Window{Owner=window,WindowStartupLocation=WindowStartupLocation.CenterOwner,
    Title=T("Память контроллера","Device memory"),Background=C(PanelBg),ResizeMode=ResizeMode.NoResize,
    Width=Math.Min(754,SystemParameters.WorkArea.Width),Height=Math.Min(702,SystemParameters.WorkArea.Height)};
   d.Content=new Viewbox{Child=MemoryPanel(n=>{action=n;d.Close();})};
   d.ShowDialog();
  }finally{editing=false;Draw();}
  if(action>=10){CopyHardwareLayer(action-10);return;}
  if(action==0||!connected||busy||Changes()>0||invalidated)return;
  if(action==3)ApprovePortable();
  else SaveToPad(action==2);
 }
 Canvas MemoryPanel(Action<int> choose){
  var c=new Canvas{Width=734,Height=658,Background=C(PanelBg)};
  bool available=connected&&Portable.Available(baseMap);
  var saved=Portable.Decode(Portable.Packet(baseMap));
  bool canUse=available&&Changes()==0&&!storeFailed;
  bool pending=saved!=null&&saved.Matches(baseMap)&&!saved.Approved(baseMap);
  bool changed=available&&Changes()==0&&!storeFailed&&
   !Portable.Build(baseMap,volumeFactor,eng).SequenceEqual(Portable.Packet(baseMap));
  int helpers=map.LocalKeys().Count();
  int standalone=map.Positions().Count(p=>{
   var a=map.At(p);
   return a!=null&&a.Pc==null&&a.Valid(false)&&a.Codes[0]!=0&&
    !(a.Type==1&&a.Codes.Length==1&&Layout.Triggers().Contains(a.Codes[0]));
  });
  Txt(c,T("Память контроллера","Device memory"),26,18,520,24,Light,true);
  Txt(c,map.Model+"   /   USB",531,25,174,15,connected?Mint:Soft,true,true);
  Txt(c,T("Все три слоя   ·   ","All three layers   ·   ")+(connected?T("устройство подключено","device connected"):T("без подключения","offline")),27,56,680,14,Soft);
  for(int i=0;i<2;i++){
   int x=25+346*i;
   Box(c,x,95,338,96,12,i==0?Tint:Bg,i==0?"#397361":Line);
   Txt(c,(i==0?standalone:helpers).ToString(),x+12,116,65,31,i==0?Mint:Light,true,true);
   Txt(c,i==0?T("Без Knob Studio","Without Knob Studio"):T("Через Knob Studio","With Knob Studio"),x+85,107,247,16,Light,true);
   Txt(c,i==0?T("Клавиши, макросы, мышь и медиа","Keys, macros, mouse and media"):T("Команды ПК. Для шага ×2–×5 также нужен трей.","PC actions. Boosted volume also needs the tray."),x+85,135,237,13,Soft,false,false,48);
  }
  Txt(c,T("Копировать слой ","Copy layer ")+(layer+1),26,211,278,16,Light,true);
  Txt(c,T("Только аппаратные назначения","Hardware assignments only"),26,236,358,13,Soft);
  int index=0;
  for(int i=0;i<3;i++)if(i!=layer){
   int destination=i;
   Btn(c,T("На слой ","To layer ")+(i+1),394+index++*163,211,153,41,()=>choose(10+destination),ButtonBg,Light,null,14,Line);
  }
  Box(c,25,276,683,1,0,Line);
  Txt(c,T("Перенос между ПК","Transfer between PCs"),26,295,404,21,Light,true);
  string badge=!available?T("Недоступно","Unavailable"):saved==null?T("Свободно","Available"):pending?T("Нужно разрешение","Needs approval"):!saved.Matches(baseMap)?T("Проверьте сочетания","Check shortcuts"):changed?T("Есть изменения","Changes pending"):T("Сохранено","Saved");
  Box(c,500,295,208,32,14,Bg);
  Txt(c,badge,502,301,204,13,pending||changed?Gold:available?Mint:Soft,true,true);
  Box(c,25,342,683,109,12,Bg,Line);
  string hint=!connected?T("Подключите Mini Keyboard и считайте настройки.","Connect Mini Keyboard and read the device."):
   !available?T("Для этой функции нужна проверенная прошивка 12 + 2 и свободная позиция №13. Неизвестные данные защищены от перезаписи.","This feature requires compatible 12 + 2 firmware and a free slot 13. Unknown data is protected from overwrites."):
   saved!=null?PortableSummary(saved):T("Сохраните шаг громкости, язык, одно назначение Happ VPN и один автокликер. Для каждого типа берётся первое назначение по порядку слоёв и клавиш.","Save the volume step, language, one Happ action and one autoclicker. The first of each kind is selected in layer and key order.");
  Txt(c,hint,43,358,646,15,Light,false,false,87);
  string details=T("На новом ПК запустите EXE и разрешите команды здесь. Запуск программ, сценарии и данные API остаются в Windows. Для большего шага громкости и команд ПК нужна Knob Studio в трее.","On a new PC, open the EXE and approve actions here. Launch paths, scripts and API data stay in Windows. PC actions and boosted volume require Knob Studio in the tray.");
  if(pending)details=T("Разрешить на этом ПК — применить указанные выше команды в Windows. Заменить набор на USB — сохранить текущие настройки ПК вместо этого набора. Программы и API не переносятся.","Approve on this PC to enable the commands above in Windows. Replace set on USB to overwrite them with your current PC settings. Apps and API data stay local.");
  if(Changes()>0)details=T("Сначала запишите изменения на устройство или сбросьте правки. Затем вернитесь сюда для переноса настроек.","Write or discard pending edits before transferring settings.");
  if(storeFailed)details=T("Не удалось прочитать локальные команды. Повторите чтение.","Local actions unavailable. Read the device again.");
  Txt(c,details,27,467,675,14,Soft,false,false,76);
  Txt(c,T("Дополнительная позиция №13   ·   экспериментальная функция","Spare slot 13   ·   experimental feature"),27,548,670,13,Gold);
  Btn(c,T("Очистить набор","Clear saved set"),26,591,165,42,()=>choose(2),ButtonBg,Soft,null,14,Line).IsEnabled=canUse&&saved!=null;
  if(pending){
   Btn(c,T("Заменить набор на USB","Replace set on USB"),201,591,245,42,()=>choose(1),ButtonBg,Light).IsEnabled=canUse&&changed;
   Btn(c,T("Разрешить на этом ПК","Approve on this PC"),460,591,248,42,()=>choose(3),Mint,Ink).IsEnabled=canUse;
  }else{
   Btn(c,T("Закрыть","Close"),323,591,127,42,()=>choose(0),ButtonBg,Light);
   Btn(c,T("Сохранить на устройстве","Save to device"),460,591,248,42,()=>choose(1),Mint,Ink).IsEnabled=canUse&&changed;
  }
  return c;
 }
 void CopyHardwareLayer(int target){
  var clone=map.Copy();int count=0;
  foreach(int key in map.Active){
   var value=map.Map[layer,key];var old=map.Map[target,key];
   if(value==null||value.Pc!=null||old!=null&&old.Pc!=null||!value.Valid(false)||Binding.Same(value,old))continue;
   if(new[]{value,old}.Any(a=>a!=null&&a.Type==1&&a.Codes.Any(k=>(k&255)>=104&&(k&255)<=115)))continue;
   clone.Map[target,key]=value;count++;
  }
  if(count==0){Tell(T("Нет различающихся аппаратных назначений.","No different hardware assignments."));return;}
  if(!Ask(T("Скопировать аппаратные назначения на слой ","Copy hardware assignments to layer ")+(target+1)+"?\n"+
   T("Изменений: ","Changes: ")+count+T(". Команды ПК и подсветка останутся как есть. Для записи потребуется подтверждение.",". PC actions and lighting will stay as they are. Writing requires confirmation.")))return;
  map=clone;layer=target;Select(id);
 }
 void ApprovePortable(){
  var saved=Portable.Decode(Portable.Packet(baseMap));
  if(saved==null||!saved.Matches(baseMap)||saved.Approved(baseMap)||storeFailed)return;
  var updated=baseMap.Copy();
  foreach(int p in saved.Actions.LocalKeys()){
   var a=saved.Actions.At(p);
   if(!CanUse(a.Codes[0])){Tell(T("Сочетание занято: ","Shortcut in use: ")+Chord(a.Codes[0]),true);return;}
   updated.Map[p/100,p%100]=a;
  }
  if(!Ask(PortableSummary(saved)+"\n\n"+T("Разрешить эти команды в Windows? Они заменят действия на указанных позициях. Сочетания F13–F24 могут сработать и с другой клавиатуры.","Enable these actions in Windows? They will replace actions at these positions. F13–F24 shortcuts also work from other keyboards."))||!connected||invalidated)return;
  try{
   LocalStore.Save(updated,LocalStore.Encode(updated));
   baseMap=updated;map=updated.Copy();notice=null;RefreshKeys();Select(id);
  }catch{Tell(T("Не удалось сохранить разрешение в Windows.","Could not save Windows approval."),true);}
 }
 async void SaveToPad(bool clear){
  if(!Portable.Available(baseMap)||storeFailed)return;
  var packet=clear?Portable.Factory():Portable.Build(baseMap,volumeFactor,eng);
  string question=clear?T("Очистить переносимый набор? Назначения кнопок и команды Windows сохранятся.","Clear portable settings? Key assignments and Windows actions will remain."):
   PortableSummary(Portable.Decode(packet))+"\n\n"+T("Сохранить этот набор в позиции №13 первого слоя? Предыдущий набор будет заменён. Для Happ и автокликера переносится по одному назначению.","Save this set in slot 13 of layer 1? This replaces the previous set. One action each for Happ and the autoclicker is transferred.");
  if(!Ask(question+"\n\n"+T("Не отключайте USB до конца проверки.","Leave USB connected until verification finishes."))||!connected||invalidated)return;
  busy=writing=true;Draw();
  try{
   var previous=baseMap;string dest=path;
   var result=await Task.Run(()=>Device.SavePortable(dest,previous,packet));
   baseMap.Raw=result.Raw;map.Raw=result.Raw;
   notice=clear?T("Переносимый набор удалён","Portable settings cleared"):T("Сохранено на устройстве. Все 72 позиции проверены","Saved on device. All 72 positions verified");
  }catch(Exception e){
   connected=false;StopListening();
   Tell(e is ChangedPad?T("Данные изменились. Считайте контроллер заново.","Device changed. Read it again."):
    T("Не удалось проверить результат. Повторите чтение устройства.","Verification failed. Read the device again."),true);
  }finally{busy=writing=false;Draw();}
 }
}
