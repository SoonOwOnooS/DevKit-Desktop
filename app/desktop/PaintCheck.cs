#if TEST
using System;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal partial class Quick {
 internal async Task CheckPaint(string dir){
   ShowInTaskbar=false;ShowActivated=false;Opacity=0;Atmosphere.Still=true;
   Width=776;Height=585;Show();await Task.Delay(250);
   Navigate("all",null);await Task.Delay(350);catalog.Verify();Desk.Snapshot(pad.Root,dir,"paint-catalog");
   catalog.ClickCard("paint");await Task.Delay(300);
   if(page!="paint"||!paint.IsVisible)throw new Exception("Paint navigation");
   Desk.Snapshot(pad.Root,dir,"paint-small");
   paint.TestKeys();Desk.Snapshot(pad.Root,dir,"shortcuts");SendKey(Key.Escape);
   if(!paint.CanTransfer)throw new Exception("Shortcut sheet did not close");
   var width=paint.ViewWidth;SendKey(Key.F8);UpdateLayout();
   if(paint.ViewWidth<width+260)throw new Exception("Canvas not expanded");
   SendKey(Key.F8);UpdateLayout();if(Math.Abs(paint.ViewWidth-width)>1)throw new Exception("Panels did not return");
   paint.TestPenInput();paint.CheckLibrary();await Task.Delay(120);Desk.Snapshot(pad.Root,dir,"brush-panel");SendKey(Key.Escape);
   SendKey(Key.F1);if(guideText.Text!=tips["paint"])throw new Exception("Paint help");SendKey(Key.Escape);
   SendKey(Key.M);SendKey(Key.B);
   await paint.CheckDrawing(dir,()=>{
     TogglePaint();if(page!="all")throw new Exception("Paint return");
     TogglePaint();if(page!="paint")throw new Exception("Paint re-entry");
   });
   Width=1360;Height=860;await Task.Delay(250);
   Desk.Snapshot(pad.Root,dir,"paint-large");
   SendKey(Key.F7);await Task.Delay(160);Desk.Snapshot(pad.Root,dir,"paint-colors");paint.CheckColors();SendKey(Key.Escape);
   paint.CheckAdjust();await Task.Delay(100);
   Desk.Snapshot(pad.Root,dir,"paint-adjust");
   paint.CheckEnd();
   await paint.CheckHsl();
   Night.Toggle(this);await Task.Delay(850);Desk.Snapshot(pad.Root,dir,"paint-night");
   Night.Toggle(this);await Task.Delay(740);
   Width=776;Height=585;Navigate("studio",null);
   for(int i=0;i<200&&studio.Busy;i++)await Task.Delay(100);
   for(int i=0;i<100&&!studio.Ready;i++)await Task.Delay(100);
   await Task.Delay(350);UpdateLayout();
   var clips=(ComboBox)studio.Root.FindName("Clips");var left=(FrameworkElement)studio.Root.FindName("Left");
   if(!studio.Ready||clips.ActualWidth<90)throw new Exception("Missing action space "+clips.ActualWidth+" "+((TextBlock)studio.Root.FindName("Note")).Text);
   Desk.Snapshot(pad.Root,dir,"editor-small");
   SendKey(Key.F8);if(left.IsVisible)throw new Exception("Studio panel hide");
   SendKey(Key.F8);if(!left.IsVisible)throw new Exception("Studio panel restore");
   Console.WriteLine("PASS F8 in both editors, action width "+clips.ActualWidth);
   await CheckTransfer(dir);Close();
   Console.WriteLine("Paint OK");
 }
}
internal partial class Quick {
 async Task CheckTransfer(string dir){
   try{
     await studio.WithPaintSnapshot(file=>File.Copy(file,Path.Combine(dir,"before-paint.json"),true));
     await OpenArtwork();await Task.Delay(150);UpdateLayout();
     if(page!="paint"||paint.PaintTarget==null||!paint.CanTransfer)throw new Exception("Missing linked artwork");
     Desk.Snapshot(pad.Root,dir,"linked-paint");
     paint.TestPatch();
     await ApplyArtwork();await Task.Delay(550);UpdateLayout();
     if(page!="studio"||!studio.Ready||studio.PaintTarget!=paint.PaintTarget)throw new Exception("Studio roundtrip");
     await studio.WithPaintSnapshot(file=>File.Copy(file,Path.Combine(dir,"painted.rig.json"),true));
     Desk.Snapshot(pad.Root,dir,"linked-studio");
     SendKey(Key.F5);await Task.Delay(500);if(!studio.InRun)throw new Exception("Linked playback");
     SendKey(Key.Escape);await Task.Delay(150);
     studio.TestDiscard();await OpenArtwork();paint.TestDraft();await ApplyArtwork();await Task.Delay(380);
     if(studio.PaintTarget.layers.Length!=2||studio.PaintTarget.width!=256)throw new Exception("Layered paint to studio");
     await studio.WithPaintSnapshot(file=>File.Copy(file,Path.Combine(dir,"draft-before.json"),true));
     await OpenArtwork();paint.TestPatch();await ApplyArtwork();await Task.Delay(360);
     await studio.WithPaintSnapshot(file=>File.Copy(file,Path.Combine(dir,"draft-after.json"),true));
     Console.WriteLine("PASS built-in texture patch, live playback, two-layer transfer and linked repaint");
     string path=Path.Combine(dir,"source.psd");
     if(File.Exists(path)){
       await OpenArtwork();
       var drawing=await Task.Run(()=>PaintFile.Read(path));
       paint.TestFile(drawing,path);
       await ApplyArtwork();await Task.Delay(360);
       if(studio.PaintTarget.layers.Length!=drawing.layers.Count)throw new Exception("Missing PSD layers");
       await studio.WithPaintSnapshot(file=>File.Copy(file,Path.Combine(dir,"full-before.json"),true));
       await OpenArtwork();paint.TestPatch();await ApplyArtwork();await Task.Delay(360);
       await studio.WithPaintSnapshot(file=>File.Copy(file,Path.Combine(dir,"full-after.json"),true));
       Console.WriteLine("PASS PSD studio transfer and repaint "+drawing.layers.Count+" layers");
     }
   }finally{paint.CheckEnd();studio.ClearTestDirty();}
 }
}
internal sealed partial class Studio {
 internal void ClearTestDirty(){dirty=false;}
 internal void TestDiscard(){testChoice=opening=>StudioPrompt.Choice.Discard;}
}
internal sealed partial class PaintPage {
 internal void TestKeys(){
   Require(DockKey(Key.OemQuestion,false,ModifierKeys.Shift),"Shortcut key");
   UpdateLayout();
   var list=Controls<ScrollViewer>(sheet).First();
   Require(list.ActualWidth>500&&list.ActualHeight>150&&list.ScrollableHeight>0,"Shortcut list not scrollable");
 }
 internal void TestFile(PaintFile d,string path){
   Reset(d,path);
   SelectLayer(d.layers.FindIndex(l=>l.visible&&!l.hasMask&&l.w>50&&l.h>50&&l.x>=0&&l.y>=0&&l.x+l.w<=d.width&&l.y+l.h<=d.height));
 }
 internal void TestPenInput(){
   Require(inkSource!=null&&System.Runtime.InteropServices.Marshal.SizeOf(typeof(PenPacket))==120,"Pen window or native packet layout");
   Reset(PaintFile.Blank(380,300),null);Position(1,0,0);fit=false;
   var save=ink;Choose(Tool.Brush);size.Value=22;flow.Value=100;hard.Value=100;
   Func<int,int,uint,PenPacket> pkt=(x,y,w)=>{
     Point pos=view.PointToScreen(new Point(x,y));
     return new PenPacket{pointer=new PointerInfo{x=(int)Math.Round(pos.X),y=(int)Math.Round(pos.Y),flags=4},mask=1,pressure=w};
   };
   Require(OnCanvas(new Point(80,80)),"Canvas blocked");
   InkPoint(12,pkt(21,40,128),true);
   EndContact(InputRoute.Mouse,0);
   InkPoint(12,pkt(105,40,128),false);InkPoint(12,pkt(171,40,1024),false);InkPoint(12,pkt(252,40,1024),false);
   EndContact(InputRoute.Ink,12);
   Require(!drag&&past.Count==1&&Alpha(55,40)>0&&Alpha(55,40)<160&&Alpha(55,46)==0&&Alpha(201,46)==255,"Ink pressure or interrupted capture");
   var eraser=pkt(201,40,1024);eraser.penFlags=6;
   InkPoint(19,eraser,true);EndContact(InputRoute.Ink,19);
   Require(Alpha(201,40)==0&&Alpha(232,40)==255,"Inverted pen");
   BeginContact(InputRoute.Mouse,0,new Point(50,120),1,false,false);
   EndContact(InputRoute.Stylus,12);
   ContinueContact(InputRoute.Mouse,0,new Point(152,120),1);
   EndContact(InputRoute.Mouse,0);Require(Alpha(94,120)==255,"Mouse fallback");
   BeginContact(InputRoute.Stylus,7,new Point(44,145),.4,false,false);
   ContinueContact(InputRoute.Stylus,7,new Point(158,145),.7);EndContact(InputRoute.Stylus,7);
   Require(Alpha(100,145)>0&&past.Count==4,"Stylus fallback");
   Require(DockKey(Key.D3,false,ModifierKeys.None)&&brush.kind=="square","Shape key");
   DockKey(Key.D1,false,ModifierKeys.Shift);Require(hex.Text==shownColors[0],"Color key");
   DockKey(Key.M,false,ModifierKeys.Shift);Require(maskMode&&Layer.hasMask,"Mask key");
   DockKey(Key.I,false,ModifierKeys.Control);Require(Layer.mask[0]==0,"Invert key");
   DockKey(Key.Delete,false,ModifierKeys.Control|ModifierKeys.Shift);Require(!Layer.hasMask&&!maskMode,"Remove mask key");
   Reset(PaintFile.Blank(1600,1200),null);SetInk(save);PickTip(shortcuts[0]);
   Console.WriteLine("PASS Ink pressure, pen eraser, mixed capture, stylus/mouse fallback and modifier keys");
 }
 internal void TestDraft(){
   Reset(PaintFile.Blank(256,256),null);Position(1,0,0);fit=false;flow.Value=100;size.Value=21;
   Mark(Tool.Brush,45,52,100,52);NewLayer(false);SetInk(Colors.DarkOrange);Mark(Tool.Brush,63,76,104,81);
 }
 internal void TestPatch(){
   Require(doc.layers.Count>1&&Layer.ownerId>=0,"Linked parts");
   var l=Layer;int x=l.x+l.w/2,y=l.y+l.h/2;
   if(!l.visible)Toggle();
   Position(1,0,0);fit=false;size.Value=5;flow.Value=100;hard.Value=100;
   SetInk(Colors.Lime);Mark(Tool.Brush,x,y,x+1,y);
   Require(Alpha(x,y)==255,"Patch pixel");
 }
 internal double ViewWidth{get{return view.ActualWidth;}}
 static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
 byte Alpha(int x,int y){var k=Layer.At(x,y);return k<0?(byte)0:Layer.pixels[k+3];}
 void Mark(Tool value,double x,double y,double u,double v,double force=1){
   Choose(value);BeginStroke(new Point(x,y),force,false,false);Travel(new Point(u,v),force);FinishStroke();
 }
 internal async Task CheckDrawing(string dir,Action returnHere){
   Reset(PaintFile.Blank(480,420),null);fit=false;Position(1,0,0);
   Require(Math.Abs(Force(new StylusPoint(1,1,.15f))-.15)<.001,"Pressure factor");
   pressure.IsChecked=false;Require(Force(new StylusPoint(1,1,.15f))==1,"Bypass pressure");pressure.IsChecked=true;
   flow.Value=100;hard.Value=100;size.Value=20;SetInk(Colors.Red);
   Mark(Tool.Brush,40,40,110,40,.2);
   Require(Alpha(55,40)>0&&Alpha(55,40)<160&&Alpha(55,46)==0,"Light pen");
   Require(Layer.pixels.Length<=128*128*4,"Local stroke grew to document");
   Mark(Tool.Brush,220,260,430,260);Require(Alpha(382,266)==255,"Heavy pen");
   var pixels=new byte[4];((BitmapSource)images[index].Source).CopyPixels(new Int32Rect(382-Layer.x,266-Layer.y,1,1),pixels,4,0);
   Require(pixels[2]==255&&pixels[3]==255,"Dirty rectangle");
   var recorded=doc;returnHere();
   Require(doc==recorded&&camera.Matrix.M11==1&&past.Count==2,"Retained canvas");
   History(false);Require(Alpha(382,266)==0&&Alpha(55,40)>0,"Undo");History(true);Require(Alpha(382,266)==255,"Redo");
   Mark(Tool.Rect,300,245,310,280);ColorArea(true);
   Require(Alpha(304,260)==0&&Alpha(310,260)==255,"Rect cut");
   History(false);Deselect();Require(Alpha(304,260)==255,"Restore");
   Choose(Tool.Lasso);BeginStroke(new Point(275,250),1,false,false);Travel(new Point(335,250),1);Travel(new Point(305,280),1);FinishStroke();
   Require(Allowed(305,260)&&!Allowed(277,265),"Lasso mask");
   SetInk(Colors.Blue);ColorArea(false);
   Require(Layer.pixels[Layer.At(305,260)]==255&&Layer.pixels[Layer.At(277,265)]==0,"Masked color");
   NewLayer(true);Require(Alpha(305,260)==255&&Alpha(277,265)==0,"Selection copy");Deselect();
   Sample(new Point(305,260),false);Mark(Tool.Clone,55,200,55,200);Require(Alpha(55,200)==255,"Clone");
   Mark(Tool.Erase,55,200,55,200);Require(Alpha(55,200)==0,"Erase");History(false);
   Choose(Tool.Brush);BeginStroke(new Point(100,210),1,false,false);CancelGesture();Require(Alpha(100,210)==0,"Cancel stroke");
   Mark(Tool.Rect,45,190,66,211);Choose(Tool.Move);BeginStroke(new Point(55,200),1,false,false);Travel(new Point(100,215),1);
   Require(floating!=null&&cut.pixels[cut.At(55,200)+3]==0,"Live floating selection");
   CancelGesture();Require(floating==null&&Alpha(55,200)==255&&Alpha(100,215)==0,"Cancel selection move");
   Mark(Tool.Move,55,200,100,215);Require(Alpha(55,200)==0&&Alpha(100,215)==255,"Move selection");
   History(false);Require(Alpha(55,200)==255,"Undo move selection");
   NewLayer(false);Sample(new Point(305,260),true);
   Mark(Tool.Clone,355,300,355,300);
   Require(Alpha(355,300)==255&&Layer.pixels[Layer.At(355,300)]==255,"Sample all layers onto blank plane");
   History(false);History(false);
   var h=new byte[]{0,0,255,163};Hsl(h,0,120,0,0);Require(h[0]==0&&h[1]==255&&h[2]==0&&h[3]==163,"HSL");
   PickLayer(229,260);Require(index==0,"Select lower layer");
   PickLayer(305,260);Require(index==1,"Select upper layer");
   opacity.Value=50;Require(Layer.opacity==.5,"Layer opacity");
   Layer.groups=new[]{"衣领","笔触"};Layer.name="补图";var psd=Path.Combine(dir,"roundtrip.psd");var png=Path.Combine(dir,"roundtrip.png");
   await Task.Run(()=>{doc.Write(psd);doc.Write(png);});
   var d=await Task.Run(()=>PaintFile.Read(psd));var layer=d.layers[1];
   Require(d.layers.Count==2&&layer.groups[1]=="笔触"&&layer.name=="补图"&&Math.Abs(layer.opacity-.5)<.005&&layer.pixels[layer.At(55,200)]==255,"PSD roundtrip");
   d=await Task.Run(()=>PaintFile.Read(png));layer=d.layers[0];
   Require(Math.Abs(layer.pixels[layer.At(55,200)+3]-128)<=1&&layer.pixels[3]==0,"Transparent PNG");
   Console.WriteLine("Input, compositing, undo, page switch, PNG and PSD OK");
   await CheckRetouch(dir);
   var path=Path.Combine(dir,"source.psd");
   if(File.Exists(path)){
     var test=await Task.Run(()=>PaintFile.Read(path));Reset(test,path);
     Console.WriteLine("Read PSD "+test.width+" x "+test.height+" layers "+test.layers.Count);
     var copy=Path.Combine(dir,"edited.psd");
     NewLayer(false);SetInk(Colors.Red);Position(1,0,0);
     Mark(Tool.Brush,1510,2180,1538,2190);Require(Layer.pixels.Length<1024*1024,"Large layer touch-up was not cropped");
     await Task.Run(()=>doc.Write(copy));var round=await Task.Run(()=>PaintFile.Read(copy));
     Require(round.layers.Count==test.layers.Count+1&&round.layers[index].pixels[round.layers[index].At(1510,2180)+3]==255,"Edited PSD roundtrip");
     for(int i=0;i<test.layers.Count;i++){
       var a=test.layers[i];var b=round.layers[i<index?i:i+1];
       Require(a.name==b.name&&a.visible==b.visible&&a.x==b.x&&a.y==b.y&&a.w==b.w&&a.h==b.h&&Math.Abs(a.opacity-b.opacity)<.005,"PSD properties "+i);
       Require(a.hasMask==b.hasMask&&a.maskOff==b.maskOff,"PSD mask status "+i);
       if(a.hasMask)for(int k=0;k<a.mask.Length;k++)if(a.mask[k]!=b.mask[k])throw new Exception("PSD mask "+i+" at "+k);
       for(int k=0;k<a.pixels.Length;k++)if(a.pixels[k]!=b.pixels[k])throw new Exception("Layer pixel "+i+" at "+k);
     }
     Console.WriteLine("PSD copy preserved all original raster planes after adding a brush layer, masks="+test.layers.FindAll(l=>l.hasMask).Count);
     Reset(test,path);SetInk(Color.FromRgb(128,57,78));
   }else Reset(d,png);
   Choose(Tool.Brush);
 }
 internal void CheckLibrary(){
   Require(chips.IsVisible&&shownColors.Count>=10&&layers.ActualHeight>=48,"Dock overlap");
   var shapes=new HashSet<string>();
   foreach(var tip in shortcuts){UseShape(tip);shapes.Add(Convert.ToBase64String(brush.Stamp(32,100)));}
   Require(shapes.Count==8,"Shape stamps must differ");
   UseShape(shortcuts[0]);TogglePixels();
   Require(RenderOptions.GetBitmapScalingMode(images[0])==BitmapScalingMode.NearestNeighbor,"Pixel toggle");
   TogglePixels();Position(4,0,0);Require(RenderOptions.GetBitmapScalingMode(images[0])==BitmapScalingMode.HighQuality,"Smooth zoom");Fit();
   Console.WriteLine("PASS eight brush silhouettes, dock swatches and 400% smooth preview");
   double savedSize=size.Value;
   StartBrushSize(new Point(60,60));DragBrushSize(new Point(95,20));Require(size.Value>savedSize&&hard.Value>68,"Right drag");EndBrushSize(true);
   Require(size.Value==savedSize,"Revert drag");
   StartBrushSize(new Point(60,60));EndBrushSize(false);Require(sheet!=null,"Right click");
 }
 internal async Task CheckRetouch(string dir){
   Reset(PaintFile.Blank(240,180),null);fit=false;Position(1,0,0);
   flow.Value=100;size.Value=18;hard.Value=100;SetInk(Colors.Red);
   Mark(Tool.Pencil,40,60,120,60);Mark(Tool.Pencil,180,60,190,60);
   Mark(Tool.Wand,42,60,42,60);
   Require(Allowed(100,60)&&!Allowed(181,60)&&!Allowed(6,6),"Contiguous magic wand");
   Deselect();SetInk(Colors.Blue);Mark(Tool.Fill,42,60,42,60);
   Require(Layer.pixels[Layer.At(100,60)]==255&&Layer.pixels[Layer.At(181,60)]==0,"Contiguous paint bucket");
   SetInk(Colors.Green);Mark(Tool.Replace,45,60,54,60);Require(Layer.pixels[Layer.At(45,60)+1]>0,"Replacement");
   Mark(Tool.Blur,60,60,68,60);
   SetInk(Colors.Red);Mark(Tool.Mixer,100,60,111,60);Require(Layer.pixels[Layer.At(111,60)]>0,"Wet mix");
   Mark(Tool.Smudge,114,60,140,60);Require(Alpha(134,60)>0,"Smudge");
   Mark(Tool.Crop,5,10,175,135);Require(cropPending,"Crop preview");Crop();
   Require(doc.width==170&&doc.height==125&&Alpha(35,50)>0,"Cropped layers");
   History(false);Require(doc.width==240&&Alpha(40,60)>0,"Undo crop");fit=false;Position(1,0,0);
   Mark(Tool.Rect,21,31,122,96);ToggleMask();
   int at=Layer.At(40,60),far=Layer.At(184,60);
   Require(maskMode&&Layer.Alpha(at)==255&&Layer.Alpha(far)==0&&Layer.pixels[far+3]==255,"Non destructive selection mask");
   Mark(Tool.Brush,40,60,60,60);Require(Layer.Alpha(at)==0&&Layer.pixels[at+3]==255,"Paint mask");
   History(false);Require(Layer.Alpha(at)==255,"Undo mask");
   History(true);Require(Layer.Alpha(at)==0,"Redo mask");
   SetInk(Colors.White);Mark(Tool.Brush,40,60,60,60);Require(Layer.Alpha(at)==255,"White restores");
   InvertMask();Require(Layer.Alpha(far)>0&&Layer.Alpha(at)==0,"Invert mask");
   var path=Path.Combine(dir,"mask-retouch.psd");await Task.Run(()=>doc.Write(path));
   var check=await Task.Run(()=>PaintFile.Read(path));
   Require(check.layers[0].Alpha(at)==0&&check.layers[0].pixels[at+3]==255&&check.layers[0].Alpha(far)>0,"Mask PSD round trip");
   ToggleMask();NewLayer(true);SetInk(Colors.White);Mark(Tool.Brush,40,60,42,60);
   Require(doc.layers[0].pixels[at]!=Layer.pixels[at]||doc.layers[0].pixels[at+1]!=Layer.pixels[at+1],"Duplicated layer shares pixels");
   SelectLayer(0);History(false);History(true);Require(doc.layers[1].pixels[at]==255,"Redo with changed selection");
   var hue=new byte[]{0,0,255,128,255,0,0,255};
   Hsl(hue,0,120,0,0,1);Hsl(hue,4,120,0,0,1);
   Require(hue[1]==255&&hue[3]==128&&hue[4]==255&&hue[5]==0,"Selective HSL");
   Console.WriteLine("PASS wand, fill, crop, pencil, replace, mixer, smudge, layered masks, undo/redo and selective HSL");
   int imported=0;
   foreach(var tip in tips){
     if(tip.key.Length==0)continue;
     Require(Preview(tip)!=null,"Brush preview");imported++;
   }
   Console.WriteLine("PASS loaded brush presets "+imported);
 }
 static IEnumerable<T> Controls<T>(DependencyObject node) where T:DependencyObject{
   if(node is T)yield return (T)node;
   for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)foreach(var c in Controls<T>(VisualTreeHelper.GetChild(node,i)))yield return c;
 }
 void Tap(string name){
   var b=Controls<Button>(sheet).First(i=>i.Content is TextBlock&&((TextBlock)i.Content).Text==name);
   b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));
 }
 internal void CheckColors(){
   Require(sheet!=null,"Color window");var sliders=Controls<Slider>(sheet).ToArray();
   sliders[0].Value=120;sliders[1].Value=100;sliders[2].Value=100;
   Require(ink.G==255&&ink.R==0&&ink.B==0,"HSB wheel");Tap("＋ 存色");
   Require(File.ReadAllText(Path.Combine(PaintFolder,"palette.txt")).Contains("00FF00"),"Local swatch");
 }
 internal async Task CheckHsl(){
   var prev=Layer;Adjust();UpdateLayout();
   var sliders=Controls<Slider>(sheet).ToArray();sliders[0].Value=135;sliders[1].Value=-40;sliders[2].Value=30;
   Tap("确定");for(int i=0;i<120&&sheet!=null;i++)await Task.Delay(40);
   Require(sheet==null&&Layer!=prev&&!Layer.pixels.SequenceEqual(prev.pixels),"Apply HSL");
   History(false);Require(Layer==prev,"Non-destructive HSL undo");saved=doc;
   Console.WriteLine("PASS color controls, swatches, HSL apply and undo");
 }
 internal void CheckAdjust(){Adjust();Require(sheet!=null,"HSL window");}
 internal void CheckEnd(){CancelGesture();saved=doc;}
}
#endif
