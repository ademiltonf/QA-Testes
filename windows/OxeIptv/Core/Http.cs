using System.Net;

namespace OxeIptv.Core;

public static class Http
{
    public const string UserAgent = "OXEIPTVPLAYER/1.0 (Windows)";
    public const string BrowserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36";

    private static readonly HttpClient Api = Create(UserAgent, TimeSpan.FromSeconds(60));

    /// <summary>Cliente para imagens: se apresenta como navegador (alguns servidores bloqueiam apps).</summary>
    public static readonly HttpClient Images = Create(BrowserAgent, TimeSpan.FromSeconds(20));

    private static HttpClient Create(string agent, TimeSpan timeout)
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 8,
            AutomaticDecompression = DecompressionMethods.All
        };
        var c = new HttpClient(handler) { Timeout = timeout };
        c.DefaultRequestHeaders.UserAgent.ParseAdd(agent);
        return c;
    }

    public static async Task<string> GetAsync(string url)
    {
        using var resp = await Api.GetAsync(url);
        if (!resp.IsSuccessStatusCode)
            throw new Exception($"O servidor respondeu com erro {(int)resp.StatusCode}");
        return await resp.Content.ReadAsStringAsync();
    }
}
