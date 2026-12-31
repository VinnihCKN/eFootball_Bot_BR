using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
partial class Hud {
 bool verified,field,pre,post,inside,paused,tour;
 bool markFocused;   // turnê concluída: ao voltar à lista, marca o cartão em foco como feito
 static System.Collections.Generic.List<byte[]> doneCards=new System.Collections.Generic.List<byte[]>();
 DateTime next,changed,lastSnap,introUntil;   // introUntil: janela para pular apresentações após À partida
 string previous="";
 int moves;
 // Vigia: sem avançar de tela por StuckMinutes, o bot avisa e para (na fila, o jogo é reiniciado).
 const int StuckMinutes=3;      // tempo máximo parado na mesma tela
 const int RetrySeconds=8;      // tela conhecida que não mudou: o jogo ignorou o toque, repete o mesmo comando
 const int RetryMax=3;
 DateTime progress,lastSent;
 string progressKey="",lastAction="";
 int retries;
 internal bool stuck;           // o evento parou por ficar preso numa tela: a fila reinicia o jogo
 // Partida rolando ou em pausa sempre conta como avanço; as outras telas, só quando mudam.
 void NoteProgress(string k,DateTime now){
  if(k=="field"||k=="map"||k=="pause"||(paused&&!mini)||(k!=""&&k!=progressKey)){
   progress=now;retries=0;if(k!="")progressKey=k;
  }
 }
 // Vai e volta: as mesmas poucas telas se repetindo sem partida no meio. Só trocar de tela não é avanço.
 // Conta quantas vezes cada par "tela + comando" foi enviado desde a última partida; andar na lista e nos menus não conta.
 const int LoopMax=6;
 System.Collections.Generic.Dictionary<string,int> loops=new System.Collections.Generic.Dictionary<string,int>();
 bool LoopNow(string k,string action){
  if(k=="replay"||k=="intro"||k.StartsWith("foot")||k.StartsWith("post")||k.StartsWith("ai")||k.StartsWith("tile")||k.StartsWith("up")||k.StartsWith("tab"))return false;
  int n;loops.TryGetValue(k+action,out n);loops[k+action]=++n;
  return n>LoopMax;
 }
 // Para o evento por travamento: na fila de contas, o jogo é reiniciado na mesma conta.
 void StopStuck(string title,string why,string log){
  Log(log);
  try{
   var r=Area(target);
   using(var b=Frame(r))Snap(b,"travado");
   Notify(Who()+"⚠️ "+why+(bonusBusy?"":". O bot foi pausado, confira o jogo."),Frame(r));
  }catch(Exception ex){Log("TRAVADO sem captura: "+ex.Message);}
  stuck=true;Stop(title,why+".");
 }
 bool StuckNow(DateTime now){return (now-progress).TotalMinutes>=StuckMinutes;}
 bool RetryDue(DateTime now){return !paused&&lastAction!=""&&retries<RetryMax&&(now-lastSent).TotalSeconds>=RetrySeconds;}
 void ResetFlow(){
  progress=DateTime.Now;lastSent=DateTime.MinValue;progressKey=lastAction="";retries=0;stuck=false;loops.Clear();
  verified=field=pre=post=inside=paused=scanning=levelPicked=false;introUntil=DateTime.MinValue;
  next=hold=lastSnap=DateTime.MinValue;changed=DateTime.Now;previous="";moves=0;
  escapes=0;escapeAt=DateTime.MinValue;escapeRead=null;
 }
 const long LogMax=1024*1024;   // evento.log acima de 1 MB vira evento.old.log
 const int SnapMax=100;         // capturas mantidas em logs\ (as mais recentes)
 static int logWrites;
 static void Log(string msg){
  try{
   var path=LogFile("evento.log");
   if(++logWrites%100==1&&File.Exists(path)&&new FileInfo(path).Length>LogMax){
    var old=LogFile("evento.old.log");
    if(File.Exists(old))File.Delete(old);
    File.Move(path,old);
   }
   File.AppendAllText(path,DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss.fff")+" "+msg+Environment.NewLine);
  }catch{}
  try{if(self!=null&&self.logView!=null)self.AddLog(msg);}catch{}
 }
 static byte[] lastThumb;
 // Miniatura 32×18 em tons de verde, para saber se a tela é a mesma da última captura.
 static byte[] Thumb(Bitmap b){
  var t=new byte[32*18];
  for(int y=0;y<18;y++)for(int x=0;x<32;x++)t[y*32+x]=b.GetPixel(x*b.Width/32+b.Width/64,y*b.Height/18+b.Height/36).G;
  return t;
 }
 static void Snap(Bitmap b,string tag){
  try{
   var th=Thumb(b);
   if(lastThumb!=null){
    int diff=0;for(int i=0;i<th.Length;i++)diff+=Math.Abs(th[i]-lastThumb[i]);
    if(diff/th.Length<6)return;   // mesma tela da captura anterior: não salva de novo
   }
   lastThumb=th;
   var dir=Path.Combine(Application.StartupPath,"logs");Directory.CreateDirectory(dir);
   var jpg=System.Linq.Enumerable.First(System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders(),c=>c.MimeType=="image/jpeg");
   var q=new System.Drawing.Imaging.EncoderParameters(1);
   q.Param[0]=new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality,85L);
   b.Save(Path.Combine(dir,DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+tag+".jpg"),jpg,q);
   // mantém só as SnapMax capturas mais recentes
   var files=new DirectoryInfo(dir).GetFiles();
   var shots=System.Linq.Enumerable.ToList(System.Linq.Enumerable.OrderByDescending(
    System.Linq.Enumerable.Where(files,f=>f.Extension==".jpg"||f.Extension==".png"),f=>f.LastWriteTimeUtc));
   for(int i=SnapMax;i<shots.Count;i++)try{shots[i].Delete();}catch{}
  }catch{}
 }
 // Capa do evento: Entrar em foco com Detalhes logo abaixo. A altura do par muda com o texto e os prêmios
 // (turnê ~31 px acima do desafio, desafio temático ~25 px abaixo), então procura numa faixa.
 static bool Cover(Bitmap b){
  for(int dy=-45;dy<=60;dy++)
   if(COVER(b,0,dy))
    for(int f=-3;f<=3;f++)if(DETAILS(b,0,dy+f))return true;
  return false;
 }
 // Procura a referência perto de (x,y), tolerando r px de deslocamento.
 // abs=true aceita também a imagem invertida (texto preto em linha branca = linha em foco).
 static bool Near(Bitmap b,string name,int x,int y,double min,int r=2,bool abs=false){
  var m=PieceRef(name);
  for(int dy=-r;dy<=r;dy++)for(int dx=-r;dx<=r;dx++){
   int u=x+dx,v=y+dy;
   if(u<0||v<0||u+m.Width>b.Width||v+m.Height>b.Height)continue;
   double s=Match(b,m,u,v);if(abs)s=Math.Abs(s);
   if(s>min)return true;
  }
  return false;
 }
 // Config. do evento de turnê: Nível (lista) / Time escolhido / Controle automático / Controle automático flexível.
 // tlistN = lista de níveis aberta com o item N em foco (0 Iniciante … 6 Lenda).
 // tcfgR + L/A/F = linha R em foco; L nível Lenda (só lido na linha 0), A automático ligado, F flexível ligado.
 // "Ligado" na linha normal (texto branco) ou em foco (texto preto em fundo branco). "Desligado" fica abaixo de 0,45.
 static bool Ligado(Bitmap b,int y){
  return Near(b,"tourLigado",708,y,.90,10)||Near(b,"tourLigadoSel",708,y,.90,10);
 }
 static string TourConfig(Bitmap b){
  if(!PANEL(b))return "";
  if(Near(b,"tourDrop",1210,162,.90)){
   int focus=-1,white=0;bool list=true;
   for(int i=0;i<7;i++){
    var c=b.GetPixel(1000,232+32*i);
    if(White(b,1000,232+32*i)){focus=i;white++;}
    else if(c.R<80||c.R>100||c.R!=c.G)list=false;
   }
   if(list&&white==1)return "tlist"+focus;
  }
  if(!Near(b,"tourTime",694,232,.90))return "";
  int row=-1;
  for(int r=0;r<4;r++)if(White(b,1000,180+96*r))row=r;
  if(row<0)return "";
  bool lenda=row==0&&Near(b,"tourLenda",700,168,.90,10);
  bool auto=Ligado(b,360),flex=Ligado(b,456);
  return "tcfg"+row+(lenda?"L":"-")+(auto?"A":"-")+(flex?"F":"-");
 }
 // Tipo da capa: T = Evento de turnê, D = Evento de desafio, vazio = não identificado.
 static string CoverKind(Bitmap b){
  if(Near(b,"tourLabel",70,30,.90,3))return "T";
  if(Near(b,"challengeLabel",70,30,.90,3,true))return "D";
  return "";
 }
 // Painel do evento de turnê: botão À partida + Pontos por vitória. L = nível Lenda visível.
 static string TourHub(Bitmap b){
  if(!Near(b,"tourPlay",62,148,.90)||!Near(b,"tourPoints",1056,141,.90))return "";
  // P = "Prêmio principal obtido" com ✓ verde: a meta do evento já foi batida
  // Não depende do prêmio (caixa, moedas…): só da palavra "obtido" e do ✓ na linha abaixo. A linha pode subir ou descer.
  // Alguns eventos (ex.: Long Journey) têm prêmios depois do principal. Só está concluído quando o próximo
  // prêmio ("Prêmio em N pontos", logo acima) é o 100 GP que o jogo repete quando não há mais itens.
  bool prize=false;
  for(int dy=-120;dy<=120&&!prize;dy+=10)
   prize=Near(b,"tourObtido",985,420+dy,.90,6)&&Near(b,"tourPrize",1196,470+dy,.90,8)&&Near(b,"tour100gp",935,351+dy,.90,8);
  return "tourHub"+(Near(b,"tourLegend",680,191,.90)?"L":"-")+(prize?"P":"");
 }
 static bool White(Bitmap b,int x,int y){var c=b.GetPixel(x,y);return c.R>232&&c.G>232&&c.B>232;}
 // Aviso "Conexão com eFootball™ perdida" (ex.: C_ZNWI_0002): o título cinza no meio da tela.
 static bool LostConnection(Bitmap b){return b.Size==new Size(1280,720)&&Near(b,"conexaoPerdida",356,254,.90,8);}
 internal bool connectionLost;   // o evento parou por queda de conexão: a fila reinicia o jogo
 // Primeiro cartão da tela Partida em foco: linha clara, que pisca, em volta dele.
 static bool FirstCardFocus(Bitmap b){
  int edge=0;
  for(int x=108;x<398;x+=6)if(b.GetPixel(x,121).R-b.GetPixel(x,117).R>35)edge++;
  return edge>38;
 }
 // Desafio temático: aviso para escolher o clube, lista de clubes e confirmação (Entrar ou Cancelar em foco).
 static bool BlueButton(Bitmap b,int y){var c=b.GetPixel(480,y);return c.R<60&&c.G>100&&c.B>200;}
 // "À partida" apagado: letras cinza-claras em vez de pretas.
 static bool PlayOff(Bitmap b){
  if(!White(b,250,150))return false;
  for(int y=166;y<188;y++)for(int x=128;x<204;x++)if(b.GetPixel(x,y).R<110)return false;
  return true;
 }
 static string TeamScreen(Bitmap b){
  if(Near(b,"timeAviso",350,268,.90,6))return "teamNotice";
  if(Near(b,"desafioFalhou",400,388,.90,6)&&BlueButton(b,549))return "teamFail";   // "Falha ao concluir o desafio N" → OK
  if(Near(b,"painelFalhou",506,146,.90,4)&&PlayOff(b))return "teamLost";   // painel depois da derrota, com À partida apagado → Voltar
  if(Near(b,"timeLista",862,210,.90,4))return NationList(b);
  // Evento de seleções (ex.: Legend: Elite Nations): antes da lista de times, pede a região e a categoria.
  if(Near(b,"selecaoRegiao",850,404,.90,4)){int at=TileFocus(b);return at<0||at>9?"":"teamRegion"+at;}
  if(Near(b,"selecaoCategoria",836,404,.90,4))return "teamGroup";
  if(Near(b,"timeAdversario",382,388,.90,6)&&BlueButton(b,549))return "teamFoe";
  if(Near(b,"timeEmprestimo",434,362,.90,6)&&BlueButton(b,577))return "teamLoan";
  // Lista de níveis aberta pela Config. do evento: Normal, Craque e Lenda.
  if(Near(b,"temaNiveis",694,60,.90,4)){
   int on=-1,white=0;
   for(int i=0;i<3;i++)if(White(b,1000,156+48*i)){on=i;white++;}
   // V = o nível em foco já é o escolhido (✓ azul): confirmar de novo não faz nada, é só voltar.
   int blue=0;
   if(on>=0)for(int y=148+48*on;y<166+48*on;y++)for(int x=706;x<734;x++){var c=b.GetPixel(x,y);if(c.R<90&&c.B>200)blue++;}
   return white==1&&b.GetPixel(1000,300).R<60?"mlist"+on+(blue>20?"V":""):"";
  }
  // Painel do evento com À partida em foco. A condição fica no mesmo lugar em qualquer clube.
  if(CONFIG(b)&&Near(b,"temaCondicao",470,148,.88,4)&&White(b,250,150))return "themeHub";
  // "Selecionar Lenda?": o jogo avisa que os prêmios dos outros níveis ficam de fora.
  if(Near(b,"nivelConfirma",418,308,.90,6)){
   if(BlueButton(b,394))return "pickEnter";
   return BlueButton(b,466)?"pickCancel":"";
  }
  for(int dy=0;dy<=40;dy+=8)   // nome de clube comprido ocupa duas linhas e desce o texto
   if(Near(b,"timeConfirma",348,298+dy,.88,4)){
    for(int y=380;y<=490;y+=5){var c=b.GetPixel(480,y);if(c.R<60&&c.G>100&&c.B>200)return y<440+dy?"teamEnter":"teamCancel";}
    return "";
   }
  return "";
 }
 static string Read(Bitmap b){
  if(LostConnection(b))return "lost";
  if(DailyWelcome(b)||DailyLap(b))return "dailyWelcome";   // "Bem-vindo ao Jogo diário" → Continuar
  if(Match(b,half,592,167)>.94&&Match(b,buttons[0],1096,652)>.92)return "interval";
  int p=Post(b);if(p>0&&p!=98)return "post"+p;
  // Aviso de prêmio após a partida ("Prêmios adicionados à caixa de entrada.", ex.: Central da Campanha) com OK em foco.
  // Vale para qualquer item sorteado: só olha a frase e o botão OK branco, não o ícone do prêmio.
  if((Near(b,"premioCaixa",486,226,.90,6)||Near(b,"premioPromocao",464,146,.90,6))&&White(b,500,668)&&White(b,780,668))return "reward";
  // Tela da campanha (Condição + botão Prêmios) que fica por trás do aviso: volta para seguir o evento.
  if(Near(b,"campanhaPremios",938,40,.90,4)&&Near(b,"campanhaCondicao",294,188,.88,4))return "campaign";
  // Aviso "Obtenha prêmios na Central da Campanha" (OK), que aparece por cima do evento em conta nova.
  if(Near(b,"avisoCentral",376,238,.88,8))return "centralInfo";
  if(Near(b,"tourPlan",368,254,.90))return "tourPlan";
  if(Near(b,"tourEarned",420,362,.90,4))return "tourEarned";   // aviso "Pontos do evento obtidos" → OK
  string hub=TourHub(b);if(hub!="")return hub;
  string cfg=TourConfig(b);if(cfg!="")return cfg;
  if(PANEL(b)){
   int row=White(b,1000,180)?0:White(b,1000,276)?1:White(b,1000,372)?2:-1;
   bool one=row==1?ONFOCUS(b):ON(b),two=row==2?ONFOCUS(b,0,96):ON(b,0,96);
   if(row<0)return "";
   if(!one&&(row==1?OFFFOCUS(b,0,-96):OFF(b,0,-96)))return "auto"+row;
   if(one&&!two&&(row==2?OFFFOCUS(b):OFF(b)))return "flex"+row;
   return one&&two?"ready":"";
  }
  if(PENDING(b)&&CONFIG(b)&&PROF(b))return "setup";
  if(CONFIRM(b))return White(b,540,390)?"cancel":"accept";
  if(NOTICE(b))return "notice";
  string team=TeamScreen(b);if(team!="")return team;
  if(LEVEL(b)){
   // Desafio temático: só Normal, Craque e Lenda (Lenda na 3ª linha).
   if(Near(b,"nivelLenda3",118,321,.90,3)||Near(b,"nivelLenda3Foco",109,321,.90,3)){
    for(int i=0;i<3;i++)if(White(b,500,172+i*80))return "theme"+i;
    return "";
   }
   if(PRO(b))return "professional";
   for(int i=0;i<6;i++)if(White(b,500,172+i*80))return "level"+i;
  }
  if(LIST(b)){
   if(TICK(b)&&TICK(b,376,12))return "allDone";if(TICK(b)&&WIN(b))return "nextChallenge";
   if(WIN2(b)&&TICK(b,384))return "allDone";if(WIN2(b)&&!TICK(b,384))return "challenge2";
   if(WIN(b)&&!TICK(b))return "challenge1";
  }
  if(Cover(b))return "cover"+CoverKind(b);
  if(BeginnerCard(b))return "beginner";   // cartão "Para iniciantes" em foco (nome e lugar mudam de conta para conta)
  if(PART(b)){
   // Desde a atualização de 24/12/2026 o cartão Torneio pode não aparecer, e Eventos fica em primeiro.
   // Só vale com o foco nesse cartão: ao lado fica a Liga eFootball, que é contra outras pessoas.
   if(FirstCardFocus(b)&&Near(b,"events",86,505,.88,8))return "events";
   if(EVENTS(b)&&!TOURN(b))return "events";
   if(TOURN(b))return "tournament";
   // Conta iniciante: às vezes aparece o card "Primeiro Campo" na frente, e Torneio e Eventos
   // ficam uma posição para a direita. Com ele em foco → direita; depois o mesmo de sempre.
   if(Near(b,"primeiroCampo",92,510,.88,10))return "beginner";
   if(Near(b,"events",855,505,.88,16)&&!Near(b,"tourn",475,505,.88,16))return "events";
   if(Near(b,"tourn",475,505,.88,16))return "tournament";
   return "";   // tela Partida com o foco em outro card: nunca confundir o "Voltar" com a pausa
  }
  if(ORGANIZE(b))return "organize";
  string menu=Detect(b);if(menu!="")return menu;

  using(var crop=b.Clone(new Rectangle(1096,652,138,40),b.PixelFormat)){
   int k=Footer(crop);if(k>=0)return "foot"+k;
  }
  if(Pause(b))return "pause";
  using(var m=b.Clone(new Rectangle(550,580,180,108),b.PixelFormat))
  using(var s=b.Clone(new Rectangle(66,47,344,34),b.PixelFormat)){
   if(Map(m)&&Placar(s))return "field";
   if(Map(m))return "map";
  }
  return "";
 }
 string Choose(string k){
  if(k=="field"){field=true;pre=paused=post=false;moves=0;loops.Clear();previous="";introUntil=DateTime.MinValue;return "";}
  if(k=="intro")return "X";
  if(k=="interval"){field=false;return "X";}
  if(k=="post86"||k=="post87"){field=pre=paused=false;post=true;return "X";}
  // Pausa só existe com a partida rolando: fora dela, um botão "Voltar" no canto parecia a pausa e
  // travava o bot (ignorava todas as telas até a próxima partida).
  if(k=="pause"){if(!field)return "";field=false;paused=true;return "";}
  if(paused)return "";
  if(k.StartsWith("post")){
   if(k=="post93")themePlaying=themeOver=false;   // "Concluiu": venceu o desafio, mantém o nível
   post=true;if(k=="post89")return "R";
   if(k=="post96")return "D";
   return "X";
  }
  if(k=="organize"){pre=true;return "";}
  if(k.StartsWith("foot")){
   pre=true;
   if(k=="foot1")introUntil=DateTime.Now.AddSeconds(150);   // À partida: pular apresentações até o apito
   return "X";
  }   // Próximo / À partida / Pular: avança mesmo após reativar pelo painel
  if(k=="setup"){
   if(!verified)return "A";
   verified=false;pre=true;return "X";
  }
  if(k=="ready"){if(inTheme)themeFixed=true;verified=true;return "D";}
  if(k.StartsWith("cover")){
   NationReset();
   inTheme=false;
   tour=k=="coverT";
   if(extraMode&&k=="coverD"){extraMove=true;return "D";}   // partida extra é só em turnê, que dá para repetir
   if(markFocused)return "D";   // evento já concluído: volta para a lista de eventos
   return "X";
  }
  if(k=="tourPlan"||k=="tourEarned"||k=="reward"||k=="centralInfo")return "X";
  if(k=="campaign")return "D";
  if(k.StartsWith("tlist")){   // lista de níveis aberta: anda até o nível escolhido (padrão Lenda) e confirma
   int f=k[5]-'0';
   if(f==eventLevel){levelPicked=true;return "X";}
   return f<eventLevel?"B":"U";
  }
  if(k.StartsWith("tcfg")){
   if(inTheme)themeFixed=false;
   char row=k[4];bool lenda=k[5]=='L',auto=k[6]=='A',flex=k[7]=='F';
   // nível: com Lenda escolhido, abre a lista se não estiver em Lenda; com outro nível, abre uma vez e escolhe
   if(row=='0'&&inTheme)return (themeRow==2?lenda:levelPicked)?"B":"X";
   if(row=='0')return (eventLevel==6?lenda:levelPicked)?"B":"X";
   if(row=='1')return "B";                    // time escolhido: pula
   if(row=='2')return auto?"B":"X";           // controle automático
   if(!flex)return "X";                       // controle automático flexível
   if(!auto)return "U";
   verified=true;return "D";                  // tudo certo: Pronto
  }
  if(k.StartsWith("tourHub")){
   tour=true;
   if(extraMode&&extraLeft<=0){Stop("Lista concluída","Partidas extras feitas.");return "";}
   if(k.EndsWith("P")&&!extraMode){   // prêmio principal já obtido: não joga mais, volta e procura outro evento
    if(!markFocused){
     Log("TURNÊ concluída: prêmio principal obtido, voltando para a lista de eventos");
     if(EventFinishedNow())Notify(Who()+"🏆 Evento de turnê concluído (prêmio principal obtido)");
    }
    markFocused=true;verified=false;return "D";
   }
   if(!verified){levelPicked=false;return "A";}   // abre Config. do evento para conferir nível e controles
   if(eventLevel==6&&!k.StartsWith("tourHubL")){Stop("Nível não é Lenda","Ajuste o nível na Config. do evento e clique em Ativar.");return "";}
   verified=false;pre=true;return "X";   // À partida
  }
  if(k.StartsWith("auto"))return k=="auto1"?"X":k=="auto0"?"B":"U";
  if(k.StartsWith("flex"))return k=="flex2"?"X":"B";
  if(k=="allDone"){
   if(extraMode){extraMove=true;return "D";}
   if(EventFinishedNow())Notify(Who()+"🏆 Evento de desafio concluído (todos os desafios feitos)");
   ThemeReset();scanning=false;return "D";
  }if(k=="nextChallenge")return "R";
  if(k=="themeHub"){
   inTheme=true;ThemeDrop();
   if(!verified){levelPicked=false;return "A";}   // confere nível e controles antes de cada partida
   verified=false;pre=true;themePlaying=true;return "X";
  }
  if(k.StartsWith("mlist")){
   inTheme=true;ThemeAccount();
   int at=k[5]-'0';
   if(at==themeRow){levelPicked=true;return k.EndsWith("V")?"D":"X";}
   return at<themeRow?"B":"U";
  }
  if(k.StartsWith("theme"))return ThemeChoose(k[5]-'0');
  if(k=="teamFail"){ThemeFailed();failSeen=true;return "X";}
  if(k=="teamLost"){if(!failSeen)ThemeFailed();failSeen=false;verified=post=false;return "D";}   // volta à lista para jogar o desafio de novo
  if(k.StartsWith("teamRegion")||k=="teamGroup"||k.StartsWith("teamList"))return NationChoose(k);
  if(k=="teamNotice"||k=="teamEnter"||k=="teamFoe"||k=="teamLoan"||k=="pickEnter")return "X";   // fica com o clube em foco; dá para trocar na Config. do evento
  if(k=="teamCancel"||k=="pickCancel")return "U";
  if(k.StartsWith("challenge")&&themeLeave)return ThemeGiveUp();
  if(k.StartsWith("challenge")){nowChallenge=k;verified=post=false;return "X";}
  if(k=="cancel")return "U";
  // Evento de desafio: anda até o nível escolhido (padrão Profissional, 4ª linha) e confirma.
  if(k.StartsWith("level")||k=="professional"){
   ThemeReset();   // desafio comum: a derrota nele não mexe no nível do temático
   int row=k=="professional"?3:k[5]-'0';
   if(row==challengeLevel&&(row!=3||k=="professional"))return "X";   // Profissional: confere também o nome
   return row<challengeLevel?"B":row>challengeLevel?"U":"";
  }
  if(k=="goal"||k=="dailyWelcome"||k=="start"||k=="events"||k=="notice"||k=="accept")return "X";
  if(k=="tournament"||k=="beginner")return "R";
  if(k=="offer")return "D";
  if(k.StartsWith("ai")){
   string a=Decision(k);
   if(a=="done"){
    if(!bonusBusy)Notify("✅ Lista de eventos concluída");   // na fila de login o aviso sai com o nome da conta
    Stop("Lista concluída","Todos os cartões verificados.");return "";
   }
   if(a=="open"){scanning=false;inside=true;return "X";}
   return a=="down"?"B":a=="left"?"L":"R";
  }
  if(k=="tab0"||k=="banner")return "B";
  if(k.StartsWith("up"))return "U";
  if(k.StartsWith("tile")||k.StartsWith("tab"))return "L";
  return "";
 }
 bool StartPressed(){
  if(mini)return false;   // no modo mini o teclado é seu: B/Esc em outro programa não pausa o bot
  if((GetAsyncKeyState(66)&0x8001)!=0||GetAsyncKeyState(27)<0){
   hold=DateTime.Now.AddMilliseconds(1400);paused=true;field=false;hits=0;
  }
  return DateTime.Now<hold;
 }
 void Scan(){
  if(run.Capture)return; // Aguarda o clique de desativação antes de tratar a perda de foco.
  var now=DateTime.Now;
  if(mini){
   if(!IsWindow(target)||Game(target)==null){Stop("Jogo fechado","Abra o eFootball e clique em Ativar.");return;}
   if(IsIconic(target)){Stop("Pausado","O jogo foi minimizado. Restaure e clique em Ativar.");return;}
  }else if(GetForegroundWindow()!=target||Game(target)==null){Stop("Pausado","Sem foco. Clique em Ativar para retomar.");return;}
  var r=Area(target);
  if(r.Width!=1280||r.Height!=720||(!mini&&Bounds.IntersectsWith(r))){Stop("Ajuste a janela","1280 × 720 com o painel ao lado.");return;}
  if(StartPressed()){progress=now;stage.Text="Pausa do jogo";return;}
  if(now<next)return;
  string k,escape="";
  using(var b=Frame(r)){
   UpdatePreview(b);
   k=Read(b);
   if(k==""&&!paused&&Near(b,"replayTag",140,60,.90)){field=true;k="replay";}   // etiqueta "Replay": pula mesmo se o bot começou no meio do replay
   if(field&&(k==""||k=="foot2")&&!Block(b))k="replay";
   if(k==""&&!field&&!paused&&now<introUntil)k="intro";   // apresentação antes do apito: A pula
   // "Voltar" no canto fora de partida, depois de já ter andado nos menus, é tela que o bot não conhece, não pausa:
   // sem isto ele esperava calado para sempre, sem registrar nem reiniciar.
   if(k=="pause"&&!field&&!paused&&moves>0)k="";
   if(k==""&&!field&&!paused){
    escape=EscapeNow(b,now);
    if((now-changed).TotalSeconds>=3&&(now-lastSnap).TotalSeconds>=5){
     Snap(b,"desconhecido");Log("UNKNOWN 3s (last="+previous+")");lastSnap=now;
    }
   }else{escapeRead=null;if(k!="")changed=now;if(k=="field")escapes=0;}
  }
  if(escape!=""){   // tela desconhecida: tenta sair antes de reabrir o jogo
   Log("DESCONHECIDA tentativa "+escapes+"/"+EscapeMax+": "+(escape=="X"?"OK":"Voltar"));
   next=now.AddMilliseconds(1500);
   if(mini){if(Area(target)==r)PadPress(escape);}
   else if(PadReady())PadPress(escape);
   return;
  }
  hits=last==k?hits+1:1;last=k;
  if(hits>=2)NoteProgress(k,now);
  if(k!="lost"&&StuckNow(now)){
   string where=k==""?"tela desconhecida":"tela \""+Caption(k)+"\" ("+k+")";
   StopStuck("Sem avançar","Parado há "+StuckMinutes+" min: "+where,"TRAVADO "+StuckMinutes+" min sem avançar: "+where);
   return;
  }
  if(hits<2)return;
  if(k=="lost"){
   using(var b=Frame(r))Snap(b,"conexao");
   Log("CONEXAO perdida com o eFootball: parando para reiniciar o jogo");
   connectionLost=true;
   Stop("Conexão perdida","O eFootball perdeu a conexão. No login automático o jogo é reiniciado.");
   return;
  }
  if(k==""||k=="map"){if(previous=="foot0")previous="";return;}
  if(k=="replay"&&!field)return;
  // avisos com animação e telas seguidas com o mesmo botão (Próximo no estádio e nos uniformes): repete a cada 1,5 s
  bool popup=k=="tourEarned"||k=="tourPlan"||k=="centralInfo"||k=="foot0"||k=="foot1"||k=="reward"||k=="campaign";
  bool repeating=k=="replay"||k=="intro"||popup||k=="foot2"||k.StartsWith("up")||k.StartsWith("ai");
  bool retry=k==previous&&!repeating;
  if(retry&&!RetryDue(now))return;
  // Na repetição manda o mesmo comando de antes: Choose mudaria o que já foi conferido.
  string action=retry?lastAction:k=="replay"?"X":Choose(k);
  stage.Text=Caption(k);
  if(action==""||!timer.Enabled)return;
  if(k!="replay"&&k!="intro"&&++moves>85){StopStuck("Revisar percurso","Muitos comandos sem começar partida: tela \""+Caption(k)+"\"","TRAVADO limite de navegação: "+k);return;}
  // Insistir na mesma tela (aviso com animação) não é vai e volta.
  if(k!=previous&&LoopNow(k,action)){StopStuck("Vai e volta","Indo e voltando entre as mesmas telas: \""+Caption(k)+"\"","TRAVADO vai e volta: "+k+" -> "+action+" "+(LoopMax+1)+" vezes sem partida");return;}
  if(mini){if(Area(target)!=r)return;}
  else if(StartPressed()||GetForegroundWindow()!=target||Area(target)!=r||WindowFromPoint(new Point(r.Left+640,r.Top+360))!=target)return;
  if(retry)retries++;
  lastAction=action;lastSent=now;
  Log("STATE "+k+" -> "+action+" (#"+moves+")"+(mini?" [pad]":"")+(retry?" repetido "+retries+"/"+RetryMax:""));
  int i="XADLURB".IndexOf(action);
  sent++;if(k=="replay")replays++;
  if(k=="post86"&&!retry){matches++;ThemeMatchEnded();if(extraMode)extraLeft--;NotifyMatch(Frame(r),matches);}   // "Fim de jogo": placar + foto no Telegram
  if(mini)PadPress(action);
  else{
   byte vk=new byte[]{88,65,68,37,38,39,40}[i],sc=new byte[]{45,30,32,75,72,77,80}[i];
   uint flags=i>=3?9u:8u;
   keybd_event(vk,sc,flags,UIntPtr.Zero);
   try{System.Threading.Thread.Sleep(80);}finally{keybd_event(vk,sc,flags+2,UIntPtr.Zero);}
  }
  info.Text=Game(target)+"   •   "+new[]{"X","A","D","←","↑","→","↓"}[i]+"   •   "+now.ToString("HH:mm:ss");
  previous=k;hits=0;next=now.AddMilliseconds(k=="replay"?420:k=="intro"?1000:popup?1500:750);
 }
 static string Caption(string k){
  if(k=="field")return "Partida em andamento";
  if(k=="pause")return "Pausa do jogo";
  if(k=="interval")return "Intervalo";
  if(k=="replay")return "Pular replay";
  if(k=="intro")return "Pulando apresentação";
  if(k.StartsWith("post")||k=="reward"||k=="campaign")return "Resultado e prêmios";
  if(k.StartsWith("ai"))return "Eventos contra a IA";
  if(k.StartsWith("challenge"))return "Desafio "+k.Substring(9);
  if(k.StartsWith("foot")||k=="organize")return "Preparando partida";
  if(k=="ready")return "Controles ligados";
  if(k.EndsWith("P")&&k.StartsWith("tourHub"))return "Turnê concluída";
  if(k=="coverT"||k=="tourPlan"||k=="tourEarned"||k.StartsWith("tourHub"))return "Evento de turnê";
  if(k=="coverD")return "Evento de desafio";
  return "Eventos semanais";
 }
 internal static int Run(string[] args){
  SetProcessDPIAware();Application.EnableVisualStyles();
  if(args.Length>=8&&args[0]=="guard")return Guard(args);
  if(args.Length>0&&args[0]=="telegram"){   // teste: manda uma mensagem e mostra se deu certo
   string err=null;
   try{if(TelegramConfig()==null)err="Crie o telegram.txt na pasta dados, com o token do seu bot na 1ª linha.";
    else Notify("✅ Teste do Efootball Bot BR: avisos do Telegram funcionando.").Wait();}
   catch(Exception ex){err=ex.Message;}
   MessageBox.Show(err??"Mensagem enviada. Se não chegou, veja \"TELEGRAM falha\" em logs\\evento.log.","Telegram");
   return 0;
  }
  if(args.Length>1&&args[0]=="abertura"){   // diagnóstico: classifica capturas da abertura/login em abertura-teste.txt
   var lines=new System.Collections.Generic.List<string>();
   foreach(var f in Directory.GetFiles(args[1],"*.png")){
    using(var b=new Bitmap(f)){
     if(b.Width!=1280||b.Height!=720){lines.Add(Path.GetFileName(f)+" = (tamanho "+b.Width+"x"+b.Height+")");continue;}
     var d=DailyState(b);
     if(d!=""&&(d=="top"||!MenuState(d))){lines.Add(Path.GetFileName(f)+" = diário: "+d);continue;}
     var c=ClassifyBonus(b).GetAwaiter().GetResult();
     if(c[0]==""&&System.Text.RegularExpressions.Regex.IsMatch(c[1],@"P[eê]nalti\s+(convertido|defendido|perdido)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))c[0]="diário: aviso do pênalti → OK";
     int words=System.Text.RegularExpressions.Regex.Matches(c[1],@"\p{L}{3,}").Count;
     lines.Add(Path.GetFileName(f)+" = "+(c[0]==""?(words<=3?"(pular abertura)":"(espera: texto)"):c[0])+"   | "+c[1].Replace("\n"," ").Substring(0,Math.Min(70,c[1].Length))+(d==""?"":"   [diário: "+d+"]"));
    }
   }
   File.WriteAllLines(LogFile("abertura-teste.txt"),lines);
   return 0;
  }
  if(args.Length>0&&args[0]=="periodos"){   // diagnóstico: viradas dos eventos semanais e do login diário
   var lines=new System.Collections.Generic.List<string>();
   foreach(var s in new[]{"2026-12-13 22:59","2026-12-13 23:00","2026-12-16 12:00","2026-12-17 07:59","2026-12-17 08:00","2026-12-19 10:00","2026-12-20 22:59","2026-12-20 23:00"}){
    var t=DateTime.Parse(s);
    lines.Add(s+" -> eventos desde "+EventPeriod(t).ToString("ddd dd/MM HH:mm")+" | dia do login "+GameDay(t));
   }
   File.WriteAllLines(LogFile("periodos-teste.txt"),lines);
   return 0;
  }
  if(args.Length>0&&args[0]=="contas"){   // diagnóstico: lista as contas detectadas em contas-teste.txt
   var rows=ReadSteamProfiles();rows.Add(ReadXboxProfile());
   File.WriteAllLines(LogFile("contas-teste.txt"),
    System.Linq.Enumerable.Select(rows,p=>p.Platform+" | "+p.Name+" | "+p.State+" | "+(p.Key==null?"não selecionável":"automática")+(DoneSummary(p.Key)!=null?" | "+DoneSummary(p.Key).Replace("\n"," | "):"")));
   return 0;
  }
  if(args.Length>0&&args[0]=="test")return TestScreens(args.Length>1&&args[1]=="gravar");
  if(args.Length==0 && Hud.UpdateBeforeOpen())return 0;
  Carregando.Say("Abrindo o painel…");
  try{var app=new Hud{autoStarted=args.Length>0};app.Shown+=(s,e)=>{if(args.Length==0)app.Activate();Carregando.Finish();};if(args.Length==1&&args[0]=="go")app.Shown+=(s,e)=>app.StartRun();
   if(args.Length==1&&args[0]=="desligar-teste"){app.shutdownTest=true;app.Shown+=(s,e)=>{app.shutdownBox.Checked=true;app.ShutdownIfAsked("Teste");};}
   if(args.Length==1&&args[0]=="controle-teste"){app.padDriverTest=true;app.autoStarted=false;}   // mostra o aviso do ViGEmBus sem instalar nada
   if(args.Length>=1&&args[0]=="login"){app.attachOpen=Array.IndexOf(args,"continuar")>0;app.Shown+=(s,e)=>app.AutoLogin(Array.IndexOf(args,"eventos")>0);}
   int skills;if(args.Length>=1&&args[0]=="habilidades"){int max=args.Length>1&&int.TryParse(args[1],out skills)?skills:SkillMax;app.Shown+=async(s,e)=>{await System.Threading.Tasks.Task.Delay(2500);app.StartSkills(max);};}   // "habilidades N": pega N e para
   Application.Run(app);return 0;}catch(Exception ex){Carregando.Finish();MessageBox.Show(ex.Message);return 1;}
 }
}



