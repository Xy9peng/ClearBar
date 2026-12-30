#pragma once
#include "FlyoutBrush.h"
#include <winrt/Windows.UI.Core.h>
#include <CoreWindow.h>
#include <appmodel.h>
#include <memory>
#include <cstdio>

namespace clearbar {
inline bool localStartHost() noexcept {
    wchar_t family[PACKAGE_FAMILY_NAME_MAX_LENGTH+1]{};
    UINT32 length=ARRAYSIZE(family);
    wchar_t image[MAX_PATH]{},expected[MAX_PATH]{};
    return GetCurrentPackageFamilyName(&length,family)==ERROR_SUCCESS &&
        !_wcsicmp(family,L"Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy") &&
        GetWindowsDirectoryW(expected,ARRAYSIZE(expected)) &&
        !wcscat_s(expected,L"\\SystemApps\\Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy\\StartMenuExperienceHost.exe") &&
        GetModuleFileNameW(nullptr,image,ARRAYSIZE(image)) && !_wcsicmp(image,expected);
}

// 与任务栏通信完全分开。每个接收窗口仅绑定本线程的一个弹窗及其弱引用。
// 应用关闭、失联、目标消失或控制器切换时停止动画，系统继续接管绑定与主题。
class FlyoutHost {
    // 旧组件仍可驻留到注销，材质实现改变时隔离接收端，避免仍调用旧的背景画刷。
    static constexpr wchar_t channel[]=L"ClearBar.Flyout.v19";
    static constexpr UINT request=WM_APP+0x380;
    static constexpr UINT readiness=WM_APP+0x381;
    static constexpr UINT park=WM_APP+0x382;
    // 仅在所有屏幕都跟随同一材质时允许收起后继续挂载，普通请求仍限可见窗口。
    static constexpr UINT shared=WM_APP+0x383,stage=WM_APP+0x384;
    static constexpr UINT committed=WM_APP+0x385;
    static constexpr LRESULT accepted=0x4346;
    static constexpr LRESULT preparing=0x4347;
    static constexpr UINT_PTR watchdog=0x4346;
    HWND host{},bridge{},controller{};
    DWORD owner{};
    FlyoutKind kind{FlyoutKind::None};
    winrt::weak_ref<Source> island;
    winrt::weak_ref<xaml::FrameworkElement> menu;
    FlyoutBrush effect;
    FlyoutCache cache;
    ULONGLONG refreshed{};
    comp::CompositionCommitBatch submission{nullptr};
    winrt::event_token completed{};
    bool updating{},keepHidden{};

    static bool local(HWND window,FlyoutKind which) noexcept {
        wchar_t cls[80]{};
        DWORD pid{};
        if (!window || GetWindowThreadProcessId(window,&pid)!=GetCurrentThreadId() ||
            pid!=GetCurrentProcessId() || !GetClassNameW(window,cls,ARRAYSIZE(cls)))return false;
#ifdef CLEARBAR_FIXTURE
        return !wcscmp(cls,which==FlyoutKind::Overflow?L"ClearBar.TestOverflow":L"ClearBar.TestMenu");
#else
        return !wcscmp(cls,which==FlyoutKind::Overflow?L"TopLevelWindowForOverflowXamlIsland":L"Windows.UI.Core.CoreWindow");
#endif
    }
    bool valid() const noexcept {
        return local(host,kind) && (!bridge || (IsWindow(bridge) && GetAncestor(bridge,GA_ROOT)==host));
    }
    bool alive() const noexcept {
        DWORD pid{};
        return controller && GetWindowThreadProcessId(controller,&pid) && pid==owner &&
            GetTickCount64()-refreshed<5000;
    }
    void unwatch() noexcept {
        if (submission) {
            submission.Completed(completed);
            submission=nullptr;
        }
    }
    bool release(HWND receiver,bool reuse=false) noexcept {
        unwatch();
        if (!effect.restore(reuse?&cache:nullptr))return false;
        KillTimer(receiver,watchdog);
        // 收起时撤销全部外观，短时间复用离屏图层。到期、失联和主动停用均清空。
        if (!reuse || !cache.lens || !SetTimer(receiver,watchdog,5000,nullptr))cache={};
        keepHidden=false;
        controller=nullptr;
        owner=0;
        return true;
    }
    xaml::UIElement rootElement() const {
        if (bridge) {
            if (auto source=island.get())return source.Content();
        } else if (auto item=menu.get()) {
            if (item.Name()==L"MainMenu" || FlyoutTargets::docked(item))return item;
        }
        return nullptr;
    }
    static bool contrastAllowed() noexcept {
        HIGHCONTRASTW contrast{};
        contrast.cbSize=sizeof(contrast);
        return SystemParametersInfoW(SPI_GETHIGHCONTRAST,sizeof(contrast),&contrast,0) &&
            !(contrast.dwFlags&HCF_HIGHCONTRASTON);
    }
    // 只读预检允许在菜单收起时检查模板。即使检查失败，也不开始或停止任何动画。
    FlyoutReadiness inspect() const noexcept {
        try {
            if (!valid())return FlyoutReadiness::InvalidHost;
            if (controller)return FlyoutReadiness::InUse;
            if (!contrastAllowed())return FlyoutReadiness::Contrast;
            FlyoutTargets match;
            return match.inspect(rootElement(),kind);
        } catch (...) { return FlyoutReadiness::Error; }
    }
    // 监听本次效果批次，避免把提交完成误当成画刷就绪；只唤醒接收窗口。
    void watch(HWND receiver,comp::CompositionCommitBatch const& batch) noexcept {
        unwatch();
        try {
            completed=batch.Completed([receiver](auto const&,auto const&) noexcept {
                if (owns(receiver))PostMessageW(receiver,committed,0,0);
            });
            submission=batch;
        } catch (...) { /* 保留控制端重试。 */ }
    }
    void finish(HWND receiver) {
        if (!submission || !keepHidden || kind!=FlyoutKind::Start || !effect.pending())return;
        if (!valid() || !alive() || !contrastAllowed()) { release(receiver); return; }
        // 已排队的旧消息不代表当前批次完成。核实每个画刷，不延长失联保护。
        if (!effect.startReady())return;
        unwatch();
        const auto root=rootElement();
        if (!effect.waitingForStart(root) || !effect.apply(root,kind,4,nullptr,true))release(receiver);
    }
    LRESULT apply(HWND receiver,HWND sender,UINT_PTR value,UINT message) {
        if (controller && controller!=sender && alive())return 0;
        if (!value)return release(receiver,message==park && controller==sender && alive())?accepted:0;
        DWORD pid{};
        if (value>0xffffffffffULL || !FlyoutStyle(value).valid() || !valid() || (message!=stage && !IsWindowVisible(host)) ||
            !GetWindowThreadProcessId(sender,&pid) || pid==GetCurrentProcessId())return 0;
        if (!contrastAllowed()) { release(receiver); return static_cast<LRESULT>(FlyoutReadiness::Contrast); }
        const auto root=rootElement();
        if (!root || (!controller && !SetTimer(receiver,watchdog,500,nullptr))) {
            release(receiver);
            return static_cast<LRESULT>(root?FlyoutReadiness::Error:FlyoutReadiness::NoRoot);
        }
        controller=sender;
        owner=pid;
        keepHidden=message==shared || message==stage;
        refreshed=GetTickCount64();
        auto saved=std::move(cache);
        comp::CompositionCommitBatch batch{nullptr};
        if (effect.apply(root,kind,value,&saved,message==stage,&batch)) {
            if (batch)watch(receiver,batch);
            else if (!keepHidden || value!=4 || !effect.pending())unwatch();
            return effect.pending()?preparing:accepted;
        }
        auto reason=effect.reason();
        release(receiver);
        return static_cast<LRESULT>(reason);
    }
    static LRESULT CALLBACK dispatch(HWND receiver,UINT msg,WPARAM wp,LPARAM lp) noexcept {
        auto self=reinterpret_cast<FlyoutHost*>(GetWindowLongPtrW(receiver,GWLP_USERDATA));
        if (self && msg==WM_NCDESTROY) {
            SetWindowLongPtrW(receiver,GWLP_USERDATA,0);
            self->unwatch();
            delete self;
            --winrt::get_module_lock();
        } else if (self && (msg==request || msg==park || msg==shared || msg==stage || msg==committed ||
                            msg==readiness || (msg==WM_TIMER && wp==watchdog) || msg==WM_CLOSE)) {
            if (self->updating)return 0;
            if (msg==WM_CLOSE)return DefWindowProcW(receiver,msg,wp,lp);
            struct Scope {bool& flag; ~Scope(){flag=false;}} scope{self->updating};
            self->updating=true;
            if (msg==readiness)return (wp || lp)?0:static_cast<LRESULT>(self->inspect());
            if (msg==committed) {
                if (!wp && !lp) {
                    try { self->finish(receiver); }
                    catch (...) { self->release(receiver); }
                }
                return 0;
            }
            if (msg==WM_TIMER) {
                if (!self->valid() || !self->alive() || (!self->keepHidden && !IsWindowVisible(self->host)))
                    self->release(receiver);
                return 0;
            }
            if ((msg==park && lp) || ((msg==shared || msg==stage) && !lp))return 0;
            try { return self->apply(receiver,reinterpret_cast<HWND>(wp),static_cast<UINT_PTR>(lp),msg); }
            catch (...) { self->release(receiver); return 0; }
        }
        return DefWindowProcW(receiver,msg,wp,lp);
    }
    static HWND offer(HWND window,FlyoutKind which,HWND content,Source const& source,
                      xaml::FrameworkElement const& root) {
        if (!local(window,which))return nullptr;
        wchar_t title[32];
        swprintf_s(title,L"%llu",reinterpret_cast<UINT_PTR>(window));
        if (auto previous=FindWindowExW(HWND_MESSAGE,nullptr,channel,title)) {
            if (!owns(previous) || GetWindowThreadProcessId(previous,nullptr)!=GetCurrentThreadId())return nullptr;
            auto active=reinterpret_cast<FlyoutHost*>(GetWindowLongPtrW(previous,GWLP_USERDATA));
            if (!active || active->updating)return nullptr;
            if (active->island.get()==source && active->menu.get()==root)return previous;
            DestroyWindow(previous);
        }
        WNDCLASSW wc{};
        wc.hInstance=reinterpret_cast<HMODULE>(&__ImageBase);
        wc.lpszClassName=channel;
        wc.lpfnWndProc=dispatch;
        if (!RegisterClassW(&wc) && GetLastError()!=ERROR_CLASS_ALREADY_EXISTS)return nullptr;
        auto endpoint=std::make_unique<FlyoutHost>();
        endpoint->host=window;
        endpoint->bridge=content;
        endpoint->kind=which;
        if (source)endpoint->island=winrt::make_weak(source);
        if (root)endpoint->menu=winrt::make_weak(root);
        auto receiver=CreateWindowExW(0,channel,title,0,0,0,0,0,HWND_MESSAGE,nullptr,wc.hInstance,nullptr);
        if (!receiver)return nullptr;
        ++winrt::get_module_lock();
        SetWindowLongPtrW(receiver,GWLP_USERDATA,reinterpret_cast<LONG_PTR>(endpoint.release()));
        return receiver;
    }
public:
    static bool owns(HWND receiver) noexcept {
        DWORD pid{};
        return GetWindowThreadProcessId(receiver,&pid) && pid==GetCurrentProcessId() &&
            GetClassLongPtrW(receiver,GCLP_WNDPROC)==reinterpret_cast<ULONG_PTR>(dispatch);
    }
    static HWND offerOverflow(Source const& source) {
        auto native=source.try_as<IDesktopWindowXamlSourceNative>();
        HWND content{};
        if (!native || FAILED(native->get_WindowHandle(&content)) ||
            GetWindowThreadProcessId(content,nullptr)!=GetCurrentThreadId())return nullptr;
        auto host=GetAncestor(content,GA_ROOT);
#ifdef CLEARBAR_FIXTURE
        if (local(host,FlyoutKind::Start))return offer(host,FlyoutKind::Start,content,source,nullptr);
#endif
        return offer(host,FlyoutKind::Overflow,content,source,nullptr);
    }
    static HWND offerMenu(xaml::FrameworkElement const& item) {
        if (!item || !localStartHost())return nullptr;
        auto root=item;
        if (item.Name()==L"AcrylicBorder" && item.try_as<Border>()) {
            root=media::VisualTreeHelper::GetParent(item).try_as<xaml::FrameworkElement>();
            if (!FlyoutTargets::docked(root) || item.XamlRoot()!=root.XamlRoot())return nullptr;
        } else if (item.Name()!=L"MainMenu")return nullptr;
        auto core=winrt::Windows::UI::Core::CoreWindow::GetForCurrentThread();
        if (!core)return nullptr;
        HWND host{};
        auto native=core.try_as<ICoreWindowInterop>();
        if (!native || FAILED(native->get_WindowHandle(&host)))return nullptr;
        return offer(host,FlyoutKind::Start,nullptr,nullptr,root);
    }
};
}
