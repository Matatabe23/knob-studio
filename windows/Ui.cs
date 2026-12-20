using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Markup;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using System.Windows.Media.Effects;
using System.Threading.Tasks;
using Microsoft.Win32;
using Path=System.Windows.Shapes.Path;
[assembly:System.Reflection.AssemblyTitle("Knob Studio")]
[assembly:System.Reflection.AssemblyProduct("Knob Studio")]
[assembly:System.Reflection.AssemblyVersion("2.6.0.0")]
partial class Studio {
 const string Bg="#101216",PanelBg="#191C22",Line="#30343D",Light="#F3F5FA",Soft="#A2ACBC",Dim="#818B9B",Mint="#73E6C1",Ink="#0A2821",Tint="#203D38",ButtonBg="#262A33",Gold="#FFCA77";
 const double W=1160,H=754;
 Canvas page,editor;
 bool eng=false;
 string T(string ru,string en){return eng?en:ru;}
 static Brush C(string color){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(color);b.Freeze();return b;}
 static Brush Grad(string x,string y,double angle=90){return new LinearGradientBrush(((SolidColorBrush)C(x)).Color,((SolidColorBrush)C(y)).Color,angle);}
 static T Add<T>(Canvas host,T item,double x,double y,double w,double h)where T:FrameworkElement{
  item.Width=w;item.Height=h;Canvas.SetLeft(item,x);Canvas.SetTop(item,y);host.Children.Add(item);return item;
 }
 static Canvas Area(Canvas host,double x,double y,double w,double h){return Add(host,new Canvas(),x,y,w,h);}
 static Border Box(Canvas c,double x,double y,double w,double h,double r,string bg,string edge=null,double thick=1){
  return Add(c,new Border{CornerRadius=new CornerRadius(r),Background=C(bg),BorderBrush=edge==null?null:C(edge),BorderThickness=new Thickness(edge==null?0:thick)},x,y,w,h);
 }
 static TextBlock Txt(Canvas c,string value,double x,double y,double w,double size=14,string fg=Light,bool bold=false,bool center=false,double h=0){
  return Add(c,new TextBlock{Text=value,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=C(fg),TextAlignment=center?TextAlignment.Center:TextAlignment.Left,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=h>0?TextWrapping.Wrap:TextWrapping.NoWrap,IsHitTestVisible=false},x,y,w,h>0?h:Math.Ceiling(size*1.65));
 }
 static void Mark(Canvas c,string glyph,double x,double y,double size=16,string color=Soft){
  var t=Txt(c,glyph,x,y,size+4,size,color,false,true);t.FontFamily=new FontFamily("Segoe MDL2 Assets");
 }
 static ControlTemplate template;
 static ControlTemplate ButtonStyle(){return template??(template=(ControlTemplate)XamlReader.Parse(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Grid Background='Transparent'><ContentPresenter/><Border x:Name='glow' CornerRadius='9'/></Grid><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='glow' Property='Background' Value='#18FFFFFF'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='glow' Property='Background' Value='#26000000'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='glow' Property='BorderBrush' Value='#B6FFEA'/><Setter TargetName='glow' Property='BorderThickness' Value='1'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.42'/></Trigger></ControlTemplate.Triggers></ControlTemplate>"));}
 static Button Hit(Canvas c,double x,double y,double w,double h,string title,Action click,string tip=null){
  var b=Add(c,new Button{Content=new Canvas{Width=w,Height=h},Template=ButtonStyle(),Cursor=Cursors.Hand,FocusVisualStyle=null,ToolTip=tip},x,y,w,h);
  System.Windows.Automation.AutomationProperties.SetName(b,string.IsNullOrEmpty(title)?tip??"Button":title);
  b.Click+=delegate{click();};return b;
 }
 static Button Btn(Canvas c,string title,double x,double y,double w,double h,Action click,string bg=ButtonBg,string fg=Light,string icon=null,double size=14,string edge=null,string tip=null){
  var b=Hit(c,x,y,w,h,title,click,tip);
  var a=(Canvas)b.Content;
  Box(a,0,0,w,h,8,bg,edge);
  if(icon!=null)Mark(a,icon,title==""?(w-20)/2:12,(h-16)/2,16,fg);
  if(title!="")Txt(a,title,icon==null?3:32,(h-size*1.38)/2,w-(icon==null?6:40),size,fg,true,true);
  return b;
 }
 static void Symbol(Canvas c,string path,double x,double y,string color,double thickness=2){
  var shape=new Path{Data=Geometry.Parse(path),Stroke=C(color),StrokeThickness=thickness,StrokeLineJoin=PenLineJoin.Round,StrokeEndLineCap=PenLineCap.Round,StrokeStartLineCap=PenLineCap.Round};
  Canvas.SetLeft(shape,x);Canvas.SetTop(shape,y);c.Children.Add(shape);
 }
 static Canvas Logo(){
  var c=new Canvas{Width=40,Height=40};
  Box(c,0,0,40,40,12,Mint);
  Box(c,8,8,24,24,12,"Transparent",Ink,3);
  Symbol(c,"M20,20 L26,12",0,0,Ink,3);
  Box(c,17.5,17.5,5,5,2.5,Ink);
  return c;
 }
 static BitmapSource Render(FrameworkElement el,int width,int height,double scale=1){
  el.Measure(new Size(width,height));el.Arrange(new Rect(0,0,width,height));el.UpdateLayout();
  var bmp=new RenderTargetBitmap((int)(width*scale),(int)(height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
  bmp.Render(el);return bmp;
 }
 static byte[] Png(BitmapSource img){
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(img));using(var s=new MemoryStream()){png.Save(s);return s.ToArray();}
 }
 static void IconFile(){
  using(var f=new BinaryWriter(File.Create("studio.ico"))){
   int[] sizes={16,24,32,48,64,128,256};var images=sizes.Select(x=>Png(Render(Logo(),40,40,x/40.0))).ToArray();
   f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);int pos=6+sizes.Length*16;
   for(int i=0;i<sizes.Length;i++){f.Write((byte)sizes[i]);f.Write((byte)sizes[i]);f.Write((short)0);f.Write((short)1);f.Write((short)32);f.Write(images[i].Length);f.Write(pos);pos+=images[i].Length;}
   foreach(var im in images)f.Write(im);
  }
 }
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 bool inTray;
 Window window;
 readonly Dispatcher Dispatcher=Dispatcher.CurrentDispatcher;
 bool IsEnabled{get{return window==null||window.IsEnabled;}}
 bool IsVisible{get{return window!=null&&window.IsVisible;}}
 public Studio(bool test){
  if(test){CreateEditor();Draw();return;}
  try{eng=(string)Registry.GetValue(OptionsKey,"Language","ru")=="en";}catch{}
  try{inTray=StartHidden();}catch{}
 }
 void CreateEditor(){
  if(window!=null)return;
  var area=SystemParameters.WorkArea;
  window=new Window{
   Title="Knob Studio",FontFamily=new FontFamily("Segoe UI"),Background=C(Bg),
   Width=Math.Min(W+16,area.Width),Height=Math.Min(H+39,area.Height),
   MinWidth=Math.Min(870,area.Width),MinHeight=Math.Min(588,area.Height),
   WindowStartupLocation=WindowStartupLocation.CenterScreen
  };
  TextOptions.SetTextFormattingMode(window,TextFormattingMode.Ideal);
  page=new Canvas{Background=C(Bg),Width=W,Height=H,ClipToBounds=true};
  window.Content=new Viewbox{Child=page,Stretch=Stretch.Uniform};
  window.SourceInitialized+=delegate{try{int val=1;DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(window).Handle,20,ref val,4);}catch{}};
  window.PreviewKeyDown+=OnKey;
  window.Deactivated+=delegate{if(record){record=false;Draw();}};
  window.Closing+=(s,e)=>{if(busy&&writing)e.Cancel=true;else if(Changes()>0&&!Ask(T("Закрыть приложение и потерять несохранённые изменения?","Close and discard pending changes?")))e.Cancel=true;};
  window.Closed+=delegate{ExitStudio();};
 }
 void Draw(){
  if(page==null)return;
  volumeFeedback=null;page.Children.Clear();editor=null;
  if(inTray)return;
  page.IsEnabled=!busy;
  Add(page,Logo(),28,20,40,40);
  Txt(page,"Knob Studio",81,23,169,23,Light,true);
  string status=busy?T("Работаю…","Working…"):connected?T("USB подключён","USB connected"):T("Без устройства","Offline");
  Box(page,250,24,156,32,16,connected?Tint:ButtonBg);
  Box(page,264,36,8,8,4,connected?Mint:Gold);
  Txt(page,status,281,30,123,14,connected?Mint:Soft,true);
  Btn(page,T("В трей","Tray"),416,21,98,38,ToTray,PanelBg,Mint,"\uE74B",14,Line);
  if(update!=null){
   Btn(page,UpdateTitle(),524,21,220,38,InstallUpdate,Mint,Ink,"\uE896",15,null,T("Установить и перезапустить Knob Studio","Install and restart Knob Studio"));
   Btn(page,"",754,21,65,38,OpenProfile,PanelBg,Light,"\uE8E5",14,Line,T("Открыть профиль","Open profile"));
   Btn(page,"",829,21,66,38,SaveProfile,PanelBg,Light,"\uE74E",14,Line,T("Сохранить в файл","Save profile"));
  }else{
  Btn(page,T("Открыть профиль","Open profile"),524,21,181,38,OpenProfile,PanelBg,Light,"\uE8E5",14,Line);
  Btn(page,T("Сохранить в файл","Save profile"),715,21,181,38,SaveProfile,PanelBg,Light,"\uE74E",14,Line);
  }
  Btn(page,"",905,21,38,38,StartupSettings,PanelBg,Light,"\uE713",14,Line,T("Настройки запуска","Startup settings"));
  Box(page,951,21,120,38,10,PanelBg,Line);
  for(int k=0;k<2;k++){
   bool en=k==1;Btn(page,en?"EN":"RU",955+k*56,25,56,30,()=>{eng=en;TrayMenu();record=false;notice=null;try{Registry.SetValue(@"HKEY_CURRENT_USER\Software\KnobStudio","Language",eng?"en":"ru");}catch{}Draw();},eng==en?Line:"Transparent",eng==en?Light:Soft,null,13);
  }
  Btn(page,"",1094,21,38,38,Help,PanelBg,Soft,"\uE897",14,Line,T("Справка","Help"));
  Box(page,0,79,W,1,0,Line);
  Box(page,28,102,644,555,18,PanelBg,Line);
  Txt(page,"Mini Keyboard",52,121,254,23,Light,true);
  string model=T("Клавиши","Keys")+"  "+map.Buttons+"    ·    "+T("Ручки","Knobs")+"  "+map.Dials;
  if(connected)Txt(page,model,53,155,292,14,Soft);
  else Btn(page,model+"    ▾",52,153,225,28,ChooseModel,ButtonBg,Mint,null,13);
  Btn(page,T("Память","Memory"),252,126,126,42,MemoryDialog,Tint,Mint,"\uE950",14,"#397361",T("Что работает без программы","What works without the app"));
  Txt(page,T("Слой","Layer"),397,136,68,15,Soft,true);
  Box(page,460,126,186,42,11,Bg,Line);
  for(int i=0;i<3;i++){
   int z=i;bool on=layer==i;
   var b=Btn(page,(i+1).ToString(),464+59*i,130,59,34,()=>{layer=z;Select(id);},on?Tint:"Transparent",on?Mint:Soft,null,16,on?"#397361":null,T("Настроить слой ","Edit layer ")+(i+1));
   if(Layout.All.Any(j=>!Binding.Same(map.Map[z,j],baseMap.Map[z,j])))Box((Canvas)b.Content,44,7,5,5,3,Gold);
  }
  Board();
  editor=Area(page,692,102,440,555);
  Box(editor,0,0,440,555,18,PanelBg,Line);
  if(id==0)Lighting();else Editor();
  Box(page,0,679,W,1,0,Line);
  int count=Changes();
  string desc=installing?T("Устанавливаю обновление и перезапускаю…","Installing update and restarting…"):busy?(writing?T("Запись и проверка…","Writing and verifying…"):T("Читаю три слоя…","Reading all layers…")):count>0?T("Ожидают записи  ·  ","Pending changes  ·  ")+count:notice??(connected?T("Считаны все три слоя","All three layers loaded"):T("Подключите Mini Keyboard по USB","Connect Mini Keyboard via USB"));
  if(connected&&!busy&&count==0&&notice==null){
   int pc=baseMap.LocalKeys().Count();
   desc=pc==0?T("Считаны все три слоя","All three layers loaded"):T("Считаны 3 слоя   ·   Команды ПК: ","3 layers loaded   ·   PC actions: ")+pc;
  }
  if(paused&&!busy&&count==0)desc=T("Команды ПК приостановлены","PC actions paused");
  Box(page,31,712,9,9,5,count>0?Gold:connected?Mint:Dim);
  Txt(page,desc,52,705,507,15,count>0?Gold:Soft,true);
  Btn(page,T("Считать с устройства","Read device"),580,694,202,45,Reload,PanelBg,Light,"\uE72C",14,Line);
  Btn(page,T("Сбросить правки","Revert all"),792,694,119,45,UndoAll,PanelBg,Light,null,12,Line).IsEnabled=count>0;
  Btn(page,T("Записать в память","Write to device"),921,694,211,45,Write,Mint,Ink,"\uE896",15).IsEnabled=count>0&&connected;
 }
 void ChooseModel(){
  if(connected||busy)return;
  var menu=new ContextMenu();
  for(int n=1;n<=15;n++){
   int keys=n;
   var item=new MenuItem{Header=T("Клавиши","Keys")+"   "+n,IsChecked=map.Buttons==n};
   menu.Items.Add(item);
   for(int i=0;i<=3;i++){
    int knobs=i;
    var option=new MenuItem{Header=T("Ручки","Knobs")+"   "+i,IsChecked=map.Buttons==n&&map.Dials==i};
    option.Click+=delegate{
     if(connected||busy||map.Buttons==keys&&map.Dials==knobs)return;
     if(Changes()>0&&!Ask(T("Сменить модель и сбросить правки?","Change model and discard edits?")))return;
     baseMap=new Layout(keys,knobs);map=baseMap.Copy();layer=0;Select(1);
    };
    item.Items.Add(option);
   }
  }
  menu.IsOpen=true;
 }
 void Board(){
  Box(page,48,192,604,320,13,"#13161B","#292D35");
  for(int i=0;i<33;i++)for(int j=0;j<17;j++)if(i<4||i>28||j<2||j>14)
   Box(page,61+i*18,207+j*18,2,2,1,"#303540");
  var c=Area(page,100,213,500,276);
  var shell=Box(c,0,0,500,276,24,"#242932","#555C68");
  shell.Background=Grad("#343A45","#21242C");
  shell.Effect=new DropShadowEffect{BlurRadius=20,Direction=270,ShadowDepth=8,Opacity=.48};
  Box(c,3,3,494,269,21,"#20232B","#191C23").Background=Grad("#2E333C","#242830",60);
  for(int j=0;j<4;j++)Box(c,10+(j%2)*475,10+(j/2)*250,5,5,3,"#171A20","#454A53",.8);
  int cols=map.Buttons<=3?map.Buttons:map.Buttons==4?2:map.Buttons<=9?3:map.Buttons<=12?4:5;
  int rows=(map.Buttons+cols-1)/cols;
  double width=map.Dials==0?500:375;
  double scale=Math.Min(1.0,(width-35)/(85*cols));
  for(int i=0;i<map.Buttons;i++){
   int k=i+1;bool on=k==id;var a=map.Map[layer,k];
   string label=Short(a);
   var key=Hit(c,(width-(cols*85-5)*scale)/2+i%cols*85*scale,(276-(rows*81-3)*scale)/2+i/cols*81*scale,80,78,ControlName(k),()=>Select(k),ControlName(k)+"  ·  "+Describe(a));
   key.RenderTransform=new ScaleTransform(scale,scale);
   var v=(Canvas)key.Content;
   Box(v,0,0,80,78,11,"#101217",on?Mint:"#15171D",on?1.8:1);
   Box(v,3,3,74,72,9,"#22252C").Background=Grad(on?"#77D4B7":"#464B58",on?"#3F9781":"#292D36");
   Box(v,5,3,70,65,8,"#434956",on?"#C0FFEB":"#565D6C").Background=Grad(on?"#9EF6D9":"#464C59",on?"#6CDBB8":"#353A46");
   Txt(v,k.ToString("00"),12,7,42,11,on?"#276553":"#ADB7C7",true);
   if(!Binding.Same(a,baseMap.Map[layer,k]))Box(v,59,12,7,7,4,on?Ink:Gold);
   var tx=Txt(v,label,7,label.Length<=2?22:29,66,label.Length<=2?23:label.Length<=6?15:12,on?Ink:Light,true,true);
   if(label.Length>7)tx.ToolTip=Describe(a);
  }
  if(map.Dials>0)Box(c,370,19,1,238,0,"#171A20");
  for(int i=0;i<map.Dials;i++){
   int n=16+i*3;
   double size=map.Dials==3?.69:1;
   double y=138+(i-(map.Dials-1)*.5)*125*size-60*size;
   var dial=Area(c,436-52*size,y,104,121);
   dial.RenderTransform=new ScaleTransform(size,size);
   bool on=id>=n&&id<=n+2;
   Box(dial,5,2,94,94,47,Bg,on?Mint:"#494E59",1.5);
   for(int tick=0;tick<36;tick++){
    double ang=tick*Math.PI/18;Box(dial,51+42*Math.Cos(ang),48+42*Math.Sin(ang),2,2,1,tick%3==0?"#8792A2":"#464C57");
   }
   Box(dial,14,11,76,76,38,Bg).Background=Grad("#818A99","#20242D",65);
   Box(dial,16,13,72,70,35,Line,"#636A76").Background=Grad("#535966","#2C313B",65);
   Box(dial,50,16,4,12,2,on?Mint:"#CED5DF");
   Txt(dial,"K"+(i+1),26,36,52,17,on?Mint:Light,true,true);
   for(int j=0;j<3;j++){
    int k=n+j;var b=Hit(dial,j*35,2,34,118,ControlName(k),()=>Select(k),ControlName(k)+"  ·  "+Describe(map.Map[layer,k]));
    var p=(Canvas)b.Content;
    Box(p,2,96,30,22,6,id==k?Mint:"#1B1E25");
    if(j==1)Box(p,13,103,8,8,4,"Transparent",id==k?Ink:Soft,1.5);
    else Mark(p,j==0?"\uE7A7":"\uE7A6",8,100,14,id==k?Ink:Soft);
   }
  }
  if(map.Dials==0)Txt(page,T("Выберите клавишу на схеме","Select a key on the pad"),56,555,460,17,Soft);
  for(int row=0;row<map.Dials;row++){
   int y=map.Dials==3?521+row*33:map.Dials==1?551:527+row*48;
   Txt(page,"K"+(row+1),54,y+(map.Dials==3?4:9),43,15,Soft,true);
   for(int j=0;j<3;j++){
    int k=16+row*3+j;bool on=k==id;var a=map.Map[layer,k];
    var b=Btn(page,Short(a,true),99+j*143,y,135,map.Dials==3?29:39,()=>Select(k),on?Tint:ButtonBg,on?Mint:Light,j==0?"\uE7A7":j==1?"\uECCA":"\uE7A6",13,on?"#397361":Line,ControlName(k)+"  ·  "+Describe(a));
    if(!Binding.Same(a,baseMap.Map[layer,k]))Box((Canvas)b.Content,123,5,6,6,3,Gold);
   }
  }
  var led=Btn(page,"",539,527,111,87,()=>Select(0),id==0?Tint:ButtonBg,Light,null,14,id==0?"#397361":Line);
  var lc=(Canvas)led.Content;
  Mark(lc,"\uE706",43,16,21,id==0?Mint:Light);
  Txt(lc,T("Подсветка","Lighting"),4,50,103,14,id==0?Mint:Light,true,true);
  if(!Binding.Same(map.Map[layer,0],baseMap.Map[layer,0]))Box(lc,95,9,7,7,4,Gold);
  if(map.Dials>0)Txt(page,T("Поворот влево   ·   Нажатие   ·   Поворот вправо","Turn left   ·   Press   ·   Turn right"),53,625,594,13,Soft);
 }
}
