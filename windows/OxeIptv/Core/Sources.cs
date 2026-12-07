using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OxeIptv.Core;

/// <summary>De onde vêm os canais, filmes e séries.</summary>
public interface IContentSource
{
    Task<string?> ValidateAsync();
    Task<Catalog> CatalogAsync(ContentType type);
    Task<List<Episode>> EpisodesAsync(Entry series);
    Task<MediaInfo?> MovieInfoAsync(Entry movie);
    Task<MediaInfo?> SeriesInfoAsync(Entry series);
    void Reset();
}

internal static class Json
{
    public static string? Str(JsonNode? o, params string[] keys)
    {
        if (o is not JsonObject obj) return null;
        foreach (var k in keys)
        {
            if (!obj.TryGetPropertyValue(k, out var v) || v == null) continue;
            string s = v switch
            {
                JsonArray a => string.Join(", ", a.Select(x => ValueText(x)).Where(x => !string.IsNullOrWhiteSpace(x))),
                _ => ValueText(v)
            };
            s = s.Trim();
            if (s.Length > 0 && s != "null" && s != "0") return s;
        }
        return null;
    }

    public static string ValueText(JsonNode? v)
    {
        if (v == null) return "";
        if (v is JsonValue jv && jv.TryGetValue<string>(out var s)) return s;
        return v.ToJsonString();
    }

    public static string? Image(JsonNode? o, params string[] keys)
    {
        if (o is not JsonObject obj) return null;
        foreach (var k in keys)
        {
            if (!obj.TryGetPropertyValue(k, out var v) || v == null) continue;
            var url = v is JsonArray a ? Util.CleanImageUrl(a.Count > 0 ? ValueText(a[0]) : null) : Util.CleanImageUrl(ValueText(v));
            if (url != null) return url;
        }
        return null;
    }

    public static IEnumerable<JsonObject> Objects(JsonNode? n) =>
        n is JsonArray a ? a.OfType<JsonObject>() : Enumerable.Empty<JsonObject>();

    public static JsonNode? Parse(string text)
    {
        try { return JsonNode.Parse(text); } catch { return null; }
    }

    public static MediaInfo ParseInfo(JsonNode? o)
    {
        var year = Str(o, "releasedate", "release_date", "releaseDate", "year");
        if (year != null && (year.Length < 4 || !year.Take(4).All(char.IsDigit))) year = null;
        else if (year != null) year = year[..4];

        string? rating = null;
        if (double.TryParse(Str(o, "rating")?.Replace(",", "."), System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var r) && r > 0)
            rating = r.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

        string? duration = Str(o, "duration");
        if (duration != null)
        {
            var p = duration.Split(':').Select(x => int.TryParse(x, out var n) ? n : -1).ToArray();
            if (p.Length >= 2 && p[0] >= 0 && p[1] >= 0) duration = p[0] > 0 ? $"{p[0]}h {p[1]}min" : $"{p[1]} min";
        }
        else if (int.TryParse(Str(o, "episode_run_time"), out var m) && m > 0) duration = $"{m} min";

        return new MediaInfo
        {
            Plot = Str(o, "plot", "description", "overview"),
            Genre = Str(o, "genre"),
            Year = year,
            Rating = rating,
            Duration = duration,
            Director = Str(o, "director"),
            Cast = Str(o, "cast", "actors"),
            Trailer = Str(o, "youtube_trailer", "trailer"),
            Backdrop = Image(o, "backdrop_path", "backdrop"),
            Poster = Image(o, "movie_image", "cover_big", "cover")
        };
    }
}

// ---------------------------------------------------------------------------
// Xtream Codes (servidor + usuário + senha)
// ---------------------------------------------------------------------------
public class XtreamSource : IContentSource
{
    private readonly string _base, _user, _pass;
    private readonly Dictionary<string, JsonNode> _seriesCache = new();

    public XtreamSource(Account a)
    {
        var b = a.Server.Trim();
        if (b.EndsWith("/player_api.php")) b = b[..^"/player_api.php".Length];
        b = b.TrimEnd('/');
        if (!b.StartsWith("http://") && !b.StartsWith("https://")) b = "http://" + b;
        _base = b;
        _user = a.Username.Trim();
        _pass = a.Password.Trim();
    }

    private Task<string> Api(string? action = null, string extra = "")
    {
        var u = Uri.EscapeDataString(_user);
        var p = Uri.EscapeDataString(_pass);
        var act = action != null ? "&action=" + action : "";
        return Http.GetAsync($"{_base}/player_api.php?username={u}&password={p}{act}{extra}");
    }

    public async Task<string?> ValidateAsync()
    {
        var root = Json.Parse((await Api()).Trim()) ?? throw new Exception("Servidor inválido ou fora do ar");
        var info = root["user_info"] ?? throw new Exception("Resposta inválida do servidor");
        if (Json.Str(info, "auth") != "1") throw new Exception("Usuário ou senha incorretos");
        var status = Json.Str(info, "status");
        if (status != null && !status.Equals("Active", StringComparison.OrdinalIgnoreCase))
            throw new Exception($"Conta não está ativa ({status})");
        if (long.TryParse(Json.Str(info, "exp_date"), out var exp))
            return DateTimeOffset.FromUnixTimeSeconds(exp).LocalDateTime.ToString("dd/MM/yyyy");
        return null;
    }

    public async Task<Catalog> CatalogAsync(ContentType type)
    {
        var (catAction, listAction) = type switch
        {
            ContentType.Live => ("get_live_categories", "get_live_streams"),
            ContentType.Movie => ("get_vod_categories", "get_vod_streams"),
            _ => ("get_series_categories", "get_series")
        };
        var cats = Json.Objects(Json.Parse(await Api(catAction)))
            .Select(o => new Category(Json.ValueText(o["category_id"]), Json.ValueText(o["category_name"]))).ToList();
        var items = Json.Objects(Json.Parse(await Api(listAction))).Select(o =>
        {
            var name = Json.ValueText(o["name"]);
            var cat = Json.ValueText(o["category_id"]);
            switch (type)
            {
                case ContentType.Live:
                {
                    var id = Json.ValueText(o["stream_id"]);
                    return new Entry { Id = id, Name = name, Image = Json.Image(o, "stream_icon"), CategoryId = cat, Type = type, Url = $"{_base}/live/{_user}/{_pass}/{id}.ts" };
                }
                case ContentType.Movie:
                {
                    var id = Json.ValueText(o["stream_id"]);
                    var ext = Json.Str(o, "container_extension") ?? "mp4";
                    return new Entry { Id = id, Name = name, Image = Json.Image(o, "stream_icon", "cover_big", "cover", "movie_image"), CategoryId = cat, Type = type, Url = $"{_base}/movie/{_user}/{_pass}/{id}.{ext}" };
                }
                default:
                    return new Entry { Id = Json.ValueText(o["series_id"]), Name = name, Image = Json.Image(o, "cover", "cover_big", "stream_icon", "backdrop_path"), CategoryId = cat, Type = type };
            }
        }).ToList();
        return new Catalog { Categories = cats, Entries = items };
    }

    public async Task<MediaInfo?> MovieInfoAsync(Entry movie)
    {
        var root = Json.Parse(await Api("get_vod_info", "&vod_id=" + movie.Id));
        var info = root?["info"];
        return info is JsonObject ? Json.ParseInfo(info) : null;
    }

    private async Task<JsonNode?> SeriesRoot(Entry series)
    {
        lock (_seriesCache) if (_seriesCache.TryGetValue(series.Id, out var c)) return c;
        var root = Json.Parse(await Api("get_series_info", "&series_id=" + series.Id));
        if (root != null) lock (_seriesCache) _seriesCache[series.Id] = root;
        return root;
    }

    public async Task<MediaInfo?> SeriesInfoAsync(Entry series)
    {
        var info = (await SeriesRoot(series))?["info"];
        return info is JsonObject ? Json.ParseInfo(info) : null;
    }

    public async Task<List<Episode>> EpisodesAsync(Entry series)
    {
        var root = await SeriesRoot(series);
        var outList = new List<Episode>();
        void AddAll(JsonNode? arr, int? seasonKey)
        {
            foreach (var e in Json.Objects(arr))
            {
                var id = Json.ValueText(e["id"]);
                var ext = Json.Str(e, "container_extension") ?? "mp4";
                var season = int.TryParse(Json.Str(e, "season"), out var s) ? s : seasonKey ?? 1;
                var number = int.TryParse(Json.Str(e, "episode_num"), out var n) ? n : outList.Count + 1;
                outList.Add(new Episode
                {
                    Id = id,
                    Title = Json.Str(e, "title") ?? $"Episódio {number}",
                    Season = season,
                    Number = number,
                    Url = $"{_base}/series/{_user}/{_pass}/{id}.{ext}",
                    Image = Json.Image(e["info"], "movie_image", "cover_big") ?? series.Image
                });
            }
        }
        switch (root?["episodes"])
        {
            case JsonObject obj:
                foreach (var kv in obj) AddAll(kv.Value, int.TryParse(kv.Key, out var k) ? k : null);
                break;
            case JsonArray arr:
                foreach (var a in arr) AddAll(a, null);
                break;
        }
        return outList.OrderBy(e => e.Season).ThenBy(e => e.Number).ToList();
    }

    public void Reset() { lock (_seriesCache) _seriesCache.Clear(); }
}

// ---------------------------------------------------------------------------
// Lista M3U (link ou arquivo) — separa sozinho em canais, filmes e séries
// ---------------------------------------------------------------------------
public class M3uSource : IContentSource
{
    private readonly Func<Task<string>> _loader;
    private Dictionary<ContentType, Catalog>? _data;
    private Dictionary<string, List<Episode>> _series = new();
    private readonly SemaphoreSlim _lock = new(1, 1);

    private static readonly Regex Sxe = new(@"\bS(\d{1,2})\s*[-.]?\s*E(\d{1,3})", RegexOptions.IgnoreCase);
    private static readonly Regex MovieWords = new(@"(filmes?|movies?|\bvod\b|cinema|lan[çc]amentos)", RegexOptions.IgnoreCase);
    private static readonly Regex MovieExt = new(@"\.(mp4|mkv|avi|mov|wmv)(\?|$)", RegexOptions.IgnoreCase);
    private static readonly Regex Attr = new("([\\w-]+)=\"([^\"]*)\"");

    public M3uSource(Func<Task<string>> loader) { _loader = loader; }

    public async Task<string?> ValidateAsync()
    {
        var d = await Ensure();
        if (d.Values.All(c => c.Entries.Count == 0)) throw new Exception("A lista está vazia ou não é uma lista M3U válida");
        return null;
    }

    public async Task<Catalog> CatalogAsync(ContentType type) => (await Ensure())[type];

    public async Task<List<Episode>> EpisodesAsync(Entry series)
    {
        await Ensure();
        return _series.TryGetValue(series.Id, out var l) ? l : new();
    }

    public Task<MediaInfo?> MovieInfoAsync(Entry movie) => Task.FromResult<MediaInfo?>(null);
    public Task<MediaInfo?> SeriesInfoAsync(Entry series) => Task.FromResult<MediaInfo?>(null);
    public void Reset() { _data = null; }

    private async Task<Dictionary<ContentType, Catalog>> Ensure()
    {
        await _lock.WaitAsync();
        try
        {
            if (_data != null) return _data;
            var text = await _loader();
            var live = new List<Entry>();
            var movies = new List<Entry>();
            var shows = new Dictionary<string, Entry>();
            var eps = new Dictionary<string, List<Episode>>();

            string? name = null, logo = null;
            string group = "Sem categoria";
            int i = 0;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim().TrimStart('﻿');
                if (line.StartsWith("#EXTINF", StringComparison.OrdinalIgnoreCase))
                {
                    var attrs = new Dictionary<string, string>();
                    foreach (Match am in Attr.Matches(line)) attrs[am.Groups[1].Value.ToLowerInvariant()] = am.Groups[2].Value;
                    var end = Math.Max(0, line.LastIndexOf('"'));
                    var comma = line.IndexOf(',', end);
                    var title = comma >= 0 ? line[(comma + 1)..].Trim() : "";
                    name = title.Length > 0 ? title : attrs.GetValueOrDefault("tvg-name", "Sem nome");
                    group = attrs.GetValueOrDefault("group-title").NullIfBlank() ?? "Sem categoria";
                    logo = Util.CleanImageUrl(attrs.GetValueOrDefault("tvg-logo"));
                }
                else if (line.StartsWith("#EXTGRP:", StringComparison.OrdinalIgnoreCase))
                {
                    group = line[8..].Trim().NullIfBlank() ?? "Sem categoria";
                }
                else if (line.Length > 0 && !line.StartsWith("#"))
                {
                    var n = name ?? line;
                    var url = line;
                    var lower = url.ToLowerInvariant();
                    var m = Sxe.Match(n);
                    if (lower.Contains("/series/") || m.Success)
                    {
                        var show = (m.Success ? n[..m.Index] : n).Trim().TrimEnd('-', '|', ':', '.').Trim();
                        if (show.Length == 0) show = n;
                        var key = group + "|" + show;
                        if (!eps.TryGetValue(key, out var list)) eps[key] = list = new();
                        list.Add(new Episode
                        {
                            Id = "e" + i, Title = n, Url = url, Image = logo,
                            Season = m.Success ? int.Parse(m.Groups[1].Value) : 1,
                            Number = m.Success ? int.Parse(m.Groups[2].Value) : list.Count + 1
                        });
                        if (!shows.ContainsKey(key))
                            shows[key] = new Entry { Id = key, Name = show, Image = logo, CategoryId = group, Type = ContentType.Series };
                    }
                    else if (lower.Contains("/movie/") || MovieExt.IsMatch(lower) || (MovieWords.IsMatch(group) && !group.Contains("24")))
                        movies.Add(new Entry { Id = "m" + i, Name = n, Image = logo, CategoryId = group, Type = ContentType.Movie, Url = url });
                    else
                        live.Add(new Entry { Id = "l" + i, Name = n, Image = logo, CategoryId = group, Type = ContentType.Live, Url = url });
                    name = null; logo = null; group = "Sem categoria"; i++;
                }
            }

            _series = eps.ToDictionary(kv => kv.Key, kv => kv.Value.OrderBy(e => e.Season).ThenBy(e => e.Number).ToList());
            static Catalog Make(List<Entry> l) => new()
            {
                Entries = l,
                Categories = l.Select(e => e.CategoryId).Distinct().Select(c => new Category(c, c)).ToList()
            };
            _data = new()
            {
                [ContentType.Live] = Make(live),
                [ContentType.Movie] = Make(movies),
                [ContentType.Series] = Make(shows.Values.ToList())
            };
            return _data;
        }
        finally { _lock.Release(); }
    }
}
