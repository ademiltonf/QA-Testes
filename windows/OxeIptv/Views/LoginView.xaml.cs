using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using OxeIptv.Core;

namespace OxeIptv.Views;

/// <summary>Adicionar lista: Xtream Codes, link M3U ou arquivo M3U.</summary>
public partial class LoginView : UserControl
{
    private bool _xtream;

    public LoginView()
    {
        InitializeComponent();
        Loaded += (_, _) => OptXtream.Focus();
    }

    private void ShowForm(bool xtream)
    {
        _xtream = xtream;
        Options.Visibility = Visibility.Collapsed;
        Form.Visibility = Visibility.Visible;
        FormTitle.Text = xtream ? "Xtream Codes" : "Lista M3U (link)";
        XtreamFields.Visibility = xtream ? Visibility.Visible : Visibility.Collapsed;
        UrlInput.Visibility = xtream ? Visibility.Collapsed : Visibility.Visible;
        Status.Text = "";
        NameInput.Focus();
    }

    private void OptXtream_Click(object sender, RoutedEventArgs e) => ShowForm(true);
    private void OptM3u_Click(object sender, RoutedEventArgs e) => ShowForm(false);

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        Form.Visibility = Visibility.Collapsed;
        Options.Visibility = Visibility.Visible;
        Status.Text = "";
    }

    private async void OptFile_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Listas M3U (*.m3u;*.m3u8;*.txt)|*.m3u;*.m3u8;*.txt|Todos os arquivos|*.*" };
        if (dlg.ShowDialog() != true) return;
        var acc = new Account { Kind = "m3u_file", Name = System.IO.Path.GetFileNameWithoutExtension(dlg.FileName) };
        acc.FilePath = Store.PlaylistFileFor(acc.Id);
        try
        {
            File.Copy(dlg.FileName, acc.FilePath, true);
        }
        catch (Exception ex)
        {
            Status.Text = "Não foi possível abrir o arquivo: " + ex.Message;
            return;
        }
        await Connect(acc);
    }

    private async void Enter_Click(object sender, RoutedEventArgs e)
    {
        var name = NameInput.Text.Trim();
        Account acc;
        if (_xtream)
        {
            if (ServerInput.Text.Trim() == "" || UserInput.Text.Trim() == "" || PassInput.Password.Trim() == "")
            {
                Status.Text = "Preencha servidor, usuário e senha.";
                return;
            }
            acc = new Account
            {
                Kind = "xtream",
                Name = name == "" ? "Xtream" : name,
                Server = ServerInput.Text.Trim(),
                Username = UserInput.Text.Trim(),
                Password = PassInput.Password.Trim()
            };
        }
        else
        {
            if (UrlInput.Text.Trim() == "") { Status.Text = "Cole o link da lista M3U."; return; }
            acc = new Account { Kind = "m3u_url", Name = name == "" ? "Minha lista" : name, Url = UrlInput.Text.Trim() };
        }
        await Connect(acc);
    }

    private async Task Connect(Account acc)
    {
        EnterButton.IsEnabled = false;
        Status.Foreground = (Brush)FindResource("OrangeLight");
        Status.Text = "Conectando…";
        try
        {
            Repository.Open(acc);
            await Repository.ValidateAsync();
            Store.AddAccount(acc);
            MainWindow.Instance.Reset(new HomeView());
        }
        catch (Exception ex)
        {
            Repository.Close();
            Status.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x5A, 0x4E));
            Status.Text = ex.Message;
        }
        finally
        {
            EnterButton.IsEnabled = true;
        }
    }
}
