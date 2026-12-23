using System.Drawing;partial class Hud {
 static Bitmap PieceRef(string n){if(!cache.ContainsKey(n))cache[n]=Ref(n);return cache[n];}
 static bool PART(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("part"),75+dx,55+dy)>.90;}
 static bool TOURN(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("tourn"),90+dx,510+dy)>.90;}
 static bool EVENTS(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("events"),470+dx,505+dy)>.90;}
 static bool COVER(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("cover"),250+dx,514+dy)>.90;}
 static bool DETAILS(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("details"),270+dx,590+dy)>(dy==0?.90:.84);}
 static bool LIST(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("list"),78+dx,52+dy)>.90;}
 static bool WIN(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("win"),90+dx,270+dy)>.90;}
 static bool WIN2(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("win2"),475+dx,265+dy)>.90;}
 static bool TICK(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("tick"),408+dx,116+dy)>.90;}
 static bool TICKLEFT(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("tickleft"),400+dx,128+dy)>.90;}
 static bool LEVEL(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("level"),90+dx,52+dy)>.90;}
 static bool NOTICE(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("notice"),400+dx,260+dy)>.90;}
 static bool PRO(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("pro"),105+dx,394+dy)>.90;}
 static bool CONFIRM(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("confirm"),420+dx,220+dy)>.90;}
 static bool PENDING(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("pending"),60+dx,145+dy)>.90;}
 static bool CONFIG(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("config"),325+dx,653+dy)>.90;}
 static bool PROF(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("prof"),499+dx,410+dy)>.90;}
 static bool PANEL(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("panel"),690+dx,52+dy)>.90;}
 static bool ON(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("on"),707+dx,263+dy)>.90;}
 static bool ONFOCUS(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("onfocus"),697+dx,262+dy)>.90;}
 static bool OFF(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("off"),707+dx,359+dy)>.90;}
 static bool OFFFOCUS(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("offfocus"),697+dx,358+dy)>.90;}
 static bool SETTINGS(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("settings"),694+dx,160+dy)>.90;}
 static bool ORGANIZE(Bitmap b,int dx=0,int dy=0){return Match(b,PieceRef("organize"),540+dx,388+dy)>.90;}
}