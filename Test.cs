using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Threading.Tasks;
partial class Cleaner {
 [STAThread] public static void TestMain(){
  string p=Path.GetFullPath("fixture");
  if(Directory.Exists(p))throw new Exception();
  string a=p+@"\cache",b=p+@"\keep";
  Directory.CreateDirectory(a);Directory.CreateDirectory(b);
  File.WriteAllBytes(a+@"\one",new byte[256]);File.WriteAllBytes(b+@"\two",new byte[768]);
  if(Machine.Discover(a,b,new string[0]).Count!=0)throw new Exception("empty");
  var profile=Path.Combine(a,@"Example\User Data");
  string cachePath=Path.Combine(profile,@"Default\Cache\Cache_Data");
  Directory.CreateDirectory(cachePath);
  File.WriteAllText(Path.Combine(profile,"Local State"),"{}");
  var auto=Machine.Discover(a,b,new[]{p+"\\"});
  if(auto.Count!=1||auto[0][1]!=cachePath)throw new Exception("profile discovery");
  var other=Path.Combine(b,@"bitbrowser-cache\account\Default\GPUCache");
  Directory.CreateDirectory(other);
  if(Machine.Discover(a,b,new[]{a+"\\",b+"\\"}).Count!=2)throw new Exception("multi drive");
  for(string dir=other;dir!=b;dir=Path.GetDirectoryName(dir))Directory.Delete(dir);
  Console.WriteLine("PASS additional disk discovery");
  File.Delete(Path.Combine(profile,"Local State"));
  for(string dir=cachePath;dir!=a;dir=Path.GetDirectoryName(dir))Directory.Delete(dir);
  Console.WriteLine("PASS empty and nonstandard app discovery");
  Application.EnableVisualStyles();
  Application.ThreadException+=(sender,e)=>{Console.WriteLine(e.Exception);Environment.Exit(1);};
  if(Disk.Safe(@"C:\Documents and Settings"))throw new Exception("junction");
  Console.WriteLine("PASS junction guard");
  foreach(var rule in Disk.Rules()){
   long bytes=0;
   for(int i=1;i<rule.Length;i++)bytes+=new Disk().Walk(rule[i],false).bytes;
   Console.WriteLine(rule[0]+" "+Item.Size(bytes));
  }
  using(var f=new Cleaner()){
   f.discover=()=>new List<string[]>{new[]{"A",a},new[]{"B",b}};
   f.Opacity=0;
   f.Shown+=async delegate{
    while(f.busy)await Task.Delay(50);
    f.roots=new[]{Machine.SystemRoot};
    using(var snap=new Bitmap(f.Width,f.Height))f.DrawToBitmap(snap,f.ClientRectangle);
    f.RefreshVolumes();
    f.cache.Items[1].Checked=false;
    var tree=new Disk().Walk(p,true);
    if(tree.bytes!=1024)throw new Exception("size");
    f.tabs.SelectedTab=f.space;f.ShowFolder(tree);
    using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,f.ClientRectangle);}
    f.map.pick(tree.kids[0],false);
    if(f.map.selected.path!=b||!f.locate.Enabled)throw new Exception("select");
    f.EnterFolder(tree.kids[0]);f.up.PerformClick();
    if(f.map.folder!=tree)throw new Exception("back");
    f.tabs.SelectedIndex=0;
    await f.Run(true,null);
    if(File.Exists(a+@"\one")||!File.Exists(b+@"\two")||f.sizes.Length!=1||f.sizes[0]!=768)throw new Exception("delete");
    Console.WriteLine("PASS map, selection, back, scan, delete, unchecked");
    var dst=a+@"\copy";
    Review.CopyVerified(b+@"\two",dst);
    if(File.Exists(b+@"\two")||new FileInfo(dst).Length!=768)throw new Exception("move");
    File.WriteAllBytes(b+@"\two",new byte[123]);
    try{Review.CopyVerified(b+@"\two",dst);throw new Exception("overwrite");}catch(IOException){}
    if(new FileInfo(dst).Length!=768||!File.Exists(b+@"\two"))throw new Exception("source");
    File.Delete(dst);
    Console.WriteLine("PASS verified move, conflict protection");
    File.Delete(b+@"\two");Directory.Delete(b);Directory.Delete(a);Directory.Delete(p);
    Console.WriteLine("starting scan");
    f.tabs.SelectedTab=f.deep;
    await Task.Delay(300);
    Console.WriteLine(f.tabs.SelectedIndex+" "+f.deep.Enabled+" "+f.busy);
    while(!f.deep.Enabled)await Task.Delay(100);
    if(f.types.Items.Count<1||f.CheckedRows().Length!=0)throw new Exception("scan");
    foreach(ListViewItem row in f.types.Items){
     var a1=(Review)row.Tag;
     Console.WriteLine(a1.title+" "+row.SubItems[1].Text+" "+a1.rows.FindAll(x=>x.enabled).Count+"/"+a1.rows.Count);
     f.DisplayReview(a1);
     if(a1.title=="飞书用户数据"||a1.title=="剪映应用程序"){
      foreach(var x in a1.rows){
       if(x.enabled)throw new Exception("unprotected");
       if(x.bytes>100000000)Console.WriteLine(Path.GetFileName(x.file)+" "+Item.Size(x.bytes)+" "+a1.Advice(x).Split('｜')[0]);
      }
     }
     if(f.detail.Items.Count>0){
      f.detail.Items[0].Checked=true;
      if(f.detail.Items[0].Checked!=a1.rows[0].enabled)throw new Exception("protection");
     }
    }
    f.WindowState=FormWindowState.Normal;
    f.ClientSize=new Size(1150,704);
    f.tabs.SelectedTab=f.home;
    f.discover=()=>new List<string[]>();await f.Run(false,null);
    if(f.cache.Items.Count!=0||f.clean.Enabled)throw new Exception("empty results");
    f.discover=Disk.Rules;f.cache.Items.Clear();await f.Run(false,null);
    foreach(var page in new[]{f.home,f.home,f.movePage,f.space,f.deep}){
     f.tabs.SelectedTab=page;
     f.night=!f.night;f.PaintTheme();await Task.Delay(150);
     f.WindowState=FormWindowState.Normal;
     Console.WriteLine(f.Size+" "+page.Size);
     foreach(Control control in page.Controls)
      if(control.Visible&&!page.ClientRectangle.Contains(control.Bounds))throw new Exception("outside: "+control.Text+control.Bounds);
     using(var pic=new Bitmap(f.Width,f.Height))f.DrawToBitmap(pic,new Rectangle(0,0,f.Width,f.Height));
    }
    f.Close();
   };
   Application.Run(f);
  }
 }
}
class Test { [STAThread] public static void Main(){Cleaner.TestMain();} }
