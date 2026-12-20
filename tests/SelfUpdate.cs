using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

#if NEXT
[assembly:AssemblyVersion("2.7.0.0")]
#else
[assembly:AssemblyVersion("2.6.0.0")]
#endif
class SelfUpdate {
 static int Main(string[] args){
#if NEXT
  if(File.Exists("refuse"))return 1;
  if(!Updater.CompleteRestart(args))return 2;
  File.WriteAllText("restarted",Assembly.GetExecutingAssembly().Location);
  return 0;
#else
  string path=Path.GetFullPath("KnobStudio.exe");
  var asset=new Updater.Asset{size=new FileInfo(path).Length};
  using(var sha=SHA256.Create())asset.digest="sha256:"+BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();
  var next=new Updater.Package(path,"v2.7.0",asset);
  if(args.Length>0&&args[0]=="corrupt")asset.digest="sha256:"+new string('0',64);
  try{next.Install();return args.Length==0?0:3;}
  catch(IOException e){if(args.Length==0)Console.WriteLine(e);return args.Length==1&&args[0]=="reject"?0:4;}
  catch(InvalidDataException e){if(args.Length==0)Console.WriteLine(e);return args.Length==1&&args[0]=="corrupt"?0:5;}
#endif
 }
}
