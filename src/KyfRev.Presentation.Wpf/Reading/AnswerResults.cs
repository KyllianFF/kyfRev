using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using KyfRev.DesignSystem.Controls;
using KyfRev.Domain.Answers;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Reading;

/// <summary>
/// La comparaison d'une réponse tapée (rangée 33A), telle qu'elle se montre sous le trou d'une fiche ou sur la carte d'une
/// définition : le signe (✓, ≈, ✗) dans une pastille, le libellé, la phrase avec la réponse tapée et ses marques (en trop :
/// barré et encadré ; ce qui manque : souligné), et « Je l'avais quand même » pour un écart. L'écart ne se dit jamais par la
/// seule couleur, et le lecteur d'écran dit la phrase entière dès qu'elle paraît.
/// </summary>
internal static class AnswerResults
{
    private const string Surface = "Kyf.Brush.SurfaceAlt";
    private const string Success = "Kyf.Brush.Success";
    private const string Warning = "Kyf.Brush.Warning";
    private const string Secondary = "Kyf.Brush.TextSecondary";
    private const string UiFont = "Kyf.Font.Ui";

    /// <summary>La comparaison d'une réponse.</summary>
    /// <param name="answer">La réponse.</param>
    /// <param name="compact">Dans une case ou au bout d'un élément de liste : une réponse retrouvée n'y dit que son libellé.</param>
    /// <param name="accept">Ce que fait « Je l'avais quand même », avec le nom du trou ; rien : le bouton n'est pas proposé.</param>
    public static FrameworkElement Build(HoleAnswer answer, bool compact, Action<string>? accept)
    {
        ArgumentNullException.ThrowIfNull(answer);
        // Rien ne vient du texte autour : ni le pas d'un papier réglé, ni le gras d'un élément qui ressort.
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, LineHeight = double.NaN, LineStackingStrategy = LineStackingStrategy.MaxHeight, FontWeight = FontWeights.Normal, FontStyle = FontStyles.Normal };
        text.SetResourceReference(TextBlock.FontFamilyProperty, UiFont);
        text.FontSize = DesignSystem.Tokens.Typography.Body.Size;
        text.Inlines.Add(new InlineUIContainer(Badge(answer)) { BaselineAlignment = BaselineAlignment.Center });
        text.Inlines.Add(new Run(" "));
        text.Inlines.Add(new Bold(new Run(AnswerText.Label(answer))));
        if (answer.WithHint)
        {
            text.Inlines.Add(new Run(AnswerText.WithHint));
        }
        var (before, quotes, after) = AnswerText.Detail(answer, answer.Expected);
        if (!compact || answer.Check is not { Verdict: AnswerVerdict.Identical or AnswerVerdict.Accepted })
        {
            text.Inlines.Add(new Run($" : {before}"));
            if (quotes)
            {
                AddTyped(text.Inlines, answer);
            }
            text.Inlines.Add(new Run(after));
        }
        if (answer.WithHint)
        {
            // Avec l'indice, c'est « hésitant » quoi qu'il arrive : la pastille le rappelle, au bout de la phrase.
            text.Inlines.Add(new Run(" "));
            text.Inlines.Add(new InlineUIContainer(Noted()) { BaselineAlignment = BaselineAlignment.Center });
        }
        AutomationProperties.SetName(text, AnswerText.Spoken(answer, answer.Expected));
        AutomationProperties.SetLiveSetting(text, AutomationLiveSetting.Polite);
        // À l'étroit (une fenêtre de 470 pixels, une ligne de liste), « Je l'avais quand même » passe sous la phrase au lieu de
        // la réduire à une lettre par ligne.
        var row = new AdaptiveRow { MainMinWidth = compact ? 120 : 180, Spacing = 8, StackedSpacing = 2 };
        row.Children.Add(text);
        if (accept is not null && answer is { Check: not null, IsFound: false })
        {
            var button = new Button { Content = AnswerText.Accept, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Tag = answer.Key };
            button.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.Button.Subtle");
            button.Click += (_, _) => accept(answer.Key);
            AdaptiveRow.SetPart(button, AdaptiveRowPart.Trailing);
            row.Children.Add(button);
        }
        var view = new Border { Child = row, CornerRadius = new CornerRadius(6), Padding = compact ? new Thickness(6, 2, 6, 2) : new Thickness(10, 6, 10, 6), Tag = answer.Key };
        view.SetResourceReference(Border.BackgroundProperty, Surface);
        view.SetResourceReference(TextElement.ForegroundProperty, "Kyf.Brush.Text");
        if (compact)
        {
            view.Margin = new Thickness(8, 0, 0, 0);
        }
        view.Loaded += (_, _) => Announce(text);
        return view;
    }

    /// <summary>« noté : hésitant », en petite pastille cerclée.</summary>
    private static Border Noted()
    {
        var label = new TextBlock { Text = ConfidenceText.NotedHesitant, FontSize = DesignSystem.Tokens.Typography.Caption.Size, LineHeight = double.NaN };
        label.SetResourceReference(TextBlock.ForegroundProperty, Secondary);
        var pill = new Border { Child = label, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 0, 7, 1), Tag = ConfidenceText.NotedHesitant };
        pill.SetResourceReference(Border.BorderBrushProperty, "Kyf.Brush.Divider");
        pill.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Surface");
        return pill;
    }

    /// <summary>La hauteur de la comparaison d'une case : celle d'une ligne de texte, elle ne fait pas grandir la case.</summary>
    public const double InCellHeight = 24;

    /// <summary>
    /// La comparaison d'une réponse dans une case de tableau, sur une seule ligne : la pastille et le mot tapé, barré s'il
    /// diffère ; « Je l'avais quand même » y est un petit bouton coché (son nom et son infobulle le disent), et aussi dans le
    /// menu du clic droit. La phrase entière est dans l'infobulle et dite au lecteur d'écran.
    /// </summary>
    /// <param name="answer">La réponse.</param>
    /// <param name="accept">Ce que fait « Je l'avais quand même », avec le nom du trou ; rien : le bouton n'est pas proposé.</param>
    public static FrameworkElement BuildInCell(HoleAnswer answer, Action<string>? accept)
    {
        ArgumentNullException.ThrowIfNull(answer);
        var spoken = AnswerText.Spoken(answer, answer.Expected);
        var missed = answer is { Check: not null, IsFound: false };
        var word = new TextBlock
        {
            Text = answer.Typed,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 2, 0),
            LineHeight = double.NaN,
            LineStackingStrategy = LineStackingStrategy.MaxHeight,
            FontWeight = FontWeights.Normal,
            FontStyle = FontStyles.Normal,
            FontSize = DesignSystem.Tokens.Typography.Caption.Size,
            TextDecorations = missed ? TextDecorations.Strikethrough : null,
        };
        word.SetResourceReference(TextBlock.FontFamilyProperty, UiFont);
        AutomationProperties.SetName(word, spoken);
        AutomationProperties.SetLiveSetting(word, AutomationLiveSetting.Polite);
        var badge = Badge(answer);
        badge.Width = badge.Height = 16;
        badge.CornerRadius = new CornerRadius(8);
        var row = new DockPanel { LastChildFill = true, Height = InCellHeight };
        DockPanel.SetDock(badge, Dock.Left);
        row.Children.Add(badge);
        var view = new Border { Child = row, CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 0, missed && accept is not null ? 0 : 6, 0), Tag = answer.Key, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(6, 0, 0, 0), ToolTip = Sentence(answer) };
        if (missed && accept is not null)
        {
            var button = new Button { Content = DesignSystem.Controls.Icons.Check, Tag = answer.Key, Width = InCellHeight, Height = InCellHeight, MinWidth = 0, MinHeight = 0, Padding = new Thickness(0), FontSize = 12, ToolTip = AnswerText.Accept, VerticalAlignment = VerticalAlignment.Center };
            button.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.Button.Tool");
            button.SetResourceReference(Control.FontFamilyProperty, "Kyf.Font.Icons");
            AutomationProperties.SetName(button, AnswerText.Accept);
            button.Click += (_, _) => accept(answer.Key);
            DockPanel.SetDock(button, Dock.Right);
            row.Children.Add(button);
            var item = new MenuItem { Header = AnswerText.Accept };
            item.Click += (_, _) => accept(answer.Key);
            view.ContextMenu = new ContextMenu { Items = { item } };
        }
        row.Children.Add(word);
        view.SetResourceReference(Border.BackgroundProperty, Surface);
        view.SetResourceReference(TextElement.ForegroundProperty, "Kyf.Brush.Text");
        view.Loaded += (_, _) => Announce(word);
        return view;
    }

    /// <summary>La phrase de la comparaison, telle qu'elle s'écrit sous un trou : l'infobulle de celle d'une case.</summary>
    private static string Sentence(HoleAnswer answer)
    {
        var (before, quotes, after) = AnswerText.Detail(answer, answer.Expected);
        return $"{AnswerText.Label(answer)} : {before}{(quotes ? answer.Typed : string.Empty)}{after}";
    }

    /// <summary>La pastille du signe : pleine pour ce qui est retrouvé ou presque, cerclée pour un écart.</summary>
    private static Border Badge(HoleAnswer answer)
    {
        var different = answer is { Check.Verdict: AnswerVerdict.Different, Accepted: false };
        var tone = answer is { Check.Verdict: AnswerVerdict.Almost or AnswerVerdict.Different, Accepted: false } ? Warning : answer.Check is null ? Secondary : Success;
        var sign = new TextBlock { Text = AnswerText.Sign(answer), FontSize = 12, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, LineHeight = double.NaN, LineStackingStrategy = LineStackingStrategy.MaxHeight };
        var badge = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Child = sign, BorderThickness = new Thickness(different ? 1.5 : 0) };
        if (different)
        {
            badge.SetResourceReference(Border.BorderBrushProperty, tone);
            sign.SetResourceReference(TextBlock.ForegroundProperty, tone);
        }
        else
        {
            badge.SetResourceReference(Border.BackgroundProperty, tone);
            sign.SetResourceReference(TextBlock.ForegroundProperty, "Kyf.Brush.Surface");
        }
        AutomationProperties.SetName(badge, AnswerText.Label(answer));
        return badge;
    }

    /// <summary>La réponse tapée, avec ses marques : ce qui est en trop barré et encadré, ce qui manque souligné.</summary>
    private static void AddTyped(InlineCollection inlines, HoleAnswer answer)
    {
        if (answer.Check is not { } check || answer.Accepted)
        {
            inlines.Add(new Run(answer.Typed));
            return;
        }
        foreach (var piece in check.Typed)
        {
            switch (piece.Mark)
            {
                case AnswerMark.Extra:
                    var struck = new TextBlock { Text = piece.Text, TextDecorations = TextDecorations.Strikethrough };
                    var box = new Border { Child = struck, BorderThickness = new Thickness(1), Padding = new Thickness(1, 0, 1, 0), CornerRadius = new CornerRadius(2) };
                    box.SetResourceReference(Border.BorderBrushProperty, Warning);
                    inlines.Add(new InlineUIContainer(box) { BaselineAlignment = BaselineAlignment.TextBottom });
                    break;
                case AnswerMark.Missing:
                    inlines.Add(new Run(piece.Text) { TextDecorations = TextDecorations.Underline, FontWeight = FontWeights.SemiBold });
                    break;
                default:
                    inlines.Add(new Run(piece.Text));
                    break;
            }
        }
    }

    /// <summary>Le lecteur d'écran dit la comparaison dès qu'elle paraît.</summary>
    private static void Announce(TextBlock text)
    {
        if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
        {
            UIElementAutomationPeer.CreatePeerForElement(text).RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }
}
