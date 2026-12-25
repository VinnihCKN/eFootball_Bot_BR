using System;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Hud {
 // Versão do bot: o compilar.cmd grava dados\versao.txt (nº de commits e commit/data) no momento da compilação.
 // Na tela o número vira 1.N (60 → 1.60). A checagem de atualização compara commits, não esse número.
 // Depois de abrir, confere no GitHub se há versão mais nova.
 Label versionLabel;
 string versionHash="";
 internal string versionText="Versão desconhecida";
 void BuildVersionLabel(){
  try{
   var lines=File.ReadAllLines(Path.Combine(Application.StartupPath,"dados","versao.txt"));
   var parts=lines.Length>1?lines[1].Split('|'):new string[0];
   if(lines.Length>1&&parts.Length==2){
    versionHash=parts[0].Trim();
    versionText="Versão 1."+lines[0].Trim()+" • "+versionHash+" • "+parts[1].Trim();
   }
  }catch{}
  versionLabel=Txt(this,versionText,70,61,500,17,8,FontStyle.Regular,dim);
  Shown+=async(s,e)=>{Log("VERSAO "+versionText);await CheckVersion();};
  BuildPadDriverLabel();
 }
 async Task CheckVersion(){
  var status=Environment.GetEnvironmentVariable("EFOOTBALL_CHECKED");
  if(status!=null){
   bool ok=status=="ok";
   versionText+=ok?" • ✓ última versão":(status=="offline"?" • GitHub indisponível":status=="acesso"?" • GitHub sem acesso":" • atualização pendente");
   versionLabel.ForeColor=ok?mint:orange;
   versionLabel.Text=versionText;
   Log("VERSAO "+versionText);
   return;
  }
  if(versionHash=="")return;
  string[] count=null;
  try{
   await Task.Run(()=>{
    if(RunGit(UpdateFetchSilent,60000)[0]!="0")return;
    count=RunGit("rev-list --count "+versionHash+".."+UpdateRef,8000);
   });
  }catch{}
  int n;
  if(count==null||count[0]!="0"||!int.TryParse(count[1],out n))return;
  if(n==0){versionText+=" • ✓ última versão";versionLabel.ForeColor=mint;}
  else{versionText+=" • "+n+(n==1?" atualização nova":" atualizações novas")+" no GitHub";versionLabel.ForeColor=orange;}
  versionLabel.Text=versionText;
  Log("VERSAO "+versionText);
 }
}
