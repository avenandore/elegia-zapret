using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

static class Program {
 [STAThread] static void Main(string[] args) {
  string home=AppDomain.CurrentDomain.BaseDirectory;
  if(args.Length>0&&args[0]=="--data-smoke"){
   try{LocalActions.Verify(home);var root=Path.Combine(home,"engine");var script=StockTests.Build(File.ReadAllText(Path.Combine(root,"utils","test zapret.ps1")));File.WriteAllText(Path.Combine(home,"Проверка","test-bridge.ps1"),script,new UTF8Encoding(true));}
   catch(Exception e){File.WriteAllText(Path.Combine(home,"Проверка","data-error.txt"),e.ToString());Environment.ExitCode=1;} return;
  }
  if(args.Length>0&&args[0]=="--feed-smoke"){
   try{int a,b; string ip=LocalActions.Download("ipset-service.txt",16*1024*1024);int n=LocalActions.ValidateIpList(ip);LocalActions.MergeHosts("",LocalActions.Download("hosts",2*1024*1024),out a,out b);File.WriteAllText(Path.Combine(home,"Проверка","feeds.txt"),"Official GitHub feeds validated; IPSet entries: "+n+"; hosts entries: "+a);}
   catch(Exception e){File.WriteAllText(Path.Combine(home,"Проверка","feeds.txt"),e.ToString());Environment.ExitCode=1;} return;
  }
  if(args.Length>0 && args[0]=="--smoke") { Environment.ExitCode=Engine.Smoke(home,args.Length>1?args[1]:"4"); return; }
  if(args.Length>0 && args[0]=="--archive-smoke") { 
   string result=Path.Combine(home,"archive-test.txt");
   try { 
    string temp=Path.Combine(home,"qa-"+Guid.NewGuid().ToString("N")); string eng=Path.Combine(temp,"engine");
    Directory.CreateDirectory(Path.Combine(eng,"lists")); Directory.CreateDirectory(Path.Combine(eng,"utils"));
    File.WriteAllText(Path.Combine(eng,"service.bat"),"set \"LOCAL_VERSION=0.0.1\"\r\n");
    File.WriteAllText(Path.Combine(eng,"lists","list-general-user.txt"),"test.example");
    string marker=Path.Combine(eng,"utils","youtube_ws.enabled");
    File.WriteAllText(marker,"qa-value");
    var rel=Updater.Latest(); Updater.Install(temp,rel);
    if(Engine.Version(eng)!=rel.Version || File.ReadAllText(Path.Combine(eng,"lists","list-general-user.txt"))!="test.example" || File.ReadAllText(marker)!="qa-value" || File.Exists(Path.Combine(eng,"utils","check_updates.enabled")) || Directory.GetDirectories(Path.Combine(temp,"backups")).Length!=1) throw new Exception("Staging fixture did not preserve data.");
    File.WriteAllText(result,"Verified ZIP, SHA-256, replacement, settings, copy of previous version: "+rel.Version);
   }catch(Exception e){File.WriteAllText(result,e.ToString());Environment.ExitCode=1;} return;
  }
  if(args.Length>0 && args[0]=="--check") { try { var a=Updater.Latest(); File.WriteAllText(Path.Combine(home,"check-result.txt"),a.Version+" "+a.Name+" "+a.Digest); } catch(Exception e) { File.WriteAllText(Path.Combine(home,"check-result.txt"),e.Message); Environment.ExitCode=1; } return; }
  Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
  try { if(args.Length>0&&args[0]=="--layout-smoke"){using(var d=new Dashboard(home,true)){d.VerifyLayout();}return;} if(!Bootstrap.Ready(home))return; Application.Run(new Dashboard(home)); }
  catch(Exception e) { if(args.Length>0){File.WriteAllText(Path.Combine(home,"layout-error.txt"),e.ToString());Environment.ExitCode=1;return;} MessageBox.Show(e.Message,"Elegia Zapret",MessageBoxButtons.OK,MessageBoxIcon.Error); }
 }
}

static class Engine {
 public const string Runner="service.gui.bat";
 public const string Mark="__ZG__";
 public static string Version(string dir) {
  var m=Regex.Match(File.ReadAllText(Path.Combine(dir,"service.bat"),Encoding.UTF8),@"(?im)^\s*set ""LOCAL_VERSION=([0-9]+(?:\.[0-9]+){1,3})""\s*$");
  if(!m.Success) throw new InvalidDataException("Версия в service.bat не распознана.");
  return m.Groups[1].Value;
 }
 public static void CheckPackage(string dir){
  if(!File.Exists(Path.Combine(dir,"service.bat"))||!Directory.Exists(Path.Combine(dir,"bin"))||!Directory.Exists(Path.Combine(dir,"lists"))||!Directory.Exists(Path.Combine(dir,"utils")))
   throw new IOException("В engine не найдены service.bat и папки bin, lists, utils.");
  if(!File.Exists(Path.Combine(dir,"bin","winws2.exe")))throw new IOException("В engine\bin не найден winws2.exe.");
  CheckMenu(File.ReadAllText(Path.Combine(dir,"service.bat"),Encoding.UTF8));
 }
 public static void CheckMenu(string script){
  if(script.IndexOf("raw.githubusercontent.com/Flowseal/zapret-discord-youtube/",StringComparison.OrdinalIgnoreCase)<0)
   throw new InvalidDataException("Пакет не распознан как Flowseal. Совместимость с этим форком не проверена.");
  string[] routes={"service_install","service_remove","service_status","game_switch","ipset_switch","check_updates_switch","youtube_ws_switch","replace_active_fakes","ipset_update","hosts_update","service_check_updates","service_diagnostics","run_tests"};
  for(int n=0;n<routes.Length;n++){
   var m=Regex.Matches(script,@"(?im)^\s*if\s+""%menu_choice%""=="""+(n+1)+@"""\s+goto\s+([a-z0-9_]+)\s*$");
   if(m.Count!=1||!m[0].Groups[1].Value.Equals(routes[n],StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException("Меню service.bat отличается от проверенного Flowseal. Оболочка не запустит неизвестные действия.");
  }
 }
 public static string Build(string dir) {
  CheckPackage(dir);
  var lines=File.ReadAllLines(Path.Combine(dir,"service.bat"),new UTF8Encoding(false,true));
  var result=new List<string>(); int menus=0;
  bool fakes=false;
  foreach(string line in lines) {
   string t=line.Trim();
   if(t.Equals(":replace_active_fakes_prompt",StringComparison.OrdinalIgnoreCase)) { fakes=true; }
   if(t.Equals("echo Fake files:",StringComparison.OrdinalIgnoreCase) && fakes) { result.Add("echo "+Mark+"FAKEFILES"); }
   if(Regex.IsMatch(t,@"^cls(?:\s*>\s*nul)?$",RegexOptions.IgnoreCase)) { result.Add("echo "+Mark+"CLEAR"); continue; }
   if(Regex.IsMatch(t,@"^pause(?:\s*>\s*nul)?$",RegexOptions.IgnoreCase)) { result.Add("echo "+Mark+"PAUSE"); result.Add("set /p __zg_pause="); continue; }
   var m=Regex.Match(t,@"^set\s+/p\s+""([A-Za-z0-9_]+)=([^""]*)""\s*$",RegexOptions.IgnoreCase);
   if(m.Success) {
    string key=m.Groups[1].Value; if(key=="menu_choice") menus++;
    string prompt=m.Groups[2].Value.Trim().Replace("(","^(").Replace(")","^)").Replace("&","^&").Replace("<","^<").Replace(">","^>");
    result.Add("echo "+Mark+"ASK:"+key+":"+prompt); result.Add("set /p "+key+"=");
    if(key=="replace_choice") { fakes=false; }
    continue;
   }
   if(t.StartsWith("set /p ",StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("В этой версии появился неизвестный тип запроса.");
   result.Add(line);
  }
  if(menus!=1) throw new InvalidDataException("Не удалось распознать штатное меню service.bat.");
  return String.Join("\r\n",result)+"\r\n";
 }
 public static Process Start(string dir) {
  File.WriteAllText(Path.Combine(dir,Runner),Build(dir),new UTF8Encoding(false));
  var i=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/d /q /c "+Runner+" admin");
  i.WorkingDirectory=dir; i.UseShellExecute=false; i.CreateNoWindow=true;
  i.RedirectStandardInput=true; i.RedirectStandardOutput=true; i.RedirectStandardError=true;
  i.StandardOutputEncoding=Encoding.GetEncoding(866); i.StandardErrorEncoding=i.StandardOutputEncoding;
  i.EnvironmentVariables["NO_UPDATE_CHECK"]="1";
  var p=new Process(); p.StartInfo=i; p.EnableRaisingEvents=true; return p;
 }
 public static int Smoke(string home,string arg) {
  var log=new List<string>();
  try {
   if(arg!="4"&&arg!="7") return 3;
   string dir=Path.Combine(home,"engine");
   using(var p=Start(dir)) {
    var errors=new StringBuilder(); p.ErrorDataReceived+=(sender,eventArgs)=>{if(eventArgs.Data!=null)lock(errors)errors.AppendLine(eventArgs.Data);}; p.Start(); p.StandardInput.AutoFlush=true; p.BeginErrorReadLine();
    var read=Task.Factory.StartNew(() => {
     string line; bool selected=false;
     while((line=p.StandardOutput.ReadLine())!=null) {
      log.Add(line);
      if(line.StartsWith(Mark+"ASK:menu_choice")) { if(!selected) { if(!log.Any(x=>x.TrimStart().StartsWith("13."))) throw new Exception("Main menu missing action 13"); p.StandardInput.WriteLine(arg); selected=true; } else { p.StandardInput.WriteLine("0"); break; } }
      else if(line.StartsWith(Mark+"ASK:")) { if(!selected) throw new Exception("Unexpected prompt"); p.StandardInput.WriteLine("0"); }
      else if(line.StartsWith(Mark+"PAUSE")) p.StandardInput.WriteLine("1");
     }
    });
    if(!read.Wait(12000)) { try {p.Kill();} catch{} throw new Exception("Smoke timeout"); }
    if(!p.WaitForExit(2500)) {try{p.Kill();}catch{} throw new Exception("Batch did not exit");}
    lock(errors) if(errors.Length>0) log.Add(errors.ToString());
    if(!log.Any(x=>x.StartsWith(Mark+"ASK:menu_choice")) || (!log.Any(x=>x.StartsWith(Mark+"ASK:")&&!x.StartsWith(Mark+"ASK:menu_choice")))) throw new Exception("No submenu");
   }
   File.WriteAllLines(Path.Combine(home,"smoke-"+arg+".txt"),log); return 0;
  } catch(Exception e) { log.Add(e.ToString()); File.WriteAllLines(Path.Combine(home,"smoke-"+arg+".txt"),log); return 1; }
 }
}
sealed class Pick { public string Id, Caption; public Pick(string id,string x){Id=id;Caption=x;} }

static class Theme {
 public static readonly Color Bg=Color.FromArgb(11,13,16), Panel=Color.FromArgb(18,21,26), Card=Color.FromArgb(24,28,34), Hover=Color.FromArgb(31,36,44), Accent=Color.FromArgb(94,234,212), Text=Color.White, Secondary=Color.FromArgb(160,168,180), Muted=Color.FromArgb(107,114,128), Line=Color.FromArgb(37,42,50), Danger=Color.FromArgb(239,68,68);
 public static readonly Color AccentSoft=Color.FromArgb(27,46,49), AccentBorder=Color.FromArgb(62,115,111);
}
sealed class Surface : Panel {
 public Color Fill=Theme.Card;
 public int Radius=12;
 public Surface(){DoubleBuffered=true;ResizeRedraw=true;}
 protected override void OnPaintBackground(PaintEventArgs e){
  base.OnPaintBackground(e);if(Width<6||Height<8)return;
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var skin=SoftButton.PathFor(new Rectangle(0,0,Width-1,Height-1),Radius))
  using(var brush=new SolidBrush(Fill))using(var border=new Pen(Theme.Line)){g.FillPath(brush,skin);g.DrawPath(border,skin);}
 }
}
sealed class BrandMark : Control{
 public BrandMark(){DoubleBuffered=true;ResizeRedraw=true;}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent.BackColor);
  using(var r=SoftButton.PathFor(new Rectangle(0,0,Width-1,Height-1),10))using(var b=new SolidBrush(Theme.Accent))g.FillPath(b,r);
  using(var f=new Font("Segoe UI Semibold",18))TextRenderer.DrawText(g,"E",f,ClientRectangle,Theme.Bg,TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
 }
}
sealed class SoftButton : Button {
 public string Detail="", IconKind="";
 public bool Selected=false, Sidebar=false, Navigate=true, Danger=false, Primary=false, Back=false, DangerSolid=false;
 public int Radius=12;
 bool over=false,pressed=false;
 public SoftButton(){
  DoubleBuffered=true;ResizeRedraw=true;Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
 }
 public static GraphicsPath PathFor(Rectangle r,int radius){
  var p=new GraphicsPath();int d=Math.Max(2,Math.Min(radius*2,Math.Min(r.Width,r.Height)));
  p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
  p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
 }
 protected override void OnMouseEnter(EventArgs e){over=true;base.OnMouseEnter(e);Invalidate();}
 protected override void OnMouseLeave(EventArgs e){over=false;pressed=false;base.OnMouseLeave(e);Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){pressed=true;base.OnMouseDown(e);Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){pressed=false;base.OnMouseUp(e);Invalidate();}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){pressed=false;base.OnLostFocus(e);Invalidate();}
 protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter){pressed=true;Invalidate();}base.OnKeyDown(e);}
 protected override void OnKeyUp(KeyEventArgs e){pressed=false;base.OnKeyUp(e);Invalidate();}
 public void VerifyPrimaryFeedback(){
  if(!Primary||!Enabled)throw new InvalidOperationException("Not a primary action.");
  bool oldOver=over,oldPress=pressed;
  try{
   using(var bmp=new Bitmap(Width,Height)){
    over=true;pressed=false;DrawToBitmap(bmp,ClientRectangle);
    if(bmp.GetPixel(Width/2,8).ToArgb()!=Theme.AccentSoft.ToArgb())throw new Exception("Primary hover feedback missing.");
    pressed=true;DrawToBitmap(bmp,ClientRectangle);
    if(bmp.GetPixel(Width/2,8).ToArgb()!=Theme.Accent.ToArgb())throw new Exception("Primary pressed feedback missing.");
   }
  }finally{over=oldOver;pressed=oldPress;Invalidate();}
 }
 void DrawGlyph(Graphics g,Rectangle r,Color color){
  var state=g.Save();g.TranslateTransform(r.X+8,r.Y+8);
  float scale=(r.Width-16)/24f;g.ScaleTransform(scale,scale);
  using(var p=new Pen(color,1.8f)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
   if(IconKind=="service")g.DrawPolygon(p,new[]{new Point(13,1),new Point(4,13),new Point(11,13),new Point(10,23),new Point(20,10),new Point(13,10)});
   else if(IconKind=="filters"){g.DrawLine(p,3,5,21,5);g.DrawLine(p,3,12,21,12);g.DrawLine(p,3,19,21,19);using(var b=new SolidBrush(Theme.AccentSoft)){foreach(var q in new[]{new Point(8,5),new Point(16,12),new Point(10,19)}){g.FillEllipse(b,q.X-3,q.Y-3,6,6);g.DrawEllipse(p,q.X-3,q.Y-3,6,6);}}}
   else {g.DrawLines(p,new[]{new Point(17,2),new Point(21,3),new Point(17,7),new Point(17,10),new Point(21,10),new Point(23,7),new Point(22,13),new Point(17,16),new Point(13,15),new Point(5,23),new Point(1,19),new Point(9,11),new Point(8,7),new Point(11,3),new Point(17,2)});}
  }g.Restore(state);
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;var surface=Parent as Surface;g.Clear(surface!=null?surface.Fill:Parent==null?Theme.Bg:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
  if(Width<15||Height<16)return;
  bool hot=Enabled&&over,down=Enabled&&pressed,focus=Enabled&&Focused&&ShowFocusCues;
  Color fg=Enabled?(Danger?Theme.Danger:Theme.Text):Theme.Muted;
  Color edge=Selected?Theme.AccentBorder:(hot||focus)?Theme.AccentBorder:Theme.Line;
  Color fill=Selected?Theme.AccentSoft:hot&&!down?Theme.Hover:Theme.Card;
  if(Back){fill=Theme.Bg;fg=Enabled?(hot?Theme.Text:Theme.Secondary):Theme.Muted;edge=hot||focus?Theme.AccentBorder:Theme.Line;}
  if(Danger){edge=hot||focus?Theme.Danger:Theme.Line;if(DangerSolid){fill=hot?Color.FromArgb(72,34,41):Color.FromArgb(48,27,34);edge=Color.FromArgb(118,49,58);}}
  if(Primary&&Enabled){if(down){fill=Theme.Accent;edge=Theme.Accent;fg=Theme.Bg;}else if(hot||focus){fill=Theme.AccentSoft;edge=Theme.AccentBorder;fg=Theme.Accent;}}
  var box=new Rectangle(0,down?2:hot?0:1,Width-1,Height-4);
  using(var face=PathFor(box,Radius))using(var brush=new SolidBrush(fill))using(var pen=new Pen(edge)){g.FillPath(brush,face);g.DrawPath(pen,face);}
  var flags=TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis;
  if(Sidebar){
   var icon=new Rectangle(12,(Height-38)/2,38,38);
   using(var r=PathFor(icon,10))using(var b=new SolidBrush(Selected||hot?Theme.AccentSoft:Theme.Line))g.FillPath(b,r);
   DrawGlyph(g,icon,Enabled?Theme.Accent:Theme.Muted);
   TextRenderer.DrawText(g,Text,Font,new Rectangle(63,0,Width-73,Height),Selected?Theme.Accent:fg,flags|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
   if(Selected)using(var b=new SolidBrush(Theme.Accent))g.FillRectangle(b,(Width-28)/2,Height-5,28,3);
  } else if(Detail.Length==0){
   TextRenderer.DrawText(g,Text,Font,new Rectangle(12,2,Math.Max(1,Width-24),Height-4),Selected&&!Danger?Theme.Accent:fg,flags|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
  }else{
   int tw=Math.Max(1,Width-52),y=box.Top+15;
   TextRenderer.DrawText(g,Text,Font,new Rectangle(20,y,tw,23),fg,flags|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
   using(var small=new Font("Segoe UI",9.25f))TextRenderer.DrawText(g,Detail,small,new Rectangle(20,y+26,tw,Math.Max(18,box.Height-39)),Theme.Secondary,flags|TextFormatFlags.WordBreak);
   if(Navigate)using(var pen=new Pen(hot?Theme.Accent:Theme.Muted,1.7f)){int x=box.Right-17,h=box.Top+box.Height/2;g.DrawLines(pen,new[]{new Point(x-4,h-4),new Point(x,h),new Point(x-4,h+4)});}
  }
 }
}
sealed class Dashboard : Form {
 readonly string home,dir;
 readonly Label head=new Label(), status=new Label(), query=new Label(), badge=new Label(), currentProfile=new Label();
 readonly List<Label> stateValues=new List<Label>();
 readonly FlowLayoutPanel buttons=new FlowLayoutPanel();
 readonly Panel queryHeader=new Panel();
 SettingsSwitch headerSwitch;
 readonly List<SoftButton> nav=new List<SoftButton>();
 readonly Queue<string> recent=new Queue<string>();
 readonly System.Windows.Forms.Timer updates=new System.Windows.Forms.Timer{Interval=21600000};
 readonly System.Windows.Forms.Timer profilePoll=new System.Windows.Forms.Timer{Interval=3000}; readonly ToolTip profileHint=new ToolTip();
 readonly SoftButton check=new SoftButton(), elevate=new SoftButton();
 readonly List<Pick> choices=new List<Pick>(), types=new List<Pick>();
 Pick[] menuPicks=new Pick[0];
 readonly bool admin=new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
 Process proc; bool mainMenu, updating, captureFiles, closing; Release offered; string lastCheck="", noticed="", outcome="";
 int section=0, activeAction=-1; bool inlineBatch,removeAfterProfile; string lastDiagnostic="", lastTestReport="";
 static readonly Color Bg=Theme.Bg, Side=Theme.Panel, Fg=Theme.Text, Accent=Theme.Accent, Muted=Theme.Secondary;
 static readonly string[] Parts={"Служба","Фильтры","Обновления","Инструменты"};
 static readonly string[] Descs={"Запуск, управление и состояние службы Zapret.","Игровые порты, IPSet, режим YouTube и активные шаблоны.","Версия Zapret, списки и настройки автоматической проверки.","Диагностика подключения и штатные проверки."};
 static readonly string[] ActionDescriptions={"","Выбрать профиль и установить службу","Остановить и удалить службы Zapret","Проверить службу, драйвер и процесс","Настроить диапазоны TCP и UDP","Выбрать режим фильтрации адресов","Проверять GitHub при запуске и в фоне","Выбрать режим для YouTube","Выбрать шаблон для Discord или игр","Скачать актуальный список адресов","Обновить системный файл hosts","Проверить релизы GitHub и установить новую версию","Проверить возможные конфликты","Открыть штатные проверки профиля"};
 public Dashboard(string h,bool preview=false) {
  home=h; dir=Path.Combine(home,"engine");
  Text="Elegia Zapret"; Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); MinimumSize=new Size(810,590); Size=new Size(1080,720); StartPosition=FormStartPosition.CenterScreen;
  Font=new Font("Segoe UI",10); BackColor=Bg; ForeColor=Fg;
  var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Margin=new Padding(0),BackColor=Bg};
  grid.RowStyles.Add(new RowStyle(SizeType.Absolute,142));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.RowStyles.Add(new RowStyle(SizeType.Absolute,42));
  var top=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(28,12,28,12),Margin=new Padding(0),BackColor=Side};
  top.RowStyles.Add(new RowStyle(SizeType.Absolute,51));top.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var brand=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),BackColor=Side};
  var emblem=new BrandMark{Location=new Point(0,3),Size=new Size(38,38)};brand.Controls.Add(emblem);
  var title=new Label{Text="Elegia Zapret",AutoSize=true,Location=new Point(50,1),Font=new Font("Segoe UI Semibold",12),ForeColor=Fg};brand.Controls.Add(title);
  var sub=new Label{Text="Управление Zapret",AutoSize=true,Location=new Point(50,26),Font=new Font("Segoe UI",9),ForeColor=Theme.Muted};brand.Controls.Add(sub);
  var profileBlock=new Surface{Size=new Size(240,42),BackColor=Side,Anchor=AnchorStyles.Top|AnchorStyles.Right,Radius=12};
  currentProfile.Dock=DockStyle.Fill;currentProfile.Padding=new Padding(12,0,12,0);currentProfile.ForeColor=Muted;currentProfile.BackColor=Color.Transparent;currentProfile.TextAlign=ContentAlignment.MiddleLeft;currentProfile.AutoEllipsis=true;currentProfile.Font=new Font("Segoe UI Semibold",10);
  shelfProfile("Проверяю…",false);profileBlock.Controls.Add(currentProfile);brand.Controls.Add(profileBlock);
  brand.Resize+=(s,e)=>profileBlock.Location=new Point(Math.Max(0,brand.ClientSize.Width-profileBlock.Width),1);
  top.Controls.Add(brand,0,0);
  var tabs=new FlowLayoutPanel{Dock=DockStyle.Fill,BackColor=Side,Margin=new Padding(0,8,0,0),WrapContents=false};
  string[] glyphs={"service","filters","tools"};int[] map={0,1,3};
  for(int i=0;i<map.Length;i++){
   int idx=map[i];var item=new SoftButton{Text=Parts[idx],IconKind=glyphs[i],Sidebar=true,Width=194,Height=58,Radius=14,Margin=new Padding(0,0,12,0),Font=new Font("Segoe UI Semibold",10.5f)};
   item.AccessibleName=Parts[idx];item.Click+=(s,e)=>{if(mainMenu&&!updating){section=idx;ShowMain();}};nav.Add(item);tabs.Controls.Add(item);
  }
  top.Controls.Add(tabs,0,1);grid.Controls.Add(top,0,0);
  var pane=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,ColumnCount=1,Padding=new Padding(40,26,40,12),Margin=new Padding(0),BackColor=Bg};
  pane.RowStyles.Add(new RowStyle(SizeType.Absolute,28));pane.RowStyles.Add(new RowStyle(SizeType.Absolute,44));pane.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  head.Text="ПАНЕЛЬ УПРАВЛЕНИЯ";head.Dock=DockStyle.Fill;head.Font=new Font("Segoe UI",8.5f);head.ForeColor=Muted;head.TextAlign=ContentAlignment.MiddleLeft;
  query.Dock=DockStyle.None;query.TextAlign=ContentAlignment.MiddleLeft;query.Text="Загрузка меню…";query.ForeColor=Muted;query.AutoEllipsis=true;
  queryHeader.Dock=DockStyle.Fill;queryHeader.Margin=new Padding(0,0,9,0);queryHeader.BackColor=Bg;queryHeader.Controls.Add(query);queryHeader.Resize+=(sender,e)=>LayoutToolsHeader();
  buttons.Dock=DockStyle.Fill;buttons.AutoScroll=true;buttons.WrapContents=true;buttons.BackColor=Bg;buttons.Margin=new Padding(0);buttons.Padding=new Padding(0,0,0,5);
  buttons.Resize+=(s,e)=>FitCards();
  var footer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,BackColor=Side,Margin=new Padding(0),Padding=new Padding(40,0,40,0)};
  footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
  status.Dock=DockStyle.Fill;status.AutoEllipsis=true;status.TextAlign=ContentAlignment.MiddleLeft;status.ForeColor=Muted;status.Font=new Font("Segoe UI",9);
  badge.AutoSize=true;badge.Dock=DockStyle.Fill;badge.TextAlign=ContentAlignment.MiddleRight;badge.ForeColor=Muted;badge.Font=new Font("Segoe UI",9);
  footer.Controls.Add(status,0,0);footer.Controls.Add(badge,1,0);grid.Controls.Add(footer,0,2);
  pane.Controls.Add(head,0,0);pane.Controls.Add(queryHeader,0,1);pane.Controls.Add(buttons,0,2);grid.Controls.Add(pane,0,1);Controls.Add(grid);
  check.Text="Проверить обновления";check.Enabled=true;
  elevate.Enabled=!admin;
  updates.Tick+=async(s,e)=>{if(mainMenu && File.Exists(Path.Combine(dir,"utils","check_updates.enabled"))) await Check(false);};
  profilePoll.Tick+=(s,e)=>{RefreshProfile();RefreshServiceChips();};
  if(!preview)Shown+=async (s,e)=>{ OpenEngine(); RefreshProfile(); profilePoll.Start(); updates.Start(); if(File.Exists(Path.Combine(dir,"utils","check_updates.enabled"))) await Check(false); };
  FormClosing+=(s,e)=>{ if(updating){e.Cancel=true;return;} if(proc!=null&&!proc.HasExited&&!mainMenu&&MessageBox.Show(this,"Действие ещё открыто. Всё равно закрыть интерфейс?","Elegia Zapret",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){e.Cancel=true;return;} closing=true; profilePoll.Stop(); updates.Stop(); StopEngine(); };
  RefreshStatus();
 }
 SoftButton FindBack(){
  Application.DoEvents();var b=buttons.Controls.OfType<Panel>().SelectMany(x=>x.Controls.OfType<SoftButton>()).Single(x=>x.Back);
  if(Math.Abs(b.Left+b.Width/2-b.Parent.ClientSize.Width/2)>1)throw new Exception("Back button not centered.");return b;
 }
 void CaptureOption(string folder,string name){Application.DoEvents();using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,new Rectangle(0,0,b.Width,b.Height));b.Save(Path.Combine(folder,name),System.Drawing.Imaging.ImageFormat.Png);}}
 public void VerifyLayout(){
  string checkDir=Path.Combine(home,"Проверка");Directory.CreateDirectory(checkDir);
  string engine=Path.Combine(home,"engine");Engine.CheckPackage(engine);
  string bad=File.ReadAllText(Path.Combine(engine,"service.bat"),Encoding.UTF8).Replace("goto service_install","goto service_remove");
  bool refused=false;try{Engine.CheckMenu(bad);}catch(InvalidDataException){refused=true;}
  if(!refused)throw new Exception("Different service action was not rejected.");
  refused=false;try{Engine.CheckPackage(Path.Combine(checkDir,"no-engine-fixture"));}catch(IOException){refused=true;}
  if(!refused)throw new Exception("Missing engine was not rejected.");
  menuPicks=Enumerable.Range(0,14).Select(k=>new Pick(k.ToString(),Names[k])).ToArray();
  Size=new Size(1080,720);StartPosition=FormStartPosition.Manual;Location=new Point(-11500,-11500);ShowInTaskbar=false;
  Show();Application.DoEvents();
  shelfProfile("Не запущен",false); if(currentProfile.Text!="Не запущен"||currentProfile.ForeColor!=Muted)throw new Exception("Inactive profile rendering failed");
  shelfProfile(ProfileName("general (ALT3).bat"),true); if(currentProfile.Text!="general (ALT3)"||currentProfile.ForeColor!=Accent)throw new Exception("Active profile rendering failed");
  int[] expected={admin?2:3,4,4,3};
  for(int n=0;n<4;n++){
   if(n==0||n==2){section=n;ShowMain();}else nav[n==3?2:n].PerformClick();
   Application.DoEvents();
   if(section!=n||buttons.Controls.Count!=expected[n]||head.Text!="ПАНЕЛЬ УПРАВЛЕНИЯ"||!head.Visible||((TableLayoutPanel)head.Parent).GetRowHeights()[0]!=28||!nav[n==2||n==3?2:n].Selected||!buttons.Controls.OfType<SoftButton>().All(c=>c.Right<=buttons.ClientSize.Width))
    throw new Exception("Layout navigation failed in "+Parts[n]);
   using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,bitmap.Width,bitmap.Height));bitmap.Save(Path.Combine(checkDir,new[]{"Actions-Service.png","Actions-Filters.png","Actions-Updates.png","Actions-Tools.png"}[n]),System.Drawing.Imaging.ImageFormat.Png);}
  }
  section=0;ShowMain();if(stateValues.Count!=3||stateValues.Any(x=>x.Bottom>x.Parent.ClientSize.Height||x.Width>x.Parent.ClientSize.Width)||nav.Count!=3||nav.Any(x=>String.IsNullOrEmpty(x.IconKind)))throw new Exception("Mint status chips or vector navigation missing.");
  for(int n=0;n<3;n++){Width=n==0?810:n==1?1080:1400;Application.DoEvents();FitCards();if(buttons.Controls.Cast<Control>().Any(c=>c.Right>buttons.ClientSize.Width))throw new Exception("Responsive cards overflow.");}Width=1080;
  section=1;ShowMain();IpsetPicker();if(!buttons.Controls.OfType<TableLayoutPanel>().SelectMany(c=>c.Controls.OfType<MintPicker>()).Any(x=>x.Items.Count==3))throw new Exception("IPSet picker missing.");
  var ipPicker=buttons.Controls.OfType<TableLayoutPanel>().SelectMany(c=>c.Controls.OfType<MintPicker>()).Single();
  for(int n=0;n<18;n++){
   ipPicker.PerformClick();Application.DoEvents();
   if(!ipPicker.OptionsPanel.Visible)throw new Exception("Dropdown did not open.");
   if(n%2==0){ipPicker.CommitChoice(n%3); if(ipPicker.SelectedIndex!=n%3)throw new Exception("Dropdown choice failed.");}
   else ipPicker.PerformClick();
   Application.DoEvents();
   if(ipPicker.OptionsPanel.Visible||ipPicker.OptionsPanel.IsDisposed)throw new Exception("Dropdown did not close cleanly.");
  }
  ipPicker.PerformClick();CaptureOption(checkDir,"Inline-IPSet.png");ipPicker.PerformClick();
  if(head.Text!="ПАНЕЛЬ УПРАВЛЕНИЯ")throw new Exception("Duplicate subpage heading.");FindBack();CaptureOption(checkDir,"Actions-IPSet.png");ShowMain();BundledFiles();if(buttons.Controls.OfType<TableLayoutPanel>().SelectMany(c=>c.Controls.OfType<MintPicker>()).Count()!=2)throw new Exception("Template picker missing.");
  FindBack();CaptureOption(checkDir,"Actions-Templates.png");section=0;ShowMain();ServiceReport();if(buttons.Controls.Count!=4)throw new Exception("Status needs one back action and three read-only rows.");FindBack().PerformClick();if(section!=0||head.Text!="ПАНЕЛЬ УПРАВЛЕНИЯ")throw new Exception("Status back failed.");
  section=3;ShowMain();if(headerSwitch==null||!headerSwitch.Visible||!headerSwitch.Compact||headerSwitch.Parent!=queryHeader||query.Right>headerSwitch.Left||buttons.Controls.OfType<SettingsSwitch>().Any())throw new Exception("Compact header switch missing.");
  section=3;ShowMain();var diagnostic=buttons.Controls.OfType<Surface>().SelectMany(c=>c.Controls.OfType<SoftButton>()).Single(b=>b.Text=="Запустить диагностику");if(!diagnostic.Primary||diagnostic.Right>diagnostic.Parent.ClientSize.Width)throw new Exception("Inline diagnostics button missing.");using(var image=new Bitmap(diagnostic.Width,diagnostic.Height)){diagnostic.DrawToBitmap(image,diagnostic.ClientRectangle);if(image.GetPixel(0,0).ToArgb()!=Theme.Card.ToArgb())throw new Exception("Diagnostic button background mismatch.");}diagnostic.PerformClick();if(!mainMenu||section!=3||String.IsNullOrEmpty(lastDiagnostic))throw new Exception("Diagnostics did not complete on Tools page.");CaptureOption(checkDir,"Actions-Diagnostics.png");lastDiagnostic="";ShowMain();TestSetup();if(headerSwitch!=null)throw new Exception("Switch persisted on a subpage.");FindBack();CaptureOption(checkDir,"Actions-Tests.png");if(buttons.Controls.OfType<TableLayoutPanel>().SelectMany(c=>c.Controls.OfType<MintPicker>()).Count()!=2)throw new Exception("Tests picker missing.");
  section=1;ShowMain();
  choices.AddRange(new[]{new Pick("1","TCP and UDP"),new Pick("2","TCP"),new Pick("3","UDP"),new Pick("4","Change TCP port range (current: 1024-65535)"),new Pick("5","Change UDP port range (current: 1024-65535)"),new Pick("6","Change TCP and UDP port ranges"),new Pick("7","Disable"),new Pick("0","Back")});
  RenderPrompt("GameFilterChoice","");if(mainMenu||nav[0].Enabled)throw new Exception("Submenu guard failed");FindBack();
  if(!buttons.Controls.OfType<SoftButton>().Any(x=>x.Text=="Выключить"&&x.DangerSolid&&Object.Equals(x.Tag,"full")))throw new Exception("Danger button missing.");
  CaptureOption(checkDir,"Actions-Game.png");
  ShowMain();section=0;activeAction=1;choices.AddRange(new[]{new Pick("1","general (ALT).bat"),new Pick("2","general (SIMPLE FAKE).bat"),new Pick("0","Back")});RenderPrompt("choice","");FindBack();
  var actions=buttons.Controls.OfType<TableLayoutPanel>().SelectMany(x=>x.Controls.OfType<FlowLayoutPanel>()).SelectMany(x=>x.Controls.OfType<SoftButton>()).ToArray();
  if(actions.Length!=2||!actions[0].Primary||!actions[1].Danger)throw new Exception("Profile action row missing.");actions[0].VerifyPrimaryFeedback();
  CaptureOption(checkDir,"Actions-Profile.png");
  ShowMain();
  if(!nav[0].Enabled||head.Text!="ПАНЕЛЬ УПРАВЛЕНИЯ")throw new Exception("Navigation did not resume");
  using(var example=new SettingsSwitch{Text="Animation",Width=330,Height=91,ForceAnimationForPreview=true}){
   buttons.Controls.Add(example);var h=example.Handle;
   example.Checked=true;System.Threading.Thread.Sleep(82);Application.DoEvents();
   if(example.KnobPosition<=0.01f||example.KnobPosition>=0.99f)throw new Exception("Switch should pass through the middle.");
   System.Threading.Thread.Sleep(170);Application.DoEvents();
   if(example.KnobPosition<0.99f)throw new Exception("Switch does not reach ON.");
   example.Checked=false;System.Threading.Thread.Sleep(240);Application.DoEvents();
   if(example.KnobPosition>0.01f)throw new Exception("Switch does not reach OFF.");
   buttons.Controls.Remove(example);
  }
  File.WriteAllText(Path.Combine(checkDir,"layout.txt"),"Verified one static kicker on every page, inline diagnostics, centered Back rows, service/game actions and primary hover/pressed colors, compact tools switch, navigation, card placement and screenshots.");
  Hide();
 }
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
 static extern int DwmSetWindowAttribute(IntPtr h,int id,ref int value,int size);
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);int dark=1,rounded=2;
  try { if(DwmSetWindowAttribute(Handle,20,ref dark,4)!=0)DwmSetWindowAttribute(Handle,19,ref dark,4); DwmSetWindowAttribute(Handle,33,ref rounded,4); }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
 }
 void shelfProfile(string title,bool active){
  if(currentProfile.Text!=title){currentProfile.Text=title;profileHint.SetToolTip(currentProfile,title);}
  currentProfile.ForeColor=active?Accent:Muted;
  currentProfile.AccessibleName="Активный профиль: "+title;
 }
 static string ProfileName(string raw){
  string value=(raw??"").Trim().Trim('"');
  try{value=Path.GetFileName(value);}catch(ArgumentException){}
  if(value.EndsWith(".bat",StringComparison.OrdinalIgnoreCase))value=value.Substring(0,value.Length-4);
  return value.Trim();
 }
 void RefreshProfile(){
  try{
   string strategy=""; bool registered;
   using(var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\zapret")){
    registered=key!=null;
    if(registered)strategy=ProfileName(Convert.ToString(key.GetValue("zapret-discord-youtube","")));
   }
   if(registered)using(var svc=new System.ServiceProcess.ServiceController("zapret")){
    var state=svc.Status;
    if(state==System.ServiceProcess.ServiceControllerStatus.Running){shelfProfile(strategy.Length>0?strategy:"Имя не определено",true);return;}
    if(state==System.ServiceProcess.ServiceControllerStatus.StartPending){shelfProfile("Служба запускается…",false);return;}
    if(state==System.ServiceProcess.ServiceControllerStatus.StopPending){shelfProfile("Служба останавливается…",false);return;}
   }
   int count=Process.GetProcessesByName("winws").Length+Process.GetProcessesByName("winws2").Length;
   shelfProfile(count>0?"Запущен вручную":"Не запущен",false);
  }catch(Exception e){
   if(e is InvalidOperationException||e is System.ComponentModel.Win32Exception||e is System.Security.SecurityException||e is UnauthorizedAccessException){shelfProfile("Статус недоступен",false);}
   else throw;
  }
 }
 static readonly string[] IpsetNames={"Выключен (none)","Все адреса (any)","Загруженный список (loaded)"};
 void ReturnPage(string message){lastCheck=message;ShowMain();RefreshStatus();RefreshProfile();}
 void Rights(){MessageBox.Show(this,"Открой Elegia Zapret с правами администратора. Это можно сделать в разделе «Служба».","Elegia Zapret");}
 string State(string name){
  try{using(var svc=new System.ServiceProcess.ServiceController(name)){
   var v=svc.Status;
   if(v==System.ServiceProcess.ServiceControllerStatus.Running)return "Запущена";
   if(v==System.ServiceProcess.ServiceControllerStatus.Stopped)return "Остановлена";
   if(v==System.ServiceProcess.ServiceControllerStatus.StartPending)return "Запускается";
   if(v==System.ServiceProcess.ServiceControllerStatus.StopPending)return "Останавливается";
   return v.ToString();
  }}catch(InvalidOperationException e){var w=e.InnerException as System.ComponentModel.Win32Exception;return w!=null&&w.NativeErrorCode==1060?"Не установлена":"Недоступна";}
  catch(System.ComponentModel.Win32Exception){return "Недоступна";}
 }
 void InfoRow(string label,string value){
  var card=new Panel{BackColor=Bg,Height=62,Width=570,Margin=new Padding(5,0,9,6),Tag="full"};card.Paint+=(sender,e)=>{using(var pen=new Pen(Color.FromArgb(37,42,50)))e.Graphics.DrawLine(pen,20,card.Height-3,Math.Max(20,card.Width-20),card.Height-3);};
  var a=new Label{Text=label,Location=new Point(20,12),Size=new Size(220,23),BackColor=Color.Transparent,ForeColor=Fg,Font=new Font("Segoe UI Semibold",11),AutoEllipsis=true};
  var b=new Label{Text=value,Location=new Point(20,37),Size=new Size(490,22),BackColor=Color.Transparent,ForeColor=Muted,AutoEllipsis=true};
  card.Controls.Add(a);card.Controls.Add(b);card.SizeChanged+=(s,e)=>b.Width=Math.Max(120,card.ClientSize.Width-42);
  buttons.Controls.Add(card);buttons.SetFlowBreak(card,true);FitCards();
 }
 void OpenReport(){
  if(String.IsNullOrEmpty(lastTestReport)||!File.Exists(lastTestReport))return;
  try { Process.Start("notepad.exe","\""+lastTestReport+"\""); }catch(Exception e){lastCheck=e.Message;RefreshStatus();}
 }
 void DiagnosticCard(){
  var card=new Surface{Width=600,Height=85,Tag="full",Radius=18,BackColor=Bg,Margin=new Padding(0,0,9,10)};
  var title=new Label{Text="Диагностика",Location=new Point(20,18),Size=new Size(220,22),ForeColor=Fg,BackColor=Color.Transparent,Font=new Font("Segoe UI Semibold",10.5f),AutoEllipsis=true};
  var detail=new Label{Text="Проверить возможные конфликты",Location=new Point(20,44),Size=new Size(280,24),ForeColor=Muted,BackColor=Color.Transparent,Font=new Font("Segoe UI",9.5f),AutoEllipsis=true};
  var start=new SoftButton{Text="Запустить диагностику",AccessibleName="Запустить диагностику",Primary=true,Navigate=false,Width=190,Height=44,Font=new Font("Segoe UI Semibold",10.5f),BackColor=Theme.Card};
  start.Click+=(sender,e)=>Diagnose();
  card.Controls.Add(title);card.Controls.Add(detail);card.Controls.Add(start);
  Action fit=()=>{start.Location=new Point(Math.Max(20,card.ClientSize.Width-start.Width-20),(card.Height-start.Height)/2);title.Width=detail.Width=Math.Max(1,start.Left-36);};
  card.Resize+=(sender,e)=>fit();fit();buttons.Controls.Add(card);buttons.SetFlowBreak(card,true);FitCards();
 }
 void Diagnose(){
  string service=State("zapret"),divert=State("WinDivert"); string cfg=File.Exists(Path.Combine(dir,"bin","winws2.exe"))?"Движок найден":"Не найден winws2.exe";
  lastDiagnostic="Zapret: "+service.ToLowerInvariant()+". WinDivert: "+divert.ToLowerInvariant()+". "+cfg+".";
  ReturnPage("Диагностика завершена. Настройки не изменены.");
 }
 TableLayoutPanel PickerForm(){
  var form=new TableLayoutPanel{ColumnCount=1,RowCount=0,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Width=460,MinimumSize=new Size(460,0),MaximumSize=new Size(460,0),Margin=new Padding(3),Padding=new Padding(5,0,10,5),BackColor=Bg,Tag="full"};
  form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  buttons.Controls.Add(form);buttons.SetFlowBreak(form,true);FitCards();return form;
 }
 void FormRow(TableLayoutPanel form,Control c){
  int row=form.RowCount++;form.RowStyles.Add(new RowStyle(SizeType.AutoSize)); c.Dock=DockStyle.Fill;form.Controls.Add(c,0,row);
 }
 MintPicker Picker(TableLayoutPanel form,string title,IEnumerable<string> options,int selected){
  var l=new Label{Text=title,ForeColor=Fg,BackColor=Bg,Height=25,Margin=new Padding(8,3,7,0),Font=new Font("Segoe UI Semibold",10.5f)};
  FormRow(form,l);
  var pick=new MintPicker{AccessibleName=title};pick.Items.AddRange(options.Select(x=>(object)x).ToArray());
  if(pick.Items.Count>0)pick.SelectedIndex=Math.Min(Math.Max(selected,0),pick.Items.Count-1);
  FormRow(form,pick);FormRow(form,pick.OptionsPanel);return pick;
 }
 void FormButtons(TableLayoutPanel form,string apply,Action action,Action back,Action remove=null){
  var row=new FlowLayoutPanel{WrapContents=false,Height=54,Margin=new Padding(0,0,0,0),BackColor=Bg};
  var b=new SoftButton{Text=apply,Primary=true,Width=171,Height=48,Margin=new Padding(8,0,9,0),Font=new Font("Segoe UI Semibold",10.5f)};
  b.Click+=(sender,e)=>action();row.Controls.Add(b);
  if(remove!=null){var danger=new SoftButton{Text="Удалить службы",Danger=true,Width=171,Height=48,Margin=new Padding(0),Font=b.Font};danger.Click+=(sender,e)=>remove();row.Controls.Add(danger);}
  FormRow(form,row);
  AddBack(back);
 }
 void AddBack(Action back){
  var row=new Panel{Height=57,Width=600,Tag="full",Margin=new Padding(0,14,9,0),BackColor=Bg};
  var b=new SoftButton{Text="Назад",Back=true,Width=160,Height=44,Font=new Font("Segoe UI Semibold",10.5f)};
  Action position=()=>b.Location=new Point(Math.Max(0,(row.ClientSize.Width-b.Width)/2),0);
  row.Resize+=(sender,e)=>position();b.Click+=(sender,e)=>back();row.Controls.Add(b);position();
  buttons.Controls.Add(row);buttons.SetFlowBreak(row,true);FitCards();
 }
 void LayoutToolsHeader(){
  int reserve=headerSwitch==null?0:headerSwitch.Width+12;
  query.SetBounds(0,0,Math.Max(1,queryHeader.ClientSize.Width-reserve),queryHeader.ClientSize.Height);
  if(headerSwitch!=null)headerSwitch.Location=new Point(Math.Max(0,queryHeader.ClientSize.Width-headerSwitch.Width),(queryHeader.ClientSize.Height-headerSwitch.Height)/2);
 }
 void HideAutoSwitch(){if(headerSwitch!=null){queryHeader.Controls.Remove(headerSwitch);headerSwitch.Dispose();headerSwitch=null;LayoutToolsHeader();}}
 void AddAutoSwitch(){
  HideAutoSwitch();
  bool enabled=false;try{enabled=LocalActions.Auto(dir);}catch(IOException){}
  var card=new SettingsSwitch{Text="Автопроверка обновлений",Checked=enabled,Height=38,Width=258,Compact=true,AccessibleName="Автопроверка обновлений"};
  headerSwitch=card;
  card.CheckedChanged+=(sender,e)=>{if(updating||!mainMenu)return;try{LocalActions.Auto(dir,card.Checked);lastCheck=card.Checked?"Автопроверка включена":"Автопроверка выключена";RefreshStatus();}
   catch(Exception ex){lastCheck=ex.Message;ShowMain();RefreshStatus();}};
  queryHeader.Controls.Add(card);LayoutToolsHeader();
 }
 void IpsetPicker(){
  try{
   int original=LocalActions.Mode(dir);buttons.Controls.Clear();query.Text="Режим меняется только после сохранения.";
   var form=PickerForm();var selected=Picker(form,"Режим IPSet",IpsetNames,original);
   FormButtons(form,"Сохранить",()=>{
    try{bool changed=LocalActions.PickMode(dir,selected.SelectedIndex);ReturnPage(changed?"Режим IPSet: "+IpsetNames[selected.SelectedIndex]+".":"Режим IPSet не изменился.");}
    catch(Exception e){lastCheck=e.Message;RefreshStatus();}
   },ShowMain);
  }catch(Exception e){lastCheck=e.Message;RefreshStatus();}
 }
 async Task InlineWork(string pending,Func<string> action){
  if(updating||!mainMenu)return;
  updating=true;NavState();buttons.Enabled=false;lastCheck=pending;RefreshStatus();
  try{lastCheck=await Task.Run(action);}
  catch(Exception e){lastCheck=e.Message;MessageBox.Show(this,e.Message,"Elegia Zapret",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  finally{updating=false;buttons.Enabled=true;ShowMain();RefreshStatus();RefreshProfile();}
 }
 void TestSetup(){
  HideAutoSwitch();string[] names=StockTests.Names(dir);
  if(names.Length==0){ReturnPage("Нет профилей для тестирования.");return;}
  buttons.Controls.Clear();query.Text="Выбери тип и профили. Тест временно запускает их из отдельной копии.";
  var form=PickerForm();var type=Picker(form,"Тип теста",new[]{"Стандартный проверочный тест (HTTP и пинг)","Штатная проверка DPI"},0);
  var mode=Picker(form,"Профили",new[]{"Все профили","Выбрать профили"},0);
  var configs=new CheckedListBox{Height=154,CheckOnClick=true,BackColor=Color.FromArgb(24,28,34),ForeColor=Fg,BorderStyle=BorderStyle.FixedSingle,Visible=false,Margin=new Padding(8,0,13,13)};
  configs.Items.AddRange(names.Cast<object>().ToArray());FormRow(form,configs);
  mode.SelectedIndexChanged+=(s,e)=>{configs.Visible=mode.SelectedIndex==1;form.PerformLayout();};
  FormButtons(form,"Запустить тест",async()=>{
   if(!admin){Rights();return;}
   int testType=type.SelectedIndex+1;
   var selected=mode.SelectedIndex==0?new int[0]:configs.CheckedIndices.Cast<int>().Select(i=>i+1).ToArray();
   if(mode.SelectedIndex==1&&selected.Length==0){lastCheck="Выбери хотя бы один профиль.";RefreshStatus();return;}
   if(MessageBox.Show(this,"Тест на время запустит выбранные профили и может изменить IPSet в копии приложения. Службу или другой запущенный Zapret нужно заранее остановить. Запустить?","Штатные тесты",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   ShowMain();
   await InlineWork("Тесты запущены. Это может занять несколько минут…",()=>{
    lastTestReport=StockTests.Run(dir,testType,selected,msg=>UI(()=>{lastCheck=msg;RefreshStatus();}));
    return "Тесты завершены. Отчёт доступен в разделе «Инструменты».";
   });
  },ShowMain);
 }
 void BeginInlineBatch(int n){
  inlineBatch=true;activeAction=n;outcome="";lastCheck="Выполняется: "+Names[n]+"…";RefreshStatus();Send(n.ToString());
 }
 void BatchValue(string s){if(proc!=null&&!proc.HasExited)proc.StandardInput.WriteLine(s);}

 void UI(Action a) { if(closing||IsDisposed) return; try { BeginInvoke(a); } catch(InvalidOperationException){} }
 void FitCards(){
  int space=Math.Max(190,buttons.ClientSize.Width-23);
  int width=space>=650?(space-24)/2:space-12;
  foreach(Control c in buttons.Controls) {if(Object.Equals(c.Tag,"full"))c.Width=space-12; else if(!Object.Equals(c.Tag,"fixed")&&(c is SoftButton || c is SettingsSwitch))c.Width=width;}
 }
 void NavState(){
  if(headerSwitch!=null)headerSwitch.Enabled=mainMenu&&!updating;
  for(int i=0;i<nav.Count;i++){nav[i].Selected=i==(section>=2?2:section);nav[i].Enabled=mainMenu&&!updating;nav[i].Invalidate();}
 }
 void Add(string name,Action a,int w=238) {
  if(name=="Назад"||name.StartsWith("←  Назад")){AddBack(a);return;}
  AddCard(name,"",a);
 }
 void AddCard(string name,string detail,Action a,bool navigate=true){
  var b=new SoftButton{Text=name,Detail=detail,Navigate=navigate,Radius=18,Height=detail.Length==0?48:85,Width=238,Font=new Font("Segoe UI Semibold",10.5f),Margin=new Padding(0,0,9,10)};
  b.Danger=name.StartsWith("Удалить")||name.TrimStart('✓',' ').Equals("Выключить");
  b.DangerSolid=name.TrimStart('✓',' ').Equals("Выключить");if(b.DangerSolid)b.Tag="full";
  b.Primary=detail.Length==0&&(name=="Применить"||name=="Сохранить"||name=="Запустить тест"||name=="Запустить диагностику");
  if(b.Primary){b.Width=180;b.Tag="fixed";}
  b.AccessibleName=name;b.AccessibleDescription=detail;b.Click+=(s,e)=>a();buttons.Controls.Add(b);FitCards();
 }
 void Say(string s) {
  if(recent.Count>=45)recent.Dequeue();recent.Enqueue(s);
  string v=s.Trim();
  if(!mainMenu&&Regex.IsMatch(v,@"^(error\b|warning\b|failed\b|could not\b|no .+ were found\b)|\b(error|failed)\s*:",RegexOptions.IgnoreCase)) {
   outcome="Zapret сообщил об ошибке: "+v;status.Text=outcome;
  } else if(!mainMenu&&Regex.IsMatch(v,@"successfully|is already|enabled|disabled",RegexOptions.IgnoreCase)&&!Regex.IsMatch(v,@"^\d+\.",RegexOptions.IgnoreCase)) {
   if(outcome.Length==0)outcome="Zapret завершил операцию";
  }
 }
 void RefreshStatus() {
  badge.Text="Zapret "+Engine.Version(dir)+"   ·   "+(admin?"Права администратора":"Обычный режим");
  status.Text=lastCheck.Length==0?"Готово к работе":lastCheck;status.ForeColor=lastCheck=="Установлена актуальная версия"?Accent:Muted;
 }
 void OpenEngine(){
  try {
   HideAutoSwitch();mainMenu=false;removeAfterProfile=false;NavState();choices.Clear();types.Clear();buttons.Controls.Clear();
   var p=Engine.Start(dir);proc=p;
   p.OutputDataReceived+=(s,e)=>{if(e.Data!=null) UI(()=>{if(proc==p) Line(e.Data);});};
   p.ErrorDataReceived+=(s,e)=>{if(e.Data!=null) UI(()=>{if(proc==p) Say(e.Data);});};
   p.Exited+=(s,e)=>UI(()=>{if(proc==p&&!updating){buttons.Controls.Clear();query.Text="Меню завершилось";Add("Открыть меню снова",OpenEngine);}});
   p.Start();p.StandardInput.AutoFlush=true;p.BeginOutputReadLine();p.BeginErrorReadLine();
  } catch(Exception e) {query.Text="Не удалось открыть меню";Say(e.Message);}
 }
 void StopEngine(){
  var p=proc;proc=null;if(p==null)return;
  try { if(!p.HasExited) { if(mainMenu) {p.StandardInput.WriteLine("0");p.WaitForExit(1500);} if(!p.HasExited) p.Kill(); } } catch{}
  p.Dispose();
 }
 void Line(string line){
  if(line==Engine.Mark+"CLEAR") {choices.Clear();types.Clear();captureFiles=false;return;}
  if(line==Engine.Mark+"FAKEFILES"){types.Clear();types.AddRange(choices);choices.Clear();captureFiles=true;return;}
  if(line==Engine.Mark+"PAUSE"&&inlineBatch){BatchValue("1");return;}
  if(line==Engine.Mark+"PAUSE") {buttons.Controls.Clear();choices.Clear();query.Text=outcome.Length==0?"Действие завершилось":outcome;Add("Вернуться",()=>Send("1"));return;}
  if(line.StartsWith(Engine.Mark+"ASK:")) {
   string s=line.Substring((Engine.Mark+"ASK:").Length);int i=s.IndexOf(':');
   if(i>=0) RenderPrompt(s.Substring(0,i),s.Substring(i+1));
   return;
  }
  var m=Regex.Match(line,@"^\s*(\d{1,4})\.\s+(.+)$");
  if(m.Success) choices.Add(new Pick(m.Groups[1].Value,m.Groups[2].Value.Trim()));
  if(line.Trim().Length>0) Say(line);
 }
 static readonly string[] Names={"Выход","Установить / переустановить службу","Удалить службы","Статус службы","Игровой фильтр","Фильтр IPSet","Автопроверка обновлений","YouTube WS","Заменить активные шаблоны","Обновить список IPSet","Обновить файл Hosts","Проверить обновления","Диагностика","Запустить тесты"};
 void RenderPrompt(string key,string prompt){
  if(inlineBatch&&key=="CHOICE"){
   string msg=prompt.IndexOf("Discord",StringComparison.OrdinalIgnoreCase)>=0?"Очистить кэш Discord?":"Остановить и удалить конфликтующие службы?";
   BatchValue(MessageBox.Show(this,msg,"Штатная диагностика",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes?"Y":"N");return;
  }
  if(inlineBatch&&key=="menu_choice"){
   inlineBatch=false;buttons.Enabled=true;lastCheck=outcome.Length==0?"Штатное действие завершилось. Текущее состояние можно проверить в «Статусе».":outcome;RefreshStatus();RefreshProfile();
  }
  HideAutoSwitch();query.Text=prompt;buttons.Controls.Clear();mainMenu=key=="menu_choice";NavState();
  if(!mainMenu){
   if(key=="choice")query.Text="Выбери профиль для службы";
   if(key=="GameFilterChoice")query.Text="Выбери режим или настрой диапазоны портов";
   if(key=="YoutubeWSChoice")query.Text="Выбери режим YouTube WS";
   if(key=="CHOICE")query.Text=prompt.IndexOf("Discord",StringComparison.OrdinalIgnoreCase)>=0?"Очистить кэш Discord?":"Остановить и удалить конфликтующие службы?";
  }
  if(mainMenu) {
   menuPicks=choices.GroupBy(p=>p.Id).Select(g=>g.Last()).ToArray(); ShowMain();
   if(removeAfterProfile){removeAfterProfile=false;MainAction(2);}
  } else if(key=="choice"){
   var profiles=choices.Where(x=>x.Id!="0").GroupBy(x=>x.Id).Select(x=>x.Last()).ToArray();
   if(profiles.Length==0){query.Text="Не удалось прочитать список профилей.";Add("Назад",()=>Send("0"));}
   else{
    var form=PickerForm();var select=Picker(form,"Профиль Zapret",profiles.Select(x=>x.Caption),0);
    FormButtons(form,"Применить",()=>{inlineBatch=true;lastCheck="Установка службы…";RefreshStatus();Send(profiles[select.SelectedIndex].Id);},()=>Send("0"),()=>{removeAfterProfile=true;Send("0");});
   }
  } else if(key=="CHOICE") {Add("Нет",()=>Send("N"),126);Add("Да",()=>Send("Y"),126);}
  else if(key=="GameFilterRangeInput"){
   query.Text="Порты: например, 1024-65535 или 443, 8443";
   var field=new TextBox{Width=281,Margin=new Padding(8,12,5,0),BackColor=Theme.Card,ForeColor=Theme.Text,BorderStyle=BorderStyle.FixedSingle};buttons.Controls.Add(field);
   Add("Применить",()=>{var val=field.Text.Trim();if(Regex.IsMatch(val,@"^[0-9, \-]{1,250}$")) Send(val);else MessageBox.Show(this,"Только цифры, запятые и дефисы.");},130);
   Add("Назад",()=>Send(""),112);
  } else if(key=="replace_choice"&&captureFiles) {
   query.Text="Выбери тип и файл из штатного списка";
   var a=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=220};var b=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=320};
   var t=types.Where(x=>x.Id!="0").ToArray();var f=choices.Where(x=>x.Id!="0").ToArray();
   foreach(var x in t)a.Items.Add(x.Caption);foreach(var x in f)b.Items.Add(x.Caption);
   if(a.Items.Count>0)a.SelectedIndex=0;if(b.Items.Count>0)b.SelectedIndex=0;
   buttons.Controls.Add(a);buttons.Controls.Add(b);
   Add("Применить",()=>{if(a.SelectedIndex>=0&&b.SelectedIndex>=0)Send(t[a.SelectedIndex].Id+" "+f[b.SelectedIndex].Id);},128);
   Add("Назад",()=>Send("0"),100);
  } else {
   var items=choices.OrderBy(x=>LocalChoice(x.Caption)=="Назад"?2:LocalChoice(x.Caption).TrimStart('✓',' ')=="Выключить"?1:0).ToArray();
   foreach(var x in items){var id=x.Id;string name=LocalChoice(x.Caption);Add(name,()=>Send(id));var last=buttons.Controls.OfType<SoftButton>().LastOrDefault();if(last!=null&&x.Caption.Trim().StartsWith("*")&&name!="Назад"){last.Selected=true;last.Invalidate();}}
   if(choices.Count==0) Add("Назад",()=>Send("0"),115);
  }
  choices.Clear();types.Clear();captureFiles=false;
 }
 static string LocalChoice(string choice){
  string clean=choice.Trim(); bool on=clean.StartsWith("*"); if(on)clean=clean.Substring(1).Trim();
  if(clean.StartsWith("Back",StringComparison.OrdinalIgnoreCase))clean="Назад";
  else if(clean.Equals("Disable",StringComparison.OrdinalIgnoreCase))clean="Выключить";
  else if(clean.Equals("TCP and UDP",StringComparison.OrdinalIgnoreCase))clean="TCP и UDP";
  else if(clean.StartsWith("Change TCP and UDP",StringComparison.OrdinalIgnoreCase))clean="Изменить диапазоны TCP и UDP";
  else if(clean.StartsWith("Change TCP port range",StringComparison.OrdinalIgnoreCase))clean=clean.Replace("Change TCP port range","Изменить порты TCP").Replace("current:","сейчас:");
  else if(clean.StartsWith("Change UDP port range",StringComparison.OrdinalIgnoreCase))clean=clean.Replace("Change UDP port range","Изменить порты UDP").Replace("current:","сейчас:");
  return on?"✓  "+clean:clean;
 }
 void ServiceChips(){
  stateValues.Clear();
  var strip=new FlowLayoutPanel{WrapContents=false,Width=700,Height=68,Tag="full",Margin=new Padding(0,0,9,16),BackColor=Bg};
  string[] labels={"Служба Zapret","Драйвер WinDivert","Процессы Zapret"};
  var tiles=new List<Surface>();
  for(int i=0;i<3;i++){
   var tile=new Surface{Width=215,Height=64,Margin=new Padding(0,0,i==2?0:12,0),BackColor=Bg};
   var l=new Label{Text=labels[i],Location=new Point(13,9),Size=new Size(185,19),ForeColor=Muted,BackColor=Color.Transparent,Font=new Font("Segoe UI",9),AutoEllipsis=true};
   var v=new Label{Text="Проверяю…",Location=new Point(13,32),Size=new Size(185,23),ForeColor=Muted,BackColor=Color.Transparent,Font=new Font("Segoe UI Semibold",10),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
   tile.Controls.Add(l);tile.Controls.Add(v);stateValues.Add(v);tiles.Add(tile);strip.Controls.Add(tile);
   tile.Resize+=(sender,e)=>{l.Width=Math.Max(1,tile.ClientSize.Width-26);v.Width=l.Width;};
  }
  Action fit=()=>{int width=Math.Max(60,(strip.ClientSize.Width-24)/3);foreach(var tile in tiles)tile.Width=width;};
  strip.Resize+=(sender,e)=>fit();fit();
  buttons.Controls.Add(strip);buttons.SetFlowBreak(strip,true);RefreshServiceChips();
 }
 void RefreshServiceChips(){
  if(stateValues.Count!=3||stateValues.Any(x=>x.IsDisposed||x.Parent==null||x.Parent.Parent==null)||!buttons.Controls.Contains(stateValues[0].Parent.Parent))return;
  int n=Process.GetProcessesByName("winws").Length+Process.GetProcessesByName("winws2").Length;
  string[] values={State("zapret"),State("WinDivert"),n==0?"Не запущены":"Запущено: "+n};
  for(int i=0;i<3;i++){stateValues[i].Text=values[i];stateValues[i].ForeColor=values[i].StartsWith("Запущен")?Accent:Muted;}
 }
 void ServiceSelect(){MainAction(1);}
 void ShowMain(){
  HideAutoSwitch();buttons.SuspendLayout();buttons.Controls.Clear();stateValues.Clear();mainMenu=true;activeAction=-1;NavState();
  query.Text=Descs[section];
  if(section==0){
   ServiceChips();AddCard("Выбор службы","Выбрать профиль, установить или удалить службу",ServiceSelect);
   if(!admin)AddCard("Открыть как администратор","Понадобится для управления службами",Raise);
  }else{
   var groups=new[]{new int[0],new[]{4,5,7,8},new[]{11,9,10},new[]{13,-2,12,6}};
   foreach(int n in groups[section]){
    if(n==-2){AddCard("Обновления","Версия Zapret и списки адресов",()=>{section=2;ShowMain();});continue;}
    var x=menuPicks.FirstOrDefault(p=>p.Id==n.ToString());
    if(x==null)continue;if(n==6){AddAutoSwitch();continue;}if(n==12){DiagnosticCard();continue;}
    string title=Names[n],detail=ActionDescriptions[n];
    var val=Regex.Match(x.Caption,@"\[(.*?)\]$");
    if(n==5){try{detail=IpsetNames[LocalActions.Mode(dir)];}catch(Exception){detail="Режим недоступен";}}
    if(val.Success&&n!=5){string flag=val.Groups[1].Value.Replace("disabled","выкл.").Replace("enabled","вкл.").Replace("none","нет");detail+=" · "+flag;}
    if(n==11){detail="Релизы и версии на GitHub";if(offered!=null)title="Обновить до "+offered.Version;}
    int action=n;AddCard(title,detail,()=>MainAction(action),n==4||n==5||n==7||n==8||n==13);
   }
   if(section==2)AddBack(()=>{section=3;ShowMain();});
   if(section==3&&lastDiagnostic.Length>0){InfoRow("Результат диагностики",lastDiagnostic);AddCard("Штатная диагностика с исправлением","Отдельное действие, может затронуть службы",RepairDiagnostics);}
   if(section==3&&File.Exists(lastTestReport))AddCard("Открыть отчёт тестов","Отчёт, сохранённый штатным тестом",OpenReport);
  }
  buttons.ResumeLayout();FitCards();
 }
 void ServiceReport(){
  query.Text="Текущее состояние Windows.";buttons.Controls.Clear();
  InfoRow("Служба Zapret",State("zapret"));
  InfoRow("Драйвер WinDivert",State("WinDivert"));
  int n=Process.GetProcessesByName("winws").Length+Process.GetProcessesByName("winws2").Length;
  InfoRow("Процессы Zapret",n==0?"Не запущены":"Запущено: "+n);
  AddBack(ShowMain);
 }
 void BundledFiles(){
  try{
   string bin=Path.Combine(dir,"bin");
   var available=Directory.GetFiles(bin,"*.bin").Where(x=>!Path.GetFileName(x).StartsWith("ACTIVE_",StringComparison.OrdinalIgnoreCase)).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
   if(available.Length==0){ReturnPage("В копии Zapret нет файлов для выбора.");return;}
   buttons.Controls.Clear();query.Text="Выбери назначение и файл. Пока не нажмёшь «Применить», ничего не меняется.";
   var form=PickerForm();
   var type=Picker(form,"Где использовать",new[]{"Discord UDP","Игровой фильтр UDP"},0);
   var file=Picker(form,"Файл шаблона",available.Select(Path.GetFileName),0);
   FormButtons(form,"Применить",()=>{
    if(file.SelectedIndex<0)return;
    try{
     var dest=Path.Combine(bin,type.SelectedIndex==0?"ACTIVE_DISCORD_UDP.bin":"ACTIVE_GAME_UDP.bin");
     var from=available[file.SelectedIndex];
     if((File.GetAttributes(from)&FileAttributes.ReparsePoint)!=0)throw new IOException("Символьные ссылки не поддерживаются.");
     LocalActions.Put(dest,File.ReadAllBytes(from));ReturnPage("Активный шаблон: "+Path.GetFileName(from)+".");
    }catch(Exception e){lastCheck=e.Message;RefreshStatus();}
   },ShowMain);
  }catch(Exception e){lastCheck=e.Message;RefreshStatus();}
 }
 void Send(string value) {
  try {
   if(!Regex.IsMatch(value,@"^(?:[0-9, \-]{0,250}|[YN])$"))throw new InvalidOperationException("Недопустимый ввод.");
   if(proc==null||proc.HasExited)throw new IOException("Сначала открой меню заново.");
   HideAutoSwitch();mainMenu=false;NavState();if(inlineBatch)buttons.Enabled=false;else buttons.Controls.Clear();query.Text="Выполняется…";proc.StandardInput.WriteLine(value);
  }catch(Exception e){Say(e.Message);}
 }
 bool OtherService(){
  using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\zapret")) {
   if(k==null)return false; string cmd=Convert.ToString(k.GetValue("ImagePath",""));
   return cmd.IndexOf(dir.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)<0;
  }
 }
 void RepairDiagnostics(){
  if(!admin){Rights();return;}
  if(OtherService()){ReturnPage("Запущена служба из другой папки. Приложение не будет её трогать.");return;}
  if(MessageBox.Show(this,"Штатная диагностика может остановить и удалить конфликтующие службы. Очистка кэша будет предложена отдельно. Продолжить?","Диагностика",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  BeginInlineBatch(12);
 }
 async void MainAction(int n){
  if(updating)return;
  if(n==0){Close();return;}
  if(n==3){ServiceReport();return;}
  if(n==5){IpsetPicker();return;}
  if(n==8){BundledFiles();return;}
  if(n==9){await InlineWork("Скачиваю список IPSet…",()=> "Список IPSet обновлён. Записей: "+LocalActions.UpdateIpset(dir)+". Активен режим загруженного списка.");return;}
  if(n==10){
   if(!admin){Rights();return;}
   if(MessageBox.Show(this,"Обновить только блок Elegia Zapret в системном hosts? Твои записи останутся на месте. Перед заменой сохранится резервная копия.","Обновление hosts",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   await InlineWork("Проверяю записи hosts…",()=>LocalActions.UpdateHosts(home));return;
  }
  if(n==11){if(offered!=null)await Install();else await Check(true);return;}
  if(n==12){Diagnose();return;}
  if(n==13){TestSetup();return;}
  if(n==1||n==2){
   if(OtherService()){MessageBox.Show(this,"Обнаружена служба из другой папки. Приложение не будет её трогать.","Elegia Zapret");return;}
   if(!admin){Rights();return;}
   if(n==2){
    if(MessageBox.Show(this,"Удалить службу? Штатный пункт также может остановить WinDivert и процессы Zapret.","Удаление службы",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)BeginInlineBatch(2);
    return;
   }
  }
  activeAction=n;outcome="";Send(n.ToString());
 }
 void Raise(){
  if(updating||!mainMenu) { MessageBox.Show(this,"Дождись главного меню.");return;}
  try { var i=new ProcessStartInfo(Application.ExecutablePath);i.UseShellExecute=true;i.Verb="runas";Process.Start(i);Close(); }catch(System.ComponentModel.Win32Exception){Say("Запрос прав отменён или недоступен.");}
 }
 async Task Check(bool manual){
  if(!check.Enabled||updating)return;check.Enabled=false;lastCheck="Запрос GitHub…";RefreshStatus();
  try{
   var r=await Task.Run(()=>Updater.Latest());if(closing)return;
   if(new Version(r.Version)>new Version(Engine.Version(dir))) {offered=r;check.Text="Обновить до "+r.Version;lastCheck="Доступно обновление "+r.Version;
    if(manual||noticed!=r.Version){noticed=r.Version;if(MessageBox.Show(this,"Доступен Zapret "+r.Version+". Обновить отдельную копию?","Обновление Zapret",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)==DialogResult.Yes) { check.Enabled=true; await Install(); }}}
   else {offered=null;check.Text="Проверить обновления";lastCheck="Установлена актуальная версия";}
  }catch(Exception e){lastCheck="Не удалось проверить GitHub";Say(e.Message);if(manual&&!closing)MessageBox.Show(this,e.Message,"GitHub");}
  finally{if(!closing){check.Enabled=true;RefreshStatus();if(mainMenu&&section==2)ShowMain();}}
 }
 async Task Install(){
  if(updating||offered==null)return;
  if(!mainMenu){MessageBox.Show(this,"Вернись в главное меню перед обновлением.");return;}
  if(Process.GetProcessesByName("winws").Length+Process.GetProcessesByName("winws2").Length>0){
   MessageBox.Show(this,"Сначала останови работающий Zapret. Обновление не будет менять файлы, пока его процессы запущены.");return;
  }
  updating=true;NavState();check.Enabled=false;elevate.Enabled=false;buttons.Enabled=false;StopEngine();
  lastCheck="Скачивание и проверка…";RefreshStatus();
  try{var r=offered;await Task.Run(()=>Updater.Install(home,r));offered=null;check.Text="Проверить обновления";lastCheck="Обновлено до "+r.Version;Say("Обновление установлено. Предыдущая копия сохранена в папке backups.");}
  catch(Exception e){lastCheck="Обновление не установлено";Say(e.Message);MessageBox.Show(this,e.Message,"Обновление Zapret");}
  finally{updating=false;buttons.Enabled=true;check.Enabled=true;elevate.Enabled=!admin;OpenEngine();RefreshStatus();}
 }
}

sealed class Release {public string Version,Name,Url,Digest;public long Size;}
static class Updater {
 const string Api="https://api.github.com/repos/Flowseal/zapret-discord-youtube/releases/latest";
 const string Official="https://github.com/Flowseal/zapret-discord-youtube/releases/download/";
 static HttpWebRequest Request(string url){ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;var q=(HttpWebRequest)WebRequest.Create(url);q.UserAgent="Zapret-GUI-Windows/1.0";q.Timeout=18000;q.ReadWriteTimeout=25000;return q;}
 static string Str(Dictionary<string,object> d,string k){return d.ContainsKey(k)?Convert.ToString(d[k]):"";}
 public static Release Latest(){
  Dictionary<string,object> all;
  using(var r=Request(Api).GetResponse())using(var sr=new StreamReader(r.GetResponseStream()))all=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(sr.ReadToEnd());
  string tag=Str(all,"tag_name");string v=tag.TrimStart('v','V');Version version;
  if(!System.Version.TryParse(v,out version)||!Regex.IsMatch(tag,@"^v?\d+(?:\.\d+){1,3}$",RegexOptions.IgnoreCase))throw new InvalidDataException("Не распознана версия стабильного релиза GitHub.");
  if(!all.ContainsKey("assets"))throw new InvalidDataException("GitHub не вернул файлы релиза.");
  foreach(var obj in (System.Collections.IEnumerable)all["assets"]){
   var d=obj as Dictionary<string,object>;if(d==null) continue;
   string n=Str(d,"name"), u=Str(d,"browser_download_url"), h=Str(d,"digest");long len;
   if(!Regex.IsMatch(n,@"^zapret-discord-youtube[._A-Za-z0-9-]*\.zip$",RegexOptions.IgnoreCase) || !u.Equals(Official+tag+"/"+n,StringComparison.Ordinal)
    || !Int64.TryParse(Str(d,"size"),out len)||len<=0||len>250*1024*1024)continue;
   if(!Regex.IsMatch(h,@"^sha256:[a-f0-9]{64}$",RegexOptions.IgnoreCase))throw new InvalidDataException("GitHub не указал SHA-256 для ZIP. Автоустановка отменена.");
   return new Release{Version=v,Name=n,Url=u,Digest=h.Substring(7),Size=len};
  }
  throw new InvalidDataException("В официальном релизе нет подходящего ZIP-пакета.");
 }
 static void Safe(string root,string full){
  if(!Path.GetFullPath(full).StartsWith(Path.GetFullPath(root).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("Путь выходит за пределы папки приложения.");
 }
 static void Ordinary(string full){if((Directory.Exists(full)||File.Exists(full))&&(File.GetAttributes(full)&FileAttributes.ReparsePoint)!=0)throw new IOException("Нельзя обновлять через ссылку или junction: "+full);}
 static void Extract(string archive,string dir){
  int count=0;long sum=0;
  using(var zip=ZipFile.OpenRead(archive))foreach(var e in zip.Entries){
   if(++count>10000||e.Length<0||e.Length>256L*1024*1024||(sum+=e.Length)>700L*1024*1024)throw new IOException("Архив слишком большой.");
   string rel=e.FullName.Replace('/','\\');if(rel.Contains(":")||Path.IsPathRooted(rel)||rel.Split('\\').Any(x=>x==".."||x=="."||x.EndsWith(" ")||x.EndsWith(".")))throw new IOException("Небезопасный путь в ZIP.");
   string dst=Path.GetFullPath(Path.Combine(dir,rel));Safe(dir,dst);
   if(e.Name.Length==0){Directory.CreateDirectory(dst);continue;}
   Directory.CreateDirectory(Path.GetDirectoryName(dst));
   using(var input=e.Open())using(var dest=new FileStream(dst,FileMode.CreateNew,FileAccess.Write))input.CopyTo(dest);
  }
 }
 static readonly string[] Flags={"game_filter.enabled","check_updates.enabled","youtube_ws.enabled"};
 public static void Install(string home,Release r){
  string engine=Path.Combine(home,"engine"), backups=Path.Combine(home,"backups"), stage=Path.Combine(home,"update-"+Guid.NewGuid().ToString("N"));
  string extract=Path.Combine(stage,"extract"), archive=Path.Combine(stage,r.Name);
  foreach(string p in new[]{engine,backups,stage}) {Safe(home,p);Ordinary(p);}
  Directory.CreateDirectory(extract);Directory.CreateDirectory(backups);
  using(var response=(HttpWebResponse)Request(r.Url).GetResponse()){
   if(response.ResponseUri.Scheme!="https")throw new IOException("GitHub не вернул HTTPS-архив.");
   using(var data=response.GetResponseStream())using(var file=new FileStream(archive,FileMode.CreateNew,FileAccess.Write)){
    var buf=new byte[65536];int nr;long total=0;while((nr=data.Read(buf,0,buf.Length))>0){total+=nr;if(total>r.Size)throw new IOException("Размер ZIP отличается от GitHub.");file.Write(buf,0,nr);}
    if(total!=r.Size)throw new IOException("ZIP скачан не полностью.");
   }
  }
  string hash;using(var file=File.OpenRead(archive))using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
  if(!hash.Equals(r.Digest,StringComparison.OrdinalIgnoreCase)) throw new IOException("SHA-256 архива не совпадает. Текущая версия не изменена.");
  Extract(archive,extract);
  var candidates=Directory.GetFiles(extract,"service.bat",SearchOption.AllDirectories);
  if(candidates.Length!=1)throw new InvalidDataException("Не удалось однозначно определить папку Zapret.");
  var fresh=Path.GetDirectoryName(candidates[0]);Safe(stage,fresh);
  if(Engine.Version(fresh)!=r.Version||!Directory.Exists(Path.Combine(fresh,"bin"))||!Directory.Exists(Path.Combine(fresh,"lists"))||!Directory.Exists(Path.Combine(fresh,"utils")))throw new InvalidDataException("Содержимое ZIP не соответствует релизу.");
  Engine.Build(fresh);
  var oldLists=Path.Combine(engine,"lists");Ordinary(oldLists);Ordinary(Path.Combine(engine,"utils"));
  foreach(var file in Directory.GetFiles(oldLists,"*-user.txt")){Ordinary(file);File.Copy(file,Path.Combine(fresh,"lists",Path.GetFileName(file)),true);}
  foreach(var name in Flags){string a=Path.Combine(engine,"utils",name), b=Path.Combine(fresh,"utils",name);Ordinary(a);if(File.Exists(a))File.Copy(a,b,true);else if(File.Exists(b))File.Delete(b);}
  foreach(var name in new[]{"ACTIVE_DISCORD_UDP.bin","ACTIVE_GAME_UDP.bin"}){
   string a=Path.Combine(engine,"bin",name),b=Path.Combine(fresh,"bin",name);Ordinary(a);
   if(File.Exists(a)&&File.Exists(b))File.Copy(a,b,true);
  }
  string backup=Path.Combine(backups,Engine.Version(engine)+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,5));Safe(backups,backup);
  if(Process.GetProcessesByName("winws").Length+Process.GetProcessesByName("winws2").Length>0)throw new IOException("Zapret запустился во время скачивания. Текущая версия не изменена.");
  Directory.Move(engine,backup);
  try { Directory.Move(fresh,engine); } catch { Directory.Move(backup,engine); throw; }
  try{Safe(home,stage);Directory.Delete(stage,true);}catch{}
 }
}









static class LocalActions {
 const string Sentinel="203.0.113.113/32";
 const string Raw="https://raw.githubusercontent.com/Flowseal/zapret-discord-youtube/refs/heads/main/.service/";
 const string Begin="# BEGIN ELEGIA ZAPRET MANAGED HOSTS", End="# END ELEGIA ZAPRET MANAGED HOSTS";
 public static string IpPath(string dir){return Path.Combine(dir,"lists","ipset-all.txt");}
 public static string FlagPath(string dir){return Path.Combine(dir,"utils","check_updates.enabled");}
 static void Ordinary(string path){
  if((Directory.Exists(path)||File.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
   throw new IOException("Ссылки на другие папки не поддерживаются.");
 }
 public static void Put(string target,byte[] content,string backup=null){
  string directory=Path.GetDirectoryName(target);
  Ordinary(directory);Ordinary(target);if(backup!=null){Ordinary(Path.GetDirectoryName(backup));Ordinary(backup);}
  var temp=Path.Combine(directory,".elegia-"+Guid.NewGuid().ToString("N")+".tmp");
  try{
   using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(content,0,content.Length);f.Flush(true);}
   if(File.Exists(target))File.Replace(temp,target,backup);else File.Move(temp,target);
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 public static bool Auto(string dir){string path=FlagPath(dir);Ordinary(Path.GetDirectoryName(path));Ordinary(path);return File.Exists(path);}
 public static void Auto(string dir,bool enabled){
  var p=FlagPath(dir);Ordinary(Path.GetDirectoryName(p));Ordinary(p);
  if(enabled){if(!File.Exists(p))Put(p,Encoding.ASCII.GetBytes("ENABLED\r\n"));}
  else if(File.Exists(p))File.Delete(p);
 }
 static int ContentMode(string raw){
  if(String.IsNullOrWhiteSpace(raw))return 1;
  if(raw.IndexOf(Sentinel,StringComparison.Ordinal)>=0)return 0;
  return 2;
 }
 public static int Mode(string dir){
  var p=IpPath(dir);Ordinary(Path.GetDirectoryName(p));Ordinary(p);
  return File.Exists(p)?ContentMode(File.ReadAllText(p)):0;
 }
 public static bool PickMode(string dir,int mode){
  if(mode<0||mode>2)throw new ArgumentOutOfRangeException("mode");
  int old=Mode(dir);if(mode==old)return false;
  string target=IpPath(dir), backup=target+".backup";Ordinary(backup);
  if(mode==2){
   if(!File.Exists(backup)||ContentMode(File.ReadAllText(backup))!=2)throw new IOException("Сохранённого списка нет. Сначала обнови список IPSet.");
   Put(target,File.ReadAllBytes(backup));return true;
  }
  if(old==2)Put(backup,File.ReadAllBytes(target));
  Put(target,mode==0?Encoding.ASCII.GetBytes(Sentinel+"\r\n"):new byte[0]);return true;
 }
 public static string Download(string name,int max){
  if(name!="ipset-service.txt"&&name!="hosts")throw new ArgumentException("Неизвестный файл.");
  ServicePointManager.SecurityProtocol=(SecurityProtocolType)3072;
  var q=(HttpWebRequest)WebRequest.Create(Raw+name);q.UserAgent="Elegia-Zapret/1.1";q.Timeout=18000;q.ReadWriteTimeout=20000;q.AllowAutoRedirect=false;
  using(var r=(HttpWebResponse)q.GetResponse())using(var stream=r.GetResponseStream())using(var data=new MemoryStream()){
   if(r.StatusCode!=HttpStatusCode.OK)throw new IOException("GitHub вернул ошибку "+(int)r.StatusCode+".");
   var buf=new byte[16384];int n;while((n=stream.Read(buf,0,buf.Length))>0){if(data.Length+n>max)throw new IOException("Файл превысил ожидаемый размер.");data.Write(buf,0,n);}
   return new UTF8Encoding(false,true).GetString(data.ToArray()).TrimStart('\uFEFF');
  }
 }
 public static int ValidateIpList(string text){
  int count=0;foreach(string line in Regex.Split(text,@"\r?\n")){
   string s=line.Split('#')[0].Trim();if(s.Length==0)continue;
   string[] p=s.Split('/');IPAddress a;int prefix;
   if(p.Length>2||!IPAddress.TryParse(p[0],out a)||p[0].IndexOfAny(new[]{'.',':'})<0||(p.Length==2&&(!Int32.TryParse(p[1],out prefix)||prefix<0||prefix>a.GetAddressBytes().Length*8)))throw new InvalidDataException("Список IPSet содержит некорректную строку.");
   count++;
  }
  if(count==0||ContentMode(text)!=2)throw new InvalidDataException("Получен пустой или неполный список IPSet.");
  return count;
 }
 public static int UpdateIpset(string dir){
  string list=Download("ipset-service.txt",16*1024*1024);int count=ValidateIpList(list);
  string target=IpPath(dir),backup=target+".backup";int old=Mode(dir);Ordinary(backup);
  if(old==2&&File.Exists(target))Put(backup,File.ReadAllBytes(target));
  Put(target,new UTF8Encoding(false).GetBytes(list));
  return count;
 }
 static Dictionary<string,List<IPAddress>> HostMap(string text,bool strict){
  var dict=new Dictionary<string,List<IPAddress>>(StringComparer.OrdinalIgnoreCase);
  foreach(string line in Regex.Split(text,@"\r?\n")){
   string item=line.Split('#')[0].Trim();if(item.Length==0)continue;
   string[] tokens=Regex.Split(item,@"\s+");IPAddress ip;
   if(tokens.Length<2||!IPAddress.TryParse(tokens[0],out ip)){if(strict)throw new InvalidDataException("Файл GitHub содержит некорректную запись hosts.");continue;}
   for(int i=1;i<tokens.Length;i++){
    string name=tokens[i].TrimEnd('.');
    if(!Regex.IsMatch(name,@"^[A-Za-z0-9][A-Za-z0-9._-]{0,252}$")){if(strict)throw new InvalidDataException("Некорректное имя в файле GitHub.");continue;}
    List<IPAddress> values;if(!dict.TryGetValue(name,out values)){values=new List<IPAddress>();dict[name]=values;}if(!values.Contains(ip))values.Add(ip);
   }
  }
  if(strict&&dict.Count==0)throw new InvalidDataException("GitHub не вернул ни одной записи hosts.");
  return dict;
 }
 public static string MergeHosts(string current,string official,out int added,out int skipped){
  string nl=current.Contains("\r\n")?"\r\n":"\n";
  var entries=HostMap(official,true);
  int starts=Regex.Matches(current,@"(?m)^"+Regex.Escape(Begin)+@"\r?$").Count;
  int ends=Regex.Matches(current,@"(?m)^"+Regex.Escape(End)+@"\r?$").Count;
  if(starts!=ends||starts>1)throw new InvalidDataException("Существующий блок Elegia Zapret повреждён. Файл не изменён.");
  string clean=current;
  if(starts==1){
   var block=new Regex(@"(?ms)^"+Regex.Escape(Begin)+@"\r?\n.*?^"+Regex.Escape(End)+@"(?:\r?\n|$)");
   if(!block.IsMatch(current))throw new InvalidDataException("Не удалось прочитать предыдущий блок. Файл не изменён.");
   clean=block.Replace(current,"",1);
  }
  var existing=HostMap(clean,false);
  added=0;skipped=0;var rows=new List<string>();
  foreach(var entry in entries.OrderBy(x=>x.Key,StringComparer.OrdinalIgnoreCase)){
   if(existing.ContainsKey(entry.Key)){if(existing[entry.Key].Any(ip=>!entry.Value.Contains(ip)))skipped++;continue;}
   foreach(var ip in entry.Value){rows.Add(ip+" "+entry.Key);added++;}
  }
  if(rows.Count==0)return clean;
  if(clean.Length>0&&!clean.EndsWith("\n",StringComparison.Ordinal))clean+=nl;
  return clean+Begin+nl+String.Join(nl,rows)+nl+End+nl;
 }
 public static string UpdateHosts(string home){
  string hosts=Path.Combine(Environment.SystemDirectory,"drivers","etc","hosts");
  Ordinary(hosts);var bytes=File.ReadAllBytes(hosts);string previous;Encoding encoding;int bom=0;
  if(bytes.Length>=3&&bytes[0]==239&&bytes[1]==187&&bytes[2]==191){encoding=new UTF8Encoding(true,true);bom=3;}
  else if(bytes.Length>=2&&bytes[0]==255&&bytes[1]==254){encoding=new UnicodeEncoding(false,true,true);bom=2;}
  else if(bytes.Length>=2&&bytes[0]==254&&bytes[1]==255){encoding=new UnicodeEncoding(true,true,true);bom=2;}
  else {encoding=new UTF8Encoding(false,true);}
  try{previous=encoding.GetString(bytes,bom,bytes.Length-bom);}catch(DecoderFallbackException){encoding=Encoding.Default;bom=0;previous=encoding.GetString(bytes);}
  int count,skipped;string next=MergeHosts(previous,Download("hosts",2*1024*1024),out count,out skipped);
  string note=skipped>0?" Конфликты сохранены как есть: "+skipped+".":"";
  if(next==previous)return "Hosts уже актуален."+note;
  var backupDir=Path.Combine(home,"backups");Ordinary(backupDir);Directory.CreateDirectory(backupDir);
  string backup=Path.Combine(backupDir,"hosts-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,5)+".bak");
  var payload=encoding.GetBytes(next);if(bom>0)payload=encoding.GetPreamble().Concat(payload).ToArray();
  if(!File.ReadAllBytes(hosts).SequenceEqual(bytes))throw new IOException("Файл hosts изменился во время проверки. Повтори действие.");
  Put(hosts,payload,backup);return "Hosts обновлён. Записей в блоке: "+count+". Резервная копия сохранена."+note;
 }
 public static void Verify(string home){
  string dir=Path.Combine(home,"Проверка","settings-fixture-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(Path.Combine(dir,"lists"));Directory.CreateDirectory(Path.Combine(dir,"utils"));
  Put(IpPath(dir),Encoding.ASCII.GetBytes("192.0.2.0/28\r\n"));
  if(Mode(dir)!=2||!PickMode(dir,0)||Mode(dir)!=0||!PickMode(dir,1)||Mode(dir)!=1||!PickMode(dir,2)||Mode(dir)!=2)throw new Exception("IPSet mode fixture failed.");
  if(ValidateIpList("192.0.2.0/28\r\n2001:db8::/32")!=2)throw new Exception("IPSet validation failed.");
  Auto(dir,true);if(!Auto(dir))throw new Exception("Switch ON did not persist.");
  Auto(dir,false);if(Auto(dir))throw new Exception("Switch OFF did not persist.");
  int count, skipped;string prior="# keep\r\n127.0.0.1 localhost\r\n192.0.2.1 custom.example\r\n";
  var merged=MergeHosts(prior,"192.0.2.2 custom.example\r\n192.0.2.3 added.example",out count,out skipped);
  if(count!=1||skipped!=1||!merged.StartsWith(prior,StringComparison.Ordinal)||!merged.Contains("192.0.2.3 added.example")||merged.Contains("192.0.2.2 custom.example"))throw new Exception("Hosts merge fixture failed.");
  if(MergeHosts(merged,"192.0.2.2 custom.example\r\n192.0.2.3 added.example",out count,out skipped)!=merged)throw new Exception("Hosts merge is not stable.");
  File.WriteAllText(Path.Combine(home,"Проверка","settings.txt"),"Verified three IPSet modes, auto-update switch and hosts preservation/conflict checks on test files only.");
  foreach(string f in new[]{IpPath(dir),IpPath(dir)+".backup"})if(File.Exists(f))File.Delete(f);
  Directory.Delete(Path.Combine(dir,"lists"));Directory.Delete(Path.Combine(dir,"utils"));Directory.Delete(dir);
 }
}
static class StockTests {
 public static string[] Names(string dir){
  return Directory.GetFiles(dir,"*.bat").Where(x=>!Path.GetFileName(x).StartsWith("service",StringComparison.OrdinalIgnoreCase)).OrderBy(x=>Regex.Replace(Path.GetFileName(x),@"\d+",m=>m.Value.PadLeft(8,'0')),StringComparer.CurrentCultureIgnoreCase).Select(Path.GetFileName).ToArray();
 }
 public static string Build(string original){
  if(Regex.Matches(original,@"(?m)^\s*\$choice = Read-Host").Count!=2||Regex.Matches(original,@"(?m)^\s*\$selectionInput = Read-Host").Count!=1)throw new IOException("Сценарий тестов обновился. Его меню не распознано.");
  var pause=new Regex(@"(?ms)^function Wait-AnyKey\s*\{.*?^\}");
  if(!pause.IsMatch(original))throw new IOException("Сценарий тестов обновился. Ожидание ввода не распознано.");
  string head="$script:ElegiaAnswers = New-Object System.Collections.Queue\r\n"+
   "[void]$script:ElegiaAnswers.Enqueue($env:ELEGIA_TEST_TYPE)\r\n"+
   "[void]$script:ElegiaAnswers.Enqueue($env:ELEGIA_TEST_MODE)\r\n"+
   "[void]$script:ElegiaAnswers.Enqueue($env:ELEGIA_TEST_SET)\r\n"+
   "function Read-Host { param([string]$Prompt) if($script:ElegiaAnswers.Count -eq 0){ throw 'Unexpected question in stock tests.' }; return $script:ElegiaAnswers.Dequeue() }\r\n";
  const string stop="Get-Process -Name \"winws\", \"winws2\" -ErrorAction SilentlyContinue | Stop-Process -Force";
  const string scoped="$elegiaBin=(Join-Path $rootDir 'bin') + [IO.Path]::DirectorySeparatorChar; Get-Process -Name 'winws', 'winws2' -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($elegiaBin,[StringComparison]::OrdinalIgnoreCase) } | Stop-Process -Force";
  if(!original.Contains(stop))throw new IOException("Сценарий тестов обновился. Не удалось ограничить остановку процессов.");
  var script=pause.Replace(original,"function Wait-AnyKey { param([string]$message) }",1).Replace(stop,scoped);
  script=script.Replace("Write-Host \"Results saved to $resultFile\" -ForegroundColor Green","Write-Host \"__ELEGIA_RESULT__:$resultFile\"");
  return head+script;
 }
 public static string Run(string dir,int type,int[] numbers,Action<string> progress){
  if(type!=1&&type!=2)throw new ArgumentOutOfRangeException("type");
  string util=Path.Combine(dir,"utils"), stock=Path.Combine(util,"test zapret.ps1"), generated=Path.Combine(util,"test elegance gui.ps1");
  if(numbers.Any(x=>x<1||x>Names(dir).Length))throw new ArgumentException("Неверный номер профиля.");
  using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\zapret")){if(k!=null)throw new IOException("Для штатного теста служба Zapret не должна быть установлена.");}
  if(Process.GetProcessesByName("winws").Length+Process.GetProcessesByName("winws2").Length>0)throw new IOException("Сначала останови уже работающие процессы Zapret.");
  LocalActions.Put(generated,new UTF8Encoding(true).GetPreamble().Concat(new UTF8Encoding(false).GetBytes(Build(File.ReadAllText(stock)))).ToArray());
  string ps=Path.Combine(Environment.SystemDirectory,"WindowsPowerShell","v1.0","powershell.exe");
  var pi=new ProcessStartInfo(ps,"-NoLogo -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File \""+generated+"\"");
  pi.WorkingDirectory=util;pi.UseShellExecute=false;pi.CreateNoWindow=true;pi.RedirectStandardOutput=true;pi.RedirectStandardError=true;
  pi.EnvironmentVariables["NO_UPDATE_CHECK"]="1";pi.EnvironmentVariables["ELEGIA_TEST_TYPE"]=type.ToString();pi.EnvironmentVariables["ELEGIA_TEST_MODE"]=numbers.Length==0?"1":"2";
  pi.EnvironmentVariables["ELEGIA_TEST_SET"]=String.Join(",",numbers.Select(x=>x.ToString()));
  string report=""; string trouble=""; int seen=0;
  using(var p=new Process()){
   p.StartInfo=pi;
   p.OutputDataReceived+=(s,e)=>{if(e.Data==null)return;string line=e.Data.Trim();
    if(line.StartsWith("__ELEGIA_RESULT__:"))report=line.Substring("__ELEGIA_RESULT__:".Length);
    if(line.StartsWith("[ERROR]"))trouble=line;
    if(++seen%10==0)progress("Штатные тесты выполняются…");
   };
   p.ErrorDataReceived+=(s,e)=>{if(!String.IsNullOrWhiteSpace(e.Data))trouble=e.Data.Trim();};
   p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();p.WaitForExit();
   if(p.ExitCode!=0||report.Length==0)throw new IOException(trouble.Length==0?"Штатные тесты не создали отчёт.":trouble);
  }
  var path=Path.GetFullPath(report);
  if(!path.StartsWith(Path.Combine(util,"test results")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||!File.Exists(path))throw new IOException("Тесты вернули неизвестный путь к отчёту.");
  return path;
 }
}
sealed class SettingsSwitch : CheckBox {
 bool over;
 float thumb=0,from=0,to=0;
 readonly Stopwatch motion=new Stopwatch();
 readonly System.Windows.Forms.Timer frames=new System.Windows.Forms.Timer{Interval=15};
 const float Millis=220;
 public float KnobPosition{get{return thumb;}} public bool ForceAnimationForPreview=false,Compact=false;
 public SettingsSwitch(){
  AutoSize=false;Cursor=Cursors.Hand;DoubleBuffered=true;ResizeRedraw=true;Font=new Font("Segoe UI Semibold",10.5f);
  SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
  frames.Tick+=(s,e)=>{UpdatePosition();Invalidate();};
 }
 protected override void OnMouseEnter(EventArgs e){over=true;base.OnMouseEnter(e);Invalidate();}
 protected override void OnMouseLeave(EventArgs e){over=false;base.OnMouseLeave(e);Invalidate();}
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);thumb=to=Checked?1f:0f;}
 protected override void OnHandleDestroyed(EventArgs e){frames.Stop();motion.Reset();base.OnHandleDestroyed(e);}
 protected override void Dispose(bool disposing){if(disposing){frames.Stop();motion.Reset();base.Dispose(disposing);frames.Dispose();return;}base.Dispose(disposing);}
 void UpdatePosition(){
  if(!motion.IsRunning)return;
  float t=Math.Min(1f,(float)motion.Elapsed.TotalMilliseconds/Millis);
  float curve=t*t*(3f-2f*t);thumb=from+(to-from)*curve;
  if(t>=1){thumb=to;frames.Stop();motion.Reset();}
 }
 protected override void OnCheckedChanged(EventArgs e){
  UpdatePosition();from=thumb;to=Checked?1f:0f;
  if(!IsHandleCreated||(!ForceAnimationForPreview&&!SystemInformation.IsMenuAnimationEnabled)){thumb=to;frames.Stop();motion.Reset();}
  else{motion.Restart();frames.Start();}
  base.OnCheckedChanged(e);Invalidate();
 }
 static Color Blend(Color a,Color b,float t){
  return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
  if(Compact){
   if(Width<110||Height<29)return;
   var compact=new Rectangle(0,3,Width-1,Height-7);
   using(var shape=SoftButton.PathFor(compact,12))using(var b=new SolidBrush(over?Theme.Hover:Theme.Card))using(var p=new Pen(over||Focused?Theme.AccentBorder:Theme.Line)){g.FillPath(b,shape);g.DrawPath(p,shape);}
   var trackBox=new Rectangle(compact.Right-51,compact.Top+(compact.Height-20)/2,38,20);
   using(var shape=SoftButton.PathFor(trackBox,10))using(var b=new SolidBrush(Blend(Theme.Line,Theme.Accent,thumb)))g.FillPath(b,shape);
   using(var b=new SolidBrush(Color.White))g.FillEllipse(b,trackBox.X+2+18*thumb,trackBox.Y+2,16,16);
   using(var font=new Font("Segoe UI",9f))TextRenderer.DrawText(g,Text,font,new Rectangle(13,compact.Top,Math.Max(1,compact.Width-72),compact.Height),Theme.Secondary,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
   return;
  }
  if(Width<100||Height<50)return;
  var card=new Rectangle(7,5,Width-15,Height-15);
  for(int n=3;n>=0;n--)using(var path=SoftButton.PathFor(new Rectangle(card.X,card.Y+4+n,card.Width,card.Height),18))using(var b=new SolidBrush(Color.FromArgb(17,0,0,0)))g.FillPath(b,path);
  using(var path=SoftButton.PathFor(card,18))using(var b=new SolidBrush(over?Color.FromArgb(31,36,44):Color.FromArgb(24,28,34)))using(var p=new Pen(over||Focused?Color.FromArgb(62,115,111):Color.FromArgb(37,42,50))){g.FillPath(b,path);g.DrawPath(p,path);}
  var pill=new Rectangle(card.Right-68,card.Top+(card.Height-28)/2,52,28);
  var track=Blend(Color.FromArgb(37,42,50),Color.FromArgb(94,234,212),thumb);
  var inner=Blend(Color.FromArgb(37,42,50),Color.FromArgb(94,234,212),thumb);
  using(var path=SoftButton.PathFor(pill,14))
  using(var fill=new LinearGradientBrush(pill,track,inner,90f))
  using(var rim=new Pen(Blend(Color.FromArgb(46,51,59),Color.FromArgb(94,234,212),thumb))){g.FillPath(fill,path);g.DrawPath(rim,path);}
  float x=pill.X+4+24*thumb,y=pill.Y+4;
  using(var shadow=new SolidBrush(Color.FromArgb(65,0,0,0)))g.FillEllipse(shadow,x,y+2,20,20);
  var ball=new RectangleF(x,y,20,20);
  using(var b=new LinearGradientBrush(ball,Blend(Color.FromArgb(255,255,255),Color.FromArgb(255,255,255),thumb),Blend(Color.FromArgb(255,255,255),Color.FromArgb(255,255,255),thumb),90f))g.FillEllipse(b,ball);
  var fg=Color.FromArgb(255,255,255);var quiet=Color.FromArgb(160,168,180);var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis;
  TextRenderer.DrawText(g,Text,Font,new Rectangle(card.Left+23,card.Top+5,Math.Max(1,card.Width-98),24),fg,flags|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
  using(var mini=new Font("Segoe UI",9.25f))TextRenderer.DrawText(g,Checked?"Включена":"Выключена",mini,new Rectangle(card.Left+23,card.Top+27,Math.Max(1,card.Width-92),22),quiet,flags|TextFormatFlags.SingleLine);
 }
}
sealed class DropdownWell : Panel {
 public DropdownWell(){DoubleBuffered=true;ResizeRedraw=true;BackColor=Color.FromArgb(11,13,16);Padding=new Padding(8);Margin=new Padding(8,-6,13,16);}
 protected override void OnPaintBackground(PaintEventArgs e){
  base.OnPaintBackground(e);if(Width<6||Height<6)return;
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;var box=new Rectangle(1,1,Width-4,Height-5);
  using(var shadow=SoftButton.PathFor(new Rectangle(2,4,Width-4,Height-5),13))using(var b=new SolidBrush(Color.FromArgb(70,0,0,0)))g.FillPath(b,shadow);
  using(var shape=SoftButton.PathFor(box,13))
  using(var b=new SolidBrush(Color.FromArgb(24,28,34)))
  using(var line=new Pen(Color.FromArgb(62,115,111))){g.FillPath(b,shape);g.DrawPath(line,shape);}
 }
}
sealed class MintPicker : Button {
 public readonly List<object> Items=new List<object>();
 public readonly Panel OptionsPanel=new DropdownWell();
 public event EventHandler SelectedIndexChanged;
 int selected=-1,hovered=-1;
 bool hover;
 readonly ListBox options=new ListBox();
 public int SelectedIndex{get{return selected;}set{if(selected==value)return;selected=value;Invalidate();if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);}}
 public MintPicker(){
  Font=new Font("Segoe UI",10.5f);Height=43;Margin=new Padding(8,3,13,16);Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
  BackColor=Color.FromArgb(24,28,34);ForeColor=Color.FromArgb(255,255,255);AccessibleRole=AccessibleRole.ComboBox;
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  OptionsPanel.TabStop=false;OptionsPanel.Visible=false;
  options.Dock=DockStyle.Fill;options.BorderStyle=BorderStyle.None;options.IntegralHeight=false;options.BackColor=Color.FromArgb(24,28,34);
  options.ForeColor=ForeColor;options.Font=Font;options.DrawMode=DrawMode.OwnerDrawFixed;options.ItemHeight=37;options.AccessibleName="Варианты выбора";
  options.DrawItem+=PaintOption;OptionsPanel.Controls.Add(options);
  options.MouseMove+=(s,e)=>{int i=options.IndexFromPoint(e.Location);if(hovered!=i){hovered=i;options.Invalidate();}};
  options.MouseLeave+=(s,e)=>{hovered=-1;options.Invalidate();};
  options.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left)CommitChoice(options.IndexFromPoint(e.Location));};
  options.KeyDown+=(s,e)=>{
   if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){e.Handled=true;e.SuppressKeyPress=true;CommitChoice(options.SelectedIndex);}
   else if(e.KeyCode==Keys.Escape){e.Handled=true;e.SuppressKeyPress=true;Collapse(true);}
  };
  options.LostFocus+=(s,e)=>{
   if(IsDisposed||Disposing||!IsHandleCreated)return;
   try{BeginInvoke((Action)(()=>{if(!IsDisposed&&!Disposing&&!Focused&&!options.ContainsFocus)Collapse(false);}));}
   catch(InvalidOperationException){}
  };
  Click+=(s,e)=>Toggle();
 }
 public void CommitChoice(int index){
  if(index<0||index>=Items.Count)return;
  Collapse(true);SelectedIndex=index;
 }
 void Collapse(bool focus){
  if(OptionsPanel.IsDisposed||!OptionsPanel.Visible)return;
  OptionsPanel.Visible=false;hovered=-1;Invalidate();
  if(focus&&CanFocus)Focus();
 }
 void Toggle(){
  if(OptionsPanel.Visible){Collapse(true);return;}
  if(Items.Count==0||OptionsPanel.IsDisposed)return;
  if(Parent!=null)foreach(var other in Parent.Controls.OfType<MintPicker>())if(other!=this)other.Collapse(false);
  options.BeginUpdate();options.Items.Clear();options.Items.AddRange(Items.ToArray());
  options.SelectedIndex=selected>=0&&selected<Items.Count?selected:0;
  OptionsPanel.Height=Math.Min(37*Items.Count+18,252);options.EndUpdate();
  OptionsPanel.Visible=true;Invalidate();options.Focus();
 }
 void PaintOption(object sender,DrawItemEventArgs e){
  if(e.Index<0||e.Index>=options.Items.Count){e.DrawBackground();return;}
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var canvas=new SolidBrush(options.BackColor))g.FillRectangle(canvas,e.Bounds);
  bool current=e.Index==selected,highlight=e.Index==hovered||((e.State&DrawItemState.Selected)!=0&&options.Focused);
  if(current||highlight){
   var r=new Rectangle(e.Bounds.X+2,e.Bounds.Y+3,Math.Max(6,e.Bounds.Width-4),e.Bounds.Height-6);
   using(var p=SoftButton.PathFor(r,9))using(var b=new SolidBrush(highlight?Color.FromArgb(31,52,55):Color.FromArgb(27,46,49)))g.FillPath(b,p);
  }
  var tone=current?Color.FromArgb(94,234,212):ForeColor;
  TextRenderer.DrawText(g,Convert.ToString(options.Items[e.Index]),Font,new Rectangle(e.Bounds.X+13,e.Bounds.Y,e.Bounds.Width-45,e.Bounds.Height),tone,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
  if(current){
   int x=e.Bounds.Right-19,y=e.Bounds.Top+e.Bounds.Height/2;
   using(var pen=new Pen(tone,1.8f))g.DrawLines(pen,new[]{new Point(x-4,y),new Point(x-1,y+3),new Point(x+5,y-4)});
  }
 }
 protected override void OnMouseEnter(EventArgs e){hover=true;base.OnMouseEnter(e);Invalidate();}
 protected override void OnMouseLeave(EventArgs e){hover=false;base.OnMouseLeave(e);Invalidate();}
 protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
 protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;if(Width<6||Height<8)return;
  var box=new Rectangle(1,1,Width-3,Height-3);bool expanded=OptionsPanel.Visible;
  using(var path=SoftButton.PathFor(box,12))using(var b=new SolidBrush(hover||expanded?Color.FromArgb(31,36,44):BackColor))using(var p=new Pen(hover||Focused||expanded?Color.FromArgb(94,234,212):Color.FromArgb(37,42,50))){g.FillPath(b,path);g.DrawPath(p,path);}
  string value=selected>=0&&selected<Items.Count?Convert.ToString(Items[selected]):"Выбрать";
  TextRenderer.DrawText(g,value,Font,new Rectangle(13,0,Math.Max(1,Width-48),Height),ForeColor,TextFormatFlags.NoPadding|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
  int x=Width-21,y=Height/2,d=expanded?-1:1;
  using(var pen=new Pen(Color.FromArgb(94,234,212),1.6f))g.DrawLines(pen,new[]{new Point(x-4,y-2*d),new Point(x,y+2*d),new Point(x+4,y-2*d)});
 }
}




static class Bootstrap {
 const string Releases="https://github.com/Flowseal/zapret-discord-youtube/releases";
 public static bool Ready(string home){
  string dir=Path.Combine(home,"engine");
  try{Engine.CheckPackage(dir);return true;}catch(Exception){}
  using(var f=new Form()){
   f.Text="Elegia Zapret — подключение Flowseal";f.StartPosition=FormStartPosition.CenterScreen;
   f.FormBorderStyle=FormBorderStyle.FixedDialog;f.ClientSize=new Size(650,335);f.MaximizeBox=false;f.MinimizeBox=false;
   f.BackColor=Color.FromArgb(11,13,16);f.ForeColor=Color.FromArgb(255,255,255);f.Font=new Font("Segoe UI",10.5f);
   f.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
   var title=new Label{Text="Подключи Flowseal Zapret",Location=new Point(28,27),Size=new Size(594,42),Font=new Font("Segoe UI Semibold",21),ForeColor=Color.FromArgb(94,234,212)};
   var help=new Label{Text="1. Скачай ZIP из официальных релизов Flowseal.\r\n2. Распакуй его содержимое в engine рядом с приложением.\r\n3. Проверь, что engine\\service.bat лежит прямо в engine, без лишней папки.",Location=new Point(30,88),Size=new Size(593,85)};
   var note=new Label{Text="Оболочка поддерживает штатное меню проверенного Flowseal. Если пакет другой или меню изменилось, неизвестные действия не запустятся.",Location=new Point(30,175),Size=new Size(573,46),ForeColor=Color.FromArgb(160,168,180)};
   var feedback=new Label{Location=new Point(30,277),Size=new Size(584,48),ForeColor=Color.FromArgb(94,234,212)};
   Action check=()=>{
    try{Engine.CheckPackage(dir);f.DialogResult=DialogResult.OK;f.Close();}
    catch(Exception e){feedback.Text=e.Message;}
   };
   var g=new SoftButton{Text="Релизы Flowseal",Location=new Point(23,231),Size=new Size(184,49),Radius=14};
   var folder=new SoftButton{Text="Открыть engine",Location=new Point(212,231),Size=new Size(180,49),Radius=14};
   var done=new SoftButton{Text="Проверить engine",Location=new Point(397,231),Size=new Size(220,49),Radius=14};
   g.Click+=(s,e)=>{try{Process.Start(Releases);}catch(Exception x){feedback.Text=x.Message;}};
   folder.Click+=(s,e)=>{try{Directory.CreateDirectory(dir);Process.Start("explorer.exe","\""+dir.TrimEnd('\\')+"\"");}catch(Exception x){feedback.Text=x.Message;}};
   done.Click+=(s,e)=>check();
   f.Controls.AddRange(new Control[]{title,help,note,g,folder,done,feedback});f.AcceptButton=done;
   return f.ShowDialog()==DialogResult.OK;
  }
 }
}

