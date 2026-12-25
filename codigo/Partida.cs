using System;using System.Drawing;using System.IO;using System.Windows.Forms;using System.Runtime.InteropServices;using System.Collections.Generic;
partial class Hud {
 static Bitmap Ref(int i){return new Bitmap(Path.Combine(Application.StartupPath,"imagens","rodape"+i+".png"));}
 static Bitmap[] buttons={Ref(55),Ref(60),Ref(64)};
 static string[] names={"Próximo","À partida","Pular"};
 static int Footer(Bitmap b){
  for(int i=0;i<3;i++)if(Match(b,buttons[i],0,0)>.93&&MatchIcon(b,buttons[i]))return i;
  return -1;
 }
 static bool MatchIcon(Bitmap b,Bitmap model){
  int ok=0;
  for(int x=88;x<116;x+=2)for(int y=7;y<33;y+=2){
   Color a=b.GetPixel(x,y),c=model.GetPixel(x,y);
   if(Math.Abs(a.R-c.R)+Math.Abs(a.G-c.G)+Math.Abs(a.B-c.B)<70)ok++;
  }
  return ok>155;
 }
 static bool Placar(Bitmap b){
  int yellow=0,navy=0;
  for(int y=5;y<30;y+=2)for(int x=6;x<342;x+=2){
   var c=b.GetPixel(x,y);
   bool light=c.R>165&&c.G>155&&c.B<100;
   if((x>=82&&x<=145)||(x>=230&&x<=304)){if(light)yellow++;}
   else if(c.R<55&&c.G<55&&c.B<145)navy++;
  }
  return yellow>420&&navy>660;
 }
 static bool Map(Bitmap b){
  int n=0;
  for(int i=8;i<100;i+=2){
   if(b.GetPixel(i,2).G-b.GetPixel(i,5).G>18)n++;
   if(b.GetPixel(i,105).G-b.GetPixel(i,102).G>18)n++;
   if(b.GetPixel(2,i).G-b.GetPixel(6,i).G>18)n++;
   if(b.GetPixel(177,i).G-b.GetPixel(173,i).G>18)n++;
   if(b.GetPixel(89,i).G-b.GetPixel(86,i).G>18)n++;
  }
  return n>105;
 }
  protected override bool ShowWithoutActivation {get{return true;}}
 static Bitmap half=new Bitmap(Path.Combine(Application.StartupPath,"imagens","intervalo.png")),end=new Bitmap(Path.Combine(Application.StartupPath,"imagens","fim.png"));
 static Bitmap notes=new Bitmap(Path.Combine(Application.StartupPath,"imagens","pos87-0.png")); static bool Stats(Bitmap f){return Match(f,notes,725,38)>.94||Match(f,half,592,167)>.93||Match(f,end,592,167)>.93;}
 static bool Block(Bitmap b){
  int yellow=0,black=0,blue=0;
  for(int x=0;x<1280;x+=16)for(int y=0;y<720;y+=16){
   Color c=b.GetPixel(x,y);
   if(c.R>180&&c.G>165&&c.B<60)yellow++;
   if(c.R+c.G+c.B<30)black++;
   if(c.R<30&&c.G<40&&c.B>90)blue++;
  }
  if(Pause(b)||Stats(b))return true;
  using(var crop=b.Clone(new Rectangle(1096,652,138,40),b.PixelFormat)){
   int k=Footer(crop);
   if(k==2)return false; if(yellow>300||black>2900||blue>500)return true;
   if(k>=0)return true;
   Color c=crop.GetPixel(2,16);
   return c.B>85&&c.R<25&&c.G<35;
  }
 }
 [DllImport("user32")]static extern short GetAsyncKeyState(int vk);
 static Bitmap pauseStats=new Bitmap(Path.Combine(Application.StartupPath,"imagens","pauseStats.png")),back=new Bitmap(Path.Combine(Application.StartupPath,"imagens","pauseBack.png")),commands=new Bitmap(Path.Combine(Application.StartupPath,"imagens","pauseCommands.png"));
 static bool Pause(Bitmap b){
  return Match(b,back,52,653)>.85||Match(b,pauseStats,720,206)>.87||Match(b,commands,95,54)>.88;
 }
 DateTime hold;
}
