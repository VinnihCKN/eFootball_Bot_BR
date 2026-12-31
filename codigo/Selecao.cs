using System;
using System.Drawing;

// Eventos que pedem uma seleção (ex.: Legend: Elite Nations): região → categoria → lista de seleções.
// O bot procura o Brasil na América do Sul; se não achar, a França na Europa; sem nenhuma das duas, fica com a primeira.
partial class Hud {
 static readonly string[] Nations={"Brasil","Franca"};   // imagens\bandeira….png, na ordem de preferência
 static readonly int[] NationRegion={1,0};               // posição da região na tela: 0 Europa, 1 América do Sul
 int nationTry;bool nationMode,nationBack;
 void NationReset(){nationTry=0;nationMode=nationBack=false;}

 // Grade de 4 colunas: 3 linhas inteiras e o começo da quarta.
 static int TileX(int c){return 116+128*c;}
 static int TileY(int r){return 284+128*r;}
 static bool Dark(Bitmap b,int x,int y){var c=b.GetPixel(x,y);return Math.Abs(c.R-40)<5&&Math.Abs(c.G-40)<5&&Math.Abs(c.B-45)<5;}
 static bool TileAt(Bitmap b,int c,int r){return r<3&&(White(b,TileX(c),TileY(r)-50)||Dark(b,TileX(c),TileY(r)-50));}
 // Quadro em foco (fundo branco): linha*4+coluna, ou -1.
 static int TileFocus(Bitmap b){
  for(int r=0;r<3;r++)for(int c=0;c<4;c++)if(White(b,TileX(c),TileY(r)-50)&&White(b,TileX(c)-50,TileY(r)))return r*4+c;
  return -1;
 }
 // Bandeira grande ao lado do nome: moldura cinza-clara. Os escudos dos clubes não têm moldura.
 static bool FlagTitle(Bitmap b){
  foreach(var p in new[]{new Point(66,100),new Point(165,100),new Point(100,66),new Point(100,134),new Point(66,66),new Point(165,66)}){
   var c=b.GetPixel(p.X,p.Y);if(Math.Abs(c.R-222)>6||Math.Abs(c.G-222)>6||Math.Abs(c.B-222)>6)return false;
  }
  return true;
 }
 // Compara as cores em 9×6 pontos da bandeira, em qualquer tamanho. 0 = igual.
 static double FlagDiff(Bitmap b,Rectangle at,Bitmap model){
  double sum=0;
  for(int j=0;j<6;j++)for(int i=0;i<9;i++){
   double u=.08+.84*(i+.5)/9,v=.10+.80*(j+.5)/6;
   var p=Spot(b,at.X+u*at.Width,at.Y+v*at.Height);var q=Spot(model,u*model.Width,v*model.Height);
   for(int n=0;n<3;n++)sum+=Math.Abs(p[n]-q[n]);
  }
  return sum/(54*3);
 }
 static double[] Spot(Bitmap b,double x,double y){
  var s=new double[3];
  for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){var c=b.GetPixel((int)x+i,(int)y+j);s[0]+=c.R/9.0;s[1]+=c.G/9.0;s[2]+=c.B/9.0;}
  return s;
 }
 static bool IsFlag(Bitmap b,Rectangle at,int n){return FlagDiff(b,at,PieceRef("bandeira"+Nations[n]))<FlagLimit;}
 const double FlagLimit=16;
 static readonly Rectangle TitleFlag=new Rectangle(64,64,104,72);
 // Passo até a seleção n na lista: X escolhe, L/R/U/B anda, D não está na lista (nem mais abaixo).
 static char NationStep(Bitmap b,int n,int focus){
  if(IsFlag(b,TitleFlag,n))return 'X';
  int fr=focus/4,fc=focus%4;
  for(int r=0;r<3;r++)for(int c=0;c<4;c++){
   if(r*4+c==focus||!TileAt(b,c,r))continue;
   if(!IsFlag(b,new Rectangle(TileX(c)-36,TileY(r)-25,72,50),n))continue;
   return r>fr?'B':r<fr?'U':c>fc?'R':'L';
  }
  bool more=Dark(b,TileX(0),626);   // a quarta linha aparece cortada embaixo: ainda há seleções
  return more||TileAt(b,0,fr+1)?'B':'D';
 }
 // "teamList" para clubes. Seleções: + passo do Brasil e da França + marca da bandeira em foco, para o bot
 // perceber que andou mesmo quando a lista rola e o foco fica no mesmo lugar.
 static string NationList(Bitmap b){
  if(!FlagTitle(b))return "teamList";
  int focus=TileFocus(b);if(focus<0)return "";
  int mark=17;
  for(int i=0;i<9;i++){var s=Spot(b,72+i*11,72+(i*5%7)*8);mark=mark*31+(int)s[0]/12*400+(int)s[1]/12*20+(int)s[2]/12;}
  return "teamList"+NationStep(b,0,focus)+NationStep(b,1,focus)+(mark&0xffff).ToString("x4");
 }
 // Escolha nas três telas. Sem ter passado pela região (lista de clubes), confirma o que está em foco.
 string NationChoose(string k){
  if(k.StartsWith("teamRegion")){
   nationMode=true;nationBack=false;
   if(nationTry>=Nations.Length)return "X";
   int at=k[10]-'0',want=NationRegion[nationTry];
   if(at==want)return "X";
   return at>=4?"U":at<want?"R":"L";
  }
  if(k=="teamGroup")return nationBack?"D":"X";
  if(k.Length<10||!nationMode)return "X";
  if(nationTry>=Nations.Length)return "X";
  char step=k[8+nationTry];
  if(step=='X')Log("SELECAO escolhida: "+(nationTry==0?"Brasil":"França"));
  if(step!='D')return step.ToString();
  Log("SELECAO "+(nationTry==0?"Brasil":"França")+" não está na lista");
  nationTry++;nationBack=true;return "D";
 }
}
