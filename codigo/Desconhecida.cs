using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// Tela desconhecida: antes de reabrir o jogo, o bot tenta sair sozinho. OK só em aviso que tem apenas OK e não fala em
// gastar, contratar ou jogar; nos outros casos, Voltar. Termos, senha e afins ficam para o dono da conta.
partial class Hud {
 const int EscapeAfter=20,EscapeEvery=10,EscapeMax=10;   // segundos parado, intervalo e limite de tentativas entre partidas
 int escapes;DateTime escapeAt;Task<string> escapeRead;
 // Botão largo e azul no meio da tela (aviso do jogo): devolve quantos botões assim existem, um embaixo do outro.
 static int WideButtons(Bitmap b){
  int found=0,rows=0;
  for(int y=300;y<=640;y+=4){
   int blue=0;for(int x=460;x<=820;x+=10){var c=b.GetPixel(x,y);if(c.B>200&&c.R<90)blue++;}
   if(blue>28)rows++;else{if(rows>=6&&rows<=16)found++;rows=0;}
  }
  return found;
 }
 static bool NoClaim(string t){return Regex.IsMatch(t,@"(?i)Imposs\S*vel\s+pegar\s+item");}
 // "X" confirma (A do controle), "D" volta (B do controle), vazio = não mexe.
 static string EscapeKey(Bitmap b,string t){
  if(b.Size!=new Size(1280,720))return "";
  if(Regex.IsMatch(t,@"(?i)\btermos\b|privacidade|senha|c[oó]digo|sua idade|menor de idade|excluir|abandonar|desconectar|vincular"))return "";
  string p=RewardState(b);if(p=="got"||p=="joined")return "X";
  if(NoClaim(t)&&WideButtons(b)==1)return "X";   // "Impossível pegar item": só tem OK
  // com um botão só, vale o texto do aviso, e não o "Fechar" da tela que ficou atrás
  if(WideButtons(b)==1){var own=ReadArea(b,new Rectangle(272,130,736,470),2);if(own.Trim().Length>8)t=own;}
  bool spend=Regex.IsMatch(t,@"(?i)contratar|dispensar|comprar|compra\b|gastar|\bpagar|pagamento|\btrocar|\busar\b|\buse\b|renovar|adversári|procurando|advers[aá]rio");
  bool choice=Regex.IsMatch(t,@"(?i)cancelar|\bn[aã]o\b\s*$|voltar|fechar");
  if(!spend&&!choice&&WideButtons(b)==1)return "X";
  return "D";
 }
 // Chamado a cada leitura sem reconhecimento, fora de partida. Devolve o comando a mandar agora, ou vazio.
 string EscapeNow(Bitmap b,DateTime now){
  if(escapeRead!=null){
   if(!escapeRead.IsCompleted)return "";
   string key=escapeRead.Status==TaskStatus.RanToCompletion?escapeRead.Result:"";escapeRead=null;
   return key;
  }
  if((now-changed).TotalSeconds<EscapeAfter||now<escapeAt||escapes>=EscapeMax)return "";
  escapes++;escapeAt=now.AddSeconds(EscapeEvery);
  var copy=new Bitmap(b);
  escapeRead=Task.Run(()=>{using(copy)return EscapeKey(copy,ReadBonusText(copy).Result);});
  return "";
 }
}
