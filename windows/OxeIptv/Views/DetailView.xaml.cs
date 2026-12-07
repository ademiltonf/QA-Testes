using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using OxeIptv.Core;

namespace OxeIptv.Views;

/// <summary>Detalhes do filme antes do play: sinopse, ano, nota, elenco e trailer.</summary>
public partial class DetailView : UserControl
{
    private readonly Entry _movie;
    private string? _trailer;

    public DetailView(Entry movie)
    {
        InitializeComponent();
        _movie = movie;
        TitleText.Text = movie.Name;
        Img.SetUrl(Poster, movie.Image);
        Loaded += OnLoaded;
        LoadInfo();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PaintPlay();
        PaintFav();
        PlayButton.Focus();
    }

    private async void LoadInfo()
    {
        var info = await Repository.InfoAsync(_movie);
        Meta.Text = string.Join("   ·   ", new[] { info?.Year, info?.Duration, info?.Genre, info?.Rating != null ? "★ " + info.Rating : null }
            .Where(s => !string.IsNullOrWhiteSpace(s)));
        Plot.Text = info?.Plot ?? "Sinopse não disponível nesta lista.";
        Credits.Text = string.Join("\n", new[]
        {
            info?.Director != null ? "Direção: " + info.Director : null,
            info?.Cast != null ? "Elenco: " + info.Cast : null
        }.Where(s => s != null));
        Img.SetBigUrl(Backdrop, info?.Backdrop ?? info?.Poster ?? _movie.Image);
        if (_movie.Image == null && info?.Poster != null) Img.SetUrl(Poster, info.Poster);
        _trailer = info?.Trailer;
        TrailerButton.Visibility = _trailer != null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PaintPlay()
    {
        var p = Store.GetProgress(_movie.Url ?? "");
        PlayButton.Content = p != null ? $"▶  Continuar de {Util.FormatTime(p.Position)}" : "▶  Assistir";
        RestartButton.Visibility = p != null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PaintFav() =>
        FavButton.Content = Store.IsFavorite(_movie) ? "★  Nos favoritos" : "☆  Favoritar";

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        var item = new PlayItem { Title = _movie.Name, Url = _movie.Url ?? "", Image = _movie.Image, Entry = _movie };
        MainWindow.Instance.Nav(new PlayerView(new List<PlayItem> { item }, 0, live: false));
    }

    private void Restart_Click(object sender, RoutedEventArgs e)
    {
        Store.RemoveProgress(_movie.Url ?? "");
        Play_Click(sender, e);
    }

    private void Trailer_Click(object sender, RoutedEventArgs e)
    {
        if (_trailer != null) OpenTrailer(_trailer);
    }

    /// <summary>Abre o trailer do YouTube no navegador.</summary>
    public static void OpenTrailer(string raw)
    {
        var s = raw.Trim();
        string id = s.Contains("v=") ? s.Split("v=")[1].Split('&')[0]
            : s.Contains("youtu.be/") ? s.Split("youtu.be/")[1].Split('?')[0]
            : s;
        try { Process.Start(new ProcessStartInfo("https://www.youtube.com/watch?v=" + id) { UseShellExecute = true }); }
        catch { MessageBox.Show("Não foi possível abrir o navegador.", "OXEIPTVPLAYER"); }
    }

    private void Fav_Click(object sender, RoutedEventArgs e)
    {
        Store.ToggleFavorite(_movie);
        PaintFav();
    }

    private void Back_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.Back();
}
