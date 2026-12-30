#pragma once
// 只读回本测试自建、未挂接窗口的合成树。这里从不创建显示器或窗口捕获项。
#include <d3d11.h>
#include <windows.graphics.directx.direct3d11.interop.h>
#include <winrt/Windows.Graphics.Capture.h>
#include <winrt/Windows.Graphics.DirectX.Direct3D11.h>
#include <winrt/Windows.Graphics.Imaging.h>
#include <winrt/Windows.Storage.Streams.h>
#pragma comment(lib,"d3d11.lib")

namespace popup_test {
using namespace clearbar;
namespace graphics=winrt::Windows::Graphics;
namespace dx=graphics::DirectX;
namespace capture=graphics::Capture;
namespace streams=winrt::Windows::Storage::Streams;

inline dx::Direct3D11::IDirect3DDevice device() {
    winrt::com_ptr<ID3D11Device> d;
    for (auto driver:{D3D_DRIVER_TYPE_HARDWARE,D3D_DRIVER_TYPE_WARP}) {
        if (SUCCEEDED(D3D11CreateDevice(nullptr,driver,nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,
                nullptr,0,D3D11_SDK_VERSION,d.put(),nullptr,nullptr)))break;
    }
    if (!d)throw std::runtime_error("No Direct3D device for popup test");
    winrt::com_ptr<IInspectable> result;
    winrt::check_hresult(CreateDirect3D11DeviceFromDXGIDevice(d.as<IDXGIDevice>().get(),result.put()));
    return result.as<dx::Direct3D11::IDirect3DDevice>();
}

inline void pump(ULONGLONG start) {
    if (GetTickCount64()-start>3000)throw std::runtime_error("Private popup visual timed out");
    MSG msg{};
    while (PeekMessageW(&msg,nullptr,0,0,PM_REMOVE)) { TranslateMessage(&msg); DispatchMessageW(&msg); }
    Sleep(3);
}

template<typename Op> auto wait(Op const& op) {
    auto start=GetTickCount64();
    while (op.Status()==winrt::Windows::Foundation::AsyncStatus::Started)pump(start);
    return op.GetResults();
}

struct Scene {
    static constexpr int w=396,h=288,pad=24;
    comp::Compositor compositor;
    comp::ContainerVisual root=compositor.CreateContainerVisual();
    capture::Direct3D11CaptureFramePool pool{nullptr};
    capture::GraphicsCaptureSession session{nullptr};
    Scene() { root.Size({w,h}); }
    Scene(Scene const&)=delete;
    comp::SpriteVisual add(float x,float y,float width,float height,comp::CompositionBrush const& brush) {
        auto item=compositor.CreateSpriteVisual();
        item.Offset({x,y,0});
        item.Size({width,height});
        item.Brush(brush);
        root.Children().InsertAtTop(item);
        return item;
    }
    void start() {
        wait(compositor.RequestCommitAsync());
        pool=capture::Direct3D11CaptureFramePool::CreateFreeThreaded(device(),
            dx::DirectXPixelFormat::B8G8R8A8UIntNormalized,2,{w,h});
        session=pool.CreateCaptureSession(capture::GraphicsCaptureItem::CreateFromVisual(root));
        session.StartCapture();
    }
    std::vector<BYTE> read() {
        auto begin=GetTickCount64();
        capture::Direct3D11CaptureFrame frame{nullptr};
        while (!(frame=pool.TryGetNextFrame()))pump(begin);
        auto bitmap=wait(graphics::Imaging::SoftwareBitmap::CreateCopyFromSurfaceAsync(frame.Surface()));
        if (bitmap.PixelWidth()!=w || bitmap.PixelHeight()!=h)throw std::runtime_error("Wrong test surface");
        streams::Buffer buffer(w*h*4);
        bitmap.CopyToBuffer(buffer);
        std::vector<BYTE> pixels(w*h*4);
        streams::DataReader::FromBuffer(buffer).ReadBytes(pixels);
        return pixels;
    }
    ~Scene() {
        if (session)session.Close();
        if (pool)pool.Close();
        compositor.Close();
    }
};

using S=Scene;
constexpr int cx=S::w/2,cy=S::h/2,left=S::pad,top=S::pad,right=S::w-left-1,bottom=S::h-top-1;
constexpr int width=right-left+1,height=bottom-top+1;
using Frame=std::vector<BYTE>;

inline int channel(Frame const& p,int x,int y,int k=2) { return p[(y*S::w+x)*4+k]; }

inline void cuts(Scene& s,comp::CompositionColorBrush const& fill,FlyoutGlass const& size) {
    int worst=0,corner=0,edge=0,step=0;
    const auto tint=size.tint();
    for(auto color:{Color{255,183,120,48},Color{255,5,9,18},Color{255,222,245,251},Color{},Color{255,16,44,91}}) {
        fill.Color(color);
        wait(s.compositor.RequestCommitAsync());
        auto start=GetTickCount64();
        Frame frame;
        do {
            frame=s.read();
            if(channel(frame,4,4,3)==color.A && abs(channel(frame,4,4)-color.R)<=2)break;
            pump(start);
        } while(true);
        // 单独核对中性亮度与色度。恒定色切换时，中心不能残留上一帧或边缘光。
        auto expected=[&](int src,int tone) {
            return color.A?(src*(255-tint.A)+tone*tint.A+127)/255:0;
        };
        int rgb[]={expected(color.B,tint.B),expected(color.G,tint.G),expected(color.R,tint.R)};
        for(int y=top;y<=bottom;++y)
            for(int x=left;x<=right;++x) {
                if(channel(frame,x,y,3)!=color.A)throw std::runtime_error("Empty background became opaque");
                int a=std::min(x-left,right-x),b=std::min(y-top,bottom-y);
                for(int k=0;k<3;++k) {
                    int error=abs(channel(frame,x,y,k)-rgb[k]);
                    if(a<8 && b<8)corner=std::max(corner,error);
                    else if(std::min(a,b)<size.band())edge=std::max(edge,error);
                    else worst=std::max(worst,error);
                    if (x==cx && y>top)step=std::max(step,abs(channel(frame,x,y,k)-channel(frame,x,y-1,k)));
                    if (y==cy && x>left)step=std::max(step,abs(channel(frame,x,y,k)-channel(frame,x-1,y,k)));
                }
            }
    }
    printf("Popup %s %s cuts, center %d, edge %d, corner %d, step %d\n",size.menu?"Start":"overflow",
           size.light?"light":"dark",worst,edge,corner,step);
    verify(worst<=4 && edge<=14 && corner<=21 && step<=8,"popup pure colors and missing backdrops stay clean");
}

// 在玻璃外留一截原色条。只读到同一帧的原始位置后才检查四边与中心，
// 按边缘和中线的位置核对取样方向。快速折返不能在边缘混入上一帧的颜色。
inline void motion(Scene& s,comp::SpriteVisual const& stripe,FlyoutGlass const& size) {
    double worst=0,bend=0;
    const auto tint=size.tint();
    auto tone=[&](int r){return (r*(255-tint.A)+tint.R*tint.A+127)/255;};
    for(int x:{75,115,158,257,220,84}) {
        stripe.Size({38,S::h});
        stripe.Offset({float(x),0,0});
        wait(s.compositor.RequestCommitAsync());
        Frame f;
        const auto start=GetTickCount64();
        for(;;) {
            f=s.read();
            if(channel(f,x,3)==231 && channel(f,x-1,3)==17)break;
            pump(start);
        }
        for(int y:{top+3,top+10,cy,bottom-10,bottom-3}) {
            int total=0,moment=0;
            for(int i=left+30;i<=right-30;++i) {
                int r=channel(f,i,y)-channel(f,right-34,y);
                if(r<=4)continue;
                total+=r;
                moment+=r*i;
            }
            if(total<3800)throw std::runtime_error("No response at popup edge");
            double at=moment/double(total)+.5;
            int edge=std::min(y-top,bottom-y);
            double radius=width/2.-size.reach();
            double actual=at+(at-cx)*size.bend(edge+.5f)/radius;
            if(edge==3 && (x==75 || x==257) && (at-x-19)*(cx-x-19)<=0)
                throw std::runtime_error("Popup lens spread a stripe away from the center");
            worst=std::max(worst,std::abs(actual-x-19));
            bend=std::max(bend,std::abs(at-x-19));
        }
        if(abs(channel(f,x+19,cy)-tone(231))>3 || abs(channel(f,x-16,cy)-tone(17))>3 ||
           abs(channel(f,x-1,cy)-tone(17))>3 || abs(channel(f,x,cy)-tone(231))>3)
            throw std::runtime_error("Popup center softened or displaced a sharp boundary");
    }
    printf("Popup motion bend %.2f px, max position error %.3f px\n",bend,worst);
    verify(worst<.9 && bend>(size.menu?2:1) && bend<4.0,"popup follows rapid reversals, bends both ends and preserves the center");
}

// 在两轴上放置线性灰阶。把每段同帧的颜色差换算成像素，验证位移逐步收敛。
inline void ramp(Scene& s,comp::SpriteVisual const& base,FlyoutGlass const& size) {
    auto c=s.compositor;
    // 用两个已知灰度校正方向光与主题底色，避免把反光当成位移。
    auto gray=[&](BYTE v) {
        base.Brush(c.CreateColorBrush(Color{255,v,v,v}));
        wait(c.RequestCommitAsync());
        auto begin=GetTickCount64();
        while(true) {
            auto f=s.read();
            if (channel(f,2,2)==v)return f;
            pump(begin);
        }
    };
    auto black=gray(24),white=gray(228);
    for(bool vertical:{false,true}) {
        auto gradient=c.CreateLinearGradientBrush();
        gradient.StartPoint({0,0});
        gradient.EndPoint({vertical?0.f:1.f,vertical?1.f:0.f});
        gradient.InterpolationSpace(comp::CompositionColorSpace::Rgb);
        int length=vertical?S::h:S::w;
        auto add=[&](int x,BYTE value) {
            gradient.ColorStops().Append(c.CreateColorGradientStop(x/float(length),Color{255,value,value,value}));
        };
        constexpr int span=34;
        int end=length-S::pad-1;
        add(0,24);add(S::pad,24);add(S::pad+span,228);
        add(end+1-span,228);add(end+1,24);add(length,24);
        base.Brush(gradient);
        wait(c.RequestCommitAsync());
        Frame frame;
        auto start=GetTickCount64();
        while(true) {
            frame=s.read();
            if(channel(frame,2,2)==24 && abs((vertical?channel(frame,2,cy):channel(frame,cx,2))-228)<=2)break;
            pump(start);
        }
        auto shift=[&](int pos) {
            int input=vertical?channel(frame,2,pos):channel(frame,pos,2);
            auto read=[&](Frame const& f){return vertical?channel(f,cx,pos):channel(f,pos,cy);};
            int range=read(white)-read(black);
            if(range<90)throw std::runtime_error("Insufficient refraction contrast");
            double r=24.+204.*(read(frame)-read(black))/range;
            return (r-input)/6;
        };
        double peak=0,delta=0,rise=0,drop=0,prev=100;
        for(int d=0;d<=28;++d) {
            double now=shift(S::pad+d);
            peak=std::max(peak,now);
            delta=std::max(delta,std::abs(now-shift(end-d)));
            rise=std::max(rise,now-prev);
            if(d)drop=std::max(drop,prev-now);
            prev=now;
        }
        printf("Popup %s peak %.2f px, symmetry error %.2f px, rise %.2f px, drop %.2f px\n",vertical?"vertical":"horizontal",peak,delta,rise,drop);
        verify(peak>(size.menu?12:9) && peak<=size.depth()+1 && drop<1.35 && delta<.85 && rise<.7 &&
               std::abs(shift(S::pad+28))<.85,"popup refraction on both sides settles smoothly into the center");
    }
}

// 模拟不同 XAML 光栅化缩放。以物理像素检查四角、中心、接缝和原位置的可见性。
inline void scaleTest() {
    for(bool menu:{false,true})for(float scale:{1.0f,1.25f,1.5f,1.75f,2.0f,2.25f,2.5f,3.0f,4.0f}) {
        Scene s;
        auto const& c=s.compositor;
        auto fill=c.CreateColorBrush(Color{255,208,208,208});
        s.add(0,0,S::w,S::h,fill);
        s.add(74,0,22,S::h,c.CreateColorBrush(Color{255,12,12,12}));
        auto slot=c.CreateContainerVisual();
        slot.Offset({left,top,0});
        slot.Scale({scale,scale,1});
        slot.Size({width/scale,height/scale});
        s.root.Children().InsertAtTop(slot);
        FlyoutGlass size{width/scale,height/scale,menu,false,scale,{12,12,12,12}};
        FlyoutGraph graph;
        FlyoutGlass regular{360,420,menu,false,scale};
        verify(std::abs(regular.depth()/scale-(menu?15.f:11.f))<=1.1f && regular.bend(0)<regular.depth(),
               "popup maintains lens depth without multiplying layers at high DPI");
        auto lens=graph.liquid(c,size);
        slot.Children().InsertAtTop(lens);
        s.start();
        auto f=s.read();
        if(!graph.ready())throw std::runtime_error("Scale lens still pending");
        int corner=channel(f,left,top),before=channel(f,cx,top-1),inside=channel(f,cx,cy);
        int peak=0,step=0;
        for(int y=top+1;y<=bottom;++y) {
            int v=channel(f,cx,y);
            peak=std::max(peak,std::abs(v-inside));
            step=std::max(step,std::abs(v-channel(f,cx,y-1)));
        }
        auto pos=[&](int y) {
            int weight=0,moment=0;
            for(int x=left+24;x<cx-10;++x) {
                int v=channel(f,cx,y)-channel(f,x,y);
                if(v>7){weight+=v;moment+=v*x;}
            }
            if (weight<750)throw std::runtime_error("No response at scale");
            return moment/double(weight);
        };
        double ref=pos(cy),up=pos(top+3),down=pos(bottom-3);
        printf("Popup %s %.2fx outside %d, corner %d, inside %d, step %d, peak %d, centroid %.3f, top %.3f, bottom %.3f\n",
            menu?"Start":"overflow",scale,before,corner,inside,step,peak,ref,up,down);
        verify(corner>=206 && before==208 && abs(inside-(menu?148:166))<=3 && step<=8 && peak<13 &&
            std::abs(ref-84.5)<1 && up-ref>(menu?2:1.5) && up-ref<7 && std::abs(up-down)<1,
            "popup preserves physical bounds, round corners and a symmetric lens under DPI scaling");
    }
}

// 用单像素亮线模拟图标下方的文字笔画。校正主题底色后，核对中央对比度与相邻像素。
inline void detail(Scene& s,comp::SpriteVisual const& stripe,FlyoutGlass const& size) {
    auto saved=stripe.Brush();
    stripe.Brush(s.compositor.CreateColorBrush(Color{255,237,237,237}));
    stripe.Size({1,S::h});
    stripe.Offset({cx,0,0});
    wait(s.compositor.RequestCommitAsync());
    auto start=GetTickCount64();
    Frame frame;
    do {
        frame=s.read();
        if(channel(frame,cx,3)==237 && channel(frame,cx-1,3)==17)break;
        pump(start);
    } while(true);
    int line=channel(frame,cx,cy)-channel(frame,cx-32,cy);
    int edge=channel(frame,cx,top+2)-channel(frame,cx-32,top+2);
    double contrast=line*255./((237-17)*(255-size.tint().A));
    printf("Popup %s center contrast %.3f, edge %d, center %d\n",size.menu?"Start":"overflow",contrast,edge,line);
    int baseline=channel(frame,cx-32,cy);
    verify(contrast>.95 && contrast<1.05 && abs(channel(frame,cx-1,cy)-baseline)<=2 &&
           abs(channel(frame,cx+1,cy)-baseline)<=2,
           "popup keeps a one-pixel feature sharp and stationary behind the center");
    stripe.Brush(saved);
}

inline void check() {
    scaleTest();
    for (bool menu:{false,true}) {
        Scene s;
        auto& c=s.compositor;
        const auto fill=c.CreateColorBrush(Color{255,17,34,56});
        const auto key=c.CreateColorBrush(Color{255,231,56,42});
        auto base=s.add(0,0,S::w,S::h,fill);
        const auto stripe=s.add(left+6,top+6,width-12,height-12,key);
        FlyoutGlass size{width,height,menu,false};
        FlyoutGraph graph;
        auto make=[&]() {
            auto lens=graph.liquid(c,size);
            lens.Offset({left,top,0});
            s.root.Children().InsertAtTop(lens);
            return lens;
        };
        auto panel=make();
        s.start();
        auto p=s.read();
        verify(graph.ready(),"popup graph compiles on the test compositor");
        int low=std::min({channel(p,cx,top+3),channel(p,cx,bottom-3),
                          channel(p,left+3,cy),channel(p,right-3,cy)});
        printf("Popup %s red at distance 3: %d\n",menu?"Start":"overflow",low);
        verify(low>72 && channel(p,cx,top-1)==17,"popup lens brings inset colors to all four edges");
        motion(s,stripe,size);
        detail(s,stripe,size);
        stripe.Opacity(0);
        cuts(s,fill,size);
        ramp(s,base,size);
        base.Brush(fill);
        size.light=true;
        s.root.Children().Remove(panel);
        panel=make();
        cuts(s,fill,size);
        verify(graph.ready(),"popup light theme uses a compiled graph");
    }
}
}
