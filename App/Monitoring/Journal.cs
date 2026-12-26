using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AstralStation.Next;

internal record LogEntry(DateTimeOffset Time, string Level, string Component, string Version,
    string Area, string Event, string? Detail)
{
    public Microsoft.UI.Xaml.Visibility DetailVisibility => string.IsNullOrWhiteSpace(Detail)
        ? Microsoft.UI.Xaml.Visibility.Collapsed : Microsoft.UI.Xaml.Visibility.Visible;
    public string Clock => Time.ToString("HH:mm:ss");
    public string Category => $"{Component}（{Area}）";
    public string Text => $"{Time:HH:mm:ss}   {Level}   {Category}   {Event}   {Detail}".TrimEnd();
}

internal static class Journal
{
    private const long MaxBytes = 2 * 1024 * 1024;
    private static readonly object Gate = new();
    private static readonly string Folder = Path.Combine(LocalData.Root, "Logs");
    private static readonly bool Worker = Environment.GetCommandLineArgs().Skip(1).Contains("--monitor");
    private static readonly string Version = "Alpha" + typeof(Journal).Assembly.GetName().Version!.Build;
    private static readonly Regex Pattern = new(@"^(app|monitor)-(\d{4}-\d{2}-\d{2})-(\d+)\.jsonl$");
    private static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static DateOnly day;
    private static int index;
    private static string? lastFailure;
    private static DateTimeOffset lastReported;
    internal static bool Unavailable { get; private set; }

    public static void Info(string area, string message) => Write("信息", area, message, null);
    public static void Warn(string area, string message) => Write("警告", area, message, null);
    public static void Error(string area, string message, Exception exception)
    {
        // Avoid exception messages, command lines and source paths in diagnostic files.
        var cause = exception.GetBaseException();
        string frames = string.Join(" > ", new System.Diagnostics.StackTrace(cause, false).GetFrames()
            .Select(frame => frame.GetMethod()).Where(m => m?.DeclaringType?.Namespace == typeof(Journal).Namespace)
            .Take(5).Select(m => $"{m!.DeclaringType!.Name}.{m.Name}"));
        if (cause.GetType().Name == "XamlParseException")
        {
            var property = Regex.Match(cause.Message, @"\bMicrosoft\.UI\.Xaml\.[A-Za-z0-9_.]{1,150}\b");
            if (property.Success) message += "（" + property.Value + "）";
        }
        Write("错误", area, message, $"{cause.GetType().Name} 0x{cause.HResult:X8} {frames}");
    }

    private static void Write(string level, string area, string message, string? detail)
    {
        lock (Gate)
        try
        {
            var now = DateTimeOffset.Now;
            if (level != "信息")
            {
                string signature = area + message + detail;
                if (lastFailure == signature && now - lastReported < TimeSpan.FromMinutes(1)) return;
                lastFailure = signature;
                lastReported = now;
            }
            var today = DateOnly.FromDateTime(now.Date);
            if (day != today)
            {
                Directory.CreateDirectory(Folder);
                index = 0;
                foreach (var file in Directory.EnumerateFiles(Folder, "*.jsonl"))
                {
                    var match = Pattern.Match(Path.GetFileName(file));
                    if (!match.Success || !DateOnly.TryParseExact(match.Groups[2].Value, "yyyy-MM-dd",
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) continue;
                    if (date < today.AddDays(-29))
                    {
                        try { File.Delete(file); } catch (IOException) { }
                    }
                }
                day = today;
            }
            string prefix = (Worker ? "monitor-" : "app-") + today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var item = new LogEntry(now, level, Worker ? "后台" : "应用", Version, area, message, detail);
            var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(item, Json) + "\n");
            string fileName;
            while (true)
            {
                fileName = Path.Combine(Folder, $"{prefix}-{index:D3}.jsonl");
                if (!File.Exists(fileName) || new FileInfo(fileName).Length + bytes.Length <= MaxBytes) break;
                index++;
            }
            using var stream = new FileStream(fileName, FileMode.Append, FileAccess.Write, FileShare.Read);
            stream.Write(bytes);
            Unavailable = false;
        }
        catch (Exception) { Unavailable = true; }
    }

    public static LogEntry[] Read(DateOnly date)
    {
        if (!Directory.Exists(Folder)) return [];
        var rows = new List<LogEntry>();
        string key = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        foreach (var file in Directory.EnumerateFiles(Folder, $"*-{key}-*.jsonl"))
        {
            if (!Pattern.IsMatch(Path.GetFileName(file))) continue;
            using var input = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(input);
            while (reader.ReadLine() is string line)
            {
                try { if (JsonSerializer.Deserialize<LogEntry>(line) is { } row) rows.Add(row); }
                catch (JsonException) { }
            }
        }
        return rows.OrderByDescending(r => r.Time).ToArray();
    }
}
