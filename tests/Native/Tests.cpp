// 2026/12/29 17:25:46  Xy9peng  隔离宿主只调整原生行，不发新命令，核对按钮复用和退出。
// 2026/12/29 16:51:10  Xy9peng  覆盖同一节点从隐藏区重新进入按钮行，子项数量不变时也要重新居中。
// 2026/12/29 16:42:31  Xy9peng  覆盖真实按钮的边距恢复、占位时钟和次屏图标状态。
// 2026/12/29 16:36:45  Xy9peng  回放逻辑内容切换和只显示时钟的副屏折叠模板。
// 2026/12/29 16:14:13  Xy9peng  复现同类扩展中的搜索和托盘，并验证系统图标的选色隔离与撤销。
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
    printf("%llu %llu\n", reinterpret_cast<UINT_PTR>(host), reinterpret_cast<UINT_PTR>(bridge));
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
            verify(searchLabel.Foreground() == clockLabel.Foreground() && batteryLabel.Foreground() == clockLabel.Foreground(),
                "shared foreground for search and battery labels");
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
