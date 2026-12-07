using System.Text.Json;

namespace OxeIptv.Core;

/// <summary>Tudo que o app guarda no computador: listas, favoritos e onde parou.</summary>
public class StoreData
{
    public List<Account> Accounts { get; set; } = new();
    public string? ActiveId { get; set; }
    public Dictionary<string, List<Entry>> Favorites { get; set; } = new();
    public Dictionary<string, List<ProgressItem>> Progress { get; set; } = new();
    public int Volume { get; set; } = 80;
}

public static class Store
{
    public static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OXEIPTVPLAYER");
    private static readonly string FilePath = Path.Combine(Folder, "dados.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private static StoreData? _data;

    public static StoreData Data
    {
        get
        {
            if (_data != null) return _data;
            try
            {
                _data = File.Exists(FilePath)
                    ? JsonSerializer.Deserialize<StoreData>(File.ReadAllText(FilePath)) ?? new StoreData()
                    : new StoreData();
            }
            catch { _data = new StoreData(); }
            return _data;
        }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Data, Options));
        }
        catch { /* sem permissão de escrita: segue sem salvar */ }
    }

    // ---------------- Listas ----------------
    public static Account? ActiveAccount() =>
        Data.Accounts.FirstOrDefault(a => a.Id == Data.ActiveId) ?? Data.Accounts.FirstOrDefault();

    public static void AddAccount(Account a)
    {
        Data.Accounts.RemoveAll(x => x.Id == a.Id);
        Data.Accounts.Add(a);
        Data.ActiveId = a.Id;
        Save();
    }

    public static void SetActive(string id) { Data.ActiveId = id; Save(); }

    public static void RemoveAccount(Account a)
    {
        Data.Accounts.RemoveAll(x => x.Id == a.Id);
        Data.Favorites.Remove(a.Id);
        Data.Progress.Remove(a.Id);
        if (Data.ActiveId == a.Id) Data.ActiveId = Data.Accounts.FirstOrDefault()?.Id;
        if (a.Kind == "m3u_file") try { File.Delete(a.FilePath); } catch { }
        Save();
    }

    public static string PlaylistFileFor(string id)
    {
        Directory.CreateDirectory(Path.Combine(Folder, "listas"));
        return Path.Combine(Folder, "listas", id + ".m3u");
    }

    private static string Key => ActiveAccount()?.Id ?? "default";

    // ---------------- Favoritos ----------------
    public static List<Entry> Favorites(ContentType type) =>
        Data.Favorites.TryGetValue(Key, out var l) ? l.Where(e => e.Type == type).ToList() : new();

    public static int FavoritesCount() => Data.Favorites.TryGetValue(Key, out var l) ? l.Count : 0;

    public static bool IsFavorite(Entry e) =>
        Data.Favorites.TryGetValue(Key, out var l) && l.Any(x => x.Type == e.Type && x.Id == e.Id);

    /// <summary>Liga/desliga. Retorna true se adicionou.</summary>
    public static bool ToggleFavorite(Entry e)
    {
        if (!Data.Favorites.TryGetValue(Key, out var l)) Data.Favorites[Key] = l = new();
        var idx = l.FindIndex(x => x.Type == e.Type && x.Id == e.Id);
        bool added;
        if (idx >= 0) { l.RemoveAt(idx); added = false; }
        else { l.Insert(0, e); added = true; }
        Save();
        return added;
    }

    // ---------------- Continuar assistindo ----------------
    public static ProgressItem? GetProgress(string url) =>
        Data.Progress.TryGetValue(Key, out var l) ? l.FirstOrDefault(p => p.Url == url) : null;

    public static List<ProgressItem> ProgressList() =>
        Data.Progress.TryGetValue(Key, out var l) ? l.ToList() : new();

    public static void SaveProgress(PlayItem item, long position, long duration)
    {
        if (duration <= 0 || position < 15_000) return;
        if (!Data.Progress.TryGetValue(Key, out var l)) Data.Progress[Key] = l = new();
        l.RemoveAll(p => p.Url == item.Url);
        if (position < duration * 95 / 100)
        {
            l.Insert(0, new ProgressItem { Url = item.Url, Title = item.Title, Image = item.Image, Position = position, Duration = duration });
            if (l.Count > 30) l.RemoveRange(30, l.Count - 30);
        }
        Save();
    }

    public static void RemoveProgress(string url)
    {
        if (Data.Progress.TryGetValue(Key, out var l) && l.RemoveAll(p => p.Url == url) > 0) Save();
    }
}
