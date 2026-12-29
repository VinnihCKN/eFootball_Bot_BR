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
 static string SelectionFile{get{return DataFile("contas.txt");}}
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

 ListBox accountRows;
 void ToggleProfile(int index){
  if(bonusBusy||index<0||index>=currentProfiles.Count)return;
  string key=currentProfiles[index].Key;
  if(key==null)return;
  if(!bonusSelection.Remove(key))bonusSelection.Add(key);
  SaveSelection();UpdateBonusLabel();
  accountRows.Invalidate(accountRows.GetItemRectangle(index));
 }
 void BuildProfileList(Panel page){
  accountRows=new ListBox{BorderStyle=BorderStyle.None,BackColor=card,IntegralHeight=false,
   DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=72,AccessibleName="Contas disponíveis",
   AccessibleDescription="Use as setas e a barra de espaço para marcar ou desmarcar uma conta."};
  accountRows.SetBounds(16,78,512,288);page.Controls.Add(accountRows);
  var nameFont=new Font("Segoe UI",11,FontStyle.Bold);
  var small=new Font("Segoe UI",8,FontStyle.Bold);
  var detail=new Font("Segoe UI",9);
  accountRows.Disposed+=(s,e)=>{nameFont.Dispose();small.Dispose();detail.Dispose();};
  accountRows.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)ToggleProfile(accountRows.IndexFromPoint(e.Location));};
  accountRows.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Space){e.SuppressKeyPress=true;ToggleProfile(accountRows.SelectedIndex);}};
  accountRows.MouseMove+=(s,e)=>{
   int i=accountRows.IndexFromPoint(e.Location);
   accountRows.Cursor=i>=0&&i<currentProfiles.Count&&currentProfiles[i].Key!=null?Cursors.Hand:Cursors.Default;
  };
  accountRows.DrawItem+=(s,e)=>{
   if(e.Index<0||e.Index>=currentProfiles.Count)return;
   var row=currentProfiles[e.Index];
   bool on=row.Key!=null&&bonusSelection.Contains(row.Key);
   var g=e.Graphics;var state=g.Save();
   try{
    g.TranslateTransform(e.Bounds.X,e.Bounds.Y);
    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    int w=e.Bounds.Width;
    using(var b=new SolidBrush(card))g.FillRectangle(b,0,0,w,72);
    using(var shape=Outline(w,66,10))
    using(var fill=new SolidBrush(on?Color.FromArgb(27,45,68):bgColor))
    using(var line=new Pen((e.State&DrawItemState.Focus)!=0?mint:edge)){
     g.FillPath(fill,shape);g.DrawPath(line,shape);
    }
    using(var pen=new Pen(on?mint:row.Key==null?edge:dim,1.6f))g.DrawEllipse(pen,14,23,19,19);
    if(on){
     using(var b=new SolidBrush(mint))g.FillEllipse(b,14,23,19,19);
     using(var p=new Pen(bgColor,2.2f))g.DrawLines(p,new[]{new Point(18,32),new Point(22,36),new Point(29,29)});
    }
    var flags=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.PreserveGraphicsTranslateTransform|TextFormatFlags.PreserveGraphicsClipping;
    string result=null;
    if(row.Key!=null)bonusResults.TryGetValue(row.Key,out result);
    int right=result==null?130:192;
    TextRenderer.DrawText(g,row.Platform,small,new Rectangle(44,9,w-right-52,18),on?mint:dim,flags|TextFormatFlags.SingleLine);
    TextRenderer.DrawText(g,row.Name,nameFont,new Rectangle(44,28,w-right-52,28),row.Key==null?dim:Color.White,flags|TextFormatFlags.SingleLine);
    string caption=row.State+(result==null?"":"\n"+result);
    Color tone=result==null?(row.Active?mint:dim):result.StartsWith("✓")||result=="Bônus confirmado"?mint:orange;
    var font=result==null?detail:small;
    var align=flags|TextFormatFlags.Right|TextFormatFlags.WordBreak;
    int h=Math.Min(60,TextRenderer.MeasureText(g,caption,font,new Size(right,100),align).Height);
    TextRenderer.DrawText(g,caption,font,new Rectangle(w-right-12,(66-h)/2,right,h),tone,align);
   }finally{g.Restore(state);}
  };
 }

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
  var page=Card(20,80,544,510,null);
  Txt(page,"Contas",20,18,150,36,17,FontStyle.Bold,Color.White);
  refreshAccounts=AccountButton(page,"Atualizar",402,18,122);
  var resetEvents=AccountButton(page,"Resetar eventos",232,18,164);
  resetEvents.Click+=(s,e)=>ResetEventsDone();
  Txt(page,"Clique em uma conta para marcar ou desmarcar.",16,52,510,22,9,FontStyle.Regular,dim);
  BuildProfileList(page);
  accountTime=Txt(page,"Consultando contas…",16,368,512,22,9,FontStyle.Regular,dim);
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
    File.Copy(EventFile,DataFile("eventos.bak.txt"),true);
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
     result=new List<Profile>{new Profile("STEAM","Erro ao ler as contas (veja logs\\evento.log)","Indisponível")};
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
   int top=Math.Max(0,accountRows.TopIndex);
   string anchor=top<currentProfiles.Count?currentProfiles[top].Key:null;
   currentProfiles=rows;
   if(!selectionLoaded)LoadSelection();
   if(selectAllNew){   // primeira vez: marca todas as contas que entram sozinhas
    foreach(var row in rows)if(row.Key!=null)bonusSelection.Add(row.Key);
    selectAllNew=false;SaveSelection();
   }
   var daily=ReadDone();var events=ReadEventsDone();
   bool changed=accountRows.Items.Count!=rows.Count;
   for(int i=0;i<rows.Count;i++){
    var row=rows[i];
    if(!changed&&(string)accountRows.Items[i]!=row.Name)changed=true;
    if(row.Key==null)continue;
    string old,done=DoneSummary(row.Key,daily,events);
    if(done!=null)bonusResults[row.Key]=done;
    else if(bonusResults.TryGetValue(row.Key,out old)&&old.StartsWith("✓"))bonusResults.Remove(row.Key);
   }
   if(changed){
    int index=anchor==null?-1:rows.FindIndex(r=>r.Key==anchor);
    accountRows.BeginUpdate();
    try{
     accountRows.Items.Clear();
     accountRows.Items.AddRange(rows.ConvertAll(r=>r.Name).ToArray());
     if(rows.Count>0)accountRows.TopIndex=Math.Min(index<0?top:index,Math.Max(0,rows.Count-accountRows.ClientSize.Height/accountRows.ItemHeight));
    }finally{accountRows.EndUpdate();}
   }
   accountRows.Invalidate();UpdateBonusLabel();
   accountTime.Text="Última atualização às "+DateTime.Now.ToString("HH:mm:ss")+"   •   Atualização automática a cada 10 s";
  }finally{readingAccounts=false;if(!IsDisposed&&!Disposing)refreshAccounts.Enabled=!bonusBusy;}
 }
}


