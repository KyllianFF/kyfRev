using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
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
        AutomationProperties.SetName(text, AnswerText.Spoken(answer, answer.Expected));
        AutomationProperties.SetLiveSetting(text, AutomationLiveSetting.Polite);
        var row = new DockPanel { LastChildFill = true };
        if (accept is not null && answer is { Check: not null, IsFound: false })
        {
            var button = new Button { Content = AnswerText.Accept, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Tag = answer.Key };
            button.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.Button.Subtle");
            button.Click += (_, _) => accept(answer.Key);
            DockPanel.SetDock(button, Dock.Right);
            row.Children.Add(button);
        }
        row.Children.Add(text);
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
