using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

// Persist stable action identifiers, never localized display strings.
static class Tools {
 public static readonly string[] Kinds={
  "happ","app","site","folder","bundle","settings",
  "mic","speaker","volume","gain","mix","soundpanel",
  "text","clipboard","shot","window","timer","watch",
  "click","counter","game","status","api","flow"
 };
 public static int Group(string kind){return Math.Max(0,Array.IndexOf(Kinds,kind))/6;}
 public static bool Custom(string kind){return Kinds.Contains(kind)&&!new[]{"happ","app","api","flow","click"}.Contains(kind);}
 public static bool Audio(string k){return k=="mic"||k=="speaker"||k=="volume"||k=="gain"||k=="mix";}
 public static string[] Options(string kind){
  string ops="";
  switch(kind){
   case "mic":case "speaker":ops="toggle mute unmute";break;
   case "volume":case "gain":ops="up down set";break;
   case "mix":ops="up down set toggle mute unmute";break;
   case "soundpanel":ops="apps-volume sound sound-devices";break;
   case "settings":ops="bluetooth display network-wifi network-vpn windowsupdate gaming-gamebar appsfeatures powersleep personalization nightlight privacy-microphone mousetouchpad";break;
   case "window":ops="pin minimize maximize center next left right";break;
   case "clipboard":ops="plain upper lower trim single unique";break;
   case "shot":ops="screen all active";break;
   case "text":ops="copy type";break;
   case "status":ops="memory battery disk time";break;
   case "game":ops="bar record recent mic capture";break;
   case "counter":ops="plus minus show reset";break;
  }
  return ops.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
 }
 public static bool Level(string op){return op=="up"||op=="down"||op=="set";}
 public static int Number(string s,int min,int max){
  int value;
  if(!int.TryParse(s,NumberStyles.None,CultureInfo.InvariantCulture,out value)||value<min||value>max)throw new FormatException(min+" – "+max);
  return value;
 }
 public static string Website(string raw){
  Uri url;
  if(raw.Length>2048||raw.Any(char.IsControl)||raw.Contains("\"")||raw.Contains("\\")||
    !Uri.TryCreate(raw,UriKind.Absolute,out url)||(url.Scheme!="https"&&url.Scheme!="http")||
    string.IsNullOrEmpty(url.Host)||url.UserInfo.Length!=0)throw new FormatException("https://");
  return url.AbsoluteUri;
 }
 public static string Folder(string path){
  if(path.Length<3||!Regex.IsMatch(path,@"^[A-Za-z]:\\")||path.IndexOfAny(Path.GetInvalidPathChars())>=0||
     path.Substring(2).Contains(":")||path.IndexOfAny(new[]{'*','?'})>=0)throw new FormatException(@"C:\…");
  return Path.GetFullPath(path);
 }
 public static string[] Items(string data){
  var lines=data.Split('\n').Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
  if(lines.Length<1||lines.Length>8)throw new FormatException("1 – 8");
  foreach(string s in lines){
   if(s.StartsWith("https://",StringComparison.OrdinalIgnoreCase)||s.StartsWith("http://",StringComparison.OrdinalIgnoreCase))Website(s);
   else Folder(s);
  }
  return lines;
 }
 public static void Validate(PcAction a){
  var options=Options(a.Kind);
  if(options.Length>0&&!options.Contains(a.Target))throw new FormatException("Option");
  switch(a.Kind){
   case "site":Website(a.Target);break;
   case "folder":Folder(a.Target);break;
   case "bundle":Items(a.Body);break;
   case "timer":Number(a.Args,1,86400);break;
   case "text":
    if(a.Body.Length==0||a.Body.Length>2000||a.Body.Contains('\0')||
      a.Target=="type"&&(a.Body.Length>256||a.Body.Any(char.IsControl)))throw new FormatException("1 – "+(a.Target=="type"?256:2000));
    break;
   case "shot":if(a.Body!="")Folder(a.Body);break;
   case "mix":
    if(a.Body!=""&&(!Regex.IsMatch(a.Body,@"^[^\\/:*?""<>|]{1,120}\.exe$",RegexOptions.IgnoreCase)||a.Body.Any(char.IsControl)))throw new FormatException("example.exe");
    goto case "volume";
   case "volume":case "gain":if(Level(a.Target))Number(a.Args,a.Target=="set"?0:1,100);break;
  }
 }
 public static float Adjust(float now,string mode,int percent){
  return Math.Min(1f,Math.Max(0f,(mode=="set"?0f:now)+(mode=="down"?-percent:percent)*.01f));
 }
 public static string Expand(string text,DateTime now){
  return text.Replace("{date}",now.ToString("yyyy-MM-dd")).Replace("{time}",now.ToString("HH:mm:ss"))
    .Replace("{day}",now.ToString("dddd")).Replace("{year}",now.ToString("yyyy"));
 }
 public static string Transform(string text,string op){
  switch(op){
   case "upper":return text.ToUpperInvariant();
   case "lower":return text.ToLowerInvariant();
   case "trim":return text.Trim();
   case "single":return Regex.Replace(text.Trim(),@"\s+"," ");
   case "unique":return string.Join(Environment.NewLine,Regex.Split(text,@"\r\n|\r|\n").Distinct());
   default:return text;
  }
 }
}
