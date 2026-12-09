using System.Windows;
using System.Windows.Media;

namespace KyfRev.Presentation.Wpf.Reading;

/// <summary>Une pilule : le morceau d'un trou sur une ligne du texte, dans la couche qui le dessine.</summary>
/// <param name="Key">Le nom du trou.</param>
/// <param name="Place">Sa place dans la couche.</param>
/// <param name="IsPassage">Le trou cache un passage surligné (ambre pâle) ; sinon du gras (vert pâle).</param>
internal sealed record HolePill(string Key, Rect Place, bool IsPassage);

/// <summary>
/// Les trous de la révision, dessinés en pilules par-dessus le texte (rangée 43A). Le texte caché garde sa place et devient
/// transparent ; c'est cette couche qui le couvre, d'un rectangle aux coins arrondis de la largeur exacte du texte. Afficher
/// un trou retire sa pilule sans toucher à la mise en page : une couche de plus, qui ne porte que les pilules qui partent,
/// s'efface alors en fondu. La couche ne prend ni la souris ni le clavier : le texte dessous répond comme avant.
/// </summary>
internal sealed class HolePillsLayer : FrameworkElement
{
    /// <summary>Le rayon des coins, borné par la demi-hauteur de la pilule.</summary>
    internal const double Radius = 9;

    /// <summary>De combien l'anneau du prochain trou déborde de sa pilule.</summary>
    internal const double RingGap = 2;

    private static DependencyProperty Paint(string name) =>
        DependencyProperty.Register(name, typeof(Brush), typeof(HolePillsLayer), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly DependencyProperty BoldFillProperty = Paint(nameof(BoldFillProperty));
    private static readonly DependencyProperty BoldLineProperty = Paint(nameof(BoldLineProperty));
    private static readonly DependencyProperty BoldPointedProperty = Paint(nameof(BoldPointedProperty));
    private static readonly DependencyProperty PassageFillProperty = Paint(nameof(PassageFillProperty));
    private static readonly DependencyProperty PassageLineProperty = Paint(nameof(PassageLineProperty));
    private static readonly DependencyProperty PassagePointedProperty = Paint(nameof(PassagePointedProperty));
    private static readonly DependencyProperty RingProperty = Paint(nameof(RingProperty));

    private IReadOnlyList<HolePill> _pills = [];

    public HolePillsLayer()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        // Les couleurs des pastilles du design system : le vert pâle d'une fiche pour le gras, l'ambre pâle d'un passage.
        SetResourceReference(BoldFillProperty, "Kyf.Brush.PillSheetBackground");
        SetResourceReference(BoldLineProperty, "Kyf.Brush.Selection");
        SetResourceReference(BoldPointedProperty, "Kyf.Brush.MarkerSheet");
        SetResourceReference(PassageFillProperty, "Kyf.Brush.PillPassageBackground");
        SetResourceReference(PassageLineProperty, "Kyf.Brush.Highlight");
        SetResourceReference(PassagePointedProperty, "Kyf.Brush.MarkerPassage");
        SetResourceReference(RingProperty, "Kyf.Brush.Focus");
    }

    /// <summary>Les pilules dessinées.</summary>
    internal IReadOnlyList<HolePill> Pills => _pills;

    /// <summary>Le trou qu'Entrée, 1 ou 2 afficheront : il porte l'anneau de focus.</summary>
    internal string? Next { get; private set; }

    /// <summary>Le trou sous la souris : son filet prend la couleur du marqueur.</summary>
    internal string? Pointed { get; private set; }

    /// <summary>Change ce qui est dessiné.</summary>
    public void Show(IReadOnlyList<HolePill> pills, string? next, string? pointed)
    {
        if (ReferenceEquals(pills, _pills) && next == Next && pointed == Pointed)
        {
            return;
        }
        _pills = pills;
        Next = next;
        Pointed = pointed;
        InvalidateVisual();
    }

    /// <summary>Le pinceau du fond d'une pilule, pour les essais.</summary>
    internal Brush? FillOf(HolePill pill) => (Brush?)GetValue(pill.IsPassage ? PassageFillProperty : BoldFillProperty);

    protected override void OnRender(DrawingContext drawingContext)
    {
        var ring = GetValue(RingProperty) is Brush focus ? new Pen(focus, 2) : null;
        foreach (var pill in _pills)
        {
            var pointed = pill.Key == Pointed;
            var line = (Brush?)GetValue(pointed
                ? pill.IsPassage ? PassagePointedProperty : BoldPointedProperty
                : pill.IsPassage ? PassageLineProperty : BoldLineProperty);
            var thickness = pointed ? 1.5 : 1;
            var place = pill.Place;
            var inner = Rect.Inflate(place, -thickness / 2, -thickness / 2);
            var radius = Math.Min(Radius, place.Height / 2);
            drawingContext.DrawRoundedRectangle(FillOf(pill), line is null ? null : new Pen(line, thickness), inner, radius, radius);
            if (pill.Key == Next && ring is not null)
            {
                var around = Rect.Inflate(place, RingGap, RingGap);
                drawingContext.DrawRoundedRectangle(null, ring, around, radius + RingGap, radius + RingGap);
            }
        }
    }
}
