//
// PhoneBox Camera: registration.
//
//  - DllRegisterServer / DllUnregisterServer (regsvr32, admin, once): the COM class Windows' camera service creates.
//  - PhoneBoxCamera_Start / PhoneBoxCamera_Stop (the PhoneBox agent, no admin): registers "PhoneBox Camera" as a
//    software virtual camera for the current user, for as long as the agent runs (MFVirtualCameraLifetime_Session).
//
#include "pch.h"

extern HINSTANCE g_hInst;

namespace
{
    wil::com_ptr_nothrow<IMFVirtualCamera> g_camera;
    wil::srwlock g_lock;

    const std::wstring ClassKey()
    {
        return std::wstring(L"Software\\Classes\\CLSID\\") + VIRTUALCAMERAMEDIASOURCE_CLSID;
    }
}

STDAPI DllRegisterServer()
{
    wchar_t path[MAX_PATH]{};
    RETURN_LAST_ERROR_IF(GetModuleFileNameW(g_hInst, path, ARRAYSIZE(path)) == 0);
    const auto key = ClassKey();
    RETURN_IF_WIN32_ERROR(RegSetKeyValueW(HKEY_LOCAL_MACHINE, key.c_str(), nullptr, REG_SZ,
        VIRTUALCAMERAMEDIASOURCE_FRIENDLYNAME, static_cast<DWORD>((wcslen(VIRTUALCAMERAMEDIASOURCE_FRIENDLYNAME) + 1) * sizeof(wchar_t))));
    const auto inproc = key + L"\\InprocServer32";
    RETURN_IF_WIN32_ERROR(RegSetKeyValueW(HKEY_LOCAL_MACHINE, inproc.c_str(), nullptr, REG_SZ,
        path, static_cast<DWORD>((wcslen(path) + 1) * sizeof(wchar_t))));
    static const wchar_t both[] = L"Both";
    RETURN_IF_WIN32_ERROR(RegSetKeyValueW(HKEY_LOCAL_MACHINE, inproc.c_str(), L"ThreadingModel", REG_SZ, both, sizeof(both)));
    return S_OK;
}

STDAPI DllUnregisterServer()
{
    const auto key = ClassKey();
    const LSTATUS status = RegDeleteTreeW(HKEY_LOCAL_MACHINE, key.c_str());
    return status == ERROR_SUCCESS || status == ERROR_FILE_NOT_FOUND ? S_OK : HRESULT_FROM_WIN32(status);
}

// Registers and starts the virtual camera. The caller's thread must have COM initialized (MTA). S_OK when it was
// already running. The name is what apps list.
extern "C" HRESULT __stdcall PhoneBoxCamera_Start(LPCWSTR friendlyName)
{
    auto lock = g_lock.lock_exclusive();
    if (g_camera) return S_OK;
    wil::com_ptr_nothrow<IMFVirtualCamera> camera;
    RETURN_IF_FAILED(MFCreateVirtualCamera(
        MFVirtualCameraType_SoftwareCameraSource,
        MFVirtualCameraLifetime_Session,
        MFVirtualCameraAccess_CurrentUser,
        friendlyName && *friendlyName ? friendlyName : VIRTUALCAMERAMEDIASOURCE_FRIENDLYNAME,
        VIRTUALCAMERAMEDIASOURCE_CLSID,
        nullptr, 0,
        &camera));
    RETURN_IF_FAILED(camera->Start(nullptr));
    g_camera = std::move(camera);
    return S_OK;
}

// Removes the virtual camera again (it also goes away when the agent exits).
extern "C" HRESULT __stdcall PhoneBoxCamera_Stop()
{
    auto lock = g_lock.lock_exclusive();
    if (!g_camera) return S_FALSE;
    (void)g_camera->Remove();
    (void)g_camera->Shutdown();
    g_camera.reset();
    return S_OK;
}
