using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using OxeIptv.Core;
using OxeIptv.Views;

namespace OxeIptv;

/// <summary>Janela única: troca de tela como num app de TV (com "voltar").</summary>
public partial class MainWindow : Window
{
    public static MainWindow Instance { get; private set; } = null!;
    private readonly Stack<UserControl> _back = new();
    private WindowState _oldState;
    private WindowStyle _oldStyle;
    public bool IsFullScreen { get; private set; }

    public MainWindow()
    {
        InitializeComponent();
        Instance = this;
        Loaded += (_, _) => Reset(Store.ActiveAccount() != null ? new HomeView() : new WelcomeView());
        PreviewKeyDown += OnKey;
    }

    /// <summary>Abre uma tela nova (a atual fica guardada para o "voltar").</summary>
    public void Nav(UserControl view)
    {
        if (Host.Content is UserControl current) _back.Push(current);
        Host.Content = view;
    }

    /// <summary>Abre uma tela apagando o histórico.</summary>
    public void Reset(UserControl view)
    {
        if (Host.Content is PlayerView p) p.Stop();
        _back.Clear();
        Host.Content = view;
    }

    public void Back()
    {
        if (Host.Content is PlayerView p) p.Stop();
        if (IsFullScreen) ToggleFullScreen();
        if (_back.Count > 0) Host.Content = _back.Pop();
    }

    public void ToggleFullScreen()
    {
        if (!IsFullScreen)
        {
            _oldState = WindowState;
            _oldStyle = WindowStyle;
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Normal; // garante cobrir a barra de tarefas
            WindowState = WindowState.Maximized;
            IsFullScreen = true;
        }
        else
        {
            WindowStyle = _oldStyle;
            WindowState = _oldState;
            IsFullScreen = false;
        }
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (Host.Content is PlayerView) return; // o player trata as próprias teclas
        if (e.Key == Key.Escape || e.Key == Key.BrowserBack)
        {
            if (_back.Count > 0) { Back(); e.Handled = true; }
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (Host.Content is PlayerView p) p.Stop();
        base.OnClosed(e);
    }
}
