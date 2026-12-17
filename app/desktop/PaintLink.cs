using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Windows.Input;

internal sealed partial class Studio {
 internal Info PaintTarget{get{return info;}}
 internal int ArtworkId{get{return mode=="bones"&&selectedPart>=0?selectedPart:LayerId;}}
 internal void AddPaintAction(Action edit){
   var button=WorkspaceBar.ActionButton("paint","补图","在绘画区编辑原始图层   Ctrl + Enter",edit,false,true);
   var bar=G<DockPanel>("StudioBar");
   G<StackPanel>("EditFiles").Children.Add(button);
   Action compact=()=>{
     ((StackPanel)button.Content).Children[1].Visibility=bar.ActualWidth<760?Visibility.Collapsed:Visibility.Visible;
     if(bar.ActualWidth<760)button.Width=32;else button.Width=double.NaN;
   };
   bar.SizeChanged+=(s,e)=>compact();compact();
 }
 internal async Task<bool> AllowPaintProject(){
   if(busy||running)return false;
   CommitEffect();
   if(!dirty)return true;
   var choice=ConfirmLeave(true);
   if(choice==StudioPrompt.Choice.Save){await Save("project");return !dirty;}
   return choice==StudioPrompt.Choice.Discard;
 }
 internal async Task WithPaintSnapshot(Action<string> work){
   if(info==null||busy||running||picked!=null||Drawing)throw new InvalidOperationException("请结束当前操作再补图。");
   CommitEffect();Stop();Lock(true);Note("准备分层画稿…");
   try{
     await Flush();
     if(changes.Count!=0||temporary!=null)throw new InvalidOperationException("仍有操作未完成，稍后再试。");
     await Task.Run(()=>PaintFile.Scratch(dir=>{
       var path=Path.Combine(dir,"current.rig.json");
       pipe.Ask(new{save=new{kind="project",target=path}});
       work(path);
     }));
   }finally{Lock(false);Note("Ctrl + Enter   ·   编辑部件原图");}
 }
 internal async Task ReceivePaint(string file,bool linked){
   var old=info;bool previous=dirty;
   string prior=mode;double x=centerX,y=centerY,z=zoom;
   // Either the user chose to open a new project, or this file contains
   // the complete current rig, including edits not yet saved to disk.
   dirty=false;
   try{await Load(file);}
   finally{dirty=info==old?previous:true;}
   if(info==old)throw new InvalidOperationException("无法载入画稿，原工程已保留。"+L("Note").Text);
   loaded=null;
   if(linked){
     Mode(prior,false);
     centerX=x;centerY=y;zoom=z;Redraw();
   }
   Note((linked?"补图已回传，保留骨架与动作":"已从画稿建立分层工程")+"   ·   Ctrl + S 另存工程，Ctrl + Enter 补图");
 }
}

internal sealed partial class PaintPage {
 Info link;
 object[] slotOrder;
 internal bool CanTransfer{get{return !Busy&&!drag&&!sizing&&sheet==null;}}
 internal Info PaintTarget{get{return link;}}
 internal void SendToStudio(){
   var app=owner as Quick;if(app!=null&&CanTransfer)app.TransferPaint();
 }
 internal void LinkArtwork(Info target,bool fresh){
   link=target;
   if(fresh){
     slotOrder=doc.layers.Select(l=>l.identity).ToArray();
     for(int i=0;i<doc.layers.Count;i++)if(doc.layers[i].ownerId<0)doc.layers[i].ownerId=i;
   }
   RefreshState();
 }
 internal void FocusPart(int id){
   int i=doc.layers.FindIndex(l=>l.ownerId==id&&l.name=="脸");
   if(i<0)i=doc.layers.FindIndex(l=>l.ownerId==id);
   if(i>=0)SelectLayer(i);
   view.Focus();Say("补图  ·  "+Layer.name+"   ·   Ctrl + Enter 回传工作室");
 }
 internal void AcceptLayers(PaintFile layers,Info info,int id){
   Reset(layers,null);
   for(int i=0;i<layers.layers.Count;i++){
     var l=layers.layers[i];
     if(l.ownerId>=0&&l.ownerId<info.layers.Length&&info.profile=="bloom"&&
        layers.layers.Count(item=>item.ownerId==l.ownerId)==1)l.name=info.layers[l.ownerId].name;
   }
   LinkArtwork(info,true);Rebuild();Fit();FocusPart(id);
 }
 internal void TransferState(bool active){Wait(active,active?"正在同步角色图层…":"Ctrl + Enter   ·   送入角色工作室");}
 internal void WriteArtwork(string dir,string project){
   var serializer=new JavaScriptSerializer();
   string meta=Path.Combine(dir,"layers.json");
   if(project==null){
      var file=Path.Combine(dir,"drawing.psd");
      var copy=doc.Clone();
      foreach(var item in copy.layers){item.pixels=item.Display();item.mask=null;item.maskOff=false;}
      copy.Write(file);
      File.WriteAllText(meta,serializer.Serialize(new{current=index,name=source==null?"绘画稿":Path.GetFileNameWithoutExtension(source),layers=copy.layers}));
      PaintFile.Bridge("paint-create",dir,file);
      return;
   }
   // Merge supplemental layers into their underlying part *in the transfer
   // copy only*. Original layer order is the identity used by the rig.
   var slots=new List<PaintLayer>();int selected=0;
   for(int i=0;i<doc.layers.Count;i++){
     var current=doc.layers[i];
     if(slots.Count<slotOrder.Length&&slotOrder[slots.Count]==current.identity)slots.Add(current);
     else{
       if(slots.Count==0||slotOrder.Contains(current.identity))throw new Exception("原部件的顺序已改变。请恢复图层顺序，或另存为分层 PSD。");
       if(current.visible){
          var lower=slots.Last();
          int left=Math.Min(lower.x,current.x),top=Math.Min(lower.y,current.y);
          int right=Math.Max(lower.x+lower.w,current.x+current.w),bottom=Math.Max(lower.y+lower.h,current.y+current.h);
          if((long)(right-left)*(bottom-top)>36000000)throw new Exception("合成范围过大。");
          var group=new PaintFile{width=right-left,height=bottom-top};
          foreach(var part in new[]{lower,current}){
             var next=part.Copy();next.x-=left;next.y-=top;next.visible=true;group.layers.Add(next);
          }
          var result=new PaintLayer(lower.name,group.width,group.height){x=left,y=top,groups=lower.groups};
          new System.Windows.Media.Imaging.FormatConvertedBitmap(group.Composite(),System.Windows.Media.PixelFormats.Bgra32,null,0).CopyPixels(result.pixels,result.w*4,0);
          slots[slots.Count-1]=result;
       }
     }
     if(index==i)selected=slots.Count-1;
   }
   if(slots.Count!=slotOrder.Length)throw new Exception("有已绑定的原图层被删除。请撤销删除后再回传。");
   File.WriteAllText(meta,serializer.Serialize(new{doc.width,doc.height,current=selected,layers=slots}));
   for(int i=0;i<slots.Count;i++)File.WriteAllBytes(Path.Combine(dir,i+".raw"),slots[i].Display());
   PaintFile.Bridge("paint-apply",dir,project);
 }
}

internal partial class Quick {
 bool receivingPaint;
 void EnsureStudio(){
   if(studio!=null)return;
   studio=new Studio(this);studio.AddPaintAction(EditArtwork);
 }
 async void EditArtwork(){await OpenArtwork();}
 internal async Task OpenArtwork(){
   if(studio==null||studio.InRun||studio.Busy||!studio.Ready||receivingPaint)return;
   if(paint==null)paint=new PaintPage(this);
   if(!paint.CanTransfer)return;
   int part=studio.ArtworkId;
   if(paint.PaintTarget==studio.PaintTarget){
     Navigate("paint",null);paint.FocusPart(part);return;
   }
   if(!paint.MayDiscard())return;
   try{
     PaintFile layers=null;
     await studio.WithPaintSnapshot(file=>layers=PaintFile.Read(file,true));
     Navigate("paint",null);paint.AcceptLayers(layers,studio.PaintTarget,part);
   }catch(Exception e){PaintError(e);}
 }
 internal async void TransferPaint(){await ApplyArtwork();}
 internal async Task ApplyArtwork(){
   if(receivingPaint||paint==null||!paint.CanTransfer||studio!=null&&studio.Busy)return;
   bool linked=paint.PaintTarget!=null;
   string dir=Path.Combine(Path.GetTempPath(),"DevKit-Send-"+Guid.NewGuid().ToString("N"));
   try{
     EnsureStudio();
     if(linked&&paint.PaintTarget!=studio.PaintTarget)throw new Exception("工作室已切换工程。请将画稿另存为 PSD 后打开，防止覆盖其他角色。");
     if(!linked&&!await studio.AllowPaintProject())return;
     receivingPaint=true;paint.TransferState(true);Directory.CreateDirectory(dir);
     if(linked)await studio.WithPaintSnapshot(file=>paint.WriteArtwork(dir,file));
     else await Task.Run(()=>paint.WriteArtwork(dir,null));
     ShowPage("studio",null,true,true);
     await studio.ReceivePaint(Path.Combine(dir,"next.rig.json"),linked);
     paint.LinkArtwork(studio.PaintTarget,!linked);
   }catch(Exception e){PaintError(e);}
   finally{
     receivingPaint=false;paint.TransferState(false);
     try{
       if(Directory.Exists(dir)){
         foreach(var f in Directory.GetFiles(dir))File.Delete(f);
         Directory.Delete(dir);
       }
     }catch(IOException){}catch(UnauthorizedAccessException){}
   }
 }
 void PaintError(Exception ex){
#if TEST
   throw new Exception("Paint transfer",ex);
#else
   MessageBox.Show(this,ex.GetBaseException().Message,"绘画与角色工作室",MessageBoxButton.OK,MessageBoxImage.Warning);
#endif
 }
}
