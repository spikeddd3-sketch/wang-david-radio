using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

class Radio : Form {
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")] static extern bool ReleaseCapture();
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 const string Nameplate="汪大卫电台";
 static string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),Nameplate);
 Image skin=Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("radio.png"));
 System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 volatile bool stop; volatile int stage; bool closing,hotkey;
 Audio remote,mic; long start; string status="准备录音",selected="",preferences,latest;
 NotifyIcon tray=new NotifyIcon(); ContextMenuStrip menu=new ContextMenuStrip();
 class AppItem{public int Id;public string Name,Title;public override string ToString(){return Title+"  ·  "+Name;}}
 Radio(){
  Text=Nameplate;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;DoubleBuffered=true;
  int width=Math.Min(900,Math.Min(Screen.PrimaryScreen.WorkingArea.Width-24,(Screen.PrimaryScreen.WorkingArea.Height-30)*620/440));
  ClientSize=new Size(width,width*440/620);BackColor=Color.DarkGreen;
  preferences=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Nameplate,"app.txt");
  try{selected=File.ReadAllText(preferences);}catch(IOException){}
  menu.Items.Add("选择通话应用",null,delegate{if(stage==0)Pick(true);});menu.Items.Add("打开录音文件夹",null,delegate{Directory.CreateDirectory(folder);Process.Start("explorer.exe",Quote(folder));});
  menu.Items.Add("显示电台",null,delegate{WindowState=FormWindowState.Normal;Show();Activate();});menu.Items.Add("退出",null,delegate{Close();});
  ContextMenuStrip=menu;tray.Icon=SystemIcons.Application;tray.Text=Nameplate;tray.ContextMenuStrip=menu;tray.Visible=true;
  tray.DoubleClick+=delegate{WindowState=FormWindowState.Normal;Show();Activate();};
  timer.Interval=65;timer.Tick+=delegate{Invalidate();};timer.Start();
  Shown+=delegate{hotkey=RegisterHotKey(Handle,441,0x4003,(uint)Keys.R);if(!hotkey)MessageBox.Show("Ctrl + Alt + R 已被占用。仍可点击红色按钮录音。",Nameplate);};
  FormClosing+=delegate(object s,FormClosingEventArgs e){if(stage!=0){e.Cancel=true;closing=true;stop=true;status="正在保存";}else{UnregisterHotKey(Handle,441);tray.Dispose();timer.Stop();}};
 }
 static string Quote(string p){return "\""+p+"\"";}
 protected override void WndProc(ref Message m){if(m.Msg==0x312&&m.WParam.ToInt32()==441){Toggle();return;}base.WndProc(ref m);}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
  float x=e.X*620f/ClientSize.Width,y=e.Y*440f/ClientSize.Height;
  if(y>109&&y<139&&x>536&&x<570){Close();return;}if(y>109&&y<139&&x>500&&x<=536){WindowState=FormWindowState.Minimized;return;}
  if(y>350&&y<400&&x>250&&x<470){Toggle();return;}
  if(y>150&&y<260&&x>70&&x<300&&stage==0){Pick(true);return;}
  if(y<145){ReleaseCapture();SendMessage(Handle,0xa1,(IntPtr)2,IntPtr.Zero);}
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.ScaleTransform(ClientSize.Width/620f,ClientSize.Height/440f);g.InterpolationMode=InterpolationMode.HighQualityBicubic;
  g.DrawImage(skin,0,0,620,440);g.SmoothingMode=SmoothingMode.AntiAlias;
  Needle(g,184,remote==null||stage!=2?0:remote.Meter);Needle(g,433,mic==null||stage!=2?0:mic.Meter);
  LabelAt(g,status,151,276,145,34,13,stage==2?Color.Salmon:Color.Wheat);
  var span=TimeSpan.FromSeconds(stage==2?Math.Max(0,Audio.Clock()-start)/10000000.0:0);
  LabelAt(g,span.ToString(@"hh\:mm\:ss"),298,276,163,34,17,Color.Ivory);
  LabelAt(g,stage==0?"●   开始录音":stage==2?"■   停止并保存 MP3":status,254,353,207,41,13,Color.Ivory);
 }
 static void LabelAt(Graphics g,string s,int x,int y,int w,int h,int size,Color c){using(var f=new Font("Microsoft YaHei UI",size,FontStyle.Bold,GraphicsUnit.Pixel))using(var b=new SolidBrush(c))using(var a=new StringFormat()){a.Alignment=StringAlignment.Center;a.LineAlignment=StringAlignment.Center;g.DrawString(s,f,b,new RectangleF(x,y,w,h),a);}}
 static void Needle(Graphics g,int cx,float v){float level=(float)Math.Max(0,Math.Min(1,(20*Math.Log10(Math.Max(.001f,v))+54)/54));double angle=(-128+76*level)*Math.PI/180;
  using(var p=new Pen(Color.Firebrick,1.4f)){g.SetClip(new Rectangle(cx-88,159,176,53));g.DrawLine(p,cx,271,cx+(float)Math.Cos(angle)*102,271+(float)Math.Sin(angle)*102);g.ResetClip();}
  using(var b=new SolidBrush(Color.FromArgb(155,245,79)))for(int i=0;i<(int)(level*24);i++)g.FillRectangle(b,cx-85+i*7,238,3.5f,8);
 }
 AppItem Pick(bool force){
  List<AppItem> apps=new List<AppItem>();foreach(var p in Process.GetProcesses())using(p){try{if(p.Id!=Process.GetCurrentProcess().Id&&p.MainWindowHandle!=IntPtr.Zero&&p.MainWindowTitle.Length>0)apps.Add(new AppItem{Id=p.Id,Name=p.ProcessName,Title=p.MainWindowTitle});}catch(SystemException){}}
  if(!force&&selected.Length>0){var matches=apps.FindAll(a=>a.Name==selected);if(matches.Count==1)return matches[0];}
  using(var f=new Form())using(var list=new ListBox())using(var ok=new Button()){
   f.Text="选择正在通话的应用";f.StartPosition=FormStartPosition.CenterParent;f.ClientSize=new Size(520,278);f.FormBorderStyle=FormBorderStyle.FixedDialog;f.MinimizeBox=f.MaximizeBox=false;
   var hint=new Label{Text="打开通话窗口后，选择它所属的应用。麦克风使用 Windows 默认通信设备。",Dock=DockStyle.Top,Height=42,Padding=new Padding(8)};
   list.Dock=DockStyle.Fill;foreach(var a in apps)list.Items.Add(a);list.SelectedIndex=list.Items.Count>0?Math.Max(0,apps.FindIndex(a=>a.Name==selected)):-1;
   ok.Text="使用所选应用";ok.Dock=DockStyle.Bottom;ok.Height=38;ok.DialogResult=DialogResult.OK;f.AcceptButton=ok;f.Controls.Add(list);f.Controls.Add(hint);f.Controls.Add(ok);
   if(f.ShowDialog(this)!=DialogResult.OK||list.SelectedItem==null)return null;
   var item=(AppItem)list.SelectedItem;selected=item.Name;Directory.CreateDirectory(Path.GetDirectoryName(preferences));File.WriteAllText(preferences,selected);return item;
  }
 }
 void Toggle(){
  if(stage==2){stop=true;stage=3;status="正在保存";return;}if(stage!=0)return;
  stage=1;status="选择通话应用";AppItem target;
  try{target=Pick(false);}catch(Exception ex){stage=0;status="准备录音";MessageBox.Show(ex.Message);return;}
  if(target==null){stage=0;status="准备录音";return;}stop=false;status="连接音源";
  var worker=new Thread(delegate(){Record(target);});worker.IsBackground=true;worker.SetApartmentState(ApartmentState.MTA);worker.Start();
 }
 void Record(AppItem target){
  string work=null,msg=null;bool started=false;long frames=0;
  try{
   Directory.CreateDirectory(folder);string stem=DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss")+"_"+Guid.NewGuid().ToString("N").Substring(0,6);
   work=Path.Combine(folder,"录制中_"+stem);Directory.CreateDirectory(work);
   string a=Path.Combine(work,"call.pcm"),b=Path.Combine(work,"mic.pcm"),wav=Path.Combine(work,"通话.wav");
   try{remote=new Audio(target.Id,a);mic=new Audio(0,b);start=Audio.Clock();remote.Start();mic.Start();started=true;stage=2;status="● 正在录音";
    using(var proc=Process.GetProcessById(target.Id)){while(!stop){remote.Drain(start);mic.Drain(start);if(proc.HasExited){msg="通话应用已退出。";break;}Thread.Sleep(6);}remote.Drain(start);mic.Drain(start);}
   }catch(Exception ex){if(!started)throw;msg="录音中断："+ex.Message;}
   finally{frames=Math.Max(0,(Audio.Clock()-start)*Audio.Rate/10000000);if(remote!=null)remote.Dispose();if(mic!=null)mic.Dispose();remote=mic=null;}
   stage=3;status="正在保存";Audio.Mix(a,b,wav,frames);
   string tmp=Path.Combine(work,"输出.mp3");Encode(wav,tmp);
   latest=Path.Combine(folder,stem+".mp3");File.Move(tmp,latest);File.Delete(a);File.Delete(b);File.Delete(wav);Directory.Delete(work);work=null;
  }catch(Exception ex){msg=(started?"保存录音时遇到问题。":"无法开始录音。请检查麦克风权限、默认通信设备及 Windows 版本。")+"\n"+ex.Message+(started?"\n录音数据位于 "+work:"");if(!started&&work!=null&&Directory.Exists(work))Directory.Delete(work,true);}
  BeginInvoke((Action)delegate{stage=0;status=work==null&&started?"已保存 MP3":"准备录音";if(msg!=null)MessageBox.Show(this,msg,Nameplate);if(work==null&&started)tray.ShowBalloonTip(4000,Nameplate,"已保存 "+Path.GetFileName(latest),ToolTipIcon.Info);if(closing)Close();});
 }
 public static void Encode(string wav,string mp3){
  Mp3.Write(wav,mp3);
 }
 [STAThread] static void Main(){Application.EnableVisualStyles();Application.Run(new Radio());}
}

