// 2026/12/30 16:49:00  Xy9peng  v15 隔离已驻留的旧版输入法反色逻辑。
// 2026/12/30 16:40:00  Xy9peng  v14 将输入法描边修正与驻留的旧版任务栏组件分开。
// 2026/12/30 16:07:00  Xy9peng  v13 独立校验输入指示器和托盘箭头的两位颜色，保留现有弹窗端点。
// 2026/12/30 15:28:00  Xy9peng  任务栏调色使用独立 v12 端点，避免继续命中旧版，原有命令和弹窗端点不变。
// 2026/12/29 17:37:33  Xy9peng  v10 在系统排版结束后更新本行，不续期、不等待控制端下一次轮询。
// 2026/12/29 16:36:12  Xy9peng  分离端点版本，已释放的旧组件不再拦住新布局和前景命令。
// 2026/12/29 16:13:50  Xy9peng  向兼容客户端报告图标能力和布局阶段，分别校验、恢复文字与快捷设置图标。
// 2026/12/24 14:09:53  Xy9peng  独立编码可撤销的文字颜色请求，保留背景和退出保护。
// Native Windows XAML Diagnostics extension. No CLR runs in the shell.
#include "StartButton.h"
#include <xamlOM.h>
#include <memory>
#include <mutex>
#include <map>
#include <atomic>
#include <cstdio>

extern "C" IMAGE_DOS_HEADER __ImageBase;
#include "FlyoutHost.h"
#include "Observation.h"
namespace clearbar {
constexpr wchar_t channel[] = L"ClearBar.TaskbarBrush.v15";
constexpr UINT request = WM_APP + 0x357;
constexpr UINT startCapability = WM_APP + 0x358;
constexpr UINT appearanceStatus = WM_APP + 0x359;
constexpr UINT reflow = WM_APP + 0x35a;
constexpr UINT rowChanged = WM_APP + 0x35b;
constexpr LRESULT appearanceTag = 0x43490000;
constexpr LRESULT accepted = 0x4342;
constexpr LRESULT busy = 0x4343;
constexpr UINT_PTR watchdog = 0x4342;

bool localTaskbar(HWND bar) {
    DWORD pid{};
    wchar_t name[64]{};
    if (!GetWindowThreadProcessId(bar, &pid) || pid != GetCurrentProcessId() ||
        !GetClassNameW(bar, name, ARRAYSIZE(name))) return false;
#ifdef CLEARBAR_FIXTURE
    return !wcscmp(name, L"ClearBar.TestTaskbar");
#else
    return !wcscmp(name, L"Shell_TrayWnd") || !wcscmp(name, L"Shell_SecondaryTrayWnd");
#endif
}

struct Endpoint {
    HWND bar, bridge;
    winrt::weak_ref<Source> source;
    Brushes brushes;
    StartButton start;
    HWND controller{};
    DWORD owner{};
    ULONGLONG refreshed{};
    bool updating{}, pending{};
    unsigned layoutResult{};

    Endpoint(HWND parent, HWND content, Source const& island) :
        bar(parent), bridge(content), source(winrt::make_weak(island)) {}
    bool valid() const {
        return localTaskbar(bar) && IsWindow(bridge) && GetAncestor(bridge, GA_ROOT) == bar;
    }
    bool alive() const {
        DWORD pid{};
        return controller && GetWindowThreadProcessId(controller, &pid) && pid == owner &&
            GetTickCount64() - refreshed < 5000;
    }
    // 只把经过验证的本端点句柄带入事件。离开排版回调后才执行可撤销的边距更新。
    bool applyStart(HWND receiver, Source const& island, StartPacket const& packet)
    {
        bool ready=island && start.update(island,packet) && start.unobstructed(bar,bridge);
        if (packet.flags&1) { layoutResult=start.result(); }
        if (ready)
        {
            start.observe([receiver](auto const&,auto const&) noexcept
            {
                if (GetClassLongPtrW(receiver,GCLP_WNDPROC)!=reinterpret_cast<ULONG_PTR>(dispatch)) { return; }
                auto self=reinterpret_cast<Endpoint*>(GetWindowLongPtrW(receiver,GWLP_USERDATA));
                if (self && !self->updating && !self->pending && self->start.changed())
                {
                    self->pending=PostMessageW(receiver,reflow,0,0)!=FALSE;
                }
            });
        }
        return ready;
    }
    bool reset(HWND receiver) {
        pending=false;
        bool released=start.restore();
        layoutResult = 0;
        if (!brushes.restore() || !released) return false;
        KillTimer(receiver, watchdog);
        controller = nullptr;
        owner = 0;
        return true;
    }
    LRESULT handle(HWND receiver, UINT message, WPARAM sender, LPARAM value) {
        if (updating) return 0;
        struct Scope { bool& flag; ~Scope(){ flag = false; } } scope{updating};
        updating = true;
        // 仅改变对齐方式时 XAML 可能没有排版事件，借用原有的失联保护核对两端位置。
        if (message==reflow || message==WM_TIMER)
        {
            if (message==reflow && !pending) { return 0; }
            pending=false;
            if (!alive() || !valid()) { reset(receiver); return 0; }
            if (!start.changed()) { return 0; }
            auto packet=start.snapshot();
            if (!applyStart(receiver,source.get(),packet)) { start.restore(); }
            // 分段遮罩可能仍在使用之前的边界。只通知当前控制窗口重测这一屏。
            PostMessageW(controller,rowChanged,reinterpret_cast<WPARAM>(bar),reinterpret_cast<LPARAM>(receiver));
            return 0;
        }
        HWND client = reinterpret_cast<HWND>(sender);
        if (controller && controller != client && alive()) return busy;
        StartPacket const* packet = nullptr;
        if (message == WM_COPYDATA) {
            auto data = reinterpret_cast<COPYDATASTRUCT const*>(value);
            if (!data || data->dwData != StartPacket::tag || data->cbData != sizeof(StartPacket) || !data->lpData) return 0;
            packet = static_cast<StartPacket const*>(data->lpData);
            value = packet->command;
            if (!value || !packet->valid()) return 0;
        }
        if (value == 0) return reset(receiver) ? accepted : 0;
        DWORD pid{};
        unsigned style = static_cast<unsigned>(value) & 255;
        // 位 0..7 为材质，8..15 为强度，16..17 为文字，18..19 为系统图标，20..21 为输入法，22..23 为托盘箭头。
        unsigned opacity = static_cast<unsigned>((value >> 8) & 255);
        unsigned letters = static_cast<unsigned>((value >> 16) & 3);
        unsigned icons = static_cast<unsigned>((value >> 18) & 3);
        unsigned input = static_cast<unsigned>((value >> 20) & 3);
        unsigned arrow = static_cast<unsigned>((value >> 22) & 3);
        if (style < 1 || style > 4 || value < 0 || value > 0xffffff || letters > 2 || icons > 2 || input > 2 || arrow > 2 ||
            !validStrength(style, opacity) ||
            (style == 4 && ((!letters && !icons && !input && !arrow && !packet) || opacity != 0)) || !valid() ||
            !GetWindowThreadProcessId(client, &pid) || pid == GetCurrentProcessId()) return 0;
        if (!controller && !SetTimer(receiver, watchdog, 500, nullptr)) return 0;
        owner = pid;
        controller = client;
        pending=false;
        refreshed = GetTickCount64();
        auto island = source.get();
        if (island && (style == 4 ? (!brushes.active() || brushes.restore()) : brushes.apply(island, style, opacity)))
        {
            brushes.foreground(island, letters, icons, input, arrow);
            if (packet && applyStart(receiver,island,*packet)) { return 0x4344; }
            if (!start.restore()) return 0;
            return accepted;
        }
        reset(receiver);
        return 0;
    }
    static LRESULT CALLBACK dispatch(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp) noexcept {
        auto self = reinterpret_cast<Endpoint*>(GetWindowLongPtrW(hwnd, GWLP_USERDATA));
        // 只读能力查询，不接管控制权，不续期，不访问 XAML 树。旧端点对此消息返回 0。
        if (msg == startCapability && self && !wp && !lp) return StartPacket::tag;
        if (msg == appearanceStatus && self && !wp && !lp)
        {
            return appearanceTag | (self->layoutResult << 8) | self->brushes.iconStatus();
        }
        if (msg == WM_CLOSE && self && self->updating) return 0;
        if (msg == WM_NCDESTROY && self) {
            SetWindowLongPtrW(hwnd, GWLP_USERDATA, 0);
            delete self;
            --winrt::get_module_lock();
        } else if (self && (msg == request || msg == reflow || msg == WM_COPYDATA || (msg == WM_TIMER && wp == watchdog))) {
            try { return self->handle(hwnd, msg, wp, lp); }
            catch (...) { return 0; }
        }
        return DefWindowProcW(hwnd, msg, wp, lp);
    }
    static HWND offer(Source const& island,Observation* log=nullptr) {
        HWND bridge{};
        auto native = island.try_as<IDesktopWindowXamlSourceNative>();
        HRESULT hr=native?native->get_WindowHandle(&bridge):E_NOINTERFACE;
        if (FAILED(hr) || !bridge) { if (log) log->fail(FAILED(hr)?hr:E_HANDLE); return nullptr; }
        HWND bar = GetAncestor(bridge, GA_ROOT);
        if (!localTaskbar(bar) || GetWindowThreadProcessId(bridge, nullptr) != GetCurrentThreadId()) return nullptr;
        if (log) log->add(Observation::local);
        wchar_t title[64];
        swprintf_s(title, L"%llu.%llu", reinterpret_cast<UINT_PTR>(bar), reinterpret_cast<UINT_PTR>(bridge));
        auto previous = FindWindowExW(HWND_MESSAGE, nullptr, channel, title);
        if (previous) {
            DWORD pid{};
            if (GetWindowThreadProcessId(previous, &pid) != GetCurrentThreadId() ||
                pid != GetCurrentProcessId() ||
                GetClassLongPtrW(previous, GCLP_WNDPROC) != reinterpret_cast<ULONG_PTR>(dispatch)) { if (log) log->fail(E_ACCESSDENIED); return nullptr; }
            auto existing = reinterpret_cast<Endpoint*>(GetWindowLongPtrW(previous, GWLP_USERDATA));
            if (!existing || existing->updating) { if (log) log->fail(HRESULT_FROM_WIN32(ERROR_BUSY)); return nullptr; }
            if (existing->source.get() == island) { if (log) log->add(Observation::reused); return previous; }
            DestroyWindow(previous);
        }
        WNDCLASSW wc{};
        wc.hInstance = reinterpret_cast<HMODULE>(&__ImageBase);
        wc.lpszClassName = channel;
        wc.lpfnWndProc = dispatch;
        if (!RegisterClassW(&wc) && GetLastError() != ERROR_CLASS_ALREADY_EXISTS) {
            if (log) log->fail(HRESULT_FROM_WIN32(GetLastError()));
            return nullptr;
        }
        auto handler = std::make_unique<Endpoint>(bar, bridge, island);
        HWND receiver = CreateWindowExW(0, channel, title, 0, 0, 0, 0, 0,
            HWND_MESSAGE, nullptr, wc.hInstance, nullptr);
        if (!receiver) { if (log) log->fail(HRESULT_FROM_WIN32(GetLastError())); return nullptr; }
        ++winrt::get_module_lock();
        SetWindowLongPtrW(receiver, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(handler.release()));
        if (log) log->add(Observation::offered);
        return receiver;
    }
};

#ifndef CLEARBAR_TEST
constexpr GUID extensionId{0xc5c2988b,0xf365,0x4d8c,{0x94,0x9d,0xd1,0x35,0xa0,0xa7,0x37,0x53}};

struct Islands : winrt::implements<Islands, IVisualTreeServiceCallback2, winrt::non_agile> {
    winrt::com_ptr<IXamlDiagnostics> diagnostics;
    const bool menuHost;
    std::shared_ptr<Observation> log;
    std::mutex gate;
    std::map<InstanceHandle, HWND> endpoints;
    // Never destroy the receiver inline while its XAML thread is inside a callback.
    static void close(HWND receiver) noexcept {
        DWORD pid{};
        if (GetWindowThreadProcessId(receiver, &pid) && pid == GetCurrentProcessId() &&
            (GetClassLongPtrW(receiver, GCLP_WNDPROC) == reinterpret_cast<ULONG_PTR>(Endpoint::dispatch) ||
             FlyoutHost::owns(receiver)))
            PostMessageW(receiver, WM_CLOSE, 0, 0);
    }
    ~Islands() {
        for (auto const& entry : endpoints) close(entry.second);
    }
    Islands(winrt::com_ptr<IXamlDiagnostics> const& api,bool menu,std::shared_ptr<Observation> const& report) : diagnostics(api),menuHost(menu),log(report) {}
    HRESULT STDMETHODCALLTYPE OnElementStateChanged(InstanceHandle, VisualElementState, LPCWSTR) noexcept override {
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE OnVisualTreeChange(ParentChildRelation, VisualElement element,
                                                  VisualMutationType event) noexcept override {
        try {
            if (event == Remove) {
                HWND old{};
                {
                    std::lock_guard lock(gate);
                    auto it = endpoints.find(element.Handle);
                    if (it != endpoints.end()) {
                        old = it->second;
                        endpoints.erase(it);
                    }
                }
                if (old) { if (log && !FlyoutHost::owns(old)) log->add(Observation::removed); close(old); }
                return S_OK;
            }
            if (event != Add || !element.Type) return S_OK;
            if (menuHost) {
                if (!element.Name || (wcscmp(element.Name,L"MainMenu") &&
                    wcscmp(element.Name,L"AcrylicBorder")))return S_OK;
            } else if (wcscmp(element.Type,L"Windows.UI.Xaml.Hosting.DesktopWindowXamlSource"))return S_OK;
            winrt::Windows::Foundation::IInspectable item{nullptr};
            if (log) log->add(Observation::candidates);
            HRESULT hr=diagnostics->GetIInspectableFromHandle(element.Handle,
                    reinterpret_cast<::IInspectable**>(winrt::put_abi(item)));
            if (log && FAILED(hr)) log->fail(hr);
            if (SUCCEEDED(hr)) {
                if (log) log->add(Observation::resolved);
                HWND receiver{};
                if (menuHost) {
                    receiver=FlyoutHost::offerMenu(item.try_as<xaml::FrameworkElement>());
                } else if (auto island = item.try_as<Source>()) {
                    receiver=Endpoint::offer(island,log.get());
                    if (!receiver)receiver=FlyoutHost::offerOverflow(island);
                }
                if (receiver) {
                    std::lock_guard lock(gate);
                    endpoints[element.Handle] = receiver;
                }
            }
        } catch (...) { if (log) log->fail(winrt::to_hresult()); }
        return S_OK;
    }
};

// Advise may synchronously enumerate many UI threads. Never wait on the initiating STA.
struct Site : winrt::implements<Site, IObjectWithSite> {
    winrt::com_ptr<IUnknown> site;
    winrt::com_ptr<IVisualTreeServiceCallback2> listener;
    std::atomic_bool cancelled{};
    std::shared_ptr<Observation> log;
    winrt::fire_and_forget subscribe(winrt::com_ptr<IVisualTreeService3> service,
                                     winrt::com_ptr<IVisualTreeServiceCallback2> callback) {
        auto keep = get_strong();
        try {
            co_await winrt::resume_background();
            if (!cancelled) {
                if (log) log->state(Observation::Advise);
                HRESULT hr = service->AdviseVisualTreeChange(callback.get());
                if (log) log->state(cancelled?Observation::Cancelled:FAILED(hr)?Observation::AdviseError:Observation::Subscribed,hr);
                if (SUCCEEDED(hr) && cancelled) service->UnadviseVisualTreeChange(callback.get());
            }
        } catch (...) { if (log) log->state(Observation::AdviseError,winrt::to_hresult()); }
    }
    HRESULT STDMETHODCALLTYPE SetSite(IUnknown* value) noexcept override {
        try {
            if (!value) {
                cancelled = true;
                if (log) log->state(Observation::Detached);
                if (site && listener) site.as<IVisualTreeService3>()->UnadviseVisualTreeChange(listener.get());
                listener = nullptr;
                site = nullptr;
                return S_OK;
            }
            bool menu=false;
#ifdef CLEARBAR_FIXTURE
            if (!GetModuleHandleW(L"NativeTests.exe")) return E_ACCESSDENIED;
#else
            DWORD shell{};
            if (!GetWindowThreadProcessId(GetShellWindow(), &shell) || shell != GetCurrentProcessId()) {
                menu=localStartHost();
                if (!menu)return E_ACCESSDENIED;
            }
#endif
            if (site) return E_UNEXPECTED;
            site.copy_from(value);
            auto api=site.as<IXamlDiagnostics>();
            if (!menu && !log) {
                try {
                    auto report=std::make_shared<Observation>();
                    report->open(api.get());
                    if (report->cells) log=report;
                } catch (...) { /* 诊断不可用不阻止接管。 */ }
            }
            listener = winrt::make<Islands>(api,menu,log);
            auto service=site.as<IVisualTreeService3>();
            if (log) log->state(Observation::Queued);
            subscribe(service, listener);
            return S_OK;
        } catch (...) {
            HRESULT hr=winrt::to_hresult();
            if (log) log->state(Observation::SiteError,hr);
            return hr;
        }
    }
    HRESULT STDMETHODCALLTYPE GetSite(REFIID iid, void** result) noexcept override {
        if (!result) return E_POINTER;
        *result = nullptr;
        return site ? site->QueryInterface(iid, result) : E_FAIL;
    }
};
struct Factory : winrt::implements<Factory, IClassFactory> {
    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* outer, REFIID id, void** result) noexcept override {
        if (!result) return E_POINTER;
        *result = nullptr;
        if (outer) return CLASS_E_NOAGGREGATION;
        try { return winrt::make<Site>()->QueryInterface(id, result); }
        catch (...) { return winrt::to_hresult(); }
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL lock) noexcept override {
        if (lock) ++winrt::get_module_lock(); else --winrt::get_module_lock();
        return S_OK;
    }
};
#endif
}

#ifndef CLEARBAR_TEST
STDAPI DllGetClassObject(REFCLSID clsid, REFIID id, void** result) {
    if (!result) return E_POINTER;
    *result = nullptr;
    if (clsid != clearbar::extensionId) return CLASS_E_CLASSNOTAVAILABLE;
    try { return winrt::make<clearbar::Factory>()->QueryInterface(id, result); }
    catch (...) { return winrt::to_hresult(); }
}
STDAPI DllCanUnloadNow() {
    return winrt::get_module_lock() ? S_FALSE : S_OK;
}
#endif
