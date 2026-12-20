using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

partial class Studio {
 // The pad stores ordinary USB key, media or mouse assignments. No PC trigger is needed.
 class PadPreset {
  public readonly string Name;
  public readonly Binding[] Actions;
  public PadPreset(string name,params Binding[] actions){Name=name;Actions=actions;}
  public PadPreset(string name,int modifiers,string key):this(name,PresetKey(modifiers,key)){}
 }
 static Binding PresetKey(int modifiers,string key){
  int usage=keys.Single(p=>p.Value==key).Key;
  return Binding.Keys(new[]{(modifiers<<8)|usage});
 }
 PadPreset[] PresetList(int group){
  const int Ctrl=1,Shift=2,Alt=4,Win=8;
  switch(group){
   case 0:return new[]{
    new PadPreset(T("Проводник","File Explorer"),Win,"E"),
    new PadPreset(T("Параметры","Settings"),Win,"I"),
    new PadPreset(T("Поиск Windows","Windows search"),Win,"S"),
    new PadPreset(T("Снимок области","Snip a region"),Win|Shift,"S"),
    new PadPreset(T("Снимок в файл","Save screenshot"),Win,"PrtSc"),
    new PadPreset(T("Буфер обмена","Clipboard history"),Win,"V"),
    new PadPreset(T("Диспетчер задач","Task Manager"),Ctrl|Shift,"Esc"),
    new PadPreset(T("Быстрые настройки","Quick settings"),Win,"A"),
    new PadPreset(T("Смена языка","Switch input language"),Win,"Space"),
    new PadPreset(T("Эмодзи","Emoji panel"),Win,"."),
    new PadPreset(T("Проецирование","Project display"),Win,"P"),
    new PadPreset(T("Блокировка ПК","Lock PC"),Win,"L")
   };
   case 1:return new[]{
    new PadPreset(T("Окно влево","Snap left"),Win,"←"),
    new PadPreset(T("Окно вправо","Snap right"),Win,"→"),
    new PadPreset(T("Сменить окно","Switch windows"),Alt,"Tab"),
    new PadPreset(T("Развернуть","Maximize"),Win,"↑"),
    new PadPreset(T("Уменьшить окно","Restore or minimize"),Win,"↓"),
    new PadPreset(T("Показать рабочий стол","Show desktop"),Win,"D"),
    new PadPreset(T("На левый монитор","Move to left display"),Win|Shift,"←"),
    new PadPreset(T("На правый монитор","Move to right display"),Win|Shift,"→"),
    new PadPreset(T("Обзор задач","Task view"),Win,"Tab"),
    new PadPreset(T("Предыдущий стол","Previous desktop"),Win|Ctrl,"←"),
    new PadPreset(T("Следующий стол","Next desktop"),Win|Ctrl,"→"),
    new PadPreset(T("Новый рабочий стол","New desktop"),Win|Ctrl,"D")
   };
   case 2:return new[]{
    new PadPreset(T("Копировать","Copy"),Ctrl,"C"),
    new PadPreset(T("Вставить","Paste"),Ctrl,"V"),
    new PadPreset(T("Вырезать","Cut"),Ctrl,"X"),
    new PadPreset(T("Отменить","Undo"),Ctrl,"Z"),
    new PadPreset(T("Повторить","Redo"),Ctrl,"Y"),
    new PadPreset(T("Сохранить","Save"),Ctrl,"S"),
    new PadPreset(T("Выделить всё","Select all"),Ctrl,"A"),
    new PadPreset(T("Найти","Find"),Ctrl,"F"),
    new PadPreset(T("Вставить как текст","Paste plain text"),Ctrl|Shift,"V"),
    new PadPreset(T("Новая вкладка","New tab"),Ctrl,"T"),
    new PadPreset(T("Вернуть вкладку","Reopen tab"),Ctrl|Shift,"T"),
    new PadPreset(T("Адресная строка","Address bar"),Ctrl,"L")
   };
   case 3:return Enumerable.Range(1,10).Select(n=>new PadPreset(
    T("Позиция ","Position ")+n,Win,(n%10).ToString())).ToArray();
   case 4:return new[]{
    new PadPreset(T("Громкость","Volume"),new Binding(2,0xea),new Binding(2,0xe2),new Binding(2,0xe9)),
    new PadPreset(T("Музыка","Music"),new Binding(2,0xb6),new Binding(2,0xcd),new Binding(2,0xb5)),
    new PadPreset(T("Рабочие столы","Desktops"),PresetKey(Win|Ctrl,"←"),PresetKey(Win,"Tab"),PresetKey(Win|Ctrl,"→")),
    new PadPreset(T("Вкладки","Tabs"),PresetKey(Ctrl|Shift,"Tab"),PresetKey(Ctrl,"T"),PresetKey(Ctrl,"Tab")),
    new PadPreset(T("Масштаб","Zoom"),new Binding(3,0x1200),PresetKey(Ctrl,"0"),new Binding(3,0x1100)),
    new PadPreset(T("Прокрутка","Scroll"),new Binding(3,0x100),new Binding(3,4),new Binding(3,0x200)),
    new PadPreset(T("Правка","Editing"),PresetKey(Ctrl,"Z"),PresetKey(Ctrl,"S"),PresetKey(Ctrl,"Y"))
   };
   default:throw new ArgumentOutOfRangeException("group");
  }
 }

 void Presets(){
  if(busy||editing||id==0)return;
  StopClicker();
  record=false;
  editing=true;
  try{
   var popup=new Window{
    Owner=window,WindowStartupLocation=WindowStartupLocation.CenterOwner,
    Title="Knob Studio   /   "+T("Шаблоны","Presets"),Background=C(PanelBg),
    ResizeMode=ResizeMode.NoResize,Width=Math.Min(758,SystemParameters.WorkArea.Width),
    Height=Math.Min(645,SystemParameters.WorkArea.Height)
   };
   popup.Content=new Viewbox{Child=PresetPanel(popup,id>=16?4:0)};
   popup.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;popup.Close();}};
   popup.ShowDialog();
  }finally{editing=false;Select(id);}
 }

 Canvas PresetPanel(Window popup,int group){
  var c=new Canvas{Width=738,Height=600,Background=C(PanelBg)};
  var labels=T("Система|Окна и столы|Правка|Программы|Ручка K",
               "System|Windows|Editing|Taskbar|Knob K").Split('|');
  int knob=(id-16)/3+1;
  labels[4]+=knob;
  int groups=id>=16?5:4;
  var hints=new[]{
   T("Системные команды Windows. Для истории буфера обмена включите её в Windows.",
     "Windows shortcuts. Enable clipboard history in Windows before using that shortcut."),
   T("Управляйте активным окном, мониторами и виртуальными рабочими столами.",
     "Control the active window, move it across displays or switch virtual desktops."),
   T("Эти сочетания зависят от активной программы и её настроек.",
     "These shortcuts depend on the active app and its settings."),
   T("Закрепите приложение на панели задач Windows. Считайте значки приложений слева направо. Win+0 открывает десятое приложение.",
     "Pin an app to the Windows taskbar. Count app icons from left to right. Win+0 opens the tenth app."),
   T("Каждый набор заменит оба поворота и нажатие ручки K","Each set replaces both turns and the press on knob K")+knob+"."
  };
  var items=PresetList(group);
  PadPreset chosen=null;
  Action paint=null;
  paint=()=>{
   c.Children.Clear();
   bool dial=group==4;
   int first=dial?16+3*(knob-1):id;
   string target=dial?T("Ручка K","Knob K")+knob:ControlName(id);
   Txt(c,T("Шаблоны действий","Action presets"),25,17,377,23,Light,true);
   Txt(c,T("Слой ","Layer ")+(layer+1)+"   /   "+target,433,24,280,14,Mint,true,true);
   Txt(c,T("После записи работают без запущенной Knob Studio.","After writing to the pad, you can quit Knob Studio."),26,54,680,14,Soft);
   Box(c,24,91,690,44,10,Bg);
   double step=682.0/groups;
   for(int n=0;n<groups;n++){
    int category=n;
    Btn(c,labels[n],28+n*step,95,step-1,36,()=>{
     if(group==category)return;
     group=category;items=PresetList(group);chosen=null;paint();
    },n==group?Tint:"Transparent",n==group?Mint:Soft,null,14,n==group?"#397361":null);
   }
   Txt(c,hints[group],26,146,685,14,Soft,false,false,42);
   if(dial){
    var columns=T("Набор|Влево|Нажатие|Вправо","Set|Left|Press|Right").Split('|');
    for(int j=0;j<4;j++)Txt(c,columns[j],40+j*171,186,154,13,Soft,true);
   }
   for(int n=0;n<items.Length;n++){
    var item=items[n];
    bool on=chosen==item;
    int cols=dial?1:group==3?2:3;
    double width=698.0/cols-8;
    double stride=dial?42:group==3?64:80;
    double height=stride-(dial?4:8);
    string detail=string.Join("   ·   ",item.Actions.Select(Describe));
    var b=Hit(c,24+n%cols*(width+8),(dial?210:191)+n/cols*stride,width,height,
              item.Name+"   "+detail,()=>{chosen=item;paint();},detail);
    var card=(Canvas)b.Content;
    Box(card,0,0,width,height,9,on?Tint:ButtonBg,on?"#397361":Line);
    if(dial){
     Txt(card,item.Name,16,9,154,14,on?Mint:Light,true);
     for(int j=0;j<3;j++)Txt(card,Describe(item.Actions[j]),187+j*171,10,158,13,on?Mint:Soft);
    }else if(group==3){
     Txt(card,item.Name,17,17,153,15,on?Mint:Light,true);
     Txt(card,detail,214,18,106,14,on?Mint:Soft,true,true);
    }else{
     Txt(card,item.Name,15,12,width-25,14,on?Mint:Light,true);
     Txt(card,detail,15,39,width-25,14,on?Mint:Soft);
    }
   }
   Box(c,24,518,690,1,0,Line);
   Txt(c,chosen==null?T("Выберите шаблон","Choose a preset"):chosen.Name,25,531,351,15,chosen==null?Soft:Mint,true);
   Txt(c,T("Затем нажмите «Записать в память».","Then choose Write to device."),25,555,351,13,Soft);
   Btn(c,T("Отмена","Cancel"),385,535,133,43,()=>popup.Close());
   var assign=Btn(c,T("Назначить","Assign"),530,535,184,43,()=>{
    if(chosen==null)return;
    for(int j=0;j<chosen.Actions.Length;j++)map.Map[layer,first+j]=chosen.Actions[j];
    popup.Close();
   },Mint,Ink);
   assign.IsDefault=assign.IsEnabled=chosen!=null;
  };
  paint();
  return c;
 }
}
