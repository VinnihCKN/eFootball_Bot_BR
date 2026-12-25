using System;using System.Drawing;using System.IO;using System.Windows.Forms;using System.Runtime.InteropServices;using System.Collections.Generic;
partial class Hud {
 static Bitmap close=Ref("oferta-fechar"),product=Ref("oferta-produto"),tab=Ref("aba"),play=Ref("partida");
 static Bitmap top=Ref("topo"),ball=Ref("bola"),gray=Ref("inicioCinza"),word=Ref("inicioTexto");
 static bool BorderGray(Color c){return c.R>=15&&Math.Abs(c.R-c.G)<=4&&c.B>=c.R-4&&c.B-c.R<=40;}
 static string ReadMenu(Bitmap b){
  if(Match(b,top,40,32)<.85||Math.Max(Match(b,word,324,42),Match(b,gray,324,42))<.8)return "";
  for(int i=0;i<4;i++){
   int x=300+i*188;
   Color c=b.GetPixel(x,55);
   if(c.R>240&&c.G>240&&c.B>240)return "tab"+i;
  }
  for(int i=1;i<4;i++){
   Color c=b.GetPixel(300+i*188,55);
   if(Math.Abs(c.R-70)<5&&Math.Abs(c.G-70)<5)return "up"+i;
  }
  if(Math.Abs(b.GetPixel(300,55).R-70)>5)return "";
  int border=0;
  for(int x=140;x<1150;x+=10){
   Color c=b.GetPixel(x,104);
   if(c.R>15)border++;
  }
  if(border>70)return "banner";
  if(Match(b,ball,120,460)>.90)return "goal";
  // Borda cinza embaixo do ícone em foco. Desde a atualização de dez/2026 o fundo tem linhas azuis
  // que cruzam a borda: um pixel azulado não pode quebrar a linha.
  for(int x=50;x<1230;x+=4){
   if(!BorderGray(b.GetPixel(x,581)))continue;
   int len=0,miss=0;
   while(x+len<1270&&len<160){
    if(BorderGray(b.GetPixel(x+len,581)))miss=0;
    else if(++miss>3)break;
    len++;
   }
   len-=miss;
   if(len>=60&&len<160)return "tile"+x;
  }
  return "";
 }
 static Bitmap aiTop=Ref("iaTopo"),aiList=Ref("iaLista"),check=Ref("visto"),enter=Ref("entrar"),resume=Ref("continuar");
 static bool Edge(Bitmap b,int x){
  int lit=0;
  for(int y=165;y<500;y+=4){var c=b.GetPixel(x,y);if(c.R+c.G+c.B>60)lit++;}
  return lit<6;
 }
 // Círculo verde vivo com o ✓ branco dentro, sem olhar o que está em volta.
 static bool TickColor(Bitmap b,int x,int y){
  int all=0,green=0,white=0;
  for(int j=2;j<30;j++)for(int i=2;i<30;i++){
   if((i-16)*(i-16)+(j-16)*(j-16)>144)continue;
   all++;var c=b.GetPixel(x+i,y+j);
   if(c.G>170&&c.R<90&&c.B<130&&c.B>50)green++;
   else if(c.R>200&&c.G>215&&c.B>200)white++;
  }
  return green>all*.55&&white>all*.12&&green+white>all*.8;
 }
 static string Cards(Bitmap b){
  if(b.GetPixel(700,55).R!=40)return "";
  if(Match(b,aiTop,384,36)>.94)return "aiTop";
  if(Match(b,aiList,395,37)<.94||b.GetPixel(420,55).R!=70)return "";
  for(int i=0;i<3;i++){
   int x=256+i*384;
   if(b.GetPixel(x-130,583).R<245||b.GetPixel(x+130,583).R<245)continue;
   if(Math.Max(Match(b,enter,x-46,568),Match(b,resume,x-57,568))<.85)continue;
   double score=Match(b,check,x+160,117);
   if(TickColor(b,x+160,117))score=1;   // cartão com moldura (ex.: natalina) atrapalha a comparação da imagem
   if(double.IsNaN(score)||score>.40&&score<.82)return "";
   cardThumb=CardThumb(b,x);
   return "ai"+i+(score>=.82?"Y":"N")+(i==0&&Edge(b,20)?"L":i==2&&Edge(b,1260)?"R":"-");
  }
  return "";
 }
 // Miniatura da arte do cartão em foco (24×24, canal verde): identifica um evento já concluído na lista.
 static byte[] cardThumb;
 static byte[] CardThumb(Bitmap b,int x){
  var t=new byte[24*24];
  for(int j=0;j<24;j++)for(int i=0;i<24;i++)t[j*24+i]=b.GetPixel(x-140+i*280/24,180+j*360/24).G;
  return t;
 }
 static bool IsDone(byte[] t){
  if(t==null)return false;
  foreach(var d in doneCards){int s=0;for(int i=0;i<t.Length;i++)s+=Math.Abs(t[i]-d[i]);if(s/t.Length<10)return true;}
  return false;
 }
 bool scanning;
 string Decision(string k){
  if(k=="aiTop"){scanning=false;return "down";}
  if(extraMode){   // partidas extras: abre o cartão em foco mesmo com ✓; cartão que não serve → próximo
   if(!extraMove)return "open";
   extraMove=false;return k[4]=='R'?"done":"right";
  }
  if(markFocused&&cardThumb!=null){   // voltou de uma turnê concluída: este cartão fica marcado como feito
   if(!IsDone(cardThumb))doneCards.Add(cardThumb);
   markFocused=false;scanning=false;Log("LISTA cartão da turnê marcado como concluído ("+doneCards.Count+")");
  }
  if(!scanning&&k[4]!='L')return "left";
  scanning=true;
  if(k[3]=='N'&&!IsDone(cardThumb))return "open";
  return k[4]=='R'?"done":"right";
 }
 static string Detect(Bitmap b){
  if(b.Width!=1280||b.Height!=720)return "size";
  string cards=Cards(b);if(cards!="")return cards;string menu=ReadMenu(b);if(menu!="")return menu;
  if(Match(b,close,1088,32)>.93&&Match(b,product,662,651)>.82)return "offer";
  if(Match(b,title,480,385)>.93&&Match(b,prompt,544,597)>.82)return "start";
  return "";
 }
}
