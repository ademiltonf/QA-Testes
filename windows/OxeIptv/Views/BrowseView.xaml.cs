using System.Windows;
using System.Windows.Controls;
using OxeIptv.Core;

namespace OxeIptv.Views;

/// <summary>Item da grade (com a estrelinha de favorito).</summary>
public class ItemVm
{
    public Entry Entry { get; set; } = new();
    public string Name => Entry.Name;
    public string? Image => Entry.Image;
    public bool IsFav { get; set; }
    public int Number { get; set; }
}

/// <summary>Canais, filmes ou séries com categorias e busca. Também é a tela "Meus favoritos".</summary>
public partial class BrowseView : UserControl
{
    private const string FavId = "__fav__";
    private const int MaxPosters = 400; // sem limite, telas com milhares de capas ficam lentas

    private ContentType _type;
    private readonly bool _favoritesMode;
    private Catalog? _catalog;
    private string _category = "";
    private List<ItemVm> _shown = new();
    private bool _loaded;

    public BrowseView(ContentType type, bool favorites = false)
    {
        InitializeComponent();
        _type = type;
        _favoritesMode = favorites;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loaded) { Apply(); return; } // voltou de outra tela: só atualiza as estrelas
        _loaded = true;
        TitleText.Text = _favoritesMode ? "Meus favoritos" : TypeName(_type);

        if (_favoritesMode)
        {
            Categories.ItemsSource = new List<Category>
            {
                new(nameof(ContentType.Live), "Canais"),
                new(nameof(ContentType.Movie), "Filmes"),
                new(nameof(ContentType.Series), "Séries")
            };
            Categories.SelectedIndex = 0;
            return;
        }

        Status.Text = "Carregando…";
        try
        {
            _catalog = await Repository.CatalogAsync(_type);
            var used = _catalog.Entries.Select(x => x.CategoryId).ToHashSet();
            var cats = new List<Category> { new("", "Todos"), new(FavId, "★ Favoritos") };
            cats.AddRange(_catalog.Categories.Where(c => used.Contains(c.Id)));
            Categories.ItemsSource = cats;
            Categories.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            Status.Text = "Erro ao carregar: " + ex.Message;
        }
    }

    private static string TypeName(ContentType t) => t switch
    {
        ContentType.Live => "Canais",
        ContentType.Movie => "Filmes",
        _ => "Séries"
    };

    private void Categories_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Categories.SelectedItem is not Category c) return;
        if (_favoritesMode) _type = Enum.Parse<ContentType>(c.Id);
        else _category = c.Id;
        Apply();
    }

    private void Search_TextChanged(object sender, TextChangedEventArgs e) => Apply();

    private void Apply()
    {
        if (!IsLoaded && !_loaded) return;
        IEnumerable<Entry> source;
        var showingFav = _favoritesMode || _category == FavId;
        if (showingFav) source = Store.Favorites(_type);
        else if (_catalog == null) return;
        else source = _category == "" ? _catalog.Entries : _catalog.Entries.Where(x => x.CategoryId == _category);

        var q = Search.Text.Trim();
        if (q.Length > 0) source = source.Where(x => x.Name.Contains(q, StringComparison.OrdinalIgnoreCase));

        var all = source.ToList();
        var live = _type == ContentType.Live;
        var list = live ? all : all.Take(MaxPosters).ToList();
        _shown = list.Select((x, i) => new ItemVm { Entry = x, IsFav = Store.IsFavorite(x), Number = i + 1 }).ToList();

        ChannelList.Visibility = live ? Visibility.Visible : Visibility.Collapsed;
        PosterScroll.Visibility = live ? Visibility.Collapsed : Visibility.Visible;
        if (live) { ChannelList.ItemsSource = _shown; PosterList.ItemsSource = null; }
        else { PosterList.ItemsSource = _shown; ChannelList.ItemsSource = null; PosterScroll.ScrollToTop(); }

        if (_shown.Count == 0)
            Status.Text = showingFav && q.Length == 0
                ? "Nenhum favorito aqui ainda.\nClique com o botão direito em um canal, filme ou série para favoritar."
                : "Nada encontrado";
        else if (!live && all.Count > MaxPosters)
            Status.Text = "";
        else Status.Text = "";

        if (!live && all.Count > MaxPosters)
            TitleText.Text = $"{(_favoritesMode ? "Meus favoritos" : TypeName(_type))}  ·  mostrando {MaxPosters} de {all.Count} (use a busca)";
        else
            TitleText.Text = _favoritesMode ? "Meus favoritos" : TypeName(_type);
    }

    private void Item_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ItemVm vm) return;
        var x = vm.Entry;
        switch (x.Type)
        {
            case ContentType.Live:
                var queue = _shown.Select(s => new PlayItem { Title = s.Name, Url = s.Entry.Url ?? "", Image = s.Image, Entry = s.Entry }).ToList();
                MainWindow.Instance.Nav(new PlayerView(queue, _shown.IndexOf(vm), live: true));
                break;
            case ContentType.Movie:
                MainWindow.Instance.Nav(new DetailView(x));
                break;
            default:
                MainWindow.Instance.Nav(new SeriesView(x));
                break;
        }
    }

    private void Fav_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ItemVm vm) return;
        Store.ToggleFavorite(vm.Entry);
        Apply();
    }

    private void Back_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.Back();
}
