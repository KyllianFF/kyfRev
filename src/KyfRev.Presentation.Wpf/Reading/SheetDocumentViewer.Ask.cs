using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Reading;

/// <remarks>
/// Un clic sur un trou encore masqué pose sur lui une petite bulle (rangée 32D) : « Avant de voir, vous êtes : Sûr,
/// Hésitant, ou L'écrire », trois boutons de même largeur qui portent chacun leur touche (rangée 43B). Sûr affiche le trou en le disant pour la révision ; L'écrire ouvre le champ dans ce trou-là, prêt à
/// taper. Hésitant laisse la bulle posée et y ajoute un indice et un champ (rangée 39, 39C avec les paliers de la 39B) : une
/// part des lettres de chaque mot, plus à chaque « Plus d'indice » ; Entrée compare, Échap ou « Voir » affiche, et c'est dit
/// « hésitant » quoi qu'il arrive. La bulle se ferme par Échap ou un clic ailleurs ; 1, 2 et O y répondent. Au clavier, rien ne change : Entrée et Espace affichent le trou suivant, et taper une lettre ouvre le champ du
/// trou qui a la main. Les champs des schémas gardent leur façon de faire : on les dévoile et on y tape sur le schéma.
/// </remarks>
internal sealed partial class SheetDocumentViewer
{
    /// <summary>La bulle ne dépasse pas cette largeur ; à l'étroit, elle prend la largeur du texte.</summary>
    internal const double AskWidth = 320;

    /// <summary>La place que l'ombre de la bulle prend autour d'elle (gauche, haut, droite, bas).</summary>
    private static readonly Thickness AskShadow = new(8, 4, 8, 12);

    private Popup? _ask;
    private Func<Rect?>? _askPlace;

    /// <summary>Le contenu de la carte de la bulle ouverte : l'indice s'y ajoute, avant la ligne des touches.</summary>
    private StackPanel? _askContent;

    /// <summary>L'indice ouvert dans la bulle, après « Hésitant » ; rien sinon.</summary>
    private HintState? _hint;

    /// <summary>L'indice de la bulle : son trou, son palier (0 pour le premier) et ce qui le montre.</summary>
    private sealed class HintState(TextHole hole, TextBox box, WrapPanel letters, Button more, TextBlock keys)
    {
        public TextHole Hole { get; } = hole;

        public TextBox Box { get; } = box;

        public WrapPanel Letters { get; } = letters;

        public Button More { get; } = more;

        public TextBlock Keys { get; } = keys;

        public int Tier { get; set; }
    }

    /// <summary>Le champ de l'indice ouvert dans la bulle (pour les essais) ; rien sans indice.</summary>
    internal TextBox? HintField => _hint?.Box;

    /// <summary>Le palier de l'indice ouvert, de 1 à 3 (pour les essais) ; 0 sans indice.</summary>
    internal int HintTier => _hint is { } hint ? hint.Tier + 1 : 0;

    /// <summary>L'indice ouvert, écrit (une case vide : « _ ») ; rien sans indice.</summary>
    internal string? HintWritten => _hint is { } hint ? HoleHint.Written(HintOf(hint)) : null;

    /// <summary>Le jour du tirage des indices : le même trou garde le même indice dans la journée.</summary>
    internal Func<DateOnly> HintDay { get; set; } = () => DateOnly.FromDateTime(DateTime.Today);

    /// <summary>La bulle posée sur un trou ; rien si aucune n'est ouverte.</summary>
    internal Popup? AskBubble => _ask is { IsOpen: true } ask ? ask : null;

    /// <summary>Le trou sur lequel la bulle est posée ; rien sans bulle.</summary>
    internal TextHole? AskedHole { get; private set; }

    /// <summary>Un clic sur un trou encore masqué, ou sur une zone masquée d'une image : la bulle s'y pose ; rend faux s'il n'y en a pas.</summary>
    internal bool AskHoleAt(object? source)
    {
        if (source is ImageMaskOverlay overlay)
        {
            return overlay.MaskAt(Mouse.GetPosition(overlay)) is { } mask && AskZone(overlay, mask);
        }
        return _built?.Layer.HoleAt(source) is { } hole && Ask(hole);
    }

    /// <summary>La bulle sur une zone masquée d'une image.</summary>
    internal bool AskZone(ImageMaskOverlay overlay, int mask)
    {
        ArgumentNullException.ThrowIfNull(overlay);
        if (mask < 0 || mask >= overlay.Masks.Length || Holes is not { IsActive: true } holes)
        {
            return false;
        }
        var key = ImageMaskOverlay.KeyOf(overlay.ImageIndex, mask);
        var zone = holes.Hidden.FirstOrDefault(hole => hole.Key == key);
        return zone is not null && Ask(zone, () => overlay.IsVisible && overlay.IsDescendantOf(this) ? overlay.TransformToAncestor(this).TransformBounds(overlay.RectOf(overlay.Masks[mask])) : null);
    }

    /// <summary>Pose la bulle sur un trou encore masqué ; rend faux s'il est affiché, ou s'il est sur un schéma.</summary>
    internal bool Ask(TextHole hole, Func<Rect?>? place = null)
    {
        ArgumentNullException.ThrowIfNull(hole);
        if (Holes is not { IsActive: true } holes || hole.IsNetwork || !holes.Hidden.Contains(hole))
        {
            return false;
        }
        CloseAsk(refocus: false);
        if (_field is not null)
        {
            CloseField(refocus: false);
        }
        var rank = 1;
        while (rank <= holes.All.Count && holes.All[rank - 1] != hole)
        {
            rank++;
        }
        // Avant de voir (rangée 32D) : « Sûr » et « Hésitant » affichent le trou en le disant ; « L'écrire » ouvre le champ.
        var spoken = ConfidenceText.BubbleSpoken(rank, holes.All.Count);
        var yes = AskButton(ConfidenceText.Sure, "Kyf.Button.Primary", spoken, () => Say(hole, Domain.Reviews.ReviewConfidence.Sure), ConfidenceText.SureName);
        var no = AskButton(ConfidenceText.Hesitant, "Kyf.Button", spoken, () => Hesitate(hole), ConfidenceText.HesitantName);
        var write = AskButton(ConfidenceText.Write, "Kyf.Button", spoken, () => Know(hole), ConfidenceText.WriteName);
        yes.Tag = ConfidenceText.SureKey;
        no.Tag = ConfidenceText.HesitantKey;
        write.Tag = ConfidenceText.WriteKey;
        // Ce qui n'a pas de bouton est dit dessous : Entrée affiche sans rien dire.
        var bubble = BuildAsk(spoken, ConfidenceText.Question, ConfidenceText.EnterShows, out var content, yes, no, write);
        bubble.PreviewKeyDown += (_, e) =>
        {
            // Maj est permis : sur un clavier français, 1 et 2 se tapent avec Maj. Ctrl ou Alt font un raccourci. Dans le champ de
            // l'indice, les touches s'écrivent : c'est lui qui répond (OnHintKey).
            if ((Keyboard.Modifiers & ~ModifierKeys.Shift) != ModifierKeys.None || e.OriginalSource is TextBoxBase)
            {
                return;
            }
            switch (e.Key)
            {
                case Key.O:
                    e.Handled = true;
                    Know(hole);
                    break;
                case Key.D1 or Key.NumPad1:
                    e.Handled = true;
                    Say(hole, Domain.Reviews.ReviewConfidence.Sure);
                    break;
                case Key.D2 or Key.NumPad2:
                    e.Handled = true;
                    Hesitate(hole);
                    break;
                case Key.Down when _hint is not null:
                    e.Handled = true;
                    MoreHint();
                    break;
                case Key.Escape:
                    e.Handled = true;
                    if (_hint is not null)
                    {
                        Say(hole, Domain.Reviews.ReviewConfidence.Hesitant);
                    }
                    else
                    {
                        CloseAsk(refocus: true);
                    }
                    break;
            }
        };
        // Le caractère tapé répond aussi, quel que soit le clavier : « 1 » et « 2 » viennent de Maj sur un clavier français, du
        // pavé numérique, ou d'un clavier virtuel qui envoie le caractère plutôt que la touche.
        bubble.PreviewTextInput += (_, e) =>
        {
            if (e.OriginalSource is not TextBoxBase && AnswerOf(e.Text) is { } said)
            {
                e.Handled = true;
                Answer(said);
            }
        };
        var popup = new Popup { Child = bubble, AllowsTransparency = true, StaysOpen = false, PlacementTarget = this, Placement = PlacementMode.Bottom };
        // Elle s'ouvre comme les autres bulles : elle grandit depuis son coin, en fondu (rien si les animations sont coupées).
        KyfRev.DesignSystem.Controls.Transitions.SetGrowsOnOpen(popup, true);
        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(_ask, popup))
            {
                _ask = null;
                _askPlace = null;
                _askContent = null;
                _hint = null;
                AskedHole = null;
                UpdatePills();
            }
        };
        _ask = popup;
        _askContent = content;
        _askPlace = place ?? (() => HoleRect(hole));
        AskedHole = hole;
        // Le trou de la bulle porte l'anneau tant qu'elle est ouverte.
        UpdatePills();
        popup.IsOpen = true;
        // Ouverte, la bulle a ses styles et sa taille : elle se pose ensuite, avant d'être dessinée.
        bubble.UpdateLayout();
        if (!PlaceAsk())
        {
            // Le trou n'est pas à l'écran : la bulle se pose sous le haut du texte, où on la voit.
            popup.PlacementRectangle = new Rect(0, 0, 0, 0);
        }
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            // La bulle est une fenêtre flottante : selon la façon dont on l'ouvre, Windows ne lui donne pas le clavier. Il revient
            // alors au texte, où 1, 2, O et Échap lui répondent (OnConfidenceKey) ; sans cela, il restait sur le dernier bouton
            // cliqué (« Réviser »), et les touches ne répondaient à rien.
            if (ReferenceEquals(_ask, popup) && popup.IsOpen && !yes.Focus() && !IsKeyboardFocusWithin)
            {
                Focus();
            }
        });
        return true;
    }

    /// <summary>Une touche vient de répondre : le caractère qu'elle produit ne s'écrit pas.</summary>
    private bool _answeredByKey;

    /// <summary>
    /// En révision, dans le texte : la touche 1 ou 2 (au-dessus des lettres, avec ou sans Maj, ou au pavé numérique) dit
    /// « sûr » ou « hésitant » ; bulle ouverte, O ouvre le champ de son trou et Échap la ferme. Le clavier reste sur le texte
    /// quand la bulle paraît (c'est une fenêtre flottante) : c'est ici que ses touches arrivent. Sur un clavier français, la
    /// touche 2 sans Maj donne « é » : c'est la touche qui compte, pas le caractère.
    /// </summary>
    /// <returns>Vrai si la touche a répondu.</returns>
    internal bool OnConfidenceKey(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.OriginalSource is TextBoxBase || _hint is not null || Holes is not { IsActive: true } || (Keyboard.Modifiers & ~ModifierKeys.Shift) != ModifierKeys.None)
        {
            return false;
        }
        Domain.Reviews.ReviewConfidence? said = e.Key switch
        {
            Key.D1 or Key.NumPad1 => Domain.Reviews.ReviewConfidence.Sure,
            Key.D2 or Key.NumPad2 => Domain.Reviews.ReviewConfidence.Hesitant,
            _ => null,
        };
        if (said is { } answer)
        {
            Answer(answer);
            _answeredByKey = true;
            // Une touche sans caractère (le pavé verrouillé) ne laisse pas la marque au caractère suivant.
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => _answeredByKey = false);
            return true;
        }
        if (AskedHole is not { } asked)
        {
            return false;
        }
        switch (e.Key)
        {
            case Key.O:
                Know(asked);
                _answeredByKey = true;
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => _answeredByKey = false);
                return true;
            case Key.Escape:
                CloseAsk(refocus: true);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Sûr ou hésitant : pour le trou de la bulle s'il y en a une (hésitant y ouvre l'indice), sinon pour le trou suivant, qu'on
    /// montre.
    /// </summary>
    private void Answer(Domain.Reviews.ReviewConfidence said)
    {
        if (AskedHole is { } asked)
        {
            if (said == Domain.Reviews.ReviewConfidence.Hesitant)
            {
                Hesitate(asked);
            }
            else
            {
                Say(asked, said);
            }
            return;
        }
        if (Holes?.RevealNext(said) is { } shown)
        {
            ShowHole(_built?.Layer.ElementAt(shown.Start));
        }
    }

    /// <summary>« 1 » sûr, « 2 » hésitant ; rien pour un autre caractère.</summary>
    internal static Domain.Reviews.ReviewConfidence? AnswerOf(string text) => text switch
    {
        "1" => Domain.Reviews.ReviewConfidence.Sure,
        "2" => Domain.Reviews.ReviewConfidence.Hesitant,
        _ => null,
    };

    /// <summary>« L'écrire » : la bulle se ferme, le champ s'ouvre dans ce trou, le clavier dedans.</summary>
    internal void Know(TextHole hole)
    {
        ArgumentNullException.ThrowIfNull(hole);
        CloseAsk(refocus: false);
        if (!OpenAnswer(string.Empty, hole) || _field is not { } field)
        {
            return;
        }
        // La bulle refermée rend le clavier à la fenêtre après coup : il revient au champ s'il en est parti.
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (_field == field && !field.Box.IsKeyboardFocusWithin)
            {
                field.Box.Focus();
            }
        });
    }

    /// <summary>« Sûr » ou « Hésitant » (rangée 32D) : la bulle se ferme, le trou s'affiche, et c'est dit pour la révision.</summary>
    internal void Say(TextHole hole, Domain.Reviews.ReviewConfidence confidence)
    {
        ArgumentNullException.ThrowIfNull(hole);
        CloseAsk(refocus: true);
        Holes?.Say(hole.Key, confidence);
    }

    /// <summary>Ferme la bulle ; le clavier revient au texte si on le demande.</summary>
    internal void CloseAsk(bool refocus)
    {
        if (_ask is not { } popup)
        {
            return;
        }
        _ask = null;
        _askPlace = null;
        _askContent = null;
        _hint = null;
        AskedHole = null;
        UpdatePills();
        popup.IsOpen = false;
        if (refocus)
        {
            Focus();
        }
    }

    /// <summary>
    /// Pose la bulle sous son trou, dans la largeur du texte ; au-dessus s'il n'y a pas la place dessous. Rend faux si le trou
    /// n'est pas à l'écran.
    /// </summary>
    private bool PlaceAsk()
    {
        if (_ask is not { Child: FrameworkElement bubble } popup || _askPlace?.Invoke() is not { IsEmpty: false } place)
        {
            return false;
        }
        var widest = Math.Max(0, Math.Min(AskWidth + AskShadow.Left + AskShadow.Right, ActualWidth));
        if (bubble.MaxWidth != widest)
        {
            bubble.MaxWidth = widest;
            bubble.UpdateLayout();
        }
        var size = bubble.RenderSize;
        var below = place.Bottom + size.Height <= ActualHeight || place.Top - size.Height < 0;
        popup.Placement = below ? PlacementMode.Bottom : PlacementMode.Top;
        // L'ombre déborde à gauche : le bord de la bulle s'aligne sur le début du trou, sans sortir du texte.
        popup.HorizontalOffset = Math.Max(-place.Left, Math.Min(-AskShadow.Left, ActualWidth - size.Width - place.Left));
        popup.VerticalOffset = below ? 2 : AskShadow.Bottom - 2;
        popup.PlacementRectangle = place;
        return place.Bottom >= 0 && place.Top <= ActualHeight;
    }

    /// <summary>La vue a défilé : la bulle suit son trou ; elle se ferme s'il sort de l'écran.</summary>
    private void FollowAsk()
    {
        if (_ask is { IsOpen: true } && !PlaceAsk())
        {
            CloseAsk(refocus: false);
        }
    }

    /// <summary>La place d'un trou du texte dans la vue : sa première ligne ; rien s'il n'est pas montré.</summary>
    private Rect? HoleRect(TextHole hole)
    {
        if (_built is not { } built || _scroller is not { } scroller)
        {
            return null;
        }
        var runs = built.Layer.RunsBetween(hole.Start, hole.End);
        var first = runs.Count > 0 ? runs[0] : built.Layer.ElementAt(hole.Start);
        if (first is null)
        {
            return null;
        }
        var start = first.ContentStart.GetCharacterRect(LogicalDirection.Forward);
        if (start.IsEmpty || double.IsInfinity(start.Top))
        {
            return null;
        }
        var end = (runs.Count > 0 ? runs[^1] : first).ContentEnd.GetCharacterRect(LogicalDirection.Backward);
        var width = !end.IsEmpty && Math.Abs(end.Top - start.Top) < 1 && end.Right > start.Left ? end.Right - start.Left : 0;
        var scope = scroller.Content as UIElement ?? scroller;
        if (!scope.IsDescendantOf(this))
        {
            return null;
        }
        var origin = scope.TranslatePoint(start.TopLeft, this);
        return new Rect(origin.X, origin.Y, width, start.Height);
    }

    /// <summary>L'écart entre deux boutons d'une rangée de la bulle.</summary>
    private const double AskGap = 8;

    /// <summary>
    /// Le contenu d'un bouton de la bulle : son nom, puis sa touche (dans <c>Tag</c>) sur une petite pastille de la couleur
    /// du texte du bouton, très atténuée : elle se lit sur le bouton principal comme sur les autres, sans couleur de plus.
    /// </summary>
    private static readonly Lazy<DataTemplate> KeyedLabel = new(() => (DataTemplate)System.Windows.Markup.XamlReader.Parse(
        """
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
          <StackPanel Orientation="Horizontal">
            <TextBlock Text="{Binding}" VerticalAlignment="Center" />
            <Grid Margin="6,0,0,0" VerticalAlignment="Center" MinWidth="18">
              <Border CornerRadius="5" Opacity="0.16" Background="{Binding Foreground, RelativeSource={RelativeSource AncestorType=ButtonBase}}" />
              <TextBlock Text="{Binding Tag, RelativeSource={RelativeSource AncestorType=ButtonBase}}" Margin="4,1" HorizontalAlignment="Center"
                         FontFamily="{DynamicResource Kyf.Font.Code}" FontSize="{DynamicResource Kyf.FontSize.Caption}" FontWeight="SemiBold" />
            </Grid>
          </StackPanel>
        </DataTemplate>
        """));

    /// <summary>
    /// Des boutons de même largeur sur une ligne, quel que soit leur texte : celle du plus large, ou leur part de la bulle.
    /// L'écart entre deux boutons est fait de leurs marges ; celles du bord sont reprises par la rangée.
    /// </summary>
    private static UniformGrid EqualRow(double above, double below, params Button[] buttons)
    {
        var row = new UniformGrid { Rows = 1, Margin = new Thickness(-AskGap / 2, above, -AskGap / 2, below) };
        foreach (var button in buttons)
        {
            button.Margin = new Thickness(AskGap / 2, 0, AskGap / 2, 0);
            button.Padding = new Thickness(6, 0, 6, 0);
            button.MinWidth = 0;
            row.Children.Add(button);
        }
        return row;
    }

    /// <summary>La bulle : la question, ses réponses avec leur touche, sur une carte flottante aux couleurs du thème.</summary>
    private static Border BuildAsk(string spoken, string asked, string keysText, out StackPanel content, params Button[] buttons)
    {
        var question = new TextBlock { Text = asked, TextWrapping = TextWrapping.Wrap };
        question.SetResourceReference(StyleProperty, "Kyf.Text.BodyStrong");
        var answers = EqualRow(10, 8, buttons);
        var keys = new TextBlock { Text = keysText, TextWrapping = TextWrapping.Wrap };
        keys.SetResourceReference(StyleProperty, "Kyf.Text.Caption");
        content = new StackPanel { Children = { question, answers, keys } };
        var card = new Border { BorderThickness = new Thickness(1), Padding = new Thickness(14, 12, 14, 8), Child = content };
        card.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Surface");
        card.SetResourceReference(Border.BorderBrushProperty, "Kyf.Brush.Divider");
        card.SetResourceReference(Border.CornerRadiusProperty, "Kyf.Radius.Card");
        card.SetResourceReference(TextElement.ForegroundProperty, "Kyf.Brush.Text");
        card.SetResourceReference(TextElement.FontFamilyProperty, "Kyf.Font.Ui");
        AutomationProperties.SetName(card, spoken);
        AutomationProperties.SetLiveSetting(card, AutomationLiveSetting.Assertive);
        // L'ombre a sa propre forme, sous la carte : posée sur elle, elle brouillerait son texte.
        var shadow = new Border { IsHitTestVisible = false };
        shadow.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Surface");
        shadow.SetResourceReference(Border.CornerRadiusProperty, "Kyf.Radius.Card");
        shadow.SetResourceReference(EffectProperty, "Kyf.Elevation.Flyout");
        var bubble = new Grid { Margin = AskShadow, Children = { shadow, card } };
        var host = new Border { Child = bubble, Tag = spoken };
        card.Loaded += (_, _) =>
        {
            if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
            {
                UIElementAutomationPeer.CreatePeerForElement(card).RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            }
        };
        return host;
    }

    private static Button AskButton(string text, string style, string spoken, Action action, string? name = null)
    {
        var button = new Button { Content = text, MinHeight = 40, ContentTemplate = KeyedLabel.Value };
        button.SetResourceReference(StyleProperty, style);
        AutomationProperties.SetHelpText(button, spoken);
        if (name is not null)
        {
            AutomationProperties.SetName(button, name);
        }
        button.Click += (_, _) => action();
        return button;
    }
}
