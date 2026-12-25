using System;using System.Drawing;using System.IO;using System.Windows.Forms;using System.Runtime.InteropServices;using System.Collections.Generic;
partial class Hud {
 static System.Collections.Generic.Dictionary<string,Bitmap> cache=new System.Collections.Generic.Dictionary<string,Bitmap>();
 static Bitmap Piece(string key){
  if(!cache.ContainsKey(key))cache[key]=new Bitmap(Path.Combine(Application.StartupPath,"imagens","pos"+key+".png"));
  return cache[key];
 }
 static bool Check(Bitmap b,int id,int x,int y,int u,int v){
  return Match(b,Piece(id+"-0"),x,y)>.94&&Match(b,Piece(id+"-5"),u,v)>.94;
 }
 static bool BlueNext(Bitmap b){
  if(Match(b,Piece("92-0"),330,659)<.94)return false;
  var c=b.GetPixel(1030,580);
  if(c.R>65||c.B<195||c.G<85)return false;
  var refButton=Piece("92-5");
  int same=0,letters=0;
  for(int x=0;x<163;x+=2)for(int y=0;y<31;y+=2){
   if(refButton.GetPixel(x,y).R<150)continue;
   letters++;if(b.GetPixel(1020+x,579+y).R>135)same++;
  }
  return letters>10&&same>.86*letters;
 }
 static int Post(Bitmap b){
  if(Match(b,end,592,167)>.95&&Match(b,buttons[0],1096,652)>.93)return 86;
if(Check(b,87,725,38,74,105))return 87;
if(b.GetPixel(1030,580).R>230&&Check(b,89,330,659,1020,579))return 89;
if(BlueNext(b))return 92;
if(Match(b,PieceRef("concluiu2"),465,386)>.93&&b.GetPixel(480,550).B>200&&b.GetPixel(480,550).R<80)return 93;
if(Check(b,93,455,380,520,530))return 93;
if(Check(b,95,470,140,520,652))return 95;
if(Check(b,96,463,142,45,651))return 96;
if(Check(b,97,450,338,520,410))return 97;
if(Check(b,98,70,54,404,114))return 98;

  return -1;
 }
}



