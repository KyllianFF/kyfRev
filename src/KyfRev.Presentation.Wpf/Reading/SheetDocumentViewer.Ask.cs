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
/// Un clic sur un trou encore masqué pose sur lui une petite bulle : « Vous le savez ? ». Oui : le champ s'ouvre dans ce
/// trou-là, prêt à taper ; Non : le trou s'affiche, comme avant. La bulle se ferme par Échap ou un clic ailleurs ; O et N y
/// répondent. Au clavier, rien ne change : Entrée et Espace affichent le trou suivant, et taper une lettre ouvre le champ du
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
        var confident = holes.AsksConfidence;
        var spoken = confident ? ConfidenceText.BubbleSpoken(rank, holes.All.Count) : AnswerText.AskSpoken(rank, holes.All.Count);
        var yes = confident
            ? AskButton(ConfidenceText.Sure, "Kyf.Button.Primary", spoken, () => Say(hole, Domain.Reviews.ReviewConfidence.Sure), ConfidenceText.SureName)
            : AskButton(AnswerText.AskYes, "Kyf.Button.Primary", spoken, () => Know(hole));
        var no = confident
            ? AskButton(ConfidenceText.Hesitant, "Kyf.Button", spoken, () => Say(hole, Domain.Reviews.ReviewConfidence.Hesitant), ConfidenceText.HesitantName)
            : AskButton(AnswerText.AskNo, "Kyf.Button", spoken, () => DontKnow(hole));
        var bubble = confident
            ? BuildAsk(spoken, ConfidenceText.Question, ConfidenceText.BubbleKeys, yes, no, AskButton(ConfidenceText.Write, "Kyf.Button.Subtle", spoken, () => Know(hole)))
            : BuildAsk(spoken, AnswerText.AskQuestion, AnswerText.AskKeys, yes, no);
        bubble.PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers != ModifierKeys.None)
            {
                return;
            }
            switch (e.Key)
            {
                case Key.O:
                    e.Handled = true;
                    Know(hole);
                    break;
                case Key.N when !confident:
                    e.Handled = true;
                    DontKnow(hole);
                    break;
                case Key.D1 or Key.NumPad1 when confident:
                    e.Handled = true;
                    Say(hole, Domain.Reviews.ReviewConfidence.Sure);
                    break;
                case Key.D2 or Key.NumPad2 when confident:
                    e.Handled = true;
                    Say(hole, Domain.Reviews.ReviewConfidence.Hesitant);
                    break;
                case Key.Escape:
                    e.Handled = true;
                    CloseAsk(refocus: true);
                    break;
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
                AskedHole = null;
            }
        };
        _ask = popup;
        _askPlace = place ?? (() => HoleRect(hole));
        AskedHole = hole;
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
            if (ReferenceEquals(_ask, popup) && popup.IsOpen)
            {
                yes.Focus();
            }
        });
        return true;
    }

    /// <summary>« Oui, je l'écris » : la bulle se ferme, le champ s'ouvre dans ce trou, le clavier dedans.</summary>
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

    /// <summary>« Non, montrer » : la bulle se ferme et le trou s'affiche, comme avant.</summary>
    internal void DontKnow(TextHole hole)
    {
        ArgumentNullException.ThrowIfNull(hole);
        CloseAsk(refocus: true);
        Holes?.Reveal(hole.Key);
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
        AskedHole = null;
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

    /// <summary>La bulle : la question, ses réponses et leurs touches, sur une carte flottante aux couleurs du thème.</summary>
    private static Border BuildAsk(string spoken, string asked, string keysText, params Button[] buttons)
    {
        var question = new TextBlock { Text = asked, TextWrapping = TextWrapping.Wrap };
        question.SetResourceReference(StyleProperty, "Kyf.Text.BodyStrong");
        var answers = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        for (var index = 0; index < buttons.Length; index++)
        {
            buttons[index].Margin = new Thickness(0, 0, index < buttons.Length - 1 ? 8 : 0, 8);
            answers.Children.Add(buttons[index]);
        }
        var keys = new TextBlock { Text = keysText, TextWrapping = TextWrapping.Wrap };
        keys.SetResourceReference(StyleProperty, "Kyf.Text.Caption");
        var card = new Border { BorderThickness = new Thickness(1), Padding = new Thickness(14, 12, 14, 8), Child = new StackPanel { Children = { question, answers, keys } } };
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
        var button = new Button { Content = text, MinHeight = 40 };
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
