using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Reading;

/// <remarks>
/// Masquer dans un schéma (rangée 34A). En révision, un schéma dont le bloc porte une ligne <c>reviser-cache:</c> cache ce
/// qu'elle dit : la page des dessins pose une barre de largeur fixe sur chaque champ, et dit où il est. Sur chaque barre, un
/// bouton transparent : un clic ou Entrée le dévoile, R ouvre un champ pour taper la réponse, Ctrl+Entrée dévoile tout ; Tab
/// passe de l'un à l'autre dans l'ordre du plan. « Liste » montre les champs sous le plan (en tiroir à l'étroit), que le lecteur
/// d'écran dit un à un (« Adresse de SW-Étage2, masquée »). Ce qui est dévoilé et les réponses tapées sont ceux des trous de la
/// fiche : la vue ne fait que les montrer, et demande à la fiche de dévoiler ou de comparer.
/// </remarks>
internal sealed partial class NetworkView
{
    /// <summary>La fiche est en révision : ce que le bloc demande de cacher l'est.</summary>
    public static readonly DependencyProperty MaskingProperty = DependencyProperty.Register(
        nameof(Masking), typeof(bool), typeof(NetworkView), new PropertyMetadata(false, (sender, _) => ((NetworkView)sender).MaskingChanged()));

    private const string FocusBrush = "Kyf.Brush.Focus";
    private const string SuccessBrush = "Kyf.Brush.Success";
    private const string WarningBrush = "Kyf.Brush.Warning";
    private const string SecondaryBrush = "Kyf.Brush.TextSecondary";
    private const string DividerBrush = "Kyf.Brush.Divider";
    private const string CurrentBrush = "Kyf.Brush.NavigationActiveBackground";

    /// <summary>Le champ où se tape la réponse ne descend pas sous cette largeur.</summary>
    private const double AnswerWidth = 150;

    private static readonly IReadOnlyDictionary<string, HoleAnswer> NoAnswers = new Dictionary<string, HoleAnswer>(StringComparer.Ordinal);

    private readonly Grid _stage = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly Canvas _overlay = new();
    private readonly AdaptiveRow _header = new() { Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed, MainMinWidth = 200, Spacing = 12, StackedSpacing = 6 };
    private readonly TextBlock _summary = new() { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _forgot = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0), Visibility = Visibility.Collapsed };
    private readonly ToggleButton _listButton = new() { Content = NetworkText.List };
    private readonly Button _revealAllButton = new() { Content = NetworkText.RevealAll, Margin = new Thickness(6, 0, 0, 0) };
    private readonly Border _list = new() { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 10, 0, 0), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10) };
    private readonly TextBlock _listCount = new();
    private readonly StackPanel _rows = new();
    private readonly Dictionary<string, Button> _spots = new(StringComparer.Ordinal);
    private readonly List<Border> _badges = [];
    private IReadOnlyList<NetworkField> _fields = [];
    private HashSet<string> _revealed = new(StringComparer.Ordinal);
    private IReadOnlyDictionary<string, HoleAnswer> _answers = NoAnswers;
    private string? _title;
    private string? _current;
    private (string Id, TextBox Box, FrameworkElement Holder)? _typing;
    private bool _reviewBuilt;

    /// <inheritdoc cref="MaskingProperty"/>
    public bool Masking
    {
        get => (bool)GetValue(MaskingProperty);
        set => SetValue(MaskingProperty, value);
    }

    /// <summary>Ce qui est caché maintenant : ce que dit le bloc, en révision ; rien sinon.</summary>
    internal IReadOnlyList<string> HiddenKinds => Masking ? NetworkBlock.HiddenOf(Source) : [];

    /// <summary>Les champs du dessin montré, dans l'ordre du plan ; aucun hors révision.</summary>
    internal IReadOnlyList<NetworkField> Fields => _fields;

    /// <summary>Les champs ont changé : de nouveaux trous pour la fiche.</summary>
    internal Action? FieldsFound { get; set; }

    /// <summary>Demande à la fiche de dévoiler un champ.</summary>
    internal Action<string>? RevealField { get; set; }

    /// <summary>Demande à la fiche de comparer la réponse tapée pour un champ.</summary>
    internal Action<string, string>? AnswerField { get; set; }

    /// <summary>Demande à la fiche de dévoiler tous les champs de ce schéma.</summary>
    internal Action? RevealEvery { get; set; }

    /// <summary>Le champ où se tape une réponse ; rien sans champ ouvert.</summary>
    internal TextBox? AnswerBox => _typing?.Box;

    /// <summary>Le bouton posé sur un champ, pour les essais.</summary>
    internal Button? SpotOf(string id) => _spots.GetValueOrDefault(id);

    /// <summary>Les lignes de la liste des champs.</summary>
    internal IReadOnlyList<Button> Rows => [.. _rows.Children.OfType<Button>()];

    /// <summary>La liste des champs est ouverte.</summary>
    internal bool ShowsList => _list.Visibility == Visibility.Visible || ShowsDrawer;

    /// <summary>Ce que dit l'en-tête : d'où vient le schéma et ce qui est caché.</summary>
    internal string Summary => AutomationProperties.GetName(_summary);

    /// <summary>
    /// Ce que la fiche a dévoilé, et ses réponses tapées, par champ : un champ dévoilé se redessine avec sa valeur, une réponse se
    /// montre sur lui.
    /// </summary>
    internal void ShowState(IReadOnlySet<string> revealed, IReadOnlyDictionary<string, HoleAnswer> answers)
    {
        ArgumentNullException.ThrowIfNull(revealed);
        ArgumentNullException.ThrowIfNull(answers);
        var changed = !_revealed.SetEquals(revealed);
        _revealed = new HashSet<string>(revealed, StringComparer.Ordinal);
        _answers = answers;
        if (changed && HiddenKinds.Count > 0)
        {
            Redraw();
        }
        ShowFields();
    }

    /// <summary>
    /// Ouvre le champ où taper la réponse d'un champ encore caché, avec ce qui vient d'être tapé ; rend faux s'il n'est pas caché
    /// ou pas encore placé.
    /// </summary>
    internal bool OpenAnswer(string id, string typed)
    {
        if (_fields.FirstOrDefault(field => field.Id == id && !field.Revealed) is not { Box: { } box } field || _stage.ActualWidth <= 0)
        {
            return false;
        }
        CloseAnswer(refocus: false);
        var input = new TextBox { Text = typed, MinWidth = AnswerWidth, MinHeight = 0, FontSize = 12, BorderThickness = new Thickness(2), Padding = new Thickness(4, 1, 4, 1), AcceptsReturn = false };
        input.SetResourceReference(Control.BorderBrushProperty, FocusBrush);
        input.SetResourceReference(Control.FontFamilyProperty, "Kyf.Font.Code");
        AutomationProperties.SetName(input, NetworkText.AnswerField(field.Label));
        AutomationProperties.SetHelpText(input, NetworkText.TypingKeys);
        var hint = new TextBlock { Text = NetworkText.TypingKeys, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = AnswerWidth };
        hint.SetResourceReference(StyleProperty, "Kyf.Text.Caption");
        var card = new Border { Child = new StackPanel { Children = { input, hint } }, Padding = new Thickness(4), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1) };
        card.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Surface");
        card.SetResourceReference(Border.BorderBrushProperty, DividerBrush);
        // Sur la barre : le champ a la même largeur pour toutes les réponses, et ne couvre pas le nom au-dessus.
        var width = AnswerWidth + 10;
        input.Width = AnswerWidth;
        var centre = (box.X + (box.Width / 2)) * _stage.ActualWidth;
        Canvas.SetLeft(card, Math.Clamp(centre - (width / 2), 0, Math.Max(0, _stage.ActualWidth - width)));
        Canvas.SetTop(card, Math.Max(0, ((box.Y + (box.Height / 2)) * _stage.ActualHeight) - 16));
        Panel.SetZIndex(card, 10);
        _overlay.Children.Add(card);
        _typing = (id, input, card);
        _current = id;
        input.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
            {
                e.Handled = true;
                SubmitAnswer();
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                CloseAnswer(refocus: true);
            }
        };
        input.LostKeyboardFocus += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (_typing is { } open && open.Box == input && !input.IsKeyboardFocusWithin)
            {
                CloseAnswer(refocus: false);
            }
        });
        ShowRows();
        input.Focus();
        input.CaretIndex = input.Text.Length;
        return true;
    }

    /// <summary>Entrée dans le champ : la réponse part à la fiche, qui la compare ; sans rien de tapé, le champ se dévoile.</summary>
    internal void SubmitAnswer()
    {
        if (_typing is not { } open)
        {
            return;
        }
        var typed = open.Box.Text;
        CloseAnswer(refocus: true);
        if (string.IsNullOrWhiteSpace(typed))
        {
            RevealField?.Invoke(open.Id);
        }
        else
        {
            AnswerField?.Invoke(open.Id, typed);
        }
    }

    /// <summary>Referme le champ de la réponse, sans rien envoyer.</summary>
    internal void CloseAnswer(bool refocus)
    {
        if (_typing is not { } open)
        {
            return;
        }
        _typing = null;
        _overlay.Children.Remove(open.Holder);
        ShowRows();
        if (refocus)
        {
            _spots.GetValueOrDefault(open.Id)?.Focus();
        }
    }

    private void MaskingChanged()
    {
        _revealed.Clear();
        _answers = NoAnswers;
        CloseAnswer(refocus: false);
        _memoryShown = false;
        if (NetworkBlock.HiddenOf(Source).Count > 0 || NetworkBlock.FromMemoryOf(Source))
        {
            Redraw();
        }
        else
        {
            TakeFields([]);
        }
    }

    /// <summary>
    /// L'en-tête, la liste et ce qui les fait agir : posés la première fois qu'un schéma cache quelque chose ; un schéma qu'on
    /// ne fait que lire n'en a pas.
    /// </summary>
    private void BuildReview()
    {
        if (_reviewBuilt)
        {
            return;
        }
        _reviewBuilt = true;
        _summary.SetResourceReference(TextBlock.ForegroundProperty, SecondaryBrush);
        _forgot.Text = NetworkText.ForgotOffered;
        _forgot.SetResourceReference(StyleProperty, "Kyf.Text.Caption");
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _summary, _forgot } };
        AdaptiveRow.SetPart(texts, AdaptiveRowPart.Main);
        _listButton.Click += (_, _) =>
        {
            ShowList(_listButton.IsChecked == true);
            FocusDrawer();
        };
        _revealAllButton.Click += (_, _) => RevealEvery?.Invoke();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { _listButton, _revealAllButton } };
        AdaptiveRow.SetPart(buttons, AdaptiveRowPart.Trailing);
        _header.Children.Add(texts);
        _header.Children.Add(buttons);
        _picture.Children.Add(_header);

        var title = new TextBlock { Text = NetworkText.FieldsTitle, Margin = new Thickness(0, 0, 8, 0) };
        title.SetResourceReference(StyleProperty, "Kyf.Text.BodyStrong");
        _listCount.SetResourceReference(StyleProperty, "Kyf.Text.Caption");
        _listCount.VerticalAlignment = VerticalAlignment.Center;
        // Dans le tiroir, « Tout dévoiler » est au bout du titre : le haut du plan, où il est d'habitude, peut être hors de vue.
        DockPanel.SetDock(_drawerRevealAll, Dock.Right);
        _drawerRevealAll.VerticalAlignment = VerticalAlignment.Center;
        var top = new DockPanel { Margin = new Thickness(12, 10, 12, 6), Children = { _drawerRevealAll, title, _listCount } };
        title.VerticalAlignment = VerticalAlignment.Center;
        var type = new Button { Content = NetworkText.TypeAnswer, Margin = new Thickness(0, 0, 6, 0) };
        type.Click += (_, _) => _ = _current is { } id && OpenAnswer(id, string.Empty);
        var reveal = new Button { Content = NetworkText.Reveal };
        reveal.Click += (_, _) => RevealCurrent();
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Children = { type, reveal } };
        var foot = new StackPanel { Margin = new Thickness(12, 8, 12, 10), Children = { actions, _keys } };
        BuildListBody(top, foot);
        _list.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Surface");
        _list.SetResourceReference(Border.BorderBrushProperty, DividerBrush);
        AutomationProperties.SetName(_list, NetworkText.FieldsTitle);
        Grid.SetRow(_list, 3);
        _picture.Children.Add(_list);
    }

    private void OnReviewKey(object sender, KeyEventArgs e)
    {
        if (HiddenKinds.Count == 0 || e.OriginalSource is TextBox)
        {
            return;
        }
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            RevealEvery?.Invoke();
        }
    }

    private void ShowList(bool shown)
    {
        _listButton.IsChecked = shown;
        PlaceList();
    }

    private void RevealCurrent()
    {
        if (_current is { } id && _fields.Any(field => field.Id == id && !field.Revealed))
        {
            RevealField?.Invoke(id);
        }
    }

    /// <summary>Les champs du dernier dessin : la fiche apprend s'il y en a d'autres.</summary>
    private void TakeFields(IReadOnlyList<NetworkField> fields)
    {
        var changed = !_fields.Select(field => field.Id).SequenceEqual(fields.Select(field => field.Id), StringComparer.Ordinal);
        _fields = fields;
        if (_typing is { } open && !fields.Any(field => field.Id == open.Id && !field.Revealed))
        {
            CloseAnswer(refocus: false);
        }
        ShowFields();
        if (changed)
        {
            FieldsFound?.Invoke();
        }
    }

    private void ShowFields()
    {
        var shown = HiddenKinds.Count > 0 && ShowsPicture;
        if (shown)
        {
            BuildReview();
        }
        _header.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
        PlaceList();
        var revealed = _fields.Count(field => field.Revealed);
        var count = NetworkText.FieldsCount(_fields.Count, revealed);
        var where = NetworkText.Where(_title ?? NetworkText.UntitledSchema, _schemaPages.FirstOrDefault(page => page.Id == _shownPage)?.Name);
        _summary.Inlines.Clear();
        _summary.Inlines.Add(new System.Windows.Documents.Run(where) { FontWeight = FontWeights.SemiBold });
        _summary.Inlines.Add(new System.Windows.Documents.Run($"   {count}"));
        AutomationProperties.SetName(_summary, $"{where}, {count}");
        _listCount.Text = string.Create(CultureInfo.CurrentCulture, $"{_fields.Count} · {revealed} {(revealed > 1 ? "dévoilés" : "dévoilé")}");
        _revealAllButton.IsEnabled = _fields.Any(field => !field.Revealed);
        _drawerRevealAll.IsEnabled = _revealAllButton.IsEnabled;
        _forgot.Visibility = _answers.Values.Any(answer => answer is { Check: not null, IsFound: false }) ? Visibility.Visible : Visibility.Collapsed;
        PlaceSpots();
        ShowRows();
    }

    /// <summary>Les boutons posés sur les champs, à la taille où le dessin est montré ; la main reste sur le même champ.</summary>
    private void PlaceSpots()
    {
        var focused = _spots.FirstOrDefault(spot => spot.Value.IsKeyboardFocused).Key;
        foreach (var placed in _spots.Values.Concat<UIElement>(_badges))
        {
            _overlay.Children.Remove(placed);
        }
        _spots.Clear();
        _badges.Clear();
        if (HiddenKinds.Count == 0 || _stage.ActualWidth <= 0 || _stage.ActualHeight <= 0)
        {
            return;
        }
        foreach (var field in _fields)
        {
            if (field.Box is not { } box)
            {
                continue;
            }
            var spot = Spot(field);
            spot.Width = (box.Width * _stage.ActualWidth) + 6;
            spot.Height = (box.Height * _stage.ActualHeight) + 6;
            Canvas.SetLeft(spot, (box.X * _stage.ActualWidth) - 3);
            Canvas.SetTop(spot, (box.Y * _stage.ActualHeight) - 3);
            _overlay.Children.Add(spot);
            _spots[field.Id] = spot;
            if (field.Revealed && _answers.GetValueOrDefault(field.Id) is { IsFound: false } wrong)
            {
                var badge = Typed(wrong, box);
                _overlay.Children.Add(badge);
                _badges.Add(badge);
            }
        }
        if (focused is not null && _spots.TryGetValue(focused, out var again))
        {
            again.Focus();
        }
    }

    /// <summary>
    /// Le bouton d'un champ : transparent sur une barre (la barre est dans le dessin), cerclé une fois la réponse tapée — vert
    /// si elle est retrouvée, orangé sinon, avec ce qui a été tapé à côté. La couleur n'en dit jamais seule plus que le signe.
    /// </summary>
    private Button Spot(NetworkField field)
    {
        var answer = _answers.GetValueOrDefault(field.Id);
        var spot = new Button { Style = Bare.Value, Template = SpotTemplate.Value, Background = Clear, Tag = field.Id, Cursor = field.Revealed ? null : Cursors.Hand, FocusVisualStyle = null, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0) };
        spot.BorderThickness = answer is null ? new Thickness(0) : new Thickness(2);
        if (answer is not null)
        {
            spot.SetResourceReference(Control.BorderBrushProperty, answer.IsFound ? SuccessBrush : WarningBrush);
        }
        var state = field.Revealed ? field.Value : NetworkText.HiddenState(field.Id);
        var spoken = answer is null ? NetworkText.FieldName(field.Label, state) : $"{NetworkText.FieldName(field.Label, state)}. {AnswerText.Spoken(answer, field.Value)}";
        AutomationProperties.SetName(spot, spoken);
        spot.ToolTip = field.Revealed ? spoken : NetworkText.FieldHint(field.Label);
        spot.GotKeyboardFocus += (_, _) =>
        {
            _current = field.Id;
            spot.BorderThickness = new Thickness(2);
            spot.SetResourceReference(Control.BorderBrushProperty, FocusBrush);
            ShowRows();
        };
        spot.LostKeyboardFocus += (_, _) =>
        {
            spot.BorderThickness = answer is null ? new Thickness(0) : new Thickness(2);
            if (answer is null)
            {
                spot.ClearValue(Control.BorderBrushProperty);
            }
            else
            {
                spot.SetResourceReference(Control.BorderBrushProperty, answer.IsFound ? SuccessBrush : WarningBrush);
            }
        };
        spot.Click += (_, _) =>
        {
            if (!field.Revealed)
            {
                RevealField?.Invoke(field.Id);
            }
        };
        spot.PreviewKeyDown += (_, e) => e.Handled = FieldKey(field, e.Key);
        return spot;
    }

    /// <summary>Faux : ce qui a été tapé, barré, à côté du champ dévoilé ; dessous s'il n'y a pas la place à droite.</summary>
    private Border Typed(HoleAnswer answer, Rect box)
    {
        // Rien ne vient du texte autour : ni le pas d'un papier réglé, ni l'interligne de la fiche.
        var text = new TextBlock { Text = $"✗ {answer.Typed}", FontSize = 11, TextDecorations = TextDecorations.Strikethrough, LineHeight = double.NaN, LineStackingStrategy = LineStackingStrategy.MaxHeight };
        text.SetResourceReference(TextBlock.ForegroundProperty, WarningBrush);
        var badge = new Border { Child = text, Padding = new Thickness(4, 0, 4, 1), CornerRadius = new CornerRadius(4), IsHitTestVisible = false, BorderThickness = new Thickness(1) };
        badge.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Surface");
        badge.SetResourceReference(Border.BorderBrushProperty, WarningBrush);
        badge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var right = ((box.X + box.Width) * _stage.ActualWidth) + 6;
        var fits = right + badge.DesiredSize.Width <= _stage.ActualWidth;
        Canvas.SetLeft(badge, fits ? right : Math.Max(0, Math.Min(box.X * _stage.ActualWidth, _stage.ActualWidth - badge.DesiredSize.Width)));
        Canvas.SetTop(badge, fits ? (box.Y * _stage.ActualHeight) - 1 : ((box.Y + box.Height) * _stage.ActualHeight) + 4);
        Panel.SetZIndex(badge, 5);
        return badge;
    }

    /// <summary>Entrée dévoile, R ouvre le champ de la réponse ; rend vrai si la touche a servi.</summary>
    private bool FieldKey(NetworkField field, Key key)
    {
        if (Keyboard.Modifiers != ModifierKeys.None || field.Revealed)
        {
            return false;
        }
        switch (key)
        {
            case Key.Enter:
                RevealField?.Invoke(field.Id);
                return true;
            case Key.R:
                return OpenAnswer(field.Id, string.Empty);
            default:
                return false;
        }
    }

    /// <summary>La liste des champs, dans l'ordre du plan : son nom, et ce qu'il cache, sa valeur, ou la réponse en cours.</summary>
    private void ShowRows()
    {
        var focused = _rows.Children.OfType<Button>().FirstOrDefault(row => row.IsKeyboardFocused)?.Tag as string;
        _rows.Children.Clear();
        foreach (var field in _fields)
        {
            var typing = _typing?.Id == field.Id;
            var state = typing ? NetworkText.AnswerInProgress : field.Revealed ? field.Value : NetworkText.HiddenState(field.Id);
            var label = new TextBlock { Text = field.Label, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            var value = new TextBlock { Text = state, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            if (field.Revealed && !typing)
            {
                value.FontWeight = FontWeights.SemiBold;
                value.SetResourceReference(TextBlock.FontFamilyProperty, "Kyf.Font.Code");
            }
            else
            {
                value.SetResourceReference(StyleProperty, "Kyf.Text.Caption");
            }
            DockPanel.SetDock(value, Dock.Right);
            var row = new Button
            {
                Style = Bare.Value,
                Template = RowTemplate.Value,
                MinHeight = 0,
                Cursor = Cursors.Hand,
                Tag = field.Id,
                Content = new DockPanel { Children = { value, label } },
                Padding = new Thickness(12, 8, 12, 8),
                BorderThickness = new Thickness(0, 1, 0, 0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = Clear,
            };
            row.SetResourceReference(Control.BorderBrushProperty, DividerBrush);
            row.SetResourceReference(Control.ForegroundProperty, "Kyf.Brush.Text");
            if (field.Id == _current)
            {
                row.SetResourceReference(BackgroundProperty, CurrentBrush);
                row.SetResourceReference(Control.ForegroundProperty, "Kyf.Brush.NavigationActiveText");
            }
            AutomationProperties.SetName(row, NetworkText.FieldName(field.Label, state));
            row.Click += (_, _) =>
            {
                _current = field.Id;
                if (!field.Revealed)
                {
                    RevealField?.Invoke(field.Id);
                }
            };
            row.GotKeyboardFocus += (_, _) => _current = field.Id;
            row.PreviewKeyDown += (_, e) => e.Handled = FieldKey(field, e.Key);
            _rows.Children.Add(row);
        }
        if (focused is not null && _rows.Children.OfType<Button>().FirstOrDefault(row => (string)row.Tag == focused) is { } back)
        {
            back.Focus();
        }
    }

    /// <summary>Les couleurs du dessin, et celles des barres : le fond des trous du texte, et leur trait.</summary>
    private Dictionary<string, string> MaskColors()
    {
        var colors = SchemaIsland.ThemeOf(this);
        foreach (var (variable, resource) in new[] { ("--cache", "Kyf.Brush.PillPassageBackground"), ("--cache-trait", "Kyf.Brush.MarkerPassage") })
        {
            if (TryFindResource(resource) is SolidColorBrush brush)
            {
                colors[variable] = string.Create(CultureInfo.InvariantCulture, $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}");
            }
        }
        return colors;
    }

    /// <summary>Le titre d'un schéma, pour l'en-tête ; rien s'il ne se lit pas.</summary>
    private static string? TitleOf(string text)
    {
        try
        {
            return JsonNode.Parse(text) is JsonObject { } schema && schema["titre"] is JsonValue title && title.GetValueKind() == JsonValueKind.String ? title.GetValue<string>() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Un style vide : le style des boutons de l'application (hauteur, marges) ne s'applique pas aux champs ni aux lignes.</summary>
    /// <summary>Un fond sans couleur, qui garde le bouton cliquable sur toute sa surface (un fond vide ne le serait pas).</summary>
    private static readonly Brush Clear = Frozen(new SolidColorBrush(Colors.Transparent));

    private static Brush Frozen(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    private static readonly Lazy<Style> Bare = new(() =>
    {
        var style = new Style(typeof(Button));
        style.Seal();
        return style;
    });

    private static readonly Lazy<ControlTemplate> SpotTemplate = new(() => Template(alignContent: false));

    private static readonly Lazy<ControlTemplate> RowTemplate = new(() => Template(alignContent: true));

    /// <summary>Un bouton sans habit : une bordure, son fond, son contenu.</summary>
    private static ControlTemplate Template(bool alignContent)
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(alignContent ? 0 : 4));
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        content.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(content);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        template.Seal();
        return template;
    }
}
