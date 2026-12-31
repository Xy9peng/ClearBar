// 离线测试。只在本进程创建随机名称的 64 字节内存对象，不加载 XAML 或访问桌面。
#include <windows.h>
#include <objbase.h>
#include <oleauto.h>
#include <cstdio>
struct IXamlDiagnostics {
    wchar_t token[33]{};
    HRESULT GetInitializationData(BSTR* value) {
        *value=SysAllocString(token);
        return *value?S_OK:E_OUTOFMEMORY;
    }
};
#include "../../src/Native/Observation.h"
int main() {
    using T=clearbar::Observation;
    if (T::valid(nullptr,32) || T::valid(L"short",5) || T::valid(L"0123456789abcdef0123456789abcde/",32)) return 1;
    IXamlDiagnostics stub;
    GUID nonce{};
    if (FAILED(CoCreateGuid(&nonce))) return 2;
    auto bytes=reinterpret_cast<unsigned char const*>(&nonce);
    for (int i=0;i<16;++i) swprintf_s(stub.token+2*i,3,L"%02x",bytes[i]);
    T writer;
    writer.open(&stub);
    if (!writer.cells || writer.cells[0]!=0x43420101 || writer.cells[2]!=T::Site) return 3;
    T collision;
    collision.open(&stub);
    if (collision.cells || collision.mapping) return 4;
    writer.state(T::Queued);
    writer.state(T::Advise);
    writer.state(T::AdviseError,E_FAIL);
    writer.add(T::candidates);
    writer.fail(E_ACCESSDENIED);writer.fail(E_FAIL);
    wchar_t name[64]{};
    swprintf_s(name,L"Local\\ClearBar.Ob1.%s",stub.token);
    HANDLE reader=OpenFileMappingW(FILE_MAP_READ,FALSE,name);
    if (!reader) return 5;
    auto view=static_cast<LONG*>(MapViewOfFile(reader,FILE_MAP_READ,0,0,64));
    if (!view || view[2]!=7 || view[3]!=E_FAIL || view[4]!=1 || view[10]!=2 || view[11]!=E_ACCESSDENIED || view[12]!=142) return 6;
    writer.until=0;
    writer.add(T::candidates);writer.state(T::Subscribed);
    if (view[4]!=1 || view[2]!=7) return 7;
    UnmapViewOfFile(view);
    CloseHandle(reader);
    puts("OK invalid names, random mapping, collision refusal, read-only snapshot, async error, first HRESULT, expiry");
}
