using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using System.ComponentModel;
using System.Collections.Generic;

// Palette for the native shell. Only paint properties participate. Character
// textures, previews, cover art and the renderer never go through a filter.
internal static class Night {
 static readonly string file=System.IO.Path.Combine(Engine.Root,"night-mode.txt");
 internal static bool On{get;private set;}
 static Night(){
#if !TEST
   On=File.Exists(file);
#endif
 }
 // Inherited state also reaches children created later, including pages in
 // the navigation cache. Each separate presentation root opts in explicitly.
 static readonly DependencyProperty Active=DependencyProperty.RegisterAttached("Active",typeof(bool),typeof(Night),
   new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.Inherits,AppearanceChanged));
 internal static void Initialize(FrameworkElement root){root.SetValue(Active,On);}
 static void AppearanceChanged(DependencyObject sender,DependencyPropertyChangedEventArgs args){
   var e=sender as FrameworkElement;
   if(e==null)return;
   if(e is HomeArt||e is HomeArt.Facets||e is MusicMeter)e.InvalidateVisual();
   if((bool)args.NewValue){
     e.Loaded+=Ready;
     if(e.IsLoaded)Attach(e);
   }else{
     e.Loaded-=Ready;Detach(e,null);
   }
 }
 static void Ready(object sender,RoutedEventArgs args){Attach((FrameworkElement)sender);}
 internal static void Settle(Quick owner){
   if((bool)owner.GetValue(Active)!=On)Initialize(owner);
#if !TEST
   try{
     if(On!=File.Exists(file)){
       if(On)File.WriteAllText(file,"dark");else File.Delete(file);
     }
   }catch(Exception ex){
     if(!(ex is IOException||ex is UnauthorizedAccessException))throw;
     MessageBox.Show(owner,ex.Message,"保存外观设置");return;
   }
#endif
 }
 internal static void Toggle(Quick owner){
   if(owner.pad.SkyMoving){
     On=!On;owner.pad.SyncSky();owner.pad.PlaySky();return;
   }
   HomeArt.Eclipse sweep=null;
   try{sweep=owner.pad.PrepareSky();}
   catch(System.Runtime.InteropServices.COMException){} // Device loss: apply the palette without the still.
   On=!On;
   Initialize(owner);
   owner.pad.SyncSky();
   owner.pad.ShowSky(sweep);
 }
 // WPF cards are tinted by the inherited theme. The drawn title band
 // needs the same two endpoints resolved before its drawing is recorded.
 internal static Brush Selection(bool night=false){
   var fill=Theme.Fade("#4D3046","#903F55",7);
   return night?Paint(fill,Role.Paper):fill;
 }
 enum Role{Paper,Ink,Edge}
 static Color Tint(Color c,Role role){
   int y=(c.R*3+c.G*6+c.B)/10;
   if(c.A==0)return c;
   // The launcher title and its diamonds are highlights on the wine band.
   // Treating the warm diamonds as ordinary backgrounds makes them maroon.
   if(c.A==255){
     int accent=c.R<<16|c.G<<8|c.B;
     if(role==Role.Ink&&accent==0xFFDFB1)return Color.FromRgb(255,232,201);
     if(role==Role.Paper&&accent==0xFFDD9E)return Color.FromRgb(255,216,171);
     if(role==Role.Paper&&accent==0xFFD998)return Color.FromRgb(155,222,221);
   }
   if(role==Role.Ink){
     if(y>=172||c.A<70)return c;
     if(c.R-c.G>44)return Color.FromArgb(c.A,166,204,255);
     if(c.G-c.R>12)return Color.FromArgb(c.A,153,213,203);
     if(y>111)return Color.FromArgb(c.A,175,195,223);
     return y>86?Color.FromArgb(c.A,211,224,243):Color.FromArgb(c.A,236,244,255);
   }
   if(role==Role.Edge){
     if(y<150||c.A<110)return c;
     return y<190?Color.FromArgb(c.A,111,144,182):Color.FromArgb(c.A,73,96,128);
   }
   // Warm primary actions and the live-game state need dark fills behind
   // their light labels, including both ends of each gradient.
   if(c.A==255){
     int rgb=c.R<<16|c.G<<8|c.B;
     if(rgb==0xFFFEFD)return Color.FromRgb(59,80,111);
     if(rgb==0xFFF6F2)return Color.FromRgb(47,67,97);
     if(rgb==0x4D3046)return Color.FromRgb(110,61,83);
     if(rgb==0x903F55)return Color.FromRgb(157,76,94);
     if(rgb==0x412C40||rgb==0x462D40)return Color.FromRgb(32,52,81);
     if(rgb==0x894758||rgb==0x814657||rgb==0x573245)return Color.FromRgb(52,78,114);
   }
   if(y<161||c.A<78)return c;
   if(c.G-c.R>=18)return Color.FromArgb(c.A,47,82,83);
   if(c.R-c.B>43)return Color.FromArgb(c.A,125,61,81);
   if(y<221)return Color.FromArgb(c.A,56,78,112);
   if(y<237)return Color.FromArgb(c.A,47,66,97);
   if(y<245)return Color.FromArgb(c.A,37,55,86);
   if(y<251)return Color.FromArgb(c.A,29,45,70);
   return Color.FromArgb(c.A,23,37,59);
 }
 static Brush Paint(Brush source,Role role){
   var solid=source as SolidColorBrush;
   if(solid!=null){
     var c=Tint(solid.Color,role);
     if(c==solid.Color)return source;
     var b=new SolidColorBrush(c){Opacity=source.Opacity};b.Freeze();return b;
   }
   var gradient=source as GradientBrush;
   if(gradient==null||gradient.HasAnimatedProperties)return source;
   GradientBrush result=null;
   for(int i=0;i<gradient.GradientStops.Count;i++){
     var stop=gradient.GradientStops[i];var c=Tint(stop.Color,role);
     if(c==stop.Color)continue;
     if(result==null)result=(GradientBrush)gradient.CloneCurrentValue();
     result.GradientStops[i].Color=c;
   }
   if(result==null)return source;
   if(result.CanFreeze)result.Freeze();
   return result;
 }

 // Watch local changes such as a selection, hover or a refreshed list. Restore
 // the latest source brush on unload, so cached pages can be reopened in either
 // mode. SetCurrentValue preserves styles, template bindings and data bindings.
 sealed class Slot {
   readonly DependencyProperty property;
   readonly DependencyPropertyDescriptor descriptor;
   readonly Role role;
   Brush original,paint;
   bool queued,removed;
   internal Slot(FrameworkElement e,DependencyProperty p,Role r){
     property=p;role=r;
     descriptor=DependencyPropertyDescriptor.FromProperty(p,e.GetType());
     Update(e);
     descriptor.AddValueChanged(e,Changed);
   }
   void Changed(object sender,EventArgs args){
     var e=(FrameworkElement)sender;
     if(queued||removed||e.GetValue(property)==paint)return;
     // Do not replace a mutable gradient inside its own WPF change notification.
     queued=true;
     e.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.DataBind,new Action(()=>{
       queued=false;if(!removed)Update(e);
     }));
   }
   void Set(FrameworkElement e,Brush brush){
     if(e.ReadLocalValue(property) is Brush)e.SetValue(property,brush);
     else e.SetCurrentValue(property,brush);
   }
   void Update(FrameworkElement e){
     var now=e.GetValue(property) as Brush;
     if(now==paint)return;
     original=now;
     paint=now is ImageBrush&&e.Name=="WorkSurface"?Theme.Ink("#263B57"):
       now is ImageBrush&&e.Name=="StudioBar"?Theme.Fade("#233855","#314A6B",8):Paint(now,role);
     if(paint!=original)Set(e,paint);
   }
   internal void Reset(FrameworkElement e){
     removed=true;
     descriptor.RemoveValueChanged(e,Changed);
     if(paint!=original&&e.GetValue(property)==paint)Set(e,original);
   }
 }
 static readonly DependencyProperty Slots=DependencyProperty.RegisterAttached("Slots",typeof(List<Slot>),typeof(Night));
 static void Add(FrameworkElement e,DependencyProperty p,Role role){
   var src=DependencyPropertyHelper.GetValueSource(e,p);
   if(src.BaseValueSource==BaseValueSource.Inherited||src.BaseValueSource==BaseValueSource.ParentTemplate||src.IsAnimated)return;
   var value=e.GetValue(p) as Brush;
   if(value==null||value is ImageBrush&&e.Name!="WorkSurface"&&e.Name!="StudioBar"||value is DrawingBrush)return;
   var slots=(List<Slot>)e.GetValue(Slots);
   if(slots==null){
     slots=new List<Slot>(3);e.SetValue(Slots,slots);
     e.Unloaded+=Detach;
   }
   slots.Add(new Slot(e,p,role));
 }
 static void Attach(FrameworkElement e){
   if(e.GetValue(Slots)!=null)return;
   if(e is Panel){
     Add(e,Panel.BackgroundProperty,Role.Paper);
     if(e.ReadLocalValue(TextElement.ForegroundProperty)!=DependencyProperty.UnsetValue)Add(e,TextElement.ForegroundProperty,Role.Ink);
   }else if(e is Border){
     Add(e,Border.BackgroundProperty,Role.Paper);Add(e,Border.BorderBrushProperty,Role.Edge);
   }else if(e is Control){
     Add(e,Control.BackgroundProperty,Role.Paper);Add(e,Control.BorderBrushProperty,Role.Edge);
     Add(e,Control.ForegroundProperty,Role.Ink);
   }else if(e is TextBlock){
     Add(e,TextBlock.ForegroundProperty,Role.Ink);Add(e,TextBlock.BackgroundProperty,Role.Paper);
   }else if(e is Shape){
     Add(e,Shape.FillProperty,Role.Paper);Add(e,Shape.StrokeProperty,Role.Ink);
   }
 }
 static void Detach(object sender,RoutedEventArgs args){
   var e=(FrameworkElement)sender;
   var slots=(List<Slot>)e.GetValue(Slots);
   if(slots==null)return;
   e.Unloaded-=Detach;e.ClearValue(Slots);
   foreach(var item in slots)item.Reset(e);
 }
}
