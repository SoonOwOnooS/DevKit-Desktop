// The portrait is a separate top-level compositor surface. Sparkles over it
// belong to that surface, so the character never covers the pointer feedback.
#include <cmath>
struct Spark {
 ComPtr<IDCompositionSurface> sheet;
 ComPtr<IDCompositionVisual> dots[24];
 ComPtr<IDCompositionEffectGroup> opacity[24];
 int cursor=0;
 void emit(Renderer* r,IDCompositionDevice* scene,IDCompositionVisual* parent,int px,int py,bool click){
   if(!sheet){
     check(scene->CreateSurface(20,20,DXGI_FORMAT_B8G8R8A8_UNORM,DXGI_ALPHA_MODE_PREMULTIPLIED,&sheet));
     unsigned color[400]={};
     for(int i=0;i<400;i++){
       float u=std::abs(i%20-9.5f),v=std::abs(i/20-9.5f);
       float z=u/8+v/10+u*v*.11f;
       if(z<1.22f)color[i]=z>.9f?0xffFFF1D2:0xffD58464;
     }
     POINT origin={};ComPtr<IDXGISurface> target;check(sheet->BeginDraw(nullptr,IID_PPV_ARGS(&target),&origin));
     ComPtr<ID3D11Texture2D> texture;check(target.As(&texture));
     D3D11_BOX box={UINT(origin.x),UINT(origin.y),0,UINT(origin.x+20),UINT(origin.y+20),1};
     r->dc->UpdateSubresource(texture.Get(),0,&box,color,80,0);check(sheet->EndDraw());
   }
   for(int j=0;j<(click?7:1);j++){
     const int i=cursor++%24;
     auto& dot=dots[i];
     if(!dot){
        check(scene->CreateVisual(&dot));check(scene->CreateEffectGroup(&opacity[i]));
        check(dot->SetContent(sheet.Get()));check(dot->SetEffect(opacity[i].Get()));
        check(parent->AddVisual(dot.Get(),TRUE,nullptr));
     }
     float t=click?.36f:.29f,a=(j+.23f)*6.283185f/7;
     float rad=j%2?23.f:33.f;
     float size=i%2?.47f:.76f;
     D2D_MATRIX_3X2_F m={size,0,0,size,0,0};check(dot->SetTransform(m));
     auto anim=[&](float begin,float by,bool fade){
        ComPtr<IDCompositionAnimation> f;check(scene->CreateAnimation(&f));
        if(fade)check(f->AddCubic(0,begin,0,by/(t*t),0));
        else check(f->AddCubic(0,begin,2*by/t,-by/(t*t),0));
        check(f->End(t,begin+by));return f;
     };
     check(dot->SetOffsetX(anim(px-10*size,click?rad*std::cos(a):4,false).Get()));
     check(dot->SetOffsetY(anim(py-10*size,click?rad*std::sin(a):16,false).Get()));
     check(opacity[i]->SetOpacity(anim(.94f,-.94f,true).Get()));
   }
   check(scene->Commit());
 }
};
