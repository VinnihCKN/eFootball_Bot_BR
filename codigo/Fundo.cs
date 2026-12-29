using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

// Modo mini tela: o jogo roda fora do monitor, sem foco e sem som.
// Captura com PrintWindow (funciona com a janela escondida, mas NÃO minimizada),
// comandos por um controle de Xbox virtual (ViGEmBus) e prévia no painel.
partial class Hud {
 [DllImport("user32")] static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
 [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out RECT r);
 [DllImport("user32")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int hgt,uint flags);
 [DllImport("user32")] static extern bool IsWindow(IntPtr h);
 [DllImport("user32")] static extern bool IsIconic(IntPtr h);
 [StructLayout(LayoutKind.Sequential)] struct RECT{public int L,T,R,B;}

 bool mini;               // modo mini tela ativo nesta execução
 Point savedPos;bool moved;
 ViGEmClient vigem;IXbox360Controller pad;

 // Captura o cliente do jogo (1280 × 720) sem depender de foco nem de estar visível.
 Bitmap Frame(Rectangle r){
  if(!mini)return Grab(r);
  var b=new Bitmap(r.Width,r.Height);
  using(var g=Graphics.FromImage(b)){
   var dc=g.GetHdc();
   try{if(!PrintWindow(target,dc,3))throw new Exception("Captura do jogo falhou");}
   finally{g.ReleaseHdc(dc);}
  }
  return b;
 }

 // Liga o modo: controle virtual, janela fora do monitor, som do jogo mudo.
 bool EnterMini(){
  LeavePad();   // pode ter ficado ligado desde a abertura do jogo
  try{
   vigem=new ViGEmClient();
   pad=vigem.CreateXbox360Controller();
   pad.Connect();
   System.Threading.Thread.Sleep(800);   // dá tempo do jogo reconhecer o controle
  }catch(Exception ex){
   Log("MINI controle virtual indisponível: "+ex.Message);
   LeavePad();return false;
  }
  RECT w;
  if(GetWindowRect(target,out w)){
   savedPos=new Point(w.L,w.T);
   var v=SystemInformation.VirtualScreen;
   // fora de qualquer monitor, sem mudar tamanho nem ativar
   moved=SetWindowPos(target,IntPtr.Zero,v.Right+200,v.Top+50,0,0,0x0001|0x0004|0x0010);
  }
  string audio=GameAudio.SetMute(GamePid(),true);
  HideTaskbarIcon(true);
  StartGuard();
  Log("MINI ligado • "+audio);
  return true;
 }

 // Desliga o modo: devolve janela, som e solta o controle virtual.
 void LeaveMini(){
  StopGuard();
  if(moved&&IsWindow(target))SetWindowPos(target,IntPtr.Zero,savedPos.X,savedPos.Y,0,0,0x0001|0x0004|0x0010);
  moved=false;
  HideTaskbarIcon(false);
  try{GameAudio.SetMute(GamePid(),false);}catch{}
  LeavePad();
  if(mini)Log("MINI desligado");
  mini=false;ShowPreview(false);
 }
 void LeavePad(){
  try{if(pad!=null)pad.Disconnect();}catch{}
  try{if(vigem!=null)vigem.Dispose();}catch{}
  pad=null;vigem=null;
 }
 // Tira o jogo da barra de tarefas e do Alt+Tab (evita fechar sem querer) e devolve depois.
 [DllImport("user32",EntryPoint="GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h,int i);
 [DllImport("user32",EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h,int i,IntPtr v);
 [ComImport,Guid("56FDF342-FD6D-11d0-958A-006097C9A090"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ITaskbarList{void HrInit();void AddTab(IntPtr h);void DeleteTab(IntPtr h);void ActivateTab(IntPtr h);void SetActiveAlt(IntPtr h);}
 [ComImport,Guid("56FDF344-FD6D-11d0-958A-006097C9A090")] class TaskbarList{}
 long savedEx;bool iconHidden;
 void HideTaskbarIcon(bool hide){
  try{
   if(!IsWindow(target))return;
   var tb=(ITaskbarList)new TaskbarList();tb.HrInit();
   if(hide&&!iconHidden){
    savedEx=GetWindowLongPtr(target,-20).ToInt64();
    SetWindowLongPtr(target,-20,new IntPtr((savedEx|0x80L)&~0x40000L));   // TOOLWINDOW, sem APPWINDOW
    tb.DeleteTab(target);iconHidden=true;
   }else if(!hide&&iconHidden){
    SetWindowLongPtr(target,-20,new IntPtr(savedEx));
    tb.AddTab(target);iconHidden=false;
   }
  }catch(Exception ex){Log("MINI ícone: "+ex.Message);}
 }
 // Guardião: processo invisível que restaura o jogo se o bot for fechado à força.
 System.Diagnostics.Process guard;
 void StartGuard(){
  try{
   var me=System.Diagnostics.Process.GetCurrentProcess().Id;
   string args="guard "+me+" "+target.ToInt64()+" "+savedPos.X+" "+savedPos.Y+" "+(iconHidden?savedEx:-1)+" "+GamePid()+" "+(moved?1:0);
   guard=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath,args){UseShellExecute=false,CreateNoWindow=true});
  }catch(Exception ex){Log("MINI guardião não iniciou: "+ex.Message);}
 }
 void StopGuard(){
  try{if(guard!=null&&!guard.HasExited)guard.Kill();}catch{}
  guard=null;
 }
 // Executado como "EventoIA.exe guard ...": espera o bot terminar e desfaz o modo mini.
 static int Guard(string[] a){
  try{
   int bot=int.Parse(a[1]);var h=new IntPtr(long.Parse(a[2]));
   int x=int.Parse(a[3]),y=int.Parse(a[4]);long ex=long.Parse(a[5]);int game=int.Parse(a[6]);bool wasMoved=a[7]=="1";
   try{using(var p=System.Diagnostics.Process.GetProcessById(bot))p.WaitForExit();}catch{}
   if(IsWindow(h)){
    if(wasMoved)SetWindowPos(h,IntPtr.Zero,x,y,0,0,0x0001|0x0004|0x0010);
    if(ex>=0){
     SetWindowLongPtr(h,-20,new IntPtr(ex));
     try{var tb=(ITaskbarList)new TaskbarList();tb.HrInit();tb.AddTab(h);}catch{}
    }
   }
   GameAudio.SetMute(game,false);
   Log("GUARDIÃO: bot fechado à força, jogo devolvido à tela e som religado");
  }catch{}
  return 0;
 }
 int GamePid(){int pid;GetWindowThreadProcessId(target,out pid);return pid;}

 // Mesmo significado das teclas do teclado: X confirma (A do controle), A abre opções (X do controle),
 // D volta (B do controle), setas = direcional.
 void PadPress(string action){
  var map=new System.Collections.Generic.Dictionary<string,Xbox360Button>{
   {"X",Xbox360Button.A},{"A",Xbox360Button.X},{"D",Xbox360Button.B},
   {"L",Xbox360Button.Left},{"U",Xbox360Button.Up},{"R",Xbox360Button.Right},{"B",Xbox360Button.Down}};
  var b=map[action];
  pad.SetButtonState(b,true);
  try{System.Threading.Thread.Sleep(90);}finally{pad.SetButtonState(b,false);}
 }

 // Prévia ao vivo no painel.
 PictureBox preview;
 void ShowPreview(bool on){
  if(preview==null)return;
  previewOn=on;
  if(!on&&preview.Image!=null){preview.Image.Dispose();preview.Image=null;}
 }
 bool previewOn;
 void UpdatePreview(Bitmap b){
  if(preview==null||!previewOn||WindowState==FormWindowState.Minimized)return;
  var img=new Bitmap(preview.Width,preview.Height);
  using(var g=Graphics.FromImage(img)){
   g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.Bilinear;   // redução leve, sem engasgar o painel
   g.DrawImage(b,new Rectangle(0,0,img.Width,img.Height));
  }
  SharePreview(img);
  var old=preview.Image;
  if(old==null)liveStart=effects.Elapsed.TotalSeconds;
  preview.Image=img;
  if(old!=null)old.Dispose();
 }
}

// Silencia só o processo do jogo nas saídas de áudio ativas (como no mixer de volume do Windows).
static class GameAudio {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator{}
 [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IMMDeviceEnumerator{
  [PreserveSig]int EnumAudioEndpoints(int flow,int mask,out IMMDeviceCollection devices);
 }
 [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IMMDeviceCollection{
  [PreserveSig]int GetCount(out int n);
  [PreserveSig]int Item(int i,out IMMDevice d);
 }
 [Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IMMDevice{
  [PreserveSig]int Activate(ref Guid iid,int ctx,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)]out object o);
 }
 [Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IAudioSessionManager2{
  [PreserveSig]int GetAudioSessionControl(IntPtr a,int b,out IntPtr c);
  [PreserveSig]int GetSimpleAudioVolume(IntPtr a,int b,out IntPtr c);
  [PreserveSig]int GetSessionEnumerator(out IAudioSessionEnumerator e);
 }
 [Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IAudioSessionEnumerator{
  [PreserveSig]int GetCount(out int n);
  [PreserveSig]int GetSession(int i,out IAudioSessionControl2 s);
 }
 [Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IAudioSessionControl2{
  int GetState(out int s);int GetDisplayName(out IntPtr s);int SetDisplayName(string s,ref Guid g);
  int GetIconPath(out IntPtr s);int SetIconPath(string s,ref Guid g);int GetGroupingParam(out Guid g);
  int SetGroupingParam(ref Guid g,ref Guid c);int RegisterAudioSessionNotification(IntPtr n);
  int UnregisterAudioSessionNotification(IntPtr n);int GetSessionIdentifier(out IntPtr s);
  int GetSessionInstanceIdentifier(out IntPtr s);
  [PreserveSig]int GetProcessId(out uint pid);
 }
 [Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ISimpleAudioVolume{
  [PreserveSig]int SetMasterVolume(float v,ref Guid g);
  [PreserveSig]int GetMasterVolume(out float v);
  [PreserveSig]int SetMute([MarshalAs(UnmanagedType.Bool)]bool m,ref Guid g);
 }
 public static string SetMute(int pid,bool mute){
  int done=0;
  try{
   var en=(IMMDeviceEnumerator)new MMDeviceEnumerator();
   IMMDeviceCollection devs;if(en.EnumAudioEndpoints(0,1,out devs)!=0)return "som: sem saídas";
   int n;devs.GetCount(out n);
   var iid=typeof(IAudioSessionManager2).GUID;var ctx=Guid.Empty;
   for(int d=0;d<n;d++){
    IMMDevice dev;if(devs.Item(d,out dev)!=0)continue;
    object o;if(dev.Activate(ref iid,23,IntPtr.Zero,out o)!=0)continue;
    var mgr=(IAudioSessionManager2)o;
    IAudioSessionEnumerator list;if(mgr.GetSessionEnumerator(out list)!=0)continue;
    int c;list.GetCount(out c);
    for(int i=0;i<c;i++){
     IAudioSessionControl2 s;if(list.GetSession(i,out s)!=0)continue;
     uint p;if(s.GetProcessId(out p)!=0||p!=(uint)pid)continue;
     ((ISimpleAudioVolume)s).SetMute(mute,ref ctx);done++;
    }
   }
  }catch(Exception ex){return "som: erro "+ex.Message;}
  return done>0?"som "+(mute?"mudo":"ligado")+" ("+done+")":"som: sessão do jogo não encontrada";
 }
}
