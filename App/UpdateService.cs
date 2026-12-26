using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AstralStation.Next;

internal record Update(int Number, string Url);

internal static class UpdateService
{
    private const string Repository = "SnowCup1024/AstralStationNext";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(12) };

    private sealed record Release([property: JsonPropertyName("tag_name")] string? Tag,
        [property: JsonPropertyName("draft")] bool Draft);

    internal static Update? Parse(string json)
    {
        var releases = JsonSerializer.Deserialize<Release?[]>(json) ?? throw new JsonException();
        Update? newest = null;
        foreach (var item in releases)
        {
            if (item is not { Draft: false, Tag: string tag }) continue;
            var match = Regex.Match(tag, @"\Av?(?:Alpha|0\.0\.)([1-9][0-9]*)\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (match.Success && int.TryParse(match.Groups[1].Value, out var number) && number > (newest?.Number ?? 0))
                newest = new Update(number, $"https://github.com/{Repository}/releases/tag/{tag}");
        }
        return newest;
    }

    public static async Task<Update?> LatestAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://api.github.com/repos/{Repository}/releases?per_page=100");
        request.Headers.UserAgent.ParseAdd($"AstralStationNext/{App.Version}");
        using var response = await Client.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
    }
}
