// 2026/12/24 14:09:53  Xy9peng  验证时钟文字颜色、未命名控件与系统主题的恢复。
// Tests use only local XAML islands. No Explorer connection or installed instance needed.
#include "../../src/Native/Brushes.h"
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
    source.Content(frame);
    MoveWindow(bridge, 0, 0, 640, 48, TRUE);
    // A layered, no-activate sibling follows the same hosting model as a battery strip.
    HWND strip = CreateWindowExW(WS_EX_LAYERED | WS_EX_NOACTIVATE, L"STATIC", L"ClearBar.TestBattery",
        WS_CHILD | WS_VISIBLE | WS_CLIPSIBLINGS, 500, 0, 80, 48, host, nullptr, wc.hInstance, nullptr);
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
        if (msg.hwnd == host && msg.message == WM_APP + 91) {
            // Confirm expiry with the controller still alive, before accepting a new command.
            bool restored = back.Fill() == original && stroke.Fill() == original && icon.Fill() == original;
            puts(restored ? "restored" : "still active");
            fflush(stdout);
            continue;
        }
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }
    int result = back.Fill() == original && stroke.Fill() == original && icon.Fill() == original &&
        IsWindowVisible(strip) && GetParent(strip) == host ? 0 : 5;
    source.Close();
    DestroyWindow(host);
    return result;
}
int main(int argc, char** argv) {
    using namespace clearbar;
    try {
        winrt::init_apartment(winrt::apartment_type::single_threaded);
        auto manager = xaml::Hosting::WindowsXamlManager::InitializeForCurrentThread();
        if (argc == 2 && !strcmp(argv[1], "--island")) return serveFixture();
        {
            HWND host = CreateWindowExW(0, L"STATIC", L"ClearBar.Tests", WS_POPUP,
                0, 0, 640, 48, nullptr, nullptr, GetModuleHandleW(nullptr), nullptr);
            verify(host && !localTaskbar(host), "non-taskbar host excluded");
            Source a, b;
            winrt::check_hresult(a.as<IDesktopWindowXamlSourceNative>()->AttachToWindow(host));
            winrt::check_hresult(b.as<IDesktopWindowXamlSourceNative>()->AttachToWindow(host));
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
