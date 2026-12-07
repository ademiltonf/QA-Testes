namespace OxeIptv.Core;

/// <summary>Lista aberta e o que já foi carregado (fica na memória enquanto o app está aberto).</summary>
public static class Repository
{
    public static Account? Account { get; private set; }
    public static string? Expiry { get; private set; }
    private static IContentSource? _source;
    private static readonly Dictionary<ContentType, Task<Catalog>> Cache = new();
    private static readonly Dictionary<string, MediaInfo?> InfoCache = new();

    public static bool EnsureOpen()
    {
        if (_source != null) return true;
        var acc = Store.ActiveAccount();
        if (acc == null) return false;
        Open(acc);
        return true;
    }

    public static void Open(Account acc)
    {
        Account = acc;
        Expiry = null;
        lock (Cache) Cache.Clear();
        lock (InfoCache) InfoCache.Clear();
        _source = acc.Kind switch
        {
            "xtream" => new XtreamSource(acc),
            "m3u_url" => new M3uSource(() => Http.GetAsync(acc.Url)),
            _ => new M3uSource(() => File.ReadAllTextAsync(acc.FilePath))
        };
    }

    public static void Close()
    {
        _source = null;
        Account = null;
        lock (Cache) Cache.Clear();
    }

    private static IContentSource Source => _source ?? throw new Exception("Nenhuma lista conectada");

    public static async Task<string?> ValidateAsync()
    {
        Expiry = await Source.ValidateAsync();
        return Expiry;
    }

    public static Task<Catalog> CatalogAsync(ContentType type)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(type, out var t) && !t.IsFaulted) return t;
            var task = Source.CatalogAsync(type);
            Cache[type] = task;
            return task;
        }
    }

    public static Task<List<Episode>> EpisodesAsync(Entry series) => Source.EpisodesAsync(series);

    public static async Task<MediaInfo?> InfoAsync(Entry e)
    {
        var key = e.Type + ":" + e.Id;
        lock (InfoCache) if (InfoCache.TryGetValue(key, out var c)) return c;
        MediaInfo? info;
        try
        {
            info = e.Type == ContentType.Series ? await Source.SeriesInfoAsync(e) : await Source.MovieInfoAsync(e);
        }
        catch { info = null; }
        lock (InfoCache) InfoCache[key] = info;
        return info;
    }

    public static void Refresh()
    {
        lock (Cache) Cache.Clear();
        lock (InfoCache) InfoCache.Clear();
        _source?.Reset();
    }
}
