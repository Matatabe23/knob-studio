using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

// Public GitHub API only. The downloaded program is never launched or installed here.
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
 public static string Download(Version current,string root){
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
   if(Matches(target,asset))return folder;
   throw new InvalidDataException();
  }
  string temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".part");
  try{
   using(var output=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
    Fetch("https://github.com/"+Repo+"/releases/download/"+release.tag_name+"/"+FileName,output,asset.size);
   if(!Matches(temp,asset))throw new InvalidDataException();
   File.Move(temp,target);
   return folder;
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
