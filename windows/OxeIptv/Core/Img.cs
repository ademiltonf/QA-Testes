using System.Collections.Concurrent;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace OxeIptv.Core;

/// <summary>
/// Carrega capas e logos da internet em segundo plano.
/// Uso no XAML: core:Img.Url="{Binding Image}" (capa pequena) ou core:Img.BigUrl (fundo grande).
/// </summary>
public static class Img
{
    public static readonly DependencyProperty UrlProperty = DependencyProperty.RegisterAttached(
        "Url", typeof(string), typeof(Img), new PropertyMetadata(null, (d, e) => Load(d, e.NewValue as string, 320)));

    public static readonly DependencyProperty BigUrlProperty = DependencyProperty.RegisterAttached(
        "BigUrl", typeof(string), typeof(Img), new PropertyMetadata(null, (d, e) => Load(d, e.NewValue as string, 1280)));

    public static string? GetUrl(DependencyObject o) => (string?)o.GetValue(UrlProperty);
    public static void SetUrl(DependencyObject o, string? v) => o.SetValue(UrlProperty, v);
    public static string? GetBigUrl(DependencyObject o) => (string?)o.GetValue(BigUrlProperty);
    public static void SetBigUrl(DependencyObject o, string? v) => o.SetValue(BigUrlProperty, v);

    private static readonly ConcurrentDictionary<string, BitmapImage?> Cache = new();
    private static readonly SemaphoreSlim Gate = new(8);

    private static async void Load(DependencyObject d, string? url, int width)
    {
        if (d is not Image img) return;
        img.Source = null;
        if (string.IsNullOrWhiteSpace(url)) return;
        var key = width + "|" + url;
        if (!Cache.TryGetValue(key, out var bmp))
        {
            bmp = await Fetch(url, width);
            Cache[key] = bmp;
        }
        // A imagem pode ter sido reaproveitada para outro item enquanto carregava
        var current = width > 400 ? GetBigUrl(img) : GetUrl(img);
        if (current == url) img.Source = bmp;
    }

    private static async Task<BitmapImage?> Fetch(string url, int width)
    {
        await Gate.WaitAsync();
        try
        {
            var bytes = await Http.Images.GetByteArrayAsync(url);
            return await Task.Run(() =>
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.DecodePixelWidth = width;
                b.StreamSource = new MemoryStream(bytes);
                b.EndInit();
                b.Freeze();
                return b;
            });
        }
        catch { return null; }
        finally { Gate.Release(); }
    }
}
