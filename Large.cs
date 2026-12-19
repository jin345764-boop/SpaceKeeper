using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

partial class Review {
 static readonly HashSet<string> exclude=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
  "AppData","Program Files","Program Files (x86)","Windows","WindowsApps","ProgramData","Recovery",
  "360RecycleBin","bitbrowser-cache","Codex-MovedData","WeChat Files","xwechat_files","KingsoftData",
  "Androidstudio","jianyingPro","剪映工程","JianyingPro Drafts","JianyingPro Materials","软件",
  "node_modules","target","venv","miniconda3","site-packages","OneDrive","Codex","ChatGPT"
 };
 public static string LargeKind(string p){
  switch(Path.GetExtension(p).ToLowerInvariant()){
   case ".msi":case ".msix":case ".iso":return "安装包或镜像，确认不再需要重装或挂载后再移除";
   case ".exe":
    var n=Path.GetFileName(p).ToLowerInvariant();
    if(n.Contains("setup")||n.Contains("installer"))return "疑似安装包，请确认不是正在使用的程序";
    return null;
   case ".zip":case ".rar":case ".7z":case ".tar":case ".gz":return "压缩包，先确认已解压且不是唯一备份";
   case ".mov":case ".mp4":case ".avi":case ".mkv":case ".webm":case ".m4v":case ".wav":case ".mp3":
    return "影音文件，请确认没有被剪辑工程引用，移除原片会导致素材离线";
   default:return null;
  }
 }
 public void ScanLarge(){
  var u=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  Search(new DirectoryInfo(u),true);
  foreach(string root in Machine.Roots())
   if(root!=Machine.SystemRoot)Search(new DirectoryInfo(root),true);
  rows=rows.OrderByDescending(x=>x.bytes).ToList();
 }
 public void Search(DirectoryInfo dir,bool root){
  try{
   if(!root&&(dir.FullName.Equals(Machine.User,StringComparison.OrdinalIgnoreCase)||dir.Name.Equals("Users",StringComparison.OrdinalIgnoreCase)))return;
   if(!root&&(dir.Name.StartsWith(".")||exclude.Contains(dir.Name)||dir.Name.StartsWith("OneDrive",StringComparison.OrdinalIgnoreCase)||
    (dir.Attributes&(Disk.avoid|FileAttributes.Hidden|FileAttributes.System))!=0))return;
   if(root&&!Disk.Safe(dir.FullName)){partial=true;return;}
   if(!root&&(Directory.Exists(Path.Combine(dir.FullName,".git"))||File.Exists(Path.Combine(dir.FullName,"draft_content.json"))))return;
   foreach(var f in dir.EnumerateFileSystemInfos()){
    try{
     if(f is DirectoryInfo){Search((DirectoryInfo)f,false);continue;}
     if((f.Attributes&(Disk.avoid|FileAttributes.Hidden|FileAttributes.System))!=0)continue;
     var n=((FileInfo)f).Length;
     if(n<100L*1024*1024)continue;
     var kind=LargeKind(f.FullName);
     rows.Add(new Entry{file=f.FullName,label=f.FullName.Substring(0,2)+"  "+f.Name,bytes=n,date=f.LastWriteTimeUtc,enabled=kind!=null});
     bytes+=n;
    }catch(IOException){partial=true;}catch(UnauthorizedAccessException){partial=true;}
   }
  }catch(IOException){partial=true;}catch(UnauthorizedAccessException){partial=true;}
 }
}
