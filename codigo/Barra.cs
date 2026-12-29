using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Barra do programa no lugar da barra branca do Windows: logo, nome, minimizar e fechar nas cores do painel.
partial class Hud {
 [DllImport("user32")] static extern bool ReleaseCapture();
 [DllImport("user32",EntryPoint="SendMessageW")] static extern IntPtr SendCaption(IntPtr h,int msg,IntPtr w,IntPtr l);
 [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h,int what,ref int value,int size);
 const int BarHeight=36;
 Panel bar;static Image logo;
 static Image Logo(){
  if(logo!=null)return logo;
  var path=Path.Combine(Application.StartupPath,"imagens","logo.png");
  try{if(File.Exists(path))using(var s=Image.FromFile(path))logo=new Bitmap(s);}catch{}
  if(logo==null)using(var i=Icon.ExtractAssociatedIcon(Application.ExecutablePath))logo=i.ToBitmap();
  return logo;
 }
 static void DrawLogo(Graphics g,Rectangle r){
  g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
  g.DrawImage(Logo(),r);
 }
 // Sem moldura do Windows, mas com o botão da barra de tarefas minimizando e restaurando como sempre.
 protected override CreateParams CreateParams{get{var p=base.CreateParams;p.Style|=0x00020000|0x00080000;p.ClassStyle|=0x00020000;return p;}}
 class BarPanel:Panel{public BarPanel(){DoubleBuffered=true;ResizeRedraw=true;}}
 class BarButton:Control{
  readonly bool close;bool over,down;
  public BarButton(bool closes){close=closes;SetStyle(ControlStyles.SupportsTransparentBackColor|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint,true);
   SetStyle(ControlStyles.Selectable,false);BackColor=Color.Transparent;Cursor=Cursors.Hand;AccessibleName=closes?"Fechar":"Minimizar";AccessibleRole=AccessibleRole.PushButton;}
  protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){over=down=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   if(over)using(var path=Outline(Width,Height,8))using(var b=new SolidBrush(close?Color.FromArgb(down?255:225,214,48,72):Color.FromArgb(down?80:48,255,255,255)))g.FillPath(b,path);
   int x=Width/2,y=Height/2;
   using(var pen=new Pen(over&&close?Color.White:Color.FromArgb(255,224,150),1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round}){
    if(close){g.DrawLine(pen,x-5,y-5,x+5,y+5);g.DrawLine(pen,x+5,y-5,x-5,y+5);}else g.DrawLine(pen,x-5,y+1,x+5,y+1);
   }
  }
 }
 // Chamar no fim da montagem: abre espaço no alto e desce o que já existe.
 void BuildBar(){
  FormBorderStyle=FormBorderStyle.None;
  ClientSize=new Size(900,600+BarHeight);
  foreach(Control c in Controls)c.Top+=BarHeight;
  bar=new BarPanel{BackColor=bgColor};bar.SetBounds(0,0,900,BarHeight);Controls.Add(bar);
  bar.Paint+=PaintBar;
  var min=new BarButton(false);min.SetBounds(818,5,36,26);min.Click+=(s,e)=>WindowState=FormWindowState.Minimized;
  var end=new BarButton(true);end.SetBounds(858,5,36,26);end.Click+=(s,e)=>Close();
  bar.Controls.Add(min);bar.Controls.Add(end);
  var tip=new ToolTip();tip.SetToolTip(min,"Minimizar");tip.SetToolTip(end,"Fechar");Disposed+=(s,e)=>tip.Dispose();
  bar.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){ReleaseCapture();SendCaption(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}};   // arrasta a janela
  Activated+=(s,e)=>bar.Invalidate();Deactivate+=(s,e)=>bar.Invalidate();
 }
 protected override void OnHandleCreated(EventArgs e){
  base.OnHandleCreated(e);
  try{   // Windows 11: cantos arredondados e contorno dourado (nos outros, nada muda)
   int round=2,gold=0x5A8CB4;DwmSetWindowAttribute(Handle,33,ref round,4);DwmSetWindowAttribute(Handle,34,ref gold,4);
  }catch{}
 }
 void PaintBar(object sender,PaintEventArgs e){
  var g=e.Graphics;var r=new Rectangle(0,0,bar.Width,bar.Height);
  using(var b=new LinearGradientBrush(r,Color.Black,Color.Black,0f)){
   b.InterpolationColors=new ColorBlend{Colors=new[]{Color.FromArgb(30,55,86),Color.FromArgb(21,38,62),Color.FromArgb(13,23,39),Color.FromArgb(10,16,28)},Positions=new[]{0f,.28f,.66f,1f}};
   g.FillRectangle(b,r);
  }
  g.SmoothingMode=SmoothingMode.AntiAlias;
  // faixas de velocidade
  for(int i=0;i<5;i++)using(var b=new SolidBrush(Color.FromArgb(34-i*6,255,226,120))){
   int x=236+i*30,w=15-i*2;g.FillPolygon(b,new[]{new Point(x+14,0),new Point(x+14+w,0),new Point(x-8+w,BarHeight),new Point(x-8,BarHeight)});
  }
  DrawLogo(g,new Rectangle(9,5,26,26));
  using(var f=new Font("Segoe UI",10.5f,FontStyle.Bold|FontStyle.Italic)){
   TextRenderer.DrawText(g,"Efootball",f,new Point(41,8),Color.FromArgb(255,195,91),TextFormatFlags.NoPadding);
   int w=TextRenderer.MeasureText(g,"Efootball",f,Size.Empty,TextFormatFlags.NoPadding).Width;
   TextRenderer.DrawText(g,"Bot BR",f,new Point(41+w+5,8),Color.White,TextFormatFlags.NoPadding);
  }
  using(var b=new LinearGradientBrush(new Rectangle(0,0,bar.Width,2),Color.Black,Color.Black,0f)){   // filete dourado
   bool on=ActiveForm==this;
   b.InterpolationColors=new ColorBlend{Colors=new[]{Color.FromArgb(on?255:140,255,226,90),Color.FromArgb(on?220:110,255,190,60),Color.FromArgb(30,255,190,60)},Positions=new[]{0f,.45f,1f}};
   g.FillRectangle(b,0,bar.Height-2,bar.Width,2);
  }
 }
}
