using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Hud : Form {
 [DllImport("user32")] static extern bool SetProcessDPIAware();
 [DllImport("user32")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr w,out int pid);
 [DllImport("user32")] static extern bool GetClientRect(IntPtr w,out Rectangle rect);
 [DllImport("user32")] static extern bool ClientToScreen(IntPtr w,ref Point p);
 [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
 [DllImport("user32")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 static string Edition(string name){
  if(name.Equals("eFootball",StringComparison.OrdinalIgnoreCase)) return "Steam";
  if(name.Equals("PesConsole-Shipping_console_wgd_Master",StringComparison.OrdinalIgnoreCase)) return "Xbox";
  return null;
 }
 static string Game(IntPtr h){
  int pid; GetWindowThreadProcessId(h,out pid);
  try {using(var p=Process.GetProcessById(pid)) return Edition(p.ProcessName);}
  catch{return null;}
 }
 static Rectangle Area(IntPtr h){
  Rectangle r; Point p=Point.Empty;
  if(!GetClientRect(h,out r)||!ClientToScreen(h,ref p)||r.Width<320||r.Height<200) throw new Exception("Janela indisponível");
  r.Location=p;return r;
 }
 static Bitmap Grab(Rectangle r){
  var b=new Bitmap(r.Width,r.Height);
  using(var g=Graphics.FromImage(b)) g.CopyFromScreen(r.Location,Point.Empty,r.Size);
  return b;
 }
 static Bitmap title=new Bitmap(Path.Combine(Application.StartupPath,"imagens","titulo.png"));
 static Bitmap prompt=new Bitmap(Path.Combine(Application.StartupPath,"imagens","aviso.png"));
 // Correlação do canal verde entre a referência e o quadro em (x,y), amostrando a cada 2 px.
 // Os pixels são copiados uma vez para a memória (GetPixel é muito lento): mesmo resultado, ~50× mais rápido.
 static double Match(Bitmap frame,Bitmap model,int x,int y){
  byte[] f=Greens(frame,ref lastFrame,ref lastFrameG),m=ModelGreens(model);
  int fw=frame.Width,fh=frame.Height,mw=model.Width,mh=model.Height;
  if(x<0||y<0||x+((mw-1)/2)*2>=fw||y+((mh-1)/2)*2>=fh)throw new ArgumentOutOfRangeException("Match fora do quadro");
  double a=0,b=0,aa=0,bb=0,ab=0,n=0;
  for(int j=0;j<mh;j+=2){
   int mr=j*mw,fr=(y+j)*fw+x;
   for(int i=0;i<mw;i+=2){
    double u=m[mr+i],v=f[fr+i];
    a+=u;b+=v;aa+=u*u;bb+=v*v;ab+=u*v;n++;
   }
  }
  double den=Math.Sqrt((aa*n-a*a)*(bb*n-b*b));
  return den>0?(ab*n-a*b)/den:0;
 }
 static Bitmap lastFrame;static byte[] lastFrameG;
 static System.Runtime.CompilerServices.ConditionalWeakTable<Bitmap,byte[]> modelG=new System.Runtime.CompilerServices.ConditionalWeakTable<Bitmap,byte[]>();
 static byte[] ModelGreens(Bitmap m){byte[] g;if(!modelG.TryGetValue(m,out g)){g=ExtractGreen(m);modelG.Add(m,g);}return g;}
 static byte[] Greens(Bitmap b,ref Bitmap key,ref byte[] cache){
  if(!ReferenceEquals(b,key)){cache=ExtractGreen(b);key=b;}
  return cache;
 }
 static byte[] ExtractGreen(Bitmap b){
  int w=b.Width,h=b.Height;var g=new byte[w*h];
  var d=b.LockBits(new Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
  try{
   var row=new byte[w*4];
   for(int y=0;y<h;y++){
    Marshal.Copy(d.Scan0+y*d.Stride,row,0,w*4);
    for(int x=0;x<w;x++)g[y*w+x]=row[x*4+1];   // BGRA: verde no byte 1
   }
  }finally{b.UnlockBits(d);}
  return g;
 }
 static Bitmap Ref(string name){return new Bitmap(Path.Combine(Application.StartupPath,"imagens",name+".png"));}
 [DllImport("user32")]static extern bool SetForegroundWindow(IntPtr h);
 Label info,stage,status,clock; Button run; Timer timer=new Timer(),ui=new Timer();IntPtr target;
 string last;int hits;
 // Tema escuro no estilo do painel de referência: cartões, status em destaque, prévia grande.
 Color mint=Color.FromArgb(255,211,122),dim=Color.FromArgb(169,188,206),
  bgColor=Color.FromArgb(8,14,24),card=Color.FromArgb(20,30,48),edge=Color.FromArgb(35,53,73),orange=Color.FromArgb(255,170,70);
 ListBox logView;Label[] stat=new Label[4];int matches,replays,sent;DateTime started;bool running;
 static Hud self;
 Panel Card(int x,int y,int w,int h,string title){
  var p=new Panel{BackColor=card};p.SetBounds(x,y,w,h);Controls.Add(p);StyleCard(p);
  if(title!=null)Txt(p,title,16,10,w-32,18,8,FontStyle.Bold,mint);
  return p;
 }
 Label Txt(Control parent,string text,int x,int y,int w,int h,float size,FontStyle style,Color color){
  var l=new Label{Text=text,ForeColor=color,BackColor=Color.Transparent,Font=new Font("Segoe UI",size,style),AutoEllipsis=true};
  l.SetBounds(x,y,w,h);parent.Controls.Add(l);return l;
 }
 Button Btn(string text,int y,int h,Color bg,Color fg){
  var b=new Button{Text=text,BackColor=bg,ForeColor=fg,FlatStyle=FlatStyle.Flat,Font=new Font("Segoe UI",12,FontStyle.Bold),Cursor=Cursors.Hand};
  b.FlatAppearance.BorderSize=0;b.SetBounds(584,y,296,h);Round(b,12);Controls.Add(b);return b;
 }
 Hud(){
  self=this;
  Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  Text="eFootball Bot";BackColor=bgColor;ClientSize=new Size(900,600);DoubleBuffered=true;
  FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.Manual;Location=new Point(10,40);
  Paint+=DrawBrand;
  Txt(this,"eFootball Bot",68,10,250,32,17,FontStyle.Bold|FontStyle.Italic,mint);
  Txt(this,"Eventos contra a IA e login diário",70,43,258,20,9,FontStyle.Regular,dim);
  BuildVersionLabel();
  status=Txt(this,"●  Parado",680,22,132,32,10,FontStyle.Bold,dim);
  Round(status,15);status.BackColor=edge;status.TextAlign=ContentAlignment.MiddleCenter;
  clock=Txt(this,"00:00:00",814,22,72,32,11,FontStyle.Bold,Color.White);clock.TextAlign=ContentAlignment.MiddleRight;
  // prévia ao vivo
  var pv=Card(20,80,544,306,null);
  preview=new PictureBox{BackColor=Color.Black,SizeMode=PictureBoxSizeMode.StretchImage};
  preview.SetBounds(0,0,544,306);pv.Controls.Add(preview);
  Round(preview,9);preview.Paint+=DrawStandby;
  // registro
  var lg=Card(20,488,860,102,"ATIVIDADE DA SESSÃO");
  logView=new ListBox{BackColor=card,ForeColor=Color.FromArgb(205,214,230),BorderStyle=BorderStyle.None,Font=new Font("Consolas",9),IntegralHeight=false};
  logView.SetBounds(16,32,828,64);lg.Controls.Add(logView);
  // etapa atual
  var st=Card(584,80,296,150,null);
  Txt(st,"ETAPA ATUAL",16,10,88,18,8,FontStyle.Bold,mint);
  stage=Txt(st,"Pronto",16,32,264,34,15,FontStyle.Bold,Color.White);
  info=Txt(st,"Feche o jogo e selecione as contas.",16,72,264,69,10,FontStyle.Regular,dim);
  BuildPadOffNotice(st);
  // conta em coleta agora, na mesma linha do título
  accountNow=Txt(st,"",106,8,178,20,9,FontStyle.Bold,Color.White);accountNow.TextAlign=ContentAlignment.MiddleRight;accountNow.UseMnemonic=false;
  // contadores
  var sc=Card(20,398,544,78,null);
  sc.Paint+=(s,e)=>{using(var pen=new Pen(edge))for(int i=1;i<4;i++)e.Graphics.DrawLine(pen,i*135,14,i*135,64);};
  pv.VisibleChanged+=(s,e)=>sc.Visible=pv.Visible;
  string[] names={"PARTIDAS","REPLAYS PULADOS","COMANDOS","TEMPO ATIVO"};
  for(int i=0;i<4;i++){
   int x=12+i*135,y=10;
   Txt(sc,names[i],x,y,130,18,8,FontStyle.Bold,dim);
   stat[i]=Txt(sc,i==3?"00:00":"0",x,y+20,130,40,18,FontStyle.Bold|FontStyle.Italic,i==3?mint:Color.White);
  }
  BuildAccountTabs(pv,lg);
  BuildUpdateButton();
  // controles
  var options=Card(584,242,296,166,null);
  // três tarefas independentes, na ordem em que o bot faz em cada conta
  dailyBox=TaskOption(options,"Login diário",2,true);   // já abre marcado
  weeklyBox=TaskOption(options,"Evento semanal",29,true);
  BuildLevelOption(options);
  BuildSkillOption(options,83);
  miniBox=TaskOption(options,"Mini tela • evento em segundo plano",111,true,false);
  miniBox.Font=new Font("Segoe UI",9);miniBox.ForeColor=dim;
  BuildShutdownOption(options,136);
  run=Btn("Ativar",420,56,mint,bgColor);
  BuildSkillButton();
  StartGold();
  run.Click+=(s,e)=>ToggleTasks();
  weeklyBox.CheckedChanged+=(s,e)=>UpdateRunButton();
  dailyBox.CheckedChanged+=(s,e)=>UpdateRunButton();
  UpdateRunButton();
  ui.Interval=1000;ui.Tick+=(s,e)=>RefreshClock();ui.Start();RefreshClock();
  FormClosed+=(s,e)=>LeaveMini();
  timer.Interval=160;timer.Tick+=(s,e)=>{try{Scan();}catch(Exception ex){Stop("Pausado",ex.Message);}};
  BuildBar();
 }
 class MiniSwitch:CheckBox {
  int start,pos;bool drag;
  public MiniSwitch(){DoubleBuffered=true;}
  protected override void OnMouseDown(MouseEventArgs e){
   start=e.X;drag=false;base.OnMouseDown(e);
  }
  protected override void OnMouseMove(MouseEventArgs e){
   if(Capture&&e.Button==MouseButtons.Left&&start>=Width-52&&Math.Abs(start-e.X)>3)drag=true;
   pos=e.X;if(drag)Invalidate();base.OnMouseMove(e);
  }
  protected override void OnClick(EventArgs e){
   if(drag){drag=false;if(Checked==(pos>=Width-28)){Invalidate();return;}}
   base.OnClick(e);
  }
  protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);drag=false;Invalidate();}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(Parent.BackColor);
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   TextRenderer.DrawText(g,Text,Font,new Rectangle(0,0,Width-55,30),Enabled?ForeColor:Color.LightGray,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
   int x=Width-48;
   using(var b=new SolidBrush(Checked?Color.FromArgb(255,211,122):Color.FromArgb(74,89,113))){
    g.FillEllipse(b,x,5,20,20);g.FillRectangle(b,x+10,5,20,20);g.FillEllipse(b,x+20,5,20,20);
   }
   int center=drag&&Capture?Math.Max(x+10,Math.Min(x+30,pos)):x+(Checked?30:10);
   g.FillEllipse(Checked?Brushes.MidnightBlue:Brushes.White,center-7,8,14,14);
   if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
  }
 }
 CheckBox miniBox,weeklyBox,dailyBox;
 CheckBox TaskOption(Control parent,string text,int y,bool value,bool slider=true){
  CheckBox option=slider?new MiniSwitch():new CheckBox();
  option.Text=text;option.Checked=value;option.ForeColor=Color.White;option.Cursor=Cursors.Hand;option.Font=new Font("Segoe UI",10,FontStyle.Bold);
  option.SetBounds(14,y,274,30);parent.Controls.Add(option);return option;
 }
 void ToggleTasks(){
  if(bonusBusy){CancelDaily();return;}
  if(running){Stop("Parado","Nenhum comando ativo.");return;}
  if(!dailyBox.Checked&&!weeklyBox.Checked&&!skillBox.Checked)return;
  // Qualquer tarefa roda na fila de contas. Sem conta marcada, eventos e habilidades usam o jogo já aberto.
  if(dailyBox.Checked||SelectedBonus().Count>0||!GameAlreadyOpen()){
   showAccounts();
   if(SelectedBonus().Count==0){
    bonusInfo.Text="Marque as contas desejadas e clique em Ativar.";
    stage.Text="Selecione as contas";info.Text=bonusInfo.Text;return;
   }
   StartBonus();return;
  }
  if(weeklyBox.Checked)StartRun();
  else StartSkills(SkillMax,true);
 }
 // Tarefas marcadas, para os avisos e o registro.
 string TasksText(){
  var t=new List<string>();
  if(dailyBox.Checked)t.Add("Login diário");
  if(weeklyBox.Checked)t.Add("Evento semanal");
  if(skillBox.Checked)t.Add("Pegar habilidades");
  return string.Join(" + ",t);
 }
 void QueueStatus(){
  status.Text="●  "+(dailyBox.Checked?"Login diário":weeklyBox.Checked?"Eventos":"Habilidades");status.ForeColor=mint;
 }
 void UpdateRunButton(){
  bool busy=running||bonusBusy;
  weeklyBox.Enabled=dailyBox.Enabled=skillBox.Enabled=!busy;if(levelBox!=null)levelBox.Enabled=!busy;
  miniBox.Enabled=!busy&&weeklyBox.Checked;
  if(!busy&&stage.Text=="Pronto")info.Text=dailyBox.Checked||weeklyBox.Checked||skillBox.Checked?"Feche o jogo e selecione as contas.":"Selecione uma tarefa para começar.";
  run.Enabled=busy||dailyBox.Checked||weeklyBox.Checked||skillBox.Checked;
  run.Text=busy?"■   Desativar":"▶   Ativar bot";
  if(skillButton!=null)skillButton.Enabled=!busy;
  run.BackColor=busy?Color.FromArgb(185,40,61):mint;
  run.ForeColor=busy?Color.White:bgColor;
  RefreshPadOffNotice();
 }
 void Stop(string a,string b){
  timer.Stop();LeaveMini();miniBox.Enabled=true;stage.Text=a;info.Text=b;
  running=false;
  weeklyComplete=a=="Lista concluída";
  UpdateRunButton();
  if(a=="Parado"){status.Text="●  Parado";status.ForeColor=dim;}else{status.Text="●  Pausado";status.ForeColor=orange;}
  Log("STOP "+a+" | "+b);
  if(weeklyComplete&&!bonusBusy){
   if(skillBox.Checked)BeginInvoke((Action)(()=>StartSkills(SkillMax,true)));   // eventos prontos: agora as habilidades
   else ShutdownIfAsked("Evento semanal");
  }
 }
 // Conta em coleta agora ("1/3 • nome"); vazio com o bot parado. Aparece também no título da janela.
 Label accountNow;string queuePos="";
 string AccountNow(){
  if(!running&&!bonusBusy)return "";
  var p=currentProfiles.Find(x=>x.Key!=null&&x.Key==playingKey);
  string name=p!=null?p.Name:notifyAccount;
  if(p!=null&&queuePos!="")name=queuePos+" • "+name;
  if(string.IsNullOrEmpty(name)&&running&&target!=IntPtr.Zero){   // só eventos, sem fila: conta conectada nesse jogo
   bool xbox=Game(target)=="Xbox";
   var on=currentProfiles.Find(x=>x.Active&&(x.Platform=="XBOX")==xbox);
   if(on!=null)name=on.Name;
  }
  return name??"";
 }
 void RefreshAccountNow(){
  string who=AccountNow();
  if(accountNow.Text!=who)accountNow.Text=who;
  string title="eFootball Bot"+(who==""?"":" • "+who);if(Text!=title)Text=title;
 }
 void RefreshClock(){
  RefreshAccountNow();
  clock.Text=DateTime.Now.ToString("HH:mm:ss");RefreshPadOffNotice();
  if(running){var t=DateTime.Now-started;stat[3].Text=((int)t.TotalHours>0?((int)t.TotalHours)+":":"")+t.ToString(@"mm\:ss");}
  stat[0].Text=matches.ToString();stat[1].Text=replays.ToString();stat[2].Text=sent.ToString();
 }
 // Registro resumido no painel (o arquivo evento.log continua completo).
 void AddLog(string msg){
  if(msg.StartsWith("STATE replay")||msg.StartsWith("STATE intro"))return;
  string t=msg;
  if(t.StartsWith("STATE ")){int a=t.IndexOf(" -> ");t=Caption(t.Substring(6,a-6))+"  →  "+t.Substring(a+4).Split(' ')[0];}
  else if(t.StartsWith("UNKNOWN"))t="Tela desconhecida (captura salva)";
  else if(t.StartsWith("STOP "))t="Parou: "+t.Substring(5);
  else if(t.StartsWith("START "))t="Iniciado: "+t.Substring(6);
  logView.Items.Insert(0,DateTime.Now.ToString("HH:mm:ss")+"  "+t);
  while(logView.Items.Count>80)logView.Items.RemoveAt(logView.Items.Count-1);
 }
 void StartRun(){
  if(timer.Enabled)return;
  target=GetForegroundWindow();
  if(Game(target)==null){
   target=IntPtr.Zero;
   foreach(var name in new[]{"eFootball","PesConsole-Shipping_console_wgd_Master"})
    foreach(var p in Process.GetProcessesByName(name))using(p){
     if(p.MainWindowHandle==IntPtr.Zero)continue;
     if(target!=IntPtr.Zero){Stop("Dois jogos abertos","Deixe apenas um jogo aberto e clique em Ativar.");return;}
     target=p.MainWindowHandle;
    }
  }
  if(target==IntPtr.Zero){Stop("Jogo fechado","Abra o eFootball e tente novamente.");return;}
  weeklyComplete=false;
  ResetFlow();hits=0;last="";
  mini=false;
  if(miniBox.Checked){
   mini=EnterMini();
   if(!mini)info.Text="Controle virtual indisponível. Modo normal.";
  }
  if(!mini)SetForegroundWindow(target);
  ShowPreview(mini);miniBox.Enabled=false;
  running=true;started=DateTime.Now;matches=replays=sent=0;eventNoticeAt=-1;
  status.Text=mini?"●  Rodando • mini":"●  Rodando";status.ForeColor=mint;RefreshClock();
  UpdateRunButton();
  stage.Text="Procurando menu";info.Text=Game(target)+"  •  Eventos semanais";timer.Start();Log("START "+Game(target));
 }
}
