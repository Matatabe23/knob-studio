using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

partial class Studio {
 int toolGroup;
 string[] ToolNames{get{return T(
  "Happ VPN|Программа|Сайт|Папка|Набор ссылок|Windows|Микрофон|Динамики|Громкость|Уровень микрофона|Звук приложения|Микшер|Шаблон текста|Буфер обмена|Снимок экрана|Активное окно|Таймер|Секундомер|Автокликер|Счётчик|Game Bar|Состояние ПК|HTTP API|Сценарий",
  "Happ VPN|Application|Website|Folder|Launch set|Windows|Microphone|Speakers|Volume|Microphone level|App volume|Mixer|Text snippet|Clipboard|Screenshot|Active window|Timer|Stopwatch|Autoclicker|Counter|Game Bar|PC status|HTTP API|Scenario").Split('|');}}
 string[] ToolHints{get{return T(
  "Подключение VPN|EXE или PS1|Открыть в браузере|Проводник|До 8 сайтов и папок|Раздел настроек|Вкл. или выкл.|Вкл. или выкл.|Шаг или точный %|Усилить или убавить|По имени или окну|Устройства и звук|Ввести или скопировать|Изменить текст|PNG в папку|Закрепить, переместить|Обратный отсчёт|Старт и стоп|Клики с интервалом|Плюс, минус, сброс|Запись и снимки игр|Память, диск, заряд|Запрос и JSON|Условия и шаги",
  "VPN connection|EXE or PS1|Open in browser|File Explorer|Up to 8 URLs or folders|Settings page|Mute or unmute|Mute or unmute|Step or exact %|Change input gain|By EXE or active app|Devices and audio|Type or copy|Transform text|Save a PNG|Pin, move, resize|Countdown|Start and stop|Timed clicks|Add, subtract, reset|Clips and screenshots|RAM, drive, battery|Request and JSON|Conditions and steps").Split('|');}}
 static readonly string[] toolIcons={
  "\uE72E","\uE8A7","\uE774","\uE838","\uE8FD","\uE713",
  "\uE720","\uE74F","\uE995","\uE9D9","\uE8D6","\uE9E9",
  "\uE8D2","\uE77F","\uE722","\uE737","\uE916","\uE823",
  "\uE962","\uE710","\uE7FC","\uE9D9","\uE774","\uE943"
 };
 string ToolDescription(PcAction a){
  if(a.Kind=="timer")return a.Title+"   ·   "+a.Args+T(" с"," s");
  int index=Array.IndexOf(Tools.Options(a.Kind),a.Target);
  if(index<0)return a.Title;
  string option=ToolLabels(a.Kind)[index];
  if(Tools.Audio(a.Kind)&&Tools.Level(a.Target))option+=" "+a.Args+"%";
  return a.Title+"   ·   "+option;
 }
 string[] ToolLabels(string kind){
  switch(kind){
   case "mic":case "speaker":return T("Переключить|Выключить|Включить","Toggle|Mute|Unmute").Split('|');
   case "volume":case "gain":return T("Повысить на|Понизить на|Установить","Increase by|Decrease by|Set to").Split('|');
   case "mix":return T("Громче на|Тише на|Установить|Переключить звук|Выключить звук|Включить звук","Increase by|Decrease by|Set to|Toggle mute|Mute|Unmute").Split('|');
   case "soundpanel":return T("Микшер громкости|Параметры звука|Устройства","Volume mixer|Sound settings|Audio devices").Split('|');
   case "settings":return T("Bluetooth|Дисплей|Wi-Fi|VPN|Обновления|Game Bar|Приложения|Питание|Персонализация|Ночной свет|Доступ к микрофону|Мышь","Bluetooth|Display|Wi-Fi|VPN|Windows Update|Game Bar|Installed apps|Power|Personalization|Night light|Microphone access|Mouse").Split('|');
   case "window":return T("Поверх окон ↔|Свернуть|Развернуть ↔|По центру|Следующий экран|Левая половина|Правая половина","Always on top ↔|Minimize|Maximize ↔|Center|Next display|Left half|Right half").Split('|');
   case "clipboard":return T("Без оформления|ПРОПИСНЫЕ|строчные|Убрать отступы|В одну строку|Уникальные строки","Plain text|UPPERCASE|lowercase|Trim edges|Single line|Unique lines").Split('|');
   case "shot":return T("Экран окна|Все экраны|Область окна","Window display|All displays|Window area").Split('|');
   case "text":return T("В буфер обмена|Ввести в окно","Copy to clipboard|Type into window").Split('|');
   case "status":return T("Память|Заряд батареи|Системный диск|Дата и время","Memory|Battery|System drive|Date and time").Split('|');
   case "counter":return T("Прибавить 1|Вычесть 1|Показать|Обнулить","Add 1|Subtract 1|Show|Reset").Split('|');
   case "game":return T("Панель Game Bar|Старт / стоп записи|Последний клип|Микрофон записи|Снимок игры","Open Game Bar|Start / stop recording|Recent clip|Recording mic|Game screenshot").Split('|');
   default:return new string[0];
  }
 }
 string ToolHelp(string kind){
  switch(kind){
   case "site":return T("Откроется в основном браузере. Введите полный адрес http:// или https:// без пароля и имени пользователя.","Opens in the default browser. Use a full HTTP or HTTPS address without embedded credentials.");
   case "folder":return T("Выберите локальную папку. По нажатию она откроется в Проводнике.","Choose a local folder to open in File Explorer.");
   case "bundle":return T("Один адрес или путь на строку. Все сайты и папки откроются по одному нажатию. До 8 строк.","One URL or folder per line. A single press opens the entire set. Up to 8 lines.");
   case "settings":case "soundpanel":return T("Откроется выбранная страница параметров Windows. Доступность зависит от версии Windows и оборудования.","Opens a Windows settings page. Availability depends on Windows version and hardware.");
   case "mic":return T("Управляет микрофоном по умолчанию в Windows. Если в приложении выбран другой вход, звук там может остаться включённым.","Controls the default Windows microphone. Applications using another input may remain audible.");
   case "speaker":return T("Управляет звуком основного устройства воспроизведения. Переключение сохраняет уровень громкости.","Controls the default output. Muting preserves the volume level.");
   case "volume":case "gain":return T("Для ручки задайте одинаковый шаг в обе стороны. Точный уровень от 0 до 100%. Настройка «Шаг громкости» из вкладки «Медиа» не применяется.","For a knob, use the same step for both directions. Set an exact value from 0 to 100%. The Media tab multiplier does not apply.");
   case "mix":return T("Оставьте имя пустым для активного окна или укажите EXE. Программа должна воспроизводить звук на основном устройстве.","Leave EXE empty for the foreground app, or specify an EXE. The app needs an audio session on the default output.");
   case "text":return T("Ввод в активное окно — одна строка до 256 знаков без Enter. В буфер — до 2 000 знаков. Не сохраняйте здесь пароли.","Typing sends one line up to 256 characters without Enter. Copy supports 2,000 characters. Do not store passwords here.");
   case "clipboard":return T("Заменяет текст в буфере обмена без форматирования. Обработка выполняется локально только при нажатии.","Replaces the current clipboard text with plain text. Processing is local and only happens on a press.");
   case "shot":return T("Сохраняет видимые пиксели в PNG по нажатию. По умолчанию — Изображения \\ Knob Studio. Перекрывающие окна попадут в кадр.","Saves visible pixels as PNG on a press. Defaults to Pictures \\ Knob Studio. Overlapping windows will be included.");
   case "window":return T("Для активного окна. Повторное нажатие снимает закрепление или возвращает размер. Для перемещения сначала восстановите размер окна.","Targets the foreground window. Press again to unpin or restore. Restore maximized windows before moving them.");
   case "timer":return T("Первое нажатие запускает таймер, второе отменяет. В конце прозвучит сигнал. Пауза команд, переподключение или выход сбрасывают таймер.","Press once to start, again to cancel. A sound plays when time is up. Pausing actions, reconnecting or exiting cancels it.");
   case "watch":return T("Нажмите для старта. Второе нажатие остановит отсчёт и покажет время. После паузы команд или переподключения отсчёт сбрасывается.","Press to start. Press again to stop and see elapsed time. Pausing actions or reconnecting resets it.");
   case "counter":return T("Одинаковое название объединяет кнопки. Назначьте ручке +1, показ и −1 с одним названием. Значение хранится до выхода из программы.","Use the same label on several keys to share a count. Assign +1, Show and −1 to a knob. Counts last until exit.");
   case "status":return T("Показывает выбранный показатель в уведомлении Windows. Данные запрашиваются только при нажатии.","Shows a Windows notification. The selected value is read only when you press the key.");
   case "game":return T("Записывается на контроллер как сочетание клавиш. Нужна включённая Xbox Game Bar. Для последнего клипа включите фоновую запись в Windows.","Stored as a hardware shortcut. Xbox Game Bar must be enabled. Recent clips require background capture in Windows.");
   default:return "";
  }
 }
 static int GameChord(string op){
  switch(op){
   case "bar":return 8*256+10;
   case "record":return 12*256+21;
   case "recent":return 12*256+10;
   case "mic":return 12*256+16;
   case "capture":return 12*256+70;
   default:throw new FormatException("Game Bar");
  }
 }
 void ToolDialog(PcAction a){
  var d=new Window{Owner=window,WindowStartupLocation=WindowStartupLocation.CenterOwner,
   Title="Knob Studio   /   "+ControlName(id),Background=C(PanelBg),ResizeMode=ResizeMode.NoResize,
   Width=Math.Min(696,SystemParameters.WorkArea.Width),Height=Math.Min(620,SystemParameters.WorkArea.Height)};
  var panel=ToolPanel(a,d);
  d.Height=Math.Min(panel.Height+42,SystemParameters.WorkArea.Height);
  d.Content=new Viewbox{Child=panel};
  d.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;d.Close();}};
  d.ShowDialog();
 }
 Canvas ToolPanel(PcAction a,Window d){
  string k=a.Kind;
  int i=Array.IndexOf(Tools.Kinds,k);
  string name=ToolNames[i];
  bool game=k=="game";
  TextBox title=null,input=null,amount=null;
  var ops=Tools.Options(k);var labels=ToolLabels(k);
  string selected=ops.Contains(a.Target)?a.Target:ops.FirstOrDefault()??"";
  bool soundDial=k=="mix"||k=="volume"||k=="gain";
  int after=(game?98:174)+((ops.Length+2)/3)*47;
  int helpY=after+10;
  if(k=="bundle")helpY=after+211;
  if(k=="text")helpY=after+194;
  if(k=="site"||k=="folder"||k=="shot"||k=="timer"||soundDial)helpY=after+(k=="mix"?161:86);
  if(game)helpY+=36;
  int buttons=helpY+104;
  var c=new Canvas{Width=676,Height=buttons+64,Background=C(PanelBg)};
  Box(c,26,22,44,44,11,Tint);Mark(c,toolIcons[i],36,32,22,Mint);
  Txt(c,name,83,16,558,23,Light,true);
  Txt(c,ControlName(id)+"    /    "+T("Слой ","Layer ")+(layer+1),84,49,560,13,Soft);
  if(!game){
   Txt(c,T("Название на кнопке","Button label"),27,86,620,14,Soft,true);
   title=Input(c,a.Title==""?name:a.Title,26,111,624,39);title.MaxLength=36;
  }
  var options=Area(c,26,game?98:174,624,182);
  var field=Area(c,26,after,624,210);
  var line=Txt(c,"",27,helpY-30,623,14,Mint,true);
  Button dial=null;
  var numbers=Area(field,0,k=="mix"?78:6,624,68);
  Action paint=null;
  paint=()=>{
   options.Children.Clear();
   for(int n=0;n<ops.Length;n++){
    int j=n;bool on=selected==ops[n];
    Btn(options,labels[n],n%3*210,n/3*47,204,40,()=>{selected=ops[j];paint();},on?Tint:ButtonBg,on?Mint:Light,null,14,on?"#397361":Line);
   }
   if(amount!=null&&k=="mix")numbers.IsEnabled=Tools.Level(selected);
   if(dial!=null)dial.IsEnabled=k=="counter"||Tools.Level(selected);
   if(game)line.Text=Chord(GameChord(selected));
  };
  if(k=="site"||k=="folder"||k=="shot"||k=="mix"||k=="bundle"||k=="text"){
   bool multi=k=="text"||k=="bundle",browse=k=="folder"||k=="shot"||k=="mix";
   string label=k=="site"?"URL   ·   https://example.com":k=="mix"?T("Имя EXE или пусто для активного окна","EXE name or blank for foreground app"):
    k=="text"?T("Текст","Text"):k=="bundle"?T("Сайты и папки","Websites and folders"):T("Папка","Folder");
   Txt(field,label,1,1,620,14,Soft,true);
   input=Input(field,k=="site"||k=="folder"?a.Target:a.Body,0,26,browse?494:624,multi?(k=="bundle"?170:117):40,multi);
   input.MaxLength=k=="text"?2000:k=="bundle"?16000:2048;
   if(browse)Btn(field,T("Обзор…","Browse…"),504,26,120,40,()=>{
    if(k=="mix"){
     var open=new OpenFileDialog{Filter="EXE|*.exe"};
     if(open.ShowDialog(d)==true)input.Text=Path.GetFileName(open.FileName);
    }else using(var picker=new Forms.FolderBrowserDialog()){
     if(picker.ShowDialog()==Forms.DialogResult.OK)input.Text=picker.SelectedPath;
    }
   },Tint,Mint);
   if(k=="text"){
    string[] tokens={"{date}","{time}","{day}","{year}"};
    for(int n=0;n<4;n++){
     string token=tokens[n];
     Btn(field,token,n*121,150,114,31,()=>{
      int index=input.SelectionStart;input.SelectedText=token;input.CaretIndex=Math.Min(index+token.Length,input.Text.Length);input.Focus();
     },ButtonBg,Mint);
    }
   }
  }
  if(k=="timer"||k=="volume"||k=="gain"||k=="mix"){
   int y=0;
   Txt(numbers,k=="timer"?T("Интервал в секундах · 1–86 400","Duration in seconds · 1–86,400"):T("Значение, %","Value, %"),0,y,430,14,Soft,true);
   amount=Input(numbers,a.Args==""?(k=="timer"?"300":"5"):a.Args,0,y+26,136,40);amount.MaxLength=5;
   int[] values=k=="timer"?new[]{60,300,600,1500,3600}:new[]{1,2,5,10,25};
   for(int n=0;n<values.Length;n++){
    int value=values[n];
    Btn(numbers,k=="timer"?(value/60)+T(" мин"," min"):value+"%",147+n*96,y+26,91,40,()=>{if(amount.IsEnabled)amount.Text=value.ToString();},ButtonBg,Light,null,13);
   }
  }
  Box(c,26,helpY,624,86,11,Bg,Line);
  Txt(c,ToolHelp(k),41,helpY+10,595,14,Soft,false,false,72);
  Btn(c,T("Отмена","Cancel"),337,buttons,136,41,()=>d.Close(),ButtonBg,Light);
  Action<bool> apply=whole=>{
   if(game){var action=Binding.Keys(new[]{GameChord(selected)});d.Close();tab=0;Set(action);return;}
   var actionPc=new PcAction{Title=title.Text.Trim(),Kind=k,Target=k=="site"||k=="folder"?input.Text.Trim():selected,
    Body=input==null||k=="site"||k=="folder"?"":k=="text"?input.Text:input.Text.Trim(),
    Args=amount==null||!numbers.IsEnabled?"":amount.Text.Trim()};
   try{
    actionPc.Validate();
    if(whole){AssignDial(d,actionPc);return;}
   }catch(Exception e){MessageBox.Show(d,Failure(e),"Knob Studio");return;}
   d.Close();Assign(actionPc);
  };
  if(id>=16&&(soundDial||k=="counter"))
   dial=Btn(c,T("На всю ручку","Assign entire knob"),26,buttons,214,41,()=>apply(true),Tint,Mint,null,14,"#397361",T("Оба поворота и нажатие","Both directions and press"));
  Btn(c,T("Назначить","Assign"),484,buttons,166,41,()=>apply(false),Mint,Ink);
  paint();
  return c;
 }

 Layout DialPlan(PcAction a){
  if(id<16||!new[]{"counter","mix","volume","gain"}.Contains(a.Kind))throw new FormatException("Knob");
  bool counter=a.Kind=="counter";
  int first=16+3*((id-16)/3);
  var pending=map.Copy();
  for(int n=0;n<3;n++){
   int key=first+n,pos=layer*100+key;
   bool press=n==1;
   var item=new PcAction{Kind=press&&a.Kind=="gain"?"mic":press&&a.Kind=="volume"?"speaker":a.Kind,
    Args=press?"":a.Args,Body=a.Body,Title=a.Title,
    Target=counter?new[]{"minus","show","plus"}[n]:new[]{"down","toggle","up"}[n]};
   if(!counter){
    string suffix=press?" ↔":(n==0?" −":" +")+a.Args;
    item.Title=a.Title.Substring(0,Math.Min(36-suffix.Length,a.Title.Length))+suffix;
   }
   item.Validate();
   var old=pending.At(pos);
   int code=old!=null&&old.Pc!=null?old.Codes[0]:0;
   if(code==0||pending.Used(code,pos)||!CanUse(code))
    code=Layout.Triggers().FirstOrDefault(t=>!pending.Used(t,pos)&&!baseMap.Used(t,pos)&&CanUse(t));
   if(code==0)throw new ApplicationException(T("Недостаточно свободных сочетаний F13–F24.","Not enough free F13–F24 shortcuts."));
   pending.Map[layer,key]=Binding.Local(code,item);
  }
  return pending;
 }
 void AssignDial(Window dialog,PcAction a){
  var pending=DialPlan(a);
  string plan=a.Kind=="counter"?T("−1   /   Показать   /   +1","−1   /   Show   /   +1"):
    "−"+a.Args+"%   /   "+T("Выкл. или вкл.","Toggle mute")+"   /   +"+a.Args+"%";
  string text=T("Заменить оба поворота и нажатие ручки K","Replace both turns and press for K")+(1+(id-16)/3)+"?\n\n"+a.Title+"\n"+plan+
    T("\n\nДля сохранения нажмите «Записать в память».","\n\nChoose Write to device to save.");
  if(MessageBox.Show(dialog,text,"Knob Studio",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  dialog.Close();map=pending;Select(id);
 }
}
