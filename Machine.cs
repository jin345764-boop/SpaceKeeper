using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

static class Machine {
 public static readonly string SystemRoot=Path.GetPathRoot(Environment.SystemDirectory);
 public static readonly string Hibernate=SystemRoot+"hiberfil.sys";
 public static readonly string User=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
 public static readonly string Roaming=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
 public static readonly string Local=LocalPath();
 static string LocalPath(){
  var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  var standard=Path.Combine(User,@"AppData\Local");
  return string.IsNullOrEmpty(local)||local.StartsWith(standard+"\\",StringComparison.OrdinalIgnoreCase)?standard:local;
 }
 public static string[] Roots(){
  return DriveInfo.GetDrives().Where(d=>{
   try{return d.DriveType==DriveType.Fixed&&d.IsReady&&d.TotalSize>0;}
   catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
  }).Select(d=>d.Name).OrderByDescending(p=>p==SystemRoot).ToArray();
 }
 public static List<string[]> Discover(string local,string roaming,string[] roots){
  var found=new List<string[]>();
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  Action<string,IEnumerable<string>> add=(name,paths)=>{
   var list=paths.Where(p=>Directory.Exists(p)&&Disk.Safe(p)&&seen.Add(p)).ToList();
   if(list.Count>0){list.Insert(0,name);found.Add(list.ToArray());}
  };
  add("npm 下载缓存",new[]{local+@"\npm-cache\_cacache"});
  add("pip 下载缓存",new[]{local+@"\pip\Cache\http-v2",local+@"\pip\Cache\http"});
  foreach(var p in Disk.Children(local+@"\Mozilla\Firefox\Profiles"))
   add("Firefox · "+p.Name,new[]{p.FullName+@"\cache2\entries"});
  var suffixes=new[]{@"\Cache\Cache_Data",@"\Code Cache\js",@"\Code Cache\wasm",@"\GPUCache"};
  Action<string,IEnumerable<string>> browser=(name,profiles)=>add(name,profiles.SelectMany(p=>suffixes.Select(s=>p+s)));
  browser("飞书",Disk.Children(roaming+@"\LarkShell\aha\users").SelectMany(u=>Disk.Children(u.FullName)).Where(d=>d.Name.StartsWith("profile_")).Select(d=>d.FullName));
  foreach(string root in roots)
   browser("比特浏览器 · "+root.Substring(0,2),Disk.Children(root+"bitbrowser-cache").Select(d=>d.FullName+@"\Default"));
  foreach(var parent in new[]{local,roaming}){
   foreach(var app in Disk.Children(parent)){
    string path=app.FullName;
    if(File.Exists(path+@"\Preferences")&&Directory.Exists(path+@"\Local Storage"))
     browser(app.Name,new[]{path});
    foreach(var folder in Disk.Children(path)){
     var data=folder.Name=="User Data"?folder.FullName:folder.FullName+@"\User Data";
     if(!File.Exists(data+@"\Local State"))continue;
     browser(folder.Name=="User Data"?app.Name:folder.Name,Disk.Children(data)
      .Where(d=>d.Name=="Default"||d.Name.StartsWith("Profile ")).Select(d=>d.FullName));
    }
   }
  }
  return found;
 }
}
partial class Cleaner {
 ComboBox volume=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
 string[] roots=new string[0];
 void RefreshVolumes(){
  string old=volume.SelectedItem as string;
  roots=Machine.Roots();
  if(volume.Items.Cast<string>().SequenceEqual(roots)){metrics.Invalidate();return;}
  volume.Items.Clear();volume.Items.AddRange(roots);
  if(roots.Length>0)volume.SelectedIndex=Math.Max(0,Array.IndexOf(roots,old));
  metrics.Invalidate();
 }
}
