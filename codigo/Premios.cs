using System;
using System.Diagnostics;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets.Xbox360;

// Recolhe os prêmios: caixa de entrada (☰ no menu inicial → Ⓨ Receber tudo) e Missões (cada cartão → Ⓨ Receber tudo).
// Só confirma telas reconhecidas por imagem. Tela desconhecida: guarda a captura e volta, nunca aperta confirmar.
// Não entra em Contratos nem na Loja, onde dá para gastar moedas e GP.
partial class Hud {
 // Bolinha vermelha com número em volta de (x,y). dark=true: o alto da tela fica escurecido com a seleção nas abas.
 static bool RedBadge(Bitmap b,int x,int y,bool dark){
  int red=0;
  for(int dy=-14;dy<=14;dy+=2)for(int dx=-14;dx<=14;dx+=2){
   int u=x+dx,v=y+dy;
   if(u<0||v<0||u>=b.Width||v>=b.Height)continue;
   var c=b.GetPixel(u,v);
   if(c.R>(dark?70:200)&&c.G*2<c.R&&c.B*2<c.R)red++;
  }
  return red>=70;
 }
 static bool AtMenu(string daily){return MenuState(daily)||daily=="diary"||daily=="diary!";}
 static bool InboxBadge(Bitmap b,string daily){return AtMenu(daily)&&RedBadge(b,1236,40,daily=="top");}
 static bool MissionsBadge(Bitmap b,string daily){
  return AtMenu(daily)&&(RedBadge(b,800,448,false)||RedBadge(b,810,438,false));   // o ícone cresce quando está em foco
 }
 // got = "Recebeu tudo" (OK); inbox! / inbox = caixa com / sem itens; missions = lista de cartões;
 // claim! / claim = dentro de um cartão com "Receber tudo" aceso / apagado.
 static string RewardState(Bitmap b){
  if(b.Width!=1280||b.Height!=720)return "";
  // com "Alguns itens não foram obtidos" o texto ocupa mais linhas e o título sobe
  for(int dy=0;dy>=-32;dy-=8)if(Near(b,"caixaRecebeu",522,340+dy,.90,4)&&Blue(b,440,480,840,522)>250)return "got";
  // "Fulano entrou no seu time" (nome em uma ou duas linhas): só tem OK
  if(Near(b,"jogadorNovo",369,477,.88,3)||Near(b,"jogadorNovo",369,504,.88,5))return "joined";
  if(Near(b,"caixaAba",428,44,.90,3)&&White(b,400,56))return Blue(b,311,660,412,686)>40?"inbox!":"inbox";
  if(Near(b,"campanhaTexto",102,198,.88,12))return "central";
  if(Near(b,"missoesTitulo",80,62,.88,3))return "missions";
  if(Near(b,"missoesReceber",706,660,.85,3)){
   int lit=0;
   for(int y=660;y<686;y++)for(int x=706;x<812;x++){var c=b.GetPixel(x,y);if(c.R>200&&c.G>200&&c.B>200)lit++;}
   return lit>60?"claim!":"claim";
  }
  return "";
 }
 static int Blue(Bitmap b,int x0,int y0,int x1,int y1){
  int n=0;
  for(int y=y0;y<y1;y+=2)for(int x=x0;x<x1;x+=2){var c=b.GetPixel(x,y);if(c.B>200&&c.R<90)n++;}
  return n;
 }
 // Diferença média entre duas telas na faixa dos cartões de Missões (fim da lista: a tela não muda).
 static int CardsDiff(byte[] a,byte[] b){
  int s=0,n=0;
  for(int y=3;y<16;y++)for(int x=2;x<32;x++){s+=Math.Abs(a[y*32+x]-b[y*32+x]);n++;}
  return s/n;
 }

 // Devolve quantas vezes recebeu prêmios. Começa e termina no menu inicial (ou para onde não reconhecer).
 string gained="";   // quanto entrou na última coleta
 async Task<int> CollectRewards(Process game,Profile profile,CancellationToken token,bool lookMissions){
  bool ownPad=false,inboxDone=false,missionsDone=false,opened=false;
  int joined=0,got=0,presses=0,claims=0,moves=0,back=0,cards=0;bool inCard=false;
  int[] walletBefore=null;gained="";
  byte[] before=null;string last="";var lastAct=DateTime.Now;var known=DateTime.Now;
  var watch=Stopwatch.StartNew();
  try{
   while(watch.Elapsed.TotalSeconds<150){
    await Task.Delay(500,token);
    if(game.HasExited)throw new InvalidOperationException("O jogo fechou ao recolher os prêmios.");
    game.Refresh();var h=game.MainWindowHandle;
    if(h==IntPtr.Zero)continue;
    if(GetForegroundWindow()!=h){ForceForeground(h);continue;}
    PanelBehind(h);
    var r=Area(h);if(r.Size!=new Size(1280,720))continue;
    string state,daily="";bool gift=false,medal=false;byte[] thumb;int slots=0;
    int[] wallet=null;
    using(var frame=Grab(r)){
     state=RewardState(frame);thumb=Thumb(frame);
     if(state=="inbox"&&walletBefore!=null||state=="inbox!"&&walletBefore==null)wallet=new[]{await ReadWallet(frame,0),await ReadWallet(frame,1)};
     if(state=="central")slots=CampaignSlots(frame);
     if(state==""){
      if(LostConnection(frame))throw new ConnectionLostException();
      daily=DailyState(frame);
      if(AtMenu(daily)){state="menu";gift=InboxBadge(frame,daily);medal=lookMissions||MissionsBadge(frame,daily);}
     }
    }
    string id=state+daily;
    bool same=id==last;last=id;
    if(state!="")known=DateTime.Now;
    if(!same||(DateTime.Now-lastAct).TotalSeconds<1.3)continue;   // espera a tela firmar
    if(pad==null){
     vigem=new ViGEmClient();pad=vigem.CreateXbox360Controller();pad.Connect();ownPad=true;
     await Task.Delay(900,token);continue;
    }
    if(++presses>70)throw new InvalidOperationException("Prêmios: muitos comandos.");
    Xbox360Button key;
    if(state=="got"){var shot=Grab(r);var prize=await Task.Run(()=>ReadPrize(shot));
     bool partial=!inCard&&Regex.IsMatch(await ReadBonusText(shot),@"(?i)itens\s+n\S*o\s+foram\s+obtidos");
     NotePrize(prize,shot);got++;claims=0;key=Xbox360Button.A;
     if(partial){inboxDone=true;Log("PREMIOS "+profile.Name+": sobrou item na caixa que precisa ser escolhido à mão");Notify(Who()+"📦 Sobrou item na caixa de entrada para você escolher");}
     Log("PREMIOS "+profile.Name+": recebeu tudo ("+(inCard?"Missões":"caixa de entrada")+")");}
    else if(state=="joined"){presses--;if(++joined>60)throw new InvalidOperationException("Prêmios: muitos avisos de jogador.");key=Xbox360Button.A;}
    else if(state=="inbox!"&&!inboxDone){
     if(++claims>3){Log("PREMIOS a caixa não esvaziou (limite de itens?)");inboxDone=true;key=Xbox360Button.B;}
     else{if(walletBefore==null)walletBefore=wallet;bonusInfo.Text=profile.Name+" • Recebendo tudo da caixa de entrada";key=Xbox360Button.Y;}
    }
    else if(state=="inbox"||state=="inbox!"){if(state=="inbox"&&walletBefore!=null&&got>0)gained=WalletGain(walletBefore,wallet);inboxDone=true;key=Xbox360Button.B;}
    else if(state=="claim!"&&!missionsDone&&claims<3){claims++;inCard=true;bonusInfo.Text=profile.Name+" • Recebendo prêmios das Missões";key=Xbox360Button.Y;}
    else if(state=="claim!"||state=="claim")key=Xbox360Button.B;
    else if(state=="central"){
     if(slots>campaignOpen)campaignOpen=slots;
     Log("CAMPANHA "+profile.Name+": "+slots+" prêmio(s) liberado(s), 1 partida cada");
     key=Xbox360Button.B;
    }
    else if(state=="missions"){
     back=0;
     if(missionsDone)key=Xbox360Button.B;
     else if(inCard){inCard=false;claims=0;before=thumb;key=Xbox360Button.Right;}   // saiu de um cartão: vai para o próximo
     else if(before!=null&&CardsDiff(before,thumb)<4||cards>=10){missionsDone=true;key=Xbox360Button.B;}   // não andou: fim da lista
     else{before=null;inCard=true;cards++;key=Xbox360Button.A;}
    }
    else if(state=="menu"){
     back=0;
     if(gift&&!inboxDone){
      if(++moves>6){inboxDone=true;moves=0;continue;}
      bonusInfo.Text=profile.Name+" • Abrindo a caixa de entrada";
      key=daily=="top"?Xbox360Button.Down:Xbox360Button.Start;
     }else if(medal&&!missionsDone&&!opened){
      inboxDone=true;
      if(++moves>16){Log("PREMIOS ícone Missões não encontrado");missionsDone=true;continue;}
      string menu;using(var f=Grab(r))menu=ReadMenu(f);
      int x=0;bool tile=menu.StartsWith("tile")&&int.TryParse(menu.Substring(4),out x);
      if(daily=="top"||daily=="banner"||daily=="home")key=Xbox360Button.Down;
      else if(tile&&x>=650&&x<=700){opened=true;bonusInfo.Text=profile.Name+" • Conferindo as Missões";key=Xbox360Button.A;}
      else key=daily=="diary"||daily=="diary!"||x>700?Xbox360Button.Left:Xbox360Button.Right;
     }else return got;
    }
    else{
     // Tela sem reconhecimento: dentro de um cartão (ex.: Central da Campanha) é esperado; em outro lugar guarda a captura.
     if((DateTime.Now-known).TotalSeconds<(inCard?2.5:6))continue;
     if(!inCard)using(var f=Grab(r))Snap(f,"premio-desconhecido");
     if(++back>5){Log("PREMIOS tela desconhecida: não consegui voltar ao menu");return got;}
     known=DateTime.Now;key=Xbox360Button.B;
     // aviso só com OK não fecha com Voltar
     if(!inCard)using(var f=Grab(r)){
      string t=await ReadBonusText(f);if(EscapeKey(f,t)=="X")key=Xbox360Button.A;
      if(NoClaim(t)){   // sobrou só o que se escolhe à mão: não pede de novo
       if(!inboxDone){Log("PREMIOS "+profile.Name+": item da caixa precisa ser escolhido à mão");Notify(Who()+"📦 Tem item na caixa de entrada para você escolher");}
       inboxDone=true;
      }
     }
    }
    PadHold(key,90);lastAct=DateTime.Now;last="";
   }
   throw new InvalidOperationException("Prêmios: tempo esgotado.");
  }finally{if(ownPad)LeavePad();}
 }
 // Central da Campanha: cada partida avança 1 espaço, e o jogo libera alguns por dia (número em círculo branco).
 const int ExtraMax=3;   // no máximo por conta em cada rodada
 int campaignOpen,extraLeft;bool extraMode,extraMove;
 static int CampaignSlots(Bitmap b){
  int best=0;
  for(int y=542;y<=564;y+=2){
   int n=0;
   for(int x=160;x<=1120;x+=192)
    if(White(b,x-14,y)&&White(b,x+14,y)&&White(b,x,y-14)&&White(b,x,y+14))n++;
   if(n>best)best=n;
  }
  return best;
 }
 // Joga uma turnê já concluída só para liberar os prêmios da campanha. Erro aqui não perde o login nem os eventos.
 async Task PlayExtras(Profile profile,Process game,IntPtr h,bool xbox,CancellationToken token){
  extraLeft=Math.Min(campaignOpen,ExtraMax);extraMode=true;extraMove=false;
  bonusInfo.Text=profile.Name+" • Partidas extras da Central da Campanha: "+extraLeft;
  Log("CAMPANHA "+profile.Name+": jogando "+extraLeft+" partida(s) extra(s)");
  try{await RunEvents(profile,game,h,xbox,token);Log("CAMPANHA ✓ "+profile.Name+": partidas extras feitas");}
  catch(InvalidOperationException ex){if(ex is ConnectionLostException)throw;Log("CAMPANHA ✗ "+profile.Name+": "+ex.Message);}
  finally{extraMode=extraMove=false;extraLeft=0;campaignOpen=0;}
 }
 // Depois dos eventos: Voltar até o menu inicial. Para em qualquer aviso de confirmação.
 async Task BackToMenu(Process game,CancellationToken token){
  for(int i=0;i<10;i++){
   await Task.Delay(1600,token);
   if(game.HasExited)return;
   game.Refresh();var h=game.MainWindowHandle;
   if(GetForegroundWindow()!=h){ForceForeground(h);continue;}
   var r=Area(h);if(r.Size!=new Size(1280,720))continue;
   using(var f=Grab(r)){if(AtMenu(DailyState(f))||Read(f)=="accept"||Read(f)=="cancel")return;}
   Key(68,32,false);
  }
 }
 // Recolhe sem nunca derrubar a fila: um erro aqui não perde o login nem os eventos.
 async Task CollectSafely(Process game,Profile profile,CancellationToken token,bool lookMissions){
  try{
   bonusInfo.Text=profile.Name+" • Conferindo os prêmios";
   int n=await CollectRewards(game,profile,token,lookMissions);
   Log("PREMIOS "+profile.Name+": "+(n>0?"prêmios recolhidos"+gained:"nada para recolher"));
   AddGain(report,gained);
   if(n>0)Notify(Who()+"🎁 Prêmios recolhidos"+gained);
  }catch(OperationCanceledException){throw;}
  catch(ConnectionLostException){throw;}
  catch(Exception ex){Log("PREMIOS ✗ "+profile.Name+": "+ex.Message);}
 }
}
