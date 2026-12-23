using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

// Avisos no Telegram: partida concluída (com placar e foto do "Fim de jogo"), evento concluído,
// todos os eventos da conta feitos, conexão perdida, erro na conta e fim da fila.
// Configuração em telegram.txt (só neste PC, fora do Git):
//   linha 1: token do seu bot (crie com o @BotFather no Telegram)
//   linha 2: chat id (opcional: mande /start para o seu bot e ele é preenchido sozinho no primeiro aviso)
// Teste: "eFootball Bot.exe" telegram
partial class Hud {
 static string TelegramFile{get{return Path.Combine(Application.StartupPath,"telegram.txt");}}
 static readonly object telegramLock=new object();
 string notifyAccount="";   // conta em jogo na fila de login (vazio no modo manual)
 string playingKey;         // chave dessa conta, para destacar no painel do navegador

 static string[] TelegramConfig(){
  if(!File.Exists(TelegramFile))return null;
  var lines=File.ReadAllLines(TelegramFile);
  string token=lines.Length>0?lines[0].Trim():"",chat=lines.Length>1?lines[1].Trim():"";
  if(!Regex.IsMatch(token,@"^\d+:[\w-]{20,}$"))return null;
  if(chat==""){
   chat=FindTelegramChat(token);
   if(chat=="")throw new InvalidOperationException("chat id não encontrado: mande /start para o seu bot no Telegram");
   File.WriteAllLines(TelegramFile,new[]{token,chat});
  }
  return new[]{token,chat};
 }
 // Último chat que mandou mensagem para o bot (o /start que você enviou).
 static string FindTelegramChat(string token){
  using(var web=new WebClient()){
   var json=Encoding.UTF8.GetString(web.DownloadData("https://api.telegram.org/bot"+token+"/getUpdates"));
   var m=Regex.Matches(json,@"""chat"":\{""id"":(-?\d+)");
   return m.Count>0?m[m.Count-1].Groups[1].Value:"";
  }
 }
 static void LogFromAnyThread(string msg){
  try{if(self!=null&&self.IsHandleCreated&&self.InvokeRequired){self.BeginInvoke((Action)(()=>Log(msg)));return;}}catch{}
  Log(msg);
 }
 // Envia em segundo plano: nunca trava nem para o bot. A foto (se houver) passa a ser desta função.
 static Task Notify(string text,Bitmap photo=null){
  return Task.Run(()=>{
   try{
    lock(telegramLock){
     var cfg=TelegramConfig();if(cfg==null)return;
     ServicePointManager.SecurityProtocol|=(SecurityProtocolType)3072;   // TLS 1.2
     using(var web=new WebClient()){
      string url="https://api.telegram.org/bot"+cfg[0]+"/";
      if(photo==null){
       web.Headers[HttpRequestHeader.ContentType]="application/x-www-form-urlencoded";
       web.UploadData(url+"sendMessage",Encoding.ASCII.GetBytes("chat_id="+Uri.EscapeDataString(cfg[1])+"&text="+Uri.EscapeDataString(text)));
      }else using(var ms=new MemoryStream()){
       string boundary="----efbot"+DateTime.Now.Ticks.ToString("x");
       Action<string> w=s=>{var bytes=Encoding.UTF8.GetBytes(s);ms.Write(bytes,0,bytes.Length);};
       w("--"+boundary+"\r\nContent-Disposition: form-data; name=\"chat_id\"\r\n\r\n"+cfg[1]+"\r\n");
       w("--"+boundary+"\r\nContent-Disposition: form-data; name=\"caption\"\r\n\r\n"+text+"\r\n");
       w("--"+boundary+"\r\nContent-Disposition: form-data; name=\"photo\"; filename=\"placar.jpg\"\r\nContent-Type: image/jpeg\r\n\r\n");
       photo.Save(ms,ImageFormat.Jpeg);
       w("\r\n--"+boundary+"--\r\n");
       web.Headers[HttpRequestHeader.ContentType]="multipart/form-data; boundary="+boundary;
       web.UploadData(url+"sendPhoto",ms.ToArray());
      }
     }
    }
   }catch(Exception ex){LogFromAnyThread("TELEGRAM falha: "+ex.Message);}
   finally{if(photo!=null)photo.Dispose();}
  });
 }
 // "Evento concluído" só se o bot jogou alguma partida desde o último aviso: passar por um
 // evento que já estava feito (ao procurar o próximo) não gera mensagem.
 int eventNoticeAt=-1;
 bool EventFinishedNow(){
  if(matches==0||matches==eventNoticeAt)return false;
  eventNoticeAt=matches;return true;
 }
 string Who(){return notifyAccount!=""?"["+notifyAccount+"] ":"";}
 // Placar no texto da tela "Fim de jogo" (OCR do Windows), ex.: "2 - 1".
 static string ScoreText(string ocr){
  var m=Regex.Match(ocr,@"(?<!\d)(\d{1,2})\s*[-–—:x]\s*(\d{1,2})(?!\d)");
  return m.Success?m.Groups[1].Value+" x "+m.Groups[2].Value:"";
 }
 // Chamado na tela "Fim de jogo": lê o placar e manda com a foto da tela.
 async void NotifyMatch(Bitmap shot,int number){
  string score="";
  try{score=ScoreText(await ReadBonusText(shot));}catch{}
  Notify(Who()+"⚽ Partida concluída"+(score!=""?" • Placar: "+score:"")+" • "+number+"ª partida nesta rodada",shot);
 }
}
