using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Threading.Tasks;
using Microsoft.Win32;

partial class Studio{
 string path=null,notice=null;
 bool connected=false,busy=false,writing=false,scanning=false;
 bool Ask(string text){return MessageBox.Show(this,text,"Knob Studio",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
 void Tell(string text,bool error=false){MessageBox.Show(this,text,"Knob Studio",MessageBoxButton.OK,error?MessageBoxImage.Warning:MessageBoxImage.Information);}
 void Help(){
  Tell(T("Вкладка «ПК» запускает программы, Happ, HTTP-запросы и сценарии. Нажмите «Назначить», затем «Записать в память» и «В трей». Для команд используются глобальные сочетания F13–F24. Эти же сочетания с другой клавиатуры тоже могут вызвать команды. Команды ПК хранятся отдельно в Windows и не попадают в .knob.\n\n1. Подключите Mini Keyboard по USB. Программа считывает три слоя. Кнопки 1–3 выбирают слой для редактирования. Рабочий слой переключается на самом контроллере.\n\n2. Нажмите клавишу на схеме или одно из трёх действий ручки. При записи сочетания нажмите клавиши одновременно. Для системных сочетаний используйте «Выбрать». В макросе каждый новый шаг добавляется в конец, нажатие на шаг удаляет его.\n\n3. Жёлтые точки отмечают изменения. «Записать в память» отправляет их на устройство. «Сохранить в файл» создаёт копию профиля в файле. Чтобы перенести профиль, откройте его на другом ПК и подтвердите запись.\n\nПодсветка сохраняется в файле, только если вы выбирали её в приложении. Если USB занят, закройте другие программы настройки и повторите чтение.",
  "Use the PC tab for apps, Happ, HTTP and scenarios. Choose Assign, Write to device, then Tray. These actions use global F13–F24 shortcuts, which can also be triggered from other keyboards. PC actions are saved locally in Windows and excluded from .knob files.\n\n1. Connect a compatible Mini Keyboard via USB. All three layers are read. Buttons 1–3 select the layer to edit. Switch the active layer on the pad itself.\n\n2. Select a key or one of the three actions for a knob. Press keys together to record a shortcut. Use Choose key for system shortcuts. Macro steps are appended. Click a step to remove it.\n\n3. Yellow dots indicate edits. Write to device sends these changes to the pad. Save profile stores a file. To transfer a profile, open the file on the other PC and confirm the write.\n\nLighting is included only if you selected it in this app. If USB is busy, close other configuration tools and retry reading."));
 }
 void UndoAll(){if(Changes()>0&&Ask(T("Отменить все изменения на трёх слоях?","Discard all changes on all three layers?"))){map=baseMap.Copy();Select(id);}}
 void SaveProfile(){
  record=false;Draw();
  if(map.Diff(new Layout())==0){Tell(T("Сначала считайте настройки или выберите действие.","Read the device or assign an action first."));return;}
  if(map.LocalKeys().Any()&&!Ask(T("В файл попадут аппаратные назначения и выбранная подсветка. Команды ПК, скрипты и данные API останутся в Windows. Продолжить?","Only hardware assignments and selected lighting are exported. PC actions, scripts and API settings stay on this PC. Continue?")))return;
  var dialog=new SaveFileDialog{Filter=T("Профиль Knob Studio|*.knob","Knob Studio profile|*.knob"),FileName="Mini Keyboard.knob",DefaultExt=".knob",OverwritePrompt=true};
  if(dialog.ShowDialog(this)!=true)return;
  try{File.WriteAllLines(dialog.FileName,map.Export());Tell(T("Профиль сохранён в файл. Для применения изменений нажмите «Записать в память».","Profile saved to a file. To apply changes, choose Write to device."));}
  catch(InvalidDataException){Tell(T("В профиле есть нестандартное действие. Замените его перед экспортом.","This profile contains an unsupported action. Replace it before exporting."),true);}
  catch{Tell(T("Не удалось сохранить файл. Выберите другую папку.","Could not save. Choose another folder."),true);}
 }
 void OpenProfile(){
  record=false;Draw();
  var dialog=new OpenFileDialog{Filter=T("Профиль Knob Studio|*.knob","Knob Studio profile|*.knob")};
  if(dialog.ShowDialog(this)!=true)return;
  try{
   if(new FileInfo(dialog.FileName).Length>40000)throw new InvalidDataException();
   Layout data=Layout.Import(File.ReadAllLines(dialog.FileName));
   if(Changes()>0&&!Ask(T("Заменить текущие правки настройками из файла?","Replace your pending edits with the profile?")))return;
   if(data.Model!=baseMap.Model){
    if(connected){Tell(T("Профиль для другой модели: ","Profile for a different model: ")+data.Model,true);return;}
    baseMap=data.Empty();
   }
   map=baseMap.Copy();map.Merge(data);layer=0;Select(1);
   if(Changes()==0)Tell(T("Назначения уже совпадают с профилем.","Assignments already match the profile."));
  }catch{Tell(T("Не удалось открыть профиль. Выберите файл .knob для совместимой модели.","Unable to open profile. Choose a .knob file for a compatible model."),true);}
 }
 async void Scan(){
  if(scanning||busy||record||editing)return;
  scanning=true;
  try{
   var paths=await Task.Run(()=>Hid.Find());
   if(busy||record||editing)return;
   string next=paths.Count==1?paths[0]:null;
   if(next==path){
    if(next==null && paths.Count>1){notice=T("Оставьте подключённым один контроллер","Connect only one controller");Draw();}
    return;
   }
   StopListening();connected=false;path=next;
   if(next==null){
    notice=paths.Count>1?T("Оставьте подключённым один контроллер","Connect only one controller"):T("USB отключён. Правки сохранены в окне","USB disconnected. Your edits are still here");
    Draw();
   }else await LoadDevice(next,Changes()>0,false);
  }catch{StopListening();connected=false;path=null;notice=T("Не удалось проверить USB","USB detection failed");Draw();}
  finally{scanning=false;}
 }
 async void Reload(){
  if(busy)return;
  record=false;Draw();
  if(Changes()>0&&!Ask(T("Повторное чтение заменит все ваши правки. Продолжить?","Reading again will replace pending edits. Continue?")))return;
  try{
   var l=Hid.Find();if(l.Count!=1){Tell(l.Count==0?T("Подключите Mini Keyboard по USB и повторите чтение.","Connect Mini Keyboard by USB and try again."):T("Оставьте подключённым только один контроллер.","Leave only one controller connected."),true);return;}
   path=l[0];await LoadDevice(path,false,true);
  }catch{Tell(T("Не удалось обнаружить контроллер.","Unable to detect the controller."),true);}
 }
 async Task LoadDevice(string target,bool keep,bool manual){
  busy=true;record=false;Draw();
  try{
   var loaded=await Task.Run(()=>Device.Load(target));
   notice=null;
   if(keep&&map.Model!=loaded.Model){
    connected=false;
    Tell(T("Подключена другая модель. Сохраните правки в файл и нажмите «Считать с устройства».","Different model connected. Save your changes to a file and click Read device."),true);
    return;
   }
   try{loaded.Attach(LocalStore.Load(loaded));}catch{notice=T("Не удалось прочитать команды ПК","Could not load PC actions");}
   var copy=loaded.Copy();
   if(keep)for(int l=0;l<3;l++)foreach(int k in Layout.All){
    if(!Binding.Same(map.Map[l,k],baseMap.Map[l,k]))copy.Map[l,k]=map.Map[l,k];
   }
   baseMap=loaded;map=copy;connected=true;if(!map.Supports(id))id=1;
  }catch(Exception e){
   connected=false;
   notice=e is WrongPad?T("Нужен совместимый Mini Keyboard","Compatible Mini Keyboard required"):T("Ошибка чтения USB. Повторите чтение","USB read failed. Try reading again");
   if(manual)Tell(notice+"\n\n"+T("Закройте программу производителя и переподключите USB-кабель.","Close the vendor software and reconnect the USB cable."),true);
  }finally{busy=false;RefreshKeys();Select(id);}
 }
 async void Write(){
  if(busy||!connected||Changes()==0)return;
  record=false;
  if(!CheckAssigned())return;
  bool pcChanged=map.LocalKeys().Any()||baseMap.LocalKeys().Any();
  bool led=false;string summary="";
  for(int l=0;l<3;l++){
   var changed=Layout.All.Where(k=>!Binding.Same(map.Map[l,k],baseMap.Map[l,k])).ToArray();
   if(changed.Length==0)continue;
   if(changed.Contains(0))led=true;
   summary+=T("\nСлой ","\nLayer ")+(l+1)+"   ·   "+string.Join(", ",changed.Select(k=>k==0?T("подсветка","lighting"):k<16?k.ToString("00"):"K"+(1+(k-16)/3)+new[]{" ↶"," ●"," ↷"}[(k-16)%3]));
  }
  if(pcChanged)summary+=T("\n\nКоманды ПК работают, пока Knob Studio запущена. Сочетания глобальные и действуют также на других клавиатурах.","\n\nPC actions work while Knob Studio runs. Shortcuts are global and also work on other keyboards.")+"\n"+string.Join(", ",map.LocalKeys().Select(p=>map.At(p).Pc.Title+" = "+Chord(map.At(p).Codes[0])).Take(8));
  if(!Ask(T("Записать изменения в память контроллера?","Write changes to the pad?")+"\n"+summary+"\n\n"+T("Не отключайте USB до окончания записи.","Keep USB connected until the write completes."))){Draw();return;}
  busy=true;writing=true;Draw();
  try{
   string dest=path;
   var encrypted=pcChanged?LocalStore.Encode(map):null;
   Layout verified=await Task.Run(()=>Device.Write(dest,baseMap.Hardware(),map.Hardware()));
   if(pcChanged){
    verified.Attach(map);
    if(verified.LocalKeys().Count()!=map.LocalKeys().Count())throw new Unverified();
    try{LocalStore.Save(verified,encrypted);}catch{StopListening();baseMap=verified.Hardware();Tell(T("Контроллер обновлён, но команды не сохранены в Windows. Повторите запись.","Controller updated, but PC actions could not be saved in Windows. Retry writing."),true);return;}
   }
   baseMap=verified;map=verified.Copy();notice=null;RefreshKeys();
   if(led)Tell(T("Команда подсветки отправлена. Проверьте эффект на устройстве. Изменённые назначения проверены чтением.","Lighting command sent. Check the effect on the device. Edited key assignments were verified."));
   else Tell(T("Назначения записаны и проверены повторным чтением.","Assignments written and verified by reading them back."));
  }catch(Exception e){
   StopListening();connected=false;
   if(e is WrongPad||e is ChangedPad)Tell(T("Устройство или настройки изменились. Запись отменена. Сохраните правки в файл и повторите чтение.","Device or settings changed. Write cancelled. Save your edits to a file and read the device again."),true);
   else Tell(T("Не удалось подтвердить запись. Часть изменений могла примениться. Сохраните профиль в файл, затем считайте настройки заново.","Could not verify the write. Some changes may have applied. Save your profile to a file and read the device again."),true);
  }finally{busy=false;writing=false;Select(id);}
 }
 [STAThread] static void Main(string[] args){
  try{
   SetProcessDPIAware();
   System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
   var app=new Application();
   bool first;
   using(var gate=new System.Threading.Mutex(true,@"Local\KnobStudio.MiniKeyboard.12x2.v2",out first)){
    if(!first){
     if(!args.Contains("--startup")&&!ShowRunningInstance())
      MessageBox.Show("Knob Studio уже работает. Откройте её из трея.\nKnob Studio is already running. Check the tray.","Knob Studio");
     return;
    }
    new Studio(false).RunStudio(app);
   }
  }catch(Exception e){
   MessageBox.Show("Не удалось продолжить работу. Перезапустите приложение.\nPlease restart the app.\n\n"+e.Message,"Knob Studio",MessageBoxButton.OK,MessageBoxImage.Error);
  }
 }
}
