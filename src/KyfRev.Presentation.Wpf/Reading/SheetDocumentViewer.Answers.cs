using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Reading;

/// <remarks>
/// Taper sa réponse avant de la voir (rangées 33A à 33C). En révision, il suffit de taper : le trou qui a la main (le premier
/// encore masqué) devient un champ, à sa place dans la ligne ; Entrée compare et affiche, Entrée seule affiche comme avant,
/// Échap referme le champ sans rien afficher. La comparaison se pose sous le trou (sous son paragraphe, sous sa ligne de
/// commande, dans sa case ou au bout de l'élément de liste), avec des marques et une phrase que le lecteur d'écran dit. Rien
/// ne s'écrit dans la fiche : les réponses durent ce que dure la révision.
/// </remarks>
internal sealed partial class SheetDocumentViewer
{
    private const string AnswerSurface = "Kyf.Brush.SurfaceAlt";
    private const string FocusBrush = "Kyf.Brush.Focus";
    private const string SecondaryBrush = "Kyf.Brush.TextSecondary";
    private const string UiFont = "Kyf.Font.Ui";

    /// <summary>Ce qui marque un élément posé dans le document pour les réponses : la mise en pages et la lecture l'ignorent.</summary>
    internal static readonly object AnswerTag = new();

    /// <summary>La plus petite taille d'un texte caché par le champ : il ne prend presque plus de place, sans changer.</summary>
    private const double HiddenTextSize = 0.5;

    private readonly Dictionary<string, (HoleAnswer Answer, List<TextElement> Elements)> _results = new(StringComparer.Ordinal);
    private readonly List<TextElement> _orderMarks = [];
    private readonly Dictionary<Paragraph, object> _loosened = [];
    private OpenField? _field;

    /// <summary>Le champ ouvert sur un trou ; rien s'il n'y en a pas.</summary>
    internal TextBox? AnswerField => _field?.Box;

    /// <summary>Le trou où se tape la réponse ; rien sans champ ouvert.</summary>
    internal TextHole? AnsweredHole => _field?.Hole;

    /// <summary>Les comparaisons posées dans le document, par trou.</summary>
    internal IReadOnlyDictionary<string, FrameworkElement> AnswerViews =>
        _results.ToDictionary(result => result.Key, result => result.Value.Elements.OfType<BlockUIContainer>().Select(block => block.Child).Concat(result.Value.Elements.OfType<InlineUIContainer>().Select(inline => inline.Child)).OfType<FrameworkElement>().First(), StringComparer.Ordinal);

    /// <summary>Un champ ouvert : son trou, la boîte, ce qui la porte dans le document, et le texte caché qu'il remplace.</summary>
    private sealed record OpenField(TextHole Hole, TextBox Box, TextElement Holder, IReadOnlyList<Run> Shrunk);

    /// <summary>Taper un caractère dans le texte, en révision : le trou qui a la main devient un champ.</summary>
    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnPreviewTextInput(e);
        // La touche vient de répondre (voir OnConfidenceKey) : son caractère (« 1 », « & », « é »…) ne s'écrit pas en plus.
        if (_answeredByKey && e.OriginalSource is not TextBoxBase)
        {
            _answeredByKey = false;
            e.Handled = true;
            return;
        }
        // L'indice ouvert : la frappe va à son champ, chiffres compris, même si le clavier est resté sur le texte.
        if (!e.Handled && e.OriginalSource is not TextBoxBase && TypeInHint(e.Text))
        {
            e.Handled = true;
            return;
        }
        // Avant de voir (rangée 32D) : 1 et 2 disent « sûr » et « hésitant », et affichent le trou de la bulle ou le suivant ; ils
        // ne s'écrivent pas. Le caractère compte aussi : un clavier virtuel l'envoie sans touche.
        if (!e.Handled && e.OriginalSource is not TextBoxBase && Holes is { IsActive: true } && AnswerOf(e.Text) is { } typed)
        {
            e.Handled = true;
            Answer(typed);
            return;
        }
        if (!e.Handled && e.OriginalSource is not TextBoxBase && e.Text is [var first, ..] && !char.IsControl(first) && !char.IsWhiteSpace(first) && OpenAnswer(e.Text))
        {
            e.Handled = true;
        }
    }

    /// <summary>Ouvre le champ sur le trou qui a la main, avec ce qui vient d'être tapé ; rend faux s'il n'y a rien à taper.</summary>
    internal bool OpenAnswer(string typed) =>
        Holes is { IsActive: true, Hidden: [var hole, ..] } && OpenAnswer(typed, hole);

    /// <summary>
    /// Ouvre le champ sur un trou encore masqué (celui qu'on a cliqué), avec ce qui est déjà tapé ; rend faux s'il est déjà
    /// affiché, ou si un champ est déjà ouvert.
    /// </summary>
    internal bool OpenAnswer(string typed, TextHole hole)
    {
        ArgumentNullException.ThrowIfNull(typed);
        ArgumentNullException.ThrowIfNull(hole);
        if (_built is not { } built || Holes is not { IsActive: true } holes || _field is not null || !holes.Hidden.Contains(hole))
        {
            return false;
        }
        if (hole.IsNetwork)
        {
            return OpenNetworkAnswer(hole, typed);
        }
        var box = NewField(hole, holes);
        box.Text = typed;
        if (built.Layer.ElementAt(hole.Start) is { } at && BlockOf(at) is Paragraph { Parent: TableCell cell } && CellRoom(cell) is { } room)
        {
            // Dans une case étroite, le champ en prend la largeur, sans en déborder.
            box.MinWidth = Math.Min(box.MinWidth, room);
            box.Width = Math.Min(box.Width, room);
        }
        var shrunk = new List<Run>();
        TextElement holder;
        if (hole.IsZone)
        {
            if (ZoneBlock(built, hole) is not { } image)
            {
                return false;
            }
            holder = NewZoneField(hole, box);
            image.SiblingBlocks.InsertAfter(image, (Block)holder);
        }
        else
        {
            holder = new InlineUIContainer(box) { BaselineAlignment = BaselineAlignment.Center, Tag = AnswerTag };
            if (!built.Layer.InsertBefore(hole.Start, (Inline)holder))
            {
                return false;
            }
            Loosen(holder);
            // Le champ prend la place du trou : le texte masqué ne garde qu'un fil, sans changer ni bouger le reste.
            var runs = built.Layer.RunsBetween(hole.Start, hole.End);
            if (runs.Count > 0 && ParagraphOf(runs[0]) == ParagraphOf(runs[^1]))
            {
                foreach (var run in runs)
                {
                    run.FontSize = HiddenTextSize;
                    run.Background = null;
                    shrunk.Add(run);
                }
            }
        }
        _field = new OpenField(hole, box, holder, shrunk);
        holes.IsTyping = true;
        box.Focus();
        box.CaretIndex = box.Text.Length;
        return true;
    }

    /// <summary>La boîte où se tape la réponse : un contour franc et un halo, visibles dans les deux thèmes.</summary>
    private TextBox NewField(TextHole hole, TextHoles holes)
    {
        var size = Document?.FontSize ?? ReadingComfort.Default.Size;
        var box = new TextBox
        {
            MinWidth = 96,
            Width = Math.Clamp((hole.Expected.Length * size * 0.6) + 32, 120, 480),
            BorderThickness = new Thickness(2),
            Padding = new Thickness(4, 1, 4, 1),
            FontSize = size,
            VerticalContentAlignment = VerticalAlignment.Center,
            AcceptsReturn = false,
            FontWeight = FontWeights.Normal,
            FontStyle = FontStyles.Normal,
        };
        box.SetResourceReference(Control.BorderBrushProperty, FocusBrush);
        box.SetResourceReference(Control.FontFamilyProperty, UiFont);
        if (TryFindResource(FocusBrush) is SolidColorBrush halo)
        {
            box.Effect = new DropShadowEffect { Color = halo.Color, ShadowDepth = 0, BlurRadius = 8, Opacity = 0.6 };
        }
        AutomationProperties.SetName(box, FieldName(hole, holes));
        AutomationProperties.SetHelpText(box, AnswerText.TypingHint);
        box.ToolTip = AnswerText.TypingHint;
        box.PreviewKeyDown += OnFieldKey;
        box.LostKeyboardFocus += OnFieldLeft;
        return box;
    }

    private static string FieldName(TextHole hole, TextHoles holes)
    {
        if (hole.Order is { } order)
        {
            var before = holes.All.FirstOrDefault(other => other.Order is { } place && place.List == order.List && place.Item == order.Item - 1);
            return AnswerText.ListField(order.Item, order.Count, before?.Expected);
        }
        return hole.IsZone ? AnswerText.ZoneField(ZoneNumber(hole)) : AnswerText.Field;
    }

    /// <summary>Le numéro d'une zone d'image, à partir de 1, tiré de son nom (<c>masque:image:zone</c>).</summary>
    internal static int ZoneNumber(TextHole hole) =>
        int.Parse(hole.Key[(hole.Key.LastIndexOf(':') + 1)..], CultureInfo.InvariantCulture) + 1;

    /// <summary>Sous l'image : « Zone 2 » et le champ.</summary>
    private static BlockUIContainer NewZoneField(TextHole hole, TextBox box)
    {
        var label = new TextBlock { Text = AnswerText.Zone(ZoneNumber(hole)), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        label.SetResourceReference(StyleProperty, "Kyf.Text.BodyStrong");
        var row = new DockPanel { LastChildFill = false };
        row.Children.Add(label);
        row.Children.Add(box);
        return new BlockUIContainer(row) { Margin = new Thickness(0, 0, 0, 12), Tag = AnswerTag };
    }

    private void OnFieldKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
        {
            e.Handled = true;
            SubmitAnswer();
        }
        else if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseField(refocus: true);
        }
    }

    /// <summary>Le clavier quitte le champ (un clic ailleurs) : il se referme, sans rien afficher.</summary>
    private void OnFieldLeft(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (_field is { } field && ReferenceEquals(sender, field.Box) && !field.Box.IsKeyboardFocusWithin)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                if (_field == field && !field.Box.IsKeyboardFocusWithin)
                {
                    CloseField(refocus: false);
                }
            });
        }
    }

    /// <summary>Entrée : la réponse est comparée et le trou s'affiche ; sans rien de tapé, il s'affiche seulement.</summary>
    internal void SubmitAnswer()
    {
        if (_field is not { } field || Holes is not { } holes)
        {
            return;
        }
        var typed = field.Box.Text;
        CloseField(refocus: true);
        holes.Answer(field.Hole, typed);
        ShowHole(_built?.Layer.ElementAt(field.Hole.Start));
    }

    /// <summary>Referme le champ : le texte qu'il cachait reprend sa place.</summary>
    internal void CloseField(bool refocus)
    {
        if (_field is not { } field)
        {
            return;
        }
        _field = null;
        field.Box.PreviewKeyDown -= OnFieldKey;
        field.Box.LostKeyboardFocus -= OnFieldLeft;
        Remove(field.Holder);
        foreach (var run in field.Shrunk)
        {
            run.ClearValue(TextElement.FontSizeProperty);
            run.ClearValue(TextElement.BackgroundProperty);
        }
        _built?.Layer.SetHoles(Holes?.Hidden ?? []);
        ForgetPills();
        UpdatePills();
        Tighten();
        Holes?.IsTyping = false;
        if (refocus)
        {
            Focus();
        }
    }

    /// <summary>
    /// Les comparaisons du document suivent les réponses : une nouvelle se pose, une changée (« Je l'avais quand même ») se
    /// refait, une effacée (« Remasquer », fin de la révision) s'en va.
    /// </summary>
    private void ShowAnswers()
    {
        var answers = Holes is { IsActive: true } holes && _built is not null ? holes.Answers : new Dictionary<string, HoleAnswer>();
        if (_field is { } field && (Holes is not { IsActive: true } active || !active.Hidden.Contains(field.Hole)))
        {
            CloseField(refocus: false);
        }
        if (AskedHole is { } asked && (Holes is not { IsActive: true } shown || !shown.Hidden.Contains(asked)))
        {
            // Le trou s'est affiché autrement (« Tout afficher », fin de la révision) : la question n'a plus lieu d'être.
            CloseAsk(refocus: false);
        }
        foreach (var key in _results.Keys.ToList())
        {
            if (!answers.TryGetValue(key, out var answer) || answer != _results[key].Answer)
            {
                _results[key].Elements.ForEach(Remove);
                _results.Remove(key);
            }
        }
        if (_built is not { } built || Holes is not { } all)
        {
            ShowOrder();
            return;
        }
        var placed = false;
        foreach (var hole in all.All.Where(hole => answers.ContainsKey(hole.Key) && !_results.ContainsKey(hole.Key)))
        {
            if (Place(built, hole, answers[hole.Key]) is { Count: > 0 } elements)
            {
                _results[hole.Key] = (answers[hole.Key], elements);
                placed = true;
            }
        }
        if (placed)
        {
            // Une comparaison posée sous un bloc large (un schéma) garde la colonne du texte, comme tout bloc arrivé.
            FitBlocks();
        }
        Tighten();
        ShowOrder();
    }

    /// <summary>
    /// Un champ ou une comparaison posé dans une ligne : son paragraphe prend la hauteur de ce qu'il contient. Un bloc de code,
    /// ou un papier réglé, garde sinon un pas fixe, et la ligne d'à côté passerait par-dessus.
    /// </summary>
    private void Loosen(TextElement inside)
    {
        if (BlockOf(inside) is Paragraph paragraph && !_loosened.ContainsKey(paragraph))
        {
            _loosened[paragraph] = paragraph.ReadLocalValue(Block.LineStackingStrategyProperty);
            paragraph.LineStackingStrategy = LineStackingStrategy.MaxHeight;
        }
    }

    /// <summary>Un paragraphe qui n'a plus rien de posé reprend son pas.</summary>
    private void Tighten()
    {
        foreach (var (paragraph, value) in _loosened.ToList())
        {
            if (!HasPosed(paragraph.Inlines))
            {
                if (value == DependencyProperty.UnsetValue)
                {
                    paragraph.ClearValue(Block.LineStackingStrategyProperty);
                }
                else
                {
                    paragraph.SetValue(Block.LineStackingStrategyProperty, value);
                }
                _loosened.Remove(paragraph);
            }
        }
    }

    private static bool HasPosed(InlineCollection inlines) =>
        inlines.Any(inline => ReferenceEquals(inline.Tag, AnswerTag) || (inline is Span span && HasPosed(span.Inlines)));

    /// <summary>Pose la comparaison d'un trou à sa place, et rend ce qui a été ajouté au document.</summary>
    private List<TextElement> Place(DocumentBuilder built, TextHole hole, HoleAnswer answer)
    {
        if (hole.Order is { } order && built.OrderedItems.Find(item => item.Place == order).Entry is { Blocks.FirstBlock: Paragraph item })
        {
            var inline = new InlineUIContainer(AnswerResults.Build(answer, compact: true, Accept)) { BaselineAlignment = BaselineAlignment.Center, Tag = AnswerTag };
            item.Inlines.Add(inline);
            Loosen(inline);
            return [inline];
        }
        if (hole.IsCommand && built.CommandLineEnds.TryGetValue(hole.Start, out var lineEnd))
        {
            // Sous la ligne : un saut de ligne au bout de la commande, puis la comparaison ; le saut de la ligne suit.
            var inline = new InlineUIContainer(AnswerResults.Build(answer, compact: false, Accept)) { Tag = AnswerTag };
            Inline[] below = [new LineBreak { Tag = AnswerTag }, inline];
            if (!built.Layer.InsertAt(lineEnd, below))
            {
                return [];
            }
            Loosen(inline);
            return [.. below];
        }
        var anchor = hole.IsZone ? ZoneBlock(built, hole)
            : hole.IsNetwork ? NetworkBlockOf(hole)
            : built.Layer.ElementAt(Math.Max(hole.Start, hole.End - 1)) is { } element ? BlockOf(element) : null;
        if (anchor is null)
        {
            return [];
        }
        if (anchor is Paragraph { Parent: TableCell } cell)
        {
            return [PlaceInCell(cell, hole, answer)];
        }
        var block = new BlockUIContainer(AnswerResults.Build(answer, compact: false, Accept)) { Margin = new Thickness(0, 2, 0, 8), Tag = hole.Start };
        // Plusieurs trous dans un même paragraphe : leurs comparaisons se suivent dans l'ordre du texte.
        while (anchor.NextBlock is BlockUIContainer { Tag: int start } next && start <= hole.Start)
        {
            anchor = next;
        }
        anchor.SiblingBlocks.InsertAfter(anchor, block);
        return [block];
    }

    /// <summary>
    /// Dans une case de tableau : la comparaison tient sur une ligne, au bout du texte de la case. Elle s'y range à côté du
    /// texte si la case est assez large ; sinon, elle passe à la ligne, sans rien de plus. Plusieurs trous d'une même case :
    /// leurs comparaisons se suivent dans l'ordre du texte.
    /// </summary>
    private InlineUIContainer PlaceInCell(Paragraph cell, TextHole hole, HoleAnswer answer)
    {
        var inline = new InlineUIContainer(AnswerResults.BuildInCell(answer, Accept)) { BaselineAlignment = BaselineAlignment.Center, Tag = AnswerTag };
        var after = cell.Inlines.FirstOrDefault(placed => placed is InlineUIContainer { Child: FrameworkElement { Tag: string key } } && ReferenceEquals(placed.Tag, AnswerTag) && StartOf(key) > hole.Start);
        if (after is null)
        {
            cell.Inlines.Add(inline);
        }
        else
        {
            cell.Inlines.InsertBefore(after, inline);
        }
        Loosen(inline);
        return inline;
    }

    /// <summary>
    /// La largeur du texte d'une case, sans ses marges, telle que le tableau est montré : les colonnes se partagent la ligne en
    /// étoiles, et l'écart entre le début de la première case et celui de la dernière dit combien vaut une étoile. Rien si elle
    /// n'est pas connue.
    /// </summary>
    internal static double? CellRoom(TableCell cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        if (cell.Parent is not TableRow { Parent: TableRowGroup { Parent: Table table } } row)
        {
            return null;
        }
        var shares = new List<(TableCell Cell, double Stars)>();
        var column = 0;
        foreach (var each in row.Cells)
        {
            var stars = 0d;
            for (var spanned = column; spanned < column + each.ColumnSpan; spanned++)
            {
                if (spanned >= table.Columns.Count || !table.Columns[spanned].Width.IsStar)
                {
                    return null;
                }
                stars += table.Columns[spanned].Width.Value;
            }
            shares.Add((each, stars));
            column += each.ColumnSpan;
        }
        // Une étoile vaut un pixel quand le tableau a la largeur prévue ; montré plus étroit, ses débuts de case le disent.
        var star = DocumentBuilder.StarUnit;
        var before = shares.Take(shares.Count - 1).Sum(share => share.Stars);
        if (shares.Count > 1 && before > 0 && LeftOf(shares[0].Cell) is { } first && LeftOf(shares[^1].Cell) is { } last && last > first)
        {
            star = (last - first) / before;
        }
        var mine = shares.Find(share => ReferenceEquals(share.Cell, cell));
        var room = (mine.Stars * star) - cell.Padding.Left - cell.Padding.Right - cell.BorderThickness.Left - cell.BorderThickness.Right;
        return room > 0 ? room : null;
    }

    /// <summary>Où commence le texte d'une case, dans la vue ; rien s'il n'est pas montré.</summary>
    private static double? LeftOf(TableCell cell) =>
        cell.ContentStart.GetCharacterRect(LogicalDirection.Forward) is { IsEmpty: false } place && double.IsFinite(place.Left) ? place.Left : null;

    /// <summary>Le début d'un trou, par son nom ; la fin du texte pour un nom inconnu.</summary>
    private int StartOf(string key) => Holes?.All.FirstOrDefault(hole => hole.Key == key)?.Start ?? int.MaxValue;

    /// <summary>« Je l'avais quand même » : l'écart compte comme retrouvé.</summary>
    private void Accept(string key) => Holes?.Accept(key);

    /// <summary>
    /// Les listes à réviser dans l'ordre : ceux d'avant restent en vue, en pâle et cochés ; celui juste avant ressort ; la suite
    /// reste masquée, mais on voit combien il en reste ; le titre dit où l'on en est, puis, à la fin, le compte du premier coup.
    /// </summary>
    private void ShowOrder()
    {
        _orderMarks.ForEach(Remove);
        _orderMarks.Clear();
        if (_built is not { } built || built.OrderedItems.Count == 0)
        {
            return;
        }
        var holes = ActiveHoles();
        var hidden = holes?.Hidden.Select(hole => hole.Key).ToHashSet(StringComparer.Ordinal) ?? [];
        foreach (var list in built.OrderedItems.GroupBy(item => item.Place.List))
        {
            var items = list.OrderBy(item => item.Place.Item).ToList();
            var keyed = items.Select(item => (item.Place, item.Entry, Hole: holes?.All.FirstOrDefault(hole => hole.Order == item.Place))).ToList();
            var current = keyed.FindIndex(item => item.Hole is { } hole && hidden.Contains(hole.Key));
            var lastShown = current < 0 ? keyed.Count - 1 : current - 1;
            for (var i = 0; i < keyed.Count; i++)
            {
                var (_, entry, hole) = keyed[i];
                entry.ClearValue(TextElement.ForegroundProperty);
                entry.ClearValue(TextElement.BackgroundProperty);
                entry.ClearValue(TextElement.FontWeightProperty);
                if (holes is null || hole is null || hidden.Contains(hole.Key))
                {
                    continue;
                }
                if (i == lastShown && current >= 0)
                {
                    entry.SetResourceReference(TextElement.BackgroundProperty, AnswerSurface);
                    entry.FontWeight = FontWeights.SemiBold;
                    Mark(entry, $"✓ {AnswerText.JustBefore}");
                }
                else
                {
                    entry.SetResourceReference(TextElement.ForegroundProperty, SecondaryBrush);
                    if (!holes.Answers.ContainsKey(hole.Key))
                    {
                        Mark(entry, "✓");
                    }
                }
            }
            if (holes is not null && ListTitle(items[0].Entry) is { } title)
            {
                var progress = current >= 0
                    ? AnswerText.ListProgress(current + 1, keyed.Count)
                    : AnswerText.ListDone(
                        keyed.Count(item => item.Hole is { } hole && holes.Answers.TryGetValue(hole.Key, out var answer) && answer.IsFound),
                        keyed.Count,
                        [.. keyed.Where(item => item.Hole is { } hole && holes.Answers.TryGetValue(hole.Key, out var answer) && !answer.IsFound).Select(item => item.Hole!.Expected)]);
                var run = new Run(progress) { Tag = AnswerTag, FontWeight = FontWeights.Normal, FontSize = KyfRev.DesignSystem.Tokens.Typography.Caption.Size };
                run.SetResourceReference(TextElement.ForegroundProperty, SecondaryBrush);
                title.Inlines.Add(run);
                _orderMarks.Add(run);
            }
        }
    }

    /// <summary>Les trous de la révision en cours ; rien hors révision.</summary>
    private TextHoles? ActiveHoles() => Holes is { IsActive: true } active ? active : null;

    /// <summary>Une coche au bout d'un élément de liste, en petit.</summary>
    private void Mark(ListItem entry, string text)
    {
        if (entry.Blocks.FirstBlock is not Paragraph paragraph)
        {
            return;
        }
        var run = new Run($"  {text}") { Tag = AnswerTag, FontSize = KyfRev.DesignSystem.Tokens.Typography.Caption.Size, FontWeight = FontWeights.Normal };
        run.SetResourceReference(TextElement.ForegroundProperty, SecondaryBrush);
        paragraph.Inlines.Add(run);
        _orderMarks.Add(run);
    }

    /// <summary>Le titre juste au-dessus d'une liste dans l'ordre, qui dira où l'on en est ; rien si la liste n'en a pas.</summary>
    private Paragraph? ListTitle(ListItem first) =>
        first.Parent is List { PreviousBlock: Paragraph title } && _built is { } built && built.Headings.ContainsValue(title) ? title : null;

    /// <summary>Le bloc qui porte l'image d'une zone masquée.</summary>
    private static Block? ZoneBlock(DocumentBuilder built, TextHole hole)
    {
        var overlay = built.MaskedImages.Select(image => image.Overlay).FirstOrDefault(candidate => Enumerable.Range(0, candidate.Masks.Length).Any(mask => ImageMaskOverlay.KeyOf(candidate.ImageIndex, mask) == hole.Key));
        DependencyObject? current = overlay;
        while (current is not null and not TextElement)
        {
            current = LogicalTreeHelper.GetParent(current) ?? VisualTreeHelper.GetParent(current);
        }
        return current is TextElement element ? BlockOf(element) : null;
    }

    /// <summary>Le bloc qui contient un élément du document : son paragraphe, ou lui-même.</summary>
    private static Block? BlockOf(TextElement element)
    {
        DependencyObject? current = element;
        while (current is TextElement and not Block)
        {
            current = ((TextElement)current).Parent;
        }
        return current as Block;
    }

    private static Paragraph? ParagraphOf(TextElement element) => BlockOf(element) as Paragraph;

    /// <summary>Retire du document ce qui y a été posé pour les réponses.</summary>
    private static void Remove(TextElement element)
    {
        switch (element)
        {
            case Inline inline when inline.Parent is not null:
                inline.SiblingInlines.Remove(inline);
                break;
            case Block block when block.Parent is not null:
                block.SiblingBlocks.Remove(block);
                break;
        }
    }

    /// <summary>Le document est refait : ce qui y était posé pour les réponses est parti avec lui.</summary>
    private void ForgetAnswers()
    {
        CloseAsk(refocus: false);
        _field = null;
        _results.Clear();
        _orderMarks.Clear();
        _loosened.Clear();
        Holes?.IsTyping = false;
    }
}
