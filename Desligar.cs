using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

partial class Hud {
 // "Desligar o PC ao concluir": sempre abre desmarcado. Pode ser marcado mesmo com a fila rodando.
 internal CheckBox shutdownBox;
 internal bool shutdownTest;   // modo de teste: conta e avisa, mas não desliga
 void BuildShutdownOption(Control parent,int y){
  shutdownBox=TaskOption(parent,"Desligar o PC ao concluir tudo",y,false,false);
  shutdownBox.Font=new Font("Segoe UI",9);shutdownBox.ForeColor=dim;
  shutdownBox.CheckedChanged+=(s,e)=>Log("DESLIGAR "+(shutdownBox.Checked?"marcado":"desmarcado"));
 }
 // Chamado quando a fila de contas chega ao fim ou a lista de eventos termina (não quando você desativa).
 internal void ShutdownIfAsked(string what){
  if(shutdownBox==null||!shutdownBox.Checked||shuttingDown)return;
  shuttingDown=true;
  Log("DESLIGAR "+what+" concluído: desligando em 60 s");
  int left=60;
  var box=new Form{Text="Desligar o PC",FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterScreen,
   ClientSize=new Size(360,130),TopMost=true,MaximizeBox=false,MinimizeBox=false,BackColor=bgColor};
  var msg=new Label{ForeColor=Color.White,Font=new Font("Segoe UI",11),TextAlign=ContentAlignment.MiddleCenter};
  msg.SetBounds(10,10,340,60);box.Controls.Add(msg);
  var cancel=new Button{Text="Cancelar",BackColor=Color.FromArgb(185,40,61),ForeColor=Color.White,FlatStyle=FlatStyle.Flat,Font=new Font("Segoe UI",11,FontStyle.Bold)};
  cancel.FlatAppearance.BorderSize=0;cancel.SetBounds(110,78,140,40);box.Controls.Add(cancel);
  var tick=new Timer{Interval=1000};
  Action show=()=>msg.Text=what+" concluído.\nO PC desliga em "+left+" s.";
  show();
  cancel.Click+=(s,e)=>box.Close();
  tick.Tick+=(s,e)=>{
   left--;show();
   if(left>0)return;
   tick.Stop();
   Log("DESLIGAR agora"+(shutdownTest?" (teste: não desliga)":""));
   if(!shutdownTest)Process.Start(new ProcessStartInfo("shutdown","/s /f /t 0"){CreateNoWindow=true,UseShellExecute=false});
   box.Close();
  };
  box.FormClosed+=(s,e)=>{
   tick.Stop();tick.Dispose();
   if(left>0){Log("DESLIGAR cancelado");shutdownBox.Checked=false;}
   shuttingDown=false;
  };
  tick.Start();box.Show(this);
 }
 bool shuttingDown;
 internal void CancelShutdownCountdown(){
  foreach(Form f in Application.OpenForms)if(f.Text=="Desligar o PC"){f.Close();return;}
 }
}
