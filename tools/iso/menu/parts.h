// The PC's parts, read live for the corner panel. Reads only: registry, SMBIOS and disk properties.
#pragma once
#include <windows.h>
#include <winioctl.h>
#include <mutex>
#include <string>
#include <vector>
#pragma comment(lib, "advapi32.lib")

struct Part { int kind; std::wstring name, value; float bar; };   // kind: 0 cpu, 1 ram, 2 gpu, 3 disk, 4 battery

namespace parts
{
inline std::mutex gate;
inline std::vector<Part> now;
inline bool laptop;

inline std::wstring Trim(std::wstring s)
{
    std::wstring o; for (wchar_t c : s) if (c != L' ' || (!o.empty() && o.back() != L' ')) o += c;
    while (!o.empty() && o.back() == L' ') o.pop_back();
    return o;
}

inline std::wstring Reg(HKEY root, const std::wstring& path, const wchar_t* name)   // REG_SZ or the raw REG_MULTI_SZ
{
    wchar_t b[2048]; DWORD n = sizeof b - 4;
    if (RegGetValueW(root, path.c_str(), name, RRF_RT_REG_SZ | RRF_RT_REG_MULTI_SZ, nullptr, b, &n) != ERROR_SUCCESS) return L"";
    return std::wstring(b, n / 2);
}

inline std::vector<std::wstring> Keys(HKEY root, const std::wstring& path)
{
    std::vector<std::wstring> r; HKEY k;
    if (RegOpenKeyExW(root, path.c_str(), 0, KEY_READ, &k) != ERROR_SUCCESS) return r;
    wchar_t b[256]; DWORD n = 256;
    for (DWORD i = 0; RegEnumKeyExW(k, i, b, &n, nullptr, nullptr, nullptr, nullptr) == ERROR_SUCCESS; i++, n = 256) r.push_back(b);
    RegCloseKey(k); return r;
}

// The boot environment has no graphics drivers, so only the maker is known (from the PCI id).
inline std::wstring Graphics()
{
    bool nv = false, amd = false, intel = false;
    const std::wstring pci = L"SYSTEM\\CurrentControlSet\\Enum\\PCI";
    for (auto& d : Keys(HKEY_LOCAL_MACHINE, pci)) for (auto& i : Keys(HKEY_LOCAL_MACHINE, pci + L"\\" + d))
        if (Reg(HKEY_LOCAL_MACHINE, pci + L"\\" + d + L"\\" + i, L"CompatibleIDs").find(L"CC_03") != std::wstring::npos)
        { nv |= d.find(L"VEN_10DE") == 0; amd |= d.find(L"VEN_1002") == 0; intel |= d.find(L"VEN_8086") == 0; }
    std::wstring r; for (auto& p : { std::pair<bool, const wchar_t*>{ nv, L"NVIDIA" }, { amd, L"AMD Radeon" }, { intel, L"Intel" } }) if (p.first) r += (r.empty() ? L"" : L" + ") + std::wstring(p.second);
    return r;
}

// SMBIOS type 3: the kind of case the maker declared.
inline bool PortableCase()
{
    const DWORD n = GetSystemFirmwareTable('RSMB', 0, nullptr, 0); if (n < 8) return false;
    std::vector<BYTE> b(n); if (GetSystemFirmwareTable('RSMB', 0, b.data(), n) != n) return false;
    for (size_t i = 8; i + 4 <= n;)
    {
        const BYTE type = b[i], len = b[i + 1]; if (len < 4) break;
        if (type == 3 && len > 5 && i + 5 < n) { const int c = b[i + 5] & 0x7f; return (c >= 8 && c <= 11) || c == 14 || (c >= 30 && c <= 32); }
        i += len; while (i + 1 < n && (b[i] || b[i + 1])) i++; i += 2;   // the strings end with two zeros
    }
    return false;
}

inline std::wstring Size(ULONGLONG bytes) { const ULONGLONG gb = bytes / 1000000000ull; return gb >= 1000 ? std::to_wstring(gb / 1000) + L"." + std::to_wstring(gb % 1000 / 100) + L" TB" : std::to_wstring(gb) + L" GB"; }

inline LONGLONG written[16]; inline ULONGLONG writtenAt[16];

inline bool Disk(int i, Part& p)
{
    HANDLE h = CreateFileW((L"\\\\.\\PhysicalDrive" + std::to_wstring(i)).c_str(), 0, FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, OPEN_EXISTING, 0, nullptr);
    if (h == INVALID_HANDLE_VALUE) return false;
    DWORD got; BYTE b[1024] = {}; std::string name; int bus = 0;
    STORAGE_PROPERTY_QUERY q = {}; q.PropertyId = StorageDeviceProperty;
    if (DeviceIoControl(h, IOCTL_STORAGE_QUERY_PROPERTY, &q, sizeof q, b, sizeof b - 1, &got, nullptr))
    { auto* d = (STORAGE_DEVICE_DESCRIPTOR*)b; bus = d->BusType; if (d->ProductIdOffset && d->ProductIdOffset < sizeof b) name = (char*)b + d->ProductIdOffset; }
    DEVICE_SEEK_PENALTY_DESCRIPTOR sp = {}; q.PropertyId = StorageDeviceSeekPenaltyProperty;
    const bool known = DeviceIoControl(h, IOCTL_STORAGE_QUERY_PROPERTY, &q, sizeof q, &sp, sizeof sp, &got, nullptr) != 0;
    BYTE g[512]; ULONGLONG bytes = 0;
    if (DeviceIoControl(h, IOCTL_DISK_GET_DRIVE_GEOMETRY_EX, nullptr, 0, g, sizeof g, &got, nullptr)) bytes = ((DISK_GEOMETRY_EX*)g)->DiskSize.QuadPart;
    double rate = 0; DISK_PERFORMANCE dp = {};
    if (DeviceIoControl(h, IOCTL_DISK_PERFORMANCE, nullptr, 0, &dp, sizeof dp, &got, nullptr))
    {
        const ULONGLONG t = GetTickCount64();
        if (writtenAt[i] && t > writtenAt[i]) rate = (dp.BytesWritten.QuadPart - written[i]) / 1000.0 / (t - writtenAt[i]);
        written[i] = dp.BytesWritten.QuadPart; writtenAt[i] = t;
    }
    CloseHandle(h);
    if (!bytes) return false;   // empty card reader
    const wchar_t* kind = bus == BusTypeUsb ? L"USB" : bus == BusTypeNvme ? L"NVMe" : bus == BusTypeSd ? L"SD" : bus == BusTypeMmc ? L"eMMC" : !known ? L"" : sp.IncursSeekPenalty ? L"HDD" : L"SSD";
    p = { 3, Trim(std::wstring(kind) + L" " + Size(bytes) + L" " + std::wstring(name.begin(), name.end())), rate >= 1 ? std::to_wstring((int)rate) + L" MB/s" : L"", (float)min(1.0, rate / 300) };
    return true;
}

inline void Sample()
{
    static const std::wstring cpu = Trim(Reg(HKEY_LOCAL_MACHINE, L"HARDWARE\\DESCRIPTION\\System\\CentralProcessor\\0", L"ProcessorNameString").c_str()), gpu = Graphics();
    static ULONGLONG idle0, all0;
    std::vector<Part> v;
    FILETIME fi, fk, fu; GetSystemTimes(&fi, &fk, &fu);
    auto u = [](FILETIME f) { return ((ULONGLONG)f.dwHighDateTime << 32) | f.dwLowDateTime; };
    const ULONGLONG idle = u(fi), all = u(fk) + u(fu);
    const float use = all0 && all > all0 ? max(0.f, 1 - (float)(idle - idle0) / (all - all0)) : 0; idle0 = idle; all0 = all;
    v.push_back({ 0, cpu, std::to_wstring((int)(use * 100 + 0.5f)) + L" %", use });
    MEMORYSTATUSEX m = { sizeof m }; GlobalMemoryStatusEx(&m); ULONGLONG kb = 0; GetPhysicallyInstalledSystemMemory(&kb);
    v.push_back({ 1, std::to_wstring((kb ? kb * 1024 + (1ull << 29) : m.ullTotalPhys + (1ull << 29)) >> 30) + L" GB", std::to_wstring(m.dwMemoryLoad) + L" %", m.dwMemoryLoad / 100.f });
    if (!gpu.empty()) v.push_back({ 2, gpu, L"", 0 });
    int disks = 0; Part d; for (int i = 0; i < 16 && disks < 3; i++) if (Disk(i, d)) { v.push_back(d); disks++; }
    SYSTEM_POWER_STATUS s; const bool battery = GetSystemPowerStatus(&s) && !(s.BatteryFlag & 128) && s.BatteryLifePercent <= 100;
    if (battery) v.push_back({ 4, L"", std::to_wstring(s.BatteryLifePercent) + L" %", s.BatteryLifePercent / 100.f });
    static const bool portable = PortableCase();
    std::lock_guard<std::mutex> l(gate); now = v; laptop = battery || portable;
}

inline DWORD WINAPI Loop(void*) { for (;;) { Sample(); Sleep(1000); } }
inline std::vector<Part> Get() { std::lock_guard<std::mutex> l(gate); return now; }
}
