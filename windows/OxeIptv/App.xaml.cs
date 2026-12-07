using System.Windows;

namespace OxeIptv;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Prepara o motor de vídeo do VLC
        LibVLCSharp.Shared.Core.Initialize();
        DispatcherUnhandledException += (_, ev) =>
        {
            MessageBox.Show("Ocorreu um erro: " + ev.Exception.Message, "OXEIPTVPLAYER");
            ev.Handled = true;
        };
        base.OnStartup(e);
    }
}
