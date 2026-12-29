using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// Teste automático das telas: "Efootball Bot BR.exe" test
// Passa cada captura da pasta testes\ pelo reconhecimento e compara com testes\esperado.txt
// ("arquivo|evento|diário|login"). Roda sozinho no fim do compilar.cmd; o resultado fica em logs\teste.txt.
// Captura nova ou mudança proposital: "Efootball Bot BR.exe" test gravar  (confira o esperado.txt antes de commitar).
partial class Hud {
 const string NoOcr="?";   // sem OCR neste PC: a parte do login não é comparada
 static string ScreenResult(string file){
  using(var b=new Bitmap(file)){
   string login;
   try{
    var t=System.Threading.Tasks.Task.Run(()=>ClassifyBonus(b));
    login=t.Wait(15000)?t.Result[0]:NoOcr;
   }catch(AggregateException){login=NoOcr;}
   string prize=RewardState(b);   // telas de prêmios: "evento+prêmio"
   if(prize==""&&Read(b)==""&&Tutorial(b))prize="explicação";
   return Read(b)+(prize!=""?"+"+prize:"")+"|"+DailyState(b)+"|"+login;
  }
 }
 static bool SameScreen(string want,string got){
  if(want==got)return true;
  int i=got.LastIndexOf('|');
  return got.Substring(i+1)==NoOcr&&want.LastIndexOf('|')==i&&want.Substring(0,i)==got.Substring(0,i);
 }
 // 0 = tudo igual; 1 = alguma tela mudou; 2 = o teste não rodou.
 static int TestScreens(bool record){
  var report=LogFile("teste.txt");
  try{
   var dir=Path.Combine(Application.StartupPath,"testes");
   var list=Path.Combine(dir,"esperado.txt");
   var got=new SortedDictionary<string,string>(StringComparer.Ordinal);
   foreach(var f in Directory.GetFiles(dir,"*.png",SearchOption.AllDirectories))
    got[f.Substring(dir.Length+1).Replace('\\','/')]=ScreenResult(f);
   if(record){File.WriteAllLines(list,got.Select(g=>g.Key+"|"+g.Value));return 0;}
   var want=File.ReadAllLines(list).Where(l=>l.Contains("|")).ToDictionary(l=>l.Substring(0,l.IndexOf('|')),l=>l.Substring(l.IndexOf('|')+1));
   var bad=new List<string>();var notes=new List<string>();
   foreach(var w in want){
    string g;
    if(!got.TryGetValue(w.Key,out g))bad.Add("FALTA  "+w.Key);
    else if(!SameScreen(w.Value,g))bad.Add("MUDOU  "+w.Key+"   esperado: "+w.Value+"   agora: "+g);
    else if(g.EndsWith("|"+NoOcr))notes.Add("SEM OCR  "+w.Key);
   }
   foreach(var g in got)if(!want.ContainsKey(g.Key))notes.Add("NOVA (sem resultado esperado)  "+g.Key+"   "+g.Value);
   string sum=(want.Count-bad.Count)+" de "+want.Count+" telas certas";
   File.WriteAllLines(report,new[]{sum}.Concat(bad).Concat(notes));
   if(bad.Count>0)Log("TESTE das telas: "+sum+" • veja logs\\teste.txt");
   return bad.Count>0?1:0;
  }catch(Exception ex){
   try{File.WriteAllText(report,"O teste não rodou: "+ex.Message);}catch{}
   return 2;
  }
 }
}
