#if TEST
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Collections.Generic;

internal partial class Quick {
 internal async Task CheckBrushPerformance(string dir){
   ShowInTaskbar=false;ShowActivated=false;Opacity=0;Atmosphere.Still=true;
   Width=1360;Height=860;Show();await Task.Delay(300);
   pad.wheel.CheckPointer();Night.Toggle(this);await Task.Delay(800);
   pad.wheel.CheckPointer();Night.Toggle(this);await Task.Delay(800);
   TogglePaint();await Task.Delay(300);
   var path=Path.Combine(dir,"source.psd");
   var file=await Task.Run(()=>PaintFile.Read(path));
   Console.WriteLine("Document {0} x {1} / {2} layers",file.width,file.height,file.layers.Count);
   try{await paint.MeasureBrush(file,dir);}
   finally{paint.CheckEnd();Close();}
 }
}
internal sealed partial class PaintPage {
 static void ReportTimes(string title,List<double> times){
   times.Sort();Console.WriteLine("{0} (n={1}) median {2:F2} p95 {3:F2} max {4:F2} ms, >16.7 ms {5}",
     title,times.Count,times[times.Count/2],times[(int)(times.Count*.95)],times.Last(),times.Count(t=>t>16.67));
 }
 async Task MeasureTrace(int diameter,bool broad,int count=20){
   int gc=GC.CollectionCount(2);
   size.Value=diameter;if(count==20){hard.Value=68;flow.Value=85;}
   var down=new List<double>();var moves=new List<double>();var watch=new Stopwatch();
   for(int stroke=0;stroke<count;stroke++){
     double y=doc.height*.36+stroke*12;
     var at=camera.Transform(new Point(doc.width*.24,y));
     watch.Restart();BeginStroke(at,.7,false,false);watch.Stop();down.Add(watch.Elapsed.TotalMilliseconds);
     for(int j=1;j<=48;j++){
       double t=j/48.0;
       var p=camera.Transform(new Point(doc.width*(.24+(broad?.52:.20)*t),y+Math.Sin(t*Math.PI*2)*90));
       double force=.7+.3*Math.Sin(t*Math.PI);
       watch.Restart();Travel(p,force);watch.Stop();moves.Add(watch.Elapsed.TotalMilliseconds);
       if(j%12==0)await Dispatcher.Yield(DispatcherPriority.Background);
     }
     FinishStroke();await Dispatcher.Yield(DispatcherPriority.Background);
   }
   ReportTimes(diameter+" px down",down);ReportTimes(diameter+" px move",moves);
   Console.WriteLine("Gen2 "+(GC.CollectionCount(2)-gc));
 }
 internal async Task MeasureBrush(PaintFile file,string dir){
   Reset(file,null);Choose(Tool.Brush);NewLayer(false);Fit();
   Mark(Tool.Brush,view.ActualWidth*.5,view.ActualHeight*.5,view.ActualWidth*.55,view.ActualHeight*.51);
   await MeasureTrace(36,false);
   NewLayer(false);doc.layers[index]=new PaintLayer("full",doc.width,doc.height);ShowLayer(index);
   await MeasureTrace(300,true);
   foreach(var t in tips.Where(t=>t.key.Length>0).Take(5)){
     PickTip(t);Console.WriteLine("Imported tip "+t.name);await MeasureTrace(t.diameter,true,4);
   }
   Console.WriteLine("Brush profile complete");
 }
}
#endif
