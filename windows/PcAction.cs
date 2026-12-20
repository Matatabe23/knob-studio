using System;
using System.IO;
using System.Net;
using System.Text;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using Microsoft.Win32;

public class PcAction {
 public string Kind="",Title="",Target="",Args="",Method="GET",Headers="",Body="",Field="";
 public string Pack(){return new JavaScriptSerializer().Serialize(this);}
 public static PcAction Parse(string s){return new JavaScriptSerializer{MaxJsonLength=80000,RecursionLimit=10}.Deserialize<PcAction>(s);}
 public static string[] Methods={"GET","POST","PUT","PATCH","DELETE"};
 public static bool Installed(){
  using(var k=Registry.ClassesRoot.OpenSubKey(@"happ\shell\open\command"))return k!=null && (k.GetValue("") as string??"").IndexOf("Happ.exe",StringComparison.OrdinalIgnoreCase)>=0;
 }
 static string Short(string s){return s.Length>2048?s.Substring(0,2048)+"…":s;}
 static Uri Address(string s){
  Uri url;
  if(!Uri.TryCreate(s,UriKind.Absolute,out url)||(url.Scheme!="https"&&url.Scheme!="http")||url.UserInfo.Length!=0||url.Fragment.Length>0)throw new FormatException("URL");
  return url;
 }
 static void RequestHeaders(HttpWebRequest req,string headers){
  foreach(string raw in headers.Split('\n')){
   string line=raw.Trim();if(line.Length==0)continue;
   int n=line.IndexOf(':');if(n<=0)throw new FormatException("Header");
   string key=line.Substring(0,n).Trim(),v=line.Substring(n+1).Trim();
   if(key.Equals("Content-Type",StringComparison.OrdinalIgnoreCase))req.ContentType=v;
   else if(key.Equals("Accept",StringComparison.OrdinalIgnoreCase))req.Accept=v;
   else req.Headers.Add(key,v);
  }
 }
 public void Validate(){
  if(string.IsNullOrWhiteSpace(Title)||Title.Length>36||Title.Any(char.IsControl)||Target.Length>2048||Args.Length>4000||Body.Length>16000||Headers.Length>4000||Field.Length>256)throw new FormatException("Input");
  if(Tools.Custom(Kind)){Tools.Validate(this);return;}
  if(Kind=="click"){
   int ms;if(!new[]{"left","right","middle"}.Contains(Target)||!int.TryParse(Args,out ms)||ms<20||ms>60000)throw new FormatException("Interval");
  }else if(Kind=="happ"){
   if(!new[]{"toggle","connect","disconnect"}.Contains(Target))throw new FormatException("Happ");
  }else if(Kind=="app"){
   if(!Path.IsPathRooted(Target)||Target.StartsWith("\\")||Target.StartsWith("/")||Target.Length<4||Target[1]!=':'||Target[2]!='\\'||!new[]{".exe",".ps1"}.Contains(Path.GetExtension(Target).ToLowerInvariant())||Target.Any(char.IsControl)||Target.Contains("\""))throw new FormatException("EXE / PS1");
  }else if(Kind=="api"){
   if(!Methods.Contains(Method))throw new FormatException("HTTP");
   RequestHeaders((HttpWebRequest)WebRequest.Create(Address(Target)),Headers);
  }else if(Kind=="flow")Flow(false,false);
  else throw new FormatException("Action");
 }
 static string Value(string json,string path){
  if(string.IsNullOrWhiteSpace(path)||path=="$")return json.Trim();
  var js=new JavaScriptSerializer{MaxJsonLength=262144,RecursionLimit=40};
  object obj=js.DeserializeObject(json);
  foreach(var k in path.Trim().TrimStart('$','.').Split('.')){
   var dict=obj as IDictionary<string,object>;var list=obj as object[];int i;
   if(dict!=null && dict.ContainsKey(k))obj=dict[k];
   else if(list!=null&&int.TryParse(k,out i)&&i>=0&&i<list.Length)obj=list[i];
   else throw new InvalidDataException("JSON");
  }
  return obj is string?(string)obj:js.Serialize(obj);
 }
 static string Http(string method,string uri,string headers,string data,out int status){
  var req=(HttpWebRequest)WebRequest.Create(Address(uri));req.Method=method;
  req.AllowAutoRedirect=false;req.Timeout=8500;req.ReadWriteTimeout=8500;req.KeepAlive=false;
  req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
  req.ContentType="application/json; charset=utf-8";req.Accept="application/json, */*";
  RequestHeaders(req,headers);
  if(method!="GET"){
   var bytes=Encoding.UTF8.GetBytes(data);req.ContentLength=bytes.Length;
   if(bytes.Length!=0)using(var stream=req.GetRequestStream())stream.Write(bytes,0,bytes.Length);
  }
  try{
   using(var response=(HttpWebResponse)req.GetResponse()){
    status=(int)response.StatusCode;
    if(status<200||status>299)throw new ApplicationException("HTTP "+status);
    using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
     char[] chunk=new char[4096];var buf=new StringBuilder();int n;
     while((n=reader.Read(chunk,0,chunk.Length))>0){if(buf.Length+n>262144)throw new InvalidDataException("256 KB");buf.Append(chunk,0,n);}
     return buf.ToString();
    }
   }
  }catch(WebException e){
   using(var resp=e.Response as HttpWebResponse){if(resp!=null)throw new ApplicationException("HTTP "+(int)resp.StatusCode);}
   throw;
  }
 }
 static string Happ(string op,bool en){
  if(!Installed())throw new FileNotFoundException("Happ");
  using(var proc=Process.Start(new ProcessStartInfo("happ://"+op){UseShellExecute=true})){}
  return en?"Command sent to Happ":"Команда отправлена в Happ";
 }
 string Flow(bool execute,bool en){
  bool inside=false,active=true,seenElse=false,hadRequest=false;
  int row=0,steps=0,status=0;string json="",result="";Uri first=null;
  foreach(string raw in Body.Split('\n')){
   row++;string line=raw.Trim();if(line.Length==0||line.StartsWith("#"))continue;
   var tokens=line.Split(new[]{' '},2);string op=tokens[0].ToUpperInvariant();string arg=tokens.Length<2?"":tokens[1].Trim();
   try{
    if(++steps>30)throw new FormatException();
    if(Methods.Contains(op)){
     string[] request=arg.Split(new[]{' '},2);var url=Address(request[0]);
     if(first==null)first=url;
     if(!string.IsNullOrWhiteSpace(Headers)&&first.GetLeftPart(UriPartial.Authority)!=url.GetLeftPart(UriPartial.Authority))throw new FormatException();
     if(!execute)RequestHeaders((HttpWebRequest)WebRequest.Create(url),Headers);
     if(op=="GET"&&request.Length>1)throw new FormatException();
     if(active&&execute){
      json=Http(op,request[0],Headers,request.Length==1?"":request[1],out status);
      result="HTTP "+status;
     }
     if(!inside)hadRequest=true;
    }else if(op=="IF"){
     var test=arg.Split(new[]{'='},2);
     if(inside||!hadRequest||test.Length!=2||test[0].Trim()=="")throw new FormatException();
     inside=true;seenElse=false;
     active=!execute||Value(json,test[0].Trim()).Equals(test[1].Trim(),StringComparison.OrdinalIgnoreCase);
    }else if(op=="ELSE"&&arg.Length==0&&inside&&!seenElse){active=!active;seenElse=true;}
    else if(op=="END"&&arg.Length==0&&inside){inside=false;active=true;}
    else if(op=="SHOW"&&arg.Length>0){if(active&&execute)result=arg.StartsWith("$.")?Value(json,arg):arg;}
    else if(op=="HAPP"&&new[]{"toggle","connect","disconnect"}.Contains(arg)){if(active&&execute)result=Happ(arg,en);}
    else throw new FormatException();
   }catch(FormatException){throw new FormatException("№ "+row);}
  }
  if(inside||steps==0)throw new FormatException("END / № "+row);
  return Short(result);
 }
 public string Run(bool en){
  Validate();
  if(Tools.Custom(Kind)||Kind=="click")throw new InvalidOperationException();
  if(Kind=="happ")return Happ(Target,en);
  if(Kind=="app"){
   if(!File.Exists(Target))throw new FileNotFoundException("EXE / PS1");
   bool script=Target.EndsWith(".ps1",StringComparison.OrdinalIgnoreCase);
   string file=script?Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"):Target;
   var start=new ProcessStartInfo(file,script?"-NoProfile -File \""+Target+"\" "+Args:Args){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Target)};
   using(var proc=Process.Start(start)){}
   return en?"Process started":"Программа запущена";
  }
  if(Kind=="flow")return Flow(true,en);
  int code;string response=Http(Method,Target,Headers,Body,out code);
  return "HTTP "+code+"  "+Short(Value(response,Field));
 }
}
