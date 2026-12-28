// 2026/12/24 14:09:53  Xy9peng  验证时钟文字颜色、未命名控件与系统主题的恢复。
// Tests use only local XAML islands. No Explorer connection or installed instance needed.
#include "../../src/Native/StartButton.h"
#include <cstdio>
#include <cstring>
#include <stdexcept>

// Link the same target check used by the extension. The test host never connects to Explorer.
namespace clearbar { bool localTaskbar(HWND bar); }

static void verify(bool ok, char const* label) {
    if (!ok) throw std::runtime_error(label);
    printf("OK %s\n", label);
}
// A second process with a hidden island, used only by the opt-in diagnostics test.
static int serveFixture() {
    using namespace clearbar;
    WNDCLASSW wc{};
    wc.lpfnWndProc = DefWindowProcW;
    wc.lpszClassName = L"ClearBar.TestTaskbar";
    wc.hInstance = GetModuleHandleW(nullptr);
    if (!RegisterClassW(&wc)) return 4;
    auto host = CreateWindowExW(WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE, wc.lpszClassName, L"", WS_POPUP, -32000, -32000, 640, 48,
        nullptr, nullptr, wc.hInstance, nullptr);
    Source source;
    HWND bridge{};
    auto island = source.as<IDesktopWindowXamlSourceNative>();
    winrt::check_hresult(island->AttachToWindow(host));
    winrt::check_hresult(island->get_WindowHandle(&bridge));
    xaml::Controls::Grid frame;
    frame.Name(L"TaskbarFrame");
    RectShape back, stroke, icon;
    back.Name(L"BackgroundFill");
    stroke.Name(L"BackgroundStroke");
    auto original = media::SolidColorBrush(Color{255,12,34,56});
    back.Fill(original);
    stroke.Fill(original);
    icon.Fill(original);
    frame.Children().Append(back);
    frame.Children().Append(stroke);
    frame.Children().Append(icon);
    xaml::Controls::Grid start, app;
    xaml::Controls::Canvas row;
    xaml::Controls::Image glyph;
    frame.Width(640);
    frame.Height(48);
    frame.HorizontalAlignment(xaml::HorizontalAlignment::Left);
    glyph.Width(24);
    glyph.Height(24);
    glyph.Name(L"Icon");
    start.Children().Append(glyph);
    xaml::Automation::AutomationProperties::SetAutomationId(start,L"StartButton");
    app.Name(L"FixtureApp");
    for (auto e:{start,app}) {
        e.Width(48);
        e.Height(48);
        e.Background(original);
        row.Children().Append(e);
    }
    xaml::Controls::Canvas::SetLeft(start,272);
    xaml::Controls::Canvas::SetLeft(app,320);
    frame.Children().Append(row);
    auto intact=[&](){return glyph.Opacity()==1 && start.Children().Size()==1 &&
        start.TransformToVisual(frame).TransformPoint({0,0}).X==272 && app.TransformToVisual(frame).TransformPoint({0,0}).X==320;};
    source.Content(frame);
    int scale=static_cast<int>(GetDpiForWindow(host));
    int w=MulDiv(640,scale,96),h=MulDiv(48,scale,96),stripX=MulDiv(500,scale,96);
    MoveWindow(host,-32000,-32000,w,h,FALSE);
    MoveWindow(bridge, 0, 0, w, h, TRUE);
    // A layered, no-activate sibling follows the same hosting model as a battery strip.
    HWND strip = CreateWindowExW(WS_EX_LAYERED | WS_EX_NOACTIVATE, L"STATIC", L"ClearBar.TestBattery",
        WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS, stripX, 0, 80, 48, host, nullptr, wc.hInstance, nullptr);
    if (!strip || !SetLayeredWindowAttributes(strip, 0, 255, LWA_ALPHA)) return 11;
    ShowWindow(bridge, SW_SHOWNOACTIVATE);
    ShowWindow(host, SW_SHOWNOACTIVATE);
    frame.UpdateLayout();
    MSG msg{};
    auto ready = GetTickCount64() + 1500;
    while (!frame.IsLoaded() && GetTickCount64() < ready) {
        if (PeekMessageW(&msg, nullptr, 0, 0, PM_REMOVE)) {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        } else Sleep(5);
    }
    if (!frame.IsLoaded()) return 10;
    printf("%llu %llu\n", reinterpret_cast<UINT_PTR>(host), reinterpret_cast<UINT_PTR>(bridge));
    fflush(stdout);
    SetTimer(host, 1, 20000, nullptr);
    while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
        if (msg.hwnd == host && (msg.message == WM_TIMER || msg.message == WM_CLOSE)) break;
        if (msg.hwnd == host && msg.message == WM_APP + 92) {
            puts(SetWindowTextW(bridge, L"ClearBar.TestBridge") ? "renamed" : "unchanged");
            fflush(stdout);
            continue;
        }
        if (msg.hwnd == host && msg.message == WM_APP + 93) {
            start.Name(L"FixtureStart");
            puts("identified");
            fflush(stdout);
            continue;
        }
        if (msg.hwnd == host && msg.message == WM_APP + 95) {
            bool changed=MoveWindow(strip,msg.wParam ? 4 : stripX,0,80,48,TRUE)!=0;
            puts(changed && intact() ? "clear" : "blocked");
            fflush(stdout);
            continue;
        }
        if (msg.hwnd == host && msg.message == WM_APP + 94) {
            puts(glyph.Opacity()==0 && start.Children().Size()==2 &&
                start.TransformToVisual(frame).TransformPoint({0,0}).X==4 &&
                app.TransformToVisual(frame).TransformPoint({0,0}).X==296 ? "changed":"unchanged");
            fflush(stdout);
            continue;
        }
        if (msg.hwnd == host && msg.message == WM_APP + 91) {
            // Confirm expiry with the controller still alive, before accepting a new command.
            bool restored = intact() && back.Fill() == original && stroke.Fill() == original && icon.Fill() == original;
            puts(restored ? "restored" : "still active");
            fflush(stdout);
            continue;
        }
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }
    int result = intact() && back.Fill() == original && stroke.Fill() == original && icon.Fill() == original &&
        IsWindowVisible(strip) && GetParent(strip) == host ? 0 : 5;
    source.Close();
    DestroyWindow(host);
    return result;
}
static void checkStart(clearbar::Source const& a) {
    using namespace clearbar;
    xaml::Controls::Grid frame, start, app, two;
    xaml::Controls::Canvas row;
    xaml::Controls::Image glyph;
    frame.Name(L"TaskbarFrame");
    start.Name(L"FixtureStart");
    xaml::Automation::AutomationProperties::SetAutomationId(start,L"StartButton");
    app.Name(L"FixtureApp");
    two.Name(L"FixtureApp");
    glyph.Name(L"Icon");
    glyph.Width(24);
    glyph.Height(24);
    start.Children().Append(glyph);
    frame.Children().Append(row);
    double x=248;
    for (auto e:{start,app,two}) {
        e.Width(48);
        e.Height(48);
        e.Background(media::SolidColorBrush(Color{255,35,47,55}));
        xaml::Controls::Canvas::SetLeft(e,x);
        row.Children().Append(e);
        x+=48;
    }
    HWND bridge{};
    winrt::check_hresult(a.as<IDesktopWindowXamlSourceNative>()->get_WindowHandle(&bridge));
    int scale=static_cast<int>(GetDpiForWindow(bridge));
    int w=MulDiv(640,scale,96),h=MulDiv(48,scale,96);
    MoveWindow(GetParent(bridge),-32000,-32000,w,h,FALSE);
    MoveWindow(bridge,0,0,w,h,FALSE);
    a.Content(frame);
    ShowWindow(bridge,SW_SHOWNOACTIVATE);
    ShowWindow(GetParent(bridge),SW_SHOWNOACTIVATE);
    for(int i=0;i<240 && !start.IsLoaded();++i) {
        MSG msg{};
        while(PeekMessageW(&msg,nullptr,0,0,PM_REMOVE)) { TranslateMessage(&msg); DispatchMessageW(&msg); }
        Sleep(5);
    }
    auto arrange=[&](){
        frame.Measure({640,48});
        frame.Arrange({0,0,640,48});
        frame.UpdateLayout();
    };
    arrange();
    auto pos=[&](xaml::FrameworkElement const& e){return e.TransformToVisual(frame).TransformPoint({0,0}).X;};
    StartButton change;
    StartPacket packet{4,3,{}};
    std::memset(packet.pixels,255,sizeof packet.pixels);
    verify(pos(start)==248 && pos(app)==296,"start fixture is centered");
    verify(change.update(a,packet),"start layout & icon accepted in test island");
    verify(pos(start)==4 && pos(app)==272 && pos(two)==320 && glyph.Opacity()==0 && start.Children().Size()==2,
        "real start hit area moved, adjacent buttons centered and icon replaced");
    verify(change.update(a,packet) && start.Children().Size()==2 && pos(start)==4,"repeat update does not accumulate");
    verify(change.restore() && pos(start)==248 && pos(app)==296 && glyph.Opacity()==1 && start.Children().Size()==1,
        "original controls survive restore");
    packet.flags=2;
    verify(change.update(a,packet) && pos(start)==248 && glyph.Opacity()==0,"style without layout");
    packet.pixels[3]=0;
    verify(!change.update(a,packet) && glyph.Opacity()==1 && start.Children().Size()==1,"invalid pixels release custom icon");
    packet.flags=1;
    verify(change.update(a,packet) && pos(start)==4 && glyph.Opacity()==1,"layout without style");
    two.Name(L"FixtureStart");
    xaml::Automation::AutomationProperties::SetAutomationId(two,L"StartButton");
    verify(!change.update(a,packet) && pos(start)==248,"ambiguous button restores layout");
    two.Name(L"FixtureApp");
    xaml::Controls::Button unknown;
    unknown.Width(48);
    unknown.Height(48);
    frame.Children().Append(unknown);
    unknown.HorizontalAlignment(xaml::HorizontalAlignment::Left);
    arrange();
    verify(!change.update(a,packet) && pos(start)==248,"occupied left edge keeps layout intact");
    frame.Children().RemoveAtEnd();
    arrange();
    verify(change.update(a,packet),"layout after blocker is removed");
    row.Children().RemoveAtEnd();
    arrange();
    verify(!change.update(a,packet) && pos(start)==248 && pos(app)==296,"row change releases old transforms");
    xaml::Controls::Canvas::SetLeft(start,0);
    xaml::Controls::Canvas::SetLeft(app,48);
    xaml::Controls::Canvas::SetLeft(two,148);
    app.Width(100);
    row.Children().Append(two);
    arrange();
    verify(change.update(a,packet) && pos(start)==0 && pos(app)==246 && pos(two)==346,
        "left-aligned Start stays in place while unequal app widths center");
    verify(change.restore() && pos(app)==48 && pos(two)==148,"original left alignment restored");
    a.Content(nullptr);
}
int main(int argc, char** argv) {
    using namespace clearbar;
    try {
        winrt::init_apartment(winrt::apartment_type::single_threaded);
        auto manager = xaml::Hosting::WindowsXamlManager::InitializeForCurrentThread();
        if (argc == 2 && !strcmp(argv[1], "--island")) return serveFixture();
        {
            HWND host = CreateWindowExW(WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW, L"STATIC", L"ClearBar.Tests", WS_POPUP,
                -32000, -32000, 640, 48, nullptr, nullptr, GetModuleHandleW(nullptr), nullptr);
            verify(host && !localTaskbar(host), "non-taskbar host excluded");
            Source a, b;
            winrt::check_hresult(a.as<IDesktopWindowXamlSourceNative>()->AttachToWindow(host));
            winrt::check_hresult(b.as<IDesktopWindowXamlSourceNative>()->AttachToWindow(host));
            checkStart(a);
            ShowWindow(host,SW_HIDE);
            xaml::Controls::Grid root, second, frame;
            RectShape back, edge, icon, other;
            auto original = media::SolidColorBrush(Color{255, 17, 18, 19});
            auto theme = media::SolidColorBrush(Color{255, 22, 33, 44});
            back.Name(L"BackgroundFill");
            edge.Name(L"BackgroundStroke");
            other.Name(L"BackgroundFill");
            second.Name(L"TaskbarFrame");
            edge.Fill(original);
            icon.Fill(original);
            other.Fill(original);
            frame.Children().Append(back);
            frame.Children().Append(edge);
            frame.Children().Append(icon);
            xaml::Controls::TextBlock clockLabel, searchLabel, batteryLabel, untouched;
            clockLabel.Name(L"TimeInnerTextBlock");
            clockLabel.Foreground(original);
            searchLabel.Name(L"SearchBoxTextBlock");
            batteryLabel.Name(L"BatteryTextBlock");
            searchLabel.Foreground(original);
            batteryLabel.Foreground(original);
            frame.Children().Append(searchLabel);
            frame.Children().Append(batteryLabel);
            untouched.Foreground(original);
            frame.Children().Append(clockLabel);
            frame.Children().Append(untouched);
            root.Children().Append(frame);
            second.Children().Append(other);
            a.Content(root);
            b.Content(second);
            Brushes primary, secondary;
            verify(!primary.apply(a, 1, 0), "no taskbar frame");
            frame.Name(L"TaskbarFrame");
            verify(!primary.apply(a, 1, 0), "wait for original brush");
            back.Fill(original);
            verify(primary.apply(a, 1, 0) && primary.applied() &&
                back.Fill().as<media::SolidColorBrush>().Color().A == 0 &&
                edge.Fill().as<media::SolidColorBrush>().Color().A == 0, "clear background and border");
            verify(icon.Fill() == original && icon.IsHitTestVisible() && back.IsHitTestVisible(), "untouched input and foreground");
            primary.foreground(a, 1);
            verify(clockLabel.Foreground().as<media::SolidColorBrush>().Color() == Color{255,255,255,255}
                && untouched.Foreground() == original, "white clock, unrelated text untouched");
            clockLabel.Foreground(theme);
            primary.foreground(a, 2);
            verify(clockLabel.Foreground().as<media::SolidColorBrush>().Color() == Color{255,0,0,0}, "black clock");
            verify(searchLabel.Foreground() == clockLabel.Foreground() && batteryLabel.Foreground() == clockLabel.Foreground(),
                "shared foreground for search and battery labels");
            primary.foreground(a, 0);
            verify(searchLabel.Foreground() == original && batteryLabel.Foreground() == original,
                "search and battery labels restored");
            verify(clockLabel.Foreground() == theme, "clock follows current system binding");
            verify(secondary.apply(b, 3, 0) && other.Fill().as<media::SolidColorBrush>().Color() == Color{255,24,40,61},
                "second island dark without border");
            verify(primary.apply(a, 2, 10), "acrylic");
            auto first = back.Fill();
            for (unsigned i = 0; i <= 100; ++i) {
                if (!primary.apply(a, 2, i)) throw std::runtime_error("acrylic tint update");
            }
            verify(back.Fill() == first && first.as<media::AcrylicBrush>().TintOpacity() == 1, "101 updates reuse brush");
            auto acrylic = first.as<media::AcrylicBrush>();
            verify(primary.apply(a, 2, untinted) && back.Fill() == first &&
                acrylic.BackgroundSource() == media::AcrylicBackgroundSource::Backdrop &&
                acrylic.TintOpacity() == 0 && acrylic.TintColor() == Color{}, "untinted backdrop reuses acrylic");
            verify(!primary.apply(a, 2, 254) && !primary.apply(a, 1, untinted) && !primary.apply(a, 3, untinted) &&
                primary.applied() && acrylic.TintColor() == Color{}, "invalid strength leaves untinted surface intact");
            verify(primary.apply(a, 2, 0) && acrylic.TintOpacity() == 0 && acrylic.TintColor() == Color{255,33,53,77} &&
                primary.apply(a, 2, 25) && acrylic.TintOpacity() == 0.25, "manual zero and nonzero tint restored");
            verify(primary.apply(a, 2, untinted) && primary.apply(a, 2, untinted) && back.Fill() == first &&
                icon.Fill() == original && secondary.applied(), "automatic mode preserves foreground and second island");
            back.Fill(theme);
            verify(primary.restore() && primary.restore() && back.Fill() == theme && edge.Fill() == original &&
                secondary.applied(), "restore latest theme independently");
            verify(secondary.restore() && other.Fill() == original, "second restore");
            RectShape duplicate;
            duplicate.Name(L"BackgroundFill");
            duplicate.Fill(original);
            frame.Children().Append(duplicate);
            verify(!primary.apply(a, 3, 0) && back.Fill() == theme, "ambiguous taskbar rejected");
            frame.Children().RemoveAtEnd();
            verify(!primary.apply(a, 4, 0) && !primary.apply(a, 2, 101), "invalid commands rejected");
            { Brushes transient; verify(transient.apply(a, 3, 0), "temporary change"); }
            verify(back.Fill() == theme && edge.Fill() == original, "RAII restore");
            a.Close();
            b.Close();
            DestroyWindow(host);
        }
        manager.Close();
        return 0;
    } catch (winrt::hresult_error const& e) {
        fprintf(stderr, "XAML failed %08x %ls\n", unsigned(e.code().value), e.message().c_str());
    } catch (std::exception const& e) { fprintf(stderr, "FAILED: %s\n", e.what()); }
    return 1;
}
