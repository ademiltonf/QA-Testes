using System.Windows;
using System.Windows.Controls;

namespace OxeIptv.Views;

/// <summary>Primeira tela: papel de parede + "ADICIONAR IPTV".</summary>
public partial class WelcomeView : UserControl
{
    public WelcomeView()
    {
        InitializeComponent();
        Loaded += (_, _) => AddButton.Focus();
    }

    private void Add_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.Nav(new LoginView());
}
