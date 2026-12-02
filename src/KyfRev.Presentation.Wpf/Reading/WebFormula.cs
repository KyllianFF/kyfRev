using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Editing;

namespace KyfRev.Presentation.Wpf.Reading;

/// <summary>
/// Une formule que WpfMath ne sait pas dessiner : la page cachée la compose avec KaTeX, à la taille et dans la couleur du
/// texte, et en fait une image, comme d'un schéma. Tant qu'elle n'est pas là, ou si la formule est fausse, sa source se lit,
/// avec son avis. Elle se redessine quand la couleur du texte change (un autre thème).
/// </summary>
internal sealed class WebFormula : Border
{
    private static readonly DependencyProperty InkProperty = DependencyProperty.Register(
        "Ink", typeof(Brush), typeof(WebFormula), new PropertyMetadata(null, OnInkChanged));

    private readonly IMermaidEngine _engine;
    private readonly string _tex;
    private readonly bool _block;
    private readonly double _size;
    private readonly UIElement _text;
    private readonly Image _image = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, SnapsToDevicePixels = true };
    private string? _asked;
    private int _request;

    /// <param name="engine">La page cachée.</param>
    /// <param name="source">La formule, telle qu'écrite dans la fiche.</param>
    /// <param name="block">Sur sa propre ligne.</param>
    /// <param name="size">La taille du texte, en pixels.</param>
    /// <param name="text">Ce qui se lit tant qu'elle n'est pas dessinée.</param>
    /// <param name="color">La couleur du texte là où elle se pose ; rien si elle ne se sait pas encore.</param>
    public WebFormula(IMermaidEngine engine, string source, bool block, double size, UIElement text, string? color)
    {
        _engine = engine;
        _tex = ChemicalFormula.Expand(source);
        _block = block;
        _size = size;
        _text = text;
        AutomationProperties.SetName(_image, source);
        // Une image deux fois plus fine que l'écran : réduite davantage (l'aperçu d'une feuille), un trait fin ne disparaît pas.
        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
        Child = text;
        // Sans couleur connue, le dessin attend celle de l'endroit où la formule se pose.
        Drawn = color is null ? Task.CompletedTask : DrawAsync(color);
        SetResourceReference(InkProperty, DesignKeys.Brush(ColorRole.Text));
    }

    /// <summary>Se termine quand le premier dessin est fait, venu ou non.</summary>
    public Task Drawn { get; }

    /// <summary>L'image a remplacé la source : la mise en page est à refaire.</summary>
    public Action? Grew { get; init; }

    /// <summary>La formule est dessinée.</summary>
    internal bool ShowsPicture => Child == _image;

    /// <summary>La couleur de l'image montrée, pour les essais ; rien tant qu'aucune ne l'est.</summary>
    internal string? Color { get; private set; }

    /// <summary>La couleur d'un pinceau, en <c>#rrggbb</c> ; rien sans couleur unie.</summary>
    internal static string? ColorOf(Brush? brush) => brush is SolidColorBrush { Color: var color }
        ? string.Create(CultureInfo.InvariantCulture, $"#{color.R:x2}{color.G:x2}{color.B:x2}")
        : null;

    private static void OnInkChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var formula = (WebFormula)sender;
        if (ColorOf(e.NewValue as Brush) is { } color && color != formula._asked)
        {
            _ = formula.DrawAsync(color);
        }
    }

    private async Task DrawAsync(string color)
    {
        var request = ++_request;
        _asked = color;
        var picture = await _engine.DrawFormulaAsync(_tex, _block, _size, color).ConfigureAwait(true);
        if (request != _request)
        {
            return;
        }
        if (picture is null)
        {
            Child = _text;
            return;
        }
        try
        {
            using var stream = new MemoryStream(picture.Png.ToArray());
            _image.Source = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            _image.MaxWidth = picture.Width;
            Color = color;
            Child = _image;
            Grew?.Invoke();
        }
        catch (Exception problem) when (problem is NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException)
        {
            Child = _text;
        }
    }
}
