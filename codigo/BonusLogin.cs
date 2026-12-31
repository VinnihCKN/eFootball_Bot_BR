using System;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

partial class Hud {
 static string BonusPrompt(string raw){
  var text=Regex.Replace(raw.Normalize(NormalizationForm.FormD),@"\p{Mn}","").ToLowerInvariant();
  text=Regex.Replace(text,@"\s+"," ");
  // Nunca confirma: compras, exclusões, termos de uso, privacidade e erros.
  if(Regex.IsMatch(text,@"\b(comprar|compra|sortear|contratar|pagar|preco|gastar|excluir|abandonar|aceitar|aceito|termos|privacidade|confirmei|concordo|erro)\b"))return "";
  // O OCR pode perder o botão OK sobre o fundo azul. Exigir título e mensagem da derrota.
  if(Regex.IsMatch(text,@"\bpartida anterior abandonada\s+impossivel voltar a partida[.\s]+voce sofreu uma derrota\b"))return "abandoned";
  if(Regex.IsMatch(text,@"\b(bonus (de |do )?(login|acesso|entrada|conexao|diario)|login bonus|premio de login)\b")){
   if(Regex.IsMatch(text,@"\b(recebeu|recebido|coletado|resgatado|adicionado[s]? a caixa de entrada|enviado[s]? (a|para a) caixa de entrada)\b"))return "received";
   return Regex.IsMatch(text,@"\b(ok|receber|resgatar|coletar|proximo|continuar|confirmar)\b")?"reward":"";
  }
  // Outros avisos da abertura: campanhas com prêmio (Continuar / OK) e notícias (Fechar).
  if(Regex.IsMatch(text,@"\b(continuar|ok)\b"))return "popup";
  if(Regex.IsMatch(text,@"\bfechar\b"))return "close";
  return "";
 }
 // Classifica uma tela da abertura/login: imagens conhecidas, depois o texto (OCR).
 static async Task<string[]> ClassifyBonus(Bitmap frame){
  if(LostConnection(frame))return new[]{"lost",""};
  if(DailyWelcome(frame)||DailyLap(frame))return new[]{"popup",""};   // "Bem-vindo ao Jogo diário": Continuar
  string state=BonusScreen(frame),text="";
  if(state==""){
   text=await ReadBonusText(frame);
   state=BonusPrompt(text);
   // "Idioma do texto": confirma Português do Brasil (última linha); se o foco estiver em outra, desce.
   if(state==""&&Regex.IsMatch(text,@"Idioma\s+do\s+texto",RegexOptions.IgnoreCase))
    state=White(frame,100,236)&&Regex.IsMatch(text,@"Portugu",RegexOptions.IgnoreCase)?"language":"languageDown";
  }
  return new[]{state,text};
 }
 static Bitmap bonusOK=Ref("bonusOK"),newsClose=Ref("noticiaFechar");
 static string BonusScreen(Bitmap b){
  if(b.Size!=new Size(1280,720))return "";
  if(Match(b,close,1088,32)>.93&&Match(b,product,662,651)>.82)return "offer";
  // Tela de título: o logo basta (o "Pressione" pisca). O botão confirmar entra no jogo;
  // o X do controle ("Excluir atual. ao vivo") nunca é usado aqui.
  if(Match(b,title,480,385)>.84)return "start";   // .84: o título volta escurecido depois dos termos
  if(Match(b,bonusOK,470,646)>.93)return "popup";        // prêmio de campanha com botão OK
  if(Match(b,newsClose,1092,36)>.93)return "close";      // notícia com "Ⓑ Fechar"
  var menu=ReadMenu(b);
  return menu=="tab0"||menu=="banner"||menu=="goal"||menu.StartsWith("tile")?"home":"";
 }
 static void OpenXboxGame(){
  using(Process.Start("explorer.exe",@"shell:AppsFolder\KonamiDigitalEntertainmen.PES2022_168atcksx2mfc!Game")){}
 }
 static async Task<Process> LaunchBonusGame(bool xbox,CancellationToken token){
  string name=xbox?"PesConsole-Shipping_console_wgd_Master":"eFootball";
  if(xbox){
   OpenXboxGame();
  }else using(var launcher=Process.Start(new ProcessStartInfo("steam://rungameid/1665460"){UseShellExecute=true})){}
  IntPtr candidate=IntPtr.Zero;int matches=0,refused=0;
  for(int n=0;n<150;n++){
   await Task.Delay(1000,token);
   if(xbox&&await Task.Run(()=>XboxRefused())&&refused++<4){
    Log("BONUS Xbox: o jogo ainda consta como aberto, tentando abrir de novo ("+refused+"/4)");
    await Task.Delay(8000,token);
    OpenXboxGame();
   }
   foreach(var proc in Process.GetProcessesByName(name)){
    try{
     IntPtr current=proc.MainWindowHandle;
     if(current!=IntPtr.Zero&&Game(current)==(xbox?"Xbox":"Steam")){
      matches=current==candidate?matches+1:1;candidate=current;
      if(matches>=3)return proc;
     }else matches=0;
    }catch(InvalidOperationException){matches=0;}
    proc.Dispose();
   }
  }
  throw new InvalidOperationException("O jogo não abriu. Confira o inicializador e a sessão.");
 }
 static bool SameBonusWindow(IntPtr h,Rectangle r){
  return GetForegroundWindow()==h&&Area(h)==r&&WindowFromPoint(new Point(r.Left+640,r.Top+360))==h;
 }
 internal bool attachOpen;   // "login continuar": usa o jogo já aberto, sem mexer no configurador
 Profile adopted;            // conta do jogo que já estava aberto ao ativar a fila: assume esse jogo
 // Jogo aberto antes da fila: descobre de qual conta marcada ele é (Steam conectada ou perfil Xbox ativo).
 static async Task<Profile> OpenGameOwner(System.Collections.Generic.List<Profile> queue){
  if(AnyProcess("PesConsole-Shipping_console_wgd_Master")){
   var x=await Task.Run(()=>ReadXboxProfile());
   if(!x.Active)return null;
   foreach(var p in queue)if(p.Platform=="XBOX"&&string.Equals(p.Key,x.Key,StringComparison.OrdinalIgnoreCase))return p;
   return null;
  }
  foreach(var p in queue)if(p.Platform!="XBOX"&&SteamConnected(p))return p;
  return null;
 }
 async Task<bool> LoginBonus(Profile profile,CancellationToken token){
  bool xbox=profile.Platform=="XBOX";
  if((attachOpen||adopted==profile)&&GameAlreadyOpen()){
   adopted=null;
   bonusInfo.Text=profile.Name+" • Continuando no jogo já aberto…";
   return await RunConfiguredBonus(profile,token,false,true);
  }
  adopted=null;
  // Abre o jogo direto. O configurador só é aberto se o jogo vier em tela cheia ou fora de 1280 × 720;
  // aí o Modo janela fica salvo de vez, e nas próximas vezes o jogo já abre certo.
  if(GameAlreadyOpen())throw new InvalidOperationException("O jogo já está aberto.");
  if(!xbox&&!SteamConnected(profile))throw new InvalidOperationException("A Steam não confirmou a conta selecionada.");
  bonusInfo.Text=profile.Name+" • Sessão confirmada. Abrindo eFootball…";
  return await RunConfiguredBonus(profile,token,true);
 }
 // Espera a janela do jogo assentar: true se ficou em 1280 × 720 (Modo janela), false se em outro tamanho.
 static async Task<bool> OpenedWindowed(Process game,bool xbox,CancellationToken token){
  int ok=0,wrong=0;
  for(int i=0;i<40;i++){
   await Task.Delay(500,token);
   if(game.HasExited)return true;   // o laço principal trata o jogo fechado
   game.Refresh();
   var h=game.MainWindowHandle;
   if(h==IntPtr.Zero||Game(h)!=(xbox?"Xbox":"Steam"))continue;
   Size s;
   try{s=Area(h).Size;}catch{continue;}
   if(s==new Size(1280,720)){wrong=0;if(++ok>=2)return true;}
   else{ok=0;if(++wrong>=10)return false;}   // ~5 s seguidos fora de 1280 × 720
  }
  return wrong==0;
 }
 async Task<bool> RunConfiguredBonus(Profile profile,CancellationToken token,bool fixWindow=false,bool attached=false){
  bool xbox=profile.Platform=="XBOX";
  var openedAt=DateTime.Now;   // o login vale para o dia em que o jogo foi aberto, mesmo que termine depois das 23h
  using(var game=await LaunchBonusGame(xbox,token)){
   if(fixWindow&&!await OpenedWindowed(game,xbox,token)){
    Log("BONUS "+profile.Name+": jogo abriu fora do Modo janela 1280 × 720, ajustando no configurador");
    bonusInfo.Text=profile.Name+" • Tela cheia: fechando o jogo para ativar o Modo janela…";
    try{if(!game.HasExited){game.CloseMainWindow();if(!game.WaitForExit(15000))game.Kill();game.WaitForExit(10000);}}catch{}
    for(int i=0;i<40&&GameAlreadyOpen();i++)await Task.Delay(500,token);
    if(GameAlreadyOpen())throw new InvalidOperationException("Não consegui fechar o jogo para ajustar o Modo janela.");
    bonusInfo.Text=profile.Name+" • Ativando Modo janela no configurador…";
    using(var config=new BonusWindow(xbox,true))await Task.Run(()=>config.Prepare(token),token);
    token.ThrowIfCancellationRequested();
    bonusInfo.Text=profile.Name+" • Abrindo eFootball em janela…";
    return await RunConfiguredBonus(profile,token);
   }
   game.Refresh();
   var h=game.MainWindowHandle;
   if(xbox)await VerifyXbox(profile,token);
   token.ThrowIfCancellationRequested();
   ForceForeground(h);
   bool login=dailyBox.Checked;
   if(attached&&!login&&!weeklyBox.Checked){   // só habilidades, jogo já aberto: começa de qualquer menu
    await SkillsSafely(game,profile,token);
    token.ThrowIfCancellationRequested();
    await CloseBonusGame(profile,game,xbox,token);
    return false;
   }
   string last="",sentScreen="";int stable=0,commands=0;
   var lastPress=DateTime.MinValue;   // avisos seguidos do mesmo tipo: repete o toque após 1,5 s
   DateTime unknownSince=DateTime.Now;bool pastIntro=attached;int skips=0;  // abertura: pula até chegar numa tela conhecida (jogo já aberto não tem abertura)
   bool confirmed=false;int inEvent=0;bool dailyEarly=false;

   var watch=Stopwatch.StartNew();int missingWindow=0,notFront=0;
   while(watch.Elapsed.TotalMinutes<4){
    await Task.Delay(750,token);
    if(game.HasExited)throw new InvalidOperationException("O eFootball foi encerrado antes da confirmação do bônus.");
    game.Refresh();
    IntPtr current=game.MainWindowHandle;
    if(current==IntPtr.Zero||Game(current)!=(xbox?"Xbox":"Steam")){
     if(++missingWindow>40)throw new InvalidOperationException("O jogo está aberto, mas sua janela não reapareceu.");
     bonusInfo.Text=profile.Name+" • Aguardando a janela do jogo…";stable=0;continue;
    }
    missingWindow=0;
    if(current!=h){h=current;stable=0;last="";ForceForeground(h);continue;}
    if(!xbox&&!SteamConnected(profile))throw new InvalidOperationException("A sessão Steam mudou. Coleta interrompida.");
    if(IsIconic(h)||GetForegroundWindow()!=h){
     // O Windows pode recusar o primeiro pedido de foco: insiste a cada ~3 s em vez de só esperar.
     if(++notFront%4==1){
      if(notFront==1)Log("BONUS janela do jogo atrás de outra janela: trazendo para a frente");
      ForceForeground(h);
     }
     if(notFront==40){string who=FrontName();Log("BONUS outra janela está prendendo a tela: "+who);Notify(Who()+"⚠️ O bot está parado: a janela \""+who+"\" está na frente do jogo. Responda ou feche essa janela no PC.");}
     bonusInfo.Text="Aguardando a janela do eFootball em primeiro plano.";stable=0;continue;
    }
    notFront=0;
    PanelBehind(h);
    var r=Area(h);
    var desk=System.Windows.Forms.SystemInformation.VirtualScreen;
    if(!desk.IntersectsWith(r)){   // ficou escondido fora da tela (mini tela interrompida): traz de volta
     Log("BONUS janela do jogo estava fora da tela: trazendo de volta");
     SetWindowPos(h,IntPtr.Zero,Math.Max(desk.Left,desk.Right-1320),desk.Top+60,0,0,0x0001|0x0004|0x0010);stable=0;continue;
    }
    if(r.Size!=new Size(1280,720)){if(watch.Elapsed.TotalSeconds>30)throw new InvalidOperationException("O jogo não abriu em 1280 × 720. Confira a aba Exibir.");stable=0;continue;}
    string state,text,flow="",daily="";
    using(var frame=Grab(r)){
     var c=await Task.Run(()=>ClassifyBonus(frame),token);
     state=c[0];text=c[1];
     if(attached&&state!="home"&&state!="lost")flow=Read(frame);
     if(state!="home"&&state!="lost")daily=DailyState(frame);
     // Menu com o ícone do Jogo diário selecionado (ex.: logo depois do pênalti): também é o menu inicial.
     if(state==""&&(daily=="diary"||daily=="diary!"))state="home";
    }
    token.ThrowIfCancellationRequested();
    if(!SameBonusWindow(h,r)){stable=0;continue;}
    // Jogo já aberto no meio do evento (partida, resultado, lista…): continua dali.
    if(attached&&EventScreen(flow)){
     if(++inEvent<2)continue;
     if(weeklyBox.Checked&&EventsDone(profile.Key)==null&&!gaveUpKeys.Contains(profile.Key)){
      Log("BONUS "+profile.Name+": jogo já estava no evento ("+flow+"), continuando de onde parou");
      await PlayWeekly(profile,game,h,xbox,token);
     }else Log("BONUS "+profile.Name+": jogo aberto no evento ("+flow+") sem eventos pendentes, reabrindo");
     token.ThrowIfCancellationRequested();
     // Depois do evento: reabre o jogo para as outras tarefas marcadas (eventos já marcados como feitos).
     await CloseBonusGame(profile,game,xbox,token);
     if(!login&&!skillBox.Checked)return confirmed;
     bonusInfo.Text=profile.Name+" • Reabrindo eFootball para "+(login?"o login e o Jogo diário…":"pegar habilidades…");
     return await RunConfiguredBonus(profile,token);
    }
    inEvent=0;
    // Jogo já no meio do Jogo diário (pênalti ou tabuleiro "Próximo"): termina por ele e volta ao menu.
    if(!dailyEarly&&(daily=="penalty"||daily=="next")){
     dailyEarly=true;
     Log("BONUS "+profile.Name+": jogo já estava no Jogo diário ("+daily+"), terminando de lá");
     try{
      bonusInfo.Text=profile.Name+" • Terminando o Jogo diário";
      if(await DailyGame(game,profile,token)){ShowBonusResult(profile,"Jogo diário feito");Notify(Who()+"🎯 Jogo diário feito");}
     }catch(OperationCanceledException){throw;}
     catch(ConnectionLostException){throw;}
     catch(Exception ex){diaryFailed=true;Log("DIARIO ✗ "+profile.Name+": "+ex.Message);}
     stable=0;last="";continue;
    }
    if(state!=""&&!state.StartsWith("language"))pastIntro=true;   // depois do idioma ainda vêm vinhetas
    stable=state==last?stable+1:1;last=state;
    // Abertura (logo da Konami, vídeos, carregamento): tela com pouco ou nenhum texto antes da
    // tela inicial → aperta para pular. Tela com texto de verdade (termos, avisos) nunca é confirmada.
    if(state==""&&!pastIntro&&Regex.Matches(text,@"\p{L}{3,}").Count<=3&&skips<60&&(DateTime.Now-lastPress).TotalSeconds>=1.5){
     Key(88,45,false);
     skips++;lastPress=DateTime.Now;
     bonusInfo.Text=profile.Name+" • Pulando a abertura do jogo";
     continue;
    }
    // Aviso desconhecido só com OK, que não fala em gastar nem em termos: confirma depois de 20 s parado nele.
    if(state!="")unknownSince=DateTime.Now;
    else if(pastIntro&&(DateTime.Now-unknownSince).TotalSeconds>=20){
     unknownSince=DateTime.Now;bool ok;
     using(var f=Grab(r)){ok=EscapeKey(f,text)=="X";Snap(f,"login-desconhecido");}
     if(ok){Log("DESCONHECIDA no login: OK");Key(88,45,false);continue;}
    }
    if(state==""){bonusInfo.Text=profile.Name+" • Aguardando login ou bônus. Avance manualmente em avisos desconhecidos.";continue;}
    if(stable<2)continue;
    if(state=="lost"){
     using(var lostFrame=Grab(r))Snap(lostFrame,"conexao");
     throw new ConnectionLostException();
    }
    if(state=="home"){
     if(stable<10)continue;   // o menu aparece ~2 s antes dos avisos de bônus: espera ~8 s parado no menu
     if(xbox)await VerifyXbox(profile,token);
     token.ThrowIfCancellationRequested();
     if(!SameBonusWindow(h,r))continue;
     using(var checkFrame=Grab(r)){var ds=DailyState(checkFrame);if(BonusScreen(checkFrame)!="home"&&ds!="diary"&&ds!="diary!"){stable=0;continue;}}
     // Jogo diário com notificação: entra, bate o pênalti e volta ao menu. Erro aqui não perde o login.
     if(login&&!dailyEarly)try{
      bonusInfo.Text=profile.Name+" • Conferindo o Jogo diário";
      if(await DailyGame(game,profile,token)){ShowBonusResult(profile,"Jogo diário feito");Notify(Who()+"🎯 Jogo diário feito");}
     }catch(OperationCanceledException){throw;}
     catch(ConnectionLostException){throw;}
     catch(Exception ex){diaryFailed=true;Log("DIARIO ✗ "+profile.Name+": "+ex.Message);}
     // Marca antes dos eventos: eles podem passar das 23h, e a marca cairia no dia seguinte.
     if(login&&!diaryFailed)MarkDone(profile.Key,openedAt);
     string eventsAt=weeklyBox.Checked?EventsDone(profile.Key)??(gaveUpKeys.Contains(profile.Key)?"desafio temático pendente":null):null;
     campaignOpen=0;
     if(login)await CollectSafely(game,profile,token,eventsAt!=null);   // prêmios, campanha, Primeiro Campo e boxes: só com o login diário
     SetForegroundWindow(h);
     if(eventsAt!=null)Log("EVENTOS ⏭ "+profile.Name+": eventos desta semana já feitos ("+eventsAt+"), novos "+NextEventsText());
     if(weeklyBox.Checked&&eventsAt==null){
      await PlayWeekly(profile,game,h,xbox,token);
      await BackToMenu(game,token);
      if(login)await CollectSafely(game,profile,token,true);   // prêmios ganhos nas partidas
     }
     if(login&&weeklyBox.Checked&&campaignOpen>0){
      await PlayExtras(profile,game,h,xbox,token);
      await BackToMenu(game,token);
      await CollectSafely(game,profile,token,false);
     }
     token.ThrowIfCancellationRequested();
     if(login&&weeklyBox.Checked)await CampoSafely(game,profile,token);   // Primeiro Campo: adversários liberados hoje
     if(login)await BoxesSafely(game,profile,token);   // Contratos: gira as boxes aleatórias grátis
     token.ThrowIfCancellationRequested();
     if(skillBox.Checked)await SkillsSafely(game,profile,token);   // por último: gasta as fichas de habilidade aleatória
     token.ThrowIfCancellationRequested();
     await CloseBonusGame(profile,game,xbox,token);
     return confirmed;
    }
    if(state=="received"||state=="reward")confirmed=true;   // o aviso "Bônus de login" já é o prêmio entregue
    // Mesmo tipo de tela de novo (outro aviso de bônus ou toque ignorado na animação): repete após 1,5 s.
    if(commands>=25){bonusInfo.Text=profile.Name+" • Muitos avisos seguidos. Avance manualmente.";continue;}
    if(sentScreen==state&&(DateTime.Now-lastPress).TotalSeconds<1.5)continue;
    if(!SameBonusWindow(h,r))continue;
    // offer → voltar (D); languageDown → seta para baixo; o resto → confirmar (X do teclado = A do controle)
    bool back=state=="offer"||state=="close";
    byte vk=(byte)(back?68:state=="languageDown"?40:88),scan=(byte)(back?32:state=="languageDown"?80:45);
    Key(vk,scan,state=="languageDown");
    commands++;sentScreen=state;stable=0;lastPress=DateTime.Now;
    bonusInfo.Text=profile.Name+" • "+(state=="offer"?"Fechando oferta":state=="start"?"Entrando no jogo":state.StartsWith("language")?"Idioma: Português do Brasil":state=="abandoned"?"Fechando aviso de partida anterior abandonada":state=="popup"?"Confirmando aviso de campanha":state=="close"?"Fechando notícia":"Conferindo bônus de login");
    await Task.Delay(1000,token);
   }
  }
  throw new InvalidOperationException("Tempo esgotado. Confira o jogo antes de continuar.");
 }
 // Joga a lista de eventos semanais da conta (de onde o jogo estiver: menu, lista ou partida em andamento).
 async Task PlayWeekly(Profile profile,Process game,IntPtr h,bool xbox,CancellationToken token){
  if(!xbox&&!SteamConnected(profile))throw new InvalidOperationException("Sessão alterada antes do evento.");
  bonusInfo.Text=profile.Name+" • Evento semanal em andamento";
  ShowBonusResult(profile,"Evento semanal");
  var startedAt=DateTime.Now;   // se os eventos virarem no meio, a lista feita é a da semana em que começou
  themeGaveUp=false;
  await RunEvents(profile,game,h,xbox,token);
  if(themeGaveUp){   // sem a marca de "feitos": a conta volta a tentar na próxima vez que a fila for ativada
   gaveUpKeys.Add(profile.Key);
   report.Events="desafio temático pendente, "+ThemeTries+" partidas sem vitória ("+matches+" partida(s) no total)";
   Log("EVENTOS "+profile.Name+": lista verificada, desafio temático pendente");
   QueueStatus();stage.Text="Desafio temático pendente";return;
  }
  report.Events="concluídos ("+matches+(matches==1?" partida)":" partidas)");
  MarkEventsDone(profile.Key,startedAt);   // lista inteira verificada: check até a próxima virada
  Log("EVENTOS ✓ "+profile.Name+": todos os eventos da semana feitos, novos "+NextEventsText());
  Notify(Who()+"✅ Todos os eventos da semana concluídos ("+matches+" partida(s)). Próximos "+NextEventsText());
  QueueStatus();stage.Text="Evento concluído";
 }
 // Liga o bot nos eventos e espera a lista terminar.
 async Task RunEvents(Profile profile,Process game,IntPtr h,bool xbox,CancellationToken token){
  doneCards.Clear();markFocused=false;tour=false;cardThumb=null;
  connectionLost=stuck=false;
  SetForegroundWindow(h);
  StartRun();
  try{
   if(target!=h)throw new InvalidOperationException("A janela do jogo mudou.");
   while(running){
    await Task.Delay(350,token);
    if(game.HasExited||(!xbox&&!SteamConnected(profile)))throw new InvalidOperationException("Sessão interrompida no evento.");
   }
   token.ThrowIfCancellationRequested();
   if(connectionLost)throw new ConnectionLostException();
   if(stuck)throw new ConnectionLostException("O bot ficou parado numa tela");
   if(!weeklyComplete)throw new InvalidOperationException("Evento interrompido. "+info.Text);
  }finally{
   if(running)Stop("Parado","Fila interrompida.");
   doneCards.Clear();markFocused=false;tour=false;cardThumb=null;
  }
 }
 async Task CloseBonusGame(Profile profile,Process game,bool xbox,CancellationToken token){
  bonusInfo.Text=profile.Name+" • Fechando o jogo…";
  if(!game.CloseMainWindow())throw new InvalidOperationException("Feche a janela do jogo para continuar.");
  for(int n=0;n<45&&!game.HasExited;n++)await Task.Delay(1000,token);
  if(!game.HasExited)throw new InvalidOperationException("O jogo não fechou. Confira a janela.");
  if(!xbox)for(int n=0;n<25&&Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0))==1665460;n++)await Task.Delay(1000,token);
 }
 // Telas do evento semanal (partida, intervalo, resultado, prêmios, lista e configuração do evento).
 // Com o jogo já aberto numa delas, o bot continua o evento dali em vez de esperar o menu inicial.
 static bool EventScreen(string k){
  if(k=="")return false;
  foreach(var p in new[]{"field","map","pause","interval","post","reward","campaign","tourPlan","tourEarned","tourHub","tcfg","tlist",
   "auto","flex","ready","setup","level","professional","allDone","nextChallenge","challenge","cover","events","tournament","beginner","centralInfo","organize","foot","ai","team","theme","pick","mlist"})
   if(k.StartsWith(p))return true;
  return false;
 }
}
// Tela "Conexão com eFootball™ perdida" ou bot parado numa tela: a fila fecha o jogo e tenta a mesma conta de novo.
class ConnectionLostException:InvalidOperationException{
 public ConnectionLostException(string why="Conexão com o eFootball perdida"):base(why){}
}
