using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Le volet de l'assistant en Écrire : ses cartes, ses états.</summary>
internal sealed partial class AssistantPane : UserControl
{
    /// <summary>
    /// Le texte proposé, montré comme il se lira : ce qui est entre « == » ou « ** » (masqué en révision) ressort en gras sur
    /// le fond des passages, sans ses signes.
    /// </summary>
    public static readonly DependencyProperty MarkedProperty =
        DependencyProperty.RegisterAttached("Marked", typeof(string), typeof(AssistantPane), new PropertyMetadata(null, (target, change) => Fill((TextBlock)target, change.NewValue as string ?? string.Empty)));

    public AssistantPane()
    {
        InitializeComponent();
    }

    public static string? GetMarked(DependencyObject target) => (string?)target.GetValue(MarkedProperty);

    public static void SetMarked(DependencyObject target, string? value) => target.SetValue(MarkedProperty, value);

    /// <summary>Les morceaux du texte : chacun avec ce qu'il dit et s'il est masqué en révision.</summary>
    internal static IReadOnlyList<(string Text, bool Hidden)> Pieces(string text)
    {
        var pieces = new List<(string, bool)>();
        var at = 0;
        while (at < text.Length)
        {
            var (start, sign) = Next(text, at);
            var end = start < 0 ? -1 : text.IndexOf(sign, start + 2, StringComparison.Ordinal);
            if (end < 0 || end == start + 2)
            {
                pieces.Add((text[at..], false));
                break;
            }
            if (start > at)
            {
                pieces.Add((text[at..start], false));
            }
            pieces.Add((text[(start + 2)..end], true));
            at = end + 2;
        }
        return pieces;
    }

    private static (int Start, string Sign) Next(string text, int from)
    {
        var mark = text.IndexOf("==", from, StringComparison.Ordinal);
        var bold = text.IndexOf("**", from, StringComparison.Ordinal);
        return mark >= 0 && (bold < 0 || mark < bold) ? (mark, "==") : (bold, "**");
    }

    private static void Fill(TextBlock block, string text)
    {
        block.Inlines.Clear();
        foreach (var (piece, hidden) in Pieces(text))
        {
            var run = new Run(piece);
            if (hidden)
            {
                run.FontWeight = FontWeights.SemiBold;
                run.SetResourceReference(TextElement.BackgroundProperty, "Kyf.Brush.PillPassageBackground");
                run.SetResourceReference(TextElement.ForegroundProperty, "Kyf.Brush.PillPassageText");
            }
            block.Inlines.Add(run);
        }
    }
}
