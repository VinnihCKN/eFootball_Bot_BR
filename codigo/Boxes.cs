using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets.Xbox360;

// Contratos: gira as boxes aleatórias que são de graça ("Contrato aleatório" com "Restantes" acima de zero).
// Nunca usa moedas, GP, "Contrato selecionado" ou "Contrato Direto": o jogador que se escolhe fica para o dono da conta.
partial class Hud {
 const int BoxMax=30;   // giros por conta em cada rodada
 static bool ContractsBadge(Bitmap b,string daily){return AtMenu(daily)&&(RedBadge(b,612,448,false)||RedBadge(b,622,438,false));}
 static string BoxText(Bitmap b,Rectangle from){
  using(var big=new Bitmap(from.Width*2+40,from.Height*2+40)){
   using(var g=Graphics.FromImage(big)){g.Clear(Color.Black);g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.DrawImage(b,new Rectangle(20,20,from.Width*2,from.Height*2),from,GraphicsUnit.Pixel);}
   return ReadBonusText(big).Result;
  }
 }
 // Coluna do cartão em foco (borda fina acima do cartão, que sobe quando está em foco). -1 = nenhum.
 static int FocusedCard(Bitmap b){
  for(int x0=68;x0<=836;x0+=384){
   int edge=0;
   for(int x=x0+40;x<x0+330;x+=6){int a=b.GetPixel(x,121).R;if(a>60&&a-b.GetPixel(x,117).R>35)edge++;}
   if(edge>38)return x0;
  }
  return -1;
 }
 // Vale abrir: paga com contrato (não com moedas) e ainda tem giro. Quem decide de verdade é a confirmação (FreePayment).
 static bool FreeBox(string card){
  return Regex.IsMatch(card,@"(?i)contrato")&&Regex.IsMatch(card,@"(?i)restantes:?\s*[1-9]")&&!Regex.IsMatch(card,@"(?i)selec|direto");
 }
 // Confirmação: precisa dizer que o pagamento é um Contrato aleatório, e nada de moeda.
 static bool FreePayment(string t){
  return Regex.IsMatch(t,@"(?i)use um contrato\s+aleat\S*\s+para contratar 1 jogador")&&!Regex.IsMatch(t,@"(?i)moeda|\bGP\b|contrato\s+selec|contrato\s+direto|comprar");
 }
 // Aviso de vencimento: texto próprio e um único botão azul no meio (OK), sem Cancelar.
 static bool ExpiryNotice(Bitmap b,string t){
  return Regex.IsMatch(t,@"(?i)expira\s+em\s+breve")&&!Regex.IsMatch(t,@"(?i)cancelar|confirma\S*\s+de\s+pagamento|use um contrato")&&Blue(b,450,436,830,476)>1500;
 }
 async Task<int> SpinFreeBoxes(Process game,Profile profile,CancellationToken token){
  bool own=false;
  try{
   if(pad==null){vigem=new ViGEmClient();pad=vigem.CreateXbox360Controller();pad.Connect();own=true;await Task.Delay(900,token);}
   return await Task.Run(()=>BoxLoop(game,profile,token),token);
  }finally{if(own)LeavePad();}
 }
 int BoxLoop(Process game,Profile profile,CancellationToken token){
  var watch=Stopwatch.StartNew();int spins=0,tries=0,moves=0,steps=0,lost=0;bool done=false,paid=false,noted=false,warnedExpiry=false;int covered=0,absent=0;byte[] before=null;
  string where="",held="";var since=Stopwatch.StartNew();   // etapa atual e há quanto tempo está nela
  try{BeginInvoke((Action)(()=>bonusInfo.Text=profile.Name+" • Boxes grátis em Contratos"));}catch{}
  Action<Xbox360Button,int> press=(k,ms)=>{PadHold(k,90);Thread.Sleep(ms);};
  while(true){
   token.ThrowIfCancellationRequested();
   if(game.HasExited)throw new InvalidOperationException("O jogo fechou nos Contratos.");
   game.Refresh();var h=game.MainWindowHandle;
   if(where!=held){held=where;since.Restart();}
   if(since.Elapsed.TotalMinutes>3||watch.Elapsed.TotalMinutes>10||++steps>400){
    Log("BOXES parado em \""+where+"\" há "+(int)since.Elapsed.TotalSeconds+" s (giros "+spins+", passos "+steps+")");
    try{var a=Area(h);if(a.Size==new Size(1280,720))using(var f=Grab(a)){lastThumb=null;Snap(f,"contratos-parado");Log("BOXES texto na tela: "+ReadBonusText(f).Result);}}catch{}
    throw new InvalidOperationException("Contratos: tempo esgotado.");
   }
   if(h==IntPtr.Zero){Thread.Sleep(300);continue;}
   if(GetForegroundWindow()!=h){where="jogo atrás de outra janela";ForceForeground(h);Thread.Sleep(400);continue;}
   var r=Area(h);if(r.Size!=new Size(1280,720)){where="janela fora de 1280 x 720";Thread.Sleep(400);continue;}
   using(var b=Grab(r)){
    if(LostConnection(b))throw new ConnectionLostException();
    string daily=DailyState(b);
    if(AtMenu(daily)){
     where="menu";
     if(done||spins>=BoxMax)return spins;
     // o aviso vermelho pode demorar a aparecer quando o menu acaba de abrir: só desiste depois de 8 olhadas
     if(!ContractsBadge(b,daily)){if(++absent<8){Thread.Sleep(500);continue;}if(spins==0)Log("BOXES "+profile.Name+": sem box grátis agora");return spins;}
     absent=0;
     if(++moves>16){Log("BOXES ícone Contratos não encontrado");return spins;}
     string menu=ReadMenu(b);int x=0;bool tile=menu.StartsWith("tile")&&int.TryParse(menu.Substring(4),out x);
     if(daily=="top"||daily=="banner"||daily=="home"&&!tile)press(Xbox360Button.Down,900);
     else if(tile&&x>=460&&x<=520){moves=0;press(Xbox360Button.A,2800);}
     else press(daily=="diary"||daily=="diary!"||x>520?Xbox360Button.Left:Xbox360Button.Right,900);
     continue;
    }
    string text=ReadBonusText(b).Result;
    if(Regex.IsMatch(text,@"(?i)confirma\S*\s+de\s+pagamento|use um contrato")){
     where="confirmação";
     if(paid){Thread.Sleep(500);if(++lost>12)throw new InvalidOperationException("Contratos: a confirmação não fechou.");continue;}
     if(!FreePayment(text)){Log("BOXES não confirmo: "+text);tries=9;press(Xbox360Button.B,1500);continue;}
     // o jogo abre com "Cancelar" em foco: sobe e confere que o botão do contrato ficou azul
     press(Xbox360Button.Up,700);
     bool ready;using(var c=Grab(r))ready=Blue(c,450,364,830,404)>1500&&Blue(c,450,436,830,476)<600&&FreePayment(ReadBonusText(c).Result);
     if(!ready){Log("BOXES botão do contrato sem foco");done=true;press(Xbox360Button.B,1500);continue;}
     paid=true;noted=false;covered=0;lost=0;tries=0;spins++;report.Boxes=spins;Log("BOXES "+profile.Name+": girando box grátis "+spins);press(Xbox360Button.A,3500);continue;
    }
    // "Impossível contratar: contratos insuficientes": só tem OK, e esta box acabou.
    if(Regex.IsMatch(text,@"(?i)insuficiente|imposs\S*\s+contratar")){paid=false;tries=9;press(Xbox360Button.A,1500);continue;}
    // "Contrato selecionado Expira em breve" por cima da lista: só tem OK e não gasta nada. Antes parecia a própria lista.
    if(ExpiryNotice(b,text)){
     where="aviso de contrato que vence";
     if(!warnedExpiry){warnedExpiry=true;var left=Regex.Match(text,@"(?i)breve\s+termina em:?\s*(\d+\s*dia\S*(\s+e\s+\d+\s*h)?|\d+\s*h)");Log("BOXES "+profile.Name+": contrato selecionado expira em breve"+(left.Success?" ("+left.Groups[1].Value+")":""));Notify(Who()+"⏳ Contrato selecionado expira em breve"+(left.Success?": "+left.Groups[1].Value:""));}
     press(Xbox360Button.A,1500);continue;
    }
    if(Regex.IsMatch(text,@"(?i)jogadores\s+especiais")&&Regex.IsMatch(text,@"(?i)pacotes")){   // Contratos: 1º cartão
     where="entrada de Contratos";
     paid=false;lost=0;report.Selected=SelectedTickets(b);
     if(done||!RedBadge(b,432,133,false)){done=true;press(Xbox360Button.B,1800);}
     else press(Xbox360Button.A,3000);
     continue;
    }
    if(Regex.IsMatch(text,@"(?i)jogadores\s+especiais")){   // lista de boxes
     where="lista de boxes";
     paid=false;lost=0;
     if(done||spins>=BoxMax){done=true;press(Xbox360Button.B,1800);continue;}
     int col=FocusedCard(b);
     if(col<0){if(++moves>60){done=true;}Thread.Sleep(400);continue;}
     string card=BoxText(b,new Rectangle(col+4,515,370,110));
     if(FreeBox(card)){before=null;tries=0;moves++;press(Xbox360Button.A,2500);continue;}
     var now=Thumb(b);
     if(before!=null&&CardsDiff(before,now)<3||++moves>60){done=true;press(Xbox360Button.B,1800);continue;}   // não andou: fim da lista
     before=now;press(Xbox360Button.Right,900);continue;
    }
    if(Regex.IsMatch(text,@"(?i)detalhes do produto")&&Regex.IsMatch(text,@"(?i)fechar")){   // página de uma box
     where="página da box";
     paid=false;lost=0;
     string side=BoxText(b,new Rectangle(66,180,270,120));
     if(!done&&spins<BoxMax&&tries<2&&!Regex.IsMatch(side,@"(?i)restantes:?\s*[0Oo]")){tries++;press(Xbox360Button.A,1700);}
     else{before=null;press(Xbox360Button.B,1800);if(!done)press(Xbox360Button.Right,900);}
     continue;
    }
    if(paid&&!noted&&CardScreen(text)){   // jogador que saiu
     var card=ReadCard(b);
     if(card.Good&&card.Covered&&++covered<8){Thread.Sleep(700);continue;}   // espera o aviso sair de cima do nome
     noted=true;NoteCard(card,new Bitmap(b));
    }
    // apresentação do jogador e resultado (só depois de um giro): avança. Fora disso, volta.
    where="outra tela";
    if(++lost>25)throw new InvalidOperationException("Contratos: tela desconhecida.");
    Snap(b,"box");
    if(paid&&!Regex.IsMatch(text,@"(?i)comprar|moedas"))press(Xbox360Button.A,1800);
    else if(lost>3)press(Xbox360Button.B,1800);else Thread.Sleep(700);
   }
  }
 }
 async Task BoxesSafely(Process game,Profile profile,CancellationToken token){
  try{
   int n=await SpinFreeBoxes(game,profile,token);
   if(n>0){Log("BOXES ✓ "+profile.Name+": "+n+" box(es) grátis girada(s)");Notify(Who()+"🎁 "+n+" box(es) grátis girada(s) em Contratos");}
  }catch(OperationCanceledException){throw;}
  catch(ConnectionLostException){throw;}
  catch(Exception ex){Log("BOXES ✗ "+profile.Name+": "+(ex.InnerException??ex).Message);}
 }
}
