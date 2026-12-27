#define UNICODE
#define _UNICODE
#include <windows.h>
#include <shobjidl.h>
#include <shlwapi.h>
#include <string>
#include <vector>
#include <algorithm>
#include <atomic>

// {8F4B9A21-3C1E-4D7A-9B02-77A1C3E5F901}
static const GUID CLSID_UniZipRootCommand =
{ 0x8f4b9a21, 0x3c1e, 0x4d7a, { 0x9b, 0x02, 0x77, 0xa1, 0xc3, 0xe5, 0xf9, 0x01 } };

static HMODULE g_hModule = nullptr;
static std::atomic<long> g_dllRefCount(0);

static std::wstring GetModuleDirectory() {
    wchar_t path[MAX_PATH] = {};
    GetModuleFileNameW(g_hModule, path, MAX_PATH);
    PathRemoveFileSpecW(path);
    return path;
}

static std::wstring GetUniZipExePath() {
    std::wstring dir = GetModuleDirectory();
    std::wstring exe = dir + L"\\UniZip.App.exe";
    if (GetFileAttributesW(exe.c_str()) != INVALID_FILE_ATTRIBUTES) return exe;
    return dir + L"\\..\\UniZip.App.exe";
}

static std::wstring GetUniZipIconPath() {
    std::wstring dir = GetModuleDirectory();
    std::wstring ico = dir + L"\\Assets\\UniZip.ico";
    if (GetFileAttributesW(ico.c_str()) != INVALID_FILE_ATTRIBUTES) return ico;
    return GetUniZipExePath();
}

static HRESULT DupCoTaskStr(const std::wstring& s, LPWSTR* out) {
    if (!out) return E_POINTER;
    size_t bytes = (s.size() + 1) * sizeof(wchar_t);
    LPWSTR buf = static_cast<LPWSTR>(CoTaskMemAlloc(bytes));
    if (!buf) return E_OUTOFMEMORY;
    memcpy(buf, s.c_str(), bytes);
    *out = buf;
    return S_OK;
}

static std::vector<std::wstring> GetAllSelectedPaths(IShellItemArray* items) {
    std::vector<std::wstring> result;
    if (!items) return result;
    DWORD count = 0;
    if (FAILED(items->GetCount(&count)) || count == 0) return result;
    result.reserve(count);
    for (DWORD i = 0; i < count; ++i) {
        IShellItem* item = nullptr;
        if (SUCCEEDED(items->GetItemAt(i, &item)) && item) {
            PWSTR pszPath = nullptr;
            if (SUCCEEDED(item->GetDisplayName(SIGDN_FILESYSPATH, &pszPath)) && pszPath) {
                result.emplace_back(pszPath);
                CoTaskMemFree(pszPath);
            }
            item->Release();
        }
    }
    return result;
}

static std::wstring WriteTempListFile(const std::vector<std::wstring>& paths) {
    wchar_t tempDir[MAX_PATH] = {};
    if (GetTempPathW(MAX_PATH, tempDir) == 0) return L"";
    std::wstring listPath = std::wstring(tempDir) + L"unizip_sel_" +
        std::to_wstring(GetCurrentProcessId()) + L"_" +
        std::to_wstring(GetTickCount64()) + L".lst";

    HANDLE hFile = CreateFileW(listPath.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (hFile == INVALID_HANDLE_VALUE) return L"";

    for (const auto& p : paths) {
        int needed = WideCharToMultiByte(CP_UTF8, 0, p.c_str(), static_cast<int>(p.size()), nullptr, 0, nullptr, nullptr);
        if (needed > 0) {
            std::string utf8(needed, '\0');
            WideCharToMultiByte(CP_UTF8, 0, p.c_str(), static_cast<int>(p.size()), utf8.data(), needed, nullptr, nullptr);
            utf8.push_back('\n');
            DWORD written = 0;
            WriteFile(hFile, utf8.data(), static_cast<DWORD>(utf8.size()), &written, nullptr);
        }
    }
    CloseHandle(hFile);
    return listPath;
}

static std::wstring GetParentDirName(const std::wstring& path) {
    if (path.empty()) return L"Archive";
    wchar_t buf[MAX_PATH] = {};
    wcsncpy_s(buf, path.c_str(), MAX_PATH - 1);
    PathRemoveFileSpecW(buf);
    const wchar_t* name = PathFindFileNameW(buf);
    if (name && *name && wcscmp(name, L"\\") != 0) return name;
    return L"Archive";
}

static bool IsArchiveExtension(const std::wstring& path) {
    const wchar_t* ext = PathFindExtensionW(path.c_str());
    if (!ext || !*ext) return false;
    std::wstring lower(ext);
    std::transform(lower.begin(), lower.end(), lower.begin(), ::towlower);
    static const wchar_t* kExts[] = {
        L".7z", L".zip", L".rar", L".tar", L".gz", L".tgz",
        L".bz2", L".xz", L".iso", L".cab", L".wim", L".lzma", L".uzp"
    };
    for (const wchar_t* e : kExts) {
        if (lower == e) return true;
    }
    return false;
}

static std::wstring GetStemName(const std::wstring& path) {
    if (path.empty()) return L"Archive";
    std::wstring p = path;
    while (!p.empty() && (p.back() == L'\\' || p.back() == L'/')) p.pop_back();
    const wchar_t* file = PathFindFileNameW(p.c_str());
    std::wstring name = file ? file : L"Archive";
    DWORD attrs = GetFileAttributesW(p.c_str());
    if (attrs != INVALID_FILE_ATTRIBUTES && (attrs & FILE_ATTRIBUTE_DIRECTORY)) {
        return name;
    }
    size_t dot = name.find_last_of(L'.');
    if (dot != std::wstring::npos && dot > 0) return name.substr(0, dot);
    return name;
}

static void LaunchUniZip(const std::wstring& flag, const std::vector<std::wstring>& targetPaths) {
    if (targetPaths.empty()) return;
    std::wstring exe = GetUniZipExePath();
    std::wstring argTarget;
    if (targetPaths.size() == 1) {
        argTarget = L"\"" + targetPaths[0] + L"\"";
    } else {
        std::wstring listFile = WriteTempListFile(targetPaths);
        if (!listFile.empty()) {
            argTarget = L"\"@" + listFile + L"\"";
        } else {
            argTarget = L"\"" + targetPaths[0] + L"\"";
        }
    }

    std::wstring params;
    if (!flag.empty()) {
        params = flag + L" " + argTarget;
    } else {
        params = argTarget;
    }
    ShellExecuteW(nullptr, L"open", exe.c_str(), params.c_str(), nullptr, SW_SHOWNORMAL);
}

class UniZipSubCommand : public IExplorerCommand {
    std::atomic<long> _ref{ 1 };
    std::wstring _title;
    std::wstring _flag;
    std::vector<std::wstring> _fallbackPaths;
    bool _isSeparator;

public:
    UniZipSubCommand(std::wstring title, std::wstring flag, std::vector<std::wstring> fallbackPaths, bool isSeparator = false)
        : _title(std::move(title)), _flag(std::move(flag)), _fallbackPaths(std::move(fallbackPaths)), _isSeparator(isSeparator) {
        g_dllRefCount++;
    }
    virtual ~UniZipSubCommand() { g_dllRefCount--; }

    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IExplorerCommand) {
            *ppv = static_cast<IExplorerCommand*>(this);
            AddRef();
            return S_OK;
        }
        *ppv = nullptr;
        return E_NOINTERFACE;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++_ref; }
    ULONG STDMETHODCALLTYPE Release() override {
        long c = --_ref;
        if (c == 0) delete this;
        return c;
    }

    HRESULT STDMETHODCALLTYPE GetTitle(IShellItemArray*, LPWSTR* ppszName) override {
        if (_isSeparator) { *ppszName = nullptr; return S_OK; }
        return DupCoTaskStr(_title, ppszName);
    }
    HRESULT STDMETHODCALLTYPE GetIcon(IShellItemArray*, LPWSTR* ppszIcon) override {
        if (_isSeparator) { *ppszIcon = nullptr; return E_NOTIMPL; }
        return DupCoTaskStr(GetUniZipIconPath(), ppszIcon);
    }
    HRESULT STDMETHODCALLTYPE GetToolTip(IShellItemArray*, LPWSTR* ppszInfotip) override {
        *ppszInfotip = nullptr;
        return E_NOTIMPL;
    }
    HRESULT STDMETHODCALLTYPE GetCanonicalName(GUID* pguidCommandName) override {
        if (!pguidCommandName) return E_POINTER;
        *pguidCommandName = CLSID_UniZipRootCommand;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetState(IShellItemArray*, BOOL, EXPCMDSTATE* pCmdState) override {
        *pCmdState = ECS_ENABLED;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE Invoke(IShellItemArray* psiItemArray, IBindCtx*) override {
        if (_isSeparator) return S_OK;
        std::vector<std::wstring> paths = GetAllSelectedPaths(psiItemArray);
        if (paths.empty()) paths = _fallbackPaths;
        if (paths.empty()) return S_OK;
        if (_flag == L"--cwd") {
            std::wstring path = paths[0];
            DWORD attrs = GetFileAttributesW(path.c_str());
            if (attrs != INVALID_FILE_ATTRIBUTES && !(attrs & FILE_ATTRIBUTE_DIRECTORY)) {
                wchar_t dir[MAX_PATH] = {};
                wcsncpy_s(dir, path.c_str(), MAX_PATH - 1);
                PathRemoveFileSpecW(dir);
                path = dir;
            }
            LaunchUniZip(_flag, { path });
            return S_OK;
        }
        LaunchUniZip(_flag, paths);
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetFlags(EXPCMDFLAGS* pFlags) override {
        *pFlags = _isSeparator ? ECF_ISSEPARATOR : ECF_DEFAULT;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE EnumSubCommands(IEnumExplorerCommand** ppEnum) override {
        *ppEnum = nullptr;
        return E_NOTIMPL;
    }
};

class UniZipEnumCommands : public IEnumExplorerCommand {
    std::atomic<long> _ref{ 1 };
    std::vector<IExplorerCommand*> _cmds;
    size_t _idx{ 0 };

public:
    explicit UniZipEnumCommands(std::vector<IExplorerCommand*> cmds) : _cmds(std::move(cmds)) {
        g_dllRefCount++;
    }
    virtual ~UniZipEnumCommands() {
        for (auto* c : _cmds) c->Release();
        g_dllRefCount--;
    }

    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IEnumExplorerCommand) {
            *ppv = static_cast<IEnumExplorerCommand*>(this);
            AddRef();
            return S_OK;
        }
        *ppv = nullptr;
        return E_NOINTERFACE;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++_ref; }
    ULONG STDMETHODCALLTYPE Release() override {
        long c = --_ref;
        if (c == 0) delete this;
        return c;
    }

    HRESULT STDMETHODCALLTYPE Next(ULONG celt, IExplorerCommand** pUICommand, ULONG* pceltFetched) override {
        ULONG fetched = 0;
        while (fetched < celt && _idx < _cmds.size()) {
            pUICommand[fetched] = _cmds[_idx];
            pUICommand[fetched]->AddRef();
            _idx++;
            fetched++;
        }
        if (pceltFetched) *pceltFetched = fetched;
        return fetched == celt ? S_OK : S_FALSE;
    }
    HRESULT STDMETHODCALLTYPE Skip(ULONG celt) override {
        _idx = std::min(_idx + celt, _cmds.size());
        return _idx < _cmds.size() ? S_OK : S_FALSE;
    }
    HRESULT STDMETHODCALLTYPE Reset() override {
        _idx = 0;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE Clone(IEnumExplorerCommand** ppenum) override {
        *ppenum = nullptr;
        return E_NOTIMPL;
    }
};

class UniZipRootCommand : public IExplorerCommand {
    std::atomic<long> _ref{ 1 };
    std::vector<std::wstring> _lastPaths;

public:
    UniZipRootCommand() { g_dllRefCount++; }
    virtual ~UniZipRootCommand() { g_dllRefCount--; }

    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IExplorerCommand) {
            *ppv = static_cast<IExplorerCommand*>(this);
            AddRef();
            return S_OK;
        }
        *ppv = nullptr;
        return E_NOINTERFACE;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++_ref; }
    ULONG STDMETHODCALLTYPE Release() override {
        long c = --_ref;
        if (c == 0) delete this;
        return c;
    }

    HRESULT STDMETHODCALLTYPE GetTitle(IShellItemArray* psiItemArray, LPWSTR* ppszName) override {
        auto p = GetAllSelectedPaths(psiItemArray);
        if (!p.empty()) _lastPaths = std::move(p);
        return DupCoTaskStr(L"UniZip", ppszName);
    }
    HRESULT STDMETHODCALLTYPE GetIcon(IShellItemArray*, LPWSTR* ppszIcon) override {
        std::wstring ico = GetUniZipIconPath();
        return DupCoTaskStr(ico, ppszIcon);
    }
    HRESULT STDMETHODCALLTYPE GetToolTip(IShellItemArray*, LPWSTR* ppszInfotip) override {
        *ppszInfotip = nullptr;
        return E_NOTIMPL;
    }
    HRESULT STDMETHODCALLTYPE GetCanonicalName(GUID* pguidCommandName) override {
        if (!pguidCommandName) return E_POINTER;
        *pguidCommandName = CLSID_UniZipRootCommand;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE GetState(IShellItemArray* psiItemArray, BOOL, EXPCMDSTATE* pCmdState) override {
        auto p = GetAllSelectedPaths(psiItemArray);
        if (!p.empty()) _lastPaths = std::move(p);
        *pCmdState = ECS_ENABLED;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE Invoke(IShellItemArray*, IBindCtx*) override {
        return E_NOTIMPL;
    }
    HRESULT STDMETHODCALLTYPE GetFlags(EXPCMDFLAGS* pFlags) override {
        *pFlags = ECF_HASSUBCOMMANDS;
        return S_OK;
    }
    HRESULT STDMETHODCALLTYPE EnumSubCommands(IEnumExplorerCommand** ppEnum) override {
        std::vector<IExplorerCommand*> cmds;
        bool singleItem = _lastPaths.size() == 1;
        bool isArchive = singleItem && IsArchiveExtension(_lastPaths[0]);
        std::wstring stem = _lastPaths.empty()
            ? L"Archive"
            : (singleItem ? GetStemName(_lastPaths[0]) : GetParentDirName(_lastPaths[0]));

        if (isArchive) {
            cmds.push_back(new UniZipSubCommand(L"Open archive", L"", _lastPaths));
            cmds.push_back(new UniZipSubCommand(L"Test archive", L"--test", _lastPaths));
            cmds.push_back(new UniZipSubCommand(L"Extract files...", L"--extract", _lastPaths));
            cmds.push_back(new UniZipSubCommand(L"Extract Here", L"--extract-here", _lastPaths));
            cmds.push_back(new UniZipSubCommand(L"Extract Here (Smart)", L"--extract-smart", _lastPaths));
            cmds.push_back(new UniZipSubCommand(L"Extract to \"" + stem + L"\\\"", L"--extract-folder", _lastPaths));
            cmds.push_back(new UniZipSubCommand(L"", L"", _lastPaths, true));
        }

        cmds.push_back(new UniZipSubCommand(L"Add to archive...", L"--compress", _lastPaths));
        cmds.push_back(new UniZipSubCommand(L"Add to \"" + stem + L".7z\"", L"--quick-7z", _lastPaths));
        cmds.push_back(new UniZipSubCommand(L"Add to \"" + stem + L".zip\"", L"--quick-zip", _lastPaths));
        cmds.push_back(new UniZipSubCommand(L"Encrypt to .uzp...", L"--compress-uzp", _lastPaths));
        cmds.push_back(new UniZipSubCommand(L"Encrypt to EXE (PC-Binding)...", L"--encrypt-exe", _lastPaths));

        cmds.push_back(new UniZipSubCommand(L"", L"", _lastPaths, true));
        cmds.push_back(new UniZipSubCommand(L"CRC-32", L"--hash", _lastPaths));
        cmds.push_back(new UniZipSubCommand(L"CRC-64", L"--hash", _lastPaths));
        cmds.push_back(new UniZipSubCommand(L"SHA-1", L"--hash", _lastPaths));
        cmds.push_back(new UniZipSubCommand(L"SHA-256", L"--hash", _lastPaths));
        cmds.push_back(new UniZipSubCommand(L"*", L"--hash", _lastPaths));

        if (!isArchive) {
            cmds.push_back(new UniZipSubCommand(L"", L"", _lastPaths, true));
            cmds.push_back(new UniZipSubCommand(L"Open in UniZip", L"--cwd", _lastPaths));
        }

        *ppEnum = new UniZipEnumCommands(std::move(cmds));
        return S_OK;
    }
};

class UniZipClassFactory : public IClassFactory {
    std::atomic<long> _ref{ 1 };
public:
    UniZipClassFactory() { g_dllRefCount++; }
    virtual ~UniZipClassFactory() { g_dllRefCount--; }

    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IClassFactory) {
            *ppv = static_cast<IClassFactory*>(this);
            AddRef();
            return S_OK;
        }
        *ppv = nullptr;
        return E_NOINTERFACE;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return ++_ref; }
    ULONG STDMETHODCALLTYPE Release() override {
        long c = --_ref;
        if (c == 0) delete this;
        return c;
    }
    HRESULT STDMETHODCALLTYPE CreateInstance(IUnknown* pUnkOuter, REFIID riid, void** ppv) override {
        if (pUnkOuter) return CLASS_E_NOAGGREGATION;
        auto* cmd = new UniZipRootCommand();
        HRESULT hr = cmd->QueryInterface(riid, ppv);
        cmd->Release();
        return hr;
    }
    HRESULT STDMETHODCALLTYPE LockServer(BOOL fLock) override {
        if (fLock) g_dllRefCount++;
        else g_dllRefCount--;
        return S_OK;
    }
};

extern "C" BOOL WINAPI DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID) {
    if (fdwReason == DLL_PROCESS_ATTACH) {
        g_hModule = hinstDLL;
        DisableThreadLibraryCalls(hinstDLL);
    }
    return TRUE;
}

extern "C" HRESULT __stdcall DllGetClassObject(REFCLSID rclsid, REFIID riid, LPVOID* ppv) {
    if (rclsid != CLSID_UniZipRootCommand) return CLASS_E_CLASSNOTAVAILABLE;
    auto* factory = new UniZipClassFactory();
    HRESULT hr = factory->QueryInterface(riid, ppv);
    factory->Release();
    return hr;
}

extern "C" HRESULT __stdcall DllCanUnloadNow() {
    return g_dllRefCount == 0 ? S_OK : S_FALSE;
}
