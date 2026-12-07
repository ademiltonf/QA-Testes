using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using LibVLCSharp.Shared;
using OxeIptv.Core;
using MediaPlayer = LibVLCSharp.Shared.MediaPlayer;

namespace OxeIptv.Views;

/// <summary>
/// Player com o motor do VLC.
/// Teclas: Espaço pausa · ← → voltam/avançam 10s (filmes) · ↑ ↓ trocam de canal · F tela cheia · Esc sai.
/// </summary>
public partial class PlayerView : UserControl
{
    private static LibVLC? _vlc;
    private static LibVLC Vlc => _vlc ??= new LibVLC("--network-caching=1500", "--no-video-title-show");

    private readonly List<PlayItem> _queue;
    private int _index;
    private readonly bool _live;
    private MediaPlayer? _player;
    private Media? _media;
    private bool _dragging;
    private bool _stopped;
    private readonly DispatcherTimer _tick = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly DispatcherTimer _hide = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly DispatcherTimer _statusTimer = new() { Interval = TimeSpan.FromSeconds(4) };
    private Window? _overlayWindow;

    public PlayerView(List<PlayItem> queue, int index, bool live)
    {
        InitializeComponent();
        _queue = queue;
        _index = Math.Clamp(index, 0, Math.Max(0, queue.Count - 1));
        _live = live;

        _tick.Tick += (_, _) => UpdateTime();
        _hide.Tick += (_, _) => HideControls();
        _statusTimer.Tick += (_, _) => { StatusBox.Visibility = Visibility.Collapsed; _statusTimer.Stop(); };

        VolumeSlider.Value = Store.Data.Volume;
        SeekRow.Visibility = live ? Visibility.Collapsed : Visibility.Visible;
        PrevButton.Visibility = NextButton.Visibility = queue.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        HintText.Text = live ? "↑ ↓ trocam de canal · F tela cheia · Esc volta" : "Espaço pausa · ← → 10 segundos · F tela cheia · Esc volta";

        Loaded += OnLoaded;
        Video.Loaded += (_, _) => Start();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Focusable = true;
        Focus();
        MainWindow.Instance.PreviewKeyDown += OnKey;
        // O vídeo desenha os controles numa janela própria: as teclas dela também contam
        _overlayWindow = Window.GetWindow(Overlay);
        if (_overlayWindow != null && _overlayWindow != MainWindow.Instance) _overlayWindow.PreviewKeyDown += OnKey;
        ShowControls();
    }

    private void Start()
    {
        if (_player != null || _stopped) return;
        _player = new MediaPlayer(Vlc) { Volume = (int)VolumeSlider.Value };
        _player.Playing += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            PlayButton.Content = "⏸";
            if (StatusText.Text == "Carregando…") StatusBox.Visibility = Visibility.Collapsed;
        });
        _player.Paused += (_, _) => Dispatcher.BeginInvoke(() => PlayButton.Content = "▶");
        _player.EncounteredError += (_, _) => Dispatcher.BeginInvoke(() =>
            ShowStatus("Não foi possível reproduzir este vídeo.\nO link pode estar fora do ar.", keep: true));
        _player.EndReached += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (!_live && _index < _queue.Count) Store.RemoveProgress(_queue[_index].Url);
            if (!_live && _index < _queue.Count - 1) Change(1); // próximo episódio
        });
        Video.MediaPlayer = _player;
        _tick.Start();
        PlayCurrent();
    }

    private void PlayCurrent()
    {
        if (_player == null || _queue.Count == 0) return;
        var item = _queue[_index];
        TitleText.Text = _live ? $"{_index + 1}. {item.Title}" : item.Title;
        PaintFav();

        var old = _media;
        _media = new Media(Vlc, new Uri(item.Url));
        _media.AddOption(":http-user-agent=" + Http.UserAgent);

        // Continuar de onde parou
        var resume = _live ? null : Store.GetProgress(item.Url);
        if (resume != null)
        {
            _media.AddOption($":start-time={resume.Position / 1000}");
            ShowStatus($"Continuando de {Util.FormatTime(resume.Position)}");
        }
        else ShowStatus("Carregando…");

        _player.Play(_media);
        old?.Dispose();
        ShowControls();
    }

    private void SaveProgress()
    {
        if (_live || _player == null || _index >= _queue.Count) return;
        try { Store.SaveProgress(_queue[_index], _player.Time, _player.Length); } catch { }
    }

    private void Change(int delta)
    {
        if (_queue.Count < 2) return;
        SaveProgress();
        _index = (_index + delta + _queue.Count) % _queue.Count;
        PlayCurrent();
    }

    /// <summary>Para o vídeo e libera o motor (chamado ao sair da tela).</summary>
    public void Stop()
    {
        if (_stopped) return;
        _stopped = true;
        SaveProgress();
        _tick.Stop();
        _hide.Stop();
        MainWindow.Instance.PreviewKeyDown -= OnKey;
        if (_overlayWindow != null && _overlayWindow != MainWindow.Instance) _overlayWindow.PreviewKeyDown -= OnKey;
        Mouse.OverrideCursor = null;
        Store.Data.Volume = (int)VolumeSlider.Value;
        Store.Save();
        var p = _player;
        var m = _media;
        _player = null;
        _media = null;
        Video.MediaPlayer = null;
        // Parar o VLC fora da tela evita travar a janela
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { p?.Stop(); p?.Dispose(); m?.Dispose(); } catch { }
        });
    }

    private void UpdateTime()
    {
        if (_player == null || _live) return;
        var len = _player.Length;
        if (len <= 0) return;
        if (!_dragging)
        {
            Seek.Maximum = len;
            Seek.Value = Math.Max(0, _player.Time);
        }
        TimeText.Text = Util.FormatTime((long)Seek.Value);
        LengthText.Text = Util.FormatTime(len);
    }

    private void ShowStatus(string text, bool keep = false)
    {
        StatusText.Text = text;
        StatusBox.Visibility = Visibility.Visible;
        _statusTimer.Stop();
        if (!keep && text != "Carregando…") _statusTimer.Start();
    }

    private void ShowControls()
    {
        Controls.Visibility = Visibility.Visible;
        Mouse.OverrideCursor = null;
        _hide.Stop();
        _hide.Start();
    }

    private void HideControls()
    {
        _hide.Stop();
        if (_dragging) return;
        Controls.Visibility = Visibility.Collapsed;
        if (MainWindow.Instance.IsFullScreen) Mouse.OverrideCursor = Cursors.None;
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (_stopped) return;
        switch (e.Key)
        {
            case Key.Escape:
            case Key.BrowserBack:
                if (MainWindow.Instance.IsFullScreen) MainWindow.Instance.ToggleFullScreen();
                else MainWindow.Instance.Back();
                break;
            case Key.Space:
            case Key.MediaPlayPause:
                TogglePause();
                break;
            case Key.F:
            case Key.F11:
                MainWindow.Instance.ToggleFullScreen();
                break;
            case Key.Up:
            case Key.PageUp:
                if (_live) Change(1); else ChangeVolume(5);
                break;
            case Key.Down:
            case Key.PageDown:
                if (_live) Change(-1); else ChangeVolume(-5);
                break;
            case Key.Right:
                if (!_live && _player != null) _player.Time = Math.Min(_player.Length, _player.Time + 10_000);
                else if (_live) Change(1);
                break;
            case Key.Left:
                if (!_live && _player != null) _player.Time = Math.Max(0, _player.Time - 10_000);
                else if (_live) Change(-1);
                break;
            default:
                return;
        }
        e.Handled = true;
        ShowControls();
    }

    private void ChangeVolume(int delta) => VolumeSlider.Value = Math.Clamp(VolumeSlider.Value + delta, 0, 100);

    private void TogglePause()
    {
        if (_player == null) return;
        if (_player.IsPlaying) _player.Pause();
        else _player.Play();
    }

    private void PaintFav()
    {
        var entry = _index < _queue.Count ? _queue[_index].Entry : null;
        FavButton.Visibility = entry != null ? Visibility.Visible : Visibility.Collapsed;
        if (entry != null) FavButton.Content = Store.IsFavorite(entry) ? "★" : "☆";
    }

    // ---------------- Botões e mouse ----------------
    private void Overlay_MouseMove(object sender, MouseEventArgs e) => ShowControls();

    private void Overlay_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) MainWindow.Instance.ToggleFullScreen();
        ShowControls();
    }

    private void Back_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.Back();
    private void Play_Click(object sender, RoutedEventArgs e) => TogglePause();
    private void Prev_Click(object sender, RoutedEventArgs e) => Change(-1);
    private void Next_Click(object sender, RoutedEventArgs e) => Change(1);
    private void FullScreen_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.ToggleFullScreen();

    private void Fav_Click(object sender, RoutedEventArgs e)
    {
        var entry = _index < _queue.Count ? _queue[_index].Entry : null;
        if (entry == null) return;
        var added = Store.ToggleFavorite(entry);
        ShowStatus(added ? "Adicionado aos favoritos ★" : "Removido dos favoritos");
        PaintFav();
    }

    private void Volume_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_player != null) _player.Volume = (int)e.NewValue;
    }

    private void Seek_MouseDown(object sender, MouseButtonEventArgs e) => _dragging = true;

    private void Seek_MouseUp(object sender, MouseButtonEventArgs e)
    {
        _dragging = false;
        if (_player != null) _player.Time = (long)Seek.Value;
        ShowControls();
    }
}
