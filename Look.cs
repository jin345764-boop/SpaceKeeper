using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Linq;

partial class Cleaner {
 readonly Panel rail=new Panel(),view=new Panel(),metrics=new Panel();
 readonly Button[] menu=new Button[4];
 readonly Button themeSwitch=new Button();
 readonly string[] subtitles={"选择要清理的应用缓存","审查大文件与应用数据","按面积查看文件占用","迁移个人文件与管理保存位置"};
 readonly string pref=Path.Combine(Machine.Local,@"SpaceKeeper\theme.txt");
 readonly Font heading=new Font("Microsoft YaHei UI",17,FontStyle.Bold),number=new Font("Segoe UI",17,FontStyle.Bold),small=new Font("Microsoft YaHei UI",9);
 bool night;
 Color bg,surface,ink,muted,accent,tint,edge,bar;
 static Color Hex(int n){return Color.FromArgb(n>>16,(n>>8)&255,n&255);}
 void PaintTheme(){
  bg=Hex(night?0x0D1423:0xF2F5FA);surface=Hex(night?0x162136:0xFFFFFF);
  ink=Hex(night?0xEDF4FF:0x142541);muted=Hex(night?0xA7BAD3:0x536783);
  accent=Hex(night?0x73DBEE:0x1859CF);tint=Hex(night?0x203957:0xE0EBFF);
  edge=Hex(night?0x263652:0xE6ECF4);bar=Hex(night?0x101A2D:0xFFFFFF);
  BackColor=bg;ForeColor=ink;rail.BackColor=bar;view.BackColor=bg;
  themeSwitch.Text=night?"切换浅色":"切换深色";
  foreach(TabPage page in tabs.TabPages){
   page.BackColor=bg;page.ForeColor=ink;
   foreach(Control w in page.Controls){
    w.BackColor=w is ListView||w==sources||w==map?surface:bg;
    w.ForeColor=w==hint||w==note||w==where||w.Font.Bold?ink:muted;
    if(w is ListView||w==sources)w.ForeColor=ink;
   }
  }
  foreach(var b in menu)b.BackColor=bar;
  themeSwitch.BackColor=bg;
  Invalidate(true);
 }
 static void Box(Graphics g,Color color,Rectangle r,int radius){
  using(var path=new GraphicsPath())
  using(var brush=new SolidBrush(color)){
   int n=radius*2;
   path.AddArc(r.X,r.Y,n,n,180,90);path.AddArc(r.Right-n,r.Y,n,n,270,90);
   path.AddArc(r.Right-n,r.Bottom-n,n,n,0,90);path.AddArc(r.X,r.Bottom-n,n,n,90,90);
   path.CloseFigure();g.FillPath(brush,path);
  }
 }
 static void Write(Graphics g,string s,Font f,Color col,Rectangle r,bool center=false){
  TextRenderer.DrawText(g,s,f,r,col,TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
 }
 void DrawButton(object sender,PaintEventArgs e){
  var b=(Button)sender;int i=Array.IndexOf(menu,b);
  bool selected=i>=0&&i==tabs.SelectedIndex;
  bool main=b==clean||b==apply||b==startMove||b==refresh||b==c;
  bool hover=b.ClientRectangle.Contains(b.PointToClient(Cursor.Position))&&b.Enabled;
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(i>=0||b==themeSwitch?bar:bg);
  Color fill=!b.Enabled?edge:main?Hex(hover?0x1B55CC:0x2466EA):selected||hover?tint:i>=0?bar:surface;
  Color text=!b.Enabled?muted:main?Color.White:selected||hover?accent:ink;
  Box(g,fill,b.ClientRectangle,9);
  if(i>=0){
   using(var pen=new Pen(text,1.8f)){
    pen.LineJoin=LineJoin.Round;
    if(i==0){g.DrawEllipse(pen,17,14,18,18);g.DrawLine(pen,26,23,32,17);g.DrawEllipse(pen,24,21,4,4);}
    if(i==1){g.DrawEllipse(pen,17,14,14,14);g.DrawLine(pen,29,26,36,33);}
    if(i==2){g.DrawRectangle(pen,17,14,18,17);g.DrawLine(pen,25,14,25,31);g.DrawLine(pen,25,22,35,22);}
    if(i==3){pen.EndCap=LineCap.ArrowAnchor;g.DrawLine(pen,16,19,36,19);g.DrawLine(pen,36,27,16,27);}
   }
   Write(g,b.Text,b.Font,text,new Rectangle(49,0,b.Width-50,b.Height));
  }else Write(g,b.Text,b.Font,text,b.ClientRectangle,true);
  if(b.Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(b.ClientRectangle,-5,-5),text,fill);
 }
 void StyleButton(Button b){
  b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;
  b.Paint+=DrawButton;
 }
 void Grid(ListView v){
  v.BorderStyle=BorderStyle.None;v.OwnerDraw=true;
  v.SmallImageList=new ImageList{ImageSize=new Size(1,v==cache?37:32)};
  v.DrawColumnHeader+=(s,e)=>{
   using(var brush=new SolidBrush(edge))e.Graphics.FillRectangle(brush,e.Bounds);
   Write(e.Graphics,e.Header.Text,small,muted,Rectangle.Inflate(e.Bounds,-10,0));
  };
  v.DrawItem+=(s,e)=>{};
  v.DrawSubItem+=(s,e)=>{
   var g=e.Graphics;var r=e.Bounds;
   if(e.ColumnIndex==0)r.Width=v.Columns[0].Width;
   using(var brush=new SolidBrush(e.Item.Selected?tint:surface))g.FillRectangle(brush,r);
   using(var pen=new Pen(edge))g.DrawLine(pen,r.Left,r.Bottom-1,r.Right,r.Bottom-1);
   Color col=e.ColumnIndex==1?accent:ink;
   if(v==detail&&e.ColumnIndex==2){
    string t=e.SubItem.Text;
    col=t=="保留"?Hex(night?0xFF9A98:0xB83243):t=="可重建"?Hex(night?0x52DFC2:0x007963):Hex(night?0xFFCA78:0x93520B);
   }
   if(v.CheckBoxes&&e.ColumnIndex==0){
    bool locked=v==detail&&!((Review.Entry)e.Item.Tag).enabled;
    var box=new Rectangle(5,r.Y+(r.Height-15)/2,15,15);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    if(locked){col=muted;using(var p=new Pen(muted,2))g.DrawLine(p,8,box.Y+7,16,box.Y+7);}
    else if(e.Item.Checked){
     Box(g,Hex(0x2466EA),box,4);
     using(var p=new Pen(Color.White,1.7f))g.DrawLines(p,new[]{new Point(8,box.Y+7),new Point(11,box.Y+10),new Point(17,box.Y+4)});
    }else using(var p=new Pen(muted))g.DrawRectangle(p,box);
    r.X+=18;r.Width-=18;
   }
   Write(g,e.SubItem.Text,v==cache?Font:small,col,Rectangle.Inflate(r,-9,0));
  };
 }
 void DrawMetrics(object s,PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  int slots=Math.Min(2,roots.Length);
  int w=(metrics.Width-14*slots)/(slots+1);
  for(int i=0;i<=slots;i++){
   int x=i*(w+14);
   Box(g,surface,new Rectangle(x,0,w,104),13);
   string value=total.Text.Replace("已选缓存","").Trim();
   Color hue=i==0?Hex(0x397BF6):Hex(0x10B3A3);
   string label="已选缓存";
   if(i<slots){
    var group=roots.Skip(i).Take(i==0?1:roots.Length-1).Select(p=>new DriveInfo(p)).Where(v=>v.IsReady).ToList();
    label=(group.Count>1?"其他 "+group.Count+" 盘合计":roots[i].Substring(0,1)+" 盘可用")+"  ·  已用率";
    value="未连接";
    if(group.Count>0){
     long avail=group.Sum(v=>v.AvailableFreeSpace);
     double ratio=1-avail/(double)group.Sum(v=>v.TotalSize);
     value=Item.Size(avail);
     using(var p=new Pen(edge,6))g.DrawEllipse(p,x+w-80,24,54,54);
     using(var p=new Pen(hue,6)){p.StartCap=p.EndCap=LineCap.Round;g.DrawArc(p,x+w-80,24,54,54,-90,(float)(360*ratio));}
     Write(g,ratio.ToString("0%"),small,ink,new Rectangle(x+w-80,24,54,54),true);
    }
   }else{
    for(int j=0;j<6;j++){
     int h=new[]{18,32,23,46,36,54}[j];
     Box(g,j<4?accent:tint,new Rectangle(x+w-86+10*j,78-h,6,h),3);
    }
   }
   Write(g,label,small,muted,new Rectangle(x+18,13,w-100,25));
   Write(g,value,number,ink,new Rectangle(x+16,41,w-100,43));
  }
 }
 void SetupLook(){
  DoubleBuffered=true;MinimumSize=Size.Empty;
  ClientSize=new Size(1150,704);
  MinimumSize=new Size(1128,705);
  Controls.Add(rail);rail.SetBounds(0,0,186,ClientSize.Height);rail.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Bottom;
  Controls.Add(view);view.SetBounds(198,84,ClientSize.Width-210,ClientSize.Height-96);
  view.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right|AnchorStyles.Bottom;
  tabs.Dock=DockStyle.None;view.Controls.Add(tabs);
  Action fit=delegate{
   var r=tabs.DisplayRectangle;
   tabs.SetBounds(-r.X,-r.Y,view.Width+tabs.Width-r.Width,view.Height+tabs.Height-r.Height);
  };
  view.Resize+=delegate{fit();};fit();
  rail.Paint+=(s,e)=>{
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   Box(g,Hex(0x2466EA),new Rectangle(19,24,38,38),11);
   using(var pen=new Pen(Color.White,2)){
    for(int k=0;k<3;k++)g.DrawLines(pen,new[]{new Point(27,35+6*k),new Point(38,40+6*k),new Point(49,35+6*k)});
   }
   Write(g,"空间管家",Font,ink,new Rectangle(68,21,115,26));
   Write(g,"SPACE  KEEPER",small,muted,new Rectangle(68,44,114,21));
   Write(g,"工作区",small,muted,new Rectangle(25,102,130,22));
   Write(g,"外观设置",small,muted,new Rectangle(25,rail.Height-98,135,24));
  };
  rail.Resize+=delegate{rail.Invalidate();};
  for(int i=0;i<4;i++){
   int n=i;
   var b=menu[i]=Put(rail,new Button(),tabs.TabPages[i].Text.Trim(),12,137+57*i,162,46);
   StyleButton(b);b.Click+=delegate{tabs.SelectedIndex=n;};
  }
  Put(rail,themeSwitch,"",16,rail.Height-66,154,42);
  themeSwitch.BringToFront();themeSwitch.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;StyleButton(themeSwitch);
  try{night=!File.Exists(pref)||File.ReadAllText(pref)=="dark";}catch(IOException){night=true;}
  themeSwitch.Click+=delegate{
   night=!night;PaintTheme();
   try{Directory.CreateDirectory(Path.GetDirectoryName(pref));File.WriteAllText(pref,night?"dark":"light");}
   catch(Exception ex){MessageBox.Show("已切换主题，无法保存偏好。\n"+ex.Message);}
  };
  Paint+=(s,e)=>{
   int i=tabs.SelectedIndex;if(i<0)return;
   Write(e.Graphics,menu[i].Text,heading,ink,new Rectangle(218,11,350,40));
   Write(e.Graphics,subtitles[i],small,muted,new Rectangle(220,50,500,24));
   Write(e.Graphics,"本地磁盘   /   "+DateTime.Today.ToString("yyyy.MM.dd"),small,muted,new Rectangle(ClientSize.Width-202,25,192,30));
  };
  ResizeRedraw=true;
  tabs.SelectedIndexChanged+=delegate{Invalidate(true);};
  total.Visible=false;total.TextChanged+=delegate{metrics.Invalidate();};
  Put(home,metrics,"",20,6,home.Width-40,104);metrics.Paint+=DrawMetrics;metrics.Resize+=delegate{metrics.Invalidate();};
  cache.SetBounds(20,132,home.Width-40,278);
  scan.SetBounds(home.Width-311,home.Height-66,119,44);
  clean.SetBounds(home.Width-180,home.Height-66,160,44);
  note.SetBounds(20,home.Height-83,home.Width-348,76);
  foreach(Label l in home.Controls.OfType<Label>().Where(l=>l!=note&&l!=total)){
   l.SetBounds(21,l.Top+38,home.Width-42,32);
  }
  sources.BorderStyle=BorderStyle.None;
  foreach(TabPage p in tabs.TabPages)p.Bounds=tabs.DisplayRectangle;
  map.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Right|AnchorStyles.Bottom;
  files.Anchor=AnchorStyles.Top|AnchorStyles.Right|AnchorStyles.Bottom;
  status.Anchor=AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right;
  foreach(TabPage page in tabs.TabPages){
   foreach(Control w in page.Controls){
    if(w is Button)StyleButton((Button)w);
    if(w is ListView)Grid((ListView)w);
    if(page==space)continue;
    bool right=w==scan||w==clean||w==openItem||w==apply||w==startMove||page==movePage&&w is Button&&w.Top<50;
    bool bottom=page==home&&w.Top>400||page==deep&&w.Top>=420||page==movePage&&w.Top>=230;
    bool grow=w==cache||w==types||w==detail||w==sources;
    bool wide=grow&&w!=types||w==metrics||w is Label&&w.Width>450;
    w.Anchor=(bottom?AnchorStyles.Bottom:AnchorStyles.Top)|(right?AnchorStyles.Right:AnchorStyles.Left)|
     (wide?AnchorStyles.Right:0)|(grow?AnchorStyles.Bottom:0);
   }
  }
  Action columns=delegate{
   cache.Columns[2].Width=Math.Max(240,cache.Width-330);
   detail.Columns[3].Width=147;
   detail.Columns[1].Width=94;
   detail.Columns[0].Width=Math.Max(150,detail.Width-375);
  };
  detail.Resize+=delegate{columns();};cache.Resize+=delegate{columns();};columns();
  map.Paint+=(s,e)=>{
   if(map.folder!=null&&map.folder.bytes>0)return;
   int x=map.Width/2,y=map.Height/2;
   e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   Box(e.Graphics,accent,new Rectangle(x-43,y-58,38,58),6);
   Box(e.Graphics,tint,new Rectangle(x,y-58,43,29),6);
   Box(e.Graphics,muted,new Rectangle(x,y-24,43,24),6);
   Write(e.Graphics,busy?"正在统计文件大小…":"选择本地磁盘开始分析",Font,ink,new Rectangle(0,y+14,map.Width,38),true);
  };
  PaintTheme();
 }
}
