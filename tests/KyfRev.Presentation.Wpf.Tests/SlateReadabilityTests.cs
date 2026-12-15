using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// « Ardoise » se lit partout où une couleur porte un texte : une fiche en lecture (le tableau « Encre », le code coloré) et ce
/// qui alerte. Avec <c>KYFREV_CAPTURES</c>, chaque essai écrit l'image qu'il a regardée.
/// </summary>
[TestClass]
public sealed class SlateReadabilityTests
{
    private const string Body = """
        # Mitose

        Un tableau à l'encre, puis un bloc de code.

        <!-- kyfrev tableau bandes=lignes theme=encre -->
        | Phase | Durée | Repère |
        |---|---|---|
        | Prophase | 36 min | Les chromosomes se condensent |
        | Métaphase | 3 min | Ils s'alignent |
        | Anaphase | 3 min | Ils se séparent |
        | Télophase | 18 min | Deux noyaux se forment |

        ```cs
        // La durée totale, en minutes.
        public static int Total(string phase)
        {
            const int Seuil = 42;
            if (phase == "prophase") return 36 + Seuil;
            return 3 * 18;
        }
        ```

        """;

    [STATestMethod]
    [DataRow(470d)]
    [DataRow(1200d)]
    public void A_sheet_in_slate_has_a_cool_ink_table_and_numbers_apart_from_keywords(double width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var test = new TestShell();
        test.Design.Theme = ThemeKind.Slate;
        var page = vault.Page();
        var view = new SheetPage { DataContext = page, Width = width, Height = 900 };
        var ground = new Border { Child = view };
        ground.SetResourceReference(Border.BackgroundProperty, DesignKeys.Brush(ColorRole.Background));
        var window = new Window { ShowActivated = false, Left = -10000, Top = -10000, Width = 800, Height = 600, Content = new Canvas { Children = { ground } } };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        // Comme la fenêtre de kyfRev, qui donne la couleur du texte à tout ce qu'elle porte.
        window.SetResourceReference(Control.ForegroundProperty, DesignKeys.Brush(ColorRole.Text));
        window.Resources.Add(new DataTemplateKey(typeof(ReviewBarViewModel)), new DataTemplate(typeof(ReviewBarViewModel)) { VisualTree = new FrameworkElementFactory(typeof(ReviewBar)) });
        window.Show();
        try
        {
            page.LoadCommand.Execute(null);
            UiThread.Until(() => page.Reading is not null && !page.IsLoading && !page.IsSettling);
            view.SheetText.CompleteDocument();
            for (var pass = 0; pass < 6; pass++)
            {
                TestShell.Flush();
                view.UpdateLayout();
            }
            ground.Capture(FormattableString.Invariant($"fiche-lire-ardoise-{width}"));

            // Le tableau « Encre » : les neutres du thème, pas l'ivoire et le brun de « Sombre ».
            var slate = Palette.Slate;
            var rows = Descendants(view.SheetText.Document).OfType<Table>().Single().RowGroups.SelectMany(group => group.Rows).ToList();
            Assert.AreEqual(slate.Text, ButtonStates.Token(rows[0].Cells[0].Background), "l'en-tête");
            Assert.AreEqual(slate.Background, ButtonStates.Token(rows[0].Cells[0].Foreground));
            Assert.AreEqual(slate.Text, ButtonStates.Token(rows[1].Cells[0].BorderBrush), "les traits");
            Assert.AreEqual(slate.SurfaceAlt, ButtonStates.Token(rows[2].Cells[0].Background), "une bande");

            // Le code : les nombres ne se prennent pas pour des mots-clés, et se lisent sur leur fond.
            var spans = Descendants(view.SheetText.Document).OfType<Span>().ToList();
            TokenColor ColorOf(string text) => ButtonStates.Token(spans.First(span => span.Inlines.OfType<Run>().Any(run => run.Text == text)).Foreground);
            var (keyword, number) = (ColorOf("public"), ColorOf("42"));
            Assert.IsGreaterThanOrEqualTo(ContrastRequirements.Text, number.ContrastWith(slate.SurfaceAlt));
            Assert.IsGreaterThan(100, Math.Abs(keyword.R - number.R) + Math.Abs(keyword.G - number.G) + Math.Abs(keyword.B - number.B), $"{number} et {keyword} se confondent");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Le bouton de ce qui ne s'annule pas, « Fermer » de la fenêtre et un message d'erreur : lisibles au repos, sous la souris et enfoncés.</summary>
    [STATestMethod]
    [DataRow(ThemeKind.Light, "clair")]
    [DataRow(ThemeKind.Dark, "sombre")]
    [DataRow(ThemeKind.Slate, "ardoise")]
    public void What_alerts_stays_readable_under_the_mouse_and_under_the_click(ThemeKind theme, string suffix)
    {
        var test = new TestShell();
        test.Design.Theme = theme;
        static Button Make(string style, object content)
        {
            var button = new Button { Content = content, Margin = new Thickness(0, 0, 12, 12), MinWidth = 130 };
            button.SetResourceReference(FrameworkElement.StyleProperty, style);
            return button;
        }
        var danger = Enumerable.Range(0, 3).Select(_ => Make("Kyf.Button.Danger", "Supprimer")).ToList();
        var close = Make("Kyf.Button.WindowClose", "Fermer");
        close.Height = 32;
        var message = new TextBlock { Text = "Ce fichier n'a pas pu être lu.", TextWrapping = TextWrapping.Wrap };
        message.SetResourceReference(TextBlock.ForegroundProperty, DesignKeys.Brush(ColorRole.Critical));
        var line = new WrapPanel();
        danger.ForEach(button => line.Children.Add(button));
        line.Children.Add(close);
        var board = new Border { Width = 640, Padding = new Thickness(20), Child = new StackPanel { Children = { line, message } } };
        board.SetResourceReference(Border.BackgroundProperty, DesignKeys.Brush(ColorRole.Background));
        var window = new Window { ShowActivated = false, Left = -10000, Top = -10000, Width = 800, Height = 300, Content = new Canvas { Children = { board } } };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        TestShell.Flush();
        try
        {
            ButtonStates.Hover(danger[1]);
            ButtonStates.Hover(danger[2]);
            ButtonStates.Press(danger[2]);
            ButtonStates.Hover(close);
            board.Capture($"alertes-{suffix}");

            Assert.AreSame(window.FindResource("Kyf.Brush.CriticalBackground"), danger[0].Background);
            Assert.AreSame(window.FindResource("Kyf.Brush.SurfaceAlt"), danger[1].Background, "sous la souris");
            Assert.AreSame(window.FindResource("Kyf.Brush.Divider"), danger[2].Background, "enfoncé");
            Assert.AreSame(window.FindResource("Kyf.Brush.Critical"), close.Background, "« Fermer » rougit sous la souris");
            foreach (var button in danger.Append(close))
            {
                Assert.IsGreaterThanOrEqualTo(ContrastRequirements.Text, ButtonStates.Contrast(button, button.Foreground), $"{button.Content} sur {ButtonStates.Token(button.Background)}");
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }
}
