using System.Windows;
using System.Windows.Documents;

namespace KyfRev.Presentation.Wpf.Reading;

/// <summary>
/// L'ancre de position dans la lecture (<see cref="SheetAnchor"/>) : relevée sur les paragraphes du texte (ceux des listes,
/// des tableaux et des citations compris, les titres et le code aussi), et retrouvée pour y amener la vue, d'un coup. Les
/// hauts se comptent depuis le haut de la vue, dans ses unités, avant son zoom.
/// </summary>
internal sealed partial class SheetDocumentViewer
{
    /// <summary>
    /// Les blocs de texte du document, dans l'ordre : pas l'en-tête de la fiche (l'éditeur ne l'a pas), ni la ligne qui dit
    /// qu'un schéma se lit en texte, ni ce qui n'a pas de lettre ni de chiffre.
    /// </summary>
    internal IReadOnlyList<(string Key, Paragraph Block)> TextBlocks()
    {
        var found = new List<(string, Paragraph)>();
        if (Document is { } document)
        {
            Collect(document.Blocks, found);
        }
        return found;
    }

    private static readonly string DiagramNoteKey = SheetAnchor.KeyOf(KyfRev.Presentation.Wpf.Pages.ReadingText.DiagramAsText);

    private static void Collect(IEnumerable<Block> blocks, List<(string, Paragraph)> found)
    {
        foreach (var block in blocks)
        {
            switch (block)
            {
                case Paragraph paragraph when !ReferenceEquals(paragraph.Tag, SheetHeaderMark):
                    var key = SheetAnchor.KeyOf(new TextRange(paragraph.ContentStart, paragraph.ContentEnd).Text);
                    if (key.Length > 0 && key != DiagramNoteKey)
                    {
                        found.Add((key, paragraph));
                    }
                    break;
                case List list:
                    foreach (var item in list.ListItems)
                    {
                        Collect(item.Blocks, found);
                    }
                    break;
                case Table table:
                    foreach (var cell in table.RowGroups.SelectMany(group => group.Rows).SelectMany(row => row.Cells))
                    {
                        Collect(cell.Blocks, found);
                    }
                    break;
                case Section section:
                    Collect(section.Blocks, found);
                    break;
            }
        }
    }

    /// <summary>Le haut de la première ligne d'un bloc, depuis le haut de la vue ; NaN s'il n'est pas encore mis en page.</summary>
    internal double TopOf(Paragraph block)
    {
        ArgumentNullException.ThrowIfNull(block);
        var line = block.ContentStart.GetCharacterRect(LogicalDirection.Forward);
        if (line.IsEmpty || !double.IsFinite(line.Top))
        {
            return double.NaN;
        }
        var scope = _scroller?.Content as UIElement;
        return line.Top + (scope is not null && scope.IsDescendantOf(this) ? scope.TranslatePoint(default, this).Y : 0);
    }

    /// <summary>L'ancre de la vue : le bloc de texte en haut, et son haut ; rien sans texte à l'écran.</summary>
    internal SheetAnchor? AnchorAt()
    {
        if (_built is null || _scroller is null || !IsVisible)
        {
            return null;
        }
        UpdateLayout();
        return SheetAnchor.Pick([.. TextBlocks().Select(block => (block.Key, TopOf(block.Block)))], ActualHeight);
    }

    /// <summary>
    /// Amène d'un coup le bloc de l'ancre au haut qu'elle dit, la suite du texte mise en page d'abord. En haut de la fiche,
    /// ou tout en bas, la vue ne peut pas toujours aller jusque-là.
    /// </summary>
    /// <returns>Le haut où le bloc est arrivé ; rien s'il n'y a pas de bloc à retrouver, ou pas encore de vue.</returns>
    internal double? GoToAnchor(SheetAnchor anchor) => BlockOf(anchor) is { } block ? Bring(block, anchor.Offset) : null;

    /// <summary>
    /// Amène d'un coup la première ligne du bloc à <paramref name="top"/> du haut de la vue, aussi près qu'elle le peut.
    /// </summary>
    /// <returns>Le haut où elle est arrivée ; rien si le bloc n'est pas mis en page.</returns>
    internal double? Bring(Paragraph block, double top)
    {
        if (_scroller is not { } scroller || TopOf(block) is var now && double.IsNaN(now))
        {
            return null;
        }
        // Un trajet en cours, ou un endroit à reprendre après une relecture, ne le déplace plus ensuite.
        StopGliding();
        _restoreOffset = null;
        scroller.ScrollToVerticalOffset(scroller.VerticalOffset + now - top);
        UpdateLayout();
        return TopOf(block);
    }

    /// <summary>Où est le bloc de l'ancre, sans rien faire défiler : son haut depuis le haut de la vue ; rien sans lui.</summary>
    internal double? TopOfAnchor(SheetAnchor anchor) =>
        BlockOf(anchor) is { } block && TopOf(block) is var top && !double.IsNaN(top) ? top : null;

    /// <summary>Le bloc de l'ancre, la suite du texte mise en page d'abord ; rien sans vue ou sans texte.</summary>
    internal Paragraph? BlockOf(SheetAnchor anchor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        if (_built is not { } built || _scroller is null || !IsVisible)
        {
            return null;
        }
        built.Complete();
        UpdateLayout();
        var blocks = TextBlocks();
        var found = anchor.FindIn([.. blocks.Select(block => block.Key)]);
        return found < 0 ? null : blocks[found].Block;
    }
}
