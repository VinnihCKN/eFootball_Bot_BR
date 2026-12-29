using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;

partial class Hud {
 // Um quadro compartilhado. Cada conexão pede o mais recente após enviar o anterior.
 readonly object streamGate=new object();
 readonly Stopwatch streamClock=Stopwatch.StartNew();
 readonly Lazy<ImageCodecInfo> streamCodec=new Lazy<ImageCodecInfo>(()=>ImageCodecInfo.GetImageEncoders().First(e=>e.MimeType=="image/jpeg"));
 int streamViewers;
 long nextCapture,lastMiniFrame=-1000;
 byte[] latestJpeg;
 Bitmap miniFrame;
 IntPtr streamWindow;
 long checkWindow;
 int captureInterval=125;

 // A interface nunca espera o codificador ou um cliente lento.
 void SharePreview(Bitmap image){
  if(Volatile.Read(ref streamViewers)==0||!Monitor.TryEnter(streamGate))return;
  try{
   if(miniFrame!=null)miniFrame.Dispose();
   miniFrame=(Bitmap)image.Clone();
   lastMiniFrame=streamClock.ElapsedMilliseconds;
  }finally{Monitor.Exit(streamGate);}
 }
 IntPtr FindStreamWindow(long now){
  if(streamWindow!=IntPtr.Zero&&now<checkWindow&&IsWindow(streamWindow))return streamWindow;
  streamWindow=IntPtr.Zero;
  foreach(string name in new[]{"eFootball","PesConsole-Shipping_console_wgd_Master"}){
   foreach(var proc in Process.GetProcessesByName(name))using(proc){
    try{if(streamWindow==IntPtr.Zero)streamWindow=proc.MainWindowHandle;}
    catch(InvalidOperationException){}
   }
   if(streamWindow!=IntPtr.Zero)break;
  }
  checkWindow=now+1500;
  return streamWindow;
 }
 byte[] EncodePreview(Bitmap small){
  using(var ms=new MemoryStream())
  using(var ps=new EncoderParameters(1)){
   ps.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,58L);
   small.Save(ms,streamCodec.Value,ps);
   return ms.ToArray();
  }
 }
 byte[] CapturePreview(long now){
  if(miniFrame!=null){
   using(var frame=miniFrame){
    miniFrame=null;
    if(now-lastMiniFrame<350)return EncodePreview(frame);
   }
  }
  var h=FindStreamWindow(now);
  if(h==IntPtr.Zero||IsIconic(h))return null;
  Rectangle area=Area(h);
  if(area.Width>4096||area.Height>2160)return null;
  using(var full=new Bitmap(area.Width,area.Height)){
   using(var g=Graphics.FromImage(full)){
    var dc=g.GetHdc();
    try{if(!PrintWindow(h,dc,3))return null;}finally{g.ReleaseHdc(dc);}
   }
   int width=Math.Min(544,area.Width);
   using(var small=new Bitmap(full,width,Math.Max(1,width*area.Height/area.Width)))return EncodePreview(small);
  }
 }
 byte[] GameJpeg(){
  lock(streamGate){
   long now=streamClock.ElapsedMilliseconds;
   if(now<nextCapture)return latestJpeg;
   // Durante a mini tela, espere o próximo quadro do bot antes de recapturar.
   if(latestJpeg!=null&&miniFrame==null&&now-lastMiniFrame<310)return latestJpeg;
   try{latestJpeg=CapturePreview(now);}
   catch(Exception){latestJpeg=null;streamWindow=IntPtr.Zero;}
   long cost=streamClock.ElapsedMilliseconds-now;
   captureInterval=cost>32?Math.Min(400,captureInterval+45):Math.Max(125,captureInterval-10);
   nextCapture=now+(latestJpeg==null?1000:captureInterval);
   return latestJpeg;
  }
 }
 void StreamPreview(TcpClient client,Stream output){
  client.NoDelay=true;client.SendTimeout=1800;client.SendBufferSize=32768;
  var head=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nCache-Control: no-store, no-transform\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n");
  output.Write(head,0,head.Length);
  Interlocked.Increment(ref streamViewers);
  try{
   byte[] previous=null;
   while(!remoteClosing){
    if(client.Client.Poll(0,SelectMode.SelectRead)&&client.Available==0)break;
    var frame=GameJpeg();
    if(frame!=null&&frame==previous){Thread.Sleep(25);continue;}
    previous=frame;
    // Comprimento little-endian seguido do JPEG. Zero indica jogo indisponível.
    var size=BitConverter.GetBytes(frame==null?0:frame.Length);
    output.Write(size,0,size.Length);
    if(frame!=null)output.Write(frame,0,frame.Length);
    Thread.Sleep(frame==null?1000:100);
   }
  }finally{
   if(Interlocked.Decrement(ref streamViewers)==0)lock(streamGate){
    if(streamViewers==0){
     if(miniFrame!=null){miniFrame.Dispose();miniFrame=null;}
     latestJpeg=null;nextCapture=0;lastMiniFrame=-1000;
    }
   }
  }
 }
}
