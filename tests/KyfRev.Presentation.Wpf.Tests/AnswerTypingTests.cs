using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using KyfRev.Application;
using KyfRev.Domain.Answers;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Taper sa réponse avant de la voir (33A), les commandes abrégées (33B) et les listes dans l'ordre (33C). Avec la variable
/// d'environnement <c>KYFREV_CAPTURES</c> (un dossier), chaque essai y écrit l'image qu'il a regardée.
/// </summary>
[TestClass]
public sealed class AnswerTypingTests
{
    private const string Cell = "Elle est limitée par **la membrane plasmique**.\n\nSon **noyau** contient **l'ADN**, porté par les chromosomes.\n";

    private const string Commands = "Chaque ligne de commande est masquée.\n\n```commandes\nR1# show running-config\nR1# configure terminal\nR1(config)# interface GigabitEthernet0/1\n\nR1(config-if)# no shutdown\nR1# show ip interface brief\n```\n";

    private const string Osi = "## Les sept couches, de bas en haut\n<!-- kyfrev liste ordre -->\n1. Physique\n2. Liaison de données\n3. Réseau\n4. Transport\n";

    private const string Dhcp = "## DHCP\n<!-- kyfrev liste ordre -->\n1. Discover — le client cherche un serveur\n2. Offer — un serveur propose une adresse\n";

    [STATestMethod]
    public void Typing_opens_the_hole_that_has_the_hand_and_enter_compares_and_shows_it()
    {
        var (window, viewer, holes) = Host(Cell);
        try
        {
            Assert.AreEqual("la membrane plasmique", holes.All[0].Expected);
            Assert.AreEqual("l'ADN", holes.All[2].Expected);

            Type(viewer, "m");
            var box = viewer.AnswerField!;
            Assert.AreEqual("m", box.Text);
            Assert.AreEqual("gras:0", viewer.AnsweredHole!.Key);
            Assert.IsTrue(holes.IsTyping);
            Assert.AreEqual(AnswerText.TypingHint, holes.Caption);
            Assert.AreSame(box, FocusManager.GetFocusedElement(FocusManager.GetFocusScope(box)), "le clavier est dans le champ");
            Assert.AreEqual(AnswerText.Field, AutomationProperties.GetName(box));
            Assert.IsInstanceOfType<InlineUIContainer>(box.Parent, "le champ prend la place du trou, dans la ligne");
            Assert.IsFalse(viewer.OpenAnswer("x"), "un seul champ à la fois");

            box.Text = "membranne plasmique";
            Press(box, Key.Enter);

            Assert.IsNull(viewer.AnswerField);
            Assert.IsFalse(holes.IsTyping);
            Assert.AreEqual(AnswerVerdict.Almost, holes.Answers["gras:0"].Check!.Verdict);
            Assert.AreEqual(1, holes.RevealedCount, "Entrée affiche le trou");
            var view = viewer.AnswerViews["gras:0"];
            Assert.IsInstanceOfType<BlockUIContainer>(view.Parent, "la comparaison passe sous le paragraphe");
            Assert.AreEqual("Presque. Une lettre en trop : n. Attendu : la membrane plasmique.", AutomationProperties.GetName(Descendants(view).OfType<TextBlock>().First(text => AutomationProperties.GetName(text).Length > 20)));
            StringAssert.Contains(Text(view), "Presque : une lettre en trop. Tapé : « membranne plasmique ».", StringComparison.Ordinal);

            Type(viewer, "N");
            viewer.AnswerField!.Text = "Noyau";
            viewer.SubmitAnswer();
            StringAssert.Contains(Text(viewer.AnswerViews["gras:1"]), "Identique : « Noyau ». Majuscules, accents et espaces ne comptent pas.", StringComparison.Ordinal);

            Type(viewer, "a");
            viewer.AnswerField!.Text = "acide désoxyribonucléique";
            viewer.SubmitAnswer();
            var different = viewer.AnswerViews["gras:2"];
            StringAssert.Contains(Text(different), "Différent : tapé « acide désoxyribonucléique ».", StringComparison.Ordinal);
            Assert.AreEqual("1 identique, 1 presque, 1 différent", holes.AnswersSummary);
            var second = (BlockUIContainer)viewer.AnswerViews["gras:1"].Parent;
            Assert.AreSame(second.NextBlock, different.Parent, "deux trous d'un même paragraphe : leurs comparaisons dans l'ordre du texte");
            different.Capture("33A-comparaisons");

            var accept = Descendants(different).OfType<Button>().Single();
            Assert.AreEqual(AnswerText.Accept, accept.Content);
            accept.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.IsTrue(holes.Answers["gras:2"].Accepted);
            Assert.AreEqual("1 identique, 1 presque, 1 compté retrouvé", holes.AnswersSummary);
            Assert.IsFalse(Descendants(viewer.AnswerViews["gras:2"]).OfType<Button>().Any(), "compté : plus rien à accepter");

            holes.HideAllCommand.Execute(null);
            Assert.IsEmpty(viewer.AnswerViews, "Remasquer efface les réponses");
            Assert.IsFalse(LogicalChildren(viewer).OfType<BlockUIContainer>().Any(), "rien ne reste dans le document");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void Enter_alone_shows_as_before_and_escape_closes_without_showing()
    {
        var (window, viewer, holes) = Host(Cell);
        try
        {
            var bold = LogicalChildren(viewer).OfType<Run>().Single(run => run.Text == "la membrane plasmique");
            Assert.IsTrue(viewer.OpenAnswer("x"));
            Assert.AreEqual(0.5, bold.FontSize, "le texte masqué ne garde qu'un fil sous le champ");

            Press(viewer.AnswerField!, Key.Escape);
            Assert.IsNull(viewer.AnswerField);
            Assert.AreEqual(0, holes.RevealedCount);
            Assert.AreNotEqual(0.5, bold.FontSize, "il reprend sa place");
            Assert.AreEqual(KyfRev.Presentation.Wpf.Reading.TextLayer.HiddenInk, bold.Foreground, "toujours masqué");
            Assert.AreSame(viewer, FocusManager.GetFocusedElement(FocusManager.GetFocusScope(viewer)), "le clavier revient au texte");

            Assert.IsTrue(viewer.OpenAnswer(" "));
            viewer.AnswerField!.Text = "   ";
            viewer.SubmitAnswer();
            Assert.AreEqual(1, holes.RevealedCount, "Entrée seule affiche, comme avant");
            Assert.IsEmpty(holes.Answers, "rien de tapé, rien de comparé");

            Assert.IsTrue(viewer.OpenAnswer("n"));
            holes.RevealAllCommand.Execute(null);
            Assert.IsNull(viewer.AnswerField, "le trou s'est affiché autrement : le champ s'en va");
            Assert.IsFalse(viewer.OpenAnswer("z"), "plus rien à taper");

            holes.IsActive = false;
            Assert.IsFalse(viewer.OpenAnswer("z"), "hors révision, taper ne fait rien");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_letter_typed_in_the_text_opens_the_field_but_a_space_still_shows()
    {
        var (window, viewer, holes) = Host(Cell);
        try
        {
            viewer.Focus();
            Assert.IsTrue(TextInput(viewer, " ") is false, "l'espace garde son sens");
            Assert.IsTrue(TextInput(viewer, "m"));
            Assert.AreEqual("m", viewer.AnswerField!.Text);
            Assert.IsFalse(TextInput(viewer.AnswerField, "e"), "dans le champ, la lettre s'écrit");

            var field = viewer.AnswerField;
            field.RaiseEvent(new KeyboardFocusChangedEventArgs(Keyboard.PrimaryDevice, 0, field, window) { RoutedEvent = Keyboard.LostKeyboardFocusEvent });
            TestShell.Flush();
            Assert.IsNull(viewer.AnswerField, "un clic ailleurs le referme");
            Assert.AreEqual(0, holes.RevealedCount);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_hidden_cell_takes_its_field_and_its_comparison_in_the_cell()
    {
        var (window, viewer, holes) = Host("<!-- kyfrev tableau reviser-cache=2 -->\n| Protocole | Port |\n|---|---|\n| HTTPS | 443 |\n| SSH | 22 |\n");
        try
        {
            Assert.AreEqual("443", holes.All[0].Expected);
            Assert.IsTrue(viewer.OpenAnswer("4"));
            Assert.IsInstanceOfType<TableCell>(((InlineUIContainer)viewer.AnswerField!.Parent).Parent is Paragraph paragraph ? paragraph.Parent : null);
            viewer.AnswerField.Text = "443";
            viewer.SubmitAnswer();
            var view = viewer.AnswerViews["case:0"];
            Assert.IsInstanceOfType<TableCell>(((Paragraph)((InlineUIContainer)view.Parent).Parent).Parent, "au bout du texte de la case, dans la ligne");
            Assert.AreEqual("443", Descendants(view).OfType<TextBlock>().Single(text => AutomationProperties.GetName(text).Length > 0).Text, "dans une case : le signe et le mot tapé");
            Assert.AreEqual("Identique : 443.", AutomationProperties.GetName(Descendants(view).OfType<TextBlock>().Single(text => text.Text == "443")));
            Assert.IsFalse(Descendants(view).OfType<Button>().Any(), "retrouvé : rien à accepter");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_masked_zone_takes_its_field_under_the_image_with_its_number()
    {
        var (window, viewer, holes) = Host("Une **cellule**.\n\n![Cellule](cellule.png \"kyfrev-masques:10,20,30,20;50,50,20,10\")\n");
        try
        {
            Assert.IsTrue(viewer.RevealNextHole());
            Assert.IsTrue(viewer.OpenAnswer("n"));
            var row = (DockPanel)LogicalTreeHelper.GetParent(viewer.AnswerField!);
            Assert.AreEqual("Zone 1", ((TextBlock)row.Children[0]).Text);
            Assert.AreEqual(AnswerText.ZoneField(1), AutomationProperties.GetName(viewer.AnswerField!));
            viewer.AnswerField!.Text = "noyau";
            viewer.SubmitAnswer();
            var answer = holes.Answers["masque:0:0"];
            Assert.IsNull(answer.Check, "une zone ne se compare pas : la réponse se montre à côté");
            StringAssert.Contains(Text(viewer.AnswerViews["masque:0:0"]), "Tapé : votre réponse « noyau ». Comparez avec la zone affichée.", StringComparison.Ordinal);
            Assert.IsNull(holes.AnswersSummary, "elle ne compte pas dans le résumé");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void Each_command_line_is_a_hole_after_its_prompt_compared_with_the_table()
    {
        var (window, viewer, holes) = Host(Commands);
        try
        {
            holes.Abbreviations = CommandAbbreviations.Read(CommandAbbreviations.CiscoIosSheet)!;
            Assert.AreEqual("commande:0 commande:1 commande:2 commande:3 commande:4", string.Join(' ', holes.All.Select(hole => hole.Key)));
            Assert.AreEqual("show running-config", holes.All[0].Expected);
            Assert.IsTrue(holes.HasCommands);
            Assert.AreEqual(AnswerText.CommandsWithoutTable, holes.Caption);
            Assert.IsTrue(holes.CanCreateTable);
            holes.HasTable = true;
            Assert.AreEqual(AnswerText.CommandsCaption, holes.Caption);
            var prompt = LogicalChildren(viewer).OfType<Run>().First(run => run.Text.StartsWith("R1#", StringComparison.Ordinal));
            Assert.AreNotEqual(KyfRev.Presentation.Wpf.Reading.TextLayer.HiddenInk, prompt.Foreground, "l'invite reste en vue");

            viewer.Capture("33B-avant");
            Assert.IsTrue(viewer.OpenAnswer("s"));
            TestShell.Flush();
            viewer.Capture("33B-champ");
            viewer.AnswerField!.Text = "sh run";
            viewer.SubmitAnswer();
            TestShell.Flush();
            viewer.Capture("33B-une");
            Answer(viewer, "conf t");
            Answer(viewer, "int g0/2");
            Answer(viewer, "no shut g0/1");
            Answer(viewer, "sh ip int bre");

            Assert.AreEqual(AnswerVerdict.Accepted, holes.Answers["commande:0"].Check!.Verdict);
            StringAssert.Contains(Text(viewer.AnswerViews["commande:0"]), "Acceptée : « sh run » vaut « show running-config ».", StringComparison.Ordinal);
            StringAssert.Contains(Text(viewer.AnswerViews["commande:2"]), "Différent : tapé « int g0/2 ».", StringComparison.Ordinal);
            StringAssert.Contains(Text(viewer.AnswerViews["commande:3"]), "Différent : tapé « no shut g0/1 » ; un mot en trop.", StringComparison.Ordinal);
            StringAssert.Contains(Text(viewer.AnswerViews["commande:4"]), "Presque : tapé « sh ip int bre » ; « bre » n'est pas dans la table.", StringComparison.Ordinal);
            Assert.IsInstanceOfType<InlineUIContainer>(viewer.AnswerViews["commande:0"].Parent, "sous sa ligne, dans le bloc");
            Assert.AreEqual("2 acceptées, 1 presque, 2 différents", holes.AnswersSummary);
            var code = (Paragraph)((InlineUIContainer)viewer.AnswerViews["commande:0"].Parent).Parent;
            var written = string.Concat(code.Inlines.SelectMany(InlineRuns).Select(run => run.Text));
            Assert.AreEqual("R1# show running-config\nR1# configure terminal\nR1(config)# interface GigabitEthernet0/1\n\nR1(config-if)# no shutdown\nR1# show ip interface brief", written, "le texte du bloc ne change pas");
            Assert.AreEqual(LineStackingStrategy.MaxHeight, code.LineStackingStrategy, "le bloc prend la hauteur de ses comparaisons");
            viewer.Capture("33B-commandes");
            holes.HideAllCommand.Execute(null);
            Assert.AreEqual(LineStackingStrategy.BlockLineHeight, code.LineStackingStrategy, "et reprend son pas sans elles");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_list_in_order_is_asked_item_by_item_with_the_previous_in_view()
    {
        var (window, viewer, holes) = Host(Osi);
        try
        {
            Assert.AreEqual("ordre:0:1 ordre:0:2 ordre:0:3 ordre:0:4", string.Join(' ', holes.All.Select(hole => hole.Key)));
            Assert.AreEqual(AnswerText.InOrderCaption, holes.Caption);
            Assert.DoesNotContain("kyfrev", Reading(viewer).Map.Text);
            var title = LogicalChildren(viewer).OfType<Paragraph>().First(paragraph => new TextRange(paragraph.ContentStart, paragraph.ContentEnd).Text.StartsWith("Les sept", StringComparison.Ordinal));
            StringAssert.EndsWith(new TextRange(title.ContentStart, title.ContentEnd).Text, " · 1 sur 4", StringComparison.Ordinal);

            Answer(viewer, "Physique");
            Assert.IsTrue(viewer.OpenAnswer("L"));
            Assert.AreEqual("Liste dans l'ordre, élément 2 sur 4. Juste avant : Physique.", AutomationProperties.GetName(viewer.AnswerField!));
            viewer.AnswerField!.Text = "liaison de donnees";
            viewer.SubmitAnswer();
            Assert.IsTrue(viewer.RevealNextHole(), "Entrée seule l'affiche");
            StringAssert.EndsWith(new TextRange(title.ContentStart, title.ContentEnd).Text, " · 4 sur 4", StringComparison.Ordinal);
            var items = LogicalChildren(viewer).OfType<ListItem>().ToList();
            Assert.AreEqual(Brush(window, "Kyf.Brush.TextSecondary"), items[0].Foreground, "les plus anciens restent, en pâle");
            Assert.AreEqual(FontWeights.SemiBold, items[2].FontWeight, "celui juste avant ressort");
            StringAssert.Contains(new TextRange(items[2].ContentStart, items[2].ContentEnd).Text, "juste avant", StringComparison.Ordinal);
            window.Width = 470;
            TestShell.Flush();
            viewer.Capture("33C-liste-470");

            Answer(viewer, "Session");
            StringAssert.EndsWith(new TextRange(title.ContentStart, title.ContentEnd).Text, " · 2 sur 4 du premier coup ; Transport à revoir", StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void Only_what_comes_before_the_dash_is_asked()
    {
        var (window, viewer, holes) = Host(Dhcp);
        try
        {
            Assert.AreEqual("Discover", holes.All[0].Expected);
            Answer(viewer, "discover");
            Assert.AreEqual(AnswerVerdict.Identical, holes.Answers["ordre:0:1"].Check!.Verdict);
            var item = LogicalChildren(viewer).OfType<ListItem>().First();
            StringAssert.Contains(new TextRange(item.ContentStart, item.ContentEnd).Text, "le client cherche un serveur", StringComparison.Ordinal, "la suite s'affiche avec la réponse");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_missing_letter_is_underlined_and_a_missing_word_is_said()
    {
        var (window, viewer, holes) = Host(Cell);
        try
        {
            viewer.SubmitAnswer();
            viewer.CloseField(refocus: false);
            Assert.AreEqual(0, holes.RevealedCount, "sans champ, Entrée et Échap ne font rien ici");

            Answer(viewer, "membrane plasmiqe");
            var view = viewer.AnswerViews["gras:0"];
            Assert.AreEqual("Presque : une lettre en moins. Tapé : « membrane plasmique ».", Text(view));
            var underlined = Descendants(view).OfType<TextBlock>().SelectMany(text => text.Inlines.OfType<Run>()).Single(run => run.TextDecorations == TextDecorations.Underline);
            Assert.AreEqual("u", underlined.Text);
            Assert.AreEqual("Presque. Une lettre en moins : u. Attendu : la membrane plasmique.", AutomationProperties.GetName(Descendants(view).OfType<TextBlock>().First(text => AutomationProperties.GetName(text).Length > 0)));

            Answer(viewer, "noyau");
            Answer(viewer, "ADN double");
            Assert.AreEqual(" » ; un mot en trop.", AnswerText.Detail(holes.Answers["gras:2"], "l'ADN").After);
            var missing = new HoleAnswer("x", "membrane", "membrane plasmique", KyfRev.Domain.Answers.AnswerComparison.Compare("membrane plasmique", "membrane"));
            Assert.AreEqual(" » ; il manque « plasmique ».", AnswerText.Detail(missing, missing.Expected).After);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void The_layer_cuts_a_piece_to_put_something_in_the_text_and_says_when_it_cannot()
    {
        var layer = new TextLayer(_ => null);
        var run = new Run("R1# show run  ");
        var paragraph = new Paragraph(run);
        layer.AddRun(run, 10);

        Assert.IsFalse(layer.InsertAt(5, new LineBreak()), "rien de montré à cet endroit");
        Assert.IsFalse(layer.InsertBefore(40, new LineBreak()));
        Assert.IsTrue(layer.InsertAt(22, new LineBreak(), new Run("après")));
        Assert.AreEqual("R1# show run|\n|après|  ", string.Join('|', paragraph.Inlines.Select(inline => inline is Run piece ? piece.Text : "\n")));
        Assert.IsTrue(layer.InsertBefore(14, new LineBreak()));
        Assert.AreEqual("R1# |\n|show run|\n|après|  ", string.Join('|', paragraph.Inlines.Select(inline => inline is Run piece ? piece.Text : "\n")));
        Assert.AreEqual("show run", string.Concat(layer.RunsBetween(14, 22).Select(piece => piece.Text)));
    }

    private static void Answer(SheetDocumentViewer viewer, string typed)
    {
        Assert.IsTrue(viewer.OpenAnswer(typed[..1]));
        viewer.AnswerField!.Text = typed;
        viewer.SubmitAnswer();
    }

    private static void Type(SheetDocumentViewer viewer, string text) => Assert.IsTrue(viewer.OpenAnswer(text));

    private static void Press(UIElement target, Key key)
    {
        var source = PresentationSource.FromVisual(Window.GetWindow(target) ?? (Visual)target) ?? PresentationSource.CurrentSources.OfType<PresentationSource>().First();
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
    }

    private static bool TextInput(UIElement target, string text)
    {
        var input = new TextCompositionEventArgs(Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, target, text)) { RoutedEvent = UIElement.PreviewTextInputEvent };
        target.RaiseEvent(input);
        return input.Handled;
    }

    private static IEnumerable<Run> InlineRuns(Inline inline) => inline switch
    {
        Run run => [run],
        Span span => span.Inlines.SelectMany(InlineRuns),
        _ => [],
    };

    private static Brush? Brush(FrameworkElement element, string key) => element.TryFindResource(key) as Brush;

    private static SheetReading Reading(SheetDocumentViewer viewer) => viewer.Reading!;

    private static string Text(DependencyObject view) =>
        Flatten(Descendants(view).OfType<TextBlock>().First(text => AutomationProperties.GetName(text).Length > 0).Inlines).Trim();

    private static string Flatten(InlineCollection inlines) => string.Concat(inlines.Select(inline => inline switch
    {
        Run run => run.Text,
        Span span => Flatten(span.Inlines),
        InlineUIContainer { Child: Border { Width: 18 } } => string.Empty,
        InlineUIContainer { Child: Border { Child: TextBlock marked } } => marked.Text,
        _ => string.Empty,
    }));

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

    private static IEnumerable<DependencyObject> LogicalChildren(SheetDocumentViewer viewer) => Descendants(viewer.Document!);

    private static (Window Window, SheetDocumentViewer Viewer, TextHoles Holes) Host(string body)
    {
        var test = new TestShell();
        var reading = SheetReading.Of(new KyfRev.Application.Model.OpenedSheet("f_1", "La cellule", "fiches/Biologie/Cellule.md", "Biologie", [], body, 1, "sha256:essai", null, DateTimeOffset.UnixEpoch, null!, []), _ => Outcome.Refused<byte[]>("non"));
        var holes = new TextHoles { IsActive = true };
        var viewer = new SheetDocumentViewer { Holes = holes };
        var window = new Window { Content = viewer, Left = -10000, Top = -10000, Width = 860, Height = 700, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        viewer.Reading = reading;
        TestShell.Flush();
        return (window, viewer, holes);
    }
}
