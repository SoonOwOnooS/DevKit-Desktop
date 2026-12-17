using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

internal sealed partial class PaintPage {
 readonly List<Image> masks=new List<Image>();
 readonly List<Border> maskFrames=new List<Border>();
 Button maskEdit,maskReverse,maskPause,maskDrop;
 void MaskBar(StackPanel host){
   var row=Row();
   maskEdit=Cmd("蒙版",ToggleMask,"添加白色蒙版，已有选区时只显示选区。再点切换图层和蒙版");
   maskReverse=Cmd("反相",InvertMask,"反转当前蒙版");
   maskPause=Cmd("停用",()=>{BeginEdit();Layer.maskOff=!Layer.maskOff;maskMode=false;Rebuild();},"停用或启用蒙版");
   maskDrop=Cmd("移除",()=>{BeginEdit();Layer.mask=null;Layer.maskOff=false;maskMode=false;Rebuild();},"移除蒙版，保留原像素");
   foreach(var b in new[]{maskEdit,maskReverse,maskPause,maskDrop}){b.Height=25;row.Children.Add(b);}
   maskEdit.ToolTip+="   Shift + M";maskReverse.ToolTip+="   Ctrl + I";
   maskPause.ToolTip+="   Shift + I";maskDrop.ToolTip+="   Ctrl + Shift + Delete";
   host.Children.Add(row);
 }
 void MaskStatus(){
   if(maskEdit==null)return;
   maskReverse.Visibility=maskPause.Visibility=maskDrop.Visibility=Layer.hasMask?Visibility.Visible:Visibility.Collapsed;
   maskEdit.Width=Layer.hasMask?double.NaN:215;
   ((TextBlock)maskPause.Content).Text=Layer.maskOff?"启用":"停用";
   ((TextBlock)maskEdit.Content).Text=maskMode?"回图层":Layer.hasMask?"编蒙版":"＋   添加图层蒙版";
   for(int j=0;j<maskFrames.Count;j++)maskFrames[j].BorderBrush=maskMode&&j==index?Theme.Ink("#D98B57"):Brushes.Transparent;
   if(maskMode)Say("正在画蒙版  ·  黑藏白显，D 黑白，X 交换");
 }
 void ToggleMask(){
   if(!Layer.hasMask){
     BeginEdit();var l=Layer;l.mask=new byte[l.w*l.h];
     for(int y=0;y<l.h;y++)for(int x=0;x<l.w;x++)if(selection==null||Allowed(x+l.x,y+l.y))l.mask[y*l.w+x]=255;
     Deselect();maskMode=true;Rebuild();
   }else{
     if(Layer.maskOff){BeginEdit();Layer.maskOff=false;Rebuild();}
     maskMode=!maskMode;
   }
   if(maskMode){Choose(Tool.Brush);SetInk(Colors.Black);}
   MaskStatus();
 }
 void InvertMask(){
   if(!Layer.hasMask)return;
   BeginEdit();var l=Layer;l.mask=(byte[])l.mask.Clone();
   for(int i=0;i<l.mask.Length;i++)if(selection==null||Allowed(i%l.w+l.x,i/l.w+l.y))l.mask[i]=(byte)(255-l.mask[i]);
   ShowLayer(index);UpdateMaskThumb(index);MaskStatus();
 }
 void MaskPreview(DockPanel row,int id,Border preview){
   preview.Background=Theme.Ink("#15A28286");
   preview.MouseLeftButtonDown+=(s,e)=>{maskMode=false;SelectLayer(id);e.Handled=true;};
   var thumb=masks[id]=new Image{Width=25,Height=25,Stretch=Stretch.Uniform};
   var border=maskFrames[id]=new Border{Child=thumb,Width=29,Height=29,BorderThickness=new Thickness(1.5),Margin=new Thickness(0,0,5,0),
       Background=Theme.Ink("#59495B"),ToolTip="点击编辑蒙版，Shift 点击停用或启用"};
   if(!doc.layers[id].hasMask)return;
   border.MouseLeftButtonDown+=(s,e)=>{
     e.Handled=true;maskMode=false;SelectLayer(id);
     if(System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Shift){
       BeginEdit();Layer.maskOff=!Layer.maskOff;Rebuild();
     }else ToggleMask();
   };
   Add(row,border,Dock.Left);UpdateMaskThumb(id);
 }
 void UpdateMaskThumb(int id){
   if(id<0||id>=masks.Count||!doc.layers[id].hasMask)return;
   var l=doc.layers[id];var p=new byte[25*25];
   for(int y=0;y<25;y++)for(int x=0;x<25;x++)p[y*25+x]=l.mask[(int)((y+.5)*l.h/25)*l.w+(int)((x+.5)*l.w/25)];
   masks[id].Source=BitmapSource.Create(25,25,96,96,PixelFormats.Gray8,null,p,25);
   masks[id].Opacity=l.maskOff?.32:1;
 }
 void PaintMaskArea(bool clear){
   BeginEdit();var l=Layer;l.mask=(byte[])l.mask.Clone();
   int gray=(ink.R*54+ink.G*183+ink.B*19)>>8;double t=flow.Value/100;
   for(int j=0;j<l.mask.Length;j++)if(Allowed(l.x+j%l.w,l.y+j/l.w))l.mask[j]=clear?(byte)0:Byte(l.mask[j]*(1-t)+gray*t);
   UpdateMaskThumb(index);ShowLayer(index);
 }
}
