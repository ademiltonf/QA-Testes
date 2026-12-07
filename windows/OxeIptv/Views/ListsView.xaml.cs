using System.Windows;
using System.Windows.Controls;
using OxeIptv.Core;

namespace OxeIptv.Views;

/// <summary>Trocar, adicionar e remover listas.</summary>
public partial class ListsView : UserControl
{
    public ListsView()
    {
        InitializeComponent();
        Loaded += (_, _) => Reload();
    }

    private void Reload() => Accounts.ItemsSource = Store.Data.Accounts.ToList();

    private void Use_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not Account a) return;
        Store.SetActive(a.Id);
        Repository.Open(a);
        MainWindow.Instance.Reset(new HomeView());
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not Account a) return;
        var ok = MessageBox.Show($"Remover a lista \"{a.Name}\"?", "OXEIPTVPLAYER", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (ok != MessageBoxResult.Yes) return;
        var wasActive = Repository.Account?.Id == a.Id;
        Store.RemoveAccount(a);
        if (Store.Data.Accounts.Count == 0)
        {
            Repository.Close();
            MainWindow.Instance.Reset(new WelcomeView());
            return;
        }
        if (wasActive) Repository.Close();
        Reload();
    }

    private void Add_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.Nav(new LoginView());
    private void Back_Click(object sender, RoutedEventArgs e) => MainWindow.Instance.Back();
}
