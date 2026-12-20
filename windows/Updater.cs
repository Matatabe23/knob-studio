using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Keep the trusted GitHub digest in memory between discovery and the explicit install click.
static class Updater {
 const string Repo="Matatabe23/knob-studio";
 const string FileName="KnobStudio.exe";
 public class Release {
  public string tag_name {get;set;}
  public bool prerelease {get;set;}
  public bool draft {get;set;}
  public Asset[] assets {get;set;}
 }
 public class Asset {
  public string name {get;set;}
  public string digest {get;set;}
  public long size {get;set;}
 }
 public static Asset Select(Release release,Version current){
  if(release==null||release.prerelease||release.draft||
     !Regex.IsMatch(release.tag_name??"", @"\Av[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z")||
     new Version(release.tag_name.Substring(1))<=current||release.assets==null)return null;
  return release.assets.FirstOrDefault(x=>x.name==FileName&&x.size>0&&x.size<=268435456&&
    Regex.IsMatch(x.digest??"", @"\Asha256:[a-f0-9]{64}\z"));
 }
 static void Fetch(string url,Stream output,long limit){
  for(int n=0;n<5;n++){
   Uri uri=new Uri(url);
   if(uri.Scheme!="https"||!uri.IsDefaultPort||!(uri.Host=="api.github.com"||uri.Host=="github.com"||
     uri.Host=="release-assets.githubusercontent.com"||uri.Host=="objects.githubusercontent.com"))
    throw new InvalidDataException();
   var request=(HttpWebRequest)WebRequest.Create(uri);
   request.UserAgent="KnobStudio-Updater";request.Timeout=15000;request.ReadWriteTimeout=20000;
   request.AllowAutoRedirect=false;
   using(var response=(HttpWebResponse)request.GetResponse()){
    if((int)response.StatusCode>=300&&(int)response.StatusCode<400){
     url=new Uri(uri,response.Headers["Location"]).AbsoluteUri;
     continue;
    }
    if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>limit)throw new InvalidDataException();
    using(var input=response.GetResponseStream()){
     byte[] block=new byte[65536];int count;
     while((count=input.Read(block,0,block.Length))>0){
      limit-=count;if(limit<0)throw new InvalidDataException();
      output.Write(block,0,count);
     }
    }
    return;
   }
  }
  throw new InvalidDataException();
 }
 public static bool Matches(string path,Asset asset){
  using(var stream=File.OpenRead(path))
  using(var hash=SHA256.Create()){
   return stream.Length==asset.size&&asset.digest=="sha256:"+BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
  }
 }
 public sealed class Package {
  public readonly string FilePath,VersionText;
  readonly Asset asset;
  public Package(string path,string tag,Asset expected){
   FilePath=path;VersionText=tag.Substring(1);asset=expected;
  }
  public void Install(){
   string live=Assembly.GetExecutingAssembly().Location;
   string nonce=Guid.NewGuid().ToString("N");
   string staged=live+"."+nonce+".part",backup=live+"."+nonce+".old";
   if(new Version(VersionText)<=Assembly.GetExecutingAssembly().GetName().Version||
      (File.GetAttributes(live)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
   // Stage on the destination volume so File.Replace can perform one atomic swap.
   File.Copy(FilePath,staged,false);
   try{
    if(!Matches(staged,asset))throw new InvalidDataException();
    var next=AssemblyName.GetAssemblyName(staged);
    if(next.Name!="KnobStudio"||next.Version.ToString(3)!=VersionText)throw new InvalidDataException();
    using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,EventName(nonce,"ready")))
    using(var commit=new EventWaitHandle(false,EventResetMode.ManualReset,EventName(nonce,"commit"))){
     File.Replace(staged,live,backup);
     try{
      using(var locked=new FileStream(live,FileMode.Open,FileAccess.Read,FileShare.Read)){
       if(!Matches(live,asset))throw new InvalidDataException();
       string arguments="--updated "+Process.GetCurrentProcess().Id+" "+nonce;
       var start=new ProcessStartInfo(live,arguments){
        UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(live)
       };
       using(var process=Process.Start(start)){
        if(process==null)throw new IOException();
        var wait=Stopwatch.StartNew();
        while(!ready.WaitOne(100))if(process.HasExited||wait.ElapsedMilliseconds>=12000)throw new IOException();
        if(process.HasExited)throw new IOException();
        commit.Set();
       }
      }
     }catch{
      // Windows cannot use the running image as ReplaceFile's replacement.
      // Rename it back without opening the mapped backup for write access.
      File.Move(live,staged);
      try{File.Move(backup,live);}
      catch{if(!File.Exists(live))File.Move(staged,live);throw;}
      throw;
     }
    }
   }finally{
    try{if(File.Exists(staged))File.Delete(staged);}catch(IOException){}
   }
  }
 }
 static string EventName(string nonce,string phase){return @"Local\KnobStudio.Update."+nonce+"."+phase;}
 // Only a new process started by this installer participates. No external paths are accepted.
 public static bool CompleteRestart(string[] args){
  int pid;
  if(args.Length!=3||args[0]!="--updated"||!int.TryParse(args[1],out pid)||
     !Regex.IsMatch(args[2],@"\A[a-f0-9]{32}\z"))return false;
  try{
   using(var parent=Process.GetProcessById(pid))
   using(var ready=EventWaitHandle.OpenExisting(EventName(args[2],"ready")))
   using(var commit=EventWaitHandle.OpenExisting(EventName(args[2],"commit"))){
    ready.Set();
    if(!commit.WaitOne(18000)||!parent.WaitForExit(30000))return false;
   }
  }catch{return false;}
  string previous=Assembly.GetExecutingAssembly().Location+"."+args[2]+".old";
  try{File.Delete(previous);}catch(IOException){}catch(UnauthorizedAccessException){}
  return true;
 }
 public static Package Download(Version current,string root){
  Release release;
  using(var json=new MemoryStream()){
   Fetch("https://api.github.com/repos/"+Repo+"/releases/latest",json,1048576);
   release=new JavaScriptSerializer().Deserialize<Release>(Encoding.UTF8.GetString(json.ToArray()));
  }
  var asset=Select(release,current);
  if(asset==null)return null;
  string folder=Path.Combine(root,"Knob Studio",release.tag_name);
  Directory.CreateDirectory(folder);
  string target=Path.Combine(folder,FileName);
  if(File.Exists(target)){
   if(Matches(target,asset))return new Package(target,release.tag_name,asset);
   throw new InvalidDataException();
  }
  string temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".part");
  try{
   using(var output=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    Fetch("https://github.com/"+Repo+"/releases/download/"+release.tag_name+"/"+FileName,output,asset.size);
   if(!Matches(temp,asset))throw new InvalidDataException();
   File.Move(temp,target);
   return new Package(target,release.tag_name,asset);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
