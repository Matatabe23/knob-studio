using System;
using System.Linq;
using System.Windows;

// This entry point never starts the USB watcher, update check or real hotkeys.
partial class Studio {
 public static void Smoke(){
  var s=new Studio(true);
  for(int n=1;n<=18;n++){
   s.tab=3;
   var keys=Enumerable.Range(4,n).ToArray();
   var start=Binding.Keys(keys,150);
   foreach(int copies in new[]{2,3,18/n}){
    s.map.Map[0,1]=start;
    s.RepeatMacro(copies);
    int expected=copies*n<=18?copies:1;
    if(s.Current.Delay!=150||!s.Current.Codes.SequenceEqual(Enumerable.Repeat(keys,expected).SelectMany(a=>a)))
     throw new Exception("Invalid macro repeat");
   }
  }
  foreach(bool english in new[]{false,true}){
   s.eng=english;
   s.update=new Updater.Package("demo.exe","v2.7.0",new Updater.Asset());
   s.Draw();
   if(s.UpdateTitle()!=(english?"Update to 2.7.0":"Обновить до 2.7.0"))throw new Exception("Wrong version");
   s.update=null;
   s.map=s.baseMap.Copy();
   s.Select(18);
   var panel=s.MemoryPanel(i=>{throw new Exception("Unexpected action");});
   panel.Measure(new Size(panel.Width,panel.Height));
   int total=0;
   for(int category=0;category<=4;category++){
    var items=s.PresetList(category);
    total+=items.Length;
    foreach(var item in items)foreach(var a in item.Actions){
     if(a.Pc!=null||!Binding.Same(a,Binding.Decode(a.Encode(1,1))))throw new Exception("Invalid preset");
    }
   }
   if(total!=53)throw new Exception("Preset count");
  }
  s.inTray=true;s.Draw();
  if(s.editor!=null||s.page.Children.Count!=0)throw new Exception("Tray retained controls");
  s.inTray=false;s.Draw();
  if(s.editor==null||s.page.Children.Count==0)throw new Exception("Empty editor");
  Console.WriteLine("Passed RU/EN, offline editor, memory panel, presets, macro repetition and tray view lifecycle");
 }
}
class EditorSmoke {
 [STAThread] static void Main(){Studio.Smoke();Studio.CheckTools();}
}
