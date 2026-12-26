using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
namespace AstralStation.Next;

internal sealed partial class SteamLaunch
{
    private Receipt ReadReceipt()
    {
        var receipt = File.Exists(ReceiptPath) ? JsonSerializer.Deserialize<Receipt>(File.ReadAllText(ReceiptPath), Json) ?? throw new InvalidOperationException("配置备份损坏。") : new();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in receipt.Files)
        {
            bool allowed = item.Kind switch
            {
                "config" => item.Path.Equals(ConfigPath, StringComparison.OrdinalIgnoreCase),
                "acf" => Libraries.Any(l => item.Path.Equals(Under(l, "steamapps", $"appmanifest_{AppId}.acf"), StringComparison.OrdinalIgnoreCase)),
                "exe" => Libraries.Any(l => item.Path.StartsWith(Under(l, "steamapps", "common") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) && Path.GetFileName(item.Path).Equals("Endfield.exe", StringComparison.OrdinalIgnoreCase),
                _ => false
            };
            if (!allowed || !seen.Add(Path.GetFullPath(item.Path))) throw new InvalidOperationException("原始配置记录中的路径无效或重复，已拒绝修改：" + item.Path);
            NoLinks(item.Path);
        }
        return receipt;
    }
    private static byte[] Utf8(string text) => new UTF8Encoding(false).GetBytes(text);
    private static byte[]? ReadBytes(string path) => File.Exists(path) ? File.ReadAllBytes(path) : null;
    internal static bool Equal(byte[]? a, byte[]? b) => a is null ? b is null : b is not null && a.AsSpan().SequenceEqual(b);
    private static void SteamClosed()
    {
        foreach (string name in new[] { "steam", "steamwebhelper" })
        {
            var processes = Process.GetProcessesByName(name);
            bool running = processes.Length > 0;
            foreach (var process in processes) process.Dispose();
            if (running) throw new InvalidOperationException("请完全退出 Steam 后再应用配置，避免 Steam 覆盖改动。");
        }
    }
    public Plan Prepare(string action)
    {
        Require(action);
        NoLinks(Root);
        var receipt = ReadReceipt(); var changes = new List<Change>(); var details = new List<string>();
        void FileChange(string path, byte[] next, string kind, string label)
        {
            NoLinks(path);
            byte[]? before = ReadBytes(path);
            var owned = receipt.Files.SingleOrDefault(o => o.Path.Equals(path, StringComparison.OrdinalIgnoreCase));
            if (owned is not null && !Equal(before, Convert.FromBase64String(owned.Applied))) throw new InvalidOperationException("文件已被外部修改，已拒绝覆盖：" + path);
            if (owned is null && Equal(before,next)) return;
            if (owned is null) { owned = new() { Path = path, Kind = kind, Original = before is null ? null : Convert.ToBase64String(before) }; receipt.Files.Add(owned); }
            owned.Applied = Convert.ToBase64String(next);
            if (!Equal(before, next)) { changes.Add(new(path, before, next, label)); details.Add($"{label}\n{path}"); }
        }
        if (action is not ("exe" or "acf" or "runtime" or "all")) throw new InvalidOperationException("不支持的配置操作。");
        GuardInstallation();
        if (action is "exe" or "all")
        {
            if (Latest is null) throw new InvalidOperationException("请先获取最新数据，确认 Steam 的 EXE 目标路径。");
            FileChange(ExePath, [], "exe", "生成零字节 EXE");
        }
        if (action is "acf" or "all")
        {
            if (Latest is null || (action != "all" && (Draft is null || draftLibrary != Config.Library))) throw new InvalidOperationException("请先点击“获取最新数据并生成”。");
            FileChange(AcfPath, Utf8(GenerateAcf(Latest)), "acf", $"{(File.Exists(AcfPath) ? "更新" : "应用")} ACF，buildid → {Latest.Build}，SizeOnDisk → 0");
        }
        if (action is "acf" or "runtime" or "all")
        {
            SteamBridge.RequireIdle(); ValidatePaths();
            FileChange(ConfigPath, Utf8(JsonSerializer.Serialize(Config, Json)), "config", $"保存启动设置\n官方启动器：{Config.Launcher}\n国服目录：{Config.GameDirectory}\n启动参数：{Config.Arguments}\n退出等待：{Config.ExitGraceSeconds} 秒\n关闭本次新开的启动器：{(Config.CloseOwnedLauncher ? "开启" : "关闭")}");
        }
        changes.Add(new(ReceiptPath, ReadBytes(ReceiptPath), Utf8(JsonSerializer.Serialize(receipt, Json)), "保存原始配置备份"));
        return new(changes, string.Join("\n\n", details));
    }
    public void Apply(Plan plan)
    {
        if (plan.Changes.Any(c => c.Path.Equals(ConfigPath, StringComparison.OrdinalIgnoreCase))) SteamBridge.RequireIdle();
        if (plan.Changes.Any(c => c.Path.EndsWith(".vdf", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("禁止写入 Steam 账号配置；启动选项只能复制后手动填写。");
        if (plan.Changes.Any(c => c.Path.EndsWith(".acf", StringComparison.OrdinalIgnoreCase))) checkSteamClosed();
        using var mutex = new Mutex(false, @"Local\AstralStation.Next.SteamLaunch.Configure");
        bool acquired; try { acquired = mutex.WaitOne(0); } catch (AbandonedMutexException) { acquired = true; }
        if (!acquired) throw new InvalidOperationException("另一个配置操作正在进行。");
        var written = new List<Change>();
        try
        {
            foreach (var c in plan.Changes) { NoLinks(c.Path); if (!Equal(ReadBytes(c.Path), c.Before)) throw new InvalidOperationException("确认期间文件发生变化，请重新检查：" + c.Path); }
            foreach (var c in plan.Changes)
            {
                if (!Equal(ReadBytes(c.Path), c.Before)) throw new InvalidOperationException("写入前文件发生变化：" + c.Path);
                if (c.Before is null && c.After is { Length: 0 } && c.Path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(c.Path)!);
                    using var placeholder = new FileStream(c.Path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                }
                else Atomic(c.Path, c.After);
                written.Add(c);
            }
        }
        catch (Exception error)
        {
            var failures = new List<string>();
            foreach (var c in written.AsEnumerable().Reverse())
                try { if (!Equal(ReadBytes(c.Path), c.After)) throw new IOException("文件再次变化"); Atomic(c.Path, c.Before); } catch { failures.Add(c.Path); }
            throw new InvalidOperationException(error.Message + (failures.Count == 0 ? "\n未完成的变更已撤回。" : "\n以下文件需保留备份并手动恢复：\n" + string.Join("\n", failures)), error);
        }
        finally { mutex.ReleaseMutex(); }
    }
    private static void Atomic(string path, byte[]? bytes)
    {
        NoLinks(path);
        if (bytes is null) { if (File.Exists(path)) File.Delete(path); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllBytes(temp, bytes); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public bool Configured() => ConfigurationStatus().Ready;
    internal (bool Ready, string Message) ConfigurationStatus()
    {
        try
        {
            ValidatePaths(); _ = ReadReceipt();
            if (!File.Exists(ExePath) || !File.Exists(AcfPath) || !File.Exists(ConfigPath)) return (false, "请完成空 EXE、ACF 和启动配置。");
            var saved = JsonSerializer.Deserialize<Settings>(File.ReadAllText(ConfigPath), Json) ?? throw new InvalidDataException("启动配置为空。");
            static bool SamePath(string left, string right) => !string.IsNullOrWhiteSpace(left) && !string.IsNullOrWhiteSpace(right)
                && string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)), StringComparison.OrdinalIgnoreCase);
            if (!SamePath(saved.SteamPath, Config.SteamPath) || saved.Account != Config.Account || !SamePath(saved.Library, Config.Library)
                || !SamePath(saved.Launcher, Config.Launcher) || !SamePath(saved.GameDirectory, Config.GameDirectory) || !SamePath(saved.BridgeExecutable, Config.BridgeExecutable)
                || saved.Arguments != Config.Arguments || saved.ExitGraceSeconds != Config.ExitGraceSeconds || saved.WaitForGameSeconds != Config.WaitForGameSeconds || saved.CloseOwnedLauncher != Config.CloseOwnedLauncher)
                return (false, "启动配置有未应用的更改，请保存配置。");
            if (ReadAcf().Get("StateFlags") != "4") return (false, "Steam 安装清单尚未就绪。");
            if (CurrentOptions()?.Trim() != LaunchOptions) return (false, "尚未从 Steam 文件检测到当前启动命令，请在 Steam 中保存启动选项；文件保存后会自动重新检测。");
            return (true, "配置已就绪。");
        }
        catch (Exception ex) { return (false, ex.GetBaseException().Message); }
    }

    public Plan Undo()
    {
        SteamBridge.RequireIdle();
        var changes = new List<Change>();
        foreach (var item in ReadReceipt().Files)
        {
            var current = ReadBytes(item.Path);
            if (!Equal(current,Convert.FromBase64String(item.Applied)))
                throw new InvalidOperationException("文件已变化，无法撤销：" + item.Path);
            var original = item.Original == null ? null : Convert.FromBase64String(item.Original);
            if (item.Kind == "exe" && (current?.Length != 0 || original != null || !item.Path.Equals(ExePath,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("占位文件校验失败");
            changes.Add(new(item.Path,current,original,"恢复原始状态"));
        }
        if (changes.Count == 0) throw new InvalidOperationException("没有可撤销的配置");
        changes.Add(new(ReceiptPath,ReadBytes(ReceiptPath),null,"移除变更登记"));
        return new(changes,"撤销 Steam 配置");
    }
}
