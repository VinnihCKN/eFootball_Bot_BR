using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

// Botão "Atualizar" da HUD: confere no GitHub se há versão nova. Se houver, fecha o bot e roda o
// iniciar.cmd, que baixa, recompila e abre de novo. Contas e checks deste PC não são tocados.
partial class Hud {
 Button updateButton;
 // Endereço fixo, para não depender dos nomes dos remotos de cada PC. O iniciar.cmd usa o mesmo endereço e a mesma referência.
 const string UpdateUrl="https://github.com/VinnihCKN/eFootball_Bot_BR.git";
 const string UpdateRef="refs/atualizacao/main";
 const string UpdateFetch="-c http.connectTimeout=5 fetch --quiet "+UpdateUrl+" +refs/heads/main:"+UpdateRef;
 const string UpdateFetchSilent="-c credential.interactive=false "+UpdateFetch;   // nunca abre a janela de login

 // O GitHub respondeu mas não liberou o repositório (sem login neste PC, ou login de outra conta).
 static bool AccessDenied(string error){
  foreach(var s in new[]{"Authentication failed","could not read","unable to get password","Cannot prompt","Repository not found","not found","error: 401","error: 403"})
   if(error.IndexOf(s,StringComparison.OrdinalIgnoreCase)>=0)return true;
  return false;
 }

 static string[] RunGit(string args,int timeoutMs){
  var psi=new ProcessStartInfo("git",args){WorkingDirectory=Application.StartupPath,UseShellExecute=false,
   RedirectStandardOutput=true,RedirectStandardError=true,CreateNoWindow=true};
  psi.EnvironmentVariables["GIT_TERMINAL_PROMPT"]="0";
  using(var p=Process.Start(psi)){
   var outTask=p.StandardOutput.ReadToEndAsync();var errTask=p.StandardError.ReadToEndAsync();
   if(!p.WaitForExit(timeoutMs)){try{p.Kill();}catch{}return new[]{"-1","","Tempo esgotado"};}
   return new[]{p.ExitCode.ToString(),outTask.Result.Trim(),errTask.Result.Trim()};
  }
 }
 // Commit gravado no dados\versao.txt pelo compilar.cmd (2ª linha, antes do "|"); vazio se não houver.
 static string CompiledHash(){
  try{
   var lines=File.ReadAllLines(Path.Combine(Application.StartupPath,"dados","versao.txt"));
   return lines.Length>1?lines[1].Split('|')[0].Trim():"";
  }catch{return "";}
 }
 internal static bool UpdateBeforeOpen(){
  if(Environment.GetEnvironmentVariable("EFOOTBALL_CHECKED")!=null)return false;
  try{
   var starter=Path.Combine(Application.StartupPath,"iniciar.cmd");
   if(!File.Exists(starter))return false;
   string result="offline";
   var fetch=RunGit(UpdateFetchSilent,15000);
   if(fetch[0]!="0"){if(AccessDenied(fetch[2]))result="acesso";}
   else{
    result="pending";
    var head=RunGit("rev-parse HEAD",3000);
    var remote=RunGit("rev-parse "+UpdateRef,3000);
    if(head[0]=="0" && remote[0]=="0"){
     // Código igual ao do GitHub mas o executável foi compilado de outro commit (ex.: commit feito neste PC):
     // roda o iniciar.cmd mesmo assim, para recompilar.
     bool stale=head[1]==remote[1]&&CompiledHash()!=RunGit("log -1 --format=%h",3000)[1];
     if(head[1]==remote[1]&&!stale)result="ok";
     else if(stale||RunGit("merge-base --is-ancestor HEAD "+UpdateRef,3000)[0]=="0"){
      var psi=new ProcessStartInfo("cmd.exe","/d /c \"\""+starter+"\" aguardar recebido\""){
       WorkingDirectory=Application.StartupPath,UseShellExecute=false,CreateNoWindow=true};
      var updater=Process.Start(psi);
      if(updater!=null){Carregando.HandOver(updater.Id);return true;}
     }
    }
   }
   Environment.SetEnvironmentVariable("EFOOTBALL_CHECKED",result);
  }catch{Environment.SetEnvironmentVariable("EFOOTBALL_CHECKED","offline");}
  return false;
 }
 void BuildUpdateButton(){
  updateButton=AccountButton(this,"Atualizar bot",534,20,136);
  updateButton.Click+=async(s,e)=>{
   if(running||bonusBusy){MessageBox.Show(this,"Desative antes de atualizar.","Atualizar",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
   updateButton.Enabled=false;updateButton.Text="Verificando…";
   string[] fetch=null,count=null;string problem=null;
   try{
    await Task.Run(()=>{
     if(RunGit("rev-parse --is-inside-work-tree",8000)[0]!="0"){problem="Esta pasta não veio do GitHub (git clone). Baixe pelo repositório para usar o Atualizar.";return;}
     // Aqui o usuário está na frente do PC: se faltar o login, a janela do Git pode abrir (até 3 min).
     fetch=RunGit(UpdateFetch,180000);
     if(fetch[0]!="0"){
      problem=(AccessDenied(fetch[2])?"O GitHub não liberou o acesso ao repositório. Tente de novo mais tarde."
       :"Não consegui falar com o GitHub. Confira a internet.")+"\n"+fetch[2];
      return;
     }
     count=RunGit("rev-list --count HEAD.."+UpdateRef,8000);
    });
   }catch(System.ComponentModel.Win32Exception){problem="O Git não está instalado neste PC.";}
   catch(Exception ex){problem=ex.Message;}
   finally{updateButton.Enabled=true;updateButton.Text="Atualizar bot";}
   if(problem!=null){Log("ATUALIZAR "+problem.Replace("\n"," "));MessageBox.Show(this,problem,"Atualizar",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
   int n;int.TryParse(count[1],out n);
   if(n<=0){Log("ATUALIZAR já está na versão mais nova");MessageBox.Show(this,"Já está na versão mais nova.","Atualizar",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
   var starter=Path.Combine(Application.StartupPath,"iniciar.cmd");
   if(!File.Exists(starter)){MessageBox.Show(this,"Não achei o iniciar.cmd nesta pasta.","Atualizar",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
   if(MessageBox.Show(this,n+(n==1?" atualização nova.":" atualizações novas.")+"\nO bot vai fechar, atualizar e abrir de novo sozinho. Continuar?",
     "Atualizar",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   Log("ATUALIZAR "+n+" atualização(ões): fechando para atualizar");
   Process.Start(new ProcessStartInfo("cmd.exe","/c \"\""+starter+"\" aguardar\""){WorkingDirectory=Application.StartupPath,UseShellExecute=false});
   Close();
  };
 }
}
