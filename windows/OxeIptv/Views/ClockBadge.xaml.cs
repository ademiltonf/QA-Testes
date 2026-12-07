using System.Globalization;
using System.Windows.Controls;
using System.Windows.Threading;

namespace OxeIptv.Views;

/// <summary>Relógio com hora e data atualizadas.</summary>
public partial class ClockBadge : UserControl
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private static readonly CultureInfo Br = new("pt-BR");

    public ClockBadge()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => Update();
        Loaded += (_, _) => { Update(); _timer.Start(); };
        Unloaded += (_, _) => _timer.Stop();
    }

    private void Update()
    {
        var now = DateTime.Now;
        TimeText.Text = now.ToString("HH:mm", Br);
        DateText.Text = now.ToString("ddd, dd/MM", Br);
    }
}
