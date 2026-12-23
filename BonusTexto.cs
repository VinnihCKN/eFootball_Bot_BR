using System;
using System.Threading.Tasks;
using System.Drawing;
using System.Drawing.Imaging;
using Windows.Foundation;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
partial class Hud {
 static async Task<string> ReadBonusText(Bitmap b){
  var engine=OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language("pt-BR"))??OcrEngine.TryCreateFromUserProfileLanguages();
  if(engine==null)throw new InvalidOperationException("OCR do Windows indisponível.");
  var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  byte[] bytes=new byte[b.Width*b.Height*4];
  try{System.Runtime.InteropServices.Marshal.Copy(data.Scan0,bytes,0,bytes.Length);}finally{b.UnlockBits(data);}
  using(var writer=new Windows.Storage.Streams.DataWriter()){writer.WriteBytes(bytes);using(var image=SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),BitmapPixelFormat.Bgra8,b.Width,b.Height,BitmapAlphaMode.Ignore)){
   var op=engine.RecognizeAsync(image);while(((IAsyncInfo)op).Status==AsyncStatus.Started)await Task.Delay(30);var result=op.GetResults();
   return result.Text;}
  }
 }
}

