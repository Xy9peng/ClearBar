// 2026/12/29 17:25:46  Xy9peng  隔离宿主只调整原生行，不发新命令，核对按钮复用和退出。
// 2026/12/29 16:51:10  Xy9peng  覆盖同一节点从隐藏区重新进入按钮行，子项数量不变时也要重新居中。
// 2026/12/29 16:42:31  Xy9peng  覆盖真实按钮的边距恢复、占位时钟和次屏图标状态。
// 2026/12/29 16:36:45  Xy9peng  回放逻辑内容切换和只显示时钟的副屏折叠模板。
// 2026/12/29 16:14:13  Xy9peng  复现同类扩展中的搜索和托盘，并验证系统图标的选色隔离与撤销。
// 2026/12/24 14:09:53  Xy9peng  验证时钟文字颜色、未命名控件与系统主题的恢复。
// Tests use only local XAML islands. No Explorer connection or installed instance needed.
#include "../../src/Native/StartButton.h"
#include "../../src/Native/FlyoutBrush.h"
#include <winrt/Windows.UI.Xaml.Markup.h>
#include <cstdio>
#include <cstring>
#include <stdexcept>

// Link the same target check used by the extension. The test host never connects to Explorer.
namespace clearbar { bool localTaskbar(HWND bar); }

static void verify(bool ok, char const* label) {
    if (!ok) throw std::runtime_error(label);
    printf("OK %s\n", label);
}
#include "FlyoutPixels.h"
static void holdBrush(clearbar::anim::Storyboard const& group,clearbar::Border const& item,
                      wchar_t const* name,clearbar::media::Brush const& state) {
    using namespace clearbar;
    anim::ObjectAnimationUsingKeyFrames change;
    change.EnableDependentAnimation(true);
    anim::DiscreteObjectKeyFrame frame;
    frame.KeyTime(anim::KeyTime{});
    frame.Value(state);
    change.KeyFrames().Append(frame);
    anim::Storyboard::SetTarget(change,item);
    anim::Storyboard::SetTargetProperty(change,name);
    group.Children().Append(change);
}
// 两个独立的测试弹窗与任务栏共用消息循环，分别核对背景、图标与失联还原。
struct TestPopup {
    HWND window{},previous{},legacy{},heldLegacy{},previousGlass{},archivedGlass{},earlyDocked{},dockedGlass{},parkedGlass{},delayedGlass{},steppedGlass{},visibleOnly{},firstShared{},fullBlur{},fullMenu{},polledMenu{},stagedMenu{},oldBlur{};
    clearbar::Source source;
    clearbar::Border border,icon;
    clearbar::media::SolidColorBrush original{clearbar::Color{255,11,23,48}};
    clearbar::anim::Storyboard state{nullptr};
    explicit TestPopup(bool start,bool held=false) {
        using namespace clearbar;
        WNDCLASSW cls{};
        cls.hInstance=GetModuleHandleW(nullptr);
        cls.lpfnWndProc=DefWindowProcW;
        cls.lpszClassName=start?L"ClearBar.TestMenu":L"ClearBar.TestOverflow";
        winrt::check_bool(RegisterClassW(&cls));
        window=CreateWindowExW(WS_EX_TOOLWINDOW|WS_EX_NOACTIVATE,cls.lpszClassName,L"",WS_POPUP,
            -32000,-32000,300,230,nullptr,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(window!=nullptr);
        // 保留与本测试弹窗同线程同名称的各版旧端点，验证升级时不会复用旧画刷。
        cls.lpszClassName=L"ClearBar.Flyout.v2";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        wchar_t title[32];
        swprintf_s(title,L"%llu",reinterpret_cast<UINT_PTR>(window));
        previous=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(previous!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v3";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        legacy=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(legacy!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v4";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        heldLegacy=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(heldLegacy!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v5";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        previousGlass=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(previousGlass!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v6";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        archivedGlass=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(archivedGlass!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v7";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        earlyDocked=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(earlyDocked!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v8";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        dockedGlass=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(dockedGlass!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v9";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        parkedGlass=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(parkedGlass!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v10";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        delayedGlass=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(delayedGlass!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v11";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        steppedGlass=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(steppedGlass!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v12";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        visibleOnly=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(visibleOnly!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v13";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        firstShared=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(firstShared!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v14";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        fullBlur=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(fullBlur!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v15";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        fullMenu=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(fullMenu!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v16";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        polledMenu=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(polledMenu!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v17";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        stagedMenu=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(stagedMenu!=nullptr);
        cls.lpszClassName=L"ClearBar.Flyout.v18";
        winrt::check_bool(RegisterClassW(&cls) || GetLastError()==ERROR_CLASS_ALREADY_EXISTS);
        oldBlur=CreateWindowExW(0,cls.lpszClassName,title,0,0,0,0,0,HWND_MESSAGE,nullptr,cls.hInstance,nullptr);
        winrt::check_bool(oldBlur!=nullptr);
        HWND bridge{};
        auto native=source.as<IDesktopWindowXamlSourceNative>();
        winrt::check_hresult(native->AttachToWindow(window));
        winrt::check_hresult(native->get_WindowHandle(&bridge));
        xaml::Controls::Grid grid;
        grid.Name(start?L"MainMenu":L"OverflowRootGrid");
        border.Name(start?L"AcrylicBorder":L"OverflowFlyoutBackgroundBorder");
        border.Background(original);
        border.BorderBrush(original);
        icon.Background(original);
        grid.Children().Append(border);
        grid.Children().Append(icon);
        source.Content(grid);
        if (held) {
            border.Background(media::SolidColorBrush(Color{255,27,31,38}));
            state=anim::Storyboard();
            holdBrush(state,border,L"Background",original);
            state.Begin();
            state.SkipToFill();
        }
        SetWindowPos(bridge,nullptr,0,0,300,230,SWP_NOACTIVATE|SWP_NOZORDER|SWP_SHOWWINDOW);
        ShowWindow(window,SW_SHOWNOACTIVATE);
        grid.UpdateLayout();
    }
    bool restored() const {
        return border.Background()==original && border.BorderBrush()==original && icon.Background()==original &&
            border.Opacity()==1 && source.Content().as<clearbar::xaml::Controls::Grid>().Children().Size()==2;
    }
    bool glassReady() const {
        using namespace clearbar;
        auto children=source.Content().as<xaml::Controls::Grid>().Children();
        if (children.Size()!=3 || border.Opacity()!=0 || icon.Background()!=original)return false;
        auto plate=children.GetAt(0).try_as<Border>();
        return plate && !plate.IsHitTestVisible() && plate.ActualWidth()==border.ActualWidth() &&
            plate.ActualHeight()==border.ActualHeight() &&
            xaml::Hosting::ElementCompositionPreview::GetElementChildVisual(plate).try_as<comp::ContainerVisual>();
    }
    ~TestPopup(){if(state)state.Stop();source.Close();DestroyWindow(oldBlur);DestroyWindow(stagedMenu);DestroyWindow(polledMenu);DestroyWindow(fullMenu);DestroyWindow(fullBlur);DestroyWindow(firstShared);DestroyWindow(visibleOnly);DestroyWindow(steppedGlass);DestroyWindow(delayedGlass);DestroyWindow(parkedGlass);DestroyWindow(dockedGlass);DestroyWindow(earlyDocked);DestroyWindow(archivedGlass);DestroyWindow(previousGlass);DestroyWindow(heldLegacy);DestroyWindow(legacy);DestroyWindow(previous);DestroyWindow(window);}
};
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
    xaml::Controls::Grid spare;
    spare.Name(L"FixtureApp");
    spare.Background(original);
    spare.Width(48);
    spare.Height(48);
    spare.Visibility(xaml::Visibility::Collapsed);
    xaml::Controls::Canvas::SetLeft(spare,344);
    row.Children().Append(spare);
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
    TestPopup overflow(false,true),startMenu(true,true);
    printf("%llu %llu %llu %llu\n", reinterpret_cast<UINT_PTR>(host), reinterpret_cast<UINT_PTR>(bridge),
        reinterpret_cast<UINT_PTR>(overflow.window),reinterpret_cast<UINT_PTR>(startMenu.window));
    fflush(stdout);
    ULONGLONG changedAt{};
    bool expanded{}, leading{}, reset{}, countChanged{};
    // 只看最终位置会漏掉重排中间曾还原系统布局的那一帧。
    auto observed=frame.LayoutUpdated(winrt::auto_revoke,[&](auto const&,auto const&)
    {
        if (changedAt && (glyph.Opacity()!=0 || start.Children().Size()!=2 ||
            app.TransformToVisual(frame).TransformPoint({0,0}).X==(leading?48:(expanded?296:320)))) { reset=true; }
    });
    SetTimer(host, 1, 20000, nullptr);
    while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
        if (msg.hwnd == host && ((msg.message == WM_TIMER && msg.wParam == 1) || msg.message == WM_CLOSE)) break;
        if (msg.hwnd==host && msg.message==WM_APP+99) {
            // 只切换自建的屏外窗口。在控制端收到显示消息前同步核对两块玻璃。
            auto show=msg.wParam?SW_SHOWNOACTIVATE:SW_HIDE;
            ShowWindow(overflow.window,show);
            ShowWindow(startMenu.window,show);
            puts(overflow.glassReady() && startMenu.glassReady()?"glass":
                overflow.restored() && startMenu.restored()?"system":"unexpected");
            fflush(stdout);
            continue;
        }
        if (msg.hwnd==host && msg.message==WM_APP+98) {
            startMenu.border.Width(msg.wParam?160:0);
            startMenu.border.UpdateLayout();
            bool hasSize=startMenu.border.ActualWidth()>=16;
            printf("%s\n",startMenu.restored() && hasSize==(msg.wParam!=0)?"sized":"unexpected");
            fflush(stdout);
            continue;
        }
        if (msg.hwnd == host && (msg.message == WM_APP + 96 || msg.message == WM_APP + 97))
        {
            // 保持行内子项总数不变。系统改变组宽后没有来自控制端的心跳或重发。
            countChanged=expanded!=(msg.wParam!=0);
            expanded=msg.wParam!=0;
            leading=msg.message==WM_APP+97;
            reset=false;
            changedAt=GetTickCount64();
            xaml::Controls::Canvas::SetLeft(start,leading?0:(expanded?248:272));
            xaml::Controls::Canvas::SetLeft(app,leading?48:(expanded?296:320));
            xaml::Controls::Canvas::SetLeft(spare,leading?96:344);
            spare.Visibility(expanded?xaml::Visibility::Visible:xaml::Visibility::Collapsed);
            frame.UpdateLayout();
            SetTimer(host,2,10,nullptr);
            continue;
        }
        if (msg.hwnd == host && msg.message == WM_TIMER && msg.wParam == 2)
        {
            bool centered=start.TransformToVisual(frame).TransformPoint({0,0}).X==(leading?0:4) &&
                app.TransformToVisual(frame).TransformPoint({0,0}).X==(expanded?272:296) &&
                (!expanded || spare.TransformToVisual(frame).TransformPoint({0,0}).X==320) &&
                glyph.Opacity()==0 && start.Children().Size()==2;
            auto elapsed=GetTickCount64()-changedAt;
            // 纯对齐切换可由已有的 500 ms 保护检查兜底，应用增减应在保护检查前完成。
            auto limit=countChanged?350u:800u;
            if (centered || elapsed>limit)
            {
                KillTimer(host,2);
                changedAt=0;
                if (!centered || elapsed>limit)
                {
                    printf("late %llu start=%.1f app=%.1f other=%.1f opacity=%.1f children=%u\n",elapsed,
                        start.TransformToVisual(frame).TransformPoint({0,0}).X,
                        app.TransformToVisual(frame).TransformPoint({0,0}).X,
                        spare.TransformToVisual(frame).TransformPoint({0,0}).X,glyph.Opacity(),start.Children().Size());
                }
                else { printf("%s %llu\n",reset?"reset":"aligned",elapsed); }
                fflush(stdout);
            }
            continue;
        }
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
            bool restored = intact() && back.Fill() == original && stroke.Fill() == original && icon.Fill() == original &&
                overflow.restored() && startMenu.restored();
            puts(restored ? "restored" : "still active");
            fflush(stdout);
            continue;
        }
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }
    int result = intact() && back.Fill() == original && stroke.Fill() == original && icon.Fill() == original &&
        IsWindowVisible(strip) && GetParent(strip) == host && overflow.restored() && startMenu.restored() ? 0 : 5;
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
    for(int i=0;i<240 && (!start.IsLoaded() || frame.XamlRoot().Size().Width<639);++i) {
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
    bool horizontal=change.update(a,packet);
    if(!horizontal)printf("horizontal stage %u, root %.1f x %.1f, frame %.1f x %.1f\n",change.result(),
        frame.XamlRoot().Size().Width,frame.XamlRoot().Size().Height,frame.ActualWidth(),frame.ActualHeight());
    verify(horizontal,"start layout & icon accepted in test island");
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
    // 2026/12/29 10:10:43  Xy9peng  系统托盘占用框架右侧时，应用仍按整个任务栏的中心定位。
    frame.HorizontalAlignment(xaml::HorizontalAlignment::Left);
    frame.Width(536);
    arrange();
    verify(change.update(a,packet) && pos(start)==0 && pos(app)==246 && pos(two)==346,
        "system tray outside the frame does not move the screen center");
    verify(change.restore() && pos(app)==48 && pos(two)==148,"narrow frame restores");
    xaml::Controls::Grid recycled;
    recycled.Name(L"FixtureApp");
    recycled.Width(48);
    recycled.Height(48);
    xaml::Controls::Canvas::SetLeft(recycled,-10000);
    row.Children().Append(recycled);
    arrange();
    verify(change.update(a,packet) && pos(app)==246 && pos(recycled)==-10000,
        "virtualized offscreen item is not part of the group");
    verify(change.restore() && pos(app)==48 && pos(recycled)==-10000,"virtualized layout restores");
    // 重放本机的结构：开始后方是独立的搜索内容，右边另有系统或第三方扩展。
    xaml::Controls::Grid search, shell;
    app.Name(L"FixtureExtension");
    search.Name(L"FixtureSearch");
    shell.Children().Append(search);
    app.Children().Append(shell);
    arrange();
    verify(change.update(a,packet) && pos(start)==0 && pos(app)==246 && pos(search)==246 && pos(two)==346,
        "wrapped search and app move together while Start stays left");
    verify(change.update(a,packet) && pos(app)==246,"wrapped search remains stable through heartbeat");
    search.Name(L"FixtureTray");
    verify(!change.update(a,packet) && pos(app)==48 && pos(two)==148,
        "recycled search extension with unknown content releases the entire row");
    search.Name(L"FixtureSearch");
    xaml::Controls::Grid another;
    shell.Children().Append(another);
    arrange();
    verify(!change.update(a,packet) && pos(app)==48,"ambiguous extension stays put");
    shell.Children().RemoveAtEnd();
    arrange();
    packet.flags=3;
    std::memset(packet.pixels,255,sizeof packet.pixels);
    verify(change.update(a,packet) && pos(app)==246 && glyph.Opacity()==0 && change.restore() &&
        pos(start)==0 && pos(app)==48 && glyph.Opacity()==1,"wrapper with alternate Start icon restores both");
    // 搜索可直接作为扩展的逻辑内容，不能依赖其派生模板的子节点数量。
    uint32_t index{};
    verify(row.Children().IndexOf(app,index),"find search in native row");
    row.Children().RemoveAt(index);
    xaml::Controls::ContentControl slot;
    xaml::Controls::Grid entry, tray;
    slot.Name(L"FixtureExtension");
    entry.Name(L"FixtureSearch");
    entry.Background(media::SolidColorBrush(Color{255,35,47,55}));
    slot.Width(100);
    slot.Height(48);
    slot.HorizontalContentAlignment(xaml::HorizontalAlignment::Stretch);
    slot.VerticalContentAlignment(xaml::VerticalAlignment::Stretch);
    slot.Content(entry);
    xaml::Controls::Canvas::SetLeft(slot,48);
    row.Children().Append(slot);
    packet.flags=1;
    arrange();
    verify(change.update(a,packet) && pos(slot)==246 && pos(two)==346,"logical search centers with app buttons");
    slot.Content(tray);
    arrange();
    verify(!change.update(a,packet) && pos(slot)==48 && pos(two)==148,"unknown logical content restores the row");
    slot.Content(entry);
    xaml::Controls::Canvas::SetLeft(recycled,0);
    xaml::Controls::Canvas::SetTop(recycled,-10000);
    arrange();
    verify(change.update(a,packet) && pos(slot)==246 && pos(recycled)==0 && change.restore(),
        "vertically recycled item stays outside centered group");
    // 复用同一个 XAML 子项时，视觉树的子项总数不变，实际可见的按钮增减一枚。
    recycled.Background(media::SolidColorBrush(Color{255,30,55,72}));
    xaml::Controls::Canvas::SetTop(recycled,0);
    xaml::Controls::Canvas::SetLeft(recycled,196);
    recycled.Visibility(xaml::Visibility::Collapsed);
    arrange();
    verify(change.update(a,packet) && pos(slot)==246,"collapsed app does not consume width");
    recycled.Visibility(xaml::Visibility::Visible);
    arrange();
    // 模拟系统先排出新增按钮，再交给澄栏重算组宽。第一帧就应紧跟原来的最后一项。
    verify(pos(recycled)==pos(two)+two.ActualWidth() && recycled.Margin().Left==0,
        "newly visible task joins the active row before the reflow message");
    verify(change.update(a,packet) && pos(slot)==222 && pos(two)==322 && pos(recycled)==370,
        "previously collapsed button joins group without changing child count");
    xaml::Controls::Canvas::SetLeft(recycled,-10000);
    arrange();
    verify(change.update(a,packet) && pos(slot)==246 && pos(two)==346,"removed item returns group to center");
    xaml::Controls::Canvas::SetLeft(recycled,196);
    arrange();
    verify(change.update(a,packet) && pos(slot)==222 && pos(recycled)==370,
        "reused offscreen button joins group on heartbeat");
    recycled.Visibility(xaml::Visibility::Collapsed);
    arrange();
    verify(change.update(a,packet) && pos(slot)==246 && change.restore() && pos(two)==148 && pos(slot)==48 &&
        row.Margin()==xaml::Thickness{} && start.Margin()==xaml::Thickness{},
        "disappearing task restores width and original positions");
    recycled.Name(L"FixtureUnknown");
    verify(change.update(a,packet) && pos(slot)==246 && row.Margin()==xaml::Thickness{} &&
        pos(start)==0 && change.restore() && pos(slot)==48,
        "unknown collapsed control keeps its parent stationary");
    recycled.Name(L"FixtureApp");
    // 复用系统已有的布局属性时，须保留原先的有符号边距和变换引用。
    two.Margin({2,0,-2,0});
    auto shellTransform=media::TranslateTransform();
    two.RenderTransform(shellTransform);
    arrange();
    auto from=pos(two);
    auto previous=two.Margin();
    verify(change.update(a,packet) && two.RenderTransform()==shellTransform &&
        two.Margin().Left+two.Margin().Right==previous.Left+previous.Right && pos(two)>from,
        "layout does not take ownership of a system transform or add any width");
    verify(change.restore() && pos(two)==from && two.Margin()==previous && two.RenderTransform()==shellTransform,
        "signed margin and original transform restored exactly");
    // 同一个已加载的任务栏转为侧边竖列，保留图标朝向，命中位置和边距沿纵轴移动。
    row.Children().Clear();
    frame.Width(48);
    frame.Height(640);
    MoveWindow(GetParent(bridge),-32000,-32000,h,w,FALSE);
    MoveWindow(bridge,0,0,h,w,FALSE);
    int y=248;
    for(auto e:{start,app,two})
    {
        e.Width(48);
        e.Margin({});
        xaml::Controls::Canvas::SetLeft(e,0);
        xaml::Controls::Canvas::SetTop(e,y);
        row.Children().Append(e);
        y+=48;
    }
    app.Name(L"FixtureApp");
    app.Children().Clear();
    for(int i=0;i<240 && (!start.IsLoaded() || frame.XamlRoot().Size().Height<639);++i)
    {
        MSG update{};
        while(PeekMessageW(&update,nullptr,0,0,PM_REMOVE)) { TranslateMessage(&update); DispatchMessageW(&update); }
        Sleep(5);
    }
    frame.Measure({48,640});
    frame.Arrange({0,0,48,640});
    frame.UpdateLayout();
    auto top=[&](xaml::FrameworkElement const& e){return e.TransformToVisual(frame).TransformPoint({0,0}).Y;};
    verify(top(start)==248 && top(app)==296 && top(two)==344,"vertical fixture starts centered");
    packet.flags=3;
    bool applied=change.update(a,packet);
    if(!applied) { printf("vertical stage %u, root %.1f x %.1f, frame %.1f x %.1f\n",change.result(),
        frame.XamlRoot().Size().Width,frame.XamlRoot().Size().Height,frame.ActualWidth(),frame.ActualHeight()); }
    verify(applied && top(start)==4 && top(app)==272 && top(two)==320 &&
        pos(start)==0 && pos(two)==0 && glyph.Opacity()==0 && two.RenderTransform()==shellTransform,
        "side bar keeps Start at the top and centers apps with native vertical hit areas");
    verify(change.restore() && top(start)==248 && top(app)==296 && top(two)==344 &&
        glyph.Opacity()==1 && start.Children().Size()==1,"side bar restores original buttons and icon");
    a.Content(nullptr);
}
// 模拟模板的常驻视觉状态。系统仍控制自己的画刷，关闭材质后必须能回到该状态。
static void checkFlyoutStates(clearbar::Source const& island,clearbar::FlyoutKind kind) {
    using namespace clearbar;
    bool menu=kind==FlyoutKind::Start;
    xaml::Controls::Grid root;
    root.Name(menu?L"MainMenu":L"OverflowRootGrid");
    auto border=xaml::Markup::XamlReader::Load(
        LR"(<Border xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
            Background="{ThemeResource SystemControlBackgroundBaseLowBrush}" CornerRadius="14" BorderThickness="1"
            BorderBrush="{ThemeResource SystemControlForegroundBaseLowBrush}"/>)").as<Border>();
    border.Name(menu?L"AcrylicBorder":L"OverflowFlyoutBackgroundBorder");
    Border overlay,icon;
    overlay.Name(L"AcrylicOverlay");
    auto foreground=media::SolidColorBrush(Color{255,250,245,240});
    icon.Background(foreground);
    root.Children().Append(border);
    if (menu)root.Children().Append(overlay);
    root.Children().Append(icon);
    island.Content(root);
    auto start=GetTickCount64();
    while(!border.IsLoaded())popup_test::pump(start);
    root.UpdateLayout();
    const auto original=border.Background();
    auto property=Border::BackgroundProperty();
    verify(original && border.GetValue(property)==border.GetAnimationBaseValue(property),
        "a static theme resource has no active animation");
    auto state=media::AcrylicBrush();
    state.TintColor(Color{255,12,60,110});
    anim::Storyboard system;
    holdBrush(system,border,L"Background",state);
    holdBrush(system,border,L"BorderBrush",state);
    if (menu)holdBrush(system,overlay,L"Background",state);
    system.Begin();
    system.SkipToFill();
    verify(border.Background()==state && border.GetValue(property)!=border.GetAnimationBaseValue(property),
        "system state retains its acrylic after the entrance completes");
    FlyoutTargets match;
    auto count=root.Children().Size();
    verify(match.inspect(root,kind,true)==FlyoutReadiness::Ready && root.Children().Size()==count &&
        border.Opacity()==1 && (!menu || overlay.Opacity()==1),"preflight never hides the held background");
    FlyoutBrush brush;
    auto test=[&](UINT_PTR value) {
        auto since=GetTickCount64();
        do {
            if (!brush.apply(root,kind,value))return false;
            if (!brush.pending())return true;
            popup_test::pump(since);
        } while (true);
    };
    auto restored=[&]() {
        return root.Children().Size()==count && root.Children().GetAt(0)==border && border.Opacity()==1 &&
            border.Background()==state && border.BorderBrush()==state && icon.Background()==foreground &&
            (!menu || (overlay.Background()==state && overlay.Opacity()==1));
    };
    verify(test(4),"glass works while the shell holds a background state");
    auto surface=root.Children().GetAt(0).as<Border>();
    verify(root.Children().Size()==count+1 && root.Children().GetAt(1)==border &&
        !surface.IsHitTestVisible() && surface.Background().as<media::SolidColorBrush>().Color()==Color{} &&
        xaml::Hosting::ElementCompositionPreview::GetElementChildVisual(surface).try_as<comp::ContainerVisual>() &&
        surface.BorderBrush().try_as<media::LinearGradientBrush>() && surface.CornerRadius()==border.CornerRadius() &&
        border.Background()==state && border.Opacity()==0 && (!menu || overlay.Opacity()==0) &&
        icon.Background()==foreground && icon.Opacity()==1,
        "temporary glass lies behind the hit target and changes neither icon nor held brush");
    verify(test(4) && root.Children().GetAt(0)==surface && root.Children().Size()==count+1,
        "held popup does not add a surface on heartbeat");
    border.Width(183);
    border.Height(64);
    border.Margin({4,7,2,5});
    root.UpdateLayout();
    verify(test(4) && root.Children().Size()==count+1 &&
        // XAML 按物理像素对齐，150% 下的 183 DIP 会排成 275 像素。底板仍须与目标等宽。
        root.Children().GetAt(0).as<Border>().ActualWidth()==border.ActualWidth() &&
        std::abs(border.ActualWidth()-183)*border.XamlRoot().RasterizationScale()<=.501 && !surface.Parent() &&
        !xaml::Hosting::ElementCompositionPreview::GetElementChildVisual(surface),
        "resizing the held background replaces just its own material");
    verify(test(0x21354d0003ULL) && root.Children().Size()==count+1 &&
        root.Children().GetAt(0).as<Border>().Background().as<media::SolidColorBrush>().Color()==Color{255,33,53,77},
        "switching a styled popup updates the background while the state stays active");
    verify(brush.restore() && brush.restore() && restored(),
        "return control to the active state without replacing the system animation");
    Border content;
    border.Child(content);
    verify(!test(4) && brush.reason()==FlyoutReadiness::Animated && restored() && border.Child()==content,
        "never make a held border with content transparent");
    border.Child(nullptr);
    if (menu) {
        overlay.Child(content);
        verify(!test(4) && brush.reason()==FlyoutReadiness::OverlayAnimated && restored() && overlay.Child()==content,
            "reject a held overlay containing controls before changing the menu background");
        overlay.Child(nullptr);
    }
    auto shifted=media::TranslateTransform();
    shifted.X(8);
    border.RenderTransform(shifted);
    root.UpdateLayout();
    verify(!test(4) && restored(),"mismatched geometry leaves the entire system popup intact");
    border.RenderTransform(nullptr);
    root.UpdateLayout();
    verify(test(4),"a stable popup can be reacquired after the entrance transform settles");
    system.Stop();
    verify(brush.restore() && border.Background()==original && border.Opacity()==1 &&
        root.Children().Size()==count && (!menu || !overlay.Background()),
        "when the shell changes state during glass, restore the new theme instead of a saved brush");
    island.Content(nullptr);
}
static void checkFlyouts() {
    using namespace clearbar;
    TestPopup popup(false);
    auto const& island=popup.source;
    // 处理异步编译消息时，XAML 会按照实际子窗口大小重新排版。
    HWND bridge{};
    winrt::check_hresult(island.as<IDesktopWindowXamlSourceNative>()->get_WindowHandle(&bridge));
    int scale=static_cast<int>(GetDpiForWindow(bridge));
    int w=MulDiv(380,scale,96),h=MulDiv(420,scale,96);
    winrt::check_bool(MoveWindow(GetParent(bridge),-32000,-32000,w,h,FALSE));
    winrt::check_bool(MoveWindow(bridge,0,0,w,h,FALSE));
    ShowWindow(bridge,SW_SHOWNOACTIVATE);
    ShowWindow(GetParent(bridge),SW_SHOWNOACTIVATE);
    for (auto kind:{FlyoutKind::Overflow,FlyoutKind::Start}) {
        bool menu=kind==FlyoutKind::Start;
        checkFlyoutStates(island,kind);
        xaml::Controls::Grid host,root,companion,inner;
        root.Name(menu?L"MainMenu":L"OverflowRootGrid");
        companion.Name(L"CompanionRoot");
        Border border,other,overlay,icon;
        auto original=media::SolidColorBrush(Color{255,91,107,135});
        auto updated=media::SolidColorBrush(Color{255,222,224,228});
        border.Name(menu?L"AcrylicBorder":L"OverflowFlyoutBackgroundBorder");
        other.Name(border.Name());
        overlay.Name(L"AcrylicOverlay");
        for(auto const& b:{border,other,overlay,icon})b.Background(original);
        border.BorderBrush(original);
        overlay.BorderBrush(original);
        companion.Children().Append(other);
        host.Children().Append(companion);
        host.Children().Append(root);
        root.Children().Append(border);
        root.Children().Append(inner);
        inner.Children().Append(overlay);
        inner.Children().Append(icon);
        island.Content(host);
        auto loadedAt=GetTickCount64();
        while(!border.IsLoaded())popup_test::pump(loadedAt);
        host.Measure({380,420});
        host.Arrange({0,0,380,420});
        host.UpdateLayout();
        FlyoutBrush brush;
        FlyoutTargets validation;
        verify(validation.inspect(host,kind)==FlyoutReadiness::Ready &&
            border.Background()==original && overlay.Background()==original &&
            border.BorderBrush()==original && overlay.BorderBrush()==original,
            "checking popup readiness does not change any brush");
        verify(!brush.apply(host,menu?FlyoutKind::Overflow:FlyoutKind::Start,1) &&
            !brush.apply(host,kind,0xfffe) && !brush.apply(host,kind,0x10000000001ULL) &&
            !brush.apply(host,kind,0xffff02) && border.Background()==original,"popup kind and material validation");
        verify(brush.apply(host,kind,1) && border.Background().as<media::SolidColorBrush>().Color()==Color{} &&
            (overlay.Background()!=original)==menu && other.Background()==original && icon.Background()==original,
            "popup transparent background only in allowed scope");
        auto first=border.Background();
        verify(brush.apply(host,kind,1) && border.Background()==first,"popup heartbeat reuses existing animation");
        verify(brush.apply(host,kind,0xfa10902402ULL),"popup acrylic request");
        auto acrylic=border.Background().as<media::AcrylicBrush>();
        verify(acrylic.TintColor()==Color{255,250,16,144} && acrylic.TintOpacity()==.36 &&
            brush.apply(host,kind,0xff02) && border.Background().as<media::AcrylicBrush>().TintColor()==Color{},
            "popup custom acrylic and untinted acrylic");
        verify(brush.apply(host,kind,0xf123450003ULL) &&
            border.Background().as<media::SolidColorBrush>().Color()==Color{255,241,35,69},"popup custom dark tint");
        auto compositor=xaml::Hosting::ElementCompositionPreview::GetElementVisual(border).Compositor();
        auto size=FlyoutGlass::measure(border,kind);
        FlyoutGraph graph;
        FlyoutGraph delayed;
        delayed.started=100;
        verify(!delayed.expired(true,3000) && !delayed.expired(true,9000) &&
            !delayed.expired(false,12000) && !delayed.expired(false,14399) && delayed.expired(false,14400),
            "hidden composition waits for the first visible commit before timing out");
        auto optical=graph.liquid(compositor,size);
        auto full=optical.try_as<comp::LayerVisual>();
        verify((menu?!full:full && full.Effect()) && optical.Children().Count()==13 && size.tint().A>0 && size.tint().A<128,
            "popup shares the lens between four edges and keeps tint translucent");
        unsigned strips{};
        for (auto const& piece:optical.Children()) {
            if (piece.try_as<comp::SpriteVisual>()) {
                float inset=menu?size.reach():0;
                verify(piece.Offset().x==inset && piece.Offset().y==inset &&
                    piece.Size().x==optical.Size().x-2*inset && piece.Size().y==optical.Size().y-2*inset,
                    "Start samples only its center and the tray keeps the full backing");
                continue;
            }
            auto region=piece.as<comp::ContainerVisual>();
            auto part=region.Children().First().Current().as<comp::LayerVisual>();
            auto extent=part.Size();
            verify(std::min(extent.x,extent.y)<=size.reach()+6,
                "edge transformation is confined to a narrow strip");
            ++strips;
        }
        verify(strips==12,"only two strips per side and four corner patches are needed at first display");
        using Preview=xaml::Hosting::ElementCompositionPreview;
        auto surface=[&]() { return root.Children().GetAt(0).as<Border>(); };
        auto settle=[&](UINT_PTR value,bool shellOverlay=false) {
            auto start=GetTickCount64();
            for(;;) {
                if(!brush.apply(host,kind,value)) {
                    FlyoutTargets failure;
                    printf("Popup rejected %llu after %llu ms, bounds %.1fx%.1f, readiness %x\n",
                        value,GetTickCount64()-start,border.ActualWidth(),border.ActualHeight(),
                        unsigned(failure.inspect(host,kind)));
                    return false;
                }
                if(!brush.pending())return true;
                if (border.Background()!=original || border.BorderBrush()!=original ||
                    overlay.Background()!=(shellOverlay?updated:original) || overlay.BorderBrush()!=original)
                    throw std::runtime_error("The old brushes disappeared during compilation");
                popup_test::pump(start);
            }
        };
        verify(brush.apply(host,kind,4) && brush.restore() && border.Background()==original &&
            border.BorderBrush()==original && !brush.pending(),"popup releases canceled glass during preparation");
        if (menu) {
            verify(brush.apply(host,kind,4,nullptr,true),"hidden Start can prepare its glass independently");
            auto plate=surface();
            if (brush.pending()) {
                verify(brush.waitingForStart(host) && plate!=border && !plate.IsHitTestVisible() && plate.Opacity()==0 &&
                    border.Opacity()==1 && border.Background()==original && overlay.Background()==original &&
                    Preview::GetElementChildVisual(plate).try_as<comp::ContainerVisual>(),
                    "pending Start prelinks its invisible lens and keeps the original background and inputs");
                auto radius=border.CornerRadius();
                border.CornerRadius({1,2,3,4});
                verify(!brush.waitingForStart(host),"a changed template cannot consume the prior Start completion");
                border.CornerRadius(radius);
            }
            verify(brush.restore() && surface()==border && border.Opacity()==1 && border.Background()==original &&
                !Preview::GetElementChildVisual(plate) && !brush.waitingForStart(host),
                "canceling a hidden Start request detaches its lens and plate");
            // 在画刷编译期间模拟系统接管和释放遮罩，折射树应保持原对象。
            for (bool held:{false,true}) {
                anim::Storyboard system;
                holdBrush(system,overlay,L"Background",updated);
                if (held) { system.Begin(); system.SkipToFill(); }
                verify(brush.apply(host,kind,4,nullptr,true),"Start stages before the shell changes the overlay");
                auto staged=surface();
                auto lens=Preview::GetElementChildVisual(staged);
                if (brush.pending()) {
                    if (held)system.Stop();
                    else { system.Begin(); system.SkipToFill(); }
                    verify(settle(4,!held) && staged==surface() && lens && Preview::GetElementChildVisual(staged)==lens &&
                        staged.Opacity()==1 && border.Opacity()==0 && icon.Background()==original &&
                        (held ? overlay.Opacity()==1 && overlay.Background()!=original :
                                overlay.Opacity()==0 && overlay.Background()==updated),
                        "Start reuses its prelinked lens and respects the latest shell overlay state");
                }
                verify(brush.restore() && !Preview::GetElementChildVisual(staged) && overlay.Opacity()==1 &&
                    border.Opacity()==1 && surface()==border,"Start restores both decorations after a staged reveal");
                system.Stop();
            }
        }
        verify(settle(4) && surface()!=border && !surface().IsHitTestVisible() &&
            surface().BorderBrush().try_as<media::LinearGradientBrush>() &&
            Preview::GetElementChildVisual(surface()).try_as<comp::ContainerVisual>() &&
            border.Background()==original && border.Opacity()==0 && !Preview::GetElementChildVisual(border),
            "glass mounts a live layer only on the temporary decoration");
        const auto stops=surface().BorderBrush().as<media::LinearGradientBrush>().GradientStops();
        bool soft=stops.Size()>=4 && stops.GetAt(1).Offset()<=.08 && stops.GetAt(stops.Size()-2).Offset()>=.92;
        for(unsigned i=0;i<stops.Size();++i) {
            const auto alpha=stops.GetAt(i).Color().A;
            soft=soft && alpha<=32 && (alpha==0 || i==0 || i+1==stops.Size());
        }
        verify(soft && (menu ? overlay.BorderBrush().as<media::SolidColorBrush>().Color().A==0 :
                       overlay.BorderBrush()==original),"popup glass has no continuous stroke or duplicate Start outline");
        auto glass=surface();
        auto refracted=Preview::GetElementChildVisual(glass);
        verify(brush.apply(host,kind,4) && surface()==glass && Preview::GetElementChildVisual(glass)==refracted,
            "popup glass heartbeat does not replace a live brush");
        FlyoutCache cache;
        verify(brush.restore(&cache) && cache.lens==refracted && !Preview::GetElementChildVisual(glass) &&
            border.Background()==original && border.Opacity()==1 && overlay.Background()==original,
            "closing a popup detaches its compiled lens and restores the template");
        verify(brush.apply(host,kind,4,&cache) && !brush.pending() && !cache.lens && surface()!=glass &&
            Preview::GetElementChildVisual(surface())==refracted && icon.Background()==original,
            "reopening mounts the detached lens on a new decoration without recompilation");
        glass=surface();
        auto layout=[&](double width,double height) {
            border.Width(width);
            border.Height(height);
            host.Measure({380,420});
            host.Arrange({0,0,380,420});
            host.UpdateLayout();
        };
        verify(brush.restore(&cache) && cache.lens==refracted,"popup parks one detached lens");
        layout(112,52);
        verify(brush.apply(host,kind,4,&cache) && cache.lens==refracted,"popup rejects the cached lens after resizing");
        cache={};
        auto compactSize=FlyoutGlass::measure(border,kind);
        verify(compactSize.width==112 && compactSize.height==52 && compactSize.band()<16 &&
            settle(4) && surface()!=glass && !Preview::GetElementChildVisual(glass) && icon.Background()==original,
            "popup resize tightens the lens without moving icons");
        glass=surface();
        border.RequestedTheme(compactSize.light?xaml::ElementTheme::Dark:xaml::ElementTheme::Light);
        host.UpdateLayout();
        verify(FlyoutGlass::measure(border,kind).light!=compactSize.light &&
            settle(4) && surface()!=glass && !Preview::GetElementChildVisual(glass) &&
            other.Background()==original && icon.Background()==original,
            "popup theme switch updates only glass tint");
        auto last=surface();
        border.CornerRadius({1,3,5,8});
        host.UpdateLayout();
        verify(settle(4) && surface()!=last && surface().CornerRadius()==border.CornerRadius() &&
            !last.Parent() && !Preview::GetElementChildVisual(last),"glass tracks changes in template corners");
        layout(0,0);
        verify(!brush.apply(host,kind,4) && brush.reason()==FlyoutReadiness::NoSize &&
            border.Background()==original && border.BorderBrush()==original &&
            overlay.Background()==original && overlay.BorderBrush()==original,
            "an unmeasured glass popup gives both backgrounds back to Windows");
        layout(270,180);
        verify(settle(4) && icon.Background()==original,
            "popup can acquire a measured surface after an empty layout");
        verify(settle(5) && surface()==border && border.Opacity()==1 &&
            border.Background().try_as<media::XamlCompositionBrushBase>() &&
            border.BorderBrush()==original && overlay.BorderBrush()==original,"popup Gaussian releases both glass edges");
        border.Background(updated);
        verify(brush.restore() && brush.restore() && border.Background()==updated && overlay.Background()==original &&
            other.Background()==original && icon.Background()==original,"popup releases current theme and leaves companion and icon intact");
        Border second;
        second.Name(border.Name());
        second.Background(original);
        root.Children().Append(second);
        FlyoutTargets duplicate;
        verify(duplicate.inspect(host,kind)==FlyoutReadiness::Ambiguous,"duplicate popup background is reported");
        verify(!brush.apply(host,kind,4) && brush.reason()==FlyoutReadiness::Ambiguous &&
            border.Background()==updated && second.Background()==original,
            "ambiguous popup backgrounds remain untouched");
        root.Children().RemoveAtEnd();
        root.Name(L"OtherRoot");
        FlyoutTargets outside;
        verify(outside.inspect(host,kind)==FlyoutReadiness::NoScope,"missing template scope is reported");
        verify(!brush.apply(host,kind,1) && border.Background()==updated,"matching child name alone does not authorize changes");
        if (menu) {
            root.Name(L"RootContent");
            inner.Name(L"MainContent");
            xaml::Controls::Grid tall;
            for (int i=0;i<280;++i)tall.Children().Append(Border());
            inner.Children().InsertAt(0,tall);
            host.Name(L"RootGrid");
            verify(!brush.apply(root,kind,1) && border.Background()==updated,
                   "matching grid names outside the Start launcher are rejected");
            island.Content(nullptr);
            xaml::Controls::Grid launcher;
            launcher.Name(L"ClearBar.TestLauncherFrame");
            launcher.Children().Append(host);
            island.Content(launcher);
            auto start=GetTickCount64();
            while(!border.IsLoaded())popup_test::pump(start);
            launcher.UpdateLayout();
            FlyoutTargets docked;
            verify(docked.inspect(root,kind,true)==FlyoutReadiness::Ready && docked.background==border &&
                   docked.overlay==overlay && other.Background()==original,
                   "docked Start locates only the background in the launcher content");
            verify(brush.apply(root,kind,1) && border.Background()!=updated && other.Background()==original &&
                   icon.Background()==original && brush.restore() && border.Background()==updated,
                   "docked Start restores the template and excludes companion and foreground");
            auto begin=GetTickCount64();
            do {
                if(!brush.apply(root,kind,4))throw std::runtime_error("docked Start rejected glass");
                if (brush.pending())popup_test::pump(begin);
            } while(brush.pending());
            verify(surface()!=border && !surface().IsHitTestVisible() && border.Opacity()==0 &&
                   Preview::GetElementChildVisual(surface()) && brush.restore() && border.Opacity()==1 &&
                   border.Background()==updated && overlay.Background()==original,
                   "docked Start glass mounts and restores without changing input");
            host.Name(L"OtherRoot");
            verify(!brush.apply(root,kind,4) && border.Background()==updated,
                   "docked Start refuses a detached template");
        }
        island.Content(nullptr);
    }
}

int main(int argc, char** argv) {
    using namespace clearbar;
    try {
        winrt::init_apartment(winrt::apartment_type::single_threaded);
        auto manager = xaml::Hosting::WindowsXamlManager::InitializeForCurrentThread();
        if (argc == 2 && !strcmp(argv[1], "--island")) return serveFixture();
        if (argc == 2 && !strcmp(argv[1], "--flyout-pixels")) {
            popup_test::check();
            // 使用真实背景画刷读取私有合成树。黑色宿主底、纯色替代和未模糊的直通都不能通过。
            for (bool light:{false,true}) {
                popup_test::Scene scene;
                auto c=scene.compositor;
                auto field=c.CreateColorBrush(Color{255,208,208,208});
                scene.add(0,0,396,288,field);
                scene.add(9,0,189,288,c.CreateColorBrush(Color{255,32,32,32}));
                clearbar::FlyoutGraph graph;
                auto brush=graph.gaussian(c,true,light);
                scene.add(0,0,396,288,brush);
                scene.start();
                auto frame=scene.read();
                auto at=[&](int x){return popup_test::channel(frame,x,144);};
                printf("Gaussian Start %s ramp %d %d %d %d\n",light?"light":"dark",at(90),at(185),at(211),at(300));
                verify(graph.ready() && at(90)+12<at(185) && at(185)+4<at(211) && at(211)+12<at(300) &&
                    (light?at(90)>108:at(300)<130),"Start Gaussian samples live content and preserves theme contrast");
            }
            manager.Close();
            return 0;
        }
        checkFlyouts();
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
            xaml::Controls::Grid quick, network, sound, battery, foreign, unrelated;
            xaml::Controls::TextBlock wifi, volume, power, charge, notify, external;
            quick.Name(L"FixtureQuick");
            network.Name(L"FixtureGlyph");
            sound.Name(L"FixtureGlyph");
            battery.Name(L"FixtureBattery");
            foreign.Name(L"FixtureGlyph");
            auto mono = media::SolidColorBrush(Color{255,37,39,40});
            auto green = media::SolidColorBrush(Color{255,20,210,70});
            for (auto label : {wifi,volume,power,notify,external})
            {
                label.Foreground(mono);
                label.Name(L"InnerTextBlock");
            }
            charge.Foreground(green);
            network.Children().Append(wifi);
            sound.Children().Append(volume);
            battery.Children().Append(power);
            battery.Children().Append(charge);
            foreign.Children().Append(notify);
            unrelated.Children().Append(external);
            quick.Children().Append(network);
            quick.Children().Append(sound);
            quick.Children().Append(battery);
            quick.Children().Append(unrelated);
            root.Children().Append(foreign);
            root.Children().Append(quick);
            root.Children().Append(frame);
            second.Children().Append(other);
            a.Content(root);
            root.Measure({640,48});
            root.Arrange({0,0,640,48});
            root.UpdateLayout();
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
            verify(searchLabel.Foreground() == original && batteryLabel.Foreground() == clockLabel.Foreground(),
                "search retains the system brush when the clock and battery text turn black");
            primary.foreground(a, 0);
            verify(searchLabel.Foreground() == original && batteryLabel.Foreground() == original,
                "search and battery labels restored");
            verify(clockLabel.Foreground() == theme, "clock follows current system binding");
            primary.foreground(a, 2, 1);
            verify(primary.iconStatus()==3 && wifi.Foreground().as<media::SolidColorBrush>().Color()==Color{255,255,255,255}
                && volume.Foreground()==wifi.Foreground() && power.Foreground()==wifi.Foreground() &&
                clockLabel.Foreground().as<media::SolidColorBrush>().Color()==Color{255,0,0,0},
                "white network volume battery, independent black clock");
            verify(charge.Foreground()==green && notify.Foreground()==mono && external.Foreground()==mono &&
                icon.Fill()==original && wifi.IsHitTestVisible(),"charging and unknown icons retain state and input");
            auto kept=volume.Foreground();
            primary.foreground(a,0,1);
            verify(clockLabel.Foreground()==theme && kept==volume.Foreground(),"clock alone restores without repainting symbols");
            power.Foreground(green);
            primary.foreground(a,0,1);
            verify(power.Foreground()==green && volume.Foreground()!=mono,"battery entering color status released on heartbeat");
            power.Foreground(mono);
            primary.foreground(a,1,2);
            verify(power.Foreground().as<media::SolidColorBrush>().Color()==Color{255,0,0,0} &&
                wifi.Foreground()==power.Foreground() && volume.Foreground()==power.Foreground() &&
                clockLabel.Foreground().as<media::SolidColorBrush>().Color()==Color{255,255,255,255},
                "black network volume battery, independent white clock");
            primary.foreground(a,1,0);
            verify(primary.iconStatus()==0 && volume.Foreground()==mono && power.Foreground()==mono &&
                clockLabel.Foreground()!=theme && primary.applied(),"icons alone restore without resetting labels or glass");
            primary.foreground(a,0,0);
            secondary.foreground(b,0,1);
            verify(secondary.iconStatus()==0 && other.Fill()==original,"secondary display without Quick Settings stays unchanged");
            xaml::Controls::Grid collapsed;
            collapsed.Name(L"FixtureQuick");
            collapsed.Visibility(xaml::Visibility::Collapsed);
            second.Children().Append(collapsed);
            secondary.foreground(b,0,2);
            verify(secondary.iconStatus()==0,"collapsed Quick Settings does not cause an icon warning");
            collapsed.Visibility(xaml::Visibility::Visible);
            collapsed.Width(0);
            secondary.foreground(b,0,1);
            verify(secondary.iconStatus()==0,"empty Quick Settings placeholder is not a visible group");
            collapsed.Width(80);
            xaml::Controls::TextBlock onlyTime;
            onlyTime.Name(L"TimeInnerTextBlock");
            onlyTime.Foreground(theme);
            collapsed.Children().Append(onlyTime);
            second.Measure({640,48});
            second.Arrange({0,0,640,48});
            second.UpdateLayout();
            secondary.foreground(b,0,2);
            verify(collapsed.ActualWidth()>0 && secondary.iconStatus()==0 && onlyTime.Foreground()==theme,
                "visible clock-only shell on secondary has no addressable icon glyphs");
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
            primary.foreground(a,2,1);
            back.Fill(theme);
            verify(primary.restore() && primary.restore() && back.Fill() == theme && edge.Fill() == original &&
                secondary.applied(), "restore latest theme independently");
            verify(wifi.Foreground()==mono && power.Foreground()==mono && clockLabel.Foreground()==theme,
                "release restores all foreground bindings");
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
