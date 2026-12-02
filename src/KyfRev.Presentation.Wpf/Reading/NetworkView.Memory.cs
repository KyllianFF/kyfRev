using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Reading;

/// <remarks>
/// Refaire de mémoire (rangée 34C). En révision, un schéma dont le bloc porte la ligne <c>reviser: de-memoire</c> ne se montre
/// pas d'emblée : un bandeau dit que la fiche demande de le reconstruire, avec « Reconstruire de mémoire », qui ouvre la copie
/// à remplir, et « Voir le schéma », qui le montre sans le refaire. Sans cette ligne, ou hors révision, rien ne change.
/// </remarks>
internal sealed partial class NetworkView
{
    private Border? _memoryBand;
    private bool _memoryShown;

    /// <summary>Ouvre la reconstruction de mémoire de ce schéma ; la fiche le règle.</summary>
    internal Action? RebuildFromMemory { get; set; }

    /// <summary>Le bandeau « À refaire de mémoire » est montré à la place du schéma.</summary>
    internal bool ShowsMemoryBand => _memoryBand is not null && Child == _memoryBand;

    /// <summary>La fiche, en révision, demande de refaire ce schéma de mémoire, et il n'a pas encore été montré.</summary>
    private bool AsksFromMemory => Masking && !_memoryShown && NetworkBlock.FromMemoryOf(Source);

    /// <summary>« Voir le schéma » : il se montre, sans être refait ; jusqu'à la prochaine révision.</summary>
    internal void ShowSchemaAnyway()
    {
        _memoryShown = true;
        Redraw();
    }

    /// <summary>Le bandeau, à la place du schéma : la fiche n'y a aucun champ caché tant qu'il reste là.</summary>
    private void ShowMemoryBand()
    {
        _memoryBand ??= BuildMemoryBand();
        AutomationProperties.SetName(this, NetworkText.FromMemoryTitle);
        Cursor = null;
        ToolTip = null;
        Child = _memoryBand;
        TakeFields([]);
    }

    private Border BuildMemoryBand()
    {
        var title = new TextBlock { Text = NetworkText.FromMemoryTitle, TextWrapping = TextWrapping.Wrap };
        title.SetResourceReference(StyleProperty, "Kyf.Text.BodyStrong");
        var text = new TextBlock { Text = NetworkText.FromMemoryText, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 10) };
        text.SetResourceReference(StyleProperty, "Kyf.Text.Secondary");
        var rebuild = new Button { Content = NetworkText.FromMemoryButton, Margin = new Thickness(0, 0, 8, 6) };
        rebuild.SetResourceReference(StyleProperty, "Kyf.Button.Primary");
        rebuild.Click += (_, _) => RebuildFromMemory?.Invoke();
        var show = new Button { Content = NetworkText.ShowSchemaAnyway, Margin = new Thickness(0, 0, 0, 6) };
        show.Click += (_, _) => ShowSchemaAnyway();
        var buttons = new WrapPanel { Children = { rebuild, show } };
        var band = new Border
        {
            Child = new StackPanel { Children = { title, text, buttons } },
            Padding = new Thickness(16, 14, 16, 10),
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
        };
        band.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.SurfaceAlt");
        band.SetResourceReference(Border.BorderBrushProperty, "Kyf.Brush.Divider");
        AutomationProperties.SetName(band, NetworkText.FromMemoryTitle);
        AutomationProperties.SetHelpText(band, NetworkText.FromMemoryText);
        return band;
    }

    /// <summary>Le bouton « Reconstruire de mémoire » du bandeau, pour les essais.</summary>
    internal Button? MemoryRebuildButton => (_memoryBand?.Child as StackPanel)?.Children.OfType<WrapPanel>().FirstOrDefault()?.Children.OfType<Button>().FirstOrDefault();
}
