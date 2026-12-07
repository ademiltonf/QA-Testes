using System.Windows;
using System.Windows.Controls;
using OxeIptv.Core;

namespace OxeIptv.Views;

/// <summary>Início: blocos Canais / Filmes / Séries, continuar assistindo e favoritos.</summary>
public partial class HomeView : UserControl
{
    public HomeView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!Repository.EnsureOpen())
        {
            MainWindow.Instance.Reset(new WelcomeView());
            return;
        }
        AccountName.Text = Repository.Account?.Name ?? "";
        FavCount.Text = $"{Store.FavoritesCount()} itens";
        var progress = Store.ProgressList();
        ContinueList.ItemsSource = progress;
        ContinueSection.Visibility = progress.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        LoadCounts();
        LoadExpiry();
        LiveTile.Focus();
    }

    private void LoadCounts()
    {
        _ = Count(ContentType.Live, LiveCount);
        _ = Count(ContentType.Movie, MovieCount);
        _ = Count(ContentType.Series, SeriesCount);
    }

    private static async Task Count(ContentType type, TextBlock target)
    {
        try
        {
            var c = await Repository.CatalogAsync(type);
            target.Text = $"{c.Entries.Count} itens";
        }
        catch
        {
            target.Text = "Não foi possível carregar";
        }
    }

    private async void LoadExpiry()
    {
        if (Repository.Account?.Kind != "xtream") return;
        try
        {
            var exp = Repository.Expiry ?? await Repository.ValidateAsync();
            if (exp != null)
            {
                ExpiryText.Text = "Válido até " + exp;
                ExpiryText.Visibility = Visibility.Visible;
            }
        }
        catch { /* sem internet: ignora */ }
    }

    private void Live_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.Nav(new BrowseView(ContentType.Live));
    private void Movies_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.Nav(new BrowseView(ContentType.Movie));
    private void Series_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.Nav(new BrowseView(ContentType.Series));
    private void Favorites_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.Nav(new BrowseView(ContentType.Live, favorites: true));
    private void Lists_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.Nav(new ListsView());

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        Repository.Refresh();
        LiveCount.Text = MovieCount.Text = SeriesCount.Text = "Carregando…";
        LoadCounts();
    }

    private void Continue_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not ProgressItem p) return;
        var item = new PlayItem { Title = p.Title, Url = p.Url, Image = p.Image };
        MainWindow.Instance.Nav(new PlayerView(new List<PlayItem> { item }, 0, live: false));
    }
}
