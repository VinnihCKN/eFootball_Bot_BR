using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets.Xbox360;

// Primeiro Campo (Partida): cada dia libera adversários da IA; vencer dá um jogador, e 11 vitórias dão o prêmio final.
// Não tem controle automático: quem joga é o RadarPlayer. Só repete contra a IA e nunca confirma nada que custe.
partial class Hud {
 const int CampoTries=3,CampoMinutes=45,CampoGoal=11;   // por conta, em cada rodada
 // "9 vitórias" no quadro Progresso. -1 = não deu para ler.
 static async Task<int> ReadWins(Bitmap b){
  try{
   using(var big=new Bitmap(720,200)){
    using(var g=Graphics.FromImage(big)){g.Clear(Color.FromArgb(16,42,70));g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     g.DrawImage(b,new Rectangle(40,40,640,120),new Rectangle(890,156,160,30),GraphicsUnit.Pixel);}
    var m=Regex.Match(await ReadBonusText(big),@"(\d{1,2})\s*v",RegexOptions.IgnoreCase);
    return m.Success?int.Parse(m.Groups[1].Value):-1;
   }
  }catch{return -1;}
 }
 static bool CampoScreen(Bitmap b){return b.Width==1280&&b.Height==720&&(YellowTitle(b,"campoTitulo")||YellowTitle(b,"campoTitulo2"));}   // na Steam o jogo mostra "No String" no lugar do nome
 // Título amarelo sobre o mapa, que se mexe: compara só as letras (aceita até 3 px de deslocamento).
 static readonly System.Collections.Generic.Dictionary<string,bool[,]> titles=new System.Collections.Generic.Dictionary<string,bool[,]>();
 static bool Yellow(Color c){return c.R>200&&c.G>200&&c.B<110;}
 static bool YellowTitle(Bitmap b,string name){
  bool[,] m;
  lock(titles)if(!titles.TryGetValue(name,out m)){
   using(var t=new Bitmap(System.IO.Path.Combine(System.Windows.Forms.Application.StartupPath,"imagens",name+".png"))){
    m=new bool[t.Width,t.Height];for(int y=0;y<t.Height;y++)for(int x=0;x<t.Width;x++)m[x,y]=Yellow(t.GetPixel(x,y));}
   titles[name]=m;
  }
  for(int dy=-3;dy<=3;dy++)for(int dx=-3;dx<=3;dx++){
   int both=0,any=0;
   for(int y=0;y<m.GetLength(1);y+=2)for(int x=0;x<m.GetLength(0);x+=2){
    bool a=m[x,y],c=Yellow(b.GetPixel(80+x+dx,64+y+dy));if(a&&c)both++;if(a||c)any++;}
   if(both>60&&both>any*.75)return true;
  }
  return false;
 }
 // Cartão com o selo verde "Para iniciantes" em foco na tela Partida (na Steam ele também aparece como "No String").
 // Título amarelo no canto superior esquerdo, em qualquer idioma.
 static bool AnyYellowTitle(Bitmap b){
  int n=0;
  for(int y=62;y<104;y+=2)for(int x=78;x<220;x+=2){var c=b.GetPixel(x,y);if(c.R>215&&c.G>215&&c.B<90)n++;}
  return n>120;
 }
 static bool BeginnerCard(Bitmap b){
  if(!AnyYellowTitle(b))return false;   // não depende do idioma: em algumas contas a tela vem em inglês
  for(int x0=68;x0<=836;x0+=384){
   int tag=0,edge=0;   // a borda do foco é uma linha cinza que pisca
   for(int x=x0+24;x<x0+150;x+=3)for(int y=470;y<494;y+=3){var c=b.GetPixel(x,y);if(c.G>200&&c.R>90&&c.R<200&&c.B<140)tag++;}
   for(int x=x0+40;x<x0+330;x+=6){int a=b.GetPixel(x,120).R;if(a-b.GetPixel(x,118).R>35&&a-b.GetPixel(x,122).R>35)edge++;}
   if(tag>110&&edge>38)return true;
  }
  return false;
 }
 // Adversário em foco (cartão branco): "open" = falta vencer, "done" = com ✓, "locked" = só abre depois, "" = nenhum em foco.
 static string CampoFocus(Bitmap b){
  int run=0;
  for(int x=20;x<1270;x++){
   var c=b.GetPixel(x,601);
   if(c.R>235&&c.G>235&&c.B>235){run++;continue;}
   if(run>=85&&run<=125){var g=b.GetPixel(Math.Min(1279,x-14),503);return g.G>150&&g.R<110&&g.B<150?"done":"open";}
   run=0;
  }
  if(run>=85)return "open";
  // cartão em foco com a data por cima ("De 22/12/2026 23:00"): ainda não liberado
  run=0;
  for(int x=20;x<1270;x++){
   var c=b.GetPixel(x,514);
   if(c.R>235&&c.G>235&&c.B>235){run++;continue;}
   if(run>=85&&run<=125)return "locked";
   run=0;
  }
  return "";
 }
 // Do menu inicial até o fim das tentativas. Devolve quantas vitórias novas; termina fora do modo (ou onde parou).
 async Task<int> PlayCampo(Process game,Profile profile,CancellationToken token){
  bool own=false;
  try{
   if(pad==null){vigem=new ViGEmClient();pad=vigem.CreateXbox360Controller();pad.Connect();own=true;await Task.Delay(900,token);}
   return await Task.Run(()=>CampoLoop(game,profile,token),token);
  }finally{if(own)LeavePad();}
 }
 void CampoSay(Profile p,string s){try{BeginInvoke((Action)(()=>bonusInfo.Text=p.Name+" • Primeiro Campo: "+s));}catch{}}
 int CampoLoop(Process game,Profile profile,CancellationToken token){
  var player=new RadarPlayer(pad);var watch=Stopwatch.StartNew();
  double nextKey=0,noMap=-1,nextText=0,nextScore=0;Bitmap score=null;int first=-1,wins=-1,tries=0,moves=0,keys=0,steps=0;int asks=0;bool inside=false,playing=false,opened=false;
  Action<Xbox360Button,double> press=(k,wait)=>{PadHold(k,90);nextKey=watch.Elapsed.TotalSeconds+wait;keys++;};
  Func<int> gain=()=>first>=0?Math.Max(0,wins-first):tries;   // sem ler as vitórias, confere os prêmios se jogou
  try{
   while(true){
    token.ThrowIfCancellationRequested();
    double t=watch.Elapsed.TotalSeconds;
    if(game.HasExited)throw new InvalidOperationException("O jogo fechou no Primeiro Campo.");
    if(t>(CampoMinutes+20)*60){Log("CAMPO tempo esgotado");return gain();}
    game.Refresh();var h=game.MainWindowHandle;
    if(h==IntPtr.Zero){Thread.Sleep(300);continue;}
    if(GetForegroundWindow()!=h){player.Release();ForceForeground(h);Thread.Sleep(300);continue;}
    var r=Area(h);if(r.Size!=new Size(1280,720)){Thread.Sleep(300);continue;}
    // partida rolando: joga pelo radar
    using(var m=Grab(new Rectangle(r.X+550,r.Y+580,180,108)))if(Map(m)){
     noMap=-1;keys=0;
     if(!playing){playing=true;asks=0;steps=0;player=new RadarPlayer(pad);tries++;CampoSay(profile,"partida "+tries+" de "+CampoTries);Log("CAMPO "+profile.Name+": partida "+tries);}
     if(t>=nextScore){nextScore=t+4;if(score!=null)score.Dispose();score=Grab(new Rectangle(r.X+70,r.Y+42,330,42));}
     player.Step(RadarView.Of(m));steps++;Thread.Sleep(15);continue;
    }
    if(noMap<0){noMap=t;player.Release();}
    if(t-noMap<.6||t<nextKey){Thread.Sleep(80);continue;}
    if(keys>140)throw new InvalidOperationException("Primeiro Campo: muitos comandos sem partida.");
    using(var b=Grab(r)){
     if(LostConnection(b))throw new ConnectionLostException();
     if(CampoScreen(b)){
      inside=true;
      string focus=CampoFocus(b);
      if(focus!=""){
       Thread.Sleep(500);using(var again=Grab(r))if(CampoFocus(again)!=focus)continue;   // espera a lista firmar
       if(score!=null){try{string dir=Path.Combine(Application.StartupPath,"logs");Directory.CreateDirectory(dir);score.Save(Path.Combine(dir,"campo-placar-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".png"));}catch(Exception ex){Log("CAMPO placar não guardado: "+ex.Message);}score.Dispose();score=null;}
       playing=false;
       int n=ReadWins(b).Result;if(n>=0){if(first<0)first=n;if(n>wins&&wins>=0){Log("CAMPO ✓ "+profile.Name+": venceu ("+n+" vitórias)");NotifyCampo(n);}wins=n;}
       string why=wins>=CampoGoal?"completo":focus!="open"?"nada liberado agora":tries>=CampoTries?"limite de tentativas":t>CampoMinutes*60?"limite de tempo":"";
       if(why!=""){Log("CAMPO "+profile.Name+": "+why+(wins>=0?" ("+wins+" vitórias)":""));press(Xbox360Button.B,1.5);return gain();}
       if(++asks>4){
        Log("CAMPO "+profile.Name+": a partida não abre (jogador suspenso no plano de jogo?)");
        Notify(Who()+"⚠️ Primeiro Campo: a partida não abre. Confira se há jogador suspenso em Meu time > Plano de jogo.");
        press(Xbox360Button.B,1.5);return gain();
       }
       press(Xbox360Button.A,1.6);continue;
      }
     }
     string k=Read(b);
     if(!inside){
      // menu inicial → Partida → cartão Primeiro Campo (some da lista quando está completo)
      if(k=="beginner"||BeginnerCard(b)){opened=true;press(Xbox360Button.A,3);if(++moves>9){Log("CAMPO não abriu");return 0;}continue;}
      if(k=="goal"||k=="start"){press(Xbox360Button.A,2.2);continue;}
      if(k=="banner"||k=="tab0"){press(Xbox360Button.Down,1);continue;}
      if(k.StartsWith("up")){press(Xbox360Button.Up,1);continue;}
      if(k.StartsWith("tile")||k.StartsWith("tab")){press(Xbox360Button.Left,1);continue;}
      if(k=="tournament"||k=="events"||PartidaScreen(b)){
       if(++moves>4){Log("CAMPO "+profile.Name+": não aparece nesta conta (completo ou indisponível)");press(Xbox360Button.B,1.5);return 0;}
       press(Xbox360Button.Right,1);continue;
      }
     }
     if(k=="interval")player.NewHalf();
     bool footer=k.StartsWith("foot")||k.StartsWith("post")||k=="interval"||k=="reward";
     if(!footer&&t<nextText)continue;   // nunca confirma um aviso sem ler
     if(!footer){
      // aviso: lê antes de confirmar
      nextText=t+1;string text=ReadBonusText(b).Result;
      if(Regex.IsMatch(text,@"(?i)suspens|lesionad")){
       Log("CAMPO "+profile.Name+": jogador suspenso ou lesionado no plano de jogo");
       Notify(Who()+"⚠️ Primeiro Campo: há jogador suspenso ou lesionado. Troque em Meu time > Plano de jogo (titulares e reservas).");
       press(Xbox360Button.A,1.5);Thread.Sleep(1500);press(Xbox360Button.B,1.5);return gain();
      }
      if(Regex.IsMatch(text,@"(?i)comprar|gastar|pagar|usar moedas|dispensar|vender|excluir|concordo|termos")){
       Snap(b,"campo-aviso");Log("CAMPO aviso que não confirmo: "+text);press(Xbox360Button.B,1.5);return gain();
      }
     }
     if(k=="pause"&&!CampoScreen(b)&&playing)press(Xbox360Button.B,1.2);   // pausa aberta no meio da partida
     else if(inside||opened&&!footer)press(Xbox360Button.A,1);
     else Thread.Sleep(300);
     if(!inside&&t>90){Log("CAMPO não encontrei o caminho");return 0;}
    }
   }
  }finally{player.Release();if(score!=null)score.Dispose();}
 }
 // Tela Partida com outro cartão em foco (Liga, Minha Liga…): título "Partida" amarelo no alto.
 static bool PartidaScreen(Bitmap b){return Near(b,"partidaTitulo",80,64,.88,4);}
 void NotifyCampo(int n){try{BeginInvoke((Action)(()=>Notify(Who()+"⚽ Venceu no Primeiro Campo! "+n+" vitórias")));}catch{}}
 async Task CampoSafely(Process game,Profile profile,CancellationToken token){
  try{
   int n=await PlayCampo(game,profile,token);
   report.Wins+=n;await BackToMenu(game,token);
   if(n>0)await CollectSafely(game,profile,token,false);
  }catch(OperationCanceledException){throw;}
  catch(ConnectionLostException){throw;}
  catch(Exception ex){Log("CAMPO ✗ "+profile.Name+": "+(ex.InnerException??ex).Message);}
 }
}
