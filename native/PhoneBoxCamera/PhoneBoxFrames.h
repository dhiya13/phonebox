//
// PhoneBox Camera: the frames the PhoneBox agent hands to the camera source.
//
// The source runs inside Windows' camera service (Frame Server, as LOCAL SERVICE), the agent in the user's session,
// so they meet in a global shared-memory section. The source creates it (only a service may create Global\ objects)
// with a DACL that lets interactive users write; the agent opens it while it exists, which is while an app uses the
// camera. Layout (little endian, 64-byte header, then one NV12 frame):
//
//   magic 'PBC1', version 1, width, height,
//   seq        even = stable, odd = the agent is writing (a reader retries or skips),
//   writtenAt  GetTickCount64() of the last complete frame (the agent's clock = the service's clock),
//   readers    streams running in the source right now,
//   requestedAt GetTickCount64() of the last picture an app asked for: while it is recent, an app watches the camera
//              (the agent's auto-start signal; it can't get stuck the way a count can).
//
#pragma once
#include <windows.h>
#include <sddl.h>
#include <cstdint>
#include <cstring>
#include <cstdio>
#include <cstdarg>

namespace phonebox
{
    constexpr wchar_t kFramesName[] = L"Global\\PhoneBoxCameraFrames";
    constexpr uint32_t kMagic = 0x31434250; // "PBC1"
    constexpr uint32_t kVersion = 1;
    constexpr uint32_t kWidth = 1280;
    constexpr uint32_t kHeight = 720;
    constexpr uint32_t kFrameBytes = kWidth * kHeight * 3 / 2;
    constexpr uint32_t kHeaderBytes = 64;
    constexpr uint32_t kMappingBytes = kHeaderBytes + kFrameBytes;
    constexpr ULONGLONG kFreshMs = 2000; // older frames are not shown: "no signal" instead

#pragma pack(push, 1)
    struct FrameHeader
    {
        uint32_t magic;
        uint32_t version;
        uint32_t width;
        uint32_t height;
        volatile LONG64 seq;
        volatile LONG64 writtenAt;
        volatile LONG readers;
        uint32_t pad;
        volatile LONG64 requestedAt; // offset 40
        uint8_t reserved[kHeaderBytes - 48];
    };
#pragma pack(pop)
    static_assert(sizeof(FrameHeader) == kHeaderBytes, "header is 64 bytes");

    // A short log for "the camera shows no picture": which process loaded the source, as whom, and whether the shared
    // memory opened (C:\ProgramData\PhoneBox\camera.log, kept under 256 KB).
    inline void Log(const wchar_t* fmt, ...)
    {
        wchar_t dir[MAX_PATH]{};
        if (!GetEnvironmentVariableW(L"ProgramData", dir, MAX_PATH)) wcscpy_s(dir, L"C:\\ProgramData");
        wcscat_s(dir, L"\\PhoneBox");
        CreateDirectoryW(dir, nullptr);
        wchar_t path[MAX_PATH]{};
        swprintf_s(path, L"%s\\camera.log", dir);
        wchar_t line[1024]{};
        SYSTEMTIME t; GetLocalTime(&t);
        wchar_t exe[MAX_PATH]{}; GetModuleFileNameW(nullptr, exe, MAX_PATH);
        const wchar_t* name = wcsrchr(exe, L'\\'); name = name ? name + 1 : exe;
        int n = swprintf_s(line, L"%02d:%02d:%02d.%03d pid %lu %s session %lu: ", t.wHour, t.wMinute, t.wSecond, t.wMilliseconds,
            GetCurrentProcessId(), name, [] { DWORD s = 0; ProcessIdToSessionId(GetCurrentProcessId(), &s); return s; }());
        va_list args; va_start(args, fmt);
        if (n > 0) vswprintf_s(line + n, ARRAYSIZE(line) - n - 2, fmt, args);
        va_end(args);
        wcscat_s(line, L"\r\n");
        char utf8[2048]{};
        const int bytes = WideCharToMultiByte(CP_UTF8, 0, line, -1, utf8, sizeof(utf8), nullptr, nullptr) - 1;
        HANDLE f = CreateFileW(path, FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
        if (f == INVALID_HANDLE_VALUE) return;
        LARGE_INTEGER size{};
        if (GetFileSizeEx(f, &size) && size.QuadPart > 256 * 1024) { SetFilePointer(f, 0, nullptr, FILE_BEGIN); SetEndOfFile(f); }
        DWORD written = 0;
        if (bytes > 0) WriteFile(f, utf8, static_cast<DWORD>(bytes), &written, nullptr);
        CloseHandle(f);
    }

    // The source's side: owns the section while the source is loaded.
    class FrameChannel
    {
    public:
        FrameChannel() = default;
        FrameChannel(const FrameChannel&) = delete;
        FrameChannel& operator=(const FrameChannel&) = delete;
        ~FrameChannel() { Close(); }

        bool Open()
        {
            if (m_header) return true;
            // SYSTEM, LOCAL SERVICE and administrators: all; interactive users (the agent): read and write
            PSECURITY_DESCRIPTOR sd = nullptr;
            if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(L"D:P(A;;GA;;;SY)(A;;GA;;;LS)(A;;GA;;;BA)(A;;GRGW;;;IU)S:(ML;;NW;;;LW)", SDDL_REVISION_1, &sd, nullptr))
                return false;
            SECURITY_ATTRIBUTES sa{ sizeof(sa), sd, FALSE };
            m_map = CreateFileMappingW(INVALID_HANDLE_VALUE, &sa, PAGE_READWRITE, 0, kMappingBytes, kFramesName);
            const DWORD error = GetLastError();
            LocalFree(sd);
            if (!m_map)
            {
                if (!m_failLogged) { Log(L"shared memory: CreateFileMapping failed, error %lu", error); m_failLogged = true; }
                return false;
            }
            const bool created = error != ERROR_ALREADY_EXISTS;
            m_header = static_cast<FrameHeader*>(MapViewOfFile(m_map, FILE_MAP_READ | FILE_MAP_WRITE, 0, 0, kMappingBytes));
            if (!m_header)
            {
                if (!m_failLogged) { Log(L"shared memory: MapViewOfFile failed, error %lu", GetLastError()); m_failLogged = true; }
                Close();
                return false;
            }
            Log(L"shared memory: %s", created ? L"created" : L"opened");
            if (created || m_header->magic != kMagic)
            {
                std::memset(m_header, 0, kHeaderBytes);
                m_header->width = kWidth;
                m_header->height = kHeight;
                m_header->version = kVersion;
                MemoryBarrier();
                m_header->magic = kMagic;
            }
            return true;
        }

        void Close()
        {
            if (m_header) { UnmapViewOfFile(m_header); m_header = nullptr; }
            if (m_map) { CloseHandle(m_map); m_map = nullptr; }
        }

        void AddReader() { const bool ok = Open(); if (ok) InterlockedIncrement(&m_header->readers); if (!ok) Log(L"stream started without shared memory"); }
        void RemoveReader() { if (m_header && InterlockedDecrement(&m_header->readers) < 0) InterlockedExchange(&m_header->readers, 0); }

        // Copies the latest complete frame into an NV12 buffer (Y rows, then UV rows, both with `pitch`).
        // Returns false when there is none, or it is stale: the caller shows "no signal".
        bool CopyLatest(BYTE* dst, LONG pitch)
        {
            if (!Open()) return false;
            InterlockedExchange64(&m_header->requestedAt, static_cast<LONG64>(GetTickCount64()));
            for (int attempt = 0; attempt < 3; attempt++)
            {
                const LONG64 before = m_header->seq;
                if (before == 0 || (before & 1)) { Sleep(1); continue; }
                if (GetTickCount64() - static_cast<ULONGLONG>(m_header->writtenAt) > kFreshMs) return false;
                const BYTE* src = reinterpret_cast<const BYTE*>(m_header) + kHeaderBytes;
                for (uint32_t y = 0; y < kHeight * 3 / 2; y++)
                    std::memcpy(dst + static_cast<size_t>(y) * pitch, src + static_cast<size_t>(y) * kWidth, kWidth);
                MemoryBarrier();
                if (m_header->seq == before) return true; // not overwritten while copying
            }
            return false;
        }

        // "No signal": dark grey picture.
        static void FillNoSignal(BYTE* dst, LONG pitch)
        {
            for (uint32_t y = 0; y < kHeight; y++) std::memset(dst + static_cast<size_t>(y) * pitch, 28, kWidth);
            for (uint32_t y = kHeight; y < kHeight * 3 / 2; y++) std::memset(dst + static_cast<size_t>(y) * pitch, 128, kWidth);
        }

    private:
        HANDLE m_map = nullptr;
        FrameHeader* m_header = nullptr;
        bool m_failLogged = false;
    };
}
