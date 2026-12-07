namespace OxeIptv.Core;

public enum ContentType { Live, Movie, Series }

public class Category
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public Category() { }
    public Category(string id, string name) { Id = id; Name = name; }
}

/// <summary>Um canal, filme ou série. Séries não têm Url (episódios vêm depois).</summary>
public class Entry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Image { get; set; }
    public string CategoryId { get; set; } = "";
    public ContentType Type { get; set; }
    public string? Url { get; set; }
}

public class Episode
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public int Season { get; set; }
    public int Number { get; set; }
    public string Url { get; set; } = "";
    public string? Image { get; set; }
    public string Label => $"Episódio {Number}";
}

/// <summary>Sinopse e detalhes de filmes e séries.</summary>
public class MediaInfo
{
    public string? Plot { get; set; }
    public string? Genre { get; set; }
    public string? Year { get; set; }
    public string? Rating { get; set; }
    public string? Duration { get; set; }
    public string? Director { get; set; }
    public string? Cast { get; set; }
    public string? Trailer { get; set; }
    public string? Backdrop { get; set; }
    public string? Poster { get; set; }
}

public class Catalog
{
    public List<Category> Categories { get; set; } = new();
    public List<Entry> Entries { get; set; } = new();
}

public class Account
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    /// <summary>xtream, m3u_url ou m3u_file</summary>
    public string Kind { get; set; } = "xtream";
    public string Name { get; set; } = "";
    public string Server { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string Url { get; set; } = "";
    public string FilePath { get; set; } = "";

    public string KindLabel => Kind switch
    {
        "xtream" => "Xtream Codes",
        "m3u_url" => "Lista M3U (link)",
        _ => "Arquivo M3U"
    };
}

public class PlayItem
{
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";
    public string? Image { get; set; }
    public Entry? Entry { get; set; }
}

/// <summary>"Continuar assistindo": onde parou em filmes e episódios.</summary>
public class ProgressItem
{
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Image { get; set; }
    public long Position { get; set; }
    public long Duration { get; set; }
}

public static class Util
{
    public static string? NullIfBlank(this string? s) =>
        string.IsNullOrWhiteSpace(s) || s.Trim() == "null" ? null : s.Trim();

    public static string FormatTime(long ms)
    {
        var t = TimeSpan.FromMilliseconds(Math.Max(0, ms));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
    }

    /// <summary>Arruma links de capa/logo que vêm quebrados das listas.</summary>
    public static string? CleanImageUrl(string? raw)
    {
        var s = raw.NullIfBlank();
        if (s == null) return null;
        s = s.Replace("\\/", "/").Replace(" ", "%20");
        if (s.StartsWith("//")) s = "https:" + s;
        if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return null;
        return s;
    }
}
