using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.Xbox360;

// Joga pelo radar (180×108 embaixo da tela) nos modos em que o jogo não oferece controle automático,
// como o Primeiro Campo. Bola = amarelo; jogador controlado = anel ciano; os outros = disco com borda clara.
class RadarView {
 public bool HasBall,HasMe;public PointF Ball,Me;
 public List<Point> Discs=new List<Point>();public List<Color> Fill=new List<Color>();
 static bool Pale(Color c){return c.R>120&&c.G>120&&c.B>120;}
 static bool Grass(Color c){return c.G>c.R+15&&c.G>c.B+15;}
 public static RadarView Of(Bitmap m){
  var v=new RadarView();double bx=0,by=0,mx=0,my=0;int bn=0,mn=0;
  for(int y=3;y<105;y++)for(int x=3;x<177;x++){
   var c=m.GetPixel(x,y);
   if(c.R>215&&c.G>175&&c.B<60){bx+=x;by+=y;bn++;}
   else if(c.R<110&&c.G>185&&c.B>165){mx+=x;my+=y;mn++;}
  }
  if(bn>=5){v.HasBall=true;v.Ball=new PointF((float)(bx/bn),(float)(by/bn));}
  if(mn>=6){v.HasMe=true;v.Me=new PointF((float)(mx/mn),(float)(my/mn));}
  int[] ox={3,2,0,-2,-3,-2,0,2},oy={0,2,3,2,0,-2,-3,-2};
  for(int y=4;y<104;y++)for(int x=4;x<176;x++){
   var c=m.GetPixel(x,y);
   if(Grass(c)||(c.R>215&&c.G>175&&c.B<60))continue;
   int ring=0,grass=0;
   for(int i=0;i<8;i++){
    if(Pale(m.GetPixel(x+ox[i],y+oy[i])))ring++;
    int u=x+ox[i]*5/3,w=y+oy[i]*5/3;if(u>=0&&w>=0&&u<180&&w<108&&Grass(m.GetPixel(u,w)))grass++;
   }
   if(ring<6||grass<5)continue;
   bool near=false;foreach(var d in v.Discs)if(Math.Abs(d.X-x)<5&&Math.Abs(d.Y-y)<5){near=true;break;}
   if(!near){v.Discs.Add(new Point(x,y));v.Fill.Add(c);}
  }
  return v;
 }
}
class RadarPlayer {
 readonly IXbox360Controller pad;
 Color teamA,teamB;bool teams;     // as duas cores do radar, tiradas dos goleiros (pontas do campo)
 int mineA=6;                        // votos: >0 o meu time é o A (o da esquerda no começo: o mandante, que sou eu)
 int right=6;                        // votos: >0 ataco para a direita
 PointF lastBall;DateTime ballMoved=DateTime.Now,lastTap=DateTime.MinValue,lastSwitch=DateTime.MinValue,lastPass=DateTime.MinValue,lastShot=DateTime.MinValue;
 public string Note="";public string Info{get{return " A="+mineA+" dir="+right;}}public int Shots,Passes,Clears,Tackles;DateTime lastTackle=DateTime.MinValue;PointF vel,prev;DateTime prevAt=DateTime.Now;
 public RadarPlayer(IXbox360Controller p){pad=p;}
 static double Dist(PointF a,PointF b){double x=a.X-b.X,y=a.Y-b.Y;return Math.Sqrt(x*x+y*y);}
 static int Diff(Color a,Color b){return Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);}
 bool IsA(Color c){return Diff(c,teamA)<Diff(c,teamB);}
 bool Mine(Color c){return teams&&IsA(c)==(mineA>0);}
 public void NewHalf(){if(!half){half=true;right=right>0?-6:6;}}bool half;
 public void Second(){half=true;right=-6;mineA=-6;}DateTime lastMine=DateTime.MinValue,gotBall=DateTime.MinValue;   // entrou no 2o tempo: o time da esquerda e o deles
 public void Release(){
  Stick(0,0);pad.SetSliderValue(Xbox360Slider.RightTrigger,0);pad.SetSliderValue(Xbox360Slider.LeftTrigger,0);
  pad.SetButtonState(Xbox360Button.A,false);pad.SetButtonState(Xbox360Button.X,false);
 }
 void Stick(double x,double y){
  double n=Math.Sqrt(x*x+y*y);if(n>0){x/=n;y/=n;}
  pad.SetAxisValue(Xbox360Axis.LeftThumbX,(short)(x*32000));pad.SetAxisValue(Xbox360Axis.LeftThumbY,(short)(-y*32000));
 }
 void Tap(Xbox360Button b,int ms){pad.SetButtonState(b,true);Thread.Sleep(ms);pad.SetButtonState(b,false);}
 public void Step(RadarView v){
  var now=DateTime.Now;
  if(!v.HasBall){Note="sem bola no radar";return;}
  double dt=(now-prevAt).TotalSeconds;
  if(dt>.01&&dt<.5){vel=new PointF((float)(vel.X*.7+(v.Ball.X-prev.X)/dt*.3),(float)(vel.Y*.7+(v.Ball.Y-prev.Y)/dt*.3));}else vel=new PointF();
  prev=v.Ball;prevAt=now;
  if(Dist(v.Ball,lastBall)>1.2){ballMoved=now;lastBall=v.Ball;}
  // times pelas pontas do campo; o meu é o do disco com o cursor (votação, porque um marcador colado confunde)
  if(v.Discs.Count>=14){
   int l=0,r=0;for(int i=1;i<v.Discs.Count;i++){if(v.Discs[i].X<v.Discs[l].X)l=i;if(v.Discs[i].X>v.Discs[r].X)r=i;}
   if(!teams){if(Diff(v.Fill[l],v.Fill[r])>120){teamA=v.Fill[l];teamB=v.Fill[r];teams=true;}}
   else{
    bool ml=Mine(v.Fill[l]),mr=Mine(v.Fill[r]);
    if(ml&&!mr)right=Math.Min(60,right+1);else if(mr&&!ml)right=Math.Max(-60,right-1);
   }
  }
  if(teams&&v.HasMe&&Dist(v.Me,v.Ball)>7){
   int near=0,best=-1;for(int i=0;i<v.Discs.Count;i++){double d=Dist(v.Me,v.Discs[i]);if(d<6)near++;if(d<2)best=i;}
   if(best>=0&&near==1)mineA=IsA(v.Fill[best])?Math.Min(60,mineA+1):Math.Max(-60,mineA-1);
  }
  int dir=right>=0?1:-1;float gx=dir>0?175:4,gy=54;
  // a bola so e minha se nenhum adversario estiver mais perto dela
  double foeBall=99;if(teams)for(int i=0;i<v.Discs.Count;i++)if(!Mine(v.Fill[i]))foeBall=Math.Min(foeBall,Dist(v.Ball,v.Discs[i]));
  double md=v.HasMe?Dist(v.Me,v.Ball):99;   // medido: bola no pe fica ate 2,5; de 4 a 5,5 e o adversario colado (escondido pela bola)
  bool have=md<3.1||md<5.5&&(now-lastMine).TotalSeconds<.45&&foeBall>md-1;
  // bola parada (saída, falta, lateral, escanteio, tiro de meta): cobra
  if((now-ballMoved).TotalSeconds>2.2&&(now-lastTap).TotalSeconds>1.4){
   Stick(dir,(54-v.Ball.Y)/60.0);pad.SetSliderValue(Xbox360Slider.RightTrigger,0);Thread.Sleep(120);
   double toGoal=Math.Abs(gx-v.Ball.X);
   if(toGoal<14&&Math.Abs(v.Ball.Y-54)>30){Stick(0,54-v.Ball.Y);Tap(Xbox360Button.B,260);Note="escanteio";}
   else if(toGoal<20&&Math.Abs(v.Ball.Y-54)<10){Tap(Xbox360Button.X,90);Note="pênalti";}
   else {Tap(Xbox360Button.A,90);Note="bola parada";}
   lastTap=DateTime.Now;return;
  }
  if(have){
   if((now-lastMine).TotalSeconds>.6)gotBall=now;   // comecou uma posse nova
   if(md<3.1)lastMine=now;double held=(now-gotBall).TotalSeconds;
   pad.SetButtonState(Xbox360Button.A,false);
   pad.SetSliderValue(Xbox360Slider.LeftTrigger,0);
   double dx=Math.Abs(gx-v.Me.X),dy=v.Me.Y-gy;
   double foeAny=99;for(int i=0;i<v.Discs.Count;i++)if(teams&&!Mine(v.Fill[i]))foeAny=Math.Min(foeAny,Dist(v.Me,v.Discs[i]));
   // goleiro, ou apertado na defesa: chutão para a frente, pela ponta mais livre
   // (sem a bola, B e CARRINHO: so aperta com a bola segura no pe ha um tempo, e nunca com alguem colado)
   bool sure=md<2.7&&held>(dx>140?.9:.6)&&foeAny>6.5;
   if(sure&&(dx>150||dx>118&&foeAny<12)&&(now-lastPass).TotalSeconds>1){
    Stick(dir,v.Me.Y<54?-.35:.35);pad.SetSliderValue(Xbox360Slider.RightTrigger,0);Thread.Sleep(60);Tap(Xbox360Button.B,420);lastPass=DateTime.Now;Clears++;Note="chutao";return;
   }
   // chute
   bool blocked=false;   // marcador colado na linha do chute: a bola nem sai
   for(int i=0;i<v.Discs.Count;i++)if(teams&&!Mine(v.Fill[i])){double q=Dist(v.Me,v.Discs[i]),fw=(v.Discs[i].X-v.Me.X)*dir;if(q<6&&fw>1)blocked=true;}
   if((dx<27||dx<36&&!blocked&&foeAny>9)&&Math.Abs(dy)<(dx<16?14:19)&&(dx<13||!blocked)&&md<3.1&&(now-lastShot).TotalSeconds>2.5){
    double aim=dy>0?-7:7;   // canto oposto
    Stick(gx-v.Me.X,(gy+aim)-v.Me.Y);pad.SetSliderValue(Xbox360Slider.RightTrigger,0);
    Thread.Sleep(110);Tap(Xbox360Button.X,dx<13?55:dx<20?75:dx<27?95:120);lastShot=DateTime.Now;Shots++;Note="chute "+dx.ToString("0");return;
   }
   // direção: gol; perto da linha de fundo, corta para dentro; desvia do marcador à frente
   double tx=gx-v.Me.X,ty=(gy-v.Me.Y)*(dx<70?1.0:.35);
   if(dx<20&&Math.Abs(dy)>=24)tx=dir*2;
   double n=Math.Sqrt(tx*tx+ty*ty)+.01;tx/=n;ty/=n;
   double close=99;PointF foe=new PointF();
   for(int i=0;i<v.Discs.Count;i++){
    if(!teams||Mine(v.Fill[i]))continue;
    double d=Dist(v.Me,v.Discs[i]);if(d<2.5)continue;
    double ahead=((v.Discs[i].X-v.Me.X)*tx+(v.Discs[i].Y-v.Me.Y)*ty)/d;
    if(ahead>.45&&d<close){close=d;foe=v.Discs[i];}
   }
   // com espaco, conduz; so passa apertado (ou, depois de conduzir um pouco, se houver um passe muito bom)
   bool tight=close<7.5&&held>.35;
   if((tight||close<13&&held>2)&&(now-lastPass).TotalSeconds>1.5){
    // companheiro mais livre à frente (ou ao lado)
    int pick=-1;double bestScore=tight?6:20;
    for(int i=0;i<v.Discs.Count;i++){
     if(!Mine(v.Fill[i]))continue;double d=Dist(v.Me,v.Discs[i]);if(d<9||d>55)continue;
     double gain=(v.Discs[i].X-v.Me.X)*dir,free=30;
     for(int j=0;j<v.Discs.Count;j++)if(!Mine(v.Fill[j]))free=Math.Min(free,Dist(v.Discs[i],v.Discs[j]));
     // adversário no caminho do passe
     bool cut=false;for(int j=0;j<v.Discs.Count;j++)if(!Mine(v.Fill[j])){
      double px=(v.Discs[i].X-v.Me.X)/d,py=(v.Discs[i].Y-v.Me.Y)/d,qx=v.Discs[j].X-v.Me.X,qy=v.Discs[j].Y-v.Me.Y,along=qx*px+qy*py;
      if(along>2&&along<d-1&&Math.Abs(qx*py-qy*px)<3.2)cut=true;}
     double score=gain*.8+Math.Min(free,14)-(cut?25:0)-(gain<-15?20:0);
     if(score>bestScore){bestScore=score;pick=i;}
    }
    if(pick>=0){
     // para de correr e vira o corpo para o companheiro antes de tocar
     pad.SetSliderValue(Xbox360Slider.RightTrigger,0);Stick(v.Discs[pick].X-v.Me.X,v.Discs[pick].Y-v.Me.Y);Thread.Sleep(tight?90:140);
     double d=Dist(v.Me,v.Discs[pick]);
     // companheiro à frente com campo livre: passe em profundidade; senão, passe no pé
     bool through=(v.Discs[pick].X-v.Me.X)*dir>12&&Math.Abs(gx-v.Discs[pick].X)>14;
     Tap(through?Xbox360Button.Y:Xbox360Button.A,d<22?90:d<36?150:210);lastPass=DateTime.Now;Passes++;Note="passe "+d.ToString("0");return;
    }
   }
   if(close<13){   // desvia para o lado com mais espaço
    double side=(foe.X-v.Me.X)*(-ty)+(foe.Y-v.Me.Y)*tx;
    double s=side>0?-1:1;if(v.Me.Y<10)s=dir>0?1:-1;if(v.Me.Y>98)s=dir>0?-1:1;
    double k=close<8?1.3:.7;double nx=tx-ty*s*k,ny=ty+tx*s*k;tx=nx;ty=ny;
   }
   Stick(tx,ty);pad.SetSliderValue(Xbox360Slider.RightTrigger,(byte)(close<10?0:255));Note="conduz "+dx.ToString("0");
   return;
  }
  // sem a bola: cursor longe → troca; perto → vai na bola, um pouco do lado do meu gol
  if(!v.HasMe){Stick(0,0);Note="sem cursor";return;}
  double far=Dist(v.Me,v.Ball);
  // companheiro bem mais perto da bola: troca para ele (senao o mesmo atacante corre o campo todo e cansa)
  double mate=99;for(int i=0;i<v.Discs.Count;i++)if(teams&&Mine(v.Fill[i])&&Dist(v.Me,v.Discs[i])>2.5)mate=Math.Min(mate,Dist(v.Ball,v.Discs[i]));
  if((far>20||far>9&&mate<far-5)&&(now-lastSwitch).TotalSeconds>.8){Tap(Xbox360Button.LeftShoulder,60);lastSwitch=DateTime.Now;}
  // vai para onde a bola estará; com a posse deles, um pouco do lado do meu gol
  int holder=-1;double hd=5;for(int i=0;i<v.Discs.Count;i++){double d=Dist(v.Ball,v.Discs[i]);if(d<hd){hd=d;holder=i;}}
  // a bola cobre o disco de quem esta com ela; se nao e um dos meus e eu nao a tive ha pouco, e deles
  bool theirs=teams&&(holder>=0?!Mine(v.Fill[holder])||hd>3&&(now-lastMine).TotalSeconds>.8:(now-lastMine).TotalSeconds>.8);
  double ahead2=Math.Min(.5,far/40),px2=v.Ball.X+Math.Max(-14,Math.Min(14,vel.X*ahead2)),py2=v.Ball.Y+Math.Max(-14,Math.Min(14,vel.Y*ahead2));
  // dentro da minha área: cerca entre a bola e o gol, sem dividir (falta ali é pênalti)
  double ownX=dir>0?4:175;bool box=Math.Abs(v.Ball.X-ownX)<30&&Math.Abs(v.Ball.Y-54)<36;
  if(theirs&&box){double ux=ownX-v.Ball.X,uy=54-v.Ball.Y,un=Math.Sqrt(ux*ux+uy*uy)+.01;px2=v.Ball.X+ux/un*4;py2=v.Ball.Y+uy/un*4;}
  else if(theirs)px2-=dir*(far>8?6:3);
  Stick(px2-v.Me.X,py2-v.Me.Y);
  pad.SetSliderValue(Xbox360Slider.RightTrigger,(byte)(far>(box?9:7)?255:0));
  // na defesa, LT (fecha a linha de passe) e A (pressiona) sempre segurados. Nunca B, que e carrinho.
  pad.SetSliderValue(Xbox360Slider.LeftTrigger,(byte)(theirs?255:0));
  pad.SetButtonState(Xbox360Button.A,theirs&&far>3.1);   // solta ao tomar a bola, para nao virar passe
  Note=(theirs?"pressiona ":"busca ")+far.ToString("0");
 }
}
