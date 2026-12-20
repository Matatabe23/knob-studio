using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Threading.Tasks;
using Microsoft.Win32;

partial class Studio{
 string HappTitle(string op){return "Happ  ·  "+(op=="toggle"?T("Переключить VPN","Toggle VPN"):op=="connect"?T("Подключить","Connect"):T("Отключить","Disconnect"));}
 void Computer(){
  var c=editor;var a=Current==null?null:Current.Pc;
  if(a!=null){
   string state=!Binding.Same(Current,baseMap.Map[layer,id])?T("Ожидает записи","Pending write"):paused?T("На паузе","Paused"):listening.ContainsKey(Current.Codes[0])?T("Активно","Active"):T("Неактивно","Inactive");
   Txt(c,state+"   ·   "+Chord(Current.Codes[0]),24,221,251,14,Soft,true);
   Btn(c,T("Изменить","Edit"),289,215,128,34,()=>Configure(a),Tint,Mint,null,14);
  }else Txt(c,T("Действия на компьютере","Computer actions"),24,221,389,16,Light,true);
  string[] names=T("Happ VPN|Программа|HTTP API|Сценарий|Автокликер","Happ VPN|Application|HTTP API|Scenario|Autoclicker").Split('|');
  string[] hints=T("Вкл. / выкл.|EXE или PS1|Запрос и JSON|Условия и шаги|Клики с интервалом","On / off|EXE or PS1|Request and JSON|Conditions and steps|Timed clicks").Split('|');
  string[] icons={"\uE72E","\uE8A7","\uE774","\uE943","\uE962"};
  string[] kinds={"happ","app","api","flow","click"};
  for(int j=0;j<5;j++){
   int i=j;bool on=a!=null&&a.Kind==kinds[i];
   var b=Hit(c,23+j%2*201,255+j/2*58,193,53,names[i],()=>Configure(on?a:new PcAction{Kind=kinds[i]}));
   var p=(Canvas)b.Content;Box(p,0,0,193,53,10,on?Tint:ButtonBg,on?"#397361":Line);
   Mark(p,icons[i],12,16,20,on?Mint:Soft);
   Txt(p,names[i],45,5,145,15,on?Mint:Light,true);
   Txt(p,hints[i],45,29,145,12,Soft);
  }
  Txt(c,T("После записи оставьте Knob Studio в трее. Команды ПК хранятся в вашей учётной записи Windows.","Keep Knob Studio in the tray after writing. PC actions are saved in your Windows account."),24,427,389,14,Soft,false,false,61);
  Btn(c,paused?T("Включить команды","Resume actions"):T("Приостановить","Pause actions"),23,493,193,39,PauseCommands,ButtonBg,Light,null,14,Line);
  Btn(c,T("Свернуть в трей","Minimize to tray"),224,493,193,39,ToTray,Tint,Mint,"\uE74B",14,"#397361");
 }
 TextBox Input(Canvas c,string value,double x,double y,double w,double h,bool multi=false,bool mono=false){
  Box(c,x,y,w,h,7,Bg,"#434A56");
  var control=Add(c,new TextBox{Text=value,Background=C(Bg),Foreground=C(Light),CaretBrush=C(Mint),BorderThickness=new Thickness(0),Padding=new Thickness(3,0,3,0),VerticalContentAlignment=multi?VerticalAlignment.Top:VerticalAlignment.Center,AcceptsReturn=multi,TextWrapping=multi?TextWrapping.Wrap:TextWrapping.NoWrap,VerticalScrollBarVisibility=multi?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden,FontFamily=new FontFamily(mono?"Consolas":"Segoe UI"),FontSize=14},x+6,y+5,w-12,h-10);
  return control;
 }
 void Configure(PcAction a){
  StopClicker();record=false;editing=true;
  try{
   if(a.Kind=="click"){ClickerDialog(a);return;}
   var dialog=new Window{Owner=this,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="Knob Studio   /   "+ControlName(id),Background=C(PanelBg),ResizeMode=ResizeMode.CanMinimize,Width=Math.Min(736,SystemParameters.WorkArea.Width),Height=Math.Min(706,SystemParameters.WorkArea.Height)};
   Canvas c=ActionPanel(a,dialog);
   dialog.Content=new Viewbox{Child=c};dialog.ShowDialog();
  }finally{editing=false;}
 }
 Canvas ActionPanel(PcAction a,Window d){
  var c=new Canvas{Width=716,Height=664,Background=C(PanelBg)};
  bool happ=a.Kind=="happ",app=a.Kind=="app",api=a.Kind=="api";
  string heading=happ?"Happ VPN":app?T("Запуск программы","Launch an application"):api?T("Запрос к API","API request"):T("Сценарий","Scenario");
  Txt(c,heading,26,17,657,23,Light,true);
  Txt(c,ControlName(id)+"    /    "+T("Слой ","Layer ")+(layer+1),28,52,652,14,Soft);
  Txt(c,T("Название на кнопке","Button label"),28,87,650,14,Soft,true);
  string defaultTitle=happ?"VPN":app?T("Запуск","Launch"):api?"API":T("Сценарий","Scenario");
  var title=Input(c,a.Title==""?defaultTitle:a.Title,28,111,660,38);title.MaxLength=36;
  TextBox target=null,args=null,body=null,headers=null,field=null;
  string setting=happ?(a.Target==""?"toggle":a.Target):a.Method;
  if(happ){
   bool installed=PcAction.Installed();
   Txt(c,T("Действие","Action"),28,172,654,14,Soft,true);
   string[] ops={"toggle","connect","disconnect"};
   string[] descriptions=T("Каждое нажатие меняет состояние подключения|Включить VPN с выбранным в Happ сервером|Отключить VPN","Switch connection state on each press|Connect to the server selected in Happ|Disconnect VPN").Split('|');
   var items=Area(c,28,199,660,244);
   Action paint=null;paint=()=>{
    items.Children.Clear();for(int j=0;j<3;j++){
     int i=j;bool on=setting==ops[i];
     var b=Hit(items,0,81*i,660,72,HappTitle(ops[i]),()=>{setting=ops[i];paint();});
     var p=(Canvas)b.Content;
     Box(p,0,0,660,72,10,on?Tint:ButtonBg,on?"#397361":Line);
     Box(p,18,24,22,22,11,"Transparent",on?Mint:Soft,1.5);if(on)Box(p,23,29,12,12,6,Mint);
     Txt(p,HappTitle(ops[i]),56,11,576,16,on?Mint:Light,true);
     Txt(p,descriptions[i],56,38,577,14,Soft);
    }
   };paint();
   Box(c,28,461,660,85,11,Bg);
   Txt(c,installed?T("Happ найден в Windows","Happ detected in Windows"):T("Установите Happ на этом ПК","Install Happ on this PC"),46,472,620,15,installed?Mint:Gold,true);
   Txt(c,T("Используется выбранный профиль Happ. Повторные команды в течение 3 секунд игнорируются. Состояние подключения проверяйте в Happ.","Uses the selected Happ profile. Repeated commands are ignored for 3 seconds. Check connection status in Happ."),46,497,620,14,Soft,false,false,46);
  }else if(app){
   Txt(c,T("Программа или сценарий PowerShell","Program or PowerShell script"),28,175,650,14,Soft,true);
   target=Input(c,a.Target,28,202,534,41);
   Btn(c,T("Обзор…","Browse…"),573,202,115,41,()=>{
    var open=new OpenFileDialog{Filter=T("Программы и сценарии","Programs and scripts")+"|*.exe;*.ps1|EXE|*.exe|PowerShell|*.ps1"};
    if(open.ShowDialog(d)==true){target.Text=open.FileName;title.Text=System.IO.Path.GetFileNameWithoutExtension(open.FileName);}
   },Tint,Mint);
   Txt(c,T("Аргументы запуска (необязательно)","Command-line arguments (optional)"),28,267,652,14,Soft,true);
   args=Input(c,a.Args,28,294,660,68,true,true);
   Box(c,28,394,660,139,11,Bg);
   Txt(c,T("Свои программы и скрипты","Custom applications and scripts"),46,409,612,16,Light,true);
   Txt(c,T("Выберите локальный EXE или свой PS1. Чтобы открыть файл в программе, укажите путь к нему в кавычках в поле аргументов. Скрипты запускаются через Windows PowerShell с текущими правами и политикой выполнения.","Choose a local EXE or your PS1. To open a file with the program, put its quoted path in the arguments field. Scripts run in Windows PowerShell using your current permissions and execution policy."),46,440,612,15,Soft,false,false,86);
  }else if(api){
   var group=Area(c,28,165,660,36);
   Action paint=null;paint=()=>{
    group.Children.Clear();int j=0;
    foreach(var m in PcAction.Methods){string part=m;bool on=setting==m;Btn(group,m,j*133,0,127,35,()=>{setting=part;paint();if(body!=null)body.IsEnabled=setting!="GET";},on?Tint:ButtonBg,on?Mint:Light,null,14,on?"#397361":Line);j++;}
   };paint();
   Txt(c,"URL   ·   http://127.0.0.1:8080/status",28,211,658,14,Soft,true);
   target=Input(c,a.Target,28,235,660,37,false,true);
   Txt(c,T("Заголовки, по одному в строке   ·   Имя: значение","Headers, one per line   ·   Name: value"),28,282,658,14,Soft,true);
   headers=Input(c,a.Headers,28,305,660,63,true,true);
   Txt(c,T("Тело запроса   ·   по умолчанию JSON","Request body   ·   JSON by default"),28,378,658,14,Soft,true);
   body=Input(c,a.Body,28,401,660,74,true,true);body.IsEnabled=setting!="GET";
   Txt(c,T("Поле JSON для уведомления (необязательно)   ·   data.status","JSON field for notifications (optional)   ·   data.status"),28,485,658,14,Soft,true);
   field=Input(c,a.Field,28,508,660,36,false,true);
  }else{
   Txt(c,T("Шаги   ·   по одной команде в строке","Steps   ·   one command per line"),28,170,461,14,Soft,true);
   Btn(c,T("Синтаксис","Syntax"),519,159,169,36,()=>MessageBox.Show(d,T("GET, POST, PUT, PATCH, DELETE — метод, адрес и необязательное тело в одной строке.\\n\\nIF data.enabled = true проверяет поле последнего JSON. Ветви разделяются ELSE, условие завершается END. До 30 команд без вложенных IF.\\n\\nSHOW $.data.name выводит поле. SHOW Готово выводит текст. HAPP toggle, HAPP connect и HAPP disconnect управляют VPN.\\n\\nПри ошибке сценарий останавливается. С заголовками используйте только один сервер. Пример в редакторе замените адресами вашего API.","Use GET, POST, PUT, PATCH or DELETE followed by URL and optional body on one line.\\n\\nIF data.enabled = true checks the last JSON response. Use ELSE and END. Up to 30 commands, no nested IF.\\n\\nSHOW $.data.name displays a field. SHOW Done displays text. HAPP toggle, HAPP connect or HAPP disconnect control VPN.\\n\\nErrors stop execution. Headers require a single server. Replace the sample URLs with your API endpoints.").Replace("\\n","\n"),"Knob Studio"),ButtonBg,Light);
   string sample="GET http://127.0.0.1:8080/status\nIF connected = true\n    POST http://127.0.0.1:8080/disconnect\nELSE\n    POST http://127.0.0.1:8080/connect\nEND";
   body=Input(c,a.Body==""?sample:a.Body,28,204,660,201,true,true);
   Txt(c,T("Заголовки HTTP   ·   применяются ко всем запросам","HTTP headers   ·   applied to all requests"),28,418,658,14,Soft,true);
   headers=Input(c,a.Headers,28,442,660,66,true,true);
   Txt(c,T("Замените адреса в примере на адреса вашего API.","Replace the sample URLs with your API endpoints."),28,520,660,14,Gold);
  }
  Txt(c,T("Команда хранится только на этом ПК. Для работы оставьте Knob Studio в трее.","Stored only on this PC. Keep Knob Studio in the tray to run actions."),28,558,662,14,Soft);
  Func<PcAction> read=()=>new PcAction{Kind=a.Kind,Title=title.Text.Trim(),Target=happ?setting:target!=null?target.Text.Trim():"",Args=args!=null?args.Text:"",Method=api?setting:"GET",Headers=headers!=null?headers.Text:"",Body=body!=null&&body.IsEnabled?body.Text:"",Field=field!=null?field.Text.Trim():""};
  Btn(c,T("Выполнить сейчас","Run now"),28,601,216,42,async ()=>{
   var act=read();try{
    act.Validate();
    if(MessageBox.Show(d,T("Выполнить команду сейчас? Это реальный запуск.","Run the action now? This is a live request.")+"\n\n"+(happ?HappTitle(act.Target):act.Title),"Knob Studio",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    c.IsEnabled=false;var result=await Task.Run(()=>act.Run(eng));if(d.IsVisible)MessageBox.Show(d,result,"Knob Studio");
   }catch(Exception e){if(d.IsVisible)MessageBox.Show(d,Failure(e),"Knob Studio");}finally{c.IsEnabled=true;}
  },ButtonBg,Light,"\uE768",14,Line);
  Btn(c,T("Отмена","Cancel"),373,601,130,42,()=>d.Close(),ButtonBg,Light);
  Btn(c,T("Назначить","Assign"),514,601,174,42,()=>{
   var act=read();try{act.Validate();}catch(Exception e){MessageBox.Show(d,Failure(e),"Knob Studio");return;}
   d.Close();Assign(act);
  },Mint,Ink);
  return c;
 }
}
