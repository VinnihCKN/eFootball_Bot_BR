using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// Acesso pelo celular / outro PC: página para ver o status, a tela do jogo e ativar/desativar a coleta.
// Sem senha: só aceita o próprio PC, a rede local (10.x, 172.16-31.x, 192.168.x) e o Tailscale (100.64.0.0/10).
// Internet aberta é recusada. Ações exigem o cabeçalho X-Bot (sites de fora não conseguem mandar).
partial class Hud {
 const int RemotePort=8777;
 TcpListener remote;

 static bool AllowedPeer(IPAddress ip){
  if(IPAddress.IsLoopback(ip))return true;
  if(ip.IsIPv4MappedToIPv6)ip=ip.MapToIPv4();
  if(ip.AddressFamily!=AddressFamily.InterNetwork)return false;
  var b=ip.GetAddressBytes();
  if(b[0]==100&&(b[1]&0xC0)==64)return true;   // Tailscale
  return b[0]==10||(b[0]==172&&b[1]>=16&&b[1]<=31)||(b[0]==192&&b[1]==168);   // rede local
 }
 // Endereços deste PC na rede local e no Tailscale (aparecem no registro).
 static List<string> LocalAddresses(){
  // Só a placa ligada ao roteador (tem gateway) e o Tailscale (100.x); placas virtuais ficam de fora.
  var list=new List<string>();
  try{
   foreach(var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()){
    if(ni.OperationalStatus!=System.Net.NetworkInformation.OperationalStatus.Up)continue;
    var props=ni.GetIPProperties();
    bool routed=props.GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork&&!g.Address.Equals(IPAddress.Any));
    foreach(var a in props.UnicastAddresses){
     if(a.Address.AddressFamily!=AddressFamily.InterNetwork||IPAddress.IsLoopback(a.Address)||!AllowedPeer(a.Address))continue;
     bool tailscale=a.Address.GetAddressBytes()[0]==100;
     if(routed||tailscale)list.Add(a.Address.ToString());
    }
   }
  }catch{}
  if(list.Count==0)list.Add("127.0.0.1");
  return list;
 }
 // A porta do painel não pode passar para programas abertos pelo bot (ex.: a Steam reiniciada na
 // troca de conta): senão a Steam fica com a porta e, ao reabrir o bot, o painel não sobe.
 [System.Runtime.InteropServices.DllImport("kernel32.dll")]static extern bool SetHandleInformation(IntPtr h,uint mask,uint flags);
 static void NoInherit(Socket s){try{SetHandleInformation(s.Handle,1,0);}catch{}}
 System.Windows.Forms.Timer remoteRetry;
 void StartRemote(){
  try{
   remote=new TcpListener(IPAddress.Any,RemotePort);
   remote.Start();
   NoInherit(remote.Server);
  }catch(Exception ex){
   remote=null;
   // Porta ocupada (ex.: por uma Steam aberta pela versão anterior do bot): tenta de novo a cada 30 s.
   if(remoteRetry==null){
    Log("REMOTO porta "+RemotePort+" indisponível: "+ex.Message+" • tentando de novo a cada 30 s");
    remoteRetry=new System.Windows.Forms.Timer{Interval=30000};
    remoteRetry.Tick+=(s,e)=>{if(remote!=null||remoteClosing){remoteRetry.Stop();return;}StartRemote();};
    remoteRetry.Start();
   }
   return;
  }
  if(remoteRetry!=null){remoteRetry.Stop();Log("REMOTO porta "+RemotePort+" liberada: painel no ar");}
  var listener=remote;
  FormClosed+=(s,e)=>{remoteClosing=true;listener.Stop();};
  var t=new Thread(()=>RemoteLoop(listener)){IsBackground=true,Name="remoto"};
  t.Start();
  Log("REMOTO "+string.Join("  ",LocalAddresses().Select(a=>a+":"+RemotePort)));
 }
 volatile bool remoteClosing;
 void RemoteLoop(TcpListener listener){
  int failures=0;
  try{
   while(!remoteClosing){
    TcpClient c;
    try{c=listener.AcceptTcpClient();NoInherit(c.Client);}
    catch(SocketException ex){
     if(remoteClosing)break;
     if(failures++==0)Log("REMOTO falha de conexão "+ex.SocketErrorCode+"; tentando novamente");
     Thread.Sleep(250);
     continue;
    }
    if(failures>0){Log("REMOTO atendimento retomado");failures=0;}
    ThreadPool.QueueUserWorkItem(_=>{using(c){try{ServeRemote(c);}catch(IOException){}catch(SocketException){}catch(Exception ex){Log("REMOTO pedido: "+ex.GetType().Name);}}});
   }
  }catch(Exception ex){
   if(!remoteClosing)Log("REMOTO interrompido: "+ex.Message);
  }finally{listener.Stop();}
 }

 // HTTP mínimo: GET /  GET /status  GET /tela.jpg  POST /acao?...
 void ServeRemote(TcpClient c){
  c.ReceiveTimeout=c.SendTimeout=8000;
  var peer=((IPEndPoint)c.Client.RemoteEndPoint).Address;
  var s=c.GetStream();
  if(!AllowedPeer(peer)){Reply(s,"403 Forbidden","text/plain","Acesso só pela rede local ou Tailscale.");return;}
  var reader=new StreamReader(s,Encoding.ASCII);
  var first=reader.ReadLine();if(first==null)return;
  bool fromPage=false;string line;
  while(!string.IsNullOrEmpty(line=reader.ReadLine()))
   if(line.StartsWith("X-Bot:",StringComparison.OrdinalIgnoreCase))fromPage=true;
  var parts=first.Split(' ');if(parts.Length<2)return;
  string method=parts[0],url=parts[1],path=url,query="";
  int q=url.IndexOf('?');if(q>=0){path=url.Substring(0,q);query=url.Substring(q+1);}
  var args=ParseQuery(query);
  if(method=="GET"&&path=="/"){Reply(s,"200 OK","text/html; charset=utf-8",MobilePage.Value,"Cache-Control: no-store\r\n");return;}
  if(method=="GET"&&(path=="/logo.png"||path=="/estadio.jpg")){
   bool logo=path=="/logo.png";
   try{
    var bytes=logo?MobileLogo.Value:MobileArena.Value;
    Reply(s,"200 OK",logo?"image/png":"image/jpeg",bytes,"Cache-Control: private, max-age=86400\r\n");
   }catch(FileNotFoundException){Reply(s,"404 Not Found","text/plain","");}
   return;
  }
  if(method=="GET"&&path=="/status"){Reply(s,"200 OK","application/json; charset=utf-8",OnUi(()=>RemoteStatus()),"Cache-Control: no-store\r\n");return;}
  if(method=="GET"&&path=="/previa"){StreamPreview(c,s);return;}
  if(method=="GET"&&path=="/tela.jpg"){
   var jpg=GameJpeg();
   if(jpg==null){Reply(s,"404 Not Found","text/plain","Jogo fechado");return;}
   Reply(s,"200 OK","image/jpeg",jpg,"Cache-Control: no-store\r\n");return;
  }
  if(method=="POST"&&path=="/acao"){
   if(!fromPage){Reply(s,"403 Forbidden","text/plain","Use a página do bot.");return;}
   string a;args.TryGetValue("a",out a);
   var result=OnUi(()=>RemoteAction(a??"",args));
   Log("REMOTO ação "+a+" → "+result);
   Reply(s,"200 OK","text/plain; charset=utf-8",result);return;
  }
  Reply(s,"404 Not Found","text/plain","?");
 }
 static Dictionary<string,string> ParseQuery(string q){
  var d=new Dictionary<string,string>();
  foreach(var p in q.Split('&')){
   if(p=="")continue;int i=p.IndexOf('=');
   string k=i<0?p:p.Substring(0,i),v=i<0?"":p.Substring(i+1);
   d[Uri.UnescapeDataString(k)]=Uri.UnescapeDataString(v.Replace('+',' '));
  }
  return d;
 }
 static void Reply(Stream s,string code,string type,string body,string extra=""){Reply(s,code,type,Encoding.UTF8.GetBytes(body),extra);}
 static void Reply(Stream s,string code,string type,byte[] body,string extra=""){
  var head=Encoding.ASCII.GetBytes("HTTP/1.1 "+code+"\r\nContent-Type: "+type+"\r\nContent-Length: "+body.Length+
   "\r\nX-Content-Type-Options: nosniff\r\n"+extra+"Connection: close\r\n\r\n");
  s.Write(head,0,head.Length);s.Write(body,0,body.Length);s.Flush();
 }
 T OnUi<T>(Func<T> f){
  if(IsDisposed)return default(T);
  return (T)Invoke(f);
 }

 static string Js(string v){
  if(v==null)return "null";
  var sb=new StringBuilder("\"");
  foreach(var ch in v){
   if(ch=='"'||ch=='\\')sb.Append('\\').Append(ch);
   else if(ch<' ')sb.Append("\\u").Append(((int)ch).ToString("x4"));
   else sb.Append(ch);
  }
  return sb.Append('"').ToString();
 }
 string RemoteStatus(){
  var sb=new StringBuilder("{");
  sb.Append("\"status\":"+Js(status.Text)+",\"stage\":"+Js(stage.Text)+",\"info\":"+Js(info.Text));
  sb.Append(",\"bonusInfo\":"+Js(bonusInfo.Text)+",\"busy\":"+((bonusBusy||running)?"true":"false"));
  sb.Append(",\"level\":"+eventLevel+",\"levels\":["+string.Join(",",LevelNames.Select(n=>Js(n)))+"]");
  sb.Append(",\"clevel\":"+challengeLevel+",\"clevels\":["+string.Join(",",ChallengeNames.Select(n=>Js(n)))+"]");
  sb.Append(",\"weekly\":"+(weeklyBox.Checked?"true":"false")+",\"skills\":"+(skillBox.Checked?"true":"false")+",\"daily\":"+(dailyBox.Checked?"true":"false")+",\"shutdown\":"+(shutdownBox.Checked?"true":"false"));
  sb.Append(",\"mini\":"+(miniBox.Checked?"true":"false")+",\"replays\":"+replays+",\"sent\":"+sent);
  // Conta em jogo agora: na fila de login, a conta da vez; no modo manual, só a plataforma do jogo ativo.
  string playing=bonusBusy&&notifyAccount!=""?notifyAccount:running&&target!=IntPtr.Zero?"Jogo "+(Game(target)??"")+" (modo manual)":"";
  var now=currentProfiles.FirstOrDefault(x=>x.Key!=null&&x.Key==playingKey);
  if(now!=null)playing=now.Name+" • "+now.Platform;
  sb.Append(",\"playing\":"+Js(playing)+",\"playingKey\":"+Js(bonusBusy?playingKey:null)+",\"matches\":"+matches);
  sb.Append(",\"accounts\":[");
  bool first=true;
  var dailyDone=ReadDone();var eventsDone=ReadEventsDone();
  foreach(var p in currentProfiles){
   if(!first)sb.Append(',');first=false;
   string res;bonusResults.TryGetValue(p.Key??"",out res);
   sb.Append("{\"key\":"+Js(p.Key)+",\"name\":"+Js(p.Name)+",\"platform\":"+Js(p.Platform)+",\"state\":"+Js(p.State));
   sb.Append(",\"selected\":"+(p.Key!=null&&bonusSelection.Contains(p.Key)?"true":"false"));
   sb.Append(",\"done\":"+Js(p.Key==null?null:DoneSummary(p.Key,dailyDone,eventsDone))+",\"result\":"+Js(res)+"}");
  }
  sb.Append("],\"log\":[");
  first=true;
  foreach(var l in LastLogLines(14)){if(!first)sb.Append(',');first=false;sb.Append(Js(l));}
  sb.Append("],\"version\":"+Js(versionText)+",\"time\":"+Js(DateTime.Now.ToString("HH:mm:ss"))+"}");
  return sb.ToString();
 }
 static IEnumerable<string> LastLogLines(int n){
  try{
   var path=LogFile("evento.log");
   using(var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){
    long start=Math.Max(0,fs.Length-6000);fs.Seek(start,SeekOrigin.Begin);
    var text=new StreamReader(fs,Encoding.UTF8).ReadToEnd();
    return text.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.TrimEnd('\r'))
     .Where(x=>!x.Contains(" STATE ")&&!x.Contains("Aguardando login ou b")).Skip(start>0?1:0).Reverse().Take(n).ToList();
   }
  }catch{return new string[0];}
 }
 string RemoteAction(string a,Dictionary<string,string> args){
  bool busy=bonusBusy||running;
  string v;args.TryGetValue("v",out v);bool on=v=="1";
  switch(a){
   case "ativar":
    if(busy)return "Já está rodando.";
    if(!dailyBox.Checked&&!weeklyBox.Checked&&!skillBox.Checked)return "Marque Login diário, Evento semanal ou Pegar habilidades.";
    autoConfirm=true;   // pelo celular não há ninguém no PC para responder a pergunta da Steam
    ToggleTasks();autoConfirm=false;   // vale só para esta ativação
    return bonusBusy||running?"Ativado.":(bonusInfo.Text!=""?bonusInfo.Text:"Não iniciou.");
   case "desativar":
    if(!busy)return "Já está parado.";
    ToggleTasks();return "Parando…";
   case "diario":
    if(busy)return "Pare antes de mudar as opções.";
    dailyBox.Checked=on;return "Login diário "+(on?"marcado":"desmarcado")+".";
   case "nivel":{
    if(busy)return "Pare antes de mudar as opções.";
    string n;args.TryGetValue("n",out n);int lv;
    if(!int.TryParse(n,out lv)||lv<0||lv>6)return "Nível inválido.";
    SetEventLevel(lv);return "Nível da partida: "+LevelNames[lv]+".";
   }
   case "nivelDesafio":{
    if(busy)return "Pare antes de mudar as opções.";
    string n;args.TryGetValue("n",out n);int lv;
    if(!int.TryParse(n,out lv)||lv<0||lv>5)return "Nível inválido.";
    SetChallengeLevel(lv);return "Nível dos desafios: "+ChallengeNames[lv]+".";
   }
   case "semanal":
    if(busy)return "Pare antes de mudar as opções.";
    weeklyBox.Checked=on;return "Evento semanal "+(on?"marcado":"desmarcado")+".";
   case "habilidades":
    if(busy)return "Pare antes de mudar as opções.";
    skillBox.Checked=on;return "Pegar habilidades "+(on?"marcado":"desmarcado")+".";
   case "mini":
    if(busy||!weeklyBox.Checked)return "Ative o evento semanal com o bot parado.";
    miniBox.Checked=on;return on?"Segundo plano ativado.":"Segundo plano desativado.";
   case "desligar":
    if(!on)CancelShutdownCountdown();
    shutdownBox.Checked=on;return on?"O PC desliga ao concluir.":"Não vai desligar.";
   case "conta":{
    if(busy)return "Pare antes de mudar as contas.";
    string key;args.TryGetValue("key",out key);
    var p=currentProfiles.FirstOrDefault(x=>x.Key!=null&&string.Equals(x.Key,key,StringComparison.OrdinalIgnoreCase));
    if(p==null)return "Conta não encontrada.";
    if(on)bonusSelection.Add(p.Key);else bonusSelection.Remove(p.Key);
    SaveSelection();UpdateBonusLabel();accountRows.Invalidate();
    return p.Name+(on?" marcada.":" desmarcada.");
   }
  }
  return "Ação desconhecida.";
 }
 static readonly Lazy<byte[]> MobileLogo=new Lazy<byte[]>(()=>MobileAsset("logo.png",160,true));
 static readonly Lazy<byte[]> MobileArena=new Lazy<byte[]>(()=>MobileAsset("estadio.png",640,false));
 static byte[] MobileAsset(string name,int maxWidth,bool png){
  using(var image=Image.FromFile(Path.Combine(Application.StartupPath,"imagens",name)))
  using(var data=new MemoryStream()){
   int width=Math.Min(maxWidth,image.Width);
   using(var resized=new Bitmap(image,width,width*image.Height/image.Width))
    resized.Save(data,png?ImageFormat.Png:ImageFormat.Jpeg);
   return data.ToArray();
  }
 }
 static readonly Lazy<byte[]> MobilePage=new Lazy<byte[]>(()=>{
  using(var stream=typeof(Hud).Assembly.GetManifestResourceStream("PainelRemoto.html"))
  using(var reader=new StreamReader(stream,Encoding.UTF8))
   return Encoding.UTF8.GetBytes(reader.ReadToEnd().Replace("{{PAD}}",WebUtility.HtmlEncode(PadOffText)));
 });
}
