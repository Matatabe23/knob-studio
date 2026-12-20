using System;
using System.Linq;
using System.Windows;
using Drawing=System.Drawing;

partial class Studio {
 static void RequireTool(bool value,string label){if(!value)throw new Exception(label);}
 static void RejectTool(PcAction a){
  a.Title="Demo";
  try{a.Validate();}catch(FormatException){return;}
  throw new Exception("Invalid action accepted: "+a.Kind);
 }
 public static void CheckTools(){
  var s=new Studio(true);
  s.Select(19);s.tab=4;
  int tested=0;
  foreach(bool english in new[]{true,false}){
   s.eng=english;
   RequireTool(Tools.Kinds.Distinct().Count()==24&&s.ToolNames.Length==24&&s.ToolHints.Length==24,"PC cards");
   for(int i=0;i<4;i++){s.toolGroup=i;s.Draw();}
   foreach(string k in Tools.Kinds.Where(Tools.Custom)){
    var a=new PcAction{Title=k,Kind=k};
    string[] ops=Tools.Options(k);
    RequireTool(ops.Length==s.ToolLabels(k).Length&&s.ToolHelp(k)!="","Labels for "+k);
    foreach(string op in ops.DefaultIfEmpty("")){
     a.Target=op;
     if(k=="site")a.Target="https://example.org";
     if(k=="folder")a.Target=@"C:\Test";
     if(k=="bundle")a.Body="https://example.org\nC:\\Test";
     if(k=="text")a.Body="Test {date}";
     if(k=="timer"||Tools.Level(op))a.Args="10";
     if(k=="mix")a.Body="Example.exe";
     if(k=="game")RequireTool(Binding.Keys(new[]{GameChord(op)}).Valid(false),"Game Bar");
     a.Validate();PcAction.Parse(a.Pack()).Validate();
     tested++;
    }
    var panel=s.ToolPanel(a,null);
    panel.Measure(new Size(panel.Width,panel.Height));
   }
  }
  foreach(string k in new[]{"volume","gain","mix","counter"}){
   var a=new PcAction{Kind=k,Title="Demo",Args=k=="counter"?"":"5",Target=k=="counter"?"show":"up"};
   var before=s.map.Copy();
   var plan=s.DialPlan(a);
   int[] ids={19,20,21};
   RequireTool(s.map.Diff(before)==0&&plan.Diff(before)==3,"Staged knob");
   RequireTool(ids.Select(n=>plan.At(n).Codes[0]).Distinct().Count()==3,"Duplicate triggers");
   RequireTool(plan.At(20).Pc.Kind==(k=="gain"?"mic":k=="volume"?"speaker":k),"Knob press");
   var hw=plan.Hardware();hw.Attach(plan);RequireTool(hw.Diff(plan)==0,"Trigger attach");
  }
  RequireTool(Tools.Adjust(.99f,"up",5)==1&&Tools.Adjust(.03f,"down",5)==0&&Tools.Adjust(.31f,"set",50)==.5f,"Volume clamp");
  RequireTool(Tools.Transform("A\r\nB\nA","unique")=="A"+Environment.NewLine+"B","Clipboard");
  RequireTool(Tools.Transform("a\n b","single")=="a b","Space");
  RequireTool(Tools.Expand("{date}",new DateTime(2026,1,2))=="2026-01-02","Date");
  var bounds=new Drawing.Rectangle(-1201,0,1201,900);
  var left=Placement("left",bounds,bounds);var right=Placement("right",bounds,bounds);
  RequireTool(left.Right==right.Left&&right.Right==0&&left.Left==-1201,"Window placement");
  RejectTool(new PcAction{Kind="site",Target="file:///C:/test.exe"});
  RejectTool(new PcAction{Kind="site",Target="https://user:pass@example.org/"});
  RejectTool(new PcAction{Kind="folder",Target=@"\\host\share"});
  RejectTool(new PcAction{Kind="bundle",Body=string.Join("\n",Enumerable.Repeat("https://example.org/",9))});
  RejectTool(new PcAction{Kind="text",Target="type",Body="line\nnext"});
  RejectTool(new PcAction{Kind="timer",Args="0"});
  RejectTool(new PcAction{Kind="mix",Target="toggle",Body=@"C:\test.exe"});
  RejectTool(new PcAction{Kind="gain",Target="set",Args="101"});
  RejectTool(new PcAction{Kind="settings",Target="other"});
  var count=new PcAction{Title="Demo",Kind="counter",Target="plus"};
  s.RunTool(104,count,IntPtr.Zero,0).GetAwaiter().GetResult();
  s.RunTool(105,count,IntPtr.Zero,0).GetAwaiter().GetResult();
  RequireTool(s.counts["Demo"]==2,"Shared count");
  s.Watch(106,count);s.Reminder(107,new PcAction{Title="Timer",Kind="timer",Args="60"});
  RequireTool(s.watches.Count==1&&s.reminders.Count==1,"Timers");
  s.StopListening();RequireTool(s.watches.Count+s.reminders.Count==0,"Timer cancellation");
  Console.WriteLine("Passed "+tested+" localized tool variants, knob plans, validation, timers and transforms");
 }
}
