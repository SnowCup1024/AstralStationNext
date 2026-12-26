using Microsoft.UI.Xaml;
using Microsoft.Win32;
using System.ComponentModel;
using static AstralStation.Next.TrayNative;

namespace AstralStation.Next;

internal sealed class Desktop : IDisposable
{
    private readonly Window window;
    private readonly nint hwnd;
    private readonly Subclass callback;
    private readonly RegisteredWaitHandle activation;
    private readonly uint taskbar = RegisterWindowMessage("TaskbarCreated");
    private const uint Notify = 0x8000 + 67;
    private TrayIcon icon;
    private bool exiting;
    public LaunchController? Schedule { get; set; }
    public bool HasTray { get; private set; }
    public Preferences Settings { get; private set; } = new();
    public string? Error { get; private set; }

    public Desktop(Window window)
    {
        this.window = window;
        hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
        callback = Handle;
        var dispatcher = window.DispatcherQueue;
        activation = ThreadPool.RegisterWaitForSingleObject(Program.Activation,
            (_, _) => dispatcher.TryEnqueue(Restore), null, Timeout.Infinite, false);
        icon = new TrayIcon { Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<TrayIcon>(), Window = hwnd, Id = 1,
            Flags = 7, Message = Notify, Icon = ExtractIcon(0, Environment.ProcessPath!, 0), Tip = "星间驿站 Next" };
        window.AppWindow.Closing += (_, args) =>
        {
            if (exiting || !HasTray || !Settings.CloseToTray) return;
            args.Cancel = true;
            window.AppWindow.Hide();
        };
        try
        {
            if (!SetWindowSubclass(hwnd, callback, 1, 0)) throw new Win32Exception();
            Settings = Preferences.Read();
            SetTray(Settings.Tray);
            if (Settings.Login || Settings.Monitor) Login(Settings);
            if (Settings.Monitor) MonitorWorker.Apply(true);
        }
        catch (Exception ex) { Error = ex.Message; Journal.Error("桌面", "初始化失败", ex); }
    }

    public void Save(Preferences next)
    {
        var old = Settings;
        try
        {
            SetTray(next.Tray);
            Login(next);
            next.Save();
            if (next.Monitor || old.Monitor) MonitorWorker.Apply(next.Monitor, next.Monitor && !old.Monitor);
            Settings = next;
            Journal.Info("设置", $"监测 {next.Monitor}，独立监测项 {next.Extra.Length}，登录 {next.Login}，托盘 {next.Tray}，关闭收起 {next.CloseToTray}，自动退出 {next.AutoExit}");
            Error = null;
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            Journal.Error("设置", "变更失败", ex);
            try { old.Save(); Login(old); SetTray(old.Tray); MonitorWorker.Apply(old.Monitor); }
            catch (Exception rollback) { Error += "，" + rollback.Message; Journal.Error("设置", "撤销失败", rollback); }
        }
    }

    private static void Login(Preferences settings)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        void Register(string name, bool enabled, string argument)
        {
            if (enabled) key.SetValue(name, $"\"{Environment.ProcessPath}\" {argument}");
            else key.DeleteValue(name, false);
            string? expected = enabled ? $"\"{Environment.ProcessPath}\" {argument}" : null;
            if (!string.Equals(key.GetValue(name) as string, expected, StringComparison.OrdinalIgnoreCase))
                throw new IOException("登录启动登记校验失败");
        }
        Register("AstralStation.Next", settings.Login, "--login");
        Register("AstralStation.Next.Monitor", settings.Monitor, "--monitor");
    }

    private void SetTray(bool enabled)
    {
        if (enabled == HasTray) return;
        if (!Shell_NotifyIconW(enabled ? 0u : 2u, ref icon) && enabled)
            throw new InvalidOperationException("托盘不可用");
        HasTray = enabled;
    }

    public void Restore()
    {
        if (exiting) return;
        window.AppWindow.Show();
        if (IsIconic(hwnd)) ShowWindow(hwnd, 9);
        window.Activate();
        SetForegroundWindow(hwnd);
    }

    public void Exit()
    {
        exiting = true;
        window.Close();
    }

    private nint Handle(nint h, uint message, nuint w, nint l, nuint id, nuint data)
    {
        try
        {
            if (message == taskbar && Settings.Tray)
            {
                HasTray = false;
                SetTray(true);
            }
            if (message == 5 && w == 1 && HasTray)
                window.DispatcherQueue.TryEnqueue(() => { if (HasTray && IsIconic(h)) window.AppWindow.Hide(); });
            if (message == Notify)
            {
                if (l == 0x202) window.DispatcherQueue.TryEnqueue(Restore);
                if (l == 0x205) Popup();
                return 0;
            }
        }
        catch (Exception ex) { Error = ex.Message; Journal.Error("托盘", "窗口消息处理失败", ex); window.DispatcherQueue.TryEnqueue(Restore); }
        return DefSubclassProc(h, message, w, l);
    }

    private void Popup()
    {
        var menu = CreatePopupMenu();
        if (menu == 0) return;
        try
        {
            AppendMenu(menu, 0, 1, "打开星间驿站 Next");
            AppendMenu(menu, 0, 3, Schedule?.Paused == true ? "继续启动安排" : "暂停启动安排");
            AppendMenu(menu, 0, 2, "退出");
            GetCursorPos(out var point);
            SetForegroundWindow(hwnd);
            int selected = TrackPopupMenu(menu, 0x102, point.X, point.Y, 0, hwnd, 0);
            if (selected == 1) window.DispatcherQueue.TryEnqueue(Restore);
            if (selected == 3) window.DispatcherQueue.TryEnqueue(() => Schedule?.Pause());
            if (selected == 2) window.DispatcherQueue.TryEnqueue(Exit);
        }
        finally { DestroyMenu(menu); }
    }

    public void Dispose()
    {
        exiting = true;
        activation.Unregister(null);
        SetTray(false);
        if (icon.Icon > 1) DestroyIcon(icon.Icon);
        RemoveWindowSubclass(hwnd, callback, 1);
    }
}
