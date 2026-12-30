using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;

class Item {
 public string path;
 public long bytes;
 public List<Item> kids;
 public Item(string p,bool dir){path=p;if(dir)kids=new List<Item>();}
 public string name {get{return Path.GetFileName(path.TrimEnd('\\'));}}
 public static string Size(long n){
  double v=n;int i=0;while(v>=1024 && i<4){i++;v/=1024;}
  return v.ToString("0.##")+" "+new[]{"B","KB","MB","GB","TB"}[i];
 }
}
class Disk {
 public int skipped,deleted;
 public volatile string current="";
 public long removed;
 public const FileAttributes avoid=FileAttributes.ReparsePoint|FileAttributes.Offline;
 public static bool Safe(string p){
  for(var d=new DirectoryInfo(p);d!=null;d=d.Parent)
   if(!d.Exists || (d.Attributes&avoid)!=0)return false;
  return true;
 }
 public static IEnumerable<DirectoryInfo> Children(string p){
  try{return Safe(p)?new DirectoryInfo(p).GetDirectories():new DirectoryInfo[0];}
  catch(IOException){}catch(UnauthorizedAccessException){}
  return new DirectoryInfo[0];
 }
 public static List<string[]> Rules(){
  return Machine.Discover(Machine.Local,Machine.Roaming,Machine.Roots());
 }
 public Item Walk(string p,bool map,bool clean=false){
  var root=new Item(p,true);
  if(!Safe(p))return root;
  Visit(root,map,clean);
  return root;
 }
 void Visit(Item node,bool map,bool clean){
  current=node.path;
  try{
   foreach(var f in new DirectoryInfo(node.path).EnumerateFileSystemInfos()){
    try{
     if((f.Attributes&avoid)!=0){skipped++;continue;}
     var sub=new Item(f.FullName,f is DirectoryInfo);
     if(sub.kids!=null)Visit(sub,map,clean);
     else{
      sub.bytes=((FileInfo)f).Length;
      if(clean){
       if((f.Attributes&(FileAttributes.System|FileAttributes.ReadOnly))!=0 || !Safe(node.path) ||
          (File.GetAttributes(f.FullName)&avoid)!=0){skipped++;continue;}
       f.Delete();removed+=sub.bytes;deleted++;
      }
     }
     node.bytes+=sub.bytes;
     if(map && sub.bytes>0)node.kids.Add(sub);
    }catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}
   }
  }catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}
  if(map)node.kids.Sort((a,b)=>b.bytes.CompareTo(a.bytes));
 }
}
class MapPanel:Panel{
 public Item folder,selected;
 public Action<Item,bool> pick;
 Dictionary<Item,Rectangle> boxes=new Dictionary<Item,Rectangle>();
 Color[] palette={Color.FromArgb(229,77,46),Color.FromArgb(110,110,110),Color.FromArgb(164,42,18),Color.FromArgb(96,96,96),Color.FromArgb(127,35,21),Color.FromArgb(72,72,72)};
 public MapPanel(){DoubleBuffered=true;ResizeRedraw=true;Cursor=Cursors.Hand;}
 protected override void OnMouseClick(MouseEventArgs e){
  foreach(var b in boxes)if(b.Value.Contains(e.Location)){pick(b.Key,false);return;}
 }
 protected override void OnMouseDoubleClick(MouseEventArgs e){
  foreach(var b in boxes)if(b.Value.Contains(e.Location)){pick(b.Key,true);return;}
 }
 protected override void OnPaint(PaintEventArgs e){
  boxes.Clear();
  if(folder==null||folder.bytes==0)return;
  var list=folder.kids.Take(80).ToList();
  if(folder.kids.Count>80)list.Add(new Item("其他（见列表）",false){bytes=folder.bytes-list.Sum(x=>x.bytes)});
  Draw(e.Graphics,list,0,list.Count,folder.bytes,ClientRectangle);
 }
 void Draw(Graphics g,List<Item> a,int i,int end,long total,Rectangle b){
  if(b.Width<3||b.Height<3)return;
  if(end-i==1){
   b.Inflate(-1,-1);
   var x=a[i];if(i<80)boxes[x]=b;
   using(var brush=new SolidBrush(i==80?Color.FromArgb(72,72,72):palette[i%palette.Length]))g.FillRectangle(brush,b);
   if(x==selected)using(var pen=new Pen(Color.FromArgb(252,252,252),0.5f))g.DrawRectangle(pen,b.X,b.Y,b.Width-1,b.Height-1);
   b.Inflate(-5,-4);
   if(b.Width>30&&b.Height>=Font.Height){
    var flags=TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
    TextRenderer.DrawText(g,x.name,Font,b,Color.FromArgb(252,252,252),flags);
    if(b.Height>2*Font.Height){b.Y+=Font.Height;TextRenderer.DrawText(g,Item.Size(x.bytes),Font,b,Color.FromArgb(252,252,252),flags);}
   }
   return;
  }
  int k=i;long part=0;
  do{part+=a[k++].bytes;}while(k<end-1 && part*2<total);
  Rectangle c=b;
  if(b.Width>b.Height){c.Width=(int)(b.Width*(double)part/total);b.X+=c.Width;b.Width-=c.Width;}
  else{c.Height=(int)(b.Height*(double)part/total);b.Y+=c.Height;b.Height-=c.Height;}
  Draw(g,a,i,k,part,c);Draw(g,a,k,end,total-part,b);
 }
}
partial class Cleaner:Form{
 TabControl tabs=new TabControl{Dock=DockStyle.Fill};
 TabPage home=new TabPage("  缓存清理  "),space=new TabPage("  空间地图  ");
 Label note=new Label(),where=new Label(),status=new Label(),total=new Label();
 Button clean=new Button(),scan=new Button(),up=new Button(),locate=new Button(),c=new Button();
 ListView cache=new ListView{CheckBoxes=true},files=new ListView{VirtualMode=true};
 MapPanel map=new MapPanel();
 Stack<Item> history=new Stack<Item>();
 Func<List<string[]>> discover=Disk.Rules;
 List<string[]> rules;
 long[] sizes;
 bool busy;
 T Put<T>(Control parent,T obj,string text,int x,int y,int w,int h) where T:Control{
  obj.Text=text;obj.SetBounds(x,y,w,h);parent.Controls.Add(obj);
  if(obj is Label){(obj as Label).TextAlign=ContentAlignment.MiddleLeft;(obj as Label).AutoEllipsis=true;}
  if(obj is Button){
   obj.BackColor=Color.FromArgb(249,249,249);obj.ForeColor=Color.FromArgb(32,32,32);
   (obj as Button).FlatStyle=FlatStyle.Flat;
  }
  return obj;
 }
 void Table(ListView v,int width){
  v.View=View.Details;v.FullRowSelect=true;v.HideSelection=false;v.MultiSelect=false;v.BorderStyle=BorderStyle.FixedSingle;
  v.Columns.Add("名称",width);v.Columns.Add("占用",110,HorizontalAlignment.Right);
 }
 public Cleaner(){
  Text="空间管家   /   本地磁盘清理";Font=new Font("Microsoft YaHei UI",10);
  BackColor=Color.FromArgb(252,252,252);ForeColor=Color.FromArgb(32,32,32);
  ClientSize=new Size(944,624);StartPosition=FormStartPosition.CenterScreen;
  Controls.Add(tabs);tabs.TabPages.AddRange(new[]{home,deep,space});
  SetupDeep();
  SetupMove();
  home.BackColor=space.BackColor=Color.FromArgb(252,252,252);
  Put(home,total,"正在统计…",26,68,480,42).Font=new Font(Font.FontFamily,16,FontStyle.Bold);
  Put(home,scan,"重新扫描",585,68,124,42).Click+=async delegate{await Run(false,null);};
  Put(home,clean,"一键清理",723,68,180,42).Click+=async delegate{await Run(true,null);};
  Put(home,cache,"",28,126,875,249);Table(cache,220);cache.Columns.Add("清理范围",510);
  cache.ItemChecked+=delegate{if(!busy && sizes!=null)BeginInvoke((Action)UpdateSize);};
  Put(home,new Label(),"清理前请退出相关应用并暂停软件安装。缓存将直接删除，无法从回收站恢复。",28,390,880,32);
  Put(home,note,"",28,474,880,87);
  Put(space,volume,"",16,19,115,32);RefreshVolumes();
  volume.DropDown+=delegate{RefreshVolumes();};
  Put(space,c,"扫描磁盘",146,14,123,38).Click+=async delegate{if(volume.SelectedItem!=null)await Run(false,(string)volume.SelectedItem);};
  cache.ShowItemToolTips=true;
  cache.MouseUp+=(s,e)=>{
   if(e.Button!=MouseButtons.Right)return;
   var hit=cache.GetItemAt(e.X,e.Y);if(hit!=null)MessageBox.Show(this,hit.ToolTipText,"缓存范围");
  };
  Put(space,up,"返回上级",277,14,113,38).Click+=delegate{if(history.Count>0)ShowFolder(history.Pop());};
  Put(space,locate,"在文件夹中显示",399,14,172,38).Click+=delegate{
   if(map.selected!=null)Process.Start("explorer.exe","/select,\""+map.selected.path+"\"");
  };
  up.Enabled=locate.Enabled=false;
  Put(space,where,"选择磁盘以查看空间占用",17,58,900,34);
  Put(space,map,"",16,98,553,422).BackColor=Color.FromArgb(249,249,249);
  Put(space,files,"",580,98,333,422);Table(files,195);
  files.RetrieveVirtualItem+=(s,e)=>{
   var x=map.folder.kids[e.ItemIndex];e.Item=new ListViewItem(new[]{(x.kids!=null?"▸  ":"")+x.name,Item.Size(x.bytes)});
  };
  files.SelectedIndexChanged+=delegate{if(files.SelectedIndices.Count>0)SelectItem(map.folder.kids[files.SelectedIndices[0]]);};
  files.DoubleClick+=delegate{EnterFolder(map.selected);};
  map.pick=(x,open)=>{
   if(open){EnterFolder(x);return;}
   int i=map.folder.kids.IndexOf(x);files.SelectedIndices.Clear();files.SelectedIndices.Add(i);files.EnsureVisible(i);SelectItem(x);
  };
  Put(space,status,"双击文件夹深入查看，单击选中后可定位原文件。",17,525,900,55);
  MinimumSize=Size;
  SetupLook();
  Shown+=async delegate{await Run(false,null);};
 }
 void SelectItem(Item x){
  map.selected=x;map.Invalidate();locate.Enabled=true;status.Text=x.path+"       "+Item.Size(x.bytes);
  var category=Review.All().FirstOrDefault(a=>a.path!=""&&(x.path.Equals(a.path,StringComparison.OrdinalIgnoreCase)||x.path.StartsWith(a.path+"\\",StringComparison.OrdinalIgnoreCase)));
  if(category!=null){
   var advice=category.Advice(new Review.Entry{label=x.path,file=x.path,enabled=category.path!=x.path&&category.Allowed(x.path)});
   status.Text=(category.title=="Windows 休眠"?"系统文件，请勿手删。":advice)+"\n"+status.Text;
  }
 }
 void EnterFolder(Item x){
  if(x!=null&&x.kids!=null){history.Push(map.folder);ShowFolder(x);}
 }
 void ShowFolder(Item folder){
  files.SelectedIndices.Clear();files.VirtualListSize=0;
  map.folder=folder;map.selected=null;map.Invalidate();files.VirtualListSize=folder.kids.Count;
  up.Enabled=history.Count>0;locate.Enabled=false;
  where.Text=Item.Size(folder.bytes)+"    "+folder.path;
  status.Text="双击进入文件夹，单击选中后可定位。按文件逻辑大小统计，跳过链接、脱机和无权访问的项目。";
 }
 void UpdateSize(){
  if(busy)return;
  long n=cache.CheckedIndices.Cast<int>().Sum(i=>sizes[i]);total.Text="已选缓存    "+Item.Size(n);clean.Enabled=n>0;
 }
 long Free(string drive){var v=new DriveInfo(drive);return v.IsReady?v.AvailableFreeSpace:0;}
 string Change(long n){return (n<0?"−":"+")+Item.Size(Math.Abs(n));}
 async Task Run(bool erase,string drive){
  if(busy)return;
  busy=true;deep.Enabled=clean.Enabled=scan.Enabled=c.Enabled=volume.Enabled=cache.Enabled=false;
  var disk=new Disk();
  using(var tick=new Timer{Interval=350}){
   tick.Tick+=delegate{if(drive!=null)where.Text="扫描中    "+disk.current;else note.Text=(erase?"清理并复查中    ":"正在扫描    ")+disk.current;};
   tick.Start();
   try{
    if(drive!=null){
     if(!new DriveInfo(drive).IsReady){where.Text="磁盘不可用";return;}
     history.Clear();ShowFolder(new Item(drive,true));where.Text="正在分析 "+drive;
     var result=await Task.Run(()=>disk.Walk(drive,true));
     ShowFolder(result);status.Text+="  跳过 "+disk.skipped+" 项。";return;
    }
    RefreshVolumes();long before=roots.Sum(v=>Free(v));
    note.Text=erase?"清理后将重新统计…":"正在扫描缓存…";
    var previous=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
    foreach(ListViewItem row in cache.Items)previous[(string)row.Tag]=row.Checked;
    if(!erase)rules=await Task.Run(discover);
    if(rules==null)return;
    bool[] chosen=rules.Select((a,i)=>previous.ContainsKey(a[1])?previous[a[1]]:previous.Count==0).ToArray();
    sizes=new long[rules.Count];
    await Task.Run(()=>{
     for(int i=0;i<rules.Count;i++)
      foreach(string path in rules[i].Skip(1)){
       if(erase&&chosen[i])disk.Walk(path,false,true);
       sizes[i]+=disk.Walk(path,false).bytes;
      }
    });
    cache.Items.Clear();
    var visible=new List<string[]>();
    var amounts=new List<long>();
    for(int i=0;i<rules.Count;i++){
     if(sizes[i]==0)continue;
     var rule=rules[i];
     var desc=rule[0].EndsWith("下载缓存")?"软件包下载缓存":rule[0].StartsWith("Firefox   ")?"网页缓存":"网页、脚本和 GPU 缓存";
     cache.Items.Add(new ListViewItem(new[]{rule[0],Item.Size(sizes[i]),desc}){Tag=rule[1],Checked=chosen[i],ToolTipText=string.Join("\n",rule.Skip(1))});
     visible.Add(rule);amounts.Add(sizes[i]);
    }
    rules=visible;sizes=amounts.ToArray();
    metrics.Invalidate();
    note.Text=erase?"已删除 "+disk.deleted+" 个缓存文件，共 "+Item.Size(disk.removed)+"。本地盘可用空间变化 "+Change(roots.Sum(v=>Free(v))-before)+"（含其他程序读写）。":
     rules.Count==0?"未发现可清理的已识别缓存，可到「深度清理」查看应用占用。":"发现 "+rules.Count+" 项缓存。右键查看路径，取消勾选可保留。";
    if(disk.skipped>0)note.Text+="  跳过 "+disk.skipped+" 次（占用、链接或权限限制等）。";
   }catch(Exception ex){MessageBox.Show("操作中断，请重新扫描。\n"+ex.Message);}
   finally{
    tick.Stop();busy=false;deep.Enabled=c.Enabled=volume.Enabled=scan.Enabled=cache.Enabled=true;
    if(sizes!=null)UpdateSize();
    if(tabs.SelectedTab==deep&&active==null)BeginInvoke((Action)(async delegate{await Inspect();}));
   }
  }
 }
 [STAThread] public static void Main(){Application.EnableVisualStyles();Application.Run(new Cleaner());}
}

