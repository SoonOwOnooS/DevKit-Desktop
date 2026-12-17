// Off-screen D3D11. Textures stay on the device and only XYUV changes per frame.
#define NOMINMAX
#include <windows.h>
#include <d3d11.h>
#include <dcomp.h>
#pragma comment(lib,"dcomp.lib")
#include <dxgi1_6.h>
#pragma comment(lib,"dxgi.lib")
#include <d3dcompiler.h>
#include <wrl/client.h>
#include <vector>
#include <algorithm>
#include <cstdint>
using Microsoft::WRL::ComPtr;
#define API extern "C" __declspec(dllexport)
static void check(HRESULT h){if(FAILED(h))throw h;}
static const char shader[]=R"HLSL(
cbuffer Params : register(b0){float4 transform;float4 options;}
struct Pixel {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
Pixel VS(float4 v:POSITION){Pixel p;p.p=float4(v.xy*transform.xy+transform.zw,0,1);p.uv=v.zw;return p;}
Texture2D tex:register(t0);
SamplerState samp:register(s0);
float4 PS(Pixel p):SV_Target {return tex.Sample(samp,p.uv)*options.x;}
Pixel Tri(uint id:SV_VertexID){
 Pixel p;p.uv=float2((id<<1)&2,id&2);
 p.p=float4(p.uv*float2(2,-2)+float2(-1,1),0,1);return p;
}
float4 Resolve(Pixel p):SV_Target {
 uint w,h;tex.GetDimensions(w,h);
 float2 x=float2(2.0/w,0),y=float2(0,2.0/h);
 float4 mid=tex.SampleLevel(samp,p.uv,0);
 float4 avg=(tex.SampleLevel(samp,p.uv+x,0)+tex.SampleLevel(samp,p.uv-x,0)
            +tex.SampleLevel(samp,p.uv+y,0)+tex.SampleLevel(samp,p.uv-y,0))*.25;
 // Restore fine lines after resolving 2x2 samples. Leave alpha silhouettes alone.
 float3 detail=clamp(mid.rgb-avg.rgb,-.07,.07);
 mid.rgb=clamp(mid.rgb+.45*detail*smoothstep(.9,1.0,min(mid.a,avg.a)),0,mid.a);
 // The WPF profile button sits below this visual. Reveal just its face;
 // the window and portrait swap chain stay attached throughout chat.
 if(options.w>0){
   float edge=length(p.p.xy-options.yz)-options.w;
   mid*=1-options.x*(1-smoothstep(-.75,.75,edge));
 }
 return mid;
}
)HLSL";
struct Layer {
 ComPtr<ID3D11ShaderResourceView> srv;
 ComPtr<ID3D11Buffer> idx;
 UINT count,vertices;
 float opacity;
};
struct Renderer{
 ComPtr<ID3D11Device> dev;
 ComPtr<ID3D11DeviceContext> dc;
 ComPtr<ID3D11VertexShader> vs,tri;
 ComPtr<ID3D11PixelShader> ps,resolve;
 ComPtr<ID3D11BlendState> blend;
 ComPtr<ID3D11RasterizerState> raster;
 ComPtr<ID3D11InputLayout> layout;
 ComPtr<ID3D11SamplerState> samp;
 ComPtr<ID3D11Buffer> vb,params;
 ComPtr<ID3D11Texture2D> hi,display,read;
 ComPtr<ID3D11ShaderResourceView> hiResource;
 ComPtr<ID3D11RenderTargetView> hiTarget,loTarget;
 UINT W=0,H=0,ss=1,total=0;
 std::vector<Layer> layers;
 std::vector<float> cached;
 ComPtr<ID3DBlob> compile(const char* fn,const char* target){
  ComPtr<ID3DBlob> code,log;check(D3DCompile(shader,sizeof(shader)-1,nullptr,nullptr,nullptr,fn,target,D3DCOMPILE_OPTIMIZATION_LEVEL3,0,&code,&log));return code;
 }
 WCHAR adapterName[128]={};
 bool init(IDXGIAdapter* adapter){
  D3D_FEATURE_LEVEL level=D3D_FEATURE_LEVEL_11_0;
  if(FAILED(D3D11CreateDevice(adapter,adapter?D3D_DRIVER_TYPE_UNKNOWN:D3D_DRIVER_TYPE_HARDWARE,
       nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,&level,1,D3D11_SDK_VERSION,&dev,nullptr,&dc)))return false;
  ComPtr<IDXGIDevice> gpu;ComPtr<IDXGIAdapter> selected;DXGI_ADAPTER_DESC desc={};
  if(SUCCEEDED(dev.As(&gpu))&&SUCCEEDED(gpu->GetAdapter(&selected))&&SUCCEEDED(selected->GetDesc(&desc)))
    wcscpy_s(adapterName,desc.Description);
  return true;
 }
 Renderer(){
  // Request a high performance adapter only for this renderer. Do not change Windows settings.
  wchar_t value[32]={};GetEnvironmentVariableW(L"DEVKIT_GPU",value,32);
  ComPtr<IDXGIFactory6> factory;
  if(_wcsicmp(value,L"system")!=0 && SUCCEEDED(CreateDXGIFactory1(IID_PPV_ARGS(&factory)))){
   for(UINT i=0;;i++){
    ComPtr<IDXGIAdapter1> adapter;
    if(FAILED(factory->EnumAdapterByGpuPreference(i,DXGI_GPU_PREFERENCE_HIGH_PERFORMANCE,IID_PPV_ARGS(&adapter))))break;
    DXGI_ADAPTER_DESC1 desc={};
    if(FAILED(adapter->GetDesc1(&desc))||(desc.Flags&DXGI_ADAPTER_FLAG_SOFTWARE))continue;
    if(init(adapter.Get()))break;
   }
  }
  if(!dev&&!init(nullptr))throw E_FAIL;
  auto a=compile("VS","vs_5_0"),b=compile("PS","ps_5_0"),c=compile("Tri","vs_5_0"),d=compile("Resolve","ps_5_0");
  check(dev->CreateVertexShader(a->GetBufferPointer(),a->GetBufferSize(),nullptr,&vs));
  check(dev->CreatePixelShader(b->GetBufferPointer(),b->GetBufferSize(),nullptr,&ps));
  check(dev->CreateVertexShader(c->GetBufferPointer(),c->GetBufferSize(),nullptr,&tri));
  check(dev->CreatePixelShader(d->GetBufferPointer(),d->GetBufferSize(),nullptr,&resolve));
  D3D11_INPUT_ELEMENT_DESC element={"POSITION",0,DXGI_FORMAT_R32G32B32A32_FLOAT,0,0,D3D11_INPUT_PER_VERTEX_DATA,0};
  check(dev->CreateInputLayout(&element,1,a->GetBufferPointer(),a->GetBufferSize(),&layout));
  D3D11_SAMPLER_DESC sd={};sd.Filter=D3D11_FILTER_MIN_MAG_MIP_LINEAR;
  sd.AddressU=sd.AddressV=sd.AddressW=D3D11_TEXTURE_ADDRESS_CLAMP;sd.ComparisonFunc=D3D11_COMPARISON_NEVER;
  sd.MaxLOD=D3D11_FLOAT32_MAX;sd.MipLODBias=-.4f;sd.MaxAnisotropy=1;
  check(dev->CreateSamplerState(&sd,&samp));
  D3D11_BLEND_DESC desc={};auto& rt=desc.RenderTarget[0];rt.BlendEnable=TRUE;
  rt.SrcBlend=rt.SrcBlendAlpha=D3D11_BLEND_ONE;rt.DestBlend=rt.DestBlendAlpha=D3D11_BLEND_INV_SRC_ALPHA;
  rt.BlendOp=rt.BlendOpAlpha=D3D11_BLEND_OP_ADD;rt.RenderTargetWriteMask=D3D11_COLOR_WRITE_ENABLE_ALL;
  check(dev->CreateBlendState(&desc,&blend));
  D3D11_RASTERIZER_DESC rs={};rs.CullMode=D3D11_CULL_NONE;rs.FillMode=D3D11_FILL_SOLID;rs.DepthClipEnable=TRUE;
  check(dev->CreateRasterizerState(&rs,&raster));
  D3D11_BUFFER_DESC cb={};cb.ByteWidth=32;cb.BindFlags=D3D11_BIND_CONSTANT_BUFFER;
  check(dev->CreateBuffer(&cb,nullptr,&params));
 }
 void add(UINT w,UINT h,UINT n,UINT k,float alpha,const BYTE* pixels){
  if(!n||!k||n>200||k>200||!w||!h||w>16384||h>16384)throw E_INVALIDARG;
  Layer m;m.vertices=(n+1)*(k+1);m.opacity=alpha;
  D3D11_TEXTURE2D_DESC td={};td.Width=w;td.Height=h;td.ArraySize=1;td.Format=DXGI_FORMAT_R8G8B8A8_UNORM;td.SampleDesc.Count=1;
  td.BindFlags=D3D11_BIND_SHADER_RESOURCE|D3D11_BIND_RENDER_TARGET;td.MiscFlags=D3D11_RESOURCE_MISC_GENERATE_MIPS;
  ComPtr<ID3D11Texture2D> tex;check(dev->CreateTexture2D(&td,nullptr,&tex));
  dc->UpdateSubresource(tex.Get(),0,nullptr,pixels,w*4,0);check(dev->CreateShaderResourceView(tex.Get(),nullptr,&m.srv));dc->GenerateMips(m.srv.Get());
  std::vector<UINT> ids;
  for(UINT j=1;j<=k;j++)for(UINT i=1;i<=n;i++){
    UINT c=j*(n+1)+i,a=c-n-2;ids.insert(ids.end(),{a,a+1,c,a,c,c-1});
  }
  m.count=UINT(ids.size());D3D11_BUFFER_DESC ib={};ib.ByteWidth=m.count*4;ib.Usage=D3D11_USAGE_IMMUTABLE;ib.BindFlags=D3D11_BIND_INDEX_BUFFER;
  D3D11_SUBRESOURCE_DATA data={ids.data(),0,0};check(dev->CreateBuffer(&ib,&data,&m.idx));
  total+=m.vertices;layers.emplace_back(std::move(m));vb.Reset();
 }
 void resize(UINT w,UINT h){
  if(W==w&&H==h)return;
  if(!w||!h||w>8192||h>8192)throw E_INVALIDARG;
  W=H=0;dc->ClearState();loTarget.Reset();hiTarget.Reset();hiResource.Reset();hi.Reset();display.Reset();read.Reset();
  ss=w*h<=4200000&&w<=4096&&h<=4096?2:1;
  D3D11_TEXTURE2D_DESC td={};td.Width=w;td.Height=h;td.MipLevels=td.ArraySize=1;
  td.Format=DXGI_FORMAT_B8G8R8A8_UNORM;td.SampleDesc.Count=1;
  td.Usage=D3D11_USAGE_STAGING;td.CPUAccessFlags=D3D11_CPU_ACCESS_READ;
  check(dev->CreateTexture2D(&td,nullptr,&read));
  td.Usage=D3D11_USAGE_DEFAULT;td.CPUAccessFlags=0;td.BindFlags=D3D11_BIND_RENDER_TARGET;
  check(dev->CreateTexture2D(&td,nullptr,&display));check(dev->CreateRenderTargetView(display.Get(),nullptr,&loTarget));
  if(ss==2){
   td.Width*=2;td.Height*=2;td.BindFlags|=D3D11_BIND_SHADER_RESOURCE;
   check(dev->CreateTexture2D(&td,nullptr,&hi));check(dev->CreateRenderTargetView(hi.Get(),nullptr,&hiTarget));check(dev->CreateShaderResourceView(hi.Get(),nullptr,&hiResource));
  }
  W=w;H=h;
 }
 void view(UINT factor){D3D11_VIEWPORT v={0,0,float(W*factor),float(H*factor),0,1};dc->RSSetViewports(1,&v);}
 void render(UINT w,UINT h,const float* box,const BYTE* buf,UINT bytes,BYTE* out,const float* dial=nullptr){
  const bool packed=bytes==total*4+layers.size();
  if(!packed&&bytes!=total*16+layers.size())throw E_INVALIDARG;
  const BYTE* visible=buf+(bytes-layers.size());
  if(packed){
   if(cached.size()!=total*4)throw E_INVALIDARG;
   auto xy=reinterpret_cast<const uint16_t*>(buf);
   for(UINT i=0;i<total;i++){
    cached[4*i]=(int(xy[2*i])-4096)*(1.f/16);
    cached[4*i+1]=(int(xy[2*i+1])-4096)*(1.f/16);
   }
   buf=reinterpret_cast<const BYTE*>(cached.data());
  }else if(cached.empty()){
   cached.resize(total*4);memcpy(cached.data(),buf,total*16);
  }
  resize(w,h);
  if(!vb){D3D11_BUFFER_DESC bd={};bd.ByteWidth=total*16;bd.BindFlags=D3D11_BIND_VERTEX_BUFFER;bd.Usage=D3D11_USAGE_DYNAMIC;bd.CPUAccessFlags=D3D11_CPU_ACCESS_WRITE;check(dev->CreateBuffer(&bd,nullptr,&vb));}
  D3D11_MAPPED_SUBRESOURCE sub={};check(dc->Map(vb.Get(),0,D3D11_MAP_WRITE_DISCARD,0,&sub));memcpy(sub.pData,buf,total*16);dc->Unmap(vb.Get(),0);
  ID3D11RenderTargetView* rt=ss==2?hiTarget.Get():loTarget.Get();
  ID3D11ShaderResourceView* empty=nullptr;dc->PSSetShaderResources(0,1,&empty);
  dc->OMSetRenderTargets(1,&rt,nullptr);float bg[4]={};dc->ClearRenderTargetView(rt,bg);
  dc->RSSetState(raster.Get());view(ss);
  dc->OMSetBlendState(blend.Get(),nullptr,~0u);
  UINT stride=16,zero=0,base=0;
  dc->IASetInputLayout(layout.Get());dc->IASetVertexBuffers(0,1,vb.GetAddressOf(),&stride,&zero);dc->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
  dc->VSSetShader(vs.Get(),nullptr,0);dc->PSSetShader(ps.Get(),nullptr,0);
  dc->VSSetConstantBuffers(0,1,params.GetAddressOf());dc->PSSetConstantBuffers(0,1,params.GetAddressOf());dc->PSSetSamplers(0,1,samp.GetAddressOf());
  float data[8]={2/box[2],-2/box[3],-1-2*box[0]/box[2],1+2*box[1]/box[3],-1,0,0,0};
  UINT j=0;
  for(auto& m:layers){
   if(visible[j++]){
    if(data[4]!=m.opacity){data[4]=m.opacity;dc->UpdateSubresource(params.Get(),0,nullptr,data,0,0);}
    dc->PSSetShaderResources(0,1,m.srv.GetAddressOf());dc->IASetIndexBuffer(m.idx.Get(),DXGI_FORMAT_R32_UINT,0);dc->DrawIndexed(m.count,0,base);
   }
   base+=m.vertices;
  }
  if(ss==2){
   if(dial){
    memcpy(data+4,dial,sizeof(float)*4);
    dc->UpdateSubresource(params.Get(),0,nullptr,data,0,0);
   }
   view(1);dc->OMSetRenderTargets(1,loTarget.GetAddressOf(),nullptr);dc->OMSetBlendState(nullptr,nullptr,~0u);
   dc->IASetInputLayout(nullptr);dc->VSSetShader(tri.Get(),nullptr,0);dc->PSSetShader(resolve.Get(),nullptr,0);
   dc->PSSetShaderResources(0,1,hiResource.GetAddressOf());dc->Draw(3,0);
  }
  if(!out)return;
  dc->CopyResource(read.Get(),display.Get());check(dc->Map(read.Get(),0,D3D11_MAP_READ,0,&sub));
  for(UINT y=0;y<H;y++)memcpy(out+y*W*4,(BYTE*)sub.pData+y*sub.RowPitch,W*4);
  dc->Unmap(read.Get(),0);
 }
};
API Renderer* Create(){try{return new Renderer;}catch(...){return nullptr;}}
API void Destroy(Renderer* r){delete r;}
API int Add(Renderer* r,UINT w,UINT h,UINT n,UINT k,float alpha,BYTE* pixels,UINT bytes){
 if(!r||!pixels||bytes!=uint64_t(w)*h*4)return 0;
 try{r->add(w,h,n,k,alpha,pixels);return 1;}catch(...){return 0;}
}
API int Frame(Renderer* r,UINT w,UINT h,float* box,BYTE* buf,UINT bytes,BYTE* dst,UINT length){
 if(!r||!box||!buf||!dst||length!=uint64_t(w)*h*4)return 0;
 try{r->render(w,h,box,buf,bytes,dst);return r->ss;}catch(...){return 0;}
}


API const wchar_t* Adapter(Renderer* r){return r?r->adapterName:L"";}


// DirectComposition visual confined to the right-hand portrait viewport.
// No child HWND, message hook, capture, global graphics setting or window above the app.
#include "Spark.h"
struct Portrait {
 Spark sparks;
 ComPtr<IDCompositionDevice> tree;
 ComPtr<IDCompositionTarget> target;
 ComPtr<IDCompositionVisual> visual;
 ComPtr<IDXGIFactory2> factory;
 ComPtr<IDXGISwapChain1> swap;
 ComPtr<ID3D11Texture2D> buffer;
 UINT W=0,H=0;int X=-1,Y=-1;
 bool attached=false;
 Portrait(Renderer* r,HWND window){
   ComPtr<IDXGIDevice> dx;check(r->dev.As(&dx));
   ComPtr<IDXGIAdapter> adapter;check(dx->GetAdapter(&adapter));
   check(adapter->GetParent(IID_PPV_ARGS(&factory)));
   check(DCompositionCreateDevice(dx.Get(),IID_PPV_ARGS(&tree)));
   check(tree->CreateTargetForHwnd(window,TRUE,&target));
   check(tree->CreateVisual(&visual));
 }
 void hide(){
    if(attached){target->SetRoot(nullptr);tree->Commit();attached=false;}
 }
 ~Portrait(){hide();}
 void show(Renderer* r,int x,int y){
   bool resize=W!=r->W||H!=r->H;
   if(resize){
     buffer.Reset();
     if(!swap){
       DXGI_SWAP_CHAIN_DESC1 d={};d.Width=r->W;d.Height=r->H;d.SampleDesc.Count=1;
       d.Format=DXGI_FORMAT_B8G8R8A8_UNORM;d.BufferCount=2;d.BufferUsage=DXGI_USAGE_RENDER_TARGET_OUTPUT;
       d.Scaling=DXGI_SCALING_STRETCH;d.SwapEffect=DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;
       d.AlphaMode=DXGI_ALPHA_MODE_PREMULTIPLIED;
       check(factory->CreateSwapChainForComposition(r->dev.Get(),&d,nullptr,&swap));
       check(visual->SetContent(swap.Get()));
     }else check(swap->ResizeBuffers(2,r->W,r->H,DXGI_FORMAT_B8G8R8A8_UNORM,0));
     check(swap->GetBuffer(0,IID_PPV_ARGS(&buffer)));W=r->W;H=r->H;
   }
   r->dc->OMSetRenderTargets(0,nullptr,nullptr);
   r->dc->CopyResource(buffer.Get(),r->display.Get());
   check(swap->Present(1,0));
   if(!attached||resize||X!=x||Y!=y){
      X=x;Y=y;check(visual->SetOffsetX(float(x)));check(visual->SetOffsetY(float(y)));
      if(!attached)check(target->SetRoot(visual.Get()));
      check(tree->Commit());attached=true;
   }
 }
};
API Portrait* ConnectPortrait(Renderer* r,HWND window){
 if(!r||!window)return nullptr;
 try{return new Portrait(r,window);}catch(...){return nullptr;}
}
API void DisconnectPortrait(Portrait* p){delete p;}
API int DisplayPortrait(Portrait* p,Renderer* r,int x,int y,UINT w,UINT h,float* box,BYTE* buf,UINT bytes,const float* dial){
 if(!p||!r||!box||!buf)return 0;
 try{r->render(w,h,box,buf,bytes,nullptr,dial);p->show(r,x,y);return r->ss;}
 catch(...){p->hide();return 0;}
}
// Only read a single alpha sample when the pointer presses or releases.
API int PortraitSpark(Portrait* p,Renderer* r,int x,int y,int click){
 if(!p||!r||!p->attached)return 0;
 try{p->sparks.emit(r,p->tree.Get(),p->visual.Get(),x,y,click!=0);return 1;}catch(...){return 0;}
}
API int PortraitHit(Renderer* r,int x,int y){
 if(!r||!r->display||x<0||y<0||UINT(x)>=r->W||UINT(y)>=r->H)return 0;
 D3D11_BOX region={UINT(x),UINT(y),0,UINT(x+1),UINT(y+1),1};
 r->dc->CopySubresourceRegion(r->read.Get(),0,0,0,0,r->display.Get(),0,&region);
 D3D11_MAPPED_SUBRESOURCE sub={};
 if(FAILED(r->dc->Map(r->read.Get(),0,D3D11_MAP_READ,0,&sub)))return 0;
 const auto alpha=static_cast<const BYTE*>(sub.pData)[3];
 r->dc->Unmap(r->read.Get(),0);return alpha>=45;
}

#include "NativeWheel.h"
