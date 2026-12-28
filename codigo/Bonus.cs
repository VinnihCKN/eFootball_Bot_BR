using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Hud {
 readonly HashSet<string> bonusSelection=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 List<Profile> currentProfiles=new List<Profile>();
 Label bonusSummary;
 bool weeklyComplete;
 Label bonusInfo;
 CancellationTokenSource bonusCancel;
 bool bonusBusy;
 string lastBonusLog;
 bool errorPending;
 bool autoConfirm;   // ativado pelo celular ou pela linha de comando: não pergunta antes de reiniciar a Steam, só nesta vez
 readonly Dictionary<string,Label> bonusBadges=new Dictionary<string,Label>();
 readonly Dictionary<string,string> bonusResults=new Dictionary<string,string>();
 void ShowBonusResult(Profile p,string result){
  bonusResults[p.Key]=result;
  Label badge;
  if(!bonusBadges.TryGetValue(p.Key,out badge))return;
  bool three=result.Contains("\n");
  badge.SetBounds(badge.Left,three?2:8,badge.Width,three?66:54);
  badge.Font=new Font("Segoe UI",three?8:9,FontStyle.Bold);
  badge.Text=p.State+"\n"+result;
  badge.ForeColor=result=="Bônus confirmado"||result.StartsWith("✓")?mint:orange;
 }

 // Contas já coletadas no dia do jogo, salvas em coletas.txt ("chave|dia|hora").
 // O dia do jogo vira às 23h: das 23h às 22h59 do dia seguinte é a mesma coleta.
 static string DoneFile{get{return DataFile("coletas.txt");}}
 static string GameDay(DateTime t){return t.AddHours(1).ToString("yyyy-MM-dd");}
 static Dictionary<string,string> ReadDone(){
  var done=new Dictionary<string,string>();
  try{
   if(!File.Exists(DoneFile))return done;
   string today=GameDay(DateTime.Now);
   foreach(var l in File.ReadAllLines(DoneFile)){
    var f=l.Split('|');
    if(f.Length>=3&&f[1]==today)done[f[0]]=f[2];
   }
  }catch{}
  return done;
 }
 static string DoneToday(string key){
  string time;return key!=null&&ReadDone().TryGetValue(key,out time)?time:null;
 }
 // when = quando o login foi feito; as marcas de hoje das outras contas são mantidas.
 static void MarkDone(string key,DateTime when){
  var done=ReadDone();done.Remove(key);
  string today=GameDay(DateTime.Now);
  try{File.WriteAllLines(DoneFile,done.Select(d=>d.Key+"|"+today+"|"+d.Value).Concat(new[]{key+"|"+GameDay(when)+"|"+when.ToString("HH:mm")}));}catch{}
 }
 static string DoneText(string time){return "✓ Coletado hoje às "+time;}

 // Evento semanal: o jogo traz eventos novos domingo às 23h e quinta às 8h.
 // A conta que terminou a lista fica com check até a próxima dessas viradas (eventos.txt: "chave|período|quando").
 static DateTime EventPeriod(DateTime t){
  var day=t.Date;
  for(int i=0;i<8;i++){
   var d=day.AddDays(-i);
   if(d.DayOfWeek==DayOfWeek.Sunday&&d.AddHours(23)<=t)return d.AddHours(23);
   if(d.DayOfWeek==DayOfWeek.Thursday&&d.AddHours(8)<=t)return d.AddHours(8);
  }
  return day;
 }
 static string EventFile{get{return DataFile("eventos.txt");}}
 static string PeriodKey(DateTime t){return EventPeriod(t).ToString("yyyy-MM-dd HH");}
 static Dictionary<string,string> ReadEventsDone(){
  var done=new Dictionary<string,string>();
  try{
   if(!File.Exists(EventFile))return done;
   string now=PeriodKey(DateTime.Now);
   foreach(var l in File.ReadAllLines(EventFile)){
    var f=l.Split('|');
    if(f.Length>=3&&f[1]==now)done[f[0]]=f[2];
   }
  }catch{}
  return done;
 }
 static string EventsDone(string key){
  string when;return key!=null&&ReadEventsDone().TryGetValue(key,out when)?when:null;
 }
 // started = quando a lista começou a ser jogada.
 static void MarkEventsDone(string key,DateTime started){
  var done=ReadEventsDone();done.Remove(key);
  string now=PeriodKey(DateTime.Now);
  try{File.WriteAllLines(EventFile,done.Select(d=>d.Key+"|"+now+"|"+d.Value).Concat(new[]{key+"|"+PeriodKey(started)+"|"+DateTime.Now.ToString("dd/MM HH:mm")}));}catch{}
 }
 static string NextEventsText(){
  var p=EventPeriod(DateTime.Now);
  var next=p.DayOfWeek==DayOfWeek.Sunday?p.Date.AddDays(4).AddHours(8):p.Date.AddDays(3).AddHours(23);
  return (next.DayOfWeek==DayOfWeek.Sunday?"dom":"qui")+" "+next.ToString("HH")+"h";
 }
 static string EventsText(string when){return "✓ Eventos até "+NextEventsText();}
 // Linhas de check da conta (login do dia e eventos da semana); null se não tem nenhum.
 static string DoneSummary(string key){
  string d=DoneToday(key),e=EventsDone(key);
  if(d==null&&e==null)return null;
  return (d!=null?DoneText(d):"")+(d!=null&&e!=null?"\n":"")+(e!=null?EventsText(e):"");
 }
 bool diaryFailed;
 // O que falta na conta: {login, eventos, habilidades}. Cada tarefa só conta se estiver marcada.
 // Só com Pegar habilidades marcado, entra sempre: podem ter chegado fichas novas depois da última vez.
 static bool[] Pending(bool daily,bool weekly,bool skills,bool loginDone,bool eventsDone,bool skillsDone){
  return new[]{daily&&!loginDone,weekly&&!eventsDone,skills&&(!skillsDone||!daily&&!weekly)};
 }
 // Resultado mostrado na conta quando o login diário não está marcado.
 string TaskResult(string key){
  var t=new List<string>();string e=weeklyBox.Checked?EventsDone(key):null;
  if(e!=null)t.Add(EventsText(e));
  if(skillBox.Checked)t.Add(report.Skills.StartsWith("Parou")?"Habilidades: parou":"✓ Habilidades: "+skillsGot.Count);
  return t.Count>0?string.Join("\n",t):"Concluída";
 }
 // Partida em andamento no jogo que já estava aberto.
 async Task<bool> MatchRunning(){
  foreach(var n in new[]{"eFootball","PesConsole-Shipping_console_wgd_Master"})
   foreach(var p in Process.GetProcessesByName(n))using(p){
    var h=p.MainWindowHandle;if(h==IntPtr.Zero)continue;
    ForceForeground(h);PanelBehind(h);await Task.Delay(800);
    try{using(var b=Grab(Area(h))){string k=Read(b);return k=="field"||k=="map"||k=="interval";}}catch{return false;}
   }
  return false;
 }
 void BuildBonusControls(Panel page){
  bonusInfo=Txt(page,"Feche o eFootball antes de iniciar. A troca de conta reinicia a Steam.",20,347,504,61,10,FontStyle.Regular,dim);
  bonusSummary=Txt(page,"",20,413,504,66,10,FontStyle.Bold,mint);
  bonusSummary.BackColor=bgColor;bonusSummary.TextAlign=ContentAlignment.MiddleCenter;
  FormClosing+=(s,e)=>{if(bonusBusy){e.Cancel=true;CancelDaily();}};
  bonusInfo.TextChanged+=(s,e)=>{
   if(bonusBusy&&!running)info.Text=bonusInfo.Text;
   if(bonusBusy&&bonusInfo.Text!=lastBonusLog){lastBonusLog=bonusInfo.Text;Log("BONUS "+bonusInfo.Text.Replace("\n"," "));}
  };
  UpdateBonusLabel();
 }
 void CancelDaily(){
  if(!bonusBusy)return;
  bonusCancel.Cancel();
  if(running)Stop("Parado","Fila cancelada.");
  bonusInfo.Text="Cancelando a fila…";
 }
 List<Profile> SelectedBonus(){
  return currentProfiles.Where(x=>x.Key!=null&&bonusSelection.Contains(x.Key))
    .OrderBy(x=>x.Platform=="XBOX"?2:x.Active?0:1).ToList();
 }
 void UpdateBonusLabel(){
  var n=SelectedBonus().Count;
  bonusSummary.Text=bonusBusy?"Fila ativa • clique em Desativar para parar":
   (n==0?"Nenhuma conta selecionada":n==1?"1 conta selecionada":n+" contas selecionadas")+
   "\nMarque as tarefas no Painel e clique em Ativar.";
 }
 static bool AnyProcess(string name){
  bool open=false;foreach(var p in Process.GetProcessesByName(name))using(p)open|=Alive(p);return open;
 }
 static bool GameAlreadyOpen(){
  return AnyProcess("eFootball")||AnyProcess("PesConsole-Shipping_console_wgd_Master");
 }
 async void StartBonus(){
  bool noPrompt=autoConfirm;autoConfirm=false;
  if(bonusBusy||running){
   bonusInfo.Text=running?"Desative os eventos antes de começar.":"A fila já está em andamento.";return;
  }
  var queue=SelectedBonus();
  if(queue.Count==0)return;
  // Jogo já aberto (ex.: o bot reiniciou no meio de uma partida): se for de uma conta marcada,
  // ela vai para o começo da fila e o bot continua desse jogo em vez de abrir outro.
  adopted=null;
  if(!attachOpen&&GameAlreadyOpen()){
   adopted=await OpenGameOwner(queue);
   if(adopted==null){bonusInfo.Text="Feche o eFootball antes de iniciar: o jogo aberto não é de uma conta marcada.";return;}
   queue.Remove(adopted);queue.Insert(0,adopted);
   Log("BONUS jogo já aberto na conta "+adopted.Name+": continuando desse jogo");
   if(!dailyBox.Checked&&!weeklyBox.Checked&&await MatchRunning()){   // só habilidades: não abandona a partida
    adopted=null;bonusInfo.Text="Há uma partida em andamento. Termine a partida e ative de novo.";
    stage.Text="Partida em andamento";info.Text=bonusInfo.Text;return;
   }
  }
  bool switchSteam=queue.Any(p=>p.Platform!="XBOX"&&!SteamConnected(p));
  if(switchSteam&&!noPrompt&&MessageBox.Show(this,"Para trocar de conta, o bot fecha e reabre a Steam. Salve outros jogos e aguarde o fim dos downloads. A última conta usada ficará ativa. Continuar?","Trocar de conta",MessageBoxButtons.YesNo,MessageBoxIcon.Information)!=DialogResult.Yes)return;
  if(running||bonusBusy||(adopted==null&&!attachOpen&&GameAlreadyOpen()))return;   // clicado de novo enquanto conferia o jogo aberto
  bonusBusy=true;bonusCancel=new CancellationTokenSource();
  var token=bonusCancel.Token;
  accountRows.Enabled=refreshAccounts.Enabled=false;
  UpdateRunButton();stage.Text="Fila de contas";QueueStatus();Log("BONUS tarefas: "+TasksText());
  UpdateBonusLabel();accountTime.Text="Fila em andamento • deixe o jogo em primeiro plano";
  foreach(var p in queue)ShowBonusResult(p,"Na fila");
  Profile current=null;reports.Clear();
  int finished=0,confirmed=0;
  string name="";
  int failed=0,skipped=0;
  bool queueDone=false;
  try{
   foreach(var p in queue){
    token.ThrowIfCancellationRequested();
    name=p.Name;current=p;notifyAccount=p.Name;StartReport(p.Name);playingKey=p.Key;queuePos=queue.Count>1?(finished+failed+skipped+1)+"/"+queue.Count:"";RefreshAccountNow();ShowBonusResult(p,"Verificando…");
    Log("BONUS ▶ conta "+(finished+failed+1)+"/"+queue.Count+": "+p.Platform.Split(' ')[0]+" "+p.Name);
    try{
    string prefix=(finished+1)+"/"+queue.Count+" • "+name;
    // Pula a conta só se não falta nada das tarefas marcadas: login do dia (vira às 23h), eventos
    // desta semana (viram dom 23h / qui 8h) e fichas de habilidade ainda não conferidas hoje.
    var left=Pending(dailyBox.Checked,weeklyBox.Checked,skillBox.Checked,DoneToday(p.Key)!=null,EventsDone(p.Key)!=null,SkillsDoneToday(p.Key));
    if(!left[0]&&!left[1]&&!left[2]){
     ShowBonusResult(p,DoneSummary(p.Key));skipped++;report.Skipped=true;
     Log("BONUS ⏭ "+p.Name+": nada a fazer em "+TasksText());
     if(p==adopted){adopted=null;await CloseGameAfterError(token);}   // nada a fazer nesse jogo: libera para a próxima conta
     continue;
    }
    if(p!=adopted&&!attachOpen&&GameAlreadyOpen())throw new InvalidOperationException("Outro jogo está aberto.");
    if(p.Platform=="XBOX"){
     bonusInfo.Text=prefix+" • Verificando o perfil Xbox…";
     await VerifyXbox(p,token);
    }else{
     bonusInfo.Text=prefix+" • Conferindo a sessão Steam…";
     await ActivateSteam(p,token);
     foreach(var row in currentProfiles.Where(x=>x.Platform!="XBOX"&&x.Key!=null)){
      row.Active=row.Key==p.Key;
      row.State=row.Active?"Conectada":"Salva";
      string result;
      if(bonusResults.TryGetValue(row.Key,out result))ShowBonusResult(row,result);
      else if(bonusBadges.ContainsKey(row.Key)){
       bonusBadges[row.Key].Text=row.State;
       bonusBadges[row.Key].ForeColor=row.Active?mint:dim;
      }
     }
     ShowBonusResult(p,"Sessão confirmada");
    }
    token.ThrowIfCancellationRequested();
    if(p!=adopted&&!attachOpen&&GameAlreadyOpen())throw new InvalidOperationException("O jogo já foi aberto fora da coleta.");
    bonusInfo.Text=prefix+" • Abrindo eFootball…";
    diaryFailed=false;
    bool ok=false;
    // Queda de conexão ou bot parado numa tela: fecha o jogo e abre de novo na mesma conta, até 2 vezes.
    for(int tries=0;;tries++){
     bool lost=false;string why="";
     try{ok=await LoginBonus(p,token);}
     catch(ConnectionLostException ex){lost=true;why=ex.Message;}   // await não é permitido dentro do catch neste compilador
     finally{if(!running)LeavePad();}   // solta o controle virtual ligado na abertura
     if(!lost)break;
     {
      if(running)Stop("Parado",why+": reiniciando o jogo.");
      if(tries>=2)throw new InvalidOperationException(why+" (3 tentativas).");
      Log("BONUS ⟳ "+p.Name+": "+why+", reiniciando o jogo ("+(tries+1)+"/2)");
      Notify(Who()+"⚠️ "+why+": reiniciando o jogo ("+(tries+1)+"/2)");
      ShowBonusResult(p,"Reiniciando o jogo");
      await CloseGameAfterError(token);
      bonusInfo.Text=prefix+" • "+why+". Reabrindo eFootball…";
      await Task.Delay(5000,token);
      diaryFailed=false;
     }
    }
    if(ok)confirmed++;
    if(!dailyBox.Checked)ShowBonusResult(p,TaskResult(p.Key));
    else if(!diaryFailed)ShowBonusResult(p,DoneSummary(p.Key)??"Login feito");   // null: o dia virou durante os eventos
    else ShowBonusResult(p,ok?"Bônus confirmado":"Login sem confirmação");
    current=null;report.Done=true;
    finished++;
    if(!dailyBox.Checked)Log("BONUS ✓ "+p.Name+": "+TasksText()+" encerrado");   // eventos e habilidades já avisam sozinhos
    else{
    Log("BONUS ✓ "+p.Name+": "+(ok?"bônus confirmado":"login feito, bônus sem confirmação"));
    Notify("["+p.Name+"] "+(ok?"🎁 Bônus de login coletado":"🎁 Login do dia feito (bônus sem confirmação na tela)"));
    }
    }catch(OperationCanceledException){throw;}
    catch(Exception ex){
     // Erro nesta conta não para a fila: fecha o jogo que ficou aberto e segue para a próxima.
     failed++;current=null;report.Error=ex.Message;
     ShowBonusResult(p,"Erro: "+ex.Message);
     Log("BONUS ✗ "+p.Name+": "+ex.Message);
     Notify("["+p.Name+"] ❌ Erro: "+ex.Message);
     if(running)Stop("Parado","Erro na conta "+p.Name);
     errorPending=true;
    }
    if(errorPending){errorPending=false;await CloseGameAfterError(token);}
   }
   if(!dailyBox.Checked)bonusInfo.Text=TasksText()+"\nContas concluídas: "+finished+(failed>0?"   •   Com erro: "+failed:"")+(skipped>0?"   •   Já em dia: "+skipped:"");
   else bonusInfo.Text="Logins concluídos: "+finished+"   •   Bônus confirmados: "+confirmed+(failed>0?"   •   Com erro: "+failed:"")+(skipped>0?"   •   Já coletadas hoje: "+skipped:"")+"\nSem confirmação visual: "+(finished-confirmed)+".";
   queueDone=true;
   if(!dailyBox.Checked)SendSummary("🏁 Fila encerrada • "+TasksText()+" • Contas concluídas: "+finished+(failed>0?" • Com erro: "+failed:"")+(skipped>0?" • Já em dia: "+skipped:""));
   else SendSummary("🏁 Fila encerrada • Logins: "+finished+" • Bônus confirmados: "+confirmed+(failed>0?" • Com erro: "+failed:"")+(skipped>0?" • Já feitas hoje: "+skipped:""));
  }catch(OperationCanceledException){bonusInfo.Text="Fila cancelada. Contas concluídas: "+finished+". O jogo aberto fica sob seu controle.";}
   catch(Exception ex){bonusInfo.Text=name+" • "+ex.Message;}
  finally{
   if(current!=null)ShowBonusResult(current,token.IsCancellationRequested?"Cancelada":"Interrompida");
   foreach(var p in queue)if(bonusResults[p.Key]=="Na fila")ShowBonusResult(p,"Não iniciada");
   bonusBusy=false;bonusCancel.Dispose();bonusCancel=null;notifyAccount="";playingKey=null;
   accountRows.Enabled=refreshAccounts.Enabled=true;
   status.Text="●  Parado";status.ForeColor=dim;stage.Text="Fila encerrada";info.Text=bonusInfo.Text;
   UpdateRunButton();
   UpdateBonusLabel();RefreshAccounts();
   if(queueDone)ShutdownIfAsked(TasksText());
  }
 }
 // "eFootball Bot.exe login": espera as contas carregarem e inicia o login diário das contas marcadas.
 // "login eventos" também joga os eventos semanais em cada conta.
 async void AutoLogin(bool events){
  for(int i=0;i<40&&currentProfiles.Count==0;i++)await Task.Delay(500);
  autoConfirm=true;
  weeklyBox.Checked=events;dailyBox.Checked=true;
  Log("BONUS modo automático: "+SelectedBonus().Count+" conta(s) marcada(s)");
  ToggleTasks();autoConfirm=false;
 }
 // Depois de um erro: fecha o eFootball (Steam ou Xbox) para a próxima conta conseguir abrir.
 async Task CloseGameAfterError(CancellationToken token){
  foreach(var n in new[]{"eFootball","PesConsole-Shipping_console_wgd_Master"})
   foreach(var proc in Process.GetProcessesByName(n))using(proc){
    try{
     bonusInfo.Text="Fechando o jogo para seguir com a próxima conta…";
     proc.CloseMainWindow();
     for(int i=0;i<45&&!proc.HasExited;i++)await Task.Delay(1000,token);
     if(!proc.HasExited){proc.Kill();proc.WaitForExit(10000);}
    }catch(InvalidOperationException){}
   }
  for(int n=0;n<25&&Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0))==1665460;n++)
   await Task.Delay(1000,token);
 }
 static async Task VerifyXbox(Profile p,CancellationToken token){
  var actual=await Task.Run(()=>ReadXboxProfile(),token);
  if(!actual.Active||!string.Equals(actual.Key,p.Key,StringComparison.OrdinalIgnoreCase))
   throw new InvalidOperationException("Abra o aplicativo Xbox e confira a conta conectada.");
 }
 static bool SteamConnected(Profile p){
  try{return ReadSteamProfiles().Any(x=>x.Active&&x.Key==p.Key);}catch(IOException){return false;}
 }
 async Task ActivateSteam(Profile p,CancellationToken token){
  if(SteamConnected(p)){
   await Task.Delay(700,token);
   if(SteamConnected(p))return;
  }
  const string key=@"HKEY_CURRENT_USER\Software\Valve\Steam";
  var path=SteamDir();
  var targetProfile=ReadSteamProfiles().Find(x=>x.Key==p.Key);
  if(string.IsNullOrEmpty(path)||targetProfile==null||string.IsNullOrEmpty(targetProfile.Login))
   throw new InvalidOperationException("Perfil Steam não encontrado.");
  var exe=Path.Combine(path,"steam.exe");
  if(!File.Exists(exe))throw new InvalidOperationException("Steam não encontrada.");
  for(int i=0;i<30&&Convert.ToInt32(Registry.GetValue(key,"RunningAppID",0))==1665460&&!GameAlreadyOpen();i++){
   bonusInfo.Text="Aguardando a Steam concluir o encerramento do eFootball…";
   await Task.Delay(1000,token);
  }
  if(Convert.ToInt32(Registry.GetValue(key,"RunningAppID",0))!=0||GameAlreadyOpen())
   throw new InvalidOperationException("Há um jogo em execução. A Steam foi mantida aberta.");
  if(AnyProcess("steam")){
   token.ThrowIfCancellationRequested();
   bonusInfo.Text="Fechando a Steam para entrar em "+p.Name+"…";
   using(var shutdown=Process.Start(new ProcessStartInfo(exe,"-shutdown"){WorkingDirectory=path,UseShellExecute=false})){}
   int quiet=0;
   for(int n=0;n<120&&quiet<4;n++){
    await Task.Delay(500,token);
    quiet=AnyProcess("steam")?0:quiet+1;
   }
   if(quiet<4)throw new InvalidOperationException("A Steam ainda está aberta. Confira avisos ou sincronização pendente.");
  }
  token.ThrowIfCancellationRequested();
  if(AnyProcess("steam")||GameAlreadyOpen())throw new InvalidOperationException("A Steam reiniciou durante a troca. Tente novamente.");
  bonusInfo.Text="Abrindo a Steam na conta "+p.Name+"…";
  var previous=Registry.GetValue(key,"AutoLoginUser",null) as string;
  bool connected=false;
  try{
   Registry.SetValue(key,"AutoLoginUser",targetProfile.Login,RegistryValueKind.String);
   using(var start=Process.Start(new ProcessStartInfo(exe,"-silent"){WorkingDirectory=path,UseShellExecute=false})){}
   int stable=0;
   for(int n=0;n<90;n++){
    await Task.Delay(1000,token);
    stable=SteamConnected(p)?stable+1:0;
    if(n==8)bonusInfo.Text="Aguardando a conta "+p.Name+". Confira se a Steam solicitou autenticação.";
    if(stable>=3){connected=true;return;}
   }
   throw new InvalidOperationException("Sessão não confirmada. Verifique o seletor da Steam ou o Steam Guard.");
  }finally{
   if(!connected&&object.Equals(Registry.GetValue(key,"AutoLoginUser",null),targetProfile.Login)){
    if(previous!=null)Registry.SetValue(key,"AutoLoginUser",previous,RegistryValueKind.String);
    else using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam",true))if(k!=null)k.DeleteValue("AutoLoginUser",false);
   }
  }
 }
}
