#pragma once
// 初始化参数只接收一次性 128 位十六进制标识。宿主自己新建页文件映射，
// 拒用预创建对象。不打开外部文件、读取控制指令或在窗口回调中等待。
namespace clearbar {
struct Observation {
    HANDLE mapping{};
    ULONGLONG until{};
    LONG volatile* cells{};
    enum Field { magic, process, phase, result, candidates, resolved, local, offered, reused, removed, failures, error };
    enum Phase { Site=1, Queued, Advise, Subscribed, Cancelled, SiteError, AdviseError, Detached };
    ~Observation() noexcept {
        if (cells) UnmapViewOfFile(const_cast<LONG*>(cells));
        if (mapping) CloseHandle(mapping);
    }
    static bool valid(wchar_t const* value, unsigned length) noexcept {
        if (!value || length!=32) return false;
        for (unsigned i=0;i<length;++i)
            if (!(value[i]>=L'0' && value[i]<=L'9') && !(value[i]>=L'a' && value[i]<=L'f')) return false;
        return true;
    }
    void open(IXamlDiagnostics* api) noexcept {
        BSTR value{};
        HRESULT hr=api->GetInitializationData(&value);
        wchar_t name[64]{};
        if (SUCCEEDED(hr) && valid(value,SysStringLen(value))) swprintf_s(name,L"Local\\ClearBar.Ob1.%s",value);
        SysFreeString(value);
        if (!name[0]) return;
        HANDLE file=CreateFileMappingW(INVALID_HANDLE_VALUE,nullptr,PAGE_READWRITE,0,64,name);
        if (!file) return;
        if (GetLastError()==ERROR_ALREADY_EXISTS) { CloseHandle(file);return; }
        mapping=file;
        cells=static_cast<LONG*>(MapViewOfFile(mapping,FILE_MAP_WRITE,0,0,64));
        if (!cells) return;
        until=GetTickCount64()+15000;
        cells[process]=static_cast<LONG>(GetCurrentProcessId());
        state(Site);
        InterlockedExchange(cells+magic,0x43420101);
    }
    void state(Phase step,HRESULT hr=S_OK) noexcept {
        if (!cells || GetTickCount64()>=until) return;
        InterlockedOr(cells+12,1L<<step);
        InterlockedExchange64(reinterpret_cast<LONG64 volatile*>(cells+phase),
            static_cast<LONG64>((static_cast<ULONGLONG>(static_cast<DWORD>(hr))<<32)|step));
    }
    void add(Field field) noexcept {
        if (cells && GetTickCount64()<until && cells[field]<999999) InterlockedIncrement(cells+field);
    }
    void fail(HRESULT hr) noexcept {
        if (!cells || GetTickCount64()>=until) return;
        InterlockedCompareExchange(cells+error,hr,0);
        add(failures);
    }
};
}
