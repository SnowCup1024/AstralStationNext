using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace AstralStation.Next;

internal record Observation(string Key, string Name, string File, TimeSpan Reset);
internal sealed record Snapshot(List<Observation> Found, HashSet<string> Uncertain);

internal static class ProcessScan
{
    [DllImport("kernel32.dll")]
    private static extern nint OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageNameW(nint handle, int flags, StringBuilder path, ref int capacity);
    [DllImport("kernel32.dll")]
    private static extern bool GetProcessTimes(nint handle, out long created, out long exit, out long kernel, out long user);

    public static Snapshot Read(IEnumerable<GameTask> tasks)
    {
        var rules = tasks.SelectMany(t => t.Processes.Select(name => (name, task: t)))
            .ToLookup(x => x.name, StringComparer.OrdinalIgnoreCase);
        var result = new Snapshot([], new(StringComparer.OrdinalIgnoreCase));
        if (rules.Count == 0) return result;
        using var self = Process.GetCurrentProcess();
        int session = self.SessionId;
        foreach (var key in rules)
        foreach (var process in Process.GetProcessesByName(key.Key))
        {
            using (process)
            {
                string? name = null;
                try
                {
                    name = process.ProcessName;
                    if (!name.Equals(key.Key,StringComparison.OrdinalIgnoreCase) || process.SessionId != session) continue;
                    var handle = OpenProcess(0x1000, false, process.Id);
                    if (handle == 0) { if (!process.HasExited) result.Uncertain.Add(name); continue; }
                    try
                    {
                        var text = new StringBuilder(32768);
                        int size = text.Capacity;
                        if (!QueryFullProcessImageNameW(handle, 0, text, ref size)
                            || !GetProcessTimes(handle, out long created, out long exited, out _, out _))
                        { result.Uncertain.Add(name); continue; }
                        if (exited != 0) continue;
                        var file = text.ToString();
                        if (!Path.GetFileNameWithoutExtension(file).Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                        var candidates = rules[name].Select(x => x.task)
                            .Where(t => !t.ProcessFiles.Any(f => Path.GetFileNameWithoutExtension(f).Equals(name,StringComparison.OrdinalIgnoreCase)) ||
                                t.ProcessFiles.Contains(file,StringComparer.OrdinalIgnoreCase));
                        var task = candidates.FirstOrDefault(t => t.ProcessFiles.Contains(file,StringComparer.OrdinalIgnoreCase))
                            ?? candidates.FirstOrDefault(t => t.File.Equals(file, StringComparison.OrdinalIgnoreCase))
                            ?? candidates.FirstOrDefault(t => !Path.GetFileName(t.File).Equals(name + ".exe", StringComparison.OrdinalIgnoreCase));
                        if (task is not null) result.Found.Add(new($"{process.Id}-{created}", task.Name, file, task.Reset));
                    }
                    finally { CloseHandle(handle); }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    if (name != null && rules.Contains(name)) result.Uncertain.Add(name);
                }
            }
        }
        return result;
    }
}
