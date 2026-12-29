using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Hud {
 static GraphicsPath Outline(int w,int h,int r){
  var path=new GraphicsPath();
  int d=2*r;
  path.AddArc(0,0,d,d,180,90);path.AddArc(w-d-1,0,d,d,270,90);
  path.AddArc(w-d-1,h-d-1,d,d,0,90);path.AddArc(0,h-d-1,d,d,90,90);
  path.CloseFigure();return path;
 }
 static void Round(Control c,int radius){
  using(var path=Outline(c.Width+1,c.Height+1,radius))c.Region=new Region(path);
 }
 void StyleCard(Panel p){
  Round(p,14);
  p.Paint+=(s,e)=>{
   e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
   using(var line=new Pen(edge))
   using(var path=Outline(p.Width,p.Height,14))e.Graphics.DrawPath(line,path);
  };
 }
 void DrawBrand(object sender,PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  DrawLogo(g,new Rectangle(14,13+BarHeight,48,48));
 }
 readonly System.Diagnostics.Stopwatch effects=System.Diagnostics.Stopwatch.StartNew();
 readonly Timer animation=new Timer{Interval=40};
 Bitmap stadium;
 double liveStart;
 void StartGold(){
  var path=System.IO.Path.Combine(Application.StartupPath,"imagens","estadio.png");
  if(System.IO.File.Exists(path)){
   using(var source=Image.FromFile(path))stadium=new Bitmap(source,preview.Size);
  }
  run.Paint+=GoldShine;
  animation.Tick+=(s,e)=>{
   if(WindowState==FormWindowState.Minimized||!Visible)return;
   if(preview.Visible&&(preview.Image==null||effects.Elapsed.TotalSeconds-liveStart<0.65))preview.Invalidate();
   if(run.Enabled&&run.BackColor==mint&&effects.Elapsed.TotalSeconds%5<1.6)run.Invalidate();
  };
  animation.Start();
  Disposed+=(s,e)=>{animation.Dispose();if(stadium!=null)stadium.Dispose();};
 }
 void GoldShine(object sender,PaintEventArgs e){
  if(!run.Enabled||run.BackColor!=mint)return;
  int x=(int)(effects.Elapsed.TotalSeconds%5*300)-110;
  if(x>=run.Width)return;
  var strip=new Rectangle(x,0,100,run.Height);
  using(var b=new LinearGradientBrush(strip,Color.Transparent,Color.White,18f)){
   b.InterpolationColors=new ColorBlend{Colors=new[]{Color.Transparent,Color.FromArgb(95,Color.White),Color.Transparent},Positions=new[]{0f,.5f,1f}};
   e.Graphics.FillRectangle(b,strip);
  }
 }
 void DrawStandby(object sender,PaintEventArgs e){
  double t=effects.Elapsed.TotalSeconds;
  float alpha=preview.Image==null?1f:(float)(1-(t-liveStart)/.6);
  if(alpha<=0)return;
  if(alpha>=1){PaintArena(e.Graphics,t);return;}
  using(var layer=new Bitmap(preview.Width,preview.Height))
  using(var attr=new System.Drawing.Imaging.ImageAttributes()){
   using(var g=Graphics.FromImage(layer))PaintArena(g,t);
   attr.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix{Matrix33=alpha});
   e.Graphics.DrawImage(layer,preview.ClientRectangle,0,0,layer.Width,layer.Height,GraphicsUnit.Pixel,attr);
  }
 }
 void PaintArena(Graphics g,double t){
  if(stadium!=null)g.DrawImageUnscaled(stadium,0,0);else g.Clear(bgColor);
  var saved=g.Save();
  g.ScaleTransform(preview.Width/544f,preview.Height/306f);
  g.SmoothingMode=SmoothingMode.AntiAlias;
  for(int side=-1;side<=1;side+=2){
   int x=272+side*198;
   int end=x-side*93+(int)(63*Math.Sin(t*.62+side));
   using(var light=new LinearGradientBrush(new Point(0,60),new Point(0,218),Color.FromArgb(64,235,244,255),Color.Transparent))
    g.FillPolygon(light,new[]{new Point(x-12,60),new Point(x+12,60),new Point(end+65,218),new Point(end-65,218)});
  }
  using(var spark=new SolidBrush(mint)){
   for(int i=0;i<58;i++){
    float x=(float)((i*137)%544+9*Math.Sin(t+i)),y=(float)((i*67+t*(6+i%9))%231);
    spark.Color=Color.FromArgb((int)(140+100*Math.Sin(i+t*2)),mint);
    g.FillEllipse(spark,x,y,1+i%3,2);
   }
   for(int i=0;i<12;i++){
    double a=Math.Pow(Math.Max(0,Math.Sin(t*2.1+i*3.7)),24);
    if(a<.04)continue;
    int x=(i*179+43)%544,y=188+i*31%39;
    spark.Color=Color.FromArgb((int)(65*a),Color.White);g.FillEllipse(spark,x-6,y-6,12,12);
    spark.Color=Color.FromArgb((int)(255*a),Color.White);g.FillEllipse(spark,x-2,y-2,4,4);
   }
  }
  using(var title=new Font("Arial Black",36,FontStyle.Italic,GraphicsUnit.Pixel))
  using(var tag=new Font("Segoe UI",11,FontStyle.Bold,GraphicsUnit.Pixel))
  using(var note=new Font("Segoe UI",13,GraphicsUnit.Pixel))
  using(var gold=new SolidBrush(mint))
  using(var center=new StringFormat{Alignment=StringAlignment.Center}){
   g.DrawString("E V E N T O   S E M A N A L",tag,gold,272,84,center);
   var fmt=StringFormat.GenericTypographic;
   float first=g.MeasureString("PRÉVIA",title,544,fmt).Width;
   float start=(544-first-11-g.MeasureString("DO JOGO",title,544,fmt).Width)/2;
   g.DrawString("PRÉVIA",title,Brushes.White,start,107,fmt);
   g.DrawString("DO JOGO",title,gold,start+first+11,107,fmt);
   g.DrawString("A prévia aparece ao jogar em segundo plano.",note,Brushes.White,272,169,center);
   fmt.Dispose();
  }
  g.Restore(saved);
 }
}
