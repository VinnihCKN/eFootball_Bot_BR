using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using Microsoft.Win32;

partial class Hud {
 // Logo depois de fechar o jogo, o Windows ainda o considera aberto e recusa o jogo e o configurador:
 // "Este jogo já está em execução… deve estar pronto em alguns instantes" (0x800705b4). Fecha o aviso; quem chamou tenta de novo.
 static bool XboxRefused(){
  bool refused=false;
  foreach(var p in Process.GetProcessesByName("gamingservicesui"))using(p){
   try{
    if(p.MainWindowHandle==IntPtr.Zero)continue;
    foreach(AutomationElement e in AutomationElement.FromHandle(p.MainWindowHandle).FindAll(TreeScope.Descendants,Condition.TrueCondition)){
     string n=e.Current.Name??"";
     if(n.IndexOf("0x800705b4",StringComparison.OrdinalIgnoreCase)<0&&n.IndexOf("já está em execução",StringComparison.OrdinalIgnoreCase)<0)continue;
     refused=true;p.CloseMainWindow();break;
    }
   }catch{}
  }
  return refused;
 }
 sealed class BonusWindow : IDisposable {
  [DllImport("user32",EntryPoint="SendMessageTimeoutW",SetLastError=true)]
  static extern IntPtr Send(IntPtr h,int msg,IntPtr w,IntPtr l,uint flags,uint ms,out IntPtr value);
  static int Message(IntPtr control,int message,int param=0){
   IntPtr value;
   if(control==IntPtr.Zero||Send(control,message,new IntPtr(param),IntPtr.Zero,2,1800,out value)==IntPtr.Zero)
    throw new InvalidOperationException("O configurador não respondeu.");
   return value.ToInt32();
  }
  readonly bool xbox;
  readonly string file;
  string backup;
  byte[] applied;
  readonly bool keep;   // true: o Modo janela 1280 × 720 fica salvo (não volta a configuração anterior ao terminar)
  public BonusWindow(bool ms,bool keepChange=false){
   xbox=ms;keep=keepChange;
   file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"KONAMI","eFootball",ms?"MS":"ST","settings.dat");
  }
  static string SteamTool(){
   var root=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
   if(root!=null){
    var libraries=Path.Combine(root,"steamapps","libraryfolders.vdf");
    if(File.Exists(libraries))foreach(string line in File.ReadLines(libraries)){
     var m=Regex.Match(line,@"^\s*""path""\s+""([^""]+)""");
     if(!m.Success)continue;
     string apps=Path.Combine(m.Groups[1].Value.Replace(@"\\",@"\"),"steamapps");
     string tool=Path.Combine(apps,"common","eFootball","Settings.exe");
     if(File.Exists(Path.Combine(apps,"appmanifest_1665460.acf"))&&File.Exists(tool))return tool;
    }
   }
   throw new InvalidOperationException("Configurador da Steam não encontrado.");
  }
  static bool IsTool(Process p,bool xbox,string tool){
   try{
    p.Refresh();
    if(p.MainWindowHandle==IntPtr.Zero||p.MainWindowTitle.IndexOf("eFootball",StringComparison.OrdinalIgnoreCase)<0)return false;
    var path=p.MainModule.FileName;
    return xbox?(path.IndexOf("PES2022_",StringComparison.OrdinalIgnoreCase)>=0||path.EndsWith(@"\eFootball\Content\Tools\Settings.exe",StringComparison.OrdinalIgnoreCase)):string.Equals(Path.GetFullPath(path),Path.GetFullPath(tool),StringComparison.OrdinalIgnoreCase);
   }catch{return false;}
  }
  static void OpenXboxTool(){
   using(Process.Start("explorer.exe",@"shell:AppsFolder\KonamiDigitalEntertainmen.PES2022_168atcksx2mfc!Tools.Settings")){}
  }
  async Task<Process> Open(CancellationToken token){
   if(AnyProcess("Settings"))throw new InvalidOperationException("Feche o configurador do jogo e tente novamente.");
   string tool=xbox?null:SteamTool();
   token.ThrowIfCancellationRequested();
   if(xbox)OpenXboxTool();
   using(var launch=xbox?null:Process.Start(new ProcessStartInfo(tool){WorkingDirectory=Path.GetDirectoryName(tool)})){
    int refused=0;
    for(int i=0;i<100;i++){
     await Task.Delay(300,token);
     if(xbox&&i%4==3&&XboxRefused()&&refused++<4){
      Log("BONUS Xbox: o jogo ainda consta como aberto, tentando o configurador de novo ("+refused+"/4)");
      await Task.Delay(8000,token);
      OpenXboxTool();i=0;
     }
     foreach(var p in Process.GetProcessesByName("Settings")){
      if(IsTool(p,xbox,tool))return p;
      p.Dispose();
     }
    }
   }
   throw new InvalidOperationException("Não consegui abrir as configurações do eFootball.");
  }
  static bool Correct(IntPtr combo){
   var c=AutomationElement.FromHandle(combo).Current;
   return c.IsEnabled&&Regex.Replace(c.Name,@"[^0-9]","")=="1280720";
  }
  static IntPtr ControlOf(AutomationElement root,string name){
   var e=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.NameProperty,name));
   if(e==null||e.Current.ClassName.IndexOf("BUTTON",StringComparison.OrdinalIgnoreCase)<0)return IntPtr.Zero;
   return new IntPtr(e.Current.NativeWindowHandle);
  }
  public async Task Prepare(CancellationToken token,bool inspectOnly=false){
   using(var p=await Open(token)){
    bool saving=false;
    try{
     await Task.Delay(500,token);
     var root=AutomationElement.FromHandle(p.MainWindowHandle);
     var radio=ControlOf(root,"Modo janela");
     var ok=ControlOf(root,"OK");
     var box=root.FindFirst(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ComboBox));
     if(radio==IntPtr.Zero||ok==IntPtr.Zero||box==null)throw new InvalidOperationException("Confira a aba Exibir do eFootball em português.");
     var combo=new IntPtr(box.Current.NativeWindowHandle);
     if(Correct(combo))return;
     if(inspectOnly)throw new InvalidOperationException("O configurador não manteve 1280 × 720.");
     if(!box.Current.IsEnabled){Message(radio,245);await Task.Delay(500,token);}
     if(!AutomationElement.FromHandle(combo).Current.IsEnabled)throw new InvalidOperationException("Modo janela indisponível.");
     int count=Message(combo,326);
     for(int i=0;i<count&&i<64&&!Correct(combo);i++){
      Message(combo,334,i);
      await Task.Delay(100,token);
     }
     if(!Correct(combo))throw new InvalidOperationException("A resolução 1280 × 720 não está disponível.");
     token.ThrowIfCancellationRequested();
     if(!File.Exists(file))throw new InvalidOperationException("Salve as configurações do jogo uma vez antes da coleta.");
     backup=file+".bonus-"+Guid.NewGuid().ToString("N")+".bak";
     File.Copy(file,backup);
     saving=true;
     Message(ok,245);
     for(int i=0;i<60&&!p.HasExited;i++)await Task.Delay(150);
     if(!p.HasExited)throw new InvalidOperationException("O configurador não fechou. Confira se há algum aviso.");
     applied=File.ReadAllBytes(file);
     if(applied.Length==0||applied.SequenceEqual(File.ReadAllBytes(backup)))throw new InvalidOperationException("Não foi possível confirmar a mudança no configurador.");
    }finally{
     if(!saving&&!p.HasExited){p.CloseMainWindow();p.WaitForExit(2000);}
    }
   }
  }
  public void Dispose(){
   if(backup==null||applied==null)return;
   if(keep){try{File.Delete(backup);}catch{}backup=null;return;}
   if(!File.Exists(file)||!File.ReadAllBytes(file).SequenceEqual(applied))
    throw new InvalidOperationException("Configuração alterada durante a coleta. Cópia anterior preservada junto a settings.dat.");
   File.Replace(backup,file,null);
   backup=null;
  }
 }
}
