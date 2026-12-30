// 2026/12/30 16:48:00  Xy9peng  按无描边细线基准逐像素验收输入法各颜色，单独检查亮边、暗边和半覆盖笔画。
// 2026/12/30 16:36:00  Xy9peng  对照整幅细笔画和灰色描边，验证输入法换色不吞掉边缘。
// 2026/12/30 16:07:00  Xy9peng  实际合成黑白半透明笔画，确认原图没有叠加、独立改色且退出恢复。
// 2026/12/30 15:41:00  Xy9peng  回放系统输入指示器的 SoftwareBitmapSource，校验换源与退出时的回调。
// 2026/12/30 15:30:00  Xy9peng  用非激活的独立 XAML 宿主校验托盘箭头、文字和位图输入指示器。
#include "../../src/Native/FlyoutBrush.h"
#include <winrt/Windows.Graphics.Imaging.h>
#include <cstdio>
#include <stdexcept>

using namespace clearbar;
using Preview = xaml::Hosting::ElementCompositionPreview;
using Grid = xaml::Controls::Grid;

static void verify(bool ok, char const* key)
{
    if (!ok) { throw std::runtime_error(key); }
    printf("OK %s\n", key);
}

#include "FlyoutPixels.h"

template <typename Check>
static bool pumpTray(Check const& ready)
{
    auto start=GetTickCount64();
    do {
        MSG msg{};
        while (PeekMessage(&msg,nullptr,0,0,PM_REMOVE))
        {
            TranslateMessage(&msg);
            DispatchMessage(&msg);
        }
        if (ready()) { return true; }
        Sleep(2);
    } while (GetTickCount64()-start<1400);
    return ready();
}

static media::Imaging::SoftwareBitmapSource indicator(media::Imaging::WriteableBitmap const& icon)
{
    namespace gi=winrt::Windows::Graphics::Imaging;
    media::Imaging::SoftwareBitmapSource src;
    auto bytes=icon.PixelBuffer();
    bytes.Length(24*24*4);
    auto copy=gi::SoftwareBitmap::CreateCopyFromBuffer(bytes,gi::BitmapPixelFormat::Bgra8,24,24,gi::BitmapAlphaMode::Premultiplied);
    auto task=src.SetBitmapAsync(copy);
    verify(pumpTray([&]{return task.Status()!=winrt::Windows::Foundation::AsyncStatus::Started;}),
        "IME source is ready");
    task.GetResults();
    return src;
}

/// @brief 仅镜像自建输入图标，在中性底色上读取合成后的整幅图像。
/// @param wrapper 测试图像所在的父网格
/// @return 红通道灰度值，供整字对照和透明度检查使用
static std::vector<int> readStroke(Grid const& wrapper)
{
    auto visual=Preview::GetElementVisual(wrapper);
    auto compositor=visual.Compositor();
    // 此处借用 XAML 的合成器，不能由测试销毁它。
    using namespace popup_test;
    auto scene=compositor.CreateSpriteVisual();
    scene.Size({128,128});
    scene.Brush(compositor.CreateColorBrush(Color{255,126,126,126}));
    auto surface=compositor.CreateVisualSurface();
    surface.SourceVisual(visual);
    surface.SourceOffset({8,16});
    surface.SourceSize({16,16});
    auto paint=compositor.CreateSurfaceBrush(surface);
    paint.Stretch(comp::CompositionStretch::Fill);
    auto view=compositor.CreateSpriteVisual();
    view.Size({128,128});
    view.Brush(paint);
    scene.Children().InsertAtTop(view);
    wait(compositor.RequestCommitAsync());
    auto pool=capture::Direct3D11CaptureFramePool::CreateFreeThreaded(device(),
        dx::DirectXPixelFormat::B8G8R8A8UIntNormalized,2,{128,128});
    auto session=pool.CreateCaptureSession(capture::GraphicsCaptureItem::CreateFromVisual(scene));
    session.StartCapture();
    capture::Direct3D11CaptureFrame frame{nullptr};
    auto start=GetTickCount64();
    while (!(frame=pool.TryGetNextFrame())) { pump(start); }
    auto bitmap=wait(graphics::Imaging::SoftwareBitmap::CreateCopyFromSurfaceAsync(frame.Surface()));
    frame.Close();
    session.Close();
    pool.Close();
    streams::Buffer pixels(128*128*4);
    bitmap.CopyToBuffer(pixels);
    std::vector<int> values(128*128);
    for (size_t i=0;i<values.size();++i) { values[i]=pixels.data()[4*i+2]; }
    return values;
}

/// @brief 校验半透明边缘只画一次，重复绘制将偏离约 32 级灰度。
/// @param wrapper 测试图像所在的父网格
/// @param white 期望的字色，真为白色
static void verifyStroke(Grid const& wrapper,bool white)
{
    auto values=readStroke(wrapper);
    auto channelAt=[&](int x,int y){return values[128*y+x];};
    auto edge=channelAt(43,64);
    auto center=channelAt(64,64);
    verify(abs(channelAt(8,8)-126)<=2 && abs(edge-(white?191:63))<=3 &&
        abs(center-(white?255:0))<=2,white?"white IME keeps half coverage":"black IME keeps half coverage");
}

static void testTray(Source const& source)
{
    Grid root, chevron, glyph, input, text, images, app;
    chevron.Name(L"FixtureChevron");
    glyph.Name(L"FixtureGlyph");
    input.Name(L"FixtureInput");
    text.Name(L"FixtureInputText");
    images.Name(L"FixtureInputImage");
    app.Name(L"FixtureInputText");
    auto original = media::SolidColorBrush(Color{255,45,45,45});
    auto warning = media::SolidColorBrush(Color{255,210,20,31});
    xaml::Controls::TextBlock arrow, language, foreign, colored;
    for (auto label : {arrow,language,foreign,colored})
    {
        label.Name(L"InnerTextBlock");
        label.Foreground(original);
    }
    language.Text(L"ENG");
    colored.Foreground(warning);
    glyph.Children().Append(arrow);
    chevron.Children().Append(glyph);
    text.Children().Append(language);
    text.Children().Append(colored);
    app.Children().Append(foreign);
    input.Children().Append(text);
    input.Children().Append(images);
    root.Children().Append(input);
    root.Children().Append(chevron);
    root.Children().Append(app);
    xaml::Controls::Image ime, logo, other, busy;
    auto bitmap = [](bool color)
    {
        media::Imaging::WriteableBitmap result(24,24);
        auto data = result.PixelBuffer();
        for (unsigned i=0; i<24*24; ++i)
        {
            auto pixel = data.data()+4*i;
            pixel[0] = pixel[1] = pixel[2] = pixel[3] = (i%24>=6 && i%24<16 && i/24>=3 && i/24<21) ? 255 : 0;
            if (color) { pixel[0] = 0; }
            else if (i%24<10 && pixel[3]) { pixel[0]=pixel[1]=pixel[2]=pixel[3]=128; }
        }
        result.Invalidate();
        return result;
    };
    auto mono = bitmap(false), color = bitmap(true);
    ime.Source(mono);
    other.Source(mono);
    busy.Source(mono);
    logo.Source(color);
    Grid wrapper, brand, occupied;
    for(auto box : {wrapper,brand,occupied})
    {
        box.Name(L"ContainerGrid");
        box.Width(32);
        box.Height(48);
        images.Children().Append(box);
    }
    ime.Width(16);
    ime.Height(16);
    wrapper.Children().Append(ime);
    brand.Children().Append(logo);
    occupied.Children().Append(busy);
    app.Children().Append(other);
    source.Content(root);
    root.Measure({640,48});
    root.Arrange({0,0,640,48});
    root.UpdateLayout();
    verify(pumpTray([&]{return ime.IsLoaded() && ime.ActualWidth()==16 && wrapper.ActualWidth()==32;}),
        "input bitmap has a laid out system container before the first color request");
    auto owned = Preview::GetElementVisual(busy).Compositor().CreateSpriteVisual();
    Preview::SetElementChildVisual(busy,owned);
    Brushes brushes;
    brushes.foreground(source,2,1);
    verify(arrow.Foreground()==original && language.Foreground()==original && !Preview::GetElementChildVisual(wrapper),
        "clock and system icons alone cannot tint input or arrow");
    brushes.foreground(source,1,2,2,1);
    verify(arrow.Foreground().as<media::SolidColorBrush>().Color()==Color{255,255,255,255} &&
        language.Foreground().as<media::SolidColorBrush>().Color()==Color{255,0,0,0} &&
        foreign.Foreground()==original && colored.Foreground()==warning && arrow.IsHitTestVisible(),
        "tray chevron white, input language black, third party and colored hints unchanged");
    auto visual = Preview::GetElementChildVisual(wrapper);
    verify(visual && !Preview::GetElementVisual(ime).IsVisible() && ime.Source()==mono && ime.IsHitTestVisible() && !Preview::GetElementChildVisual(brand) &&
        !Preview::GetElementChildVisual(other) && Preview::GetElementChildVisual(busy)==owned,
        "only neutral input bitmap receives a live alpha mask and keeps its source");
    namespace comp=winrt::Windows::UI::Composition;
    auto mask=visual.as<comp::SpriteVisual>().Brush().as<comp::CompositionMaskBrush>();
    auto live=mask.Mask().as<comp::CompositionSurfaceBrush>().Surface().as<comp::CompositionVisualSurface>();
    verify(live.SourceVisual()==Preview::GetElementVisual(ime) && visual.Size().x==16 && visual.Size().y==16 &&
        visual.Offset().x==8 && visual.Offset().y==16,"mask samples the original image only, centered at native size");
    language.Text(L"中");
    brushes.foreground(source,0,0,2,0);
    verify(arrow.Foreground()==original && language.Text()==L"中" && language.Foreground()!=original &&
        Preview::GetElementChildVisual(wrapper)==visual,"restore arrow alone while input text changes and mask is reused");
    ime.Source(color);
    brushes.foreground(source,0,0,2,0);
    verify(!Preview::GetElementChildVisual(wrapper) && ime.Source()==color,"color IME restores on heartbeat");
    ime.Source(mono);
    brushes.foreground(source,0,0,0,2);
    verify(language.Foreground()==original && !Preview::GetElementChildVisual(wrapper) &&
        Preview::GetElementVisual(ime).IsVisible() && arrow.Foreground()!=original,
        "arrow alone restores the original input image");
    brushes.foreground(source,0,0,1,2);
    verify(arrow.Foreground().as<media::SolidColorBrush>().Color()==Color{255,0,0,0} &&
        language.Foreground().as<media::SolidColorBrush>().Color()==Color{255,255,255,255} &&
        Preview::GetElementChildVisual(wrapper),"independent black chevron and white input language");
    verify(brushes.restore() && !Preview::GetElementChildVisual(wrapper) && Preview::GetElementVisual(ime).IsVisible() && ime.Source()==mono &&
        Preview::GetElementChildVisual(busy)==owned && language.Foreground()==original && arrow.Foreground()==original,
        "release tray foreground without changing input or other visuals");
    // 本机的 16 DIP 输入指示器由 SoftwareBitmapSource 提供，不能读取 WriteableBitmap 的像素缓冲。
    auto native=indicator(mono), badge=indicator(color);
    ime.Source(native);
    logo.Width(16);
    logo.Height(16);
    logo.Source(badge);
    root.UpdateLayout();
    verify(pumpTray([&]{return ime.IsLoaded() && ime.ActualWidth()==16;}),"input image arranged before sampling");
    brushes.foreground(source,0,0,2,0);
    verify(pumpTray([&]{return !!Preview::GetElementChildVisual(wrapper);}) &&
        !Preview::GetElementChildVisual(brand) && (brushes.iconStatus()&4u) && ime.Source()==native,
        "native SoftwareBitmapSource IME gets black text ink while colored IME is excluded");
    verifyStroke(wrapper,false);
    brushes.foreground(source,0,0,1,0);
    verify(pumpTray([&]{return !!Preview::GetElementChildVisual(wrapper);}),"IME color changes independently");
    verifyStroke(wrapper,true);
    ime.Source(badge);
    auto settle=GetTickCount64();
    pumpTray([&]{return GetTickCount64()-settle>175;});
    verify(!Preview::GetElementChildVisual(wrapper) && !Preview::GetElementChildVisual(brand) && Preview::GetElementVisual(ime).IsVisible() && !brushes.iconStatus(),
        "switch to colored IME releases mask without another request");
    ime.Source(native);
    verify(pumpTray([&]{return !!Preview::GetElementChildVisual(wrapper);}),
        "switching back to monochrome input reapplies without waiting for a heartbeat");
    brushes.foreground(source,0,0,2,0);
    brushes.restore();
    auto start=GetTickCount64();
    pumpTray([&]{return GetTickCount64()-start>140;});
    verify(!Preview::GetElementChildVisual(wrapper) && Preview::GetElementVisual(ime).IsVisible() && ime.Source()==native,"late IME sample cannot recolor after exit");
    // 合成一个带灰色描边的细笔画。透明度相同的灰边和白色字心必须分开保留。
    auto outlined=bitmap(false);
    auto clean=bitmap(false);
    auto ink=clean.PixelBuffer();
    auto buffer=outlined.PixelBuffer();
    for (unsigned y=0;y<24;++y)
    {
        for (unsigned x=0;x<24;++x)
        {
            auto p=buffer.data()+4*(24*y+x);
            int d=(std::min)(abs(int(x)-11),abs(int(y)-10));
            p[3]=(x<2 || y<2 || x>21 || y>21 || d>2)?0:(d==2?128:255);
            auto q=ink.data()+4*(24*y+x);
            // 一像素细线，在交叉处之外留一段半覆盖笔画。外缘包含实心和半透明描边。
            q[0]=q[1]=q[2]=q[3]=d?0:(y<7?p[3]/2:p[3]);
            p[0]=p[1]=p[2]=static_cast<BYTE>((p[3]+2*q[3])/3);
        }
    }
    clean.Invalidate();
    ime.Source(indicator(clean));
    root.UpdateLayout();
    auto reference=readStroke(wrapper);
    outlined.Invalidate();
    for (unsigned originalTone : {1u,2u})
    {
        auto sample=indicator(outlined);
        ime.Source(sample);
        root.UpdateLayout();
        auto baseline=readStroke(wrapper);
        auto [darkest,lightest]=std::minmax_element(baseline.begin(),baseline.end());
        verify(*lightest>(originalTone==1?190:145) && *darkest<(originalTone==1?110:65),
            "outlined native IME has contrasting strokes and rim");
        for (unsigned tone : {2u,1u})
        {
            brushes.foreground(source,0,0,tone,0);
            verify(pumpTray([&]{return (brushes.iconStatus()&4u)!=0;}),"outlined input glyph ready");
            auto values=readStroke(wrapper);
            int error=0,halo=0,peak=0;
            for (size_t i=0;i<values.size();++i)
            {
                // 灰底为 126，反色后透明区域与完全对称的 127.5 最多差三级。
                auto expected=tone==1?reference[i]:255-reference[i];
                int difference=abs(values[i]-expected);
                error+=difference;
                peak=(std::max)(peak,difference);
                halo=(std::max)(halo,tone==1?126-values[i]:values[i]-126);
            }
            printf("IME %u -> %u: mean %.2f peak %d halo %d\n",originalTone,tone,double(error)/values.size(),peak,halo);
            verify(halo<=2 && peak<=12 && error<=4*int(values.size()),"IME matches unoutlined ink including half coverage, without halos");
            verify(!Preview::GetElementVisual(ime).IsVisible() && Preview::GetElementChildVisual(wrapper),
                "custom color uses one layer for both native and opposite tones");
        }
        verify(brushes.restore() && ime.Source()==sample && Preview::GetElementVisual(ime).IsVisible() &&
            !Preview::GetElementChildVisual(wrapper),"outlined IME returns to the system bitmap");
        for (unsigned i=0;i<24*24;++i)
        {
            auto p=buffer.data()+4*i;
            p[0]=p[1]=p[2]=static_cast<BYTE>(p[3]-p[1]);
        }
        outlined.Invalidate();
    }
    source.Content(nullptr);
}

int main()
{
    try
    {
        winrt::init_apartment(winrt::apartment_type::single_threaded);
        auto manager=xaml::Hosting::WindowsXamlManager::InitializeForCurrentThread();
        auto host=CreateWindowExW(WS_EX_NOACTIVATE|WS_EX_TOOLWINDOW,L"STATIC",L"ClearBar.Tests",WS_POPUP,
            -32000,-32000,640,48,nullptr,nullptr,GetModuleHandleW(nullptr),nullptr);
        winrt::check_bool(host!=nullptr);
        {
            Source source;
            winrt::check_hresult(source.as<IDesktopWindowXamlSourceNative>()->AttachToWindow(host));
            HWND child{};
            winrt::check_hresult(source.as<IDesktopWindowXamlSourceNative>()->get_WindowHandle(&child));
            winrt::check_bool(SetWindowPos(child,nullptr,0,0,640,48,SWP_NOACTIVATE|SWP_NOZORDER|SWP_SHOWWINDOW));
            ShowWindow(host,SW_SHOWNOACTIVATE);
            testTray(source);
        }
        DestroyWindow(host);
        manager.Close();
        return 0;
    }
    catch (std::exception const& e) { printf("FAIL %s\n",e.what()); }
    catch (winrt::hresult_error const& e) { printf("FAIL tray HRESULT %08X\n",static_cast<unsigned>(e.code().value)); }
    return 1;
}
