using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace KyfRev.Presentation.Wpf.Editing;

/// <summary>
/// L'image d'une page du moteur web, qui prend sa place sous un dialogue : le moteur a sa propre fenêtre, toujours au premier
/// plan, et il se cache le temps que le dialogue est ouvert.
/// </summary>
internal static class EnginePicture
{
    /// <summary>
    /// Le temps laissé au moteur pour peindre sa page. Une page saine y met le plus souvent moins de deux dixièmes de seconde,
    /// mais près d'une demi-seconde pour un grand schéma qui vient de s'ouvrir, et davantage sur un poste lent : lui couper
    /// court montrerait un fond vide sous le dialogue. Une page figée, elle, ne répond pas, et le dialogue resterait derrière le
    /// moteur en l'attendant. Passé ce temps, le moteur se cache sans image : le fond du thème paraît à sa place. Une page que
    /// l'on sait déjà muette n'est pas attendue du tout.
    /// </summary>
    public static readonly TimeSpan Patience = TimeSpan.FromSeconds(1);

    /// <summary>
    /// L'image de la page, ou rien si le moteur ne la rend pas à temps, n'est pas ouvert, ou s'est arrêté. Une image en retard
    /// n'est plus attendue : le moteur, caché, ne la rend qu'une fois remontré, quand il n'y a plus rien à remplacer.
    /// </summary>
    /// <param name="view">Le moteur.</param>
    /// <param name="patience">Le temps qui lui est laissé.</param>
    public static async Task<BitmapSource?> TakeAsync(WebView2 view, TimeSpan patience)
    {
        ArgumentNullException.ThrowIfNull(view);
        var taking = PaintAsync(view);
        return await Task.WhenAny(taking, Task.Delay(patience)).ConfigureAwait(true) == taking ? await taking.ConfigureAwait(true) : null;
    }

    /// <summary>
    /// La page peinte. Une erreur du moteur est prise ici, même quand plus personne n'attend l'image : elle ne remonte jamais
    /// seule.
    /// </summary>
    private static async Task<BitmapSource?> PaintAsync(WebView2 view)
    {
        try
        {
            if (view.CoreWebView2 is not { } web)
            {
                return null;
            }
            using var png = new MemoryStream();
            await web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, png).ConfigureAwait(true);
            png.Position = 0;
            return BitmapFrame.Create(png, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        }
        catch (Exception problem) when (problem is COMException or InvalidOperationException or ObjectDisposedException or NotSupportedException or FileFormatException)
        {
            // Le moteur s'est arrêté entre-temps, ou n'a rien peint : le dialogue se montre sans l'image de la page.
            return null;
        }
    }
}
