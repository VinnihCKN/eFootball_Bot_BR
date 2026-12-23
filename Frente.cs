using System;
using System.Runtime.InteropServices;

// Traz a janela do jogo para a frente mesmo quando o Windows recusa o SetForegroundWindow simples
// (acontece quando outro programa ficou com o foco enquanto o jogo abria, ex.: perfil Xbox).
partial class Hud {
 [DllImport("user32")] static extern bool ShowWindow(IntPtr h,int cmd);
 [DllImport("user32")] static extern bool BringWindowToTop(IntPtr h);
 [DllImport("user32")] static extern bool AttachThreadInput(uint a,uint b,bool attach);
 [DllImport("kernel32")] static extern uint GetCurrentThreadId();

 // Nome do programa que está na frente (para dizer ao dono o que está prendendo a tela).
 static string FrontName(){
  try{int pid;GetWindowThreadProcessId(GetForegroundWindow(),out pid);
   using(var p=System.Diagnostics.Process.GetProcessById(pid))return p.ProcessName=="PickerHost"?"Segurança do Windows":p.MainWindowTitle!=""?p.MainWindowTitle:p.ProcessName;
  }catch{return "desconhecida";}
 }
 static void ForceForeground(IntPtr h){
  if(h==IntPtr.Zero)return;
  try{
   if(IsIconic(h))ShowWindow(h,9);   // SW_RESTORE: desminimiza
   if(SetForegroundWindow(h)&&GetForegroundWindow()==h)return;
   // Um toque no Alt libera a troca de foco; junta a entrada com a janela que está na frente e tenta de novo.
   keybd_event(0x12,0,0,UIntPtr.Zero);keybd_event(0x12,0,2,UIntPtr.Zero);
   int pid;
   uint front=GetWindowThreadProcessId(GetForegroundWindow(),out pid),self=GetCurrentThreadId();
   bool joined=front!=0&&front!=self&&AttachThreadInput(self,front,true);
   try{BringWindowToTop(h);SetForegroundWindow(h);}
   finally{if(joined)AttachThreadInput(self,front,false);}
  }catch{}
 }
 // Jogo já com o foco, mas com o painel do bot desenhado por cima (ex.: "login continuar"): a captura leria o painel.
 // Põe o painel logo atrás do jogo, sem mexer no foco.
 void PanelBehind(IntPtr h){
  if(WindowState!=System.Windows.Forms.FormWindowState.Minimized&&Bounds.IntersectsWith(Area(h)))SetWindowPos(Handle,h,0,0,0,0,0x0001|0x0002|0x0010);
 }
}
