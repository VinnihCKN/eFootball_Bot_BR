using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Hud {
 sealed class Profile {
  public string Platform,Name,State,Key,Login;
  public bool Active;
  public Profile(string service,string name,string state,bool active=false){
   Platform=service;Name=name;State=state;Active=active;
  }
 }
 // Pasta da Steam: a do usuário do Windows ou, se faltar, a da instalação no PC.
 static string SteamDir(){
  var user=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
  if(!string.IsNullOrEmpty(user)&&Directory.Exists(user))return user;
  foreach(var key in new[]{@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam"}){
   var pc=Registry.GetValue(key,"InstallPath",null) as string;
   if(!string.IsNullOrEmpty(pc)&&Directory.Exists(pc))return pc;
  }
  return null;
 }
 // Programa aberto como administrador nega a consulta (Win32Exception): se está na lista, está aberto.
 static bool Alive(Process p){
  try{return !p.HasExited;}catch(System.ComponentModel.Win32Exception){return true;}
 }
 // Por que a lista da Steam veio vazia, para aparecer na aba Contas e no evento.log.
 static string SteamEmptyReason(){
  var dir=SteamDir();
  if(dir==null)return "Steam não encontrada neste usuário do Windows";
  if(!File.Exists(Path.Combine(dir,"config","loginusers.vdf")))return "Entre na Steam uma vez neste PC";
  return "Nenhuma conta salva na Steam";
 }
 static string lastSteamProblem="";
 static void NoteSteamProblem(string why){   // só quando muda: a consulta repete a cada 10 s
  if(why==lastSteamProblem)return;
  lastSteamProblem=why;
  LogFromAnyThread(why==""?"CONTAS Steam: leitura normalizada":"CONTAS Steam: "+why);
 }
 static List<Profile> ReadSteamProfiles(){
  var list=new List<Profile>();
  const string steam=@"HKEY_CURRENT_USER\Software\Valve\Steam";
  var path=SteamDir();
  if(string.IsNullOrEmpty(path))return list;
  var file=Path.Combine(path,"config","loginusers.vdf");
  if(!File.Exists(file))return list;
  uint session=unchecked((uint)Convert.ToInt32(Registry.GetValue(steam+@"\ActiveProcess","ActiveUser",0)));
  int pid=Convert.ToInt32(Registry.GetValue(steam+@"\ActiveProcess","pid",0));
  bool open=false;
  if(pid>0)try{
   using(var proc=Process.GetProcessById(pid))
    open=proc.ProcessName.Equals("steam",StringComparison.OrdinalIgnoreCase)&&Alive(proc);
  }catch(ArgumentException){}
  using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
  using(var reader=new StreamReader(stream,Encoding.UTF8,true)){
   string line,id=null,name=null,login=null;bool remember=false;
   while((line=reader.ReadLine())!=null){
    var record=Regex.Match(line,"^\\s*\"(7656[0-9]{13})\"\\s*$");
    if(record.Success){id=record.Groups[1].Value;name=login=null;remember=false;continue;}
    if(id==null)continue;
    var account=Regex.Match(line,@"^\s*""AccountName""\s+""([^""]+)""",RegexOptions.IgnoreCase);
    if(account.Success)login=account.Groups[1].Value;
    // "Lembrar senha" na Steam: só essas contas entram sozinhas, sem digitar senha
    if(Regex.IsMatch(line,@"^\s*""RememberPassword""\s+""1""",RegexOptions.IgnoreCase))remember=true;
    var nick=Regex.Match(line,"^\\s*\"PersonaName\"\\s+\"(.*)\"\\s*$",RegexOptions.IgnoreCase);
    if(nick.Success)name=nick.Groups[1].Value.Replace("\\\"","\"").Replace("\\\\","\\");
    if(line.Trim()!="}")continue;
    bool active=open&&session!=0&&ulong.Parse(id)==76561197960265728UL+session;
    string display=string.IsNullOrWhiteSpace(name)?"Perfil Steam":name;
    bool auto=remember||active;   // conta já aberta não precisa trocar
    list.Add(new Profile("STEAM   •   ID final "+id.Substring(id.Length-4),display,
      active?"Conectada":!auto?"Senha não salva":open&&session==0?"Não confirmada":"Salva",active){Key=auto?"steam:"+id:null,Login=login});
    id=null;
   }
  }
  return list;
 }
 static Profile ReadXboxProfile(){
  const string service="XBOX";
  // Conta Xbox conectada no Windows: fica gravada no registro, mesmo com o aplicativo Xbox fechado.
  try{
   using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\XboxLive")){
    var tag=k==null?null:k.GetValue("Gamertag") as string;
    if(!string.IsNullOrWhiteSpace(tag)){
     var shown=k.GetValue("UniqueModernGamertag") as string;
     return new Profile(service,string.IsNullOrWhiteSpace(shown)?tag:shown,"Conectada",true){Key="xbox:"+tag};
    }
   }
  }catch{}
  var condition=new PropertyCondition(AutomationElement.AutomationIdProperty,"ProfileSettingsButton_MainButton");
  foreach(string host in new[]{"ApplicationFrameHost","XboxPcApp"}){
   foreach(var proc in Process.GetProcessesByName(host))using(proc){
    var windows=AutomationElement.RootElement.FindAll(TreeScope.Children,
       new PropertyCondition(AutomationElement.ProcessIdProperty,proc.Id));
    foreach(AutomationElement window in windows){
     if(host=="ApplicationFrameHost"&&!string.Equals(window.Current.Name,"Xbox",StringComparison.OrdinalIgnoreCase))continue;
     var profile=window.FindFirst(TreeScope.Descendants,condition);
     if(profile==null)continue;
     using(var owner=Process.GetProcessById(profile.Current.ProcessId))
      if(!string.Equals(owner.ProcessName,"XboxPcApp",StringComparison.OrdinalIgnoreCase))continue;
     string label=profile.Current.Name.Trim();
     var match=Regex.Match(label,@"(?:–|—|-)\s*(.+?)\s+(?:entrou|signed in)\s*\.?$",RegexOptions.IgnoreCase);
     if(match.Success&&!match.Groups[1].Value.Contains("@"))
      return new Profile(service,match.Groups[1].Value,"Conectada",true){Key="xbox:"+match.Groups[1].Value};
     if(Regex.IsMatch(label,@"\b(entrar|sign in)\b",RegexOptions.IgnoreCase))
      return new Profile(service,"Entre no aplicativo Xbox","Desconectada");
    }
   }
  }
  return new Profile(service,"Abra o aplicativo Xbox","Não confirmada");
 }

 // Contas marcadas ficam salvas em contas.txt (só os identificadores, nenhuma senha).
 // Sem o arquivo, todas as contas que entram sozinhas vêm marcadas.
 static string SelectionFile{get{return Path.Combine(Application.StartupPath,"contas.txt");}}
 bool selectionLoaded,selectAllNew;
 void LoadSelection(){
  selectionLoaded=true;
  try{
   if(!File.Exists(SelectionFile)){selectAllNew=true;return;}
   foreach(var l in File.ReadAllLines(SelectionFile))if(l.Trim()!="")bonusSelection.Add(l.Trim());
  }catch{}
 }
 void SaveSelection(){
  try{File.WriteAllLines(SelectionFile,bonusSelection);}catch{}
 }
 Action showAccounts;
 Panel accountRows;
 Label accountTime;
 Button refreshAccounts;
 readonly Timer accountTimer=new Timer();
 bool readingAccounts;
 Button AccountButton(Control parent,string text,int x,int y,int w){
  var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=edge,ForeColor=Color.White,
    Font=new Font("Segoe UI",10,FontStyle.Bold),Cursor=Cursors.Hand};
  b.FlatAppearance.BorderSize=0;b.SetBounds(x,y,w,36);Round(b,10);parent.Controls.Add(b);return b;
 }
 void BuildAccountTabs(Panel live,Panel history){
  var main=AccountButton(this,"Painel",336,20,90);
  var accounts=AccountButton(this,"Contas",432,20,96);
  var page=Card(20,80,544,500,null);
  Txt(page,"Contas",20,18,150,36,17,FontStyle.Bold,Color.White);
  refreshAccounts=AccountButton(page,"Atualizar",402,18,122);
  var resetEvents=AccountButton(page,"Resetar eventos",232,18,164);
  resetEvents.Click+=(s,e)=>ResetEventsDone();
  Txt(page,"Selecione as contas para receber o bônus de login.",20,61,500,26,10,FontStyle.Regular,dim);
  accountRows=new Panel{AutoScroll=true,BackColor=card};
  accountRows.SetBounds(20,92,504,228);page.Controls.Add(accountRows);
  accountTime=Txt(page,"Consultando contas…",20,320,504,22,9,FontStyle.Regular,dim);
  BuildBonusControls(page);
  Action<bool> select=show=>{
   live.Visible=history.Visible=!show;page.Visible=show;
   main.BackColor=show?edge:mint;main.ForeColor=show?Color.White:bgColor;
   accounts.BackColor=show?mint:edge;accounts.ForeColor=show?bgColor:Color.White;
   accountTimer.Enabled=show;
   if(show){page.BringToFront();if(!bonusBusy)RefreshAccounts();}
  };
  showAccounts=()=>{if(!page.Visible)select(true);};
  main.Click+=(s,e)=>select(false);accounts.Click+=(s,e)=>select(true);
  refreshAccounts.Click+=(s,e)=>RefreshAccounts();
  accountTimer.Interval=10000;accountTimer.Tick+=(s,e)=>RefreshAccounts();
  FormClosed+=(s,e)=>accountTimer.Dispose();
  Shown+=(s,e)=>RefreshAccounts();   // já lê as contas ao abrir, sem precisar entrar na aba
  Shown+=(s,e)=>StartRemote();       // acesso pelo celular (Tailscale)
  select(false);
 }
 // Botão "Resetar eventos": apaga as marcas de "eventos da semana feitos" (eventos.txt) e os cartões
 // lembrados como concluídos, para o bot voltar a procurar eventos em todas as contas.
 // Guarda uma cópia em eventos.bak.txt antes de apagar.
 void ResetEventsDone(){
  if(running||bonusBusy){MessageBox.Show(this,"Desative o bot antes de resetar os eventos.","Resetar eventos",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
  if(MessageBox.Show(this,"Apagar a marca de \"eventos da semana feitos\" de todas as contas?\nNa próxima coleta o bot volta a procurar eventos em cada conta.",
    "Resetar eventos",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
  try{
   if(File.Exists(EventFile)){
    File.Copy(EventFile,Path.Combine(Application.StartupPath,"eventos.bak.txt"),true);
    File.Delete(EventFile);
   }
  }catch(Exception ex){MessageBox.Show(this,"Não consegui apagar o eventos.txt.\n"+ex.Message,"Resetar eventos",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
  doneCards.Clear();markFocused=false;
  Log("EVENTOS contagem resetada: todas as contas vão procurar eventos de novo (cópia em eventos.bak.txt)");
  RefreshAccounts();
 }
 void RefreshAccounts(){
  if(readingAccounts||IsDisposed||bonusBusy)return;
  readingAccounts=true;refreshAccounts.Enabled=false;
  Task.Run(()=>{
    List<Profile> result;
    try{
     result=ReadSteamProfiles();
     string empty=result.Count==0?SteamEmptyReason():"";
     NoteSteamProblem(empty);
     if(empty!="")result.Add(new Profile("STEAM",empty,"Sem dados"));
    }catch(Exception ex){
     NoteSteamProblem("erro ao ler as contas: "+ex.GetType().Name+" "+ex.Message);
     result=new List<Profile>{new Profile("STEAM","Erro ao ler as contas (veja o evento.log)","Indisponível")};
    }
    try{result.Add(ReadXboxProfile());}
    catch{result.Add(new Profile("XBOX","Confira o aplicativo Xbox","Não confirmada"));}
    try{BeginInvoke(new Action(()=>DisplayProfiles(result)));}
    catch(InvalidOperationException){ /* Janela fechada durante a consulta. */ }
  });
 }
 void DisplayProfiles(List<Profile> rows){
  if(IsDisposed||Disposing)return;
  try{
   if(bonusBusy)return;
   currentProfiles=rows;
   if(!selectionLoaded)LoadSelection();
   if(selectAllNew){   // primeira vez: marca todas as contas que entram sozinhas
    foreach(var row in rows)if(row.Key!=null)bonusSelection.Add(row.Key);
    selectAllNew=false;SaveSelection();
   }
   accountRows.SuspendLayout();
   while(accountRows.Controls.Count>0)accountRows.Controls[0].Dispose();
   bonusBadges.Clear();
   int y=0;
   foreach(var row in rows){
    int width=rows.Count>3?478:504;
    var box=new Panel{BackColor=bgColor};box.SetBounds(0,y,width,70);Round(box,10);accountRows.Controls.Add(box);
    Txt(box,row.Platform,50,6,width-64,21,9,FontStyle.Bold,dim);
    var nick=Txt(box,row.Name,50,29,width-222,34,12,FontStyle.Bold,Color.White);
    nick.UseMnemonic=false;
    var badge=Txt(box,(row.Active?"●  ":"")+row.State,width-166,20,150,32,10,FontStyle.Bold,row.Active?mint:dim);
    badge.TextAlign=ContentAlignment.MiddleRight;
    if(row.Key!=null){
     bonusBadges[row.Key]=badge;
     string doneAt=DoneSummary(row.Key),old;
     // os checks somem sozinhos na virada (23h para o login; dom 23h / qui 8h para os eventos)
     if(bonusResults.TryGetValue(row.Key,out old)&&old.StartsWith("✓")&&doneAt==null)bonusResults.Remove(row.Key);
     if(doneAt!=null)ShowBonusResult(row,doneAt);
     else if(bonusResults.ContainsKey(row.Key))ShowBonusResult(row,bonusResults[row.Key]);
    }
    var pick=new CheckBox{Enabled=row.Key!=null,Checked=row.Key!=null&&bonusSelection.Contains(row.Key),AccessibleName="Selecionar "+row.Name};
    pick.SetBounds(17,20,30,30);box.Controls.Add(pick);
    pick.CheckedChanged+=(s,e)=>{if(pick.Checked)bonusSelection.Add(row.Key);else bonusSelection.Remove(row.Key);SaveSelection();UpdateBonusLabel();};
    y+=76;
   }
   accountRows.ResumeLayout();UpdateBonusLabel();
   accountTime.Text="Atualizado às "+DateTime.Now.ToString("HH:mm:ss")+"   •   Consulta automática a cada 10 segundos";
  }finally{readingAccounts=false;if(!IsDisposed&&!Disposing)refreshAccounts.Enabled=!bonusBusy;}
 }
}


