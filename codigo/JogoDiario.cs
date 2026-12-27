using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

// Jogo diário: depois do login, se o ícone "Jogo diário" do menu tiver a bolinha vermelha,
// entra, bate o pênalti (RB mostra a mira, analógico esquerdo para um canto aleatório, X chuta),
// confirma os avisos e volta ao menu.
partial class Hud {
 static Bitmap diaryFocus=Ref("diarioFoco"),penaltyRef=Ref("penalti"),diaryNext=Ref("diarioProximo");
 static readonly Random rnd=new Random();

 // Posição x do ícone "Jogo diário" em foco no menu (-1 se não estiver em foco).
 static int FindDiary(Bitmap b){
  double best=0;int bx=-1;
  for(int x=40;x<=1140;x+=2){
   double s=Match(b,diaryFocus,x,462);
   if(s>best){best=s;bx=x;}
  }
  return best>.90?bx:-1;
 }
 // Bolinha vermelha de notificação no canto do ícone em foco.
 static bool DiaryBadge(Bitmap b,int x){
  int red=0;
  for(int dy=-5;dy<=5;dy++)for(int dx=-5;dx<=5;dx++){
   int px=x+160+dx,py=438+dy;
   if(px<0||px>=b.Width)continue;
   var c=b.GetPixel(px,py);
   if(c.R>200&&c.G<110&&c.B<110)red++;
  }
  return red>=20;
 }
 static bool DailyLap(Bitmap b){return b.Width==1280&&b.Height==720&&Near(b,"diarioVolta",470,336,.88,8);}
 static bool DailyWelcome(Bitmap b){return b.Width==1280&&b.Height==720&&Near(b,"diarioBemVindo",372,56,.88,6);}
 // Busca do ícone no menu, pelo lugar da seleção: fora da fileira de ícones desce (para os lados, no banner,
 // só rolaria os anúncios); na fileira vai até o primeiro ícone e anda para a direita.
 sealed class DiarySearch {
  int moves,downs,lefts;
  public string Next(string state){
   if(++moves>24)return "stop";
   if(state=="first")lefts=7;                          // já está no primeiro ícone
   if(state=="top"||state=="banner"||(state=="home"&&downs<2)){downs++;return "down";}
   downs=0;
   if(lefts<7){lefts++;return "left";}
   return "right";
  }
 }
 // top = aba de cima; banner = anúncios; first = primeiro ícone (Partida); row = outro ícone; home = menu, lugar desconhecido.
 static bool MenuState(string s){return s=="top"||s=="banner"||s=="first"||s=="row"||s=="home";}
 // penalty = tela do pênalti; next = botão "Próximo"; diary/diary! = ícone em foco sem/com notificação.
 static string DailyState(Bitmap b){
  if(b.Width!=1280||b.Height!=720)return "";
  if(Match(b,penaltyRef,806,72)>.93)return "penalty";
  // Aviso "Bem-vindo ao Jogo diário" (Continuar): o OCR lê "contratar" no texto e por segurança não confirmaria.
  if(DailyWelcome(b))return "welcome";
  // "Espaço do gol alcançado" (Prêmio da volta, OK branco sobre azul): o OCR não pega o OK.
  if(DailyLap(b))return "lap";
  if(Match(b,diaryNext,1100,654)>.93)return "next";   // tabuleiro: "Próximo Ⓐ"
  // Ícone em foco + barra de abas lá em cima (cinza ou branca) = menu, mesmo que o menu
  // não seja reconhecido com o Jogo diário selecionado.
  var bar=b.GetPixel(330,56);
  bool tabs=Math.Abs(bar.R-bar.B)<14&&(bar.R>235||(bar.R>55&&bar.R<90));
  if(tabs){
   int x=FindDiary(b);
   if(x>=0)return DiaryBadge(b,x)?"diary!":"diary";
  }
  if(BonusScreen(b)=="home"){
   // seleção na aba "Início" lá em cima (pílula branca): seta para o lado iria para a Loja
   var c=b.GetPixel(330,56);
   if(c.R>235&&c.G>235&&c.B>235)return "top";
   var menu=ReadMenu(b);
   return menu=="banner"?"banner":menu=="goal"?"first":menu.StartsWith("tile")?"row":"home";
  }
  // Menu com a seleção num lugar que o ReadMenu não conhece (ex.: banner cortado na esquerda):
  // a barra de abas e o topo do menu bastam para seguir a busca com as setas.
  if(tabs&&Match(b,top,40,32)>.85)return "home";
  return "";
 }

 void PadHold(Xbox360Button button,int ms){
  pad.SetButtonState(button,true);
  try{Thread.Sleep(ms);}finally{pad.SetButtonState(button,false);}
 }
 async Task Kick(CancellationToken token){
  PadHold(Xbox360Button.RightShoulder,100);          // RB/R1: mostra a mira
  await Task.Delay(700,token);
  int side=rnd.Next(3)-1;                              // -1 canto esquerdo, 0 meio, 1 canto direito
  short x=(short)(side*rnd.Next(18000,23000));         // ~55–70% do analógico: com 73–98% a bola às vezes ia para fora
  short y=(short)rnd.Next(-6000,24000);
  pad.SetAxisValue(Xbox360Axis.LeftThumbX,x);        // analógico esquerdo: esquerda, meio ou direita
  pad.SetAxisValue(Xbox360Axis.LeftThumbY,y);
  // O analógico continua no canto durante o chute; soltar antes faz a mira voltar ao meio.
  try{
   await Task.Delay(rnd.Next(400,700),token);
   PadHold(Xbox360Button.X,180);                     // X (quadrado no PlayStation) segurado ~180 ms: 130 saía fraco, 250 enchia a barra toda
   await Task.Delay(3500,token);                     // segura a mira durante a corrida até o toque na bola (0,8 s soltava cedo: ia no meio)
  }finally{pad.SetAxisValue(Xbox360Axis.LeftThumbX,0);pad.SetAxisValue(Xbox360Axis.LeftThumbY,0);}
  Log("DIARIO pênalti: "+(side<0?"esquerda":side>0?"direita":"meio")+" x="+x+" y="+y+" (mantida no chute)");
 }
 // Liga o controle virtual (se ainda não estiver) e deixa ligado até o fim da conta. false = ViGEmBus indisponível.
 bool PadReady(){
  if(pad!=null)return true;
  try{vigem=new ViGEmClient();pad=vigem.CreateXbox360Controller();pad.Connect();Thread.Sleep(900);return true;}
  catch(Exception ex){Log("CONTROLE virtual indisponível, usando o teclado: "+ex.Message);LeavePad();return false;}
 }
 // Toque nos menus, na abertura e no Jogo diário. Vai pelo controle virtual: às vezes o jogo ignora o teclado
 // (27/12/2026: tela inicial, menu e "Prêmio do trajeto"). O teclado só entra se não houver controle virtual.
 void Key(byte vk,byte scan,bool ext){
  if(PadReady()){
   PadHold(vk==68?Xbox360Button.B:vk==40?Xbox360Button.Down:vk==37?Xbox360Button.Left:vk==39?Xbox360Button.Right:Xbox360Button.A,90);
   return;
  }
  uint f=ext?9u:8u;
  keybd_event(vk,scan,f,UIntPtr.Zero);
  try{Thread.Sleep(80);}finally{keybd_event(vk,scan,f+2,UIntPtr.Zero);}
 }

 // Devolve true se jogou, false se não havia Jogo diário para fazer.
 async Task<bool> DailyGame(Process game,Profile profile,CancellationToken token){
  bool ownPad=false,played=false;
  var search=new DiarySearch();string last="";var lastAct=DateTime.MinValue;var lastKick=DateTime.MinValue;int warned=0;   // warned = toques seguidos no mesmo aviso
  var watch=System.Diagnostics.Stopwatch.StartNew();
  try{
   while(watch.Elapsed.TotalMinutes<4){
    await Task.Delay(700,token);
    if(game.HasExited)throw new InvalidOperationException("O jogo fechou durante o Jogo diário.");
    game.Refresh();var h=game.MainWindowHandle;
    if(h==IntPtr.Zero||GetForegroundWindow()!=h){SetForegroundWindow(h);continue;}
    var r=Area(h);if(r.Size!=new Size(1280,720))continue;
    string state;string[] other=null;
    using(var frame=Grab(r)){
     state=DailyState(frame);
     if(state=="")other=await Task.Run(()=>ClassifyBonus(frame),token);
    }
    bool same=state==last;last=state;
    if(!same)continue;                                  // espera a tela firmar (2 leituras iguais)
    if((DateTime.Now-lastAct).TotalSeconds<1.5)continue;
    if(state!="")warned=0;
    if(state=="diary"){                                 // em foco, sem notificação: nada (mais) a fazer
     // sem o numerozinho vermelho = o Jogo diário de hoje já foi coletado
     Log("DIARIO ✓ "+profile.Name+": "+(played?"Jogo diário concluído":"Jogo diário já coletado (sem notificação)"));
     if(!played)ShowBonusResult(profile,"Jogo diário já coletado");
     return played;
    }
    if(state=="diary!"){
     bonusInfo.Text=profile.Name+" • Entrando no Jogo diário";
     Key(88,45,false);played=true;lastAct=DateTime.Now;
     search=new DiarySearch();                          // ao voltar ao menu, a busca recomeça do zero
     continue;
    }
    if(MenuState(state)){
     string move=search.Next(state);
     if(move=="stop"){
      using(var lostIcon=Grab(r))Snap(lostIcon,"diario-nao-achado");   // para descobrir por que o ícone não foi reconhecido
      Log("DIARIO ícone do Jogo diário não encontrado");return played;
     }
     bonusInfo.Text=profile.Name+" • Procurando o Jogo diário no menu";
     if(move=="down")Key(40,80,true);
     else if(move=="left")Key(37,75,true);
     else Key(39,77,true);
     lastAct=DateTime.Now;continue;
    }
    if(state=="penalty"){
     if((DateTime.Now-lastKick).TotalSeconds<8)continue;   // já chutou: espera a animação
     if(pad==null){
      vigem=new ViGEmClient();pad=vigem.CreateXbox360Controller();pad.Connect();ownPad=true;
      await Task.Delay(900,token);                        // dá tempo do jogo reconhecer o controle
     }
     bonusInfo.Text=profile.Name+" • Batendo o pênalti do Jogo diário";
     await Kick(token);lastKick=lastAct=DateTime.Now;played=true;continue;
    }
    if(state=="lap"){bonusInfo.Text=profile.Name+" • Jogo diário: volta completa, pegando o prêmio";Key(88,45,false);played=true;lastAct=DateTime.Now;continue;}
    if(state=="welcome"){bonusInfo.Text=profile.Name+" • Jogo diário: fechando o aviso de boas-vindas";Key(88,45,false);lastAct=DateTime.Now;continue;}
    if(state=="next"){bonusInfo.Text=profile.Name+" • Jogo diário: Próximo";Key(88,45,false);lastAct=DateTime.Now;continue;}
    var s=other==null?"":other[0];
    // Queda de conexão: não adianta esperar o tempo acabar; a fila reinicia o jogo na mesma conta.
    if(s=="lost"){
     Log("DIARIO conexão perdida com o eFootball durante o Jogo diário");
     using(var lostFrame=Grab(r))Snap(lostFrame,"conexao");
     throw new ConnectionLostException();
    }
    // "Pênalti convertido" / "defendido": o OK é pequeno demais para o OCR, a frase basta.
    if(s==""&&other!=null&&System.Text.RegularExpressions.Regex.IsMatch(other[1],@"P[eê]nalti\s+(convertido|defendido|perdido)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))s="popup";
    if(s=="popup"||s=="reward"||s=="received"||s=="start"){
     // Aviso que não fecha depois de 10 toques: a fila reabre o jogo na mesma conta.
     if(++warned>10){
      lastThumb=null;using(var shot=Grab(r))Snap(shot,"aviso-preso");
      Log("DIARIO aviso não fechou depois de 10 toques");
      throw new ConnectionLostException("Um aviso do Jogo diário não fechou");
     }
     Key(88,45,false);
     lastAct=DateTime.Now;continue;
    }
    if(s!="")warned=0;
    if(s=="close"||s=="offer"){Key(68,32,false);lastAct=DateTime.Now;continue;}
   }
   throw new InvalidOperationException("Jogo diário: tempo esgotado.");
  }finally{
   if(ownPad)LeavePad();
  }
 }
}
