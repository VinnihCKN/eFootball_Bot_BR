using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

// Janelinha "Abrindo o bot…", do clique até o painel aparecer. Não usa nada da Hud, para abrir na hora.
// Quando há versão nova, o executável precisa fechar para ser recompilado: uma cópia dele
// (dados\carregando.exe) mantém a janelinha na tela até o painel da versão nova abrir.
class Carregando:Form {
 [DllImport("user32")]static extern bool SetProcessDPIAware();
 [DllImport("user32")]static extern bool AllowSetForegroundWindow(int pid);
 // Existe enquanto alguém está abrindo o bot; é sinalizado quando o painel aparece.
 const string OpenName="Local\\eFootballBot.Abrindo",TakenName="Local\\eFootballBot.JanelinhaPronta";
 static EventWaitHandle opening;
 static Carregando window;
 static readonly object gate=new object();

 // false = o bot já está sendo aberto por outro clique.
 internal static bool Start(){
  bool first;
  opening=new EventWaitHandle(false,EventResetMode.ManualReset,OpenName,out first);
  if(!first)return Environment.GetEnvironmentVariable("EFOOTBALL_CHECKED")!=null;   // aberto pelo iniciar.cmd: a cópia já mostra a janelinha
  SetProcessDPIAware();Application.EnableVisualStyles();
  var t=new Thread(()=>{
   try{
    var w=new Carregando(AppDomain.CurrentDomain.BaseDirectory,"Procurando atualização…");
    lock(gate){if(opening==null)return;window=w;var h=w.Handle;}
    Application.Run(w);
   }catch{}
  });
  t.SetApartmentState(ApartmentState.STA);t.IsBackground=true;t.Start();
  return true;
 }
 internal static void Say(string text){
  lock(gate){if(window==null)return;try{window.BeginInvoke((Action)(()=>{window.message=text;window.Invalidate();}));}catch{}}
 }
 // O painel apareceu (ou a abertura terminou): some com a janelinha, a deste processo ou a da cópia.
 internal static void Finish(){Drop(true);}
 static void Drop(bool ready){
  lock(gate){
   if(opening==null)return;
   if(ready)opening.Set();opening.Dispose();opening=null;
   if(window!=null)try{window.BeginInvoke((Action)window.Close);}catch{}
   window=null;
  }
 }
 // Passa a janelinha para a cópia e só volta quando ela já está na tela.
 internal static void HandOver(int updaterPid){
  try{
   string root=AppDomain.CurrentDomain.BaseDirectory,copy=Path.Combine(root,"dados","carregando.exe");
   Directory.CreateDirectory(Path.GetDirectoryName(copy));
   File.Copy(Application.ExecutablePath,copy,true);
   using(var taken=new EventWaitHandle(false,EventResetMode.ManualReset,TakenName)){
    using(Process.Start(new ProcessStartInfo(copy,"carregando "+updaterPid){WorkingDirectory=root,UseShellExecute=false}))taken.WaitOne(5000);
   }
  }catch{}
  Drop(false);
 }
 internal static int RunCopy(string[] args){
  SetProcessDPIAware();Application.EnableVisualStyles();
  int pid;if(args.Length<2||!int.TryParse(args[1],out pid))return 1;
  string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
  Process updater=null;try{updater=Process.GetProcessById(pid);}catch{}
  bool opened=false;
  using(var done=new EventWaitHandle(false,EventResetMode.ManualReset,OpenName))
  using(var w=new Carregando(root,"Instalando a versão nova… pode levar um minuto."))
  using(var check=new System.Windows.Forms.Timer{Interval=100}){
   var total=Stopwatch.StartNew();Stopwatch ended=null;
   w.Shown+=(s,e)=>{
    w.Update();
    EventWaitHandle taken;if(EventWaitHandle.TryOpenExisting(TakenName,out taken))using(taken)taken.Set();
   };
   check.Tick+=(s,e)=>{
    AllowSetForegroundWindow(-1);   // deixa o painel novo vir para a frente
    if(done.WaitOne(0)){opened=true;w.Close();return;}
    if(ended==null&&(updater==null||updater.HasExited)){ended=Stopwatch.StartNew();w.message="Abrindo o bot…";}
    if(ended!=null&&ended.Elapsed.TotalSeconds>30||total.Elapsed.TotalMinutes>5)w.Close();
   };
   check.Start();
   Application.Run(w);
  }
  if(!opened)MessageBox.Show("A versão nova não abriu. Abra o iniciar.cmd, na pasta do bot, para ver o motivo.","Efootball Bot BR",MessageBoxButtons.OK,MessageBoxIcon.Warning);
  return opened?0:1;
 }

 readonly Stopwatch clock=Stopwatch.StartNew();
 readonly System.Windows.Forms.Timer animation=new System.Windows.Forms.Timer{Interval=30};
 Bitmap logo;
 string message;
 Carregando(string root,string text){
  message=text;
  Text="Abrindo o Efootball Bot BR";FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterScreen;
  AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(420,120);BackColor=Color.FromArgb(8,14,24);
  DoubleBuffered=true;ControlBox=false;Cursor=Cursors.AppStarting;
  try{
   using(var image=Image.FromFile(Path.Combine(root,"imagens","logo.png")))
    logo=new Bitmap(image,88,88);
  }catch(Exception ex){Debug.WriteLine(ex);}
  try{
   Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
   if(logo==null && Icon!=null)logo=Icon.ToBitmap();
  }catch(Exception ex){Debug.WriteLine(ex);}
  animation.Tick+=(s,e)=>Invalidate();animation.Start();
  Disposed+=(s,e)=>{animation.Dispose();if(logo!=null)logo.Dispose();};
 }
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;double t=clock.Elapsed.TotalSeconds;
  var gold=Color.FromArgb(255,211,122);var track=Color.FromArgb(35,53,73);
  g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
  using(var line=new Pen(track))g.DrawRectangle(line,0,0,Width-1,Height-1);
  if(logo!=null)g.DrawImage(logo,new Rectangle(34,30,44,44));
  using(var ring=new Pen(track,4))g.DrawEllipse(ring,24,20,64,64);
  using(var arc=new Pen(gold,4){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawArc(arc,24,20,64,64,(float)(t*300%360),90);
  using(var title=new Font("Segoe UI",20,FontStyle.Bold,GraphicsUnit.Pixel))
   TextRenderer.DrawText(g,"Abrindo o Efootball Bot BR",title,new Point(104,24),Color.White,TextFormatFlags.NoPadding);
  using(var small=new Font("Segoe UI",14,GraphicsUnit.Pixel))
   TextRenderer.DrawText(g,message,small,new Point(105,56),Color.FromArgb(169,188,206),TextFormatFlags.NoPadding);
  using(var back=new SolidBrush(track))g.FillRectangle(back,1,Height-6,Width-2,5);
  int x=(int)(t*320%(Width+130))-130;
  g.SetClip(new Rectangle(1,Height-6,Width-2,5));
  using(var bar=new SolidBrush(gold))g.FillRectangle(bar,x,Height-6,130,5);
  g.ResetClip();
 }
}
