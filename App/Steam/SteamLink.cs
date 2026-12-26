using System.Diagnostics;

namespace AstralStation.Next;

internal sealed class SteamLink
{
    private DateTimeOffset retry;
    private string? session;
    private int attempts;

    public static GameTask? TaskFor(Preferences settings)
    {
        if (settings.LinkedGame is not string file || !Path.IsPathFullyQualified(file) ||
            !Path.GetFileName(file).Equals("Endfield.exe",StringComparison.OrdinalIgnoreCase)) return null;
        return new(SteamLaunch.GameName,file,["Endfield"],TimeSpan.FromHours(4),"","",0,60) { Scheduled=false };
    }

    public void Tick(Preferences settings,Snapshot snapshot,DateTimeOffset now)
    {
        var target = TaskFor(settings);
        var game = snapshot.Found.FirstOrDefault(x => x.File.Equals(target?.File,StringComparison.OrdinalIgnoreCase));
        if (game == null)
        {
            if (!snapshot.Uncertain.Contains("Endfield")) session=null;
            return;
        }
        if (game.Key != session)
        {
            session=game.Key;
            attempts=0;
            retry=now.AddSeconds(3);
            return;
        }
        if (attempts >= 2 || now < retry || SteamBridge.Running) return;
        retry=now.AddSeconds(30);
        try
        {
            var setup = new SteamLaunch();
            if (!SteamBridge.Find(Path.Combine(setup.SteamRoot,"steam.exe")).Processes.Any()) return;
            var current = Preferences.Read();
            if (!current.Monitor || current.LinkedGame != settings.LinkedGame || !setup.Configured()) return;
            var runtime = SteamRuntime.Read(setup.ConfigPath);
            if (!runtime.GamePath.Equals(game.File,StringComparison.OrdinalIgnoreCase)) return;
            var confirmed = SteamBridge.Find(game.File);
            if (confirmed.Uncertain || confirmed.Processes.Count == 0 || SteamBridge.Running) return;
            attempts++;
            string ticket=SteamBridge.RequestAttach(setup.ConfigPath,game.File);
            try
            {
                using var request = Process.Start(new ProcessStartInfo("steam://rungameid/"+SteamBridge.AppId) { UseShellExecute=true });
                Journal.Info("Steam","已请求时长联动");
            }
            catch { SteamBridge.CancelAttach(setup.ConfigPath,ticket); throw; }
        }
        catch(Exception ex) { Journal.Error("Steam","联动请求失败",ex); }
    }
}
