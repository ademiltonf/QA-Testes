using System.Windows;
using System.Windows.Controls;
using OxeIptv.Core;

namespace OxeIptv.Views;

/// <summary>Série: sinopse, trailer, temporadas e episódios.</summary>
public partial class SeriesView : UserControl
{
    private readonly Entry _series;
    private List<Episode> _all = new();
    private List<Episode> _current = new();
    private string? _trailer;
    private bool _loaded;

    public SeriesView(Entry series)
    {
        InitializeComponent();
        _series = series;
        TitleText.Text = series.Name;
        Img.SetUrl(Poster, series.Image);
        Img.SetBigUrl(Backdrop, series.Image);
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        PaintFav();
        if (_loaded) return;
        _loaded = true;

        Status.Text = "Carregando episódios…";
        LoadInfo();
        try
        {
            _all = await Repository.EpisodesAsync(_series);
            var seasons = _all.Select(x => x.Season).Distinct().OrderBy(x => x).ToList();
            Seasons.ItemsSource = seasons;
            Status.Text = _all.Count == 0 ? "Nenhum episódio encontrado" : "";
            if (seasons.Count > 0) Seasons.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            Status.Text = "Erro: " + ex.Message;
        }
    }

    private async void LoadInfo()
    {
        var info = await Repository.InfoAsync(_series);
        if (info == null) return;
        Meta.Text = string.Join("   ·   ", new[] { info.Year, info.Genre, info.Rating != null ? "★ " + info.Rating : null }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
        Plot.Text = info.Plot ?? "";
        if (info.Backdrop != null) Img.SetBigUrl(Backdrop, info.Backdrop);
        if (_series.Image == null && info.Poster != null) Img.SetUrl(Poster, info.Poster);
        _trailer = info.Trailer;
        TrailerButton.Visibility = _trailer != null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Seasons_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Seasons.SelectedItem is not int season) return;
        _current = _all.Where(x => x.Season == season).ToList();
        Episodes.ItemsSource = _current;
    }

    private void Episode_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not Episode ep) return;
        var queue = _current.Select(x => new PlayItem
        {
            Title = $"{_series.Name} · T{x.Season} E{x.Number}",
            Url = x.Url,
            Image = x.Image ?? _series.Image
        }).ToList();
        MainWindow.Instance.Nav(new PlayerView(queue, _current.IndexOf(ep), live: false));
    }

    private void PaintFav() =>
        FavButton.Content = Store.IsFavorite(_series) ? "★  Nos favoritos" : "☆  Favoritar";

    private void Fav_Click(object sender, RoutedEventArgs e)
    {
        Store.ToggleFavorite(_series);
        PaintFav();
    }

    private void Trailer_Click(object sender, RoutedEventArgs e)
    {
        if (_trailer != null) DetailView.OpenTrailer(_trailer);
    }

    private void Back_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.Back();
}
