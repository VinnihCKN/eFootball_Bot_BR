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
  if(themeOver&&themeRow>0){themeRow--;SaveTheme();Log("NIVEL do desafio temático: sem vitória em "+ThemeNames[themeRow+1]+", agora "+ThemeNames[themeRow]);}
  themeOver=false;
 }
 // Aviso "Falha ao concluir o desafio": vale também se o bot foi religado no meio da partida.
 bool failSeen;   // o aviso de derrota já desceu o nível desta partida
 void ThemeFailed(){
  ThemeAccount();
  themePlaying=false;themeOver=true;ThemeDrop();
 }
 void ThemeReset(){themeRow=2;themeChallenge="";themePlaying=themeOver=false;SaveTheme();}
 // tema.txt: conta|nível|data. Assim o nível já rebaixado continua valendo se o bot for reaberto no meio do evento.
 static string ThemeFile{get{return Path.Combine(Application.StartupPath,"tema.txt");}}
 void SaveTheme(){
  try{
   if(themeRow==2)File.Delete(ThemeFile);
   else File.WriteAllText(ThemeFile,themeKey+"|"+themeRow+"|"+DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
  }catch{}
 }
 void ThemeAccount(){
  string key=playingKey??"";
  if(key==themeKey)return;
  themeKey=key;themeRow=2;themeChallenge="";themePlaying=themeOver=false;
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
 ComboBox levelBox;
 static string LevelFile{get{return Path.Combine(Application.StartupPath,"nivel.txt");}}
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
  if(levelBox!=null&&levelBox.SelectedIndex!=n)levelBox.SelectedIndex=n;
  Log("NIVEL da partida nos eventos: "+LevelNames[n]);
 }
 // Lista ao lado de "Evento semanal".
 void BuildLevelOption(Control parent){
  levelBox=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,Font=new Font("Segoe UI",9),Cursor=Cursors.Hand};
  levelBox.Items.AddRange(LevelNames);
  levelBox.SelectedIndex=eventLevel;
  levelBox.SetBounds(138,35,136,24);
  levelBox.BackColor=bgColor;levelBox.ForeColor=mint;
  Txt(parent,"Nível da turnê",14,37,120,22,9,FontStyle.Regular,dim);
  levelBox.SelectedIndexChanged+=(s,e)=>SetEventLevel(levelBox.SelectedIndex);
  parent.Controls.Add(levelBox);levelBox.BringToFront();
  new ToolTip().SetToolTip(levelBox,"Nível da partida nos eventos (padrão Lenda)");
 }
}
