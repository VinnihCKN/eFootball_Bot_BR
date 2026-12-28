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
  if(method=="GET"&&path=="/"){Reply(s,"200 OK","text/html; charset=utf-8",RemotePage());return;}
  if(method=="GET"&&path=="/logo.png"){
   var icon=Path.Combine(Application.StartupPath,"imagens","logo.png");
   if(File.Exists(icon))Reply(s,"200 OK","image/png",File.ReadAllBytes(icon));else Reply(s,"404 Not Found","text/plain; charset=utf-8","");
   return;
  }
  if(method=="GET"&&path=="/estadio.png"){
   var file=Path.Combine(Application.StartupPath,"imagens","estadio.png");
   if(File.Exists(file))Reply(s,"200 OK","image/png",File.ReadAllBytes(file),"Cache-Control: private, max-age=86400\r\n");
   else Reply(s,"404 Not Found","text/plain","");
   return;
  }
  if(method=="GET"&&path=="/status"){Reply(s,"200 OK","application/json; charset=utf-8",OnUi(()=>RemoteStatus()));return;}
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
  // Conta em jogo agora: na fila de login, a conta da vez; no modo manual, só a plataforma do jogo ativo.
  string playing=bonusBusy&&notifyAccount!=""?notifyAccount:running&&target!=IntPtr.Zero?"Jogo "+(Game(target)??"")+" (modo manual)":"";
  var now=currentProfiles.FirstOrDefault(x=>x.Key!=null&&x.Key==playingKey);
  if(now!=null)playing=now.Name+" • "+now.Platform;
  sb.Append(",\"playing\":"+Js(playing)+",\"playingKey\":"+Js(bonusBusy?playingKey:null)+",\"matches\":"+matches);
  sb.Append(",\"accounts\":[");
  bool first=true;
  foreach(var p in currentProfiles){
   if(!first)sb.Append(',');first=false;
   string res;bonusResults.TryGetValue(p.Key??"",out res);
   sb.Append("{\"key\":"+Js(p.Key)+",\"name\":"+Js(p.Name)+",\"platform\":"+Js(p.Platform)+",\"state\":"+Js(p.State));
   sb.Append(",\"selected\":"+(p.Key!=null&&bonusSelection.Contains(p.Key)?"true":"false"));
   sb.Append(",\"done\":"+Js(p.Key==null?null:DoneSummary(p.Key))+",\"result\":"+Js(res)+"}");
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
   case "desligar":
    if(!on)CancelShutdownCountdown();
    shutdownBox.Checked=on;return on?"O PC desliga ao concluir.":"Não vai desligar.";
   case "conta":{
    if(busy)return "Pare antes de mudar as contas.";
    string key;args.TryGetValue("key",out key);
    var p=currentProfiles.FirstOrDefault(x=>x.Key!=null&&string.Equals(x.Key,key,StringComparison.OrdinalIgnoreCase));
    if(p==null)return "Conta não encontrada.";
    if(on)bonusSelection.Add(p.Key);else bonusSelection.Remove(p.Key);
    SaveSelection();UpdateBonusLabel();DisplayProfiles(currentProfiles);
    return p.Name+(on?" marcada.":" desmarcada.");
   }
  }
  return "Ação desconhecida.";
 }
 // Imagem atual do jogo (mesmo sem foco e fora do monitor; não funciona minimizado).
 static byte[] GameJpeg(){
  foreach(var name in new[]{"eFootball","PesConsole-Shipping_console_wgd_Master"})
   foreach(var proc in Process.GetProcessesByName(name))using(proc){
    try{
     var h=proc.MainWindowHandle;RECT w;
     if(h==IntPtr.Zero||IsIconic(h)||!GetWindowRect(h,out w))continue;
     int width=w.R-w.L,height=w.B-w.T;if(width<100||height<100)continue;
     using(var full=new Bitmap(width,height)){
      using(var g=Graphics.FromImage(full)){
       var dc=g.GetHdc();
       try{if(!PrintWindow(h,dc,3))continue;}finally{g.ReleaseHdc(dc);}
      }
      using(var small=new Bitmap(full,width/2,height/2))using(var ms=new MemoryStream()){
       var codec=ImageCodecInfo.GetImageEncoders().First(e=>e.MimeType=="image/jpeg");
       var ps=new EncoderParameters(1);ps.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,60L);
       small.Save(ms,codec,ps);return ms.ToArray();
      }
     }
    }catch{}
   }
  return null;
 }

 static string RemotePage(){
  return @"<!DOCTYPE html><html lang=pt-BR><head><meta charset=utf-8>
<meta name=viewport content='width=device-width,initial-scale=1'>
<title>eFootball Bot</title><link rel=icon href='/logo.png'><link rel=apple-touch-icon href='/logo.png'>
<style>
body{margin:0;background:#080e18;color:#e8ecf4;font:15px system-ui,sans-serif}
main{max-width:560px;margin:auto;padding:14px}
h1{font-size:20px;margin:4px 0 10px}
.card{background:#141e30;border-radius:12px;padding:12px;margin-bottom:12px}
.row{display:flex;align-items:center;gap:10px}
.st{font-weight:700;font-size:17px}.dim{color:#b4c3db;font-size:13px}
button{font:600 16px system-ui;border:0;border-radius:10px;padding:12px;flex:1;color:#080e18;background:#ffd37a}
button.stop{background:#ff7a59}button:disabled{opacity:.45}
label{display:flex;align-items:center;gap:10px;padding:7px 0}
input[type=checkbox]{width:22px;height:22px}
.acc{border-top:1px solid #26304a;padding:8px 0}.acc:first-child{border:0}
.ok{color:#ffd37a;font-size:13px;white-space:pre-line}.res{color:#ffb35c;font-size:13px}
img{width:100%;border-radius:8px;background:#000;min-height:40px}
pre{white-space:pre-wrap;font:12px ui-monospace,monospace;color:#b8c2d6;margin:0}
.now{display:none;background:#302c28;color:#ffd37a;border-radius:10px;padding:10px 12px;margin-bottom:10px;font-weight:700;font-size:16px}
.acc.on b{color:#ffd37a}
#msg{min-height:18px;color:#ffd166;font-size:13px;margin-top:8px}

*{box-sizing:border-box}
main{max-width:1050px;padding:clamp(12px,3vw,26px)}
h1{font:italic 900 26px Arial;letter-spacing:-1px}
em,.card>b,.st{color:#ffd37a}
.card{padding:16px;border:1px solid #263651;overflow-wrap:anywhere}
label{min-height:44px}input{accent-color:#ffd37a;flex:none}
select{max-width:48%;background:#080e18;color:#ffd37a;border:1px solid #465371}
button:enabled,select,input{cursor:pointer}
button.stop{color:#fff;background:#a82840}
button:disabled{opacity:.6}
#go:enabled{background:linear-gradient(110deg,#ffd37a 40%,#fff3ce 50%,#ffd37a 60%) 100% 0/300% 100%;animation:shine 5s infinite}
@keyframes shine{35%,100%{background-position:0 0}}
#shot{float:right}
.arena{position:relative;isolation:isolate;overflow:hidden;margin-top:12px;border-radius:9px;aspect-ratio:16/9;background:#080e18 url(/estadio.png) center/cover;display:grid;place-content:center;text-align:center}
.arena strong{font:italic 1000 clamp(21px,5vw,42px) Arial;text-shadow:0 2px 6px #000}
.arena small{letter-spacing:2px;font:bold 10px Arial;color:#ffd37a;margin-bottom:8px}
.arena:before,.arena:after{content:'';position:absolute;z-index:-1;inset:19% 0 18%;background:linear-gradient(#fff5,transparent);clip-path:polygon(11% 0,16% 0,50% 100%,20% 100%);transform-origin:14% 0;animation:beam 6s ease-in-out infinite alternate}
.arena:after{scale:-1 1;transform-origin:50% 0;animation:none}
@keyframes beam{from{transform:rotate(-12deg)}to{transform:rotate(12deg)}}
.arena i{position:absolute;inset:0;z-index:-1;background:radial-gradient(circle,#ffd37a 1px,transparent 2px) 0 0/83px 107px,radial-gradient(circle,#fff9 1px,transparent 2px) 0 0/121px 90px;animation:dust 12s linear infinite}
@keyframes dust{to{background-position:83px 107px,-121px 90px}}
.arena u{position:absolute;bottom:30%;left:13%;width:4px;height:4px;background:white;border-radius:50%;box-shadow:0 0 9px 3px white;animation:flash 4s infinite}
@keyframes flash{0%,9%,51%,60%,100%{opacity:0}5%{opacity:1}50%{left:82%}55%{opacity:1}}
#tela{position:absolute;inset:0;height:100%;object-fit:contain;opacity:0;transition:opacity .6s}
#tela.live{opacity:1}
.arena:has(.live) *,.arena:has(.live):before{animation-play-state:paused}
pre{max-height:300px;overflow:auto}
@media(min-width:800px){
 .deck{display:grid;grid-template-columns:minmax(0,1.45fr) minmax(310px,1fr);gap:14px;align-items:start}
 .card{margin:0;min-width:0}.monitor{grid-area:1/1/3/2}.tasks{grid-column:2}.records{grid-column:2}
}
@media(prefers-reduced-motion:reduce){*,*:before,*:after{animation:none!important;transition:none!important}}
</style></head><body><main>
<h1><img src='/logo.png' alt='' width=40 height=40 style='width:40px;height:40px;vertical-align:-10px;margin-right:10px'><em>eFootball</em> Bot</h1><div class=dim id=ver style='margin:-8px 0 12px'></div>
<div class=deck><div class=card><div id=playing class=now></div><div class=st id=status>…</div><div class=dim id=stage></div><div class=dim id=info style='margin-top:6px;white-space:pre-line'></div>
<div class=row style='margin-top:12px'><button id=go onclick=""act('ativar')"">Ativar</button><button id=stop class=stop onclick=""act('desativar')"">Desativar</button></div><div class=dim style='margin-top:10px'>"+PadOffText+@"</div><div id=msg></div></div>
<div class=""card monitor""><b>Tela do jogo</b> <span class=dim id=shot></span><div class=arena><i></i><u></u><small>EVENTO SEMANAL</small><strong>PRÉVIA <em>DO JOGO</em></strong><img id=tela alt=''></div></div>
<div class=""card tasks""><label><input type=checkbox id=daily onchange=""act('diario',this.checked)"">Login diário</label>
<label><input type=checkbox id=weekly onchange=""act('semanal',this.checked)"">Evento semanal</label>
<label><input type=checkbox id=skills onchange=""act('habilidades',this.checked)"">Pegar habilidades (depois dos eventos)</label>
<label>Nível da turnê <select id=level onchange=""nivel(this.value)"" style='margin-left:auto;font:15px system-ui;padding:6px;border-radius:8px'></select></label>
<label>Nível dos desafios <select id=clevel onchange=""nivel(this.value,1)"" style='margin-left:auto;font:15px system-ui;padding:6px;border-radius:8px'></select></label>
<label><input type=checkbox id=shutdown onchange=""act('desligar',this.checked)"">Desligar o PC ao concluir tudo</label></div>
<div class=card><b>Contas</b><div id=accs></div></div>
<div class=""card records""><b>Registro</b><pre id=log></pre></div>
</div></main><script>
var busy=false;
function esc(s){return (s||'').replace(/[&<>""]/g,function(c){return {'&':'&amp;','<':'&lt;','>':'&gt;','""':'&quot;'}[c]})}
function act(a,v){var u='/acao?a='+a+(v===undefined?'':'&v='+(v?1:0));
 fetch(u,{method:'POST',headers:{'X-Bot':'1'}}).then(function(r){return r.text()}).then(function(t){document.getElementById('msg').textContent=t;load()})}
function nivel(n,d){fetch('/acao?a='+(d?'nivelDesafio':'nivel')+'&n='+n,{method:'POST',headers:{'X-Bot':'1'}}).then(function(r){return r.text()}).then(function(t){document.getElementById('msg').textContent=t;load()})}
function conta(k,v){fetch('/acao?a=conta&key='+encodeURIComponent(k)+'&v='+(v?1:0),{method:'POST',headers:{'X-Bot':'1'}}).then(function(r){return r.text()}).then(function(t){document.getElementById('msg').textContent=t;load()})}
function load(){fetch('/status').then(function(r){return r.json()}).then(function(s){
 busy=s.busy;
 var pl=document.getElementById('playing');pl.style.display=s.playing?'block':'none';
 pl.textContent=s.playing?'🎮 Jogando agora: '+s.playing+(s.matches>0?' • '+s.matches+' partida(s) nesta rodada':''):'';
 document.getElementById('status').textContent=s.status;document.getElementById('ver').textContent=s.version;
 document.getElementById('stage').textContent=s.stage+' • '+s.time;
 document.getElementById('info').textContent=s.busy?s.info:(s.bonusInfo||s.info);
 document.getElementById('go').disabled=s.busy;document.getElementById('stop').disabled=!s.busy;
 var lv=document.getElementById('level');if(!lv.options.length)s.levels.forEach(function(n,i){var o=document.createElement('option');o.value=i;o.textContent=n;lv.appendChild(o)});
 if(document.activeElement!==lv)lv.value=s.level;lv.disabled=s.busy;
 var cl=document.getElementById('clevel');if(!cl.options.length)s.clevels.forEach(function(n,i){var o=document.createElement('option');o.value=i;o.textContent=n;cl.appendChild(o)});
 if(document.activeElement!==cl)cl.value=s.clevel;cl.disabled=s.busy;
 var d=document.getElementById('daily'),w=document.getElementById('weekly'),k=document.getElementById('skills');
 d.checked=s.daily;w.checked=s.weekly;k.checked=s.skills;d.disabled=w.disabled=k.disabled=s.busy;document.getElementById('shutdown').checked=s.shutdown;
 var h='';s.accounts.forEach(function(a){
  var on=s.playingKey&&a.key===s.playingKey;
  h+='<div class=""acc'+(on?' on':'')+'""><label><input type=checkbox '+(a.selected?'checked ':'')+(a.key&&!s.busy?'':'disabled ')+
   'onchange=""conta(this.dataset.k,this.checked)"" data-k=""'+esc(a.key)+'"">'+
   '<span><b>'+(on?'▶ ':'')+esc(a.name)+'</b>'+(on?' <span class=ok>em jogo</span>':'')+'<br><span class=dim>'+esc(a.platform)+' • '+esc(a.state)+'</span>'+
   (a.done?'<br><span class=ok>'+esc(a.done)+'</span>':(a.result?'<br><span class=res>'+esc(a.result)+'</span>':''))+'</span></label></div>'});
 document.getElementById('accs').innerHTML=h;
 document.getElementById('log').textContent=s.log.join('\n');
}).catch(function(){document.getElementById('status').textContent='Sem conexão com o PC'})}
function shot(){var i=new Image();i.onload=function(){var screen=document.getElementById('tela');screen.src=i.src;screen.classList.add('live');document.getElementById('shot').textContent=new Date().toLocaleTimeString()};
 i.onerror=function(){document.getElementById('tela').classList.remove('live');document.getElementById('shot').textContent='jogo fechado'};i.src='/tela.jpg?t='+Date.now()}
load();shot();setInterval(load,3000);setInterval(shot,6000);
</script></body></html>";
 }
}
