using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

// Resumo por conta no fim da fila (Telegram e resumo.txt) e leitura do jogador que saiu em cada box.
partial class Hud {
 class Report{
  public string Name="",Events="",Error="",Selected="",Skills="";
  public int GP,Coins,Wins,Boxes;public bool Skipped,Done;
  public List<string> Good=new List<string>(),Common=new List<string>();
 }
 readonly List<Report> reports=new List<Report>();
 Report report=new Report();   // conta em jogo
 static string ResumoFile{get{return DataFile("resumo.txt");}}

 void StartReport(string name){report=new Report{Name=name};reports.Add(report);}
 // Soma o texto " • +65.100 GP • +20 moedas" de cada coleta.
 static void AddGain(Report r,string gain){
  foreach(Match m in Regex.Matches(gain??"",@"\+([\d.]+) (GP|moedas)")){
   int n;if(!int.TryParse(m.Groups[1].Value.Replace(".",""),out n))continue;
   if(m.Groups[2].Value=="GP")r.GP+=n;else r.Coins+=n;
  }
 }
 static string ReportText(Report r,bool full){
  var br=new System.Globalization.CultureInfo("pt-BR");var s=new StringBuilder();
  s.Append(r.Error!=""?"❌ ":r.Done||r.Skipped?"✅ ":"⏹ ").Append(r.Name);
  if(r.Skipped)return s.Append(": já estava em dia").ToString();
  if(r.Error!="")s.Append("\n   • Erro: ").Append(r.Error);
  else if(!r.Done)s.Append("\n   • Não terminou");
  if(r.Events!="")s.Append("\n   • Eventos: ").Append(r.Events);
  if(r.Wins>0)s.Append("\n   • Primeiro Campo: ").Append(r.Wins).Append(r.Wins==1?" vitória":" vitórias");
  if(r.GP>0||r.Coins>0)s.Append("\n   • Entrou: ").Append(r.GP>0?"+"+r.GP.ToString("N0",br)+" GP":"").Append(r.GP>0&&r.Coins>0?" e ":"").Append(r.Coins>0?"+"+r.Coins.ToString("N0",br)+" moedas":"");
  if(r.Boxes>0)s.Append("\n   • Boxes grátis: ").Append(r.Boxes);
  if(r.Skills!="")s.Append("\n   • Habilidades: ").Append(r.Skills);
  if(r.Good.Count>0)s.Append("\n   • ⭐ Veio: ").Append(string.Join(", ",r.Good));
  if(full&&r.Common.Count>0)s.Append("\n   • Comuns: ").Append(string.Join(", ",r.Common));
  if(r.Selected!="")s.Append("\n   • Para você escolher: contrato selecionado ").Append(r.Selected);
  if(r.Error==""&&r.Done&&r.GP+r.Coins+r.Wins+r.Boxes==0&&r.Events==""&&r.Skills=="")s.Append("\n   • Nada novo para recolher");
  return s.ToString();
 }
 static string Summary(IEnumerable<Report> list,bool full){return string.Join("\n",list.Select(r=>ReportText(r,full)));}
 // Fim da fila: guarda no PC e manda uma mensagem só (o Telegram aceita até 4096 letras).
 void SendSummary(string head){
  if(reports.Count==0){Notify(head);return;}
  try{File.WriteAllText(ResumoFile,DateTime.Now.ToString("dd/MM/yyyy HH:mm")+"\r\n"+Summary(reports,true).Replace("\n","\r\n")+"\r\n",new UTF8Encoding(true));}
  catch(Exception ex){Log("RESUMO não gravou: "+ex.Message);}
  string text=head+"\n\n"+Summary(reports,false);
  Notify(text.Length>3900?text.Substring(0,3900)+"…":text);
 }

 // ---- Jogador que saiu na box (tela com "Tipo de carta") ----
 class Drawn{public string Name="",Type="",Pos="";public int Rating;public bool Covered;
  public bool Good{get{return Rating>=90||Type!=""&&!Regex.IsMatch(Type,@"(?i)^\W*norma");}}
  public string Text{get{return Name+(Rating>0?" "+Rating:"")+(Good&&Type!=""?" ("+Type+")":"");}}}
 static bool CardScreen(string text){return Regex.IsMatch(text,@"(?i)tipo de carta")&&Regex.IsMatch(text,@"(?i)pr[oó]ximo|opç\S*\s+de\s+jogador");}
 static string ReadArea(Bitmap b,Rectangle from,int zoom){
  using(var big=new Bitmap(from.Width*zoom+80,from.Height*zoom+80)){
   using(var g=Graphics.FromImage(big)){g.Clear(Color.Black);g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.DrawImage(b,new Rectangle(40,40,from.Width*zoom,from.Height*zoom),from,GraphicsUnit.Pixel);}
   return ReadBonusText(big).Result;
  }
 }
 // Chamar fora da linha da janela (o OCR espera o resultado).
 static Drawn ReadCard(Bitmap b){
  var c=new Drawn();
  c.Type=BoxText(b,new Rectangle(50,300,200,42)).Trim();
  // O aviso dourado "Progresso em objetivos" cobre o nome grande por alguns segundos: usa o nome do cartão.
  string big=BoxText(b,new Rectangle(290,50,560,54)).Trim();
  c.Covered=big==""||Regex.IsMatch(big,@"(?i)contrato|objetivo|progresso|conquist|\d");
  c.Name=c.Covered?BoxText(b,new Rectangle(50,205,170,40)).Trim():big;
  if(c.Name=="")c.Name="Jogador";
  // A nota é lida em vários recortes e vence a que mais se repete.
  var votes=new List<int>();var parts=new List<string>();
  if(!c.Covered){
   var n=new Rectangle(298,140,64,46);var l=new Rectangle(296,136,180,54);
   parts.Add(ReadArea(b,n,2));parts.Add(ReadArea(b,n,3));parts.Add(ReadArea(b,l,1));parts.Add(ReadArea(b,l,3));
  }
  var m=new Rectangle(62,54,48,30);parts.Add(ReadArea(b,m,2));parts.Add(ReadArea(b,m,3));parts.Add(BoxText(b,new Rectangle(55,44,70,64)));
  foreach(var p in parts){var x=Regex.Match(p,@"(?<!\d)(1[01]\d|[4-9]\d)(?!\d)");if(x.Success)votes.Add(int.Parse(x.Value));}
  if(votes.Count>0)c.Rating=votes.GroupBy(v=>v).OrderByDescending(g=>g.Count()).First().Key;
  return c;
 }
 void NoteCard(Drawn c,Bitmap shot){
  if(c.Good)report.Good.Add(c.Text);else report.Common.Add(c.Text);
  Log("BOXES "+(c.Good?"⭐ ":"")+"veio "+c.Text);
  if(c.Good)Notify(Who()+"⭐ Veio jogador bom na box grátis: "+c.Text,shot);else shot.Dispose();
 }

 // ---- Prêmio na janela "Recebeu tudo" (uma linha por item; a carta só aparece quando é um jogador) ----
 class Prize{public string Items="";public int Rating;public bool Good{get{return Rating>=90;}}}
 static Prize ReadPrize(Bitmap b){
  var p=new Prize();
  p.Items=Regex.Replace(ReadArea(b,new Rectangle(280,375,720,95),2),@"\s+"," ").Trim();
  if(Regex.IsMatch(p.Items,@"(?i)\b(GP|moedas?|contratos?|pontos?|programa|treino|EXP)\b"))return p;
  var at=new Rectangle(552,188,56,48);
  var votes=new List<int>();
  for(int z=1;z<=4;z++){var x=Regex.Match(ReadArea(b,at,z),@"(?<!\d)(1[01]\d|[4-9]\d)(?!\d)");if(x.Success)votes.Add(int.Parse(x.Value));}
  if(votes.Count>0){var g=votes.GroupBy(v=>v).OrderByDescending(q=>q.Count()).First();if(g.Count()>1)p.Rating=g.Key;}
  return p;
 }
 void NotePrize(Prize p,Bitmap shot){
  Log("PREMIOS "+report.Name+": veio "+(p.Items==""?"(não li)":p.Items)+(p.Rating>0?" nota "+p.Rating:""));
  if(!p.Good){shot.Dispose();return;}
  string who=Regex.Replace(p.Items,@"\s*[×xX]\s*\d+$","")+" "+p.Rating;
  report.Good.Add(who+" (prêmio)");Notify(Who()+"⭐ Veio jogador bom nos prêmios: "+who,shot);
 }

 // ---- Contratos selecionados guardados (estrelas 5, 4 e 3 no alto de Contratos) ----
 // -1 = não deu para ver; 0 = zero; 1 = tem algum.
 static int HasTickets(Bitmap b,int x0){
  int l=9999,r=-1,t=9999,d=-1;
  for(int y=46;y<68;y++)for(int x=x0;x<x0+36;x++){var c=b.GetPixel(x,y);if(c.R>170&&c.G>170&&c.B>170){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);d=Math.Max(d,y);}}
  int w=r-l+1,h=d-t+1;if(r<0||h<9||h>20)return -1;
  if(w>13)return 1;   // dois algarismos
  int mid=(l+r)/2,hollow=0,sides=0,rows=0;
  for(int y=t+h*3/10;y<=t+h*7/10;y++){rows++;
   if(b.GetPixel(mid,y).R<110)hollow++;
   if(Math.Max(b.GetPixel(l,y).R,b.GetPixel(l+1,y).R)>110&&Math.Max(b.GetPixel(r,y).R,b.GetPixel(r-1,y).R)>110)sides++;}
  return hollow==rows&&sides==rows?0:1;
 }
 static string SelectedTickets(Bitmap b){
  var s=new List<string>();int[] at={984,1078,1172};
  for(int i=0;i<3;i++)if(HasTickets(b,at[i])==1)s.Add((5-i)+"★");
  return string.Join(", ",s);
 }
}
