using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Extensions;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Schemas;
using KyfRev.Rendering;
using KyfRev.Rendering.Diagrams;
using WpfMath.Controls;
using WpfMath.Parsers;
using XamlMath.Exceptions;
using LinkTarget = KyfRev.Rendering.LinkTarget;
using Typography = KyfRev.DesignSystem.Tokens.Typography;

namespace KyfRev.Presentation.Wpf.Reading;

/// <summary>Un bloc du texte, et ce qu'il donne à voix haute.</summary>
/// <param name="Block">Le bloc.</param>
/// <param name="Text">Ce qui se dit.</param>
internal sealed record SpokenBlock(Block Block, string Text);

/// <summary>
/// Tire un document natif du contenu d'une fiche. Le texte de chaque nœud reste dans son propre morceau,
/// de la même longueur : c'est ce qui permet de passer d'une position du texte affiché à l'écran. Le
/// contenu n'exécute jamais rien : ni HTML, ni script, et un lien ne navigue que par l'action reçue.
/// Un document natif calcule toute sa mise en page d'un coup : le début de la fiche paraît donc tout de
/// suite, et la suite s'ajoute juste après, entre deux gestes de l'utilisateur, quelle que soit sa longueur.
/// </summary>
internal sealed class DocumentBuilder
{
    /// <summary>
    /// Au-delà, les blocs et le texte en ligne ne s'imbriquent plus : le contenu reste entier, et une fiche
    /// piégée ne peut pas épuiser la mise en page.
    /// </summary>
    private const int MaxBlockDepth = 12;

    private const int MaxInlineDepth = 24;


    private const int ImageMaxPixels = 2400;

    /// <summary>Ce qui paraît au premier affichage, en caractères : plusieurs écrans.</summary>
    private const int FirstCharacters = 12000;

    private const int CharactersPerTurn = 6000;

    /// <summary>Un bloc coûte plus que son texte.</summary>
    private const int ElementWeight = 40;

    /// <summary>Les formules dessinées avant le premier affichage ; les suivantes le sont juste après, peu à peu.</summary>
    private const int FormulasAtOnce = 6;

    private const int FormulasPerTurn = 8;

    private const string Text = "Kyf.Brush.Text";

    /// <summary>La largeur d'un texte de fiche : un tableau ajusté plus étroit laisse le reste vide.</summary>
    private const double TableBudget = SheetPageViewModel.TextMaxWidth;
    private const double ColumnMinimum = 48;
    private const double ColumnMaximum = 360;
    private const double CellRoom = 20;
    internal const double StarUnit = 100;

    /// <summary>L'encre d'un texte qu'on ne fait que mesurer : elle n'est jamais dessinée.</summary>
    private static readonly SolidColorBrush MeasureInk = FrozenInk();
    private const string TextSecondary = "Kyf.Brush.TextSecondary";
    private const string SurfaceAlt = "Kyf.Brush.SurfaceAlt";
    private const string Divider = "Kyf.Brush.Divider";
    private const string LinkBrush = "Kyf.Brush.Link";
    private const string CodeFont = "Kyf.Font.Code";
    private const string DisplayFont = "Kyf.Font.Display";
    private const string UiFont = "Kyf.Font.Ui";
    private const string Surface = "Kyf.Brush.Surface";

    /// <summary>« [ ] », avec son espace.</summary>
    private const int TaskMarkLength = 4;

    private const double TaskBoxSize = 15;

    private const double DiagramWidth = 640;

    private const double ListIndent = 24;

    // La place d'un numéro de liste, en multiples de la taille du texte : chaque chiffre, puis le point et l'écart jusqu'au texte.
    // Mesurée sur la police de l'application et sur Georgia, avec de la marge pour une police plus large : le numéro doit tenir
    // dans le retrait, sinon le bord gauche du texte le coupe.
    private const double MarkerDigitEm = 0.65;
    private const double MarkerRestEm = 1.1;

    private readonly SheetReading _reading;
    private readonly Action<LinkTarget> _follow;
    private readonly bool _opensLinks;
    private readonly bool _showsHeader;
    private readonly List<Task> _images = [];
    private readonly Queue<(Border Slot, string Source, double Size)> _pendingFormulas = new();
    private readonly HashSet<RenderText> _taskTexts = [];
    private readonly Dictionary<RenderNode, TextPiece> _pieces;
    private readonly HashSet<Paragraph> _unspoken = [];
    private FlowDocument? _document;
    private Paragraph? _openRootParagraph;
    private int _nextRootChild;
    private int _formulas;
    private bool _isScheduled;
    private bool _isCancelled;
    private bool _afterBreak;
    private readonly ReadingComfort _comfort;
    private readonly Func<string, Brush?> _findBrush;
    private double _inlineSize;
    private int _boldDepth;

    public DocumentBuilder(SheetReading reading, Action<LinkTarget> follow, bool opensLinks, bool showsHeader, Func<string, Brush?>? findBrush = null, ReadingComfort? comfort = null)
    {
        _comfort = comfort ?? ReadingComfort.Default;
        _inlineSize = _comfort.Size;
        _reading = reading;
        _pieces = reading.Map.Pieces.ToDictionary(piece => piece.Node);
        TextLength = reading.Map.Text.Length;
        _findBrush = findBrush ?? (_ => null);
        Layer = new TextLayer(_findBrush) { Engine = () => Pictures };
        _follow = follow;
        _opensLinks = opensLinks;
        _showsHeader = showsHeader;
    }

    /// <summary>Le paragraphe de chaque titre.</summary>
    public Dictionary<RenderElement, Paragraph> Headings { get; } = [];

    /// <summary>L'endroit de chaque identifiant (notes et renvois).</summary>
    public Dictionary<string, TextElement> Identified { get; } = new(StringComparer.Ordinal);

    /// <summary>Les étendues de texte en gras, dans le texte affiché.</summary>
    public List<(int Start, int End)> BoldRanges { get; } = [];

    /// <summary>
    /// L'étendue de chaque titre dans le texte affiché, dans l'ordre : ce qui les sépare est une partie de la fiche, à se
    /// rappeler avant de la relire.
    /// </summary>
    public List<(int Start, int End)> HeadingRanges { get; } = [];

    /// <summary>La longueur du texte affiché : la fin de la dernière partie.</summary>
    public int TextLength { get; }

    /// <summary>
    /// Les images qui portent des masques, avec leur cache et l'endroit du texte où elles viennent : chaque masque est un
    /// trou de plus, en révision.
    /// </summary>
    public List<(ImageMaskOverlay Overlay, int Position)> MaskedImages { get; } = [];

    /// <summary>
    /// Les schémas insérés, avec l'endroit du texte où ils viennent : ceux qui cachent quelque chose en révision (34A) y
    /// ajoutent un trou par champ caché.
    /// </summary>
    public List<(NetworkView View, int Position)> NetworkViews { get; } = [];

    /// <summary>Les blocs <c>exercice</c> de la fiche (rangée 33D), dans l'ordre, avec ce qu'ils disent.</summary>
    public List<(ExerciseView View, KyfRev.Domain.Exercises.ExerciseBlock Block)> ExerciseViews { get; } = [];

    /// <summary>Les cases des colonnes de tableau cachées en révision : des trous, comme le gras.</summary>
    public List<(int Start, int End)> ReviewCells { get; } = [];

    /// <summary>
    /// Ce qui se révise à part, dans l'ordre du texte : chaque commande d'un bloc <c>commandes</c> (sans l'invite, qui reste en
    /// vue), et chaque élément d'une liste à réviser dans l'ordre.
    /// </summary>
    public List<ReviewRange> ReviewRanges { get; } = [];

    /// <summary>La fin de la ligne de chaque commande, par début de commande : la comparaison se pose dessous.</summary>
    public Dictionary<int, int> CommandLineEnds { get; } = [];

    /// <summary>Les éléments des listes à réviser dans l'ordre, avec leur place : la vue montre ceux d'avant, en pâle.</summary>
    public List<(OrderedPlace Place, ListItem Entry)> OrderedItems { get; } = [];

    private int _orderedLists;

    /// <summary>Ce qui fait une image d'un SVG ; rien sans le moteur web.</summary>
    public IMermaidEngine? Pictures { get; init; }

    /// <summary>Les schémas se dessinent ; sinon, ils se lisent en code.</summary>
    public bool DrawsMermaid { get; init; }

    /// <summary>Les blocs que dessinent les extensions actives ; sans eux, ces blocs restent du code.</summary>
    public ExtensionBlocks? ExtensionBlocks { get; init; }

    /// <summary>Les tableaux du document, dans l'ordre où ils y arrivent : la vue leur donne leurs largeurs sans les y chercher.</summary>
    public IReadOnlyList<Table> Tables => _tables;

    private readonly List<Table> _tables = [];

    /// <summary>Le lien entre le document et le texte affiché, et les surlignages.</summary>
    public TextLayer Layer { get; }

    /// <summary>
    /// Le document a grandi (la suite d'une longue fiche est arrivée) ou une image a pris sa taille : la vue y refait ce
    /// qui dépend de sa largeur. Rien pendant <see cref="Build"/>, la vue n'a pas encore le document.
    /// </summary>
    public Action? Grew { get; set; }

    /// <summary>Il reste du contenu à ajouter ou des formules à dessiner.</summary>
    public bool HasPendingWork => HasPendingContent || _pendingFormulas.Count > 0;

    /// <summary>Se termine quand les images demandées sont chargées.</summary>
    public Task Images => Task.WhenAll(_images);

    private bool HasPendingContent => _nextRootChild < _reading.Root.Children.Count;

    public FlowDocument Build()
    {
        var document = new FlowDocument
        {
            PagePadding = new Thickness(0, 4, 0, 24),
            TextAlignment = TextAlignment.Left,
            IsHyphenationEnabled = false,
            IsOptimalParagraphEnabled = false,
            FontSize = _comfort.Size,
            // Sur un papier réglé, chaque ligne occupe un pas, et sa ligne de base y tombe toujours au même endroit : la
            // hauteur ne suit plus ce que la ligne contient.
            LineHeight = _comfort.LineHeight,
            LineStackingStrategy = _comfort.IsRuled ? LineStackingStrategy.BlockLineHeight : LineStackingStrategy.MaxHeight,
        };
        document.SetResourceReference(TextElement.ForegroundProperty, Text);
        if (_comfort.Family is { } family)
        {
            document.FontFamily = family;
        }
        else
        {
            document.SetResourceReference(TextElement.FontFamilyProperty, _comfort.FamilyKey ?? UiFont);
        }
        if (_showsHeader)
        {
            AddHeader(document.Blocks);
        }
        _document = document;
        AppendContent(FirstCharacters);
        ScheduleNextTurn();
        return document;
    }

    /// <summary>Ajoute tout de suite ce qui reste du contenu : il faut aller quelque part dans la suite.</summary>
    /// <param name="drawsFormulas">
    /// Dessine aussi tout de suite les formules qui attendent leur tour : une feuille imprimée les montre dessinées, et
    /// <see cref="Images"/> attend alors aussi celles que la page cachée compose.
    /// </param>
    public void Complete(bool drawsFormulas = false)
    {
        AppendContent(int.MaxValue);
        if (drawsFormulas)
        {
            DrawPendingFormulas(int.MaxValue);
        }
    }

    /// <summary>Tout le texte est construit.</summary>
    public bool IsComplete => !HasPendingContent;

    /// <summary>Le texte a du gras, construit ou non : en révision, ses trous peuvent se poser au fil du texte.</summary>
    public bool HasBold => _hasBold ??= Has(_reading.Root, "strong");

    /// <summary>Le texte a des tableaux, construits ou non : leurs cases cachées en révision ne se savent qu'une fois construits.</summary>
    public bool HasTables => _hasTables ??= Has(_reading.Root, "table");

    /// <summary>
    /// Le texte a ses propres trous, construits ou non : des commandes à taper ou une liste à réviser dans l'ordre. Comme le
    /// gras, ils se posent au fil du texte, et la fiche ne se rappelle pas partie par partie.
    /// </summary>
    public bool HasReviewRanges => _hasReviewRanges ??= HasReviewBlock(_reading.Root);

    private bool? _hasBold;
    private bool? _hasTables;
    private bool? _hasReviewRanges;

    private static bool HasReviewBlock(RenderElement element) =>
        (element.Tag == "ol" && element.IsInOrder) || (element.Tag == "code" && ReviewMarks.IsCommands(element.Language))
        || element.Children.OfType<RenderElement>().Any(HasReviewBlock);

    private static bool Has(RenderElement element, string tag) =>
        element.Tag == tag || element.Children.OfType<RenderElement>().Any(child => Has(child, tag));

    /// <summary>Ce document n'est plus montré : plus rien ne s'y ajoute.</summary>
    public void Cancel() => _isCancelled = true;

    private static bool IsBlock(RenderElement element) => element.Tag is "p" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6"
        or "ul" or "ol" or "blockquote" or "pre" or "table" or "hr" or "section" or "div";

    private static bool IsBlank(string text) => string.IsNullOrWhiteSpace(text);

    private static int Weight(RenderNode node) => node is RenderText text
        ? text.Value.Length
        : ElementWeight + ((RenderElement)node).Children.Sum(Weight);

    private double HeadingSize(int level) => _comfort.HeadingSize(level);

    /// <summary>Lit une image sans le fil de l'interface, en plafonnant sa taille en mémoire.</summary>
    private static BitmapImage Decode(byte[] content)
    {
        using var probe = new MemoryStream(content);
        var width = BitmapDecoder.Create(probe, BitmapCreateOptions.None, BitmapCacheOption.None).Frames[0].PixelWidth;
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = new MemoryStream(content);
        if (width > ImageMaxPixels)
        {
            bitmap.DecodePixelWidth = ImageMaxPixels;
        }
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[]? EmbeddedContent(string data)
    {
        const string marker = ";base64,";
        var start = data.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return null;
        }
        var buffer = new byte[data.Length];
        return Convert.TryFromBase64String(data[(start + marker.Length)..], buffer, out var written) ? buffer[..written] : null;
    }

    /// <summary>L'écart sous un bloc de texte : une ligne laissée vide sur un papier réglé, douze points sinon.</summary>
    private double Gap => _comfort.IsRuled ? _comfort.Step : 12;

    private Paragraph NewParagraph() => new() { Margin = new Thickness(0, 0, 0, Gap) };

    /// <summary>
    /// Un paragraphe coupé entre deux pages (rangée 36B) : sa suite se lit à voix haute comme lui, ou pas plus que lui
    /// (un bloc de code).
    /// </summary>
    public void SpeakLike(Paragraph original, Paragraph part)
    {
        if (_unspoken.Contains(original))
        {
            _unspoken.Add(part);
        }
    }

    /// <summary>Ce qui se lit à voix haute, dans l'ordre : ni le code, ni les dessins, ni ce qui entoure la fiche.</summary>
    public IReadOnlyList<SpokenBlock> SpokenBlocks()
    {
        Complete();
        var spoken = new List<SpokenBlock>();
        CollectSpoken(_document!.Blocks, spoken);
        return spoken;
    }

    private void CollectSpoken(IEnumerable<Block> blocks, List<SpokenBlock> spoken)
    {
        foreach (var block in blocks)
        {
            switch (block)
            {
                case Paragraph paragraph when !_unspoken.Contains(paragraph):
                    var text = new StringBuilder();
                    AppendSpoken(paragraph.Inlines, text);
                    var said = string.Join(' ', text.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
                    if (said.Length >= 2)
                    {
                        spoken.Add(new SpokenBlock(paragraph, said));
                    }
                    break;
                case Section section:
                    CollectSpoken(section.Blocks, spoken);
                    break;
                case List list:
                    foreach (var item in list.ListItems)
                    {
                        CollectSpoken(item.Blocks, spoken);
                    }
                    break;
                case Table table:
                    foreach (var cell in table.RowGroups.SelectMany(group => group.Rows).SelectMany(row => row.Cells))
                    {
                        CollectSpoken(cell.Blocks, spoken);
                    }
                    break;
            }
        }
    }

    /// <summary>Le texte d'un bloc tel qu'il se dit : les formules et les images y sont nommées.</summary>
    private static void AppendSpoken(InlineCollection inlines, StringBuilder text)
    {
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case Run run:
                    text.Append(run.Text);
                    break;
                case Span span:
                    AppendSpoken(span.Inlines, text);
                    break;
                case LineBreak:
                    text.Append(' ');
                    break;
                case InlineUIContainer { Child: Image image }:
                    var alternative = AutomationProperties.GetName(image);
                    text.Append(' ').Append(ReadingText.SpokenImage);
                    text.Append(alternative.Length > 0 ? $" : {alternative} " : " ");
                    break;
                case InlineUIContainer { Child: Border }:
                    text.Append(' ').Append(ReadingText.SpokenFormula).Append(' ');
                    break;
                case InlineUIContainer { Child: { } child }:
                    text.Append(' ').Append(AutomationProperties.GetName(child)).Append(' ');
                    break;
            }
        }
    }

    private void AddHeader(BlockCollection blocks)
    {
        if (_reading.Details.Length > 0)
        {
            var details = new Paragraph(new Run(_reading.Details)) { Margin = new Thickness(0, 0, 0, 4), FontSize = Typography.Caption.Size, Tag = SheetDocumentViewer.SheetHeaderMark };
            _unspoken.Add(details);
            details.SetResourceReference(TextElement.ForegroundProperty, TextSecondary);
            blocks.Add(details);
        }
        var title = new Paragraph(new Run(_reading.Title))
        {
            Tag = SheetDocumentViewer.SheetHeaderMark,
            Margin = new Thickness(0, 0, 0, SheetDocumentViewer.HeaderSpacing),
            FontSize = Typography.Title.Size,
            FontWeight = FontWeights.SemiBold,
            LineHeight = Typography.Title.LineHeight,
        };
        var follows = _comfort.HeadingsFollow;
        if (!follows)
        {
            title.SetResourceReference(TextElement.FontFamilyProperty, DisplayFont);
        }
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        blocks.Add(title);
    }

    private void AppendContent(int characters)
    {
        var children = _reading.Root.Children;
        var added = 0;
        while (added < characters && _nextRootChild < children.Count)
        {
            var child = children[_nextRootChild++];
            AddChild(child, _document!.Blocks, 0, ref _openRootParagraph);
            added += Weight(child);
        }
        FreePictureLines();
        if (added > 0)
        {
            Grew?.Invoke();
        }
    }

    /// <summary>Les images posées depuis la dernière fois, dont la ligne reste à libérer du pas du papier.</summary>
    private readonly List<InlineUIContainer> _newPictures = [];

    /// <summary>
    /// Sur un papier réglé, une ligne a la hauteur d'un pas, quoi qu'elle porte : une image plus haute en débordait, par-dessus
    /// le texte d'avant et jusqu'au-dessus de la feuille. La ligne d'une image prend donc la hauteur de ce qu'elle porte,
    /// comme à l'écriture ; le texte qui suit reprend sur la première ligne entière sous elle (la mise en pages l'y cale).
    /// </summary>
    private void FreePictureLines()
    {
        if (_comfort.IsRuled)
        {
            foreach (var container in _newPictures)
            {
                var holder = container.Parent;
                while (holder is TextElement and not Paragraph)
                {
                    holder = ((TextElement)holder).Parent;
                }
                if (holder is Paragraph paragraph)
                {
                    paragraph.LineStackingStrategy = LineStackingStrategy.MaxHeight;
                }
            }
        }
        _newPictures.Clear();
    }

    private void ScheduleNextTurn()
    {
        if (!_isScheduled && !_isCancelled && HasPendingWork)
        {
            _isScheduled = true;
            _document!.Dispatcher.BeginInvoke(DispatcherPriority.Background, NextTurn);
        }
    }

    private void NextTurn()
    {
        _isScheduled = false;
        if (_isCancelled)
        {
            return;
        }
        if (HasPendingContent)
        {
            AppendContent(CharactersPerTurn);
        }
        else
        {
            DrawPendingFormulas();
        }
        ScheduleNextTurn();
    }

    /// <summary>Le contenu d'un conteneur : ses blocs, et un paragraphe pour le texte qui n'est dans aucun.</summary>
    private void AddBlocks(RenderElement parent, BlockCollection blocks, int depth)
    {
        Paragraph? open = null;
        foreach (var child in parent.Children)
        {
            AddChild(child, blocks, depth, ref open);
        }
    }

    private void AddChild(RenderNode child, BlockCollection blocks, int depth, ref Paragraph? open)
    {
        if (child is RenderElement element && IsBlock(element))
        {
            open = null;
            AddBlock(element, blocks, depth);
        }
        else if (open is not null || child is not RenderText text || !IsBlank(text.Value))
        {
            if (open is null)
            {
                open = NewParagraph();
                open.Margin = new Thickness(0, 0, 0, _comfort.IsRuled ? 0 : 4);
                blocks.Add(open);
            }
            AddInline(child, open.Inlines, 0, false);
        }
    }

    private void AddBlock(RenderElement element, BlockCollection blocks, int depth)
    {
        switch (element.Tag)
        {
            case "p":
                var paragraph = NewParagraph();
                AddInlines(element, paragraph.Inlines, 0, false);
                blocks.Add(paragraph);
                break;
            case "ul" or "ol":
                AddList(element, blocks, depth);
                break;
            case "blockquote":
                AddQuote(element, blocks, depth);
                break;
            case "pre":
                AddCode(element, blocks);
                break;
            case "table":
                blocks.Add(BuildTable(element));
                break;
            case "hr" when element.PageMark != PageMark.None:
                // Un saut de page ne se voit pas : la mise en pages le lit, et fait commencer la suite sur une autre page.
                blocks.Add(new Paragraph { Tag = element.PageMark, Margin = new Thickness(0), FontSize = 1, LineHeight = 1, LineStackingStrategy = LineStackingStrategy.BlockLineHeight });
                break;
            case "hr":
                blocks.Add(BuildRule());
                break;
            case "section":
                var notes = new Section { FontSize = Typography.Body.Size };
                AddBlocks(element, notes.Blocks, depth + 1);
                blocks.Add(notes);
                break;
            case "div" when element.Alignment is { } alignment:
                AddAligned(element, alignment, blocks, depth);
                break;
            case "div":
                blocks.Add(BuildFormulaBlock(element));
                break;
            default:
                AddHeading(element, blocks);
                break;
        }
    }

    private void AddAligned(RenderElement element, string alignment, BlockCollection blocks, int depth)
    {
        if (depth >= MaxBlockDepth)
        {
            AddBlocks(element, blocks, depth);
            return;
        }
        var section = new Section
        {
            TextAlignment = alignment switch
            {
                "center" => TextAlignment.Center,
                "right" => TextAlignment.Right,
                _ => TextAlignment.Justify,
            },
        };
        AddBlocks(element, section.Blocks, depth + 1);
        blocks.Add(section);
    }

    private void AddHeading(RenderElement element, BlockCollection blocks)
    {
        // Le titre de la page le dit déjà ; il reste compté dans le texte affiché.
        if (element.IsRepeatedTitle)
        {
            return;
        }
        var level = element.HeadingLevel;
        var size = HeadingSize(level);
        var heading = new Paragraph
        {
            // Sur un papier réglé : une ligne vide avant le titre, aucune après, et le titre sur une ligne (ou deux, s'il est grand).
            Margin = _comfort.IsRuled ? new Thickness(0, _comfort.Step, 0, 0) : new Thickness(0, level <= 2 ? 24 : 16, 0, 8),
            FontSize = size,
            FontWeight = FontWeights.SemiBold,
            // Le titre 4 a la taille du texte : l'italique le distingue du titre 5.
            FontStyle = ReadingComfort.IsItalicHeading(level) ? FontStyles.Italic : FontStyles.Normal,
            LineHeight = _comfort.HeadingLineHeight(size),
            KeepWithNext = true,
        };
        if (!_comfort.HeadingsFollow)
        {
            heading.SetResourceReference(TextElement.FontFamilyProperty, DisplayFont);
        }
        AutomationProperties.SetHeadingLevel(heading, level switch
        {
            1 => AutomationHeadingLevel.Level2,
            2 => AutomationHeadingLevel.Level3,
            3 => AutomationHeadingLevel.Level4,
            4 => AutomationHeadingLevel.Level5,
            5 => AutomationHeadingLevel.Level6,
            _ => AutomationHeadingLevel.Level7,
        });
        _inlineSize = size;
        AddInlines(element, heading.Inlines, 0, false);
        _inlineSize = _comfort.Size;
        Headings[element] = heading;
        if (Descendants(element).OfType<RenderText>().Select(text => _pieces.GetValueOrDefault(text)).OfType<TextPiece>().ToList() is { Count: > 0 } pieces)
        {
            HeadingRanges.Add((pieces[0].Start, pieces[^1].End));
        }
        blocks.Add(heading);
    }

    private void AddList(RenderElement element, BlockCollection blocks, int depth)
    {
        var items = element.Children.OfType<RenderElement>().Where(child => child.Tag == "li").ToList();
        if (depth >= MaxBlockDepth)
        {
            foreach (var item in items)
            {
                AddBlocks(item, blocks, depth);
            }
            return;
        }
        var numbered = element.Tag == "ol";
        var first = element.ListStart is { } start ? Math.Max(start, 1) : 1;
        var indent = ListIndent * _comfort.Size / ReadingComfort.Default.Size;
        var list = new List
        {
            MarkerStyle = numbered ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc,
            Margin = new Thickness(0, 0, 0, Gap),
            StartIndex = first,
            // La puce grandit avec le texte, et un numéro avec ses chiffres : à retrait fixe, ils seraient coupés à gauche.
            Padding = new Thickness(numbered ? Math.Max(indent, MarkerRoom(first + items.Count - 1)) : indent, 0, 0, 0),
        };
        if (items.TrueForAll(item => item.Task is not null))
        {
            // Seulement des tâches : la case prend la place de la puce.
            list.MarkerStyle = TextMarkerStyle.None;
            list.Padding = new Thickness(4, 0, 0, 0);
        }
        var ordered = numbered && element.IsInOrder ? _orderedLists++ : (int?)null;
        foreach (var item in items)
        {
            var entry = new ListItem();
            if (item.Task is not null && FirstText(item) is { } written)
            {
                _taskTexts.Add(written);
            }
            if (ordered is { } rank && Descendants(item).OfType<RenderText>().Select(text => _pieces.GetValueOrDefault(text)).OfType<TextPiece>().ToList() is { Count: > 0 } pieces)
            {
                var place = new OrderedPlace(rank, list.ListItems.Count + 1, items.Count);
                ReviewRanges.Add(new ReviewRange(pieces[0].Start, pieces[^1].End, place));
                OrderedItems.Add((place, entry));
            }
            AddBlocks(item, entry.Blocks, depth + 1);
            if (entry.Blocks.Count == 0)
            {
                entry.Blocks.Add(new Paragraph { Margin = default });
            }
            if (item.Task is { } done)
            {
                MarkTask(entry, done);
            }
            if (item.Identifier is { } identifier)
            {
                Identified[identifier] = entry;
            }
            list.ListItems.Add(entry);
        }
        blocks.Add(list);
    }

    /// <summary>Le premier texte d'un élément : celui où est écrite la case d'une tâche.</summary>
    private static RenderText? FirstText(RenderElement element)
    {
        foreach (var child in element.Children)
        {
            switch (child)
            {
                case RenderText text when !IsBlank(text.Value):
                    return text;
                case RenderElement inner when FirstText(inner) is { } found:
                    return found;
            }
        }
        return null;
    }

    /// <summary>La case d'une tâche devant son texte ; faite, le texte est barré.</summary>
    /// <summary>La place que prend le numéro <paramref name="number"/> à gauche du texte de la liste.</summary>
    private double MarkerRoom(int number) =>
        _comfort.Size * ((MarkerDigitEm * number.ToString(CultureInfo.InvariantCulture).Length) + MarkerRestEm);

    private static void MarkTask(ListItem entry, bool done)
    {
        if (entry.Blocks.FirstBlock is not Paragraph paragraph)
        {
            return;
        }
        if (done)
        {
            // Le texte seul : la case reste nette.
            foreach (var inline in paragraph.Inlines)
            {
                inline.TextDecorations = TextDecorations.Strikethrough;
                inline.SetResourceReference(TextElement.ForegroundProperty, TextSecondary);
            }
        }
        // Une case de la hauteur de sa police, posée sur la ligne : elle ne l'élargit pas.
        var box = new Icon
        {
            Text = done ? Icons.TaskDone : Icons.TaskOpen,
            FontSize = TaskBoxSize,
            LineHeight = TaskBoxSize,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            Margin = new Thickness(0, 0, 6, -2),
        };
        if (done)
        {
            box.SetResourceReference(TextBlock.ForegroundProperty, "Kyf.Brush.Primary");
        }
        AutomationProperties.SetName(box, done ? ReadingText.TaskDone : ReadingText.TaskOpen);
        var mark = new InlineUIContainer(box);
        if (paragraph.Inlines.FirstInline is { } first)
        {
            paragraph.Inlines.InsertBefore(first, mark);
        }
        else
        {
            paragraph.Inlines.Add(mark);
        }
    }

    private void AddQuote(RenderElement element, BlockCollection blocks, int depth)
    {
        if (depth >= MaxBlockDepth)
        {
            AddBlocks(element, blocks, depth);
            return;
        }
        var quote = new Section
        {
            Margin = new Thickness(0, 0, 0, Gap),
            Padding = new Thickness(16, 0, 0, 0),
            BorderThickness = new Thickness(3, 0, 0, 0),
        };
        quote.SetResourceReference(Block.BorderBrushProperty, Divider);
        quote.SetResourceReference(TextElement.ForegroundProperty, TextSecondary);
        AddBlocks(element, quote.Blocks, depth + 1);
        blocks.Add(quote);
    }

    private void AddCode(RenderElement element, BlockCollection blocks)
    {
        var code = element.Children.OfType<RenderElement>().First();
        var value = code.Children.OfType<RenderText>().FirstOrDefault();
        var text = value?.Value.TrimEnd('\n') ?? string.Empty;
        if (ExtensionBlocks?.Draws(code.Language) == true)
        {
            var view = new ExtensionBlockView { BlockLanguage = code.Language!, Source = text, MaxWidth = DiagramWidth };
            blocks.Add(new BlockUIContainer(view) { Margin = new Thickness(0, 4, 0, 16) });
            return;
        }
        if (code.Language == KyfRev.Domain.Exercises.ExerciseBlock.Language)
        {
            // Un exercice (33D) : un exemple en lecture, l'énoncé du jour en révision. Le fichier garde un bloc de code ordinaire.
            var exercise = new ExerciseView { MaxWidth = DiagramWidth, HorizontalAlignment = HorizontalAlignment.Left };
            blocks.Add(new BlockUIContainer(exercise) { Margin = new Thickness(0, 4, 0, 16) });
            ExerciseViews.Add((exercise, KyfRev.Domain.Exercises.ExerciseBlock.Parse(code.CodeArguments, text)));
            return;
        }
        if (code.Language == SmartArt.Language && SmartArt.Draw(code.CodeArguments, text) is { } scene)
        {
            var drawing = new DiagramView { Scene = scene, MaxWidth = DiagramWidth };
            blocks.Add(new BlockUIContainer(drawing) { Margin = new Thickness(0, 4, 0, 16) });
            return;
        }
        if (code.Language == MermaidTemplates.Language && DrawsMermaid)
        {
            var view = new MermaidView { Code = text, MaxWidth = DiagramWidth };
            blocks.Add(new BlockUIContainer(view) { Margin = new Thickness(0, 4, 0, 16) });
            return;
        }
        if (code.Language == NetworkBlock.Language && DrawsMermaid)
        {
            var view = new NetworkView { Source = text, MaxWidth = DiagramWidth };
            blocks.Add(new BlockUIContainer(view) { Margin = new Thickness(0, 4, 0, 16) });
            // En révision, ses champs cachés (34A) sont des trous, à sa place dans le texte.
            NetworkViews.Add((view, _lastTextEnd));
            return;
        }
        if (code.Language is "mermaid" or NetworkBlock.Language)
        {
            var note = new Paragraph(new Run(ReadingText.DiagramAsText)) { Margin = new Thickness(0, 0, 0, 4), FontSize = Typography.Caption.Size };
            note.SetResourceReference(TextElement.ForegroundProperty, TextSecondary);
            _unspoken.Add(note);
            blocks.Add(note);
        }
        var block = new Paragraph
        {
            Margin = new Thickness(0, 0, 0, 12),
            Padding = new Thickness(12, 8, 12, 8),
            FontSize = Typography.Body.Size,
            LineHeight = Typography.Body.LineHeight,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        };
        block.SetResourceReference(TextElement.FontFamilyProperty, CodeFont);
        block.SetResourceReference(TextElement.BackgroundProperty, SurfaceAlt);
        _unspoken.Add(block);
        blocks.Add(block);
        var place = value is not null && _pieces.TryGetValue(value, out var piece) ? piece.Start : (int?)null;
        if (place is { } origin && ReviewMarks.IsCommands(code.Language))
        {
            AddCommands(block, text, origin);
            return;
        }
        foreach (var colored in CodeColors.Pieces(text, code.Language))
        {
            var run = new Run(text.Substring(colored.Start, colored.Length));
            if (colored.Brush is { } brush)
            {
                // Autour du texte, et non sur lui : surligner ou couper le texte ne perd pas la couleur.
                var span = new Span(run);
                span.SetResourceReference(TextElement.ForegroundProperty, brush);
                block.Inlines.Add(span);
            }
            else
            {
                block.Inlines.Add(run);
            }
            if (place is { } start)
            {
                Layer.AddRun(run, start + colored.Start);
            }
        }
    }

    /// <summary>
    /// Les commandes d'un bloc <c>commandes</c> (rangée 33B) : chaque ligne, sans son invite, est à taper en révision ; une
    /// ligne vide ou un commentaire ne l'est pas. L'invite, la commande et la fin de la ligne sont des morceaux à part : la
    /// commande se masque seule, l'invite (en retrait de couleur) reste en vue.
    /// </summary>
    private void AddCommands(Paragraph block, string text, int origin)
    {
        var offset = 0;
        var lines = text.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var rest = index + 1 < lines.Length ? line + "\n" : line;
            var restStart = origin + offset;
            if (ReviewMarks.CommandOf(line) is var (start, length))
            {
                ReviewRanges.Add(new ReviewRange(origin + offset + start, origin + offset + start + length));
                CommandLineEnds[origin + offset + start] = origin + offset + line.Length;
                if (start > 0)
                {
                    // Autour du texte, comme la couleur du code : le masquer ou le surligner ne la perd pas.
                    var prompt = new Run(line[..start]);
                    var span = new Span(prompt);
                    span.SetResourceReference(TextElement.ForegroundProperty, TextSecondary);
                    block.Inlines.Add(span);
                    Layer.AddRun(prompt, origin + offset);
                }
                AddCodeRun(block, new Run(line.Substring(start, length)), origin + offset + start);
                rest = rest[(start + length)..];
                restStart = origin + offset + start + length;
            }
            if (rest.Length > 0)
            {
                AddCodeRun(block, new Run(rest), restStart);
            }
            offset += line.Length + 1;
        }
    }

    private void AddCodeRun(Paragraph block, Run run, int start)
    {
        block.Inlines.Add(run);
        Layer.AddRun(run, start);
    }

    /// <summary>
    /// Un tableau, dans son apparence : en-têtes, dernière ligne, bandes, traits et thème. Sans ligne d'apparence, il garde
    /// celle qu'il a toujours eue : la première ligne en en-tête, tous les traits, les neutres de l'application.
    /// </summary>
    private Table BuildTable(RenderElement element)
    {
        var look = element.Look ?? TableLook.Default;
        var colors = TableBrushes.Of(look.Theme);
        var table = new Table { CellSpacing = 0, Margin = new Thickness(0, 0, 0, 12) };
        _tables.Add(table);
        if (_comfort.IsRuled)
        {
            // Un tableau n'écrit pas sur les lignes du papier : il garde l'interligne du texte, et un fond plein, celui de
            // la feuille, pour que la réglure ne passe pas à travers ses cases.
            table.LineHeight = _comfort.Size * _comfort.LineSpacing;
            table.LineStackingStrategy = LineStackingStrategy.MaxHeight;
            table.SetResourceReference(TextElement.BackgroundProperty, Surface);
        }
        var groups = element.Children.OfType<RenderElement>().ToList();
        var columns = groups.SelectMany(group => group.Children.OfType<RenderElement>()).Max(row => row.Children.OfType<RenderElement>().Count());
        var count = groups.Sum(group => group.Children.OfType<RenderElement>().Count());
        var (natural, minimum) = ColumnWidths(groups, columns);
        // Des proportions, jamais des pixels : une fenêtre étroite resserre le tableau sans le faire déborder. WPF les veut
        // petites : de grandes valeurs d'étoile défont la mise en page du tableau.
        foreach (var width in natural)
        {
            table.Columns.Add(new TableColumn { Width = new GridLength(width / StarUnit, GridUnitType.Star) });
        }
        // Ajusté à son contenu : une colonne élastique prend le reste de la ligne. Elle a des cases vides, sans trait ni
        // fond : une colonne sans case n'aurait aucune largeur.
        var rest = look.FullWidth ? 0 : TableBudget - natural.Sum();
        // La vue partage la largeur réelle du texte, voir TableSizing : toute la ligne, ou, ajusté, ce que les colonnes
        // demandent et pas plus, dans une colonne de texte plus étroite que celle prévue ici comme dans une plus large.
        table.Tag = new TableSizing(minimum, natural, Fitted: !look.FullWidth);
        if (rest > 0)
        {
            table.Columns.Add(new TableColumn { Width = new GridLength(rest / StarUnit, GridUnitType.Star) });
        }
        var index = 0;
        foreach (var group in groups)
        {
            var rows = new TableRowGroup();
            foreach (var row in group.Children.OfType<RenderElement>())
            {
                // La ligne d'en-tête se reconnaît : la mise en pages la répète en haut de chaque page du tableau.
                var line = new TableRow { Tag = group.Tag == "thead" && look.HeaderRow ? SheetDocumentViewer.HeaderRowMark : null };
                var column = 0;
                foreach (var cell in row.Children.OfType<RenderElement>())
                {
                    line.Cells.Add(BuildCell(cell, new TablePlace(look, colors, index, column, count, columns)));
                    column++;
                }
                if (rest > 0)
                {
                    line.Cells.Add(new TableCell { ColumnSpan = columns - column + 1 });
                }
                rows.Rows.Add(line);
                index++;
            }
            table.RowGroups.Add(rows);
        }
        return table;
    }

    private static SolidColorBrush FrozenInk()
    {
        var ink = new SolidColorBrush();
        ink.Freeze();
        return ink;
    }

    /// <summary>
    /// Pour chaque colonne, la largeur de sa plus longue case sur une seule ligne, sans dépasser <see cref="ColumnMaximum"/> : la
    /// part qu'elle demande ; et celle de son plus long mot : en deçà, un mot se couperait.
    /// </summary>
    private (double[] Natural, double[] Minimum) ColumnWidths(List<RenderElement> groups, int columns)
    {
        var typeface = new Typeface(_comfort.Family ?? new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        var natural = Enumerable.Repeat(ColumnMinimum, columns).ToArray();
        var minimum = Enumerable.Repeat(ColumnMinimum, columns).ToArray();
        var words = new Dictionary<string, double>(StringComparer.Ordinal);
        double Measure(string text) => new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, _comfort.Size, MeasureInk, 1.0).WidthIncludingTrailingWhitespace;
        foreach (var row in groups.SelectMany(group => group.Children.OfType<RenderElement>()))
        {
            var column = 0;
            foreach (var cell in row.Children.OfType<RenderElement>())
            {
                var content = cell.TextContent();
                natural[column] = Math.Max(natural[column], Math.Min(ColumnMaximum, Measure(content) + CellRoom));
                foreach (var word in content.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!words.TryGetValue(word, out var width))
                    {
                        width = Measure(word);
                        words[word] = width;
                    }
                    minimum[column] = Math.Max(minimum[column], Math.Min(ColumnMaximum, width + CellRoom));
                }
                column++;
            }
        }
        return (natural, minimum);
    }

    private TableCell BuildCell(RenderElement cell, TablePlace place)
    {
        var paragraph = new Paragraph
        {
            Margin = default,
            TextAlignment = cell.Alignment switch
            {
                "center" => TextAlignment.Center,
                "right" => TextAlignment.Right,
                _ => TextAlignment.Left,
            },
        };
        AddInlines(cell, paragraph.Inlines, 0, false);
        var result = new TableCell(paragraph) { Padding = new Thickness(8, 4, 8, 4), BorderThickness = place.Border };
        result.SetResourceReference(TableCell.BorderBrushProperty, place.IsTotal || place.Look.Lines == TableLines.Header ? place.Paints.Total : place.Paints.Line);
        if (place.IsHeader)
        {
            result.FontWeight = FontWeights.SemiBold;
            result.SetResourceReference(TextElement.BackgroundProperty, place.Paints.Header);
            result.SetResourceReference(TextElement.ForegroundProperty, place.Paints.HeaderText);
        }
        else if (place.IsBand)
        {
            result.SetResourceReference(TextElement.BackgroundProperty, place.Paints.Band);
        }
        if (place.IsTotal)
        {
            result.FontWeight = FontWeights.SemiBold;
        }
        if (place.IsHiddenInReview && Descendants(cell).OfType<RenderText>().Select(text => _pieces.GetValueOrDefault(text)).OfType<TextPiece>().ToList() is { Count: > 0 } pieces)
        {
            ReviewCells.Add((pieces[0].Start, pieces[^1].End));
        }
        return result;
    }

    private static Paragraph BuildRule()
    {
        var rule = new Paragraph { Margin = new Thickness(0, 12, 0, 16), BorderThickness = new Thickness(0, 0, 0, 1), FontSize = 1, LineHeight = 1, LineStackingStrategy = LineStackingStrategy.BlockLineHeight };
        rule.SetResourceReference(Block.BorderBrushProperty, Divider);
        return rule;
    }

    private BlockUIContainer BuildFormulaBlock(RenderElement element)
    {
        var slot = new Border { HorizontalAlignment = HorizontalAlignment.Center };
        PlaceFormula(slot, element.Formula!, _comfort.Size * 1.2, block: true);
        var container = new BlockUIContainer(slot) { Margin = new Thickness(0, 4, 0, 16) };
        RegisterFormula(element, container, slot);
        return container;
    }

    private void RegisterFormula(RenderElement element, TextElement container, Border slot)
    {
        if (_pieces.TryGetValue(element, out var piece))
        {
            Layer.AddFormula(container, slot, piece.Start, piece.End);
        }
    }

    private void PlaceFormula(Border slot, string source, double size, bool block)
    {
        if (_formulas++ < FormulasAtOnce)
        {
            slot.Child = FormulaOf(source, size, block);
        }
        else
        {
            slot.Child = FormulaAsText(source, block);
            _pendingFormulas.Enqueue((slot, source, block ? size : -size));
        }
    }

    private void DrawPendingFormulas(int count = FormulasPerTurn)
    {
        for (var i = 0; i < count && _pendingFormulas.TryDequeue(out var formula); i++)
        {
            formula.Slot.Child = FormulaOf(formula.Source, Math.Abs(formula.Size), formula.Size > 0);
        }
    }

    /// <summary>
    /// Une formule dessinée par WpfMath ; sinon, avec le moteur web, composée par KaTeX dans la page cachée (le repli du plan,
    /// §2.6), à la taille et dans la couleur du texte ; sinon, ou fausse, sa source, lisible.
    /// </summary>
    private UIElement FormulaOf(string source, double size, bool block)
    {
        var formula = FormulaOrPicture(source, size, block, Pictures, WebFormula.ColorOf(_findBrush(Text)), () => Grew?.Invoke());
        if (formula is WebFormula web)
        {
            _images.Add(web.Drawn);
        }
        return formula;
    }

    /// <summary>
    /// Une formule dessinée par WpfMath ; sinon, avec <paramref name="engine"/>, celle que compose la page cachée dans la
    /// couleur <paramref name="color"/> (celle de l'endroit où elle se pose, si elle ne se sait pas encore) ; sinon sa source.
    /// </summary>
    internal static UIElement FormulaOrPicture(string source, double size, bool block, IMermaidEngine? engine, string? color, Action? grew = null) =>
        Drawn(source, size, block)
        ?? (engine is null ? FormulaAsText(source, block) : new WebFormula(engine, source, block, size, FormulaAsText(source, block), color) { Grew = grew });

    /// <summary>
    /// Ce que ce moteur ne connaît pas et qui se traduit : deux fractions de KaTeX, qui se lisent très bien comme une fraction
    /// ordinaire, et l'écriture chimique <c>\ce{…}</c> (voir <see cref="ChemicalFormula"/>).
    /// </summary>
    internal static string Drawable(string source) =>
        ChemicalFormula.Expand(source).Replace("\\tfrac", "\\frac", StringComparison.Ordinal).Replace("\\dfrac", "\\frac", StringComparison.Ordinal);

    /// <summary>Une formule dessinée ; une large se réduit plutôt que de faire défiler la page. Inconnue, elle reste lisible.</summary>
    internal static UIElement FormulaOrText(string source, double size, bool block) => Drawn(source, size, block) ?? FormulaAsText(source, block);

    /// <summary>La formule dessinée par WpfMath ; rien si elle a une commande qu'il ne connaît pas.</summary>
    private static UIElement? Drawn(string source, double size, bool block)
    {
        var drawn = Drawable(source);
        try
        {
            WpfTeXFormulaParser.Instance.Parse(drawn);
        }
        catch (TexException)
        {
            return null;
        }
        var control = new FormulaControl { Formula = drawn, Scale = size, SnapsToDevicePixels = true };
        control.SetResourceReference(Control.ForegroundProperty, Text);
        AutomationProperties.SetName(control, source);
        return block ? new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = control } : control;
    }

    internal static TextBlock FormulaAsText(string source, bool block)
    {
        var text = new TextBlock { Text = block ? $"$${source}$$" : $"${source}$", TextWrapping = TextWrapping.Wrap, ToolTip = ReadingText.FormulaAsText };
        text.SetResourceReference(TextElement.FontFamilyProperty, CodeFont);
        return text;
    }

    private void AddInlines(RenderElement parent, InlineCollection inlines, int depth, bool inLink)
    {
        foreach (var child in parent.Children)
        {
            AddInline(child, inlines, depth, inLink);
        }
    }

    private void AddInline(RenderNode node, InlineCollection inlines, int depth, bool inLink)
    {
        if (node is RenderText text)
        {
            AddText(text, inlines);
            return;
        }
        var element = (RenderElement)node;
        switch (element.Tag)
        {
            case "br":
                inlines.Add(new LineBreak());
                _afterBreak = true;
                break;
            case "span" when element.Formula is { } formula:
                AddFormula(element, formula, inlines);
                break;
            case "span" when depth < MaxInlineDepth:
                AddStyled(element, inlines, depth, inLink);
                break;
            case "img":
                inlines.Add(BuildImage(element));
                break;
            case "a" when depth < MaxInlineDepth:
                AddLink(element, inlines, depth, inLink);
                break;
            case "code" when depth < MaxInlineDepth:
                var code = new Span { FontSize = _inlineSize * 0.92 };
                code.SetResourceReference(TextElement.FontFamilyProperty, CodeFont);
                code.SetResourceReference(TextElement.BackgroundProperty, SurfaceAlt);
                AddSpan(element, code, inlines, depth, inLink);
                break;
            case "em" when depth < MaxInlineDepth:
                AddSpan(element, new Italic(), inlines, depth, inLink);
                break;
            case "strong" when depth < MaxInlineDepth:
                AddBold(element, inlines, depth, inLink);
                break;
            case "u" when depth < MaxInlineDepth:
                AddSpan(element, new Underline(), inlines, depth, inLink);
                break;
            case "s" when depth < MaxInlineDepth:
                AddSpan(element, new Span { TextDecorations = TextDecorations.Strikethrough }, inlines, depth, inLink);
                break;
            case "sup" when depth < MaxInlineDepth:
                AddSpan(element, new Span { BaselineAlignment = BaselineAlignment.Superscript, FontSize = _inlineSize * 0.75 }, inlines, depth, inLink);
                break;
            case "sub" when depth < MaxInlineDepth:
                AddSpan(element, new Span { BaselineAlignment = BaselineAlignment.Subscript, FontSize = _inlineSize * 0.75 }, inlines, depth, inLink);
                break;
            default:
                AddInlines(element, inlines, depth, inLink);
                break;
        }
    }

    /// <summary>Du gras : un trou, en révision. Le gras dans le gras n'en fait qu'un.</summary>
    private void AddBold(RenderElement element, InlineCollection inlines, int depth, bool inLink)
    {
        var pieces = Descendants(element).OfType<RenderText>().Select(text => _pieces.GetValueOrDefault(text)).OfType<TextPiece>().ToList();
        if (_boldDepth == 0 && pieces.Count > 0)
        {
            BoldRanges.Add((pieces[0].Start, pieces[^1].End));
        }
        _boldDepth++;
        AddSpan(element, new Bold(), inlines, depth, inLink);
        _boldDepth--;
    }

    private static IEnumerable<RenderNode> Descendants(RenderElement element) =>
        element.Children.SelectMany(child => child is RenderElement inner ? Descendants(inner) : [child]);

    /// <summary>Un passage coloré ou agrandi par la fiche ; la taille est relative au texte qui l'entoure.</summary>
    private void AddStyled(RenderElement element, InlineCollection inlines, int depth, bool inLink)
    {
        var span = element.TextColor is { } color ? new ColoredSpan(TokenColor.FromHex(color)) : new Span();
        var outer = _inlineSize;
        if (element.FontScale is { } scale)
        {
            _inlineSize = outer * scale;
            span.FontSize = _inlineSize;
        }
        AddSpan(element, span, inlines, depth, inLink);
        _inlineSize = outer;
    }

    private void AddSpan(RenderElement element, Span span, InlineCollection inlines, int depth, bool inLink)
    {
        AddInlines(element, span.Inlines, depth + 1, inLink);
        inlines.Add(span);
    }

    private void AddText(RenderText text, InlineCollection inlines)
    {
        // Un saut de ligne simple se lit comme une espace ; celui qui suit un saut dur est déjà à l'écran.
        var value = text.Value.Replace('\n', ' ');
        // La case d'une tâche se dessine : son écriture compte dans les positions, sans s'afficher.
        var skipped = _taskTexts.Remove(text) ? Math.Min(TaskMarkLength, value.Length) : _afterBreak && value.StartsWith(' ') ? 1 : 0;
        _afterBreak = false;
        var run = new Run(value[skipped..]);
        inlines.Add(run);
        if (_pieces.TryGetValue(text, out var piece))
        {
            Layer.AddRun(run, piece.Start + skipped);
            _lastTextEnd = piece.End;
        }
    }

    private void AddFormula(RenderElement element, string source, InlineCollection inlines)
    {
        var slot = new Border();
        PlaceFormula(slot, source, _comfort.Size, block: false);
        var container = new InlineUIContainer(slot) { BaselineAlignment = BaselineAlignment.Center };
        inlines.Add(container);
        RegisterFormula(element, container, slot);
    }

    private void AddLink(RenderElement element, InlineCollection inlines, int depth, bool inLink)
    {
        var target = ContentTargets.OfLink(element.Target ?? string.Empty, _reading.Folder);
        Span link;
        if (inLink || target is BrokenLink || (!_opensLinks && target is not PageAnchor))
        {
            link = new Span();
            if (target is BrokenLink)
            {
                link.ToolTip = ReadingText.BrokenLink;
                link.TextDecorations = TextDecorations.Underline;
            }
        }
        else
        {
            // Un clic plutôt qu'une commande : une commande s'abonne pour chaque lien, ce qui se sent sur une longue fiche.
            var hyperlink = new Hyperlink { ToolTip = target is ExternalLink external ? external.Address : null, Tag = target };
            hyperlink.Click += (_, _) => _follow(target);
            hyperlink.SetResourceReference(TextElement.ForegroundProperty, LinkBrush);
            link = hyperlink;
            inLink = true;
        }
        if (element.Identifier is { } identifier)
        {
            Identified[identifier] = link;
        }
        AddSpan(element, link, inlines, depth, inLink);
    }

    /// <summary>Fin du dernier texte posé : la place, dans le texte affiché, de l'image qui le suit.</summary>
    private int _lastTextEnd;

    /// <summary>Rang de la prochaine image, parmi toutes celles de la fiche, affichables ou non.</summary>
    private int _imageCount;

    private Inline BuildImage(RenderElement element)
    {
        var index = _imageCount++;
        var target = ContentTargets.OfImage(element.Target ?? string.Empty, _reading.Folder);
        if (target is BlockedImage blocked)
        {
            return BuildNotice(ReadingText.Blocked(blocked));
        }
        var svg = target is VaultImage { Path: var path } && path.EndsWith(".svg", StringComparison.OrdinalIgnoreCase) ? path : null;
        if (svg is not null && Pictures is null)
        {
            return BuildNotice($"{ReadingText.SvgLater} : {svg[(svg.LastIndexOf('/') + 1)..]}");
        }
        // Son rang la désigne quand on pose ou retire ses masques.
        var image = new Image { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Tag = index };
        AutomationProperties.SetName(image, element.AlternativeText ?? string.Empty);
        UIElement shown = image;
        if (!element.Masks.IsDefaultOrEmpty)
        {
            // Le cache partage la case de l'image : il prend sa taille, et ses zones gardent leur place.
            var overlay = new ImageMaskOverlay(index, element.Masks);
            overlay.SetResourceReference(ImageMaskOverlay.FillProperty, MaskFill);
            overlay.SetResourceReference(ImageMaskOverlay.StrokeProperty, TextSecondary);
            AutomationProperties.SetName(overlay, ReadingText.MaskedZones(element.Masks.Length));
            var stack = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            stack.Children.Add(image);
            stack.Children.Add(overlay);
            shown = stack;
            MaskedImages.Add((overlay, _lastTextEnd));
        }
        var look = element.ImageLook;
        if (look.Width is not null || look.Align != ImageAlign.Inline)
        {
            // Réglée dans l'onglet Image : sa largeur se compte sur celle du texte, et sa place sur la ligne entière.
            shown = new ImageHost { Child = shown, Percent = look.Width, Align = look.Align };
        }
        var container = new InlineUIContainer(shown) { BaselineAlignment = BaselineAlignment.Center };
        _newPictures.Add(container);
        _images.Add(svg is not null ? LoadSvgAsync(container, image, svg) : LoadImageAsync(container, image, target, look));
        return container;
    }

    /// <summary>La couleur d'un masque : celle d'un trou du texte.</summary>
    private const string MaskFill = "Kyf.Brush.PillPassageBackground";

    private static Span BuildNotice(string message)
    {
        var notice = new Span(new Run(message)) { FontSize = Typography.Caption.Size };
        notice.SetResourceReference(TextElement.BackgroundProperty, SurfaceAlt);
        notice.SetResourceReference(TextElement.ForegroundProperty, TextSecondary);
        return notice;
    }

    /// <summary>Une image SVG passe par la page cachée, qui la rend sans qu'aucun script ni adresse n'y agisse.</summary>
    private async Task LoadSvgAsync(InlineUIContainer container, Image image, string path)
    {
        var content = await Task.Run(() => _reading.ReadImage(path)).ConfigureAwait(true);
        var picture = content.Succeeded && Pictures is { } engine
            ? await engine.DrawSvgAsync(content.Value).ConfigureAwait(true)
            : null;
        if (picture is null)
        {
            ShowUnreadable(container);
            return;
        }
        try
        {
            using var stream = new MemoryStream(picture.Png.ToArray());
            image.Source = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            image.MaxWidth = picture.Width;
            Grew?.Invoke();
        }
        catch (Exception problem) when (problem is NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException)
        {
            ShowUnreadable(container);
        }
    }

    private static void ShowUnreadable(InlineUIContainer container)
    {
        var notice = new TextBlock { Text = ReadingText.UnreadableImage, FontSize = Typography.Caption.Size };
        notice.SetResourceReference(TextBlock.ForegroundProperty, TextSecondary);
        container.Child = notice;
    }

    private async Task LoadImageAsync(InlineUIContainer container, Image image, ImageTarget target, ImageLook look)
    {
        var bitmap = await Task.Run(() => Framed(ReadBitmap(target), look.Crop)).ConfigureAwait(true);
        if (bitmap is not null)
        {
            // Comme en écriture : un pixel de l'image vaut un pixel de la fiche, quelle que soit la résolution inscrite dans
            // le fichier, et l'image ne dépasse pas la largeur du texte. Sa hauteur ne l'est que sur une feuille : seule sur sa
            // ligne et plus haute qu'une page, la mise en pages l'y ramène.
            image.StretchDirection = StretchDirection.Both;
            // Une largeur choisie peut aussi l'agrandir : elle n'est alors plus bornée à ses pixels.
            image.MaxWidth = look.Width is null ? bitmap.PixelWidth : double.PositiveInfinity;
            image.Source = bitmap;
            Grew?.Invoke();
        }
        else
        {
            ShowUnreadable(container);
        }
    }

    /// <summary>L'image réduite à son cadre ; entière s'il n'y en a pas. Le fichier n'est pas touché.</summary>
    private static BitmapSource? Framed(BitmapImage? bitmap, ImageMask? crop)
    {
        if (bitmap is null || crop is not { } frame)
        {
            return bitmap;
        }
        var left = Math.Clamp((int)Math.Round(frame.X * bitmap.PixelWidth), 0, bitmap.PixelWidth - 1);
        var top = Math.Clamp((int)Math.Round(frame.Y * bitmap.PixelHeight), 0, bitmap.PixelHeight - 1);
        var width = Math.Clamp((int)Math.Round(frame.Width * bitmap.PixelWidth), 1, bitmap.PixelWidth - left);
        var height = Math.Clamp((int)Math.Round(frame.Height * bitmap.PixelHeight), 1, bitmap.PixelHeight - top);
        var framed = new CroppedBitmap(bitmap, new Int32Rect(left, top, width, height));
        framed.Freeze();
        return framed;
    }

    private BitmapImage? ReadBitmap(ImageTarget target)
    {
        var content = target is VaultImage vault
            ? _reading.ReadImage(vault.Path) is { Succeeded: true } outcome ? outcome.Value : null
            : EmbeddedContent(((EmbeddedImage)target).Data);
        if (content is null)
        {
            return null;
        }
        try
        {
            return Decode(content);
        }
        catch (Exception problem) when (problem is NotSupportedException or FileFormatException or ArgumentException or InvalidOperationException or IOException or OverflowException)
        {
            return null;
        }
    }
}
