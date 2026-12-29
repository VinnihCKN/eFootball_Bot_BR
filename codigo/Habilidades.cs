using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets.Xbox360;

// Pegar habilidades: contrata em Contratos > Jogador Normal um jogador de preço 0 que não seja goleiro e usa nele
// uma ficha de habilidade ALEATÓRIA (Meu time > Jogadores > Treino de habilidade). Repete até as fichas acabarem.
// Nunca paga GP (só confirma com preço 0), nunca usa a ficha "Selecionado" e só treina o jogador que acabou de contratar.
partial class Hud {
 const int SkillMax=200;        // trava de segurança por rodada
 Button skillButton;

 // ---- Leitura das telas ----
 static string Zoom(Bitmap b,Rectangle from,int z){
  using(var big=new Bitmap(from.Width*z+80,from.Height*z+80)){
   using(var g=Graphics.FromImage(big)){g.Clear(b.GetPixel(from.X,from.Y));g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.DrawImage(b,new Rectangle(40,40,from.Width*z,from.Height*z),from,GraphicsUnit.Pixel);}
   return ReadBonusText(big).Result.Trim();
  }
 }
 // Texto curto ("Preço"): o OCR lê em uma ampliação e devolve vazio em outra, conforme o PC. Vale a primeira que bater.
 static bool Says(Bitmap b,Rectangle from,string pattern){
  foreach(int z in new[]{3,4,2,1,6,5})if(Regex.IsMatch(Zoom(b,from,z),pattern))return true;
  return false;
 }
 // Um único algarismo 0 na área: um só desenho, fino, com o meio vazio e os dois lados cheios. dark = tinta escura em fundo claro.
 static bool OnlyZero(Bitmap b,Rectangle a,bool dark){
  int l=9999,r=-1,t=9999,d=-1;
  Func<int,int,bool> ink=(x,y)=>{var c=b.GetPixel(x,y);return dark?c.R<110&&c.G<110&&c.B<110:c.R>185&&c.G>185&&c.B>185;};
  for(int y=a.Top;y<a.Bottom;y++)for(int x=a.Left;x<a.Right;x++)if(ink(x,y)){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);d=Math.Max(d,y);}
  int w=r-l+1,h=d-t+1;if(r<0||w<5||w>13||h<9||h>18)return false;
  int mid=(l+r)/2;
  for(int y=t+h*3/10;y<=t+h*7/10;y++)if(ink(mid,y)||!(ink(l,y)||ink(l+1,y))||!(ink(r,y)||ink(r-1,y)))return false;
  return ink(mid,t)||ink(mid,t+1);
 }
 // Linha branca (em foco) de uma lista: devolve o meio dela, ou -1.
 static int WhiteRow(Bitmap b,int x,int from,int to,int min){
  int run=0;
  for(int y=from;y<=to;y++){
   if(y<to&&White(b,x,y)){run++;continue;}
   if(run>=min)return y-1-run/2;
   run=0;
  }
  return -1;
 }
 static bool SkillPlus(Bitmap b){return Blue(b,716,232,756,272)>20&&Blue(b,622,166,648,192)>10;}   // 1º espaço vazio (+) e em foco
 // Número curto repetido 4 vezes lado a lado ("4" vira "4444"): em alguns PCs o OCR não lê um algarismo sozinho.
 static int RepeatedNumber(Bitmap b,Rectangle a){
  int l=9999,r=-1,t=9999,d=-1;
  for(int y=a.Top;y<a.Bottom;y++)for(int x=a.Left;x<a.Right;x++){var c=b.GetPixel(x,y);if(c.R>120&&c.G>120&&c.B>120){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);d=Math.Max(d,y);}}
  if(r<0)return -1;
  int w=r-l+1,h=d-t+1;var votes=new Dictionary<int,int>();
  using(var row=new Bitmap(4*(w+3)+8,h+8)){
   using(var g=Graphics.FromImage(row)){g.Clear(b.GetPixel(a.X,a.Y));for(int i=0;i<4;i++)g.DrawImage(b,new Rectangle(4+i*(w+3),4,w,h),new Rectangle(l,t,w,h),GraphicsUnit.Pixel);}
   for(int z=1;z<=5;z++){
    var s=Regex.Replace(Zoom(row,new Rectangle(0,0,row.Width,row.Height),z),@"\s","");int n;
    if(!Regex.IsMatch(s,@"^(\d{1,3})\1\1\1$")||!int.TryParse(s.Substring(0,s.Length/4),out n))continue;
    int v;votes.TryGetValue(n,out v);votes[n]=v+1;if(v+1>=2)return n;
   }
  }
  return -1;
 }
 // Há um número no lugar das fichas aleatórias e ele não é 0 (o 0 é visto pelo desenho, sem OCR).
 static bool SomeTokens(Bitmap b){
  var a=new Rectangle(918,42,60,30);int n=0;
  for(int y=a.Top;y<a.Bottom;y++)for(int x=a.Left;x<a.Right;x++)if(White(b,x,y))n++;
  return n>=12&&n<400&&!OnlyZero(b,a,false);
 }
 // Fichas aleatórias, a verde da direita no alto do Treino de habilidade. -1 = não deu para ler.
 static int SkillTokens(Bitmap b){
  var votes=new Dictionary<int,int>();
  if(OnlyZero(b,new Rectangle(918,42,60,30),false))return 0;
  for(int z=2;z<=5;z++){int n;var t=Regex.Replace(Zoom(b,new Rectangle(916,40,84,32),z),@"[\s.,]","");
   if(Regex.IsMatch(t,@"^\d{1,4}$")&&int.TryParse(t,out n)){int v;votes.TryGetValue(n,out v);votes[n]=v+1;if(v+1>=2)return n;}}
  return RepeatedNumber(b,new Rectangle(918,42,60,30));
 }
 static string SkillPosition(Bitmap b){   // "SA", "GO"… grande, na página do jogador
  string best="";
  for(int z=2;z<=4&&best=="";z++){var t=Regex.Replace(Zoom(b,new Rectangle(388,140,96,42),z).ToUpperInvariant(),@"[^A-Z0-9]","");if(Regex.IsMatch(t,@"^[A-Z0]{2,3}$"))best=t.Replace('0','O');}
  return best;
 }
 static string Letters(string s){
  var o=new StringBuilder();
  foreach(var c in s.Normalize(NormalizationForm.FormD))if(char.IsLetter(c)&&c<128)o.Append(char.ToLowerInvariant(c));
  return o.ToString();
 }
 // Mesmo nome, aceitando até 2 letras trocadas pelo OCR.
 static bool SameName(string a,string b){
  a=Letters(a);b=Letters(b);if(a.Length<4||b.Length<4)return false;
  var d=new int[a.Length+1,b.Length+1];
  for(int i=0;i<=a.Length;i++)d[i,0]=i;for(int j=0;j<=b.Length;j++)d[0,j]=j;
  for(int i=1;i<=a.Length;i++)for(int j=1;j<=b.Length;j++)d[i,j]=Math.Min(Math.Min(d[i-1,j],d[i,j-1])+1,d[i-1,j-1]+(a[i-1]==b[j-1]?0:1));
  return d[a.Length,b.Length]<=2;
 }
 // Explicação que o jogo mostra na primeira visita a uma tela ("Contrate um Jogador Normal"): folha clara de cima a baixo,
 // escuro dos lados e um só botão azul no pé. Só vale se o botão disser Continuar, Próximo, OK ou Fechar. B não fecha.
 static bool Tutorial(Bitmap b){
  if(b.Size!=new Size(1280,720))return false;
  Func<int,int,bool> sheet=(x,y)=>{var c=b.GetPixel(x,y);return c.R>215&&c.R<242&&Math.Abs(c.R-c.G)<8&&Math.Abs(c.G-c.B)<8;};
  foreach(int x in new[]{230,400,880,1050})foreach(int y in new[]{4,30,620,714})if(!sheet(x,y))return false;
  foreach(int x in new[]{240,1040})for(int y=640;y<710;y+=10)if(!sheet(x,y))return false;   // nenhum outro botão ao lado
  foreach(int x in new[]{215,1065})foreach(int y in new[]{4,714}){var c=b.GetPixel(x,y);if(c.R>140)return false;}
  int blue=0,all=0;
  for(int y=652;y<694;y+=4)for(int x=434;x<846;x+=6){all++;var c=b.GetPixel(x,y);if(c.B>200&&c.R<90)blue++;}
  if(blue<all*7/10)return false;
  for(int z=2;z<=4;z++)if(Regex.IsMatch(Zoom(b,new Rectangle(540,654,200,38),z),@"(?i)^\W*(continuar|pr[oó]ximo|ok|fechar)\W*$"))return true;
  return false;
 }
 // Explicação em outro formato: um botão azul no meio que diga Continuar ou Próximo, sem escolha nem gasto no texto.
 static bool TutorialStep(Bitmap b,string t){
  if(b.Size!=new Size(1280,720)||t.Contains("?")||Regex.IsMatch(t,@"(?i)cancelar|comprar|pagar|pagamento|gastar|pre[cç]o|termos|aceit|excluir|dispensar"))return false;
  int run=0;
  for(int y=300;y<=716;y+=2){
   int n=0;if(y<716)for(int x=520;x<=760;x+=8){var c=b.GetPixel(x,y);if(c.B>200&&c.R<90)n++;}
   if(n>=19){run+=2;continue;}   // 31 pontos; as letras brancas tapam alguns
   if(run>=30&&run<=70)for(int z=2;z<=4;z++)
    if(Regex.IsMatch(Zoom(b,new Rectangle(540,y-run,200,run),z),@"(?i)^\W*(continuar|pr[oó]ximo)\W*$"))return true;
   run=0;
  }
  return false;
 }
 // Tela do caminho. Vazio = desconhecida.
 static string SkillScreen(Bitmap b,string t){
  if(Tutorial(b))return "tutorial";   // antes das outras: o texto da explicação pode citar qualquer uma delas
  if(Regex.IsMatch(t,@"(?i)confirma\S*\s+de\s+pagamento"))return "pay";
  if(Regex.IsMatch(t,@"(?i)recebido:"))return "hired";
  if(Regex.IsMatch(t,@"(?i)realizar\s+sess"))return "session";
  if(Regex.IsMatch(t,@"(?i)selecione\s+o\s+item"))return "item";
  if(SkillLearned(b))return "learned";
  if(Regex.IsMatch(t,@"(?i)dispensar")&&Regex.IsMatch(t,@"(?i)treino\s+de\s+habilidade"))return "options";
  if(Regex.IsMatch(t,@"(?i)habilidades\s+adicionais")&&Regex.IsMatch(t,@"(?i)fechar|lista\s+de\s+hab"))return "training";
  if(Regex.IsMatch(t,@"(?i)valor\s+do\s+jogador")&&Regex.IsMatch(t,@"(?i)pre[cç]o")&&Regex.IsMatch(t,@"(?i)cancelar"))return "sort";
  if(Regex.IsMatch(t,@"(?i)lista\s+ordenada"))return "wait";
  // o OCR às vezes perde parte do título: valem os botões Ordenar e Filtro com os níveis dos jogadores
  if(Regex.IsMatch(t,@"(?i)rdenar")&&Regex.IsMatch(t,@"(?i)filtro")&&Regex.IsMatch(t,@"(?i)n[ií]vel\s*[1lI]\s*/"))return "market";
  if(Regex.IsMatch(t,@"(?i)personaliz")&&Regex.IsMatch(t,@"(?i)pacotes|jogador\s+normal"))return "contracts";
  if(Regex.IsMatch(t,@"(?i)plano\s+de\s+jogo")&&Regex.IsMatch(t,@"(?i)meu\s+time"))return "team";
  if(Regex.IsMatch(t,@"(?i)capacidade")&&Regex.IsMatch(t,@"(?i)jogadores\s+adicionais|n[ií]vel"))return "players";
  if(Regex.IsMatch(t,@"(?i)detalhes\s+do\s+produto")&&Regex.IsMatch(t,@"(?i)contratar"))return "offer";
  if(Regex.IsMatch(t,@"(?i)op\S*\s+de\s+jogador"))return Regex.IsMatch(t,@"(?i)pr[oó]ximo")?"next":"player";
  return TutorialStep(b,t)?"tutorial":"";
 }
 // Aviso verde da habilidade aprendida: gramado nas quatro pontas e o OK branco.
 static bool SkillLearned(Bitmap b){
  foreach(var p in new[]{new Point(160,300),new Point(1120,300),new Point(160,600),new Point(1120,600)}){
   int g=0;for(int y=-8;y<=8;y+=4)for(int x=-8;x<=8;x+=4){var c=b.GetPixel(p.X+x,p.Y+y);if(c.G>60&&c.G>c.R+15&&c.G>c.B*2)g++;}
   if(g<18)return false;
  }
  return White(b,470,576)&&White(b,810,576);
 }
 static bool PayZero(Bitmap b,bool focused){return OnlyZero(b,new Rectangle(647,384,140,28),!focused);}
 static bool PayFocus(Bitmap b){return Blue(b,450,376,830,412)>1500&&Blue(b,460,448,820,492)<600;}
 static bool SessionFocus(Bitmap b){return Blue(b,450,390,820,436)>1500&&Blue(b,460,470,820,516)<600;}
 static bool BlueLine(Bitmap b,int x0,int x1){   // borda azul fina, na vertical, de um dos cartões de "Selecione o item"
  for(int x=x0;x<=x1;x++){int n=0;for(int y=290;y<430;y+=4){var c=b.GetPixel(x,y);if(c.B>200&&c.B-c.R>80)n++;}if(n>28)return true;}
  return false;
 }
 static string ItemFocus(Bitmap b){return BlueLine(b,650,660)?"random":BlueLine(b,328,340)?"chosen":Blue(b,450,484,820,548)>1500?"cancel":"";}
 // Contratos: cartão Jogador Normal em foco. À direita dele há "Bilhetes de jogador normal", que não serve.
 static string ContractCard(Bitmap b){
  int col=TeamCard(b);if(col<0)return "";
  string t=BoxText(b,new Rectangle(col+10,180,350,310));
  return Regex.IsMatch(t,@"(?i)bilhete")?"tickets":Regex.IsMatch(t,@"(?i)jogador\s+normal")?"normal":"other";
 }
 // Cartão em foco em Meu time (68, 452 ou 836). A borda pisca e fica bem escura: basta ser contínua.
 static int TeamCard(Bitmap b){
  int best=-1,most=36;
  for(int x0=68;x0<=836;x0+=384){
   int n=0;for(int x=x0+40;x<x0+330;x+=6){int a=0;for(int y=119;y<=128;y++)a=Math.Max(a,(int)b.GetPixel(x,y).R);if(a-b.GetPixel(x,115).R>18)n++;}
   if(n>most){most=n;best=x0;}
  }
  return best;
 }
 static bool SortUp(Bitmap b){   // seta para cima: a parte larga fica no alto
  int up=0,down=0;
  for(int x=1196;x<1238;x++){for(int y=60;y<80;y++)if(White(b,x,y))up++;for(int y=81;y<101;y++)if(White(b,x,y))down++;}
  return up>down;
 }

 // Painel cinza que abre do lado direito (Ordenar, Ação).
 static bool RightPanel(Bitmap b){
  foreach(var p in new[]{new Point(668,20),new Point(668,400),new Point(668,610),new Point(1264,20),new Point(1264,400),new Point(1264,610)}){
   var c=b.GetPixel(p.X,p.Y);if(c.R<28||c.R>60||Math.Abs(c.R-c.G)>6||Math.Abs(c.G-c.B)>8)return false;
  }
  return true;
 }
 // Linha em foco do painel aberto em Jogadores: "contract" = ordem de contratação, "sort" = Ordenar, "" = outra (nunca apertar: pode ser Dispensar).
 static string ArrangeRow(Bitmap b,int row,out string read){
  read="";
  foreach(int z in new[]{3,4,2,1,6,5}){
   string t=Zoom(b,new Rectangle(696,row-16,500,32),z);if(t.Length>read.Length)read=t;
   if(Regex.IsMatch(t,@"(?i)dispensar|renovar|excluir"))return "";
   if(Regex.IsMatch(t,@"(?i)\b(ordem|data)\s+d[eao]\s+(contrat|aquisi)|^\W*(contrata[cç]|aquisi[cç])"))return "contract";
   if(Regex.IsMatch(t,@"(?i)\b[o0]rdenar\b"))return "sort";
  }
  return "";
 }

 // Tela fora do caminho: "partida" = jogo rolando (não abandona); "A …" = aviso que só se confirma; "B …" = volta.
 static string SkillWayBack(Bitmap b,string t){
  string k=Read(b);
  if(k=="field"||k=="map"||k=="interval"||Near(b,"replayTag",140,60,.90))return "partida "+k;
  if(k.StartsWith("post"))return (k=="post96"?"B ":"A ")+k;
  if(k=="start"||k=="reward"||k=="tourPlan"||k=="tourEarned"||k=="centralInfo"||k=="dailyWelcome"||k=="teamFail")return "A "+k;
  if(k!="")return "B "+k;
  string p=RewardState(b);if(p=="got"||p=="joined")return "A "+p;
  if(Regex.IsMatch(t,@"(?i)p[eê]nalti\s+(convertido|defendido|perdido)"))return "A pênalti";
  if(DailyState(b)=="penalty")return "partida pênalti do Jogo diário";
  string c=ClassifyBonus(b).Result[0];
  if(c=="start"||c=="reward"||c=="received"||c=="popup"||c=="abandoned")return "A "+c;
  if(Regex.IsMatch(t,@"(?i)pr[eê]mio\s+por\s+posi"))return "A resultado do ranking";   // sem botão na tela, B não fecha
  if(ExpiryNotice(b,t))return "A aviso de contrato que vence";
  return "B "+c;
 }

 // ---- Percurso ----
 sealed class SkillStop:Exception{public SkillStop(string m):base(m){}}
 int SkillLoop(IntPtr h,int limit,CancellationToken token){
  int learned=0,tokens=-1,lost=0,backs=0,steps=0,rights=0,downs=0,again=0,menu=0;
  string hired="",offered="",state="",seen="";bool paid=false,spent=false,done=false,turned=false;int sorts=0;
  bool arranging=false,flip=false,back=false;int arranged=0,opens=0,moves=0,lastRow=-1;var step=Xbox360Button.Down;   // ordem da lista Jogadores
  var refused=new HashSet<string>();
  var cycle=Stopwatch.StartNew();var since=Stopwatch.StartNew();
  Action<Xbox360Button,int> press=(k,ms)=>{token.ThrowIfCancellationRequested();PadHold(k,90);Thread.Sleep(ms);};
  Action<string> say=m=>{try{BeginInvoke((Action)(()=>{info.Text=m;}));}catch{}};
  while(true){
   token.ThrowIfCancellationRequested();
   if(!IsWindow(h))throw new SkillStop("O jogo foi fechado.");
   if(cycle.Elapsed.TotalMinutes>6||since.Elapsed.TotalSeconds>90||++steps>250)throw new SkillStop("Parado na tela \""+state+"\".");
   if(GetForegroundWindow()!=h){ForceForeground(h);Thread.Sleep(400);continue;}
   var r=Area(h);if(r.Size!=new Size(1280,720))throw new SkillStop("Deixe o jogo em janela de 1280 × 720.");
   using(var b=Grab(r)){
    if(LostConnection(b))throw new SkillStop("A conexão com o eFootball caiu.");
    string daily=DailyState(b);
    if(AtMenu(daily)){
     if(state!="menu"){state="menu";since.Restart();menu=0;}
     if(done){
      if(spent){learned++;Log("HABILIDADES "+learned+" feita(s), restam "+tokens+" ficha(s)");}
      done=spent=paid=false;sorts=0;arranging=back=false;arranged=opens=0;hired=offered=seen="";
      cycle.Restart();steps=0;
     }
     backs=lost=0;
     if(learned>=limit||tokens==0)return learned;
     if(++menu>20)throw new SkillStop("Não achei o ícone no menu.");
     say(hired==""?"Habilidade "+(learned+1)+" • indo para Contratos":"Habilidade "+(learned+1)+" • indo para Meu time");
     int want=hired==""?490:280,x=0;string m=ReadMenu(b);bool tile=m.StartsWith("tile")&&int.TryParse(m.Substring(4),out x);
     if(daily=="top"||daily=="banner"||daily=="home"&&!tile)press(Xbox360Button.Down,900);
     else if(tile&&Math.Abs(x-want)<=35){rights=downs=0;press(Xbox360Button.A,2500);}
     else press(daily!="first"&&(daily=="diary"||daily=="diary!"||x>want)?Xbox360Button.Left:Xbox360Button.Right,900);
     continue;
    }
    string text=ReadBonusText(b).Result,now=SkillScreen(b,text);
    if(arranging){
     if(now!="tutorial"&&now!="wait"&&RightPanel(b))now="arrange";
     else if(now=="players"||now=="player"||now=="team")arranging=false;
     else if(now!="tutorial"&&now!="wait"){   // o painel de Ação abriu diferente do esperado: guarda a tela e não aperta nada às cegas
      if(++moves<30){Thread.Sleep(400);continue;}
      lastThumb=null;Snap(b,"habilidade-ordenar");Log("HABILIDADES texto na tela: "+text);press(Xbox360Button.B,1200);
      throw new SkillStop("Não reconheci a tela para ordenar os jogadores. "+hired+" foi contratado(a) e ficou sem treinar.");
     }
    }
    if(now!=state){state=now;since.Restart();again=0;}
    if(now=="wait"){Thread.Sleep(600);continue;}
    if(now!="")lost=0;
    if(now=="tutorial"){
     if(++again>20)throw new SkillStop("Uma explicação do jogo não fechou.");
     if(again==1){Log("HABILIDADES seguindo a explicação do jogo: "+(text.Length>60?text.Substring(0,60):text));Snap(b,"habilidade-explicacao");}
     press(Xbox360Button.A,1500);continue;
    }
    if(now=="contracts"){
     if(hired!=""||done){press(Xbox360Button.B,1800);continue;}
     string on=ContractCard(b);
     if(on==""&&++again%6!=0){Thread.Sleep(250);continue;}   // a borda do foco pisca
     if(on=="normal"){rights=downs=0;press(Xbox360Button.A,2500);continue;}
     if(++rights>10)throw new SkillStop("Não achei Jogador Normal em Contratos.");
     press(on=="tickets"?Xbox360Button.Left:Xbox360Button.Right,1000);continue;
    }
    if(now=="sort"){
     int row=WhiteRow(b,1000,130,340,28);
     if(row<0){Thread.Sleep(500);continue;}
     if(!Says(b,new Rectangle(696,row-16,300,32),@"(?i)pre[cç]o")){if(++again>8)throw new SkillStop("Não achei Preço em Ordenar.");press(Xbox360Button.Down,600);continue;}
     if(sorts==2){if(!turned){turned=true;press(Xbox360Button.Y,700);continue;}}
     else if(!SortUp(b)){if(++again>8)throw new SkillStop("Não consegui ordenar pelo menor preço.");press(Xbox360Button.Y,700);continue;}
     press(Xbox360Button.A,2000);continue;
    }
    if(now=="arrange"){   // Jogadores > Ação: põe a lista em ordem de contratação
     int row=WhiteRow(b,1100,100,625,28);
     if(row<0){Thread.Sleep(400);continue;}
     string read,kind=ArrangeRow(b,row,out read);
     if(kind=="contract"){
      if(moves>=100){moves++;press(Xbox360Button.B,1500);continue;}   // já escolheu e o painel continuou aberto
      if(flip){flip=false;press(Xbox360Button.Y,800);continue;}   // já estava nessa ordem, mas ao contrário
      arranged++;Log("HABILIDADES ordenando os jogadores por \""+read+"\"");moves=100;press(Xbox360Button.A,2000);continue;
     }
     if(kind=="sort"){moves=0;lastRow=-1;step=Xbox360Button.Down;press(Xbox360Button.A,1300);continue;}
     Log("HABILIDADES opção em Ação: "+read);
     if(++moves>24){
      lastThumb=null;Snap(b,"habilidade-ordenar");Log("HABILIDADES texto na tela: "+text);press(Xbox360Button.B,1200);
      throw new SkillStop("Não achei a ordem de contratação em Jogadores. "+hired+" foi contratado(a) e ficou sem treinar.");
     }
     if(row==lastRow)step=step==Xbox360Button.Down?Xbox360Button.Up:Xbox360Button.Down;   // fim da lista: procura para o outro lado
     lastRow=row;press(step,600);continue;
    }
    if(now=="market"){
     if(hired!=""){press(Xbox360Button.B,1800);continue;}
     int row=WhiteRow(b,850,130,632,90);
     if(row<0){Thread.Sleep(500);if(++again>20)throw new SkillStop("Lista de jogadores sem foco.");continue;}
     if(!OnlyZero(b,new Rectangle(980,row-16,120,34),true)){
      if(++again<3){Thread.Sleep(500);continue;}   // pode ser a animação da linha
      // ainda no mais caro: volta em Ordenar. Na 2ª vez inverte a ordem com Y mesmo que a seta pareça certa.
      if(sorts>=3)throw new SkillStop("Não há jogador de linha com preço 0.");
      sorts++;turned=false;if(sorts>1)Log("HABILIDADES o primeiro da lista não tem preço 0: ordenando de novo");
      press(Xbox360Button.X,1500);continue;
     }
     string name=BoxText(b,new Rectangle(316,row-30,420,34)),pos=Regex.Replace(Zoom(b,new Rectangle(192,row-14,34,18),6).ToUpperInvariant(),@"[^A-Z0-9]","");
     if(pos=="GO"||pos=="G0"||refused.Contains(Letters(name))){
      if(++downs>40)throw new SkillStop("Não achei jogador de linha com preço 0.");
      press(Xbox360Button.Down,700);continue;
     }
     offered=name;say("Habilidade "+(learned+1)+" • contratando "+name);
     press(Xbox360Button.A,2200);continue;
    }
    if(now=="offer"){
     if(paid){if(++again>20)throw new SkillStop("A contratação não terminou.");Thread.Sleep(500);continue;}
     if(hired!=""){press(Xbox360Button.B,1800);continue;}
     string pos=SkillPosition(b);
     if(pos==""&&++again<4){Thread.Sleep(500);continue;}
     // goleiro, posição ilegível ou jogador que não abriu a confirmação: passa para o próximo da lista
     if(pos==""||pos=="GO"||offered==""||seen==offered){Log("HABILIDADES pulando "+offered+" ("+(pos==""?"posição não lida":pos)+")");if(offered!="")refused.Add(Letters(offered));offered=seen="";press(Xbox360Button.B,1800);continue;}
     seen=offered;press(Xbox360Button.A,1500);continue;
    }
    if(now=="pay"){
     if(paid){if(++again>20)throw new SkillStop("A confirmação não fechou.");Thread.Sleep(500);continue;}
     if(offered==""||hired!=""){press(Xbox360Button.B,1200);if(++again>8)throw new SkillStop("Uma confirmação de pagamento não fechou.");continue;}
     bool gp=Regex.IsMatch(text,@"(?i)contratar\s+este\s+jogador\s+usando\s+GP"),moeda=Regex.IsMatch(text,@"(?i)moeda");
     if(hired==""&&gp&&!moeda&&PayFocus(b)&&PayZero(b,true)){
      paid=true;Log("HABILIDADES contratando "+offered+" por 0 GP");press(Xbox360Button.A,2500);continue;
     }
     if(hired==""&&gp&&!moeda&&PayZero(b,false)){press(Xbox360Button.Up,700);if(++again>6)throw new SkillStop("O botão de contratar não ficou em foco.");continue;}
     if(++again<5){Thread.Sleep(500);continue;}   // animação de abertura
     Snap(b,"habilidade-pagamento");press(Xbox360Button.B,1200);
     throw new SkillStop("O preço na confirmação não é 0: não contratei.");
    }
    if(now=="hired"){
     if(hired==""&&paid){
      var m=Regex.Match(text,@"(?i)recebido:\s*(.+?)\s+veja\s+seu");
      hired=m.Success?m.Groups[1].Value:offered;seen="";paid=false;
      if(!SameName(hired,offered))Log("HABILIDADES nome na lista: "+offered+" • no aviso: "+hired);
     }
     press(Xbox360Button.A,1500);continue;
    }
    if(now=="next"){if(hired==""&&paid){hired=offered;paid=false;}press(Xbox360Button.A,2000);continue;}
    if(now=="team"){
     if(hired==""||done){press(Xbox360Button.B,1800);continue;}
     int col=TeamCard(b);
     if(col==452){press(Xbox360Button.A,2500);continue;}
     if(++again>15)throw new SkillStop("Não achei Jogadores em Meu time.");
     if(col<0&&again%4!=0){Thread.Sleep(250);continue;}
     press(col==836?Xbox360Button.Left:Xbox360Button.Right,900);continue;
    }
    if(now=="players"){
     if(hired==""||done){press(Xbox360Button.B,1800);continue;}
     // o contratado aparece primeiro na lista; se não for ele, não mexe em ninguém
     string card=BoxText(b,new Rectangle(240,160,340,36)),level=Zoom(b,new Rectangle(240,194,140,30),3);
     bool first=White(b,560,150)&&White(b,560,235);
     if(first&&SameName(card,hired)&&Regex.IsMatch(level,@"(?i)vel\s*[1lI]\s*/")){press(Xbox360Button.A,2300);continue;}
     if(++again<6){Thread.Sleep(500);continue;}
     if(!first&&arranged>0&&!back){back=true;press(Xbox360Button.B,1800);continue;}   // foco fora do primeiro: sai e entra de novo na lista
     // lista em outra ordem: Ação (X, o quadrado) > ordem de contratação. Na 2ª vez inverte com Y.
     if(arranged<2&&opens<5){
      opens++;arranging=true;back=false;flip=arranged>0;moves=0;lastRow=-1;step=Xbox360Button.Down;again=2;
      Log("HABILIDADES o primeiro da lista não é "+hired+" (li \""+card+"\"): ordenando por contratação");Snap(b,"habilidade-jogador");
      say("Habilidade "+(learned+1)+" • ordenando os jogadores");press(Xbox360Button.X,1500);continue;
     }
     Snap(b,"habilidade-jogador");
     throw new SkillStop("O primeiro da lista não é "+hired+" (li \""+card+" "+level+"\"): não treinei ninguém.");
    }
    if(now=="player"){
     if(hired==""||done)press(Xbox360Button.B,1800);
     else press(Xbox360Button.X,1300);
     if(++again>8)throw new SkillStop("Não consegui sair da página do jogador.");
     continue;
    }
    if(now=="options"){
     if(hired==""||done){press(Xbox360Button.B,1300);continue;}
     int row=WhiteRow(b,1100,130,560,28);
     if(row<0){if(++again>12)throw new SkillStop("Opções de jogador sem foco.");Thread.Sleep(400);continue;}
     // confere o nome da linha em foco: nesta lista também existe "Dispensar"
     if(Says(b,new Rectangle(696,row-16,300,32),@"(?i)^treino\s+de\s+habilidade")){press(Xbox360Button.A,1800);continue;}
     if(++again>12)throw new SkillStop("Não achei Treino de habilidade.");
     press(Xbox360Button.Down,500);continue;
    }
    if(now=="training"){
     if(done){int left=SkillTokens(b);if(left>=0)tokens=left;else if(SomeTokens(b))tokens=Math.Max(1,tokens);press(Xbox360Button.B,1500);if(++again>8)throw new SkillStop("O Treino de habilidade não fechou.");continue;}
     if(hired==""){press(Xbox360Button.B,1500);continue;}
     if(spent){if(++again>20)throw new SkillStop("O treino não respondeu.");Thread.Sleep(500);continue;}
     int n=SkillTokens(b);
     if(n<0&&++again<5){Thread.Sleep(500);continue;}
     if(n>=0){
      if(tokens>=0&&n!=tokens)Log("HABILIDADES fichas na tela: "+n+" • esperava "+tokens);
      tokens=n;
     }else if(SomeTokens(b)){Log("HABILIDADES há fichas, mas não li quantas");tokens=Math.Max(1,tokens);}
     if(tokens<0){lastThumb=null;Snap(b,"habilidade-fichas");Log("HABILIDADES texto na tela: "+text);}
     if(tokens<0)throw new SkillStop("Não consegui ler quantas fichas aleatórias há.");
     if(tokens==0){done=true;press(Xbox360Button.B,1500);continue;}   // nenhuma ficha: sai até o menu e avisa
     if(!SkillPlus(b)){if(++again<6){Thread.Sleep(500);continue;}throw new SkillStop(hired+" já tem habilidade adicional: não gastei a ficha.");}
     say("Habilidade "+(learned+1)+" • "+tokens+" ficha(s) • treinando "+hired);
     press(Xbox360Button.A,1300);continue;
    }
    if(now=="item"){
     if(spent||hired==""){press(Xbox360Button.B,1200);continue;}
     string f=ItemFocus(b);
     if(++again>14)throw new SkillStop("Não consegui escolher a ficha aleatória.");
     if(f=="random")press(Xbox360Button.A,1300);
     else if(f=="chosen")press(Xbox360Button.Right,600);
     else if(f=="cancel")press(Xbox360Button.Up,600);
     else Thread.Sleep(400);
     continue;
    }
    if(now=="session"){
     if(spent){if(++again>20)throw new SkillStop("O treino não respondeu.");Thread.Sleep(500);continue;}
     if(hired==""){press(Xbox360Button.B,1200);if(++again>8)throw new SkillStop("Um treino já aberto não fechou.");continue;}
     // só a ficha aleatória: qualquer outro texto cancela
     bool random=Regex.IsMatch(text,@"(?i)gastar\s+um\s+token\s+de\s+habilidade\s+aleat");
     if(random&&hired!=""&&SessionFocus(b)){spent=true;press(Xbox360Button.A,2500);continue;}
     if(++again>8){press(Xbox360Button.B,1200);throw new SkillStop("Não consegui confirmar o treino.");}
     if(random)press(Xbox360Button.Up,700);else Thread.Sleep(500);
     continue;
    }
    if(now=="learned"){
     string skill=BoxText(b,new Rectangle(280,372,720,72));
     if(spent&&!done){
      done=true;tokens=Math.Max(0,tokens-1);string who=hired;int left=tokens;var shot=new Bitmap(b);
      Log("HABILIDADES ✓ "+who+": "+skill+" (restam "+left+")");
      try{BeginInvoke((Action)(()=>{skillsGot.Add(who+": "+skill);var sending=Notify(Who()+"⚽ "+who+" pegou a habilidade "+skill+" • restam "+left,shot);}));}catch{shot.Dispose();}
     }
     press(Xbox360Button.A,1500);continue;
    }
    // Outra tela (eventos, prêmios, abertura, avisos): acha o caminho de volta ao menu inicial.
    if(++lost<3||(paid||spent)&&lost<25){Thread.Sleep(600);continue;}   // pode ser só a animação entre telas
    if(paid||spent||++backs>30){lastThumb=null;Snap(b,"habilidade-desconhecida");Log("HABILIDADES texto na tela: "+text);throw new SkillStop("Não consegui voltar ao menu inicial.");}
    lost=1;
    string way=SkillWayBack(b,text);
    // B não resolveu 3 vezes seguidas: tenta A uma vez, só se a tela não falar em gastar, contratar ou jogar
    if(backs%4==0&&way.StartsWith("B ")&&!Regex.IsMatch(text,@"(?i)contratar|comprar|gastar|trocar|moeda|\bGP\b|dispensar|usar|partida|jogar|entrar|excluir|sair|n[ií]vel"))way="A "+way.Substring(2)+"(B não fechou)";
    Log("HABILIDADES voltando ao menu: "+way+" • "+(text.Length>110?text.Substring(0,110):text));Snap(b,"habilidade-volta");
    if(way.StartsWith("partida"))throw new SkillStop("Há uma partida em andamento. Termine a partida e ative de novo.");
    say("Voltando ao menu inicial");since.Restart();
    press(way.StartsWith("A ")?Xbox360Button.A:Xbox360Button.B,1500);
   }
  }
 }

 // ---- Início pelo painel ou por "Efootball Bot BR.exe habilidades N" ----
 readonly List<string> skillsGot=new List<string>();
 void BuildSkillButton(){
  run.Width=184;Round(run,12);
  skillButton=Btn("Habilidades\navulsas",534,56,edge,Color.White);
  skillButton.SetBounds(776,534,104,56);Round(skillButton,12);skillButton.Font=new Font("Segoe UI",9,FontStyle.Bold);
  skillButton.Click+=(s,e)=>{
   if(running||bonusBusy)return;
   if(MessageBox.Show(this,"Vai contratar jogadores normais de preço 0 (nunca goleiro) e gastar as fichas de habilidade aleatória da conta aberta, uma por jogador, até acabarem.\n\nDeixe o jogo aberto no menu inicial. Começar?","Pegar habilidades",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)StartSkills(SkillMax);
  };
 }
 // Chave "Pegar habilidades": sozinha, entra em cada conta só para isso; com as outras, é a última. Sempre abre desmarcada, porque gasta fichas.
 CheckBox skillBox;
 void BuildSkillOption(Control parent,int y){
  skillBox=TaskOption(parent,"Pegar habilidades",y,false);
  skillBox.CheckedChanged+=(s,e)=>UpdateRunButton();
  new ToolTip().SetToolTip(skillBox,"Em cada conta marcada, contrata jogadores de preço 0 e usa as fichas de habilidade aleatória até acabarem");
 }
 // Contas já conferidas até o fim hoje (habilidades.txt: "chave|dia"; o dia vira às 23h, como no login).
 static string SkillDoneFile{get{return DataFile("habilidades.txt");}}
 static string SkillDay{get{return DateTime.Now.AddHours(1).ToString("yyyy-MM-dd");}}
 static bool SkillsDoneToday(string key){
  try{return key!=null&&File.Exists(SkillDoneFile)&&Array.IndexOf(File.ReadAllLines(SkillDoneFile),key+"|"+SkillDay)>=0;}catch{return false;}
 }
 static void MarkSkillsDone(string key){
  try{
   var keep=new List<string>();
   if(File.Exists(SkillDoneFile))foreach(var l in File.ReadAllLines(SkillDoneFile))if(l.EndsWith("|"+SkillDay)&&l!=key+"|"+SkillDay)keep.Add(l);
   keep.Add(key+"|"+SkillDay);File.WriteAllLines(SkillDoneFile,keep.ToArray());
  }catch{}
 }
 // Dentro da fila de contas. Erro aqui não perde o login nem os eventos.
 async Task SkillsSafely(Process game,Profile profile,CancellationToken token){
  skillsGot.Clear();bonusInfo.Text=profile.Name+" • Pegando habilidades";stage.Text="Pegar habilidades";
  Log("HABILIDADES ▶ "+profile.Name);
  string end;
  try{
   if(!PadReady())throw new SkillStop("Controle virtual indisponível.");
   game.Refresh();var h=game.MainWindowHandle;PanelBehind(h);
   int n=await Task.Run(()=>SkillLoop(h,SkillMax,token));
   MarkSkillsDone(profile.Key);
   end=n==0?"Não tem habilidade disponível para colocar.":n+" habilidade(s) pega(s).";
  }catch(OperationCanceledException){throw;}
  catch(Exception ex){end="Parou: "+(ex.InnerException??ex).Message+" Habilidades pegas: "+skillsGot.Count+".";}
  finally{LeavePad();}
  report.Skills=end;
  Log("HABILIDADES ■ "+profile.Name+": "+end);
  Notify(Who()+"🏁 Pegar habilidades: "+end+(skillsGot.Count>0?"\n"+string.Join("\n",skillsGot):""));
 }
 // fromRun: iniciado pelo Ativar (sozinho ou depois dos eventos), então vale o "Desligar o PC ao concluir tudo".
 async void StartSkills(int limit,bool fromRun=false){
  if(running||bonusBusy)return;
  IntPtr h=IntPtr.Zero;string key="";
  foreach(var name in new[]{"eFootball","PesConsole-Shipping_console_wgd_Master"})
   foreach(var p in Process.GetProcessesByName(name))using(p){
    if(p.MainWindowHandle==IntPtr.Zero)continue;
    if(h!=IntPtr.Zero){stage.Text="Dois jogos abertos";info.Text="Deixe apenas um jogo aberto.";return;}
    h=p.MainWindowHandle;key=Edition(name);
   }
  if(h==IntPtr.Zero){stage.Text="Jogo fechado";info.Text="Abra o eFootball no menu inicial e tente de novo.";return;}
  bonusBusy=true;bonusCancel=new CancellationTokenSource();var token=bonusCancel.Token;
  var active=currentProfiles.Find(x=>x.Active&&(x.Platform=="XBOX")==(key=="Xbox"));
  notifyAccount=active==null?"":active.Name;skillsGot.Clear();
  UpdateRunButton();stage.Text="Pegar habilidades";info.Text="Começando…";status.Text="●  Habilidades";status.ForeColor=mint;
  Log("HABILIDADES ▶ início"+(limit<SkillMax?" (limite "+limit+")":""));
  string end;bool cancelled=false;
  try{
   if(!PadReady())throw new SkillStop("Controle virtual indisponível.");
   PanelBehind(h);
   int n=await Task.Run(()=>SkillLoop(h,limit,token));
   end=n==0?"Não tem habilidade disponível para colocar.":n+" habilidade(s) pega(s).";
  }catch(OperationCanceledException){cancelled=true;end="Cancelado. Habilidades pegas: "+skillsGot.Count+".";}
  catch(SkillStop ex){end=ex.Message+" Habilidades pegas: "+skillsGot.Count+".";}
  catch(Exception ex){end="Erro: "+(ex.InnerException??ex).Message;}
  LeavePad();
  Log("HABILIDADES ■ "+end);
  var last=Notify(Who()+"🏁 Pegar habilidades: "+end+(skillsGot.Count>0?"\n"+string.Join("\n",skillsGot):""));
  bonusBusy=false;bonusCancel.Dispose();bonusCancel=null;notifyAccount="";
  status.Text="●  Parado";status.ForeColor=dim;stage.Text="Habilidades encerrado";info.Text=end;UpdateRunButton();
  if(fromRun&&!cancelled)ShutdownIfAsked("Pegar habilidades");
 }
}
