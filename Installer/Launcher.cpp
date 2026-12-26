#include <windows.h>
#include <string>

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR arguments, int)
{
    wchar_t path[32768];
    DWORD length = GetModuleFileNameW(nullptr, path, ARRAYSIZE(path));
    if (!length || length >= ARRAYSIZE(path)) return 1;
    std::wstring directory(path, length);
    directory.resize(directory.rfind(L'\\') + 1);
    directory += L"Runtime";
    const auto executable = directory + L"\\AstralStation.Next.exe";
    auto command = L"\"" + executable + L"\" " + arguments;
    STARTUPINFOW startup{};
    startup.cb = sizeof(startup);
    PROCESS_INFORMATION process{};
    if (!CreateProcessW(executable.c_str(), command.data(), nullptr, nullptr, FALSE,
                        0, nullptr, directory.c_str(), &startup, &process))
    {
        const DWORD error = GetLastError();
        const auto message = L"无法启动程序，请使用同版本安装包修复。\n错误码 " + std::to_wstring(error);
        MessageBoxW(nullptr, message.c_str(), L"星间驿站 Next", MB_ICONERROR);
        return 1;
    }
    CloseHandle(process.hThread);
    CloseHandle(process.hProcess);
    return 0;
}
