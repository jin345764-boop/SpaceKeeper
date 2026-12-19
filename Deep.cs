using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;

partial class Review {
 public string title,path,tip;
 public long bytes;
 public bool partial;
 public List<Entry> rows=new List<Entry>();
 public Review(string t,string p,string help){title=t;path=p;tip=help;}
 public class Entry {
  public string file,label;
  public DateTime date;
  public long bytes;
  public bool enabled;
 }
 public static Review[] All(){
  var u=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  var r=Machine.Roaming+"\\";
  var j=Machine.Local+@"\JianyingPro\";
  var known=new[]{
   new Review("WPS 历史备份",r+@"Kingsoft\office6\backup","关闭 WPS 后再选旧版本。移除后可能无法恢复对应版本，请先确认原件已保存。"),
   new Review("Windows 休眠",Machine.Hibernate,"关闭休眠也会停用快速启动和混合睡眠。建议保留。恢复时在管理员终端运行 powercfg /h on。"),

   new Review("飞书用户数据",r+@"LarkShell\aha\users","包含账号和本地数据。请在飞书设置中管理存储空间，避免整目录删除。"),
   new Review("Cap 录屏",r+@"so.cap.desktop\recordings","每项是完整录屏工程，可能包含唯一原片。先导出并验证，再退出 Cap 选择旧录屏。"),
   new Review("剪映应用程序",j+"Apps","版本目录可能仍在使用。请通过剪映或 Windows 已安装的应用管理版本。"),
   new Review("WPS 插件",r+@"Kingsoft\wps\addons","移除插件可能影响功能。请在 WPS 内管理插件。"),
   new Review("剪映缓存",j+@"User Data\Cache","可能包含 AI 素材和草稿数据。请用剪映内置清理功能并保留工程素材。"),
   new Review("Codex 会话",u+@"\.codex\sessions","包含历史会话，建议保留。请在 Codex 内管理会话。"),
   new Review("其他大文件","","只选确认不再需要的文件。视频可能是工程原片，压缩包可能是唯一备份。双击定位，灰色项仅查看。")
  };
  return known;
 }
 public static List<Review> Installed(){
  var items=All().Where(a=>a.path!=""&&(Directory.Exists(a.path)||File.Exists(a.path))).ToList();
  var docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
  if(!string.IsNullOrEmpty(docs)){
   var projects=Disk.Children(docs).SelectMany(d=>Disk.Children(d.FullName));
   foreach(var dir in projects){
    string src=dir.FullName+@"\src-tauri";
    if(File.Exists(src+@"\Cargo.toml")&&Disk.Safe(src+@"\target"))
     items.Add(new Review("Rust 编译文件",src+@"\target","退出构建后再清理。下次构建会变慢，保留源码与安装包。"));
   }
  }
  foreach(var dir in new[]{Machine.Local,Machine.Roaming}.Distinct(StringComparer.OrdinalIgnoreCase))
   if(Disk.Safe(dir))items.Add(new Review("应用占用 · "+Path.GetFileName(dir),dir,"只读概览，可能与专项统计重叠。请在对应应用内清理，勿删除整个目录。"));
  items.Add(All().Last());
  return items;
 }
 static readonly string[] parts={"deps","build","incremental",".fingerprint"};
 public bool Allowed(string p){
  if(path=="")return File.Exists(p)&&LargeKind(p)!=null;
  var rel=p.Substring(path.Length+1);
  if(!p.StartsWith(path+"\\",StringComparison.OrdinalIgnoreCase)||Path.GetFullPath(p)!=p)return false;
  if(title=="Rust 编译文件"){
   var names=rel.Split('\\');
   return names.Length==2&&(names[0]=="debug"||names[0]=="release")&&parts.Contains(names[1])&&Directory.Exists(p);
  }
  if(rel.Contains("\\"))return false;
  if(title=="Cap 录屏")return rel.EndsWith(".cap",StringComparison.OrdinalIgnoreCase)&&Directory.Exists(p);
  return title=="WPS 历史备份"&&File.Exists(p)&&System.Text.RegularExpressions.Regex.IsMatch(rel,@"\.[a-fA-F0-9]{32}\.\d{17}\.\w+$");
 }
 public static long Measure(FileSystemInfo f){
  if((f.Attributes&(Disk.avoid|FileAttributes.System))!=0)throw new IOException();
  if(f is FileInfo)return ((FileInfo)f).Length;
  return ((DirectoryInfo)f).EnumerateFileSystemInfos().Sum(x=>Measure(x));
 }
 void Add(FileSystemInfo f){
  try{
   if((f.Attributes&Disk.avoid)!=0){partial=true;return;}
   bool ok=Allowed(f.FullName);
   long n;
   if(ok)n=Measure(f);
   else if(f is FileInfo)n=((FileInfo)f).Length;
   else{
    var disk=new Disk();n=disk.Walk(f.FullName,false).bytes;
    if(disk.skipped>0)partial=true;
   }
   bytes+=n;
   rows.Add(new Entry{file=f.FullName,label=f.FullName.Substring(path.Length+1),date=f.LastWriteTimeUtc,bytes=n,enabled=ok});
  }catch(IOException){partial=true;}catch(UnauthorizedAccessException){partial=true;}
 }
 void AddLark(FileSystemInfo f,int depth){
  if(!(f is DirectoryInfo)||depth>=3||
     (depth==1&&!f.Name.StartsWith("profile_")&&f.Name!="PartitionsV2")||
     (depth==2&&f.Name!="Service Worker")){Add(f);return;}
  try{
   if((f.Attributes&Disk.avoid)!=0){partial=true;return;}
   foreach(var child in ((DirectoryInfo)f).EnumerateFileSystemInfos())AddLark(child,depth+1);
  }catch(IOException){partial=true;}catch(UnauthorizedAccessException){partial=true;}
 }
 public string Advice(Entry x){
  if(title=="飞书用户数据"){
   if(x.label.EndsWith(@"\Service Worker\CacheStorage"))return "应用内清理｜飞书网页缓存可能含离线内容。先确认已同步，再用飞书设置里的清理功能，不要手删。";
   if(x.label.EndsWith(@"\PartitionsV2\preview-file"))return "应用内清理｜疑似文件预览数据。先确认原文件可打开，再用飞书管理存储。";
   return "保留｜飞书账号、本地存储或运行组件。手删可能丢失设置、登录状态或未同步的数据。";
  }
  if(title=="剪映应用程序")return "保留｜剪映安装目录。删掉 DLL、Qt、cef 或资源可能导致无法启动。版本号不能证明已停用。";
  if(title=="剪映缓存"||title=="WPS 插件")return "应用内管理｜"+tip;
  if(!x.enabled)return "保留｜无法确认可删除。"+(path==""?"文档和原片可先备份，再考虑迁移。":tip);
  if(path=="")return "核对后再删｜"+LargeKind(x.file);
  if(title=="Rust 编译文件")return "可重建｜"+tip;
  return "核对后再删｜"+tip;
 }
 public void Scan(){
  if(path==""){ScanLarge();return;}
  try{
   if(path==Machine.Hibernate){var h=new FileInfo(path);if(h.Exists)bytes=h.Length;return;}
   if(!Disk.Safe(path)){partial=true;return;}
   foreach(var f in new DirectoryInfo(path).EnumerateFileSystemInfos()){
    if(title.StartsWith("应用占用")&&!(f is DirectoryInfo))continue;
    if(title=="Rust 编译文件"&&(f.Name=="debug"||f.Name=="release")&&Disk.Safe(f.FullName)){
     foreach(var sub in ((DirectoryInfo)f).EnumerateFileSystemInfos())Add(sub);
    }else if(title=="飞书用户数据")AddLark(f,0);
    else Add(f);
   }
   rows=rows.OrderByDescending(x=>x.enabled).ThenByDescending(x=>x.bytes).ToList();
  }catch(IOException){partial=true;}catch(UnauthorizedAccessException){partial=true;}
 }
 public bool Recycle(Entry x){
  if(!rows.Contains(x)||!x.enabled||!Allowed(x.file)||!Disk.Safe(Path.GetDirectoryName(x.file)))return false;
  FileSystemInfo f=Directory.Exists(x.file)?(FileSystemInfo)new DirectoryInfo(x.file):new FileInfo(x.file);
  if(f.LastWriteTimeUtc!=x.date||Measure(f)!=x.bytes)return false;
  if(f is DirectoryInfo)FileSystem.DeleteDirectory(x.file,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);
  else FileSystem.DeleteFile(x.file,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);
  return !File.Exists(x.file)&&!Directory.Exists(x.file);
 }
}
partial class Cleaner {
 TabPage deep=new TabPage("  深度清理  "){BackColor=Color.White};
 ListView types=new ListView(),detail=new ListView{CheckBoxes=true,ShowItemToolTips=true};
 Label info=new Label(),hint=new Label(),summary=new Label();
 Button refresh=new Button(),openItem=new Button(),apply=new Button();
 Review active;
 void SetupDeep(){
  Put(deep,refresh,"重新扫描",16,12,128,39).Click+=async delegate{await Inspect();};
  Put(deep,info,"自动扫描本机应用和个人目录中 100 MB 以上的大文件。切换分类会取消勾选。",155,12,755,39);
  tabs.SelectedIndexChanged+=async delegate{if(tabs.SelectedTab==deep&&!busy&&active==null)await Inspect();};
  Put(deep,types,"",16,68,302,348);Table(types,166);
  Put(deep,detail,"",330,68,580,348);Table(detail,219);detail.Columns.Add("处理建议",111);detail.Columns.Add("修改时间",115);
  types.SelectedIndexChanged+=delegate{if(types.SelectedItems.Count>0)DisplayReview((Review)types.SelectedItems[0].Tag);};
  detail.ItemCheck+=(s,e)=>{if(!((Review.Entry)detail.Items[e.Index].Tag).enabled)e.NewValue=CheckState.Unchecked;};
  detail.ItemChecked+=delegate{if(IsHandleCreated)BeginInvoke((Action)CountChecked);};
  Put(deep,hint,"灰色条目仅供查看。双击条目可在资源管理器中定位。",16,420,894,60);
  detail.SelectedIndexChanged+=delegate{
   if(active==null||detail.SelectedItems.Count==0)return;
   var x=(Review.Entry)detail.SelectedItems[0].Tag;
   hint.Text=active.Advice(x)+"\n"+x.file;
  };
  Put(deep,summary,"",16,481,480,44);
  Put(deep,openItem,"打开所在位置",513,481,156,44).Click+=delegate{LocateReview();};
  types.DoubleClick+=delegate{detail.SelectedIndices.Clear();LocateReview();};
  detail.DoubleClick+=delegate{LocateReview();};
  Put(deep,apply,"移入回收站",680,481,230,44).Click+=async delegate{await ConfirmReview();};
  apply.BackColor=Color.Teal;apply.Enabled=openItem.Enabled=false;
  Put(deep,new Label(),"只处理当前分类勾选的项目。请先退出相关程序。移入回收站后仍占空间，核对后再从回收站删除。",16,531,898,44);
 }
 void LocateReview(){
  if(active==null)return;
  string p=detail.SelectedItems.Count==0?active.path:((Review.Entry)detail.SelectedItems[0].Tag).file;
  if(Directory.Exists(p))Process.Start("explorer.exe","\""+p+"\"");
  else if(File.Exists(p))Process.Start("explorer.exe","/select,\""+p+"\"");
  else if(p=="")MessageBox.Show("先在右侧选中一个文件。");
  else MessageBox.Show("路径不可用，请重新扫描。");
 }
 void DisplayReview(Review a){
  active=a;hint.Text=a.tip+"\n"+(a.path==""?"单击查看完整路径，双击定位。":a.path);detail.BeginUpdate();detail.Items.Clear();
  foreach(var x in a.rows){
   string advice=a.Advice(x);
   string name=a.title=="飞书用户数据"?Path.GetFileName(x.file):x.label;
   var row=new ListViewItem(new[]{name,Item.Size(x.bytes),advice.Split('｜')[0],x.date.ToLocalTime().ToString("yyyy-MM-dd HH:mm")}){Tag=x,ToolTipText=advice+"\n"+x.file,UseItemStyleForSubItems=false};
   row.SubItems[2].ForeColor=advice.StartsWith("保留")?Color.Firebrick:advice.StartsWith("可重建")?Color.Teal:Color.SaddleBrown;
   if(!x.enabled)row.ForeColor=Color.DimGray;
   detail.Items.Add(row);
  }
  detail.EndUpdate();openItem.Enabled=true;CountChecked();
  if(detail.Items.Count>0&&(a.title=="飞书用户数据"||a.title=="剪映应用程序"))detail.Items[0].Selected=true;
 }
 Review.Entry[] CheckedRows(){
  return detail.CheckedItems.Cast<ListViewItem>().Select(i=>(Review.Entry)i.Tag).Where(x=>x.enabled).ToArray();
 }
 void CountChecked(){
  if(active==null)return;
  bool h=active.path==Machine.Hibernate;
  var chosen=CheckedRows();
  summary.Text=h?"系统管理  ·  "+Item.Size(active.bytes):active.rows.Any(x=>x.enabled)?
   "已选 "+chosen.Length+" 项    "+Item.Size(chosen.Sum(x=>x.bytes))+"    ·    灰色项受保护":"仅查看  ·  请按上方建议处理";
  apply.Text=h?"关闭休眠（管理员）":"移入回收站";
  apply.Enabled=h?active.bytes>0:chosen.Length>0;
 }
 async Task Inspect(string msg=""){
  string previous=active==null?"":active.path;
  deep.Enabled=false;home.Enabled=space.Enabled=movePage.Enabled=false;
  try{
   var data=await Task.Run(()=>Review.Installed());active=null;types.Items.Clear();detail.Items.Clear();hint.Text="正在检查个人目录和应用数据，请稍候。";summary.Text="";
   foreach(var a in data){
    info.Text="正在扫描    "+a.title;
    await Task.Run(()=>a.Scan());
    if(a.bytes==0&&a.path!="")continue;
    var name=a.title=="Rust 编译文件"?new DirectoryInfo(a.path).Parent.Parent.Name+" · 编译":a.title;
    types.Items.Add(new ListViewItem(new[]{name,(a.partial?"* ":"")+Item.Size(a.bytes)}){Tag=a});
   }
   var selected=types.Items.Cast<ListViewItem>().FirstOrDefault(x=>((Review)x.Tag).path==previous)??types.Items[types.Items.Count-1];
   selected.Selected=true;selected.EnsureVisible();
   DisplayReview((Review)selected.Tag);
   info.Text=msg+" 本机个人文件 ≥100 MB    * 统计不完整    切换分类会清空勾选";
   metrics.Invalidate();
  }catch(Exception e){info.Text="扫描中断："+e.Message;}
  finally{deep.Enabled=home.Enabled=space.Enabled=movePage.Enabled=true;}
 }
 async Task ConfirmReview(){
  var a=active;var chosen=CheckedRows();
  bool h=a.path==Machine.Hibernate;
  if(!h&&chosen.Length==0)return;
  string prompt=h?"确认关闭 Windows 休眠？\n"+a.tip:
   a.title+"   "+chosen.Length+" 项   "+Item.Size(chosen.Sum(x=>x.bytes))+"\n"+a.tip+
   "\n\n"+string.Join("\n",chosen.Take(6).Select(x=>x.label))+(chosen.Length>6?"\n…":"")+
   "\n\n确认移入回收站？若系统提示永久删除，请取消。";
  if(MessageBox.Show(this,prompt,"确认操作",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  tabs.Enabled=false;
  string msg="";
  try{
   if(h){
    using(var proc=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"powercfg.exe"),"/hibernate off"){Verb="runas",UseShellExecute=true})){
     await Task.Run(()=>proc.WaitForExit());msg=proc.ExitCode==0?"已关闭休眠。":"休眠设置未更改。";
    }
   }else{
    int done=0;
    await Task.Run(()=>{
     foreach(var x in chosen){
      try{if(a.Recycle(x))done++;}
      catch(OperationCanceledException){break;}
      catch(IOException){}catch(UnauthorizedAccessException){}
     }
    });
    msg="已处理 "+done+" 项，未处理 "+(chosen.Length-done)+" 项。";
   }
  }catch(Exception ex){MessageBox.Show("操作中断："+ex.Message);}
  finally{tabs.Enabled=true;}
  await Inspect(msg);
 }
}

