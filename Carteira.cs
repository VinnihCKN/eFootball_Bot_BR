using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

// Saldo mostrado ao lado da caixa de entrada: GP na 1ª linha e Moedas eFootball na 2ª. Só para dizer quanto entrou.
partial class Hud {
 // -1 = não deu para ler (nesse caso o aviso sai sem o valor).
 static async Task<int> ReadWallet(Bitmap b,int row){
  try{
   using(var big=new Bitmap(480,160)){
    using(var g=Graphics.FromImage(big)){
     g.Clear(Color.FromArgb(32,32,38));g.InterpolationMode=InterpolationMode.HighQualityBicubic;
     g.DrawImage(b,new Rectangle(40,40,400,96),new Rectangle(1134,154+40*row,100,24),GraphicsUnit.Pixel);
    }
    var t=Regex.Replace(await ReadBonusText(big),@"[\s.,]","");
    int n;return Regex.IsMatch(t,@"^\d{1,9}$")&&int.TryParse(t,out n)?n:-1;
   }
  }catch{return -1;}
 }
 // " • +65.100 GP • +20 moedas" (vazio quando não mudou ou não deu para ler)
 static string WalletGain(int[] before,int[] after){
  if(before==null||after==null)return "";
  string s="";var br=new System.Globalization.CultureInfo("pt-BR");
  if(before[0]>=0&&after[0]>before[0])s+=" • +"+(after[0]-before[0]).ToString("N0",br)+" GP";
  if(before[1]>=0&&after[1]>before[1])s+=" • +"+(after[1]-before[1]).ToString("N0",br)+" moedas";
  return s;
 }
}
