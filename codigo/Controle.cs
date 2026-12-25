using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;

// Controle virtual: sem o driver ViGEmBus o bot não consegue mandar comandos ao jogo.
// Ao abrir, confere e mostra a situação no alto do painel. Se faltar, avisa e oferece instalar pelo winget (pacote oficial).
partial class Hud {
 const string PadDriverPage="https://github.com/nefarius/ViGEmBus/releases/latest";
 const string PadDriverInstall="install --id ViGEm.ViGEmBus -e --source winget";
 internal bool padDriverTest;   // modo de teste: mostra o aviso mesmo com o driver, e não instala nada
 internal bool autoStarted;      // aberto com "go" ou "login": só mostra a situação, sem abrir a janela do aviso
 Form padDriverBox;
 Label padDriverLabel;
 enum PadDriver{Ready,Missing,Unknown}

 // Lembrete para deixar o controle físico desligado: parado em "Pronto" e nos primeiros segundos depois de ativar.
 // É só um texto no cartão da etapa: não abre janela, não tira o foco do jogo e não para a fila.
 const string PadOffText="Deixe o controle (PS5, Xbox) desligado: ele entra em conflito com o bot.";
 const int PadOffSeconds=30;
 Label padOffLabel;bool wasBusy;DateTime padOffUntil;
 void BuildPadOffNotice(Control card){
  padOffLabel=Txt(card,PadOffText,16,110,264,34,9,FontStyle.Bold,orange);
 }
 void RefreshPadOffNotice(){
  if(padOffLabel==null)return;
  bool busy=running||bonusBusy;
  if(busy&&!wasBusy){padOffUntil=DateTime.Now.AddSeconds(PadOffSeconds);Log("AVISO "+PadOffText);}
  wasBusy=busy;
  bool show=busy?DateTime.Now<padOffUntil:stage.Text=="Pronto";
  if(padOffLabel.Visible!=show)padOffLabel.Visible=show;
  int room=show?38:69;   // abre espaço para o aviso sem cobrir o texto da etapa
  if(info.Height!=room)info.Height=room;
 }
 static PadDriver PadDriverState(){
  try{using(new ViGEmClient())return PadDriver.Ready;}
  catch(VigemBusNotFoundException){return PadDriver.Missing;}
  catch(Exception ex){LogFromAnyThread("CONTROLE verificação: "+ex.GetType().Name+" "+ex.Message);return PadDriver.Unknown;}
 }
 // Linha discreta embaixo dos botões do alto. Se faltar o driver, clicar nela abre o aviso.
 void BuildPadDriverLabel(){
  padDriverLabel=Txt(this,"Verificando o ViGEmBus…",584,61,296,17,8,FontStyle.Regular,dim);
  padDriverLabel.TextAlign=ContentAlignment.MiddleRight;
  padDriverLabel.Click+=(s,e)=>{if(padDriverLabel.Cursor==Cursors.Hand)ShowPadDriverBox();};
  Shown+=async(s,e)=>await CheckPadDriver();
 }
 void ShowPadDriverState(PadDriver state){
  padDriverLabel.Text=state==PadDriver.Ready?"✓ ViGEmBus instalado":
   state==PadDriver.Missing?"ViGEmBus não instalado • clique para instalar":"ViGEmBus não respondeu • reinicie o PC se o bot não jogar";
  padDriverLabel.ForeColor=state==PadDriver.Ready?mint:orange;
  padDriverLabel.Cursor=state==PadDriver.Missing?Cursors.Hand:Cursors.Default;
 }
 // Abre o winget em uma janela visível. Código de saída, ou null se o winget não existe neste PC.
 static int? RunWinget(string args){
  try{using(var p=Process.Start(new ProcessStartInfo("winget",args){UseShellExecute=true})){p.WaitForExit();return p.ExitCode;}}
  catch(System.ComponentModel.Win32Exception){return null;}
 }
 async Task CheckPadDriver(){
  var state=padDriverTest?PadDriver.Missing:await Task.Run(()=>PadDriverState());
  if(IsDisposed)return;
  ShowPadDriverState(state);
  Log("CONTROLE "+padDriverLabel.Text);
  if(state==PadDriver.Missing&&!autoStarted)ShowPadDriverBox();
 }
 void ShowPadDriverBox(){
  if(padDriverBox!=null)return;
  var box=padDriverBox=new Form{Text="Falta o ViGEmBus",FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,
   ClientSize=new Size(460,226),MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,BackColor=bgColor,Icon=Icon};
  box.StartPosition=FormStartPosition.Manual;
  box.Location=new Point(Left+(Width-box.Width)/2,Top+(Height-box.Height)/2);
  Txt(box,"O bot precisa do ViGEmBus",20,16,420,30,14,FontStyle.Bold,mint);
  var msg=Txt(box,"Ele cria o controle virtual que joga por você. Sem ele, o bot abre, mas não consegue jogar.\n\n"+
   "Quer instalar agora? O Windows baixa o instalador oficial e pede sua permissão.",20,50,420,108,10,FontStyle.Regular,Color.White);
  var install=AccountButton(box,"Instalar agora",20,172,204);install.BackColor=mint;install.ForeColor=bgColor;
  var later=AccountButton(box,"Agora não",236,172,204);
  bool page=false;
  later.Click+=(s,e)=>box.Close();
  box.FormClosed+=(s,e)=>padDriverBox=null;
  install.Click+=async(s,e)=>{
   if(page){
    try{Process.Start(new ProcessStartInfo(PadDriverPage){UseShellExecute=true});}
    catch(Exception ex){msg.Text="Não consegui abrir o navegador. Acesse:\n"+PadDriverPage;Log("CONTROLE página: "+ex.Message);}
    return;
   }
   install.Enabled=later.Enabled=false;install.Text="Instalando…";
   msg.Text="Instalando o ViGEmBus. Aceite o pedido de permissão do Windows e espere a janela preta fechar.";
   int? code=0;bool ready=true;
   if(padDriverTest)await Task.Delay(1500);
   else{
    Log("CONTROLE instalando o ViGEmBus pelo winget");
    code=await Task.Run(()=>RunWinget(PadDriverInstall));
    ready=await Task.Run(async()=>{   // o driver pode levar alguns segundos para responder
     for(int i=0;i<(code==0?10:1);i++){if(PadDriverState()==PadDriver.Ready)return true;await Task.Delay(1000);}
     return false;
    });
   }
   if(IsDisposed||box.IsDisposed)return;
   later.Enabled=true;later.Text="Fechar";
   if(ready){
    ShowPadDriverState(PadDriver.Ready);
    Log("CONTROLE ViGEmBus pronto"+(padDriverTest?" (teste: nada foi instalado)":""));
    msg.Text="Pronto, o ViGEmBus está instalado. O bot já pode jogar.";install.Visible=false;return;
   }
   Log("CONTROLE ViGEmBus não ficou pronto (winget "+(code==null?"não encontrado":code.ToString())+")");
   msg.Text=code==null?"Este PC não tem o winget, o instalador do Windows. Baixe o ViGEmBus pela página oficial, instale e abra o bot de novo."
    :code==0?"A instalação terminou, mas o Windows ainda não liberou o controle. Reinicie o PC e abra o bot de novo."
    :"A instalação não foi concluída. Baixe o ViGEmBus pela página oficial, instale e abra o bot de novo.";
   page=true;install.Text="Abrir página oficial";install.Enabled=true;
  };
  box.Show(this);
 }
}
