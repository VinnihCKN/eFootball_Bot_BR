using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

// Nível da partida nos eventos de turnê (Config. do evento). Padrão: Lenda.
// Fica salvo em nivel.txt (0 = Iniciante … 6 = Lenda), na mesma ordem da lista do jogo.
partial class Hud {
 internal static readonly string[] LevelNames={"Iniciante","Amador","Normal","Profissional","Craque","Superastro","Lenda"};
 internal int eventLevel=LoadEventLevel();
 // Eventos de desafio ("Selecionar Nível da partida"): 6 linhas, Iniciante … Superastro. Padrão: Profissional.
 internal static readonly string[] ChallengeNames={"Iniciante","Amador","Normal","Profissional","Craque","Superastro"};
 internal int challengeLevel=LoadChallengeLevel();
 // Desafio temático: a lista só tem Normal, Craque e Lenda. Começa em Lenda; partida sem vitória
 // desce um nível (Craque, depois Normal). O nível vale para a conta até o evento terminar.
 static readonly string[] ThemeNames={"Normal","Craque","Lenda"};
 int themeRow=2;
 string themeKey="",themeChallenge="",nowChallenge="";
 bool inTheme;                  // a Config. do evento aberta é a do desafio temático
 bool themePlaying,themeOver;   // partida temática escolhida / já terminou
 string ThemeChoose(int row){
  ThemeAccount();
  if(themeChallenge!=nowChallenge)themeOver=false;   // outro desafio: o anterior foi vencido
  ThemeDrop();
  if(row!=themeRow)return row<themeRow?"B":"U";
  themeChallenge=nowChallenge;themePlaying=true;
  Log("NIVEL do desafio temático: "+ThemeNames[themeRow]);
  return "X";
 }
 // De volta ao mesmo desafio depois de uma partida: não venceu, desce um nível.
 void ThemeDrop(){
  ThemeAccount();
  if(themeOver&&themeFixed){   // nível fixo: não há para onde descer, só conta a derrota
   themeOver=false;themeLosses++;Log("DESAFIO temático sem vitória ("+themeLosses+"/"+ThemeTries+"), nível fixo");
   if(themeLosses>=ThemeTries)themeLeave=true;
   return;
  }
  if(themeOver&&themeRow>0){themeRow--;SaveTheme();Log("NIVEL do desafio temático: sem vitória em "+ThemeNames[themeRow+1]+", agora "+ThemeNames[themeRow]);}
  themeOver=false;
 }
 // Aviso "Falha ao concluir o desafio": vale também se o bot foi religado no meio da partida.
 bool failSeen;   // o aviso de derrota já desceu o nível desta partida
 void ThemeFailed(){
  ThemeAccount();
  themePlaying=false;themeOver=true;ThemeDrop();
 }
 // Evento com nível fixo (ex.: Legend: Elite Nations): a Config. do evento não tem a linha Nível. Depois de
 // ThemeTries partidas sem vitória na conta, o bot deixa o evento pendente e segue para os outros.
 const int ThemeTries=3;
 bool themeFixed,themeLeave,themeGaveUp;int themeLosses;
 System.Collections.Generic.HashSet<string> gaveUpKeys=new System.Collections.Generic.HashSet<string>();   // contas que desistiram nesta fila
 void ThemeClearLosses(){themeLosses=0;themeLeave=false;}
 string ThemeGiveUp(){
  ThemeClearLosses();themeGaveUp=true;markFocused=true;verified=false;
  Log("DESAFIO temático pendente: "+ThemeTries+" partidas sem vitória, seguindo para os outros eventos");
  Notify(Who()+"⏭ Desafio temático pendente: "+ThemeTries+" partidas sem vitória. O bot tenta de novo na próxima vez que você ativar.");
  return "D";
 }
 void ThemeReset(){ThemeClearLosses();themeRow=2;themeChallenge="";themePlaying=themeOver=false;SaveTheme();}
 // tema.txt: conta|nível|data. Assim o nível já rebaixado continua valendo se o bot for reaberto no meio do evento.
 static string ThemeFile{get{return DataFile("tema.txt");}}
 void SaveTheme(){
  try{
   if(themeRow==2)File.Delete(ThemeFile);
   else File.WriteAllText(ThemeFile,themeKey+"|"+themeRow+"|"+DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
  }catch{}
 }
 void ThemeAccount(){
  string key=playingKey??"";
  if(key==themeKey)return;
  themeKey=key;ThemeClearLosses();themeFixed=false;themeRow=2;themeChallenge="";themePlaying=themeOver=false;
  try{
   if(key==""||!File.Exists(ThemeFile))return;
   var p=File.ReadAllText(ThemeFile).Trim().Split((char)124);int row;DateTime at;
   if(p.Length==3&&p[0]==key&&int.TryParse(p[1],out row)&&row>=0&&row<2&&DateTime.TryParse(p[2],out at)&&(DateTime.Now-at).TotalDays<4){
    themeRow=row;Log("NIVEL do desafio temático: continua em "+ThemeNames[row]);
   }
  }catch{}
 }
 void ThemeMatchEnded(){if(themePlaying){themePlaying=false;themeOver=true;}}
 bool levelPicked;   // nesta visita à Config. do evento o nível já foi escolhido na lista
 Button levelBox;
 static string LevelFile{get{return DataFile("nivel.txt");}}
 // nivel.txt: linha 1 = nível da turnê (0–6), linha 2 = nível dos desafios (0–5).
 static string LevelLine(int i){try{if(File.Exists(LevelFile)){var l=File.ReadAllLines(LevelFile);if(l.Length>i)return l[i].Trim();}}catch{}return "";}
 static int LoadEventLevel(){int n;return int.TryParse(LevelLine(0),out n)&&n>=0&&n<=6?n:6;}
 static int LoadChallengeLevel(){int n;return int.TryParse(LevelLine(1),out n)&&n>=0&&n<=5?n:3;}
 void SaveLevels(){try{File.WriteAllLines(LevelFile,new[]{eventLevel.ToString(),challengeLevel.ToString()});}catch{}}
 internal void SetChallengeLevel(int n){
  if(n<0||n>5||n==challengeLevel)return;
  challengeLevel=n;SaveLevels();
  Log("NIVEL dos desafios: "+ChallengeNames[n]);
 }
 internal void SetEventLevel(int n){
  if(n<0||n>6||n==eventLevel)return;
  eventLevel=n;
  SaveLevels();
  if(levelBox!=null)levelBox.Text=LevelNames[n];
  Log("NIVEL da partida nos eventos: "+LevelNames[n]);
 }
 // Seletor de dificuldade com o mesmo tema do painel.
 sealed class LevelMenuRenderer:ToolStripProfessionalRenderer {
  readonly Hud hud;
  public LevelMenuRenderer(Hud owner){hud=owner;RoundedEdges=false;}
  protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
   using(var pen=new Pen(hud.edge))e.Graphics.DrawRectangle(pen,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
  }
  protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
   using(var b=new SolidBrush(e.Item.Selected?hud.edge:hud.card))
    e.Graphics.FillRectangle(b,0,0,e.Item.Width,e.Item.Height);
  }
  protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){
   bool chosen=(int)e.Item.Tag==hud.eventLevel;
   var rect=new Rectangle(10,0,e.Item.Width-34,e.Item.Height);
   var flags=TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
   TextRenderer.DrawText(e.Graphics,e.Text,e.TextFont,rect,chosen?hud.mint:Color.White,flags);
   if(chosen)TextRenderer.DrawText(e.Graphics,"✓",e.TextFont,new Rectangle(e.Item.Width-24,0,24,e.Item.Height),hud.mint,flags);
  }
 }
 void BuildLevelOption(Control parent){
  var menu=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=false,BackColor=card,
   Renderer=new LevelMenuRenderer(this),Padding=new Padding(3),AutoSize=false,Size=new Size(148,6+30*LevelNames.Length)};
  levelBox=new Button{Text=LevelNames[eventLevel],AccessibleName="Nível da turnê",FlatStyle=FlatStyle.Flat,
   Font=new Font("Segoe UI",9,FontStyle.Bold),Cursor=Cursors.Hand,BackColor=bgColor,ForeColor=mint,
   TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(8,0,24,0)};
  levelBox.SetBounds(132,99,148,31);Round(levelBox,8);
  levelBox.FlatAppearance.BorderSize=0;
  levelBox.FlatAppearance.MouseOverBackColor=edge;
  levelBox.FlatAppearance.MouseDownBackColor=card;
  levelBox.Paint+=(s,e)=>{
   var g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   bool open=menu.Visible;
   using(var path=Outline(levelBox.Width,levelBox.Height,8))
   using(var pen=new Pen(open||levelBox.Focused?mint:edge))g.DrawPath(pen,path);
   int x=levelBox.Width-18,y=levelBox.Height/2,d=open?-2:2;
   using(var pen=new Pen(levelBox.Enabled?mint:dim,2))
    g.DrawLines(pen,new[]{new Point(x-4,y-d),new Point(x,y+d),new Point(x+4,y-d)});
  };
  for(int i=0;i<LevelNames.Length;i++){
   var item=new ToolStripMenuItem(LevelNames[i]){Tag=i,AutoSize=false,Size=new Size(142,30),Font=levelBox.Font};
   item.Click+=(s,e)=>SetEventLevel((int)item.Tag);
   menu.Items.Add(item);
  }
  menu.Opened+=(s,e)=>{menu.Items[eventLevel].Select();levelBox.Invalidate();};
  menu.Closed+=(s,e)=>levelBox.Invalidate();
  levelBox.Click+=(s,e)=>menu.Show(levelBox,new Point(0,levelBox.Height+3));
  levelBox.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up){e.SuppressKeyPress=true;levelBox.PerformClick();}};
  levelBox.Disposed+=(s,e)=>menu.Dispose();
  Txt(parent,"Nível da turnê",18,99,111,31,10,FontStyle.Bold,Color.White).TextAlign=ContentAlignment.MiddleLeft;
  parent.Controls.Add(levelBox);
 }
}
