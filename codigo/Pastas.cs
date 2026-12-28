using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

// Onde fica cada coisa: imagens\ (recortes das telas), bibliotecas\ (ViGEm), dados\ (contas, coletas,
// Telegram… só deste PC) e logs\ (registro, capturas e resultados de teste).
partial class Hud {
 static readonly string[] DataNames={"contas.txt","coletas.txt","eventos.txt","eventos.bak.txt","tema.txt","nivel.txt","resumo.txt","telegram.txt"};
 static readonly string[] LogNames={"evento.log","evento.old.log","teste.txt","abertura-teste.txt","periodos-teste.txt","contas-teste.txt"};
 // Se o arquivo ainda estiver só na pasta principal (não deu para mover), continua usando o de lá.
 static string FileIn(string folder,string name){
  string root=Path.Combine(Application.StartupPath,name),path=Path.Combine(Application.StartupPath,folder,name);
  if(!File.Exists(path)&&File.Exists(root))return root;
  try{Directory.CreateDirectory(Path.Combine(Application.StartupPath,folder));}catch{}
  return path;
 }
 static string DataFile(string name){return FileIn("dados",name);}
 static string LogFile(string name){return FileIn("logs",name);}

 // Até a 1.77 esses arquivos ficavam soltos na pasta principal: leva cada um para a subpasta, sem apagar nada.
 // Se já houver um na subpasta, vale o mais novo e o outro fica guardado como "nome.antigo-data.txt".
 internal static void MoveOldFiles(){
  foreach(var n in DataNames)MoveOld("dados",n);
  foreach(var n in LogNames)MoveOld("logs",n);
 }
 static void MoveOld(string folder,string name){
  try{
   string root=Path.Combine(Application.StartupPath,name),dir=Path.Combine(Application.StartupPath,folder),path=Path.Combine(dir,name);
   if(!File.Exists(root))return;
   Directory.CreateDirectory(dir);
   if(File.Exists(path)){
    string kept=Path.Combine(dir,Path.GetFileNameWithoutExtension(name)+".antigo-"+DateTime.Now.ToString("yyyyMMdd-HHmmssfff")+Path.GetExtension(name));
    if(File.GetLastWriteTimeUtc(root)<=File.GetLastWriteTimeUtc(path)){File.Move(root,kept);return;}
    File.Move(path,kept);
   }
   File.Move(root,path);
  }catch(Exception ex){Log("PASTAS não consegui mover "+name+": "+ex.Message);}
 }
}

// Entrada do programa. Fica fora da Hud porque a DLL do ViGEm está em bibliotecas\ e o Windows
// precisa saber disso antes de carregar qualquer parte da Hud.
static class Inicio {
 [STAThread]static int Main(string[] args){
  if(args.Length>0&&args[0]=="carregando")return Carregando.RunCopy(args);
  if(args.Length==0&&!Carregando.Start())return 0;   // já está abrindo: não abre outro
  AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
   var dll=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"bibliotecas",new AssemblyName(e.Name).Name+".dll");
   return File.Exists(dll)?Assembly.LoadFrom(dll):null;
  };
  try{return Open(args);}finally{Carregando.Finish();}
 }
 [MethodImpl(MethodImplOptions.NoInlining)]static int Open(string[] args){
  if(args.Length==0||args[0]!="guard")Hud.MoveOldFiles();
  return Hud.Run(args);
 }
}
