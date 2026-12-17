// Native launcher. Five card pairs are uploaded once at full DPI. The OS
// compositor samples time independently of both the shell and the rig worker.
#include <cmath>
#include <chrono>
namespace launcher {
using Time=std::chrono::steady_clock;
constexpr int N=5;
double ease(double x){x=std::clamp(x,0.,1.);return x*x*(3-2*x);}
struct Pose {float x,y,w,h,opacity,highlight;};
struct Item {
 ComPtr<IDCompositionVisual> root,face;
 ComPtr<IDCompositionScaleTransform> scale;
 ComPtr<IDCompositionEffectGroup> tint,alpha;
};
struct Menu {
 ComPtr<ID3D11Device> device;
 ComPtr<ID3D11DeviceContext> ctx;
 ComPtr<IDCompositionDevice> scene;
 ComPtr<IDCompositionTarget> target;
 ComPtr<IDCompositionVisual> root;
 Item item[N];
 int W,H,goal=1,hover=-1,down=-1;
 double x=0,y=0,w=0,h=0,dpi=1,from=1,duration=0;
 Time::time_point started;
 bool flat=false,shown=false;
 Menu(HWND window,UINT width,UINT height,const BYTE* images):W(width),H(height){
   check(D3D11CreateDevice(nullptr,D3D_DRIVER_TYPE_HARDWARE,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,
     nullptr,0,D3D11_SDK_VERSION,&device,nullptr,&ctx));
   ComPtr<IDXGIDevice> adapter;check(device.As(&adapter));
   check(DCompositionCreateDevice(adapter.Get(),IID_PPV_ARGS(&scene)));
   check(scene->CreateTargetForHwnd(window,FALSE,&target));
   check(scene->CreateVisual(&root));
   for(auto& a:item){
     check(scene->CreateVisual(&a.root));check(scene->CreateVisual(&a.face));
     check(scene->CreateScaleTransform(&a.scale));check(a.root->SetTransform(a.scale.Get()));
     check(scene->CreateEffectGroup(&a.alpha));check(a.root->SetEffect(a.alpha.Get()));
     check(scene->CreateEffectGroup(&a.tint));check(a.face->SetEffect(a.tint.Get()));
     for(auto v:{a.root.Get(),a.face.Get()}){
       ComPtr<IDCompositionSurface> s;
       check(scene->CreateSurface(W,H,DXGI_FORMAT_B8G8R8A8_UNORM,DXGI_ALPHA_MODE_PREMULTIPLIED,&s));
       POINT pt={};ComPtr<IDXGISurface> surf;
       check(s->BeginDraw(nullptr,IID_PPV_ARGS(&surf),&pt));
       ComPtr<ID3D11Texture2D> tex;check(surf.As(&tex));
       D3D11_BOX part={UINT(pt.x),UINT(pt.y),0,UINT(pt.x+W),UINT(pt.y+H),1};
       ctx->UpdateSubresource(tex.Get(),0,&part,images,4*W,0);images+=W*H*4;
       check(s->EndDraw());check(v->SetContent(s.Get()));
     }
     check(a.root->AddVisual(a.face.Get(),TRUE,nullptr));check(root->AddVisual(a.root.Get(),TRUE,nullptr));
   }
 }
 ~Menu(){if(target){target->SetRoot(nullptr);scene->Commit();}}
 double at(double t)const{
   return duration<=0||t>=duration?goal:goal+(from-goal)*std::pow(std::max(0.,1-t/duration),3.5);
 }
 double elapsed()const{return std::chrono::duration<double>(Time::now()-started).count();}
 Pose pose(int n,double pos)const{
   double offset=n-pos;offset-=N*std::floor(offset/N+.5);
   double z=std::abs(offset),c=std::cos(.445*offset),d=1/(1+.51*(1-c));
   double span=std::min({h,1.35*w,540.});
   double bh=std::min(78.,span*.177)*d*(.63+.37*c),bw=std::min(w,445.)*d;
   double shift=span*.479*std::sin(.445*offset)*(1-.09*(1-c));
   double alpha=std::max(.38,1-.207*z)*ease((2.5-z)*2.75);
   double focus=ease(1-z);
   if(flat){
     bh=std::min(71.,h/N-8.);bw=std::min(425.,w-18.);
     shift=(n-2)*std::min(85.,bh+8);alpha=1;focus=(n==(goal%N+N)%N);
   }
   return {float(x+dpi*(w-bw)*.5),float(y+dpi*((h-bh)*.5+shift)),float(dpi*bw/W),float(dpi*bh/H),float(alpha),float(focus)};
 }
 int hit(int px,int py){
   if(!shown)return -1;
   double position=at(elapsed());
   for(int i=0;i<N;i++){
     auto p=pose(i,position);
     if(p.opacity>.22&&px>=p.x&&px<=p.x+p.w*W&&py>=p.y&&py<=p.y+p.h*H)return i;
   }
   return -1;
 }
 void render(){
   constexpr int samples=32;
   for(int i=0;i<N;i++){
     auto& a=item[i];Pose poses[samples+1];
     for(int k=0;k<=samples;k++)poses[k]=pose(i,at(duration*k/samples));
     auto animate=[&](float Pose::*member,auto setter){
       if(duration==0){check(setter(poses[samples].*member));return;}
       ComPtr<IDCompositionAnimation> curve;check(scene->CreateAnimation(&curve));
       const double dt=duration/samples;
       for(int k=0;k<samples;k++){
          float v=poses[k].*member,next=poses[k+1].*member;
          check(curve->AddCubic(k*dt,v,float((next-v)/dt),0,0));
       }
       check(curve->End(duration,poses[samples].*member));check(setter(curve.Get()));
     };
     animate(&Pose::x,[&](auto v){return a.root->SetOffsetX(v);});
     animate(&Pose::y,[&](auto v){return a.root->SetOffsetY(v);});
     animate(&Pose::w,[&](auto v){return a.scale->SetScaleX(v);});
     animate(&Pose::h,[&](auto v){return a.scale->SetScaleY(v);});
     animate(&Pose::opacity,[&](auto v){return a.alpha->SetOpacity(v);});
     animate(&Pose::highlight,[&](auto v){return a.tint->SetOpacity(v);});
   }
   check(scene->Commit());
 }
 void turn(int step,bool instant){
   auto pos=at(elapsed());
   goal+=std::clamp(step,-4,4);
   from=pos;
   if(std::abs(goal-from)>N)from+=N*std::round((goal-from)/N);
   duration=instant||flat?0:std::min(.34,.195+.038*std::abs(goal-from));
   started=Time::now();render();
 }
 void highlight(int index,int pressed,bool instant){
   if(hover==index&&down==pressed)return;
   for(int i=0;i<N;i++){
     if((i==hover)==(i==index)&&(i==down)==(i==pressed))continue;
     float b=i==pressed?2.f:i==index?5.f:0.f;
     float a=i==down?2.f:i==hover?5.f:0.f;
     ComPtr<IDCompositionAnimation> curve;check(scene->CreateAnimation(&curve));
     float t=instant?.001f:.115f;
     check(curve->AddCubic(0,a,3*(b-a)/t,-3*(b-a)/(t*t),(b-a)/(t*t*t)));
     check(curve->End(t,b));check(item[i].root->SetTransform(item[i].scale.Get()));
     check(offsets[i]->SetOffsetX(curve.Get()));
   }
   hover=index;down=pressed;check(scene->Commit());
 }
 ComPtr<IDCompositionVisual> offsets[N];
 void init(){
   for(int i=0;i<N;i++){
     check(scene->CreateVisual(&offsets[i]));
     check(root->RemoveVisual(item[i].root.Get()));
     check(offsets[i]->AddVisual(item[i].root.Get(),TRUE,nullptr));
     check(root->AddVisual(offsets[i].Get(),TRUE,nullptr));
   }
 }
};
}
using WheelView=launcher::Menu;
API WheelView* NewWheel(HWND hwnd,UINT w,UINT h,BYTE* pixels,int size){
 if(!hwnd||!pixels||!w||!h||w>4096||h>2048||size!=w*h*40)return nullptr;
 WheelView* m=nullptr;
 try{m=new WheelView(hwnd,w,h,pixels);m->init();return m;}catch(...){delete m;return nullptr;}
}
API void EndWheel(WheelView* view){delete view;}
API int PlaceWheel(WheelView* v,int active,int flat,int n,double x,double y,double w,double h,double dpi){
 try{
   if(!active){v->shown=false;check(v->target->SetRoot(nullptr));check(v->scene->Commit());return 1;}
   v->flat=flat!=0;v->x=x;v->y=y;v->w=w;v->h=h;v->dpi=dpi;
   v->duration=0;v->from=v->goal=n;
   v->highlight(-1,-1,true);v->shown=true;check(v->target->SetRoot(v->root.Get()));v->render();return 1;
 }catch(...){return 0;}
}
API int RollWheel(WheelView* view,int step,int instant){
 try{view->turn(step,instant!=0);return 1;}catch(...){return 0;}
}
API int WheelInput(WheelView* view,int x,int y,int down,int still){
 try{int hit=view->hit(x,y);view->highlight(hit,down,still!=0);return hit;}catch(...){return -2;}
}
