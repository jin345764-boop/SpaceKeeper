using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Security.Cryptography;

partial class Review {
 public static bool Personal(string p){
  string u=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)+"\\";
  if(!p.StartsWith(u,StringComparison.OrdinalIgnoreCase)&&!Machine.Roots().Any(root=>root!=Machine.SystemRoot&&p.StartsWith(root,StringComparison.OrdinalIgnoreCase)))return false;
  if(!Disk.Safe(Path.GetDirectoryName(p)))return false;
  for(var d=new DirectoryInfo(Path.GetDirectoryName(p));d.Parent!=null;d=d.Parent)
   if(exclude.Contains(d.Name)||d.Name.StartsWith(".")||d.Name.StartsWith("OneDrive",StringComparison.OrdinalIgnoreCase)||
    Directory.Exists(Path.Combine(d.FullName,".git"))||File.Exists(Path.Combine(d.FullName,"draft_content.json")))return false;
  if((File.GetAttributes(p)&(Disk.avoid|FileAttributes.Hidden|FileAttributes.System|FileAttributes.Encrypted|FileAttributes.ReadOnly))!=0)return false;
  return LargeKind(p)!=null||".pdf .doc .docx .xls .xlsx .ppt .pptx .wps .txt .csv .jpg .jpeg .png .webp .heic .raw .psd .gif .flac .mkv .avi .m4a".Split(' ').Contains(Path.GetExtension(p).ToLowerInvariant());
 }
 public static void CopyVerified(string src,string dst){
  var origin=new FileInfo(src);
  var stamp=origin.LastWriteTimeUtc;
  using(var input=File.OpenRead(src)){
   File.Copy(src,dst,false);
   using(var output=File.OpenRead(dst))
   using(var hash=SHA256.Create()){
    if(input.Length!=output.Length||!hash.ComputeHash(input).SequenceEqual(hash.ComputeHash(output)))
     throw new IOException("校验失败，已保留原件。");
   }
  }
  if(File.GetLastWriteTimeUtc(src)!=stamp)throw new IOException("文件已变化，保留原件。");
  File.Delete(src);
 }
}
partial class Cleaner {
 TabPage movePage=new TabPage("  文件迁移  "){BackColor=Color.White};
 ListBox sources=new ListBox{HorizontalScrollbar=true};
 Label folder=new Label(),moveState=new Label();
 Button startMove=new Button();
 string destination;
 bool moving;
 void SetupMove(){
  tabs.TabPages.Add(movePage);
  Put(movePage,new Label(),"迁移已有个人文件",24,12,390,44).Font=new Font(Font.FontFamily,14,FontStyle.Bold);
  Put(movePage,new Button(),"选择文件（可多选）",445,15,203,38).Click+=delegate{
   using(var dlg=new OpenFileDialog{Multiselect=true,Title="选择个人文档、照片、影音或安装包"}){
    if(dlg.ShowDialog(this)==DialogResult.OK)SetSources(dlg.FileNames);
   }
  };
  Put(movePage,new Button(),"导入选中的大文件",658,15,245,38).Click+=delegate{
   if(active==null||active.path!=""||(CheckedRows().Length==0&&detail.SelectedItems.Count==0)){MessageBox.Show("先到深度清理 → 其他大文件，勾选多项或单击一项。");return;}
   SetSources(CheckedRows().Length>0?CheckedRows().Select(x=>x.file).ToArray():new[]{((Review.Entry)detail.SelectedItems[0].Tag).file});
  };
  Put(movePage,sources,"",26,67,876,157);
  Put(movePage,new Button(),"选择目标文件夹",25,231,185,38).Click+=delegate{
   using(var dlg=new FolderBrowserDialog{Description="请选择其他本地磁盘上的个人文件夹",SelectedPath=destination??Machine.Roots().FirstOrDefault(v=>v!=Machine.SystemRoot)??Machine.User}){
    if(dlg.ShowDialog(this)==DialogResult.OK){destination=dlg.SelectedPath;folder.Text=destination;UpdateMove();}
   }
  };
  Put(movePage,folder,"请选择其他磁盘上的文件夹",223,231,675,38);
  Put(movePage,moveState,"支持个人文档、影音、图片、压缩包及安装包。每次选择会替换列表。",25,276,666,65);
  Put(movePage,startMove,"校验并迁移",705,288,196,43).Click+=async delegate{await Transfer();};
  startMove.Enabled=false;startMove.BackColor=Color.Teal;
  Put(movePage,new Label(),"迁移后请从新位置打开。旧快捷方式、剪映素材引用和最近使用记录可能失效。正在使用的工程请先另存。",25,344,885,52);
  Put(movePage,new Label(),"更改以后保存的位置",24,405,425,40).Font=new Font(Font.FontFamily,14,FontStyle.Bold);
  Put(movePage,new Button(),"Windows 默认保存位置",25,458,263,43).Click+=delegate{
   try{Process.Start("ms-settings:savelocations");}catch(Exception){MessageBox.Show("请打开设置 → 系统 → 存储 → 高级存储设置 → 保存新内容的地方。");}
  };
  Put(movePage,new Button(),"打开用户文件夹",302,458,203,43).Click+=delegate{Process.Start("explorer.exe","shell:UsersFilesFolder");};
  Put(movePage,new Label(),"桌面、下载、文档等可右键文件夹 → 属性 → 位置 → 移动，分别选用独立子文件夹。浏览器、剪映、WPS 等还需在各自设置内选择保存路径。Windows 默认设置不会搬走旧文件。",25,507,868,70);
  FormClosing+=(s,e)=>{if(moving)e.Cancel=true;};
 }
 void SetSources(string[] paths){
  sources.Items.Clear();sources.Items.AddRange(paths);UpdateMove();
 }
 void UpdateMove(){
  startMove.Enabled=false;
  if(sources.Items.Count==0)return;
  try{
   var paths=sources.Items.Cast<string>().ToArray();
   long n=paths.Sum(p=>new FileInfo(p).Length);
   moveState.Text=paths.Length+" 个文件    "+Item.Size(n);
   if(destination==null)return;
   var disk=new DriveInfo(Path.GetPathRoot(destination));
   if(disk.DriveType!=DriveType.Fixed||!Disk.Safe(destination))throw new IOException("请选本地磁盘的普通文件夹。");
   if(disk.AvailableFreeSpace<n)throw new IOException("目标盘空间不足。");
   if(paths.Select(p=>Path.GetFileName(p)).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=paths.Length)throw new IOException("所选文件有重名，请分开迁移。");
   foreach(var p in paths){
    if(!Review.Personal(p))throw new IOException("不支持或受保护："+Path.GetFileName(p));
    if(Path.GetPathRoot(p).Equals(disk.Name,StringComparison.OrdinalIgnoreCase))throw new IOException("请选择与源文件不同的目标盘。");
    if(File.Exists(Path.Combine(destination,Path.GetFileName(p))))throw new IOException("已有同名文件："+Path.GetFileName(p));
   }
   moveState.Text+="    目标盘可用 "+Item.Size(disk.AvailableFreeSpace);startMove.Enabled=true;
  }catch(Exception ex){moveState.Text=ex.Message;}
 }
 async Task Transfer(){
  UpdateMove();if(!startMove.Enabled)return;
  if(MessageBox.Show(this,moveState.Text+"\n迁移至 "+destination+"\n逐个复制并校验，成功后直接删除对应原件。旧路径将失效。继续吗？","确认迁移",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  moving=true;tabs.Enabled=false;
  int done=0;
  try{
   foreach(var p in sources.Items.Cast<string>().ToArray()){
    moveState.Text="正在复制并校验  "+Path.GetFileName(p);
    await Task.Run(()=>{
     if(!Review.Personal(p)||!Disk.Safe(destination))throw new IOException("路径已变更。");
     Review.CopyVerified(p,Path.Combine(destination,Path.GetFileName(p)));
    });
    sources.Items.Remove(p);done++;
   }
   moveState.Text="已迁移 "+done+" 个文件。请从目标文件夹打开。";
  }catch(Exception ex){moveState.Text="已完成 "+done+" 个，已停止。"+ex.Message;}
  finally{
   moving=false;tabs.Enabled=true;startMove.Enabled=false;
   if(done>0){
    active=null;types.Items.Clear();detail.Items.Clear();
    metrics.Invalidate();
   }
  }
 }
}
