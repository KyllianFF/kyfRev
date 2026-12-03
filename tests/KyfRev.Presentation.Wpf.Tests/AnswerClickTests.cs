using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Domain.Answers;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La réponse tapée au clic : la bulle « Sûr, Hésitant, L'écrire » posée sur le trou cliqué, et la comparaison d'une case de tableau
/// sur une ligne. La fiche est inventée (une fiche sur le thé, A4 ligné, 110 %). Avec <c>KYFREV_CAPTURES</c> (un dossier),
/// chaque essai y écrit les images qu'il a regardées.
/// </summary>
[TestClass]
public sealed class AnswerClickTests
{
    /// <summary>Une fiche inventée, sur le thé : un tableau dont la dernière colonne est cachée, des listes, du gras.</summary>
    internal const string Tea = "# Exemple — Thé (les bases)\n\n"
        + "> Exemple inventé pour cet essai. Les quantités sont pour une tasse ordinaire, à ajuster au goût.\n\n"
        + "## 1. Eau et thé\n\n"
        + "<!-- kyfrev tableau reviser-cache=3 -->\n"
        + "|  | Thé (vert, noir, blanc, fumé) | Infusions |\n|---|---|---|\n"
        + "| Moment | Le matin (avec une tartine) | À minuit |\n"
        + "| Choix de l'anse | Porcelaine fine | Terre cuite, dont le grès |\n"
        + "| Grammages | 3 g/25 cl. | Eau 100 |\n\n"
        + "⚠ La boîte range le maté parmi les thés : le maté est une plante **à infusion** du Sud, mais ce n'est pas un thé du tout.\n\n"
        + "- **Vert** : feuilles séchées sans attendre · **Noir** : feuilles oxydées avant.\n"
        + "- Durée : 2 ou 3 minutes, comptées dès le premier frémissement ; au-delà, amertume.\n\n"
        + "## 2. Quand servir le thé\n\n"
        + "- **Grande table** : prévoir au moins 2 théières (deux eaux).\n"
        + "- Petite table : une seule théière et son filtre suffisent.\n"
        + "- Eau oubliée sur le feu : une minute de trop change tout le goût.\n";

    private const string Cell = "Elle est limitée par **la membrane plasmique**.\n\nSon **noyau** contient **l'ADN**, porté par les chromosomes.\n";

    [STATestMethod]
    public void A_click_on_a_hole_asks_sure_or_hesitant_and_write_opens_the_field_in_that_very_hole()
    {
        var (window, viewer, holes) = Host(Cell);
        try
        {
            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "l'ADN")), "le troisième trou, pas le premier");
            var bubble = viewer.AskBubble!;
            Assert.AreEqual("gras:2", viewer.AskedHole!.Key);
            Assert.IsFalse(bubble.StaysOpen, "un clic ailleurs la ferme");
            var card = Descendants(bubble.Child).OfType<Border>().Single(border => AutomationProperties.GetName(border).Length > 0);
            Assert.AreEqual(ConfidenceText.BubbleSpoken(3, 3), AutomationProperties.GetName(card), "le lecteur d'écran dit où l'on est");
            var texts = Descendants(bubble.Child).OfType<TextBlock>().Select(text => text.Text).ToList();
            CollectionAssert.Contains(texts, ConfidenceText.Question);
            CollectionAssert.Contains(texts, ConfidenceText.EnterShows);
            CollectionAssert.DoesNotContain(texts, "Vous le savez ?", "l'ancienne question n'est plus posée");
            var buttons = Descendants(bubble.Child).OfType<Button>().ToList();
            Assert.AreEqual($"{ConfidenceText.Sure}|{ConfidenceText.Hesitant}|{ConfidenceText.Write}", string.Join('|', buttons.Select(button => button.Content)));
            Assert.AreEqual(ConfidenceText.BubbleSpoken(3, 3), AutomationProperties.GetHelpText(buttons[0]));
            TestShell.Flush();
            // Le clavier va sur « Sûr » ; quand Windows ne le donne pas à la bulle (fenêtre flottante), il revient au texte, qui
            // répond pour elle (1, 2, O, Échap).
            var focused = FocusManager.GetFocusedElement(FocusManager.GetFocusScope(buttons[0]));
            Assert.IsTrue(ReferenceEquals(buttons[0], focused) || ReferenceEquals(viewer, focused), "le clavier est sur « Sûr », ou sur le texte");

            buttons[2].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.IsNull(viewer.AskBubble, "la bulle se ferme");
            Assert.AreEqual("gras:2", viewer.AnsweredHole!.Key, "le champ s'ouvre dans le trou cliqué");
            Assert.AreEqual(string.Empty, viewer.AnswerField!.Text);
            TestShell.Flush();
            Assert.AreSame(viewer.AnswerField, FocusManager.GetFocusedElement(FocusManager.GetFocusScope(viewer.AnswerField)), "le curseur est dans le champ");
            var adn = Run(viewer, "l'ADN");
            Assert.AreEqual(0.5, adn.FontSize, "le champ prend la place de ce trou-là");

            viewer.AnswerField.Text = "l'ARN";
            Press(viewer.AnswerField, Key.Enter);
            Assert.AreEqual(AnswerVerdict.Different, holes.Answers["gras:2"].Check!.Verdict, "Entrée compare, comme avant");
            Assert.AreEqual(1, holes.RevealedCount);
            Assert.AreEqual("gras:0 gras:1", string.Join(' ', holes.Hidden.Select(hole => hole.Key)), "les autres restent masqués");

            // L'écrire, puis Échap : le champ se referme sans rien afficher.
            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "noyau")));
            viewer.Know(viewer.AskedHole!);
            Press(viewer.AnswerField!, Key.Escape);
            Assert.IsNull(viewer.AnswerField);
            Assert.AreEqual(1, holes.RevealedCount);

            // Taper une lettre sans avoir cliqué : le premier trou encore masqué, comme avant.
            Assert.IsTrue(viewer.OpenAnswer("m"));
            Assert.AreEqual("gras:0", viewer.AnsweredHole!.Key);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void Sure_shows_the_hole_and_the_keys_answer_the_bubble()
    {
        var (window, viewer, holes) = Host(Cell);
        try
        {
            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "noyau")));
            var no = Descendants(viewer.AskBubble!.Child).OfType<Button>().Single(button => Equals(button.Content, ConfidenceText.Sure));
            no.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.IsNull(viewer.AskBubble);
            Assert.AreEqual(1, holes.RevealedCount);
            Assert.IsEmpty(holes.Answers, "rien de tapé, rien de comparé");
            Assert.AreEqual(Domain.Reviews.ReviewConfidence.Sure, holes.SaidOf("gras:1"), "« Sûr » est dit pour la révision");
            Assert.IsFalse(viewer.AskHoleAt(Run(viewer, "noyau")), "déjà affiché : plus de bulle");

            // 2 dit hésitant et montre, O écrit, Échap ferme sans rien faire ; le clavier revient au texte.
            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "la membrane plasmique")));
            Press(viewer.AskBubble!.Child, Key.Escape);
            Assert.IsNull(viewer.AskBubble);
            Assert.AreEqual(1, holes.RevealedCount);
            Assert.AreSame(viewer, FocusManager.GetFocusedElement(FocusManager.GetFocusScope(viewer)), "Échap rend le clavier au texte");

            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "la membrane plasmique")));
            Press(viewer.AskBubble!.Child, Key.D2);
            Assert.AreEqual(1, viewer.HintTier, "2 dit hésitant : l'indice s'ouvre dans la bulle");
            Press(viewer.AskBubble!.Child, Key.Escape);
            Assert.IsNull(viewer.AskBubble, "Échap affiche le trou");
            Assert.AreEqual(2, holes.RevealedCount);
            Assert.AreEqual(Domain.Reviews.ReviewConfidence.Hesitant, holes.SaidOf("gras:0"));

            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "l'ADN")));
            Press(viewer.AskBubble!.Child, Key.O);
            Assert.AreEqual("gras:2", viewer.AnsweredHole!.Key);

            // Une bulle posée sur un trou pendant qu'un champ est ouvert ailleurs : le champ se referme d'abord.
            viewer.CloseField(refocus: false);
            holes.HideAllCommand.Execute(null);
            Assert.IsTrue(viewer.OpenAnswer("m"));
            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "l'ADN")));
            Assert.IsNull(viewer.AnswerField);
            holes.RevealAllCommand.Execute(null);
            Assert.IsNull(viewer.AskBubble, "« Tout afficher » : la question n'a plus lieu d'être");
            holes.HideAllCommand.Execute(null);

            Assert.IsFalse(viewer.AskHoleAt("autre chose"));
            holes.IsActive = false;
            Assert.IsFalse(viewer.AskHoleAt(Run(viewer, "l'ADN")), "hors révision, pas de bulle");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void The_keys_1_and_2_answer_from_the_text_when_the_bubble_has_not_the_keyboard()
    {
        // Essayé dans l'application : la bulle est une fenêtre flottante, et le clavier restait sur le dernier bouton cliqué
        // ou sur le texte ; 1 et 2 n'y répondaient pas. Sur un clavier français, la touche 2 sans Maj donne « é ».
        var (window, viewer, holes) = Host(Cell);
        try
        {
            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "l'ADN")));
            Press(viewer, Key.D2);
            Assert.AreEqual(1, viewer.HintTier, "la touche du texte répond à la bulle : l'indice s'ouvre");
            Type(viewer, "é");
            Assert.AreEqual(string.Empty, viewer.HintField!.Text, "le caractère de la touche (« é ») ne s'écrit pas en plus");
            Assert.IsNull(viewer.AnswerField);
            Press(viewer, Key.Escape);
            Assert.IsNull(viewer.AskBubble, "Échap, arrivé au texte, affiche le trou");
            Assert.AreEqual(KyfRev.Domain.Reviews.ReviewConfidence.Hesitant, holes.SaidOf("gras:2"));
            TestShell.Flush();

            // Sans bulle : 1 au pavé dit « sûr » pour le trou suivant.
            Press(viewer, Key.NumPad1);
            Assert.AreEqual(KyfRev.Domain.Reviews.ReviewConfidence.Sure, holes.SaidOf("gras:0"));
            TestShell.Flush();

            // Un clavier virtuel envoie le caractère sans la touche : il répond aussi.
            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "noyau")));
            Type(viewer, "1");
            Assert.IsNull(viewer.AskBubble);
            Assert.AreEqual(KyfRev.Domain.Reviews.ReviewConfidence.Sure, holes.SaidOf("gras:1"));

            // Bulle ouverte : Échap la ferme, O ouvre le champ de son trou sans y écrire « o ».
            holes.HideAllCommand.Execute(null);
            TestShell.Flush();
            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "noyau")));
            Press(viewer, Key.Escape);
            Assert.IsNull(viewer.AskBubble);
            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "noyau")));
            Press(viewer, Key.O);
            Type(viewer, "o");
            Assert.AreEqual("gras:1", viewer.AnsweredHole!.Key);
            Assert.AreEqual(string.Empty, viewer.AnswerField!.Text);

            // Une autre touche ne répond pas.
            viewer.CloseField(refocus: false);
            Assert.IsFalse(viewer.OnConfidenceKey(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(viewer)!, 0, Key.D3) { RoutedEvent = Keyboard.PreviewKeyDownEvent }));
            Assert.IsNull(SheetDocumentViewer.AnswerOf("3"));
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void Hesitant_gives_a_hint_in_the_bubble_by_tiers_and_enter_compares()
    {
        var (window, viewer, holes) = Host(Cell);
        try
        {
            var day = new DateOnly(2026, 11, 30);
            viewer.HintDay = () => day;
            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "la membrane plasmique")));
            var hesitant = Descendants(viewer.AskBubble!.Child).OfType<Button>().Single(button => Equals(button.Content, ConfidenceText.Hesitant));
            hesitant.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));

            // La bulle reste, avec l'indice : « la » reste caché, les autres mots montrent une part de leurs lettres.
            Assert.IsNotNull(viewer.AskBubble, "hésitant ne dévoile plus le trou");
            Assert.AreEqual(0, holes.RevealedCount);
            Assert.AreEqual(1, viewer.HintTier);
            var first = viewer.HintWritten!;
            Assert.AreEqual(HoleHint.Written(HoleHint.Of("la membrane plasmique", "gras:0", day, 0)), first);
            StringAssert.StartsWith(first, "__ ", StringComparison.Ordinal);
            var texts = Descendants(viewer.AskBubble!.Child).OfType<TextBlock>().Select(text => text.Text).ToList();
            CollectionAssert.Contains(texts, ConfidenceText.HintTitle);
            CollectionAssert.Contains(texts, ConfidenceText.HintStatusOf(1, 3));
            CollectionAssert.DoesNotContain(texts, ConfidenceText.EnterShows, "le palier de l'indice remplace la ligne de la question");

            // ↓ : plus d'indice ; les lettres d'avant restent. Au dernier palier, il ne reste que « Voir ».
            Press(viewer.HintField!, Key.Down);
            Assert.AreEqual(2, viewer.HintTier);
            var second = viewer.HintWritten!;
            for (var index = 0; index < first.Length; index++)
            {
                Assert.IsTrue(first[index] == '_' || first[index] == second[index], "une lettre montrée le reste");
            }
            Assert.IsGreaterThan(first.Count(sign => sign != '_'), second.Count(sign => sign != '_'));
            viewer.MoreHint();
            Assert.AreEqual(3, viewer.HintTier);
            var buttons = Descendants(viewer.AskBubble!.Child).OfType<Button>().ToList();
            Assert.IsTrue(buttons.Any(button => Equals(button.Content, ConfidenceText.HintSee)), "« Voir » au dernier palier");
            Assert.IsFalse(buttons.Single(button => Equals(button.Content, ConfidenceText.MoreHint)).IsEnabled, "plus d'indice à donner");
            CollectionAssert.Contains(Descendants(viewer.AskBubble!.Child).OfType<TextBlock>().Select(text => text.Text).ToList(), ConfidenceText.HintStatusOf(3, 3));

            // Entrée compare comme « L'écrire » : c'est « hésitant », avec l'indice, et la comparaison le dit.
            viewer.HintField!.Text = "la membrane plasmique";
            Press(viewer.HintField, Key.Enter);
            Assert.IsNull(viewer.AskBubble);
            Assert.IsTrue(holes.Answers["gras:0"].WithHint);
            Assert.AreEqual(AnswerVerdict.Identical, holes.Answers["gras:0"].Check!.Verdict);
            Assert.AreEqual(KyfRev.Domain.Reviews.ReviewConfidence.Hesitant, holes.SaidOf("gras:0"));
            TestShell.Flush();
            var view = viewer.AnswerViews["gras:0"];
            Assert.IsTrue(Descendants(view).OfType<Border>().Any(border => Equals(border.Tag, ConfidenceText.NotedHesitant)), "« noté : hésitant »");
            StringAssert.Contains(AnswerText.Spoken(holes.Answers["gras:0"], "la membrane plasmique"), AnswerText.WithHint, StringComparison.Ordinal);

            // « Voir » au dernier palier : le trou s'affiche, sans réponse, noté hésitant.
            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "noyau")));
            viewer.Hesitate(viewer.AskedHole!);
            viewer.MoreHint();
            viewer.MoreHint();
            viewer.MoreHint();
            Assert.IsNull(viewer.AskBubble);
            Assert.IsFalse(holes.Answers.ContainsKey("gras:1"));
            Assert.AreEqual(KyfRev.Domain.Reviews.ReviewConfidence.Hesitant, holes.SaidOf("gras:1"));

            // Le clavier resté sur le texte : la frappe, chiffres compris, va au champ de l'indice.
            Assert.IsTrue(viewer.AskHoleAt(Run(viewer, "l'ADN")));
            viewer.Hesitate(viewer.AskedHole!);
            Type(viewer, "1");
            Type(viewer, "x");
            Assert.AreEqual("1x", viewer.HintField!.Text);
            Assert.IsNotNull(viewer.AskBubble, "1 s'écrit, il ne dit pas « sûr »");
            Press(viewer, Key.Back);
            Assert.AreEqual("1", viewer.HintField.Text);
            Press(viewer, Key.Enter);
            Assert.IsNull(viewer.AskBubble);
            Assert.AreEqual(AnswerVerdict.Different, holes.Answers["gras:2"].Check!.Verdict);
            Assert.AreEqual(3, holes.RevealedCount);
        }
        finally
        {
            window.Close();
        }
    }

    private static void Type(UIElement target, string text) =>
        target.RaiseEvent(new TextCompositionEventArgs(Keyboard.PrimaryDevice, new TextComposition(InputManager.Current, target, text)) { RoutedEvent = TextCompositionManager.PreviewTextInputEvent });

    [STATestMethod]
    public void A_masked_zone_asks_too_and_write_opens_the_field_of_that_zone()
    {
        var (window, viewer, holes) = Host("Une **cellule**.\n\n![Cellule](cellule.png \"kyfrev-masques:10,20,30,20;50,50,20,10\")\n");
        try
        {
            var overlay = viewer.MaskOverlays.Single();
            Assert.IsFalse(viewer.AskZone(overlay, 5));
            Assert.IsTrue(viewer.AskZone(overlay, 1), "la seconde zone, pas le gras qui a la main");
            Assert.AreEqual("masque:0:1", viewer.AskedHole!.Key);
            Assert.AreEqual(ConfidenceText.BubbleSpoken(3, 3), AutomationProperties.GetName(Descendants(viewer.AskBubble!.Child).OfType<Border>().Single(border => AutomationProperties.GetName(border).Length > 0)));
            viewer.Know(viewer.AskedHole);
            Assert.AreEqual(AnswerText.ZoneField(2), AutomationProperties.GetName(viewer.AnswerField!));
            viewer.AnswerField!.Text = "noyau";
            viewer.SubmitAnswer();
            Assert.AreEqual("noyau", holes.Answers["masque:0:1"].Typed);
            Assert.AreEqual("gras:0 masque:0:0", string.Join(' ', holes.Hidden.Select(hole => hole.Key)));

            Assert.IsTrue(viewer.AskZone(overlay, 0));
            viewer.Say(viewer.AskedHole!, Domain.Reviews.ReviewConfidence.Hesitant);
            Assert.AreEqual("gras:0", holes.Hidden.Single().Key);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.HighContrast, 900d)]
    public void The_bubble_is_posed_on_the_clicked_hole_and_stays_in_the_window(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var scene = new Scene(Tea, theme, width);
        var text = scene.View.SheetText;
        var holes = scene.Page.Holes;
        var target = holes.Hidden.Single(hole => hole.Expected == "Eau 100");

        // Au clavier, sans trou choisi : Entrée, puis Espace, affichent directement le trou suivant, comme avant, sans bulle.
        var (first, second) = (holes.Hidden[0], holes.Hidden[1]);
        text.Focus();
        Press(text, Key.Enter);
        Assert.IsNull(text.AskBubble, "Entrée : pas de bulle");
        Assert.DoesNotContain(first, holes.Hidden.ToList(), "Entrée affiche le trou qui a la main");
        Assert.AreEqual(1, holes.RevealedCount);
        Press(text, Key.Space);
        Assert.IsNull(text.AskBubble, "Espace : pas de bulle non plus");
        Assert.DoesNotContain(second, holes.Hidden.ToList(), "Espace affiche le suivant");
        Assert.AreEqual(2, holes.RevealedCount);
        holes.HideAllCommand.Execute(null);
        TestShell.Flush();

        // Un clic dans une case cachée : la bulle sur cette case, pas sur le trou qui a la main.
        scene.View.TextReleased(Run(text, "Eau 100"));
        TestShell.Flush();
        Assert.AreEqual(target, text.AskedHole);
        var popup = text.AskBubble!;
        var bubble = (FrameworkElement)popup.Child;
        var place = popup.PlacementRectangle;
        var left = place.Left + popup.HorizontalOffset;
        Assert.IsGreaterThanOrEqualTo(0, left, $"{width:0} px : la bulle ne sort pas à gauche");
        Assert.IsLessThanOrEqualTo(text.ActualWidth + 0.5, left + bubble.ActualWidth, $"{width:0} px : ni à droite");
        Assert.IsGreaterThan(0, place.Width, "posée sur le trou cliqué");
        Assert.IsTrue(place.Top >= 0 && place.Bottom <= text.ActualHeight, "le trou est à l'écran");
        var card = Descendants(bubble).OfType<Border>().Single(border => AutomationProperties.GetName(border).Length > 0);
        Assert.IsLessThanOrEqualTo(bubble.ActualWidth + 0.5, card.ActualWidth + 16, "la bulle a la taille de ce qu'elle montre : rien n'est coupé");
        Assert.IsTrue(Descendants(bubble).OfType<Button>().All(button => button.ActualWidth > 40 && button.ActualHeight >= 40), "deux vrais boutons");
        CaptureWithBubble(scene.View, $"clic-bulle-{theme}-{width:0}");
        bubble.Capture($"clic-bulle-seule-{theme}-{width:0}");

        text.Know(text.AskedHole!);
        Assert.AreEqual(target.Key, text.AnsweredHole!.Key);
        TestShell.Flush();
        var field = text.AnswerField!;
        var inCell = (TableCell)((Paragraph)((InlineUIContainer)field.Parent).Parent).Parent;
        Assert.IsLessThanOrEqualTo(Width(inCell), field.ActualWidth, $"{width:0} px : le champ ne déborde pas de sa case");
        scene.View.Capture($"clic-champ-case-{theme}-{width:0}");
    }

    [STATestMethod]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.HighContrast, 900d)]
    public void A_hidden_cell_keeps_its_height_with_a_one_line_comparison(ThemeKind theme, double width)
    {
        using var ui = new UiThread();
        using var scene = new Scene(Tea, theme, width);
        var text = scene.View.SheetText;
        var holes = scene.Page.Holes;
        var cells = holes.Hidden.Where(hole => hole.Key.StartsWith("case:", StringComparison.Ordinal)).ToList();
        Assert.HasCount(3, cells, "la dernière colonne est cachée");
        var table = Descendants(text.Document!).OfType<Table>().First();
        var rows = table.RowGroups.SelectMany(group => group.Rows).ToList();
        var before = rows.Select(row => Height(row)).ToList();

        Answer(text, cells[2], "dddds");
        Answer(text, cells[0], "à minuit");
        TestShell.Flush();
        text.UpdateLayout();

        var missed = text.AnswerViews[cells[2].Key];
        Assert.IsInstanceOfType<InlineUIContainer>(missed.Parent, "au bout du texte de la case");
        Assert.IsLessThanOrEqualTo(AnswerResults.InCellHeight + 0.5, missed.ActualHeight, "une seule ligne");
        var cell = (TableCell)((Paragraph)((InlineUIContainer)missed.Parent).Parent).Parent;
        Assert.IsLessThanOrEqualTo(Width(cell) + 1, missed.ActualWidth, $"{width:0} px : la comparaison tient dans la case");
        var word = Descendants(missed).OfType<TextBlock>().Single(block => block.Text == "dddds");
        Assert.AreEqual(TextDecorations.Strikethrough, word.TextDecorations, "le mot tapé, barré : il diffère");
        Assert.AreEqual("Différent. Tapé : dddds. Attendu : Eau 100.", AutomationProperties.GetName(word));
        Assert.AreEqual("Différent : tapé « dddds ».", missed.ToolTip, "la phrase entière en infobulle");
        var accept = Descendants(missed).OfType<Button>().Single();
        Assert.AreEqual(AnswerText.Accept, AutomationProperties.GetName(accept));
        Assert.AreEqual(AnswerText.Accept, accept.ToolTip);
        Assert.AreEqual(AnswerText.Accept, ((MenuItem)missed.ContextMenu!.Items[0]!).Header, "aussi au clic droit");

        var after = rows.Select(row => Height(row)).ToList();
        var line = text.Document!.LineHeight is var lineHeight && double.IsFinite(lineHeight) ? lineHeight : 40;
        for (var index = 0; index < rows.Count; index++)
        {
            Assert.IsLessThanOrEqualTo(before[index] + line + 2, after[index], $"{width:0} px, ligne {index} : la case grandit d'une ligne au plus");
        }
        Assert.AreEqual(before[0], after[0], 0.5, "la ligne d'en-tête ne bouge pas");
        scene.View.Capture($"clic-case-{theme}-{width:0}");

        accept.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Assert.IsTrue(holes.Answers[cells[2].Key].Accepted);
        TestShell.Flush();
        Assert.IsFalse(Descendants(text.AnswerViews[cells[2].Key]).OfType<Button>().Any(), "compté : plus rien à accepter");

        // La comparaison d'un trou de liste reste une phrase discrète sous sa ligne.
        Answer(text, holes.Hidden.Single(hole => hole.Expected == "Vert"), "sssss");
        TestShell.Flush();
        var listed = text.AnswerViews[holes.All.Single(hole => hole.Expected == "Vert").Key];
        Assert.IsInstanceOfType<BlockUIContainer>(listed.Parent);
        Assert.IsInstanceOfType<ListItem>(((BlockUIContainer)listed.Parent).Parent, "sous sa ligne, dans l'élément");
        listed.BringIntoView();
        TestShell.Flush();
        Assert.IsLessThan(100, listed.ActualHeight, $"{width:0} px : la phrase et « Je l'avais quand même » tiennent en deux lignes au plus");
        scene.View.Capture($"clic-liste-{theme}-{width:0}");
    }

    private static void Answer(SheetDocumentViewer text, TextHole hole, string typed)
    {
        Assert.IsTrue(text.Ask(hole));
        text.Know(hole);
        text.AnswerField!.Text = typed;
        text.SubmitAnswer();
    }

    private static double Height(TableRow row) =>
        row.Cells.Max(cell => cell.ContentEnd.GetCharacterRect(LogicalDirection.Backward).Bottom - cell.ContentStart.GetCharacterRect(LogicalDirection.Forward).Top);

    /// <summary>La largeur du texte d'une case, lue sur le tableau montré : l'écart entre le début de sa case et celui de la suivante.</summary>
    private static double Width(TableCell cell)
    {
        var row = (TableRow)cell.Parent;
        var index = row.Cells.IndexOf(cell);
        if (index + 1 < row.Cells.Count)
        {
            var next = row.Cells[index + 1];
            return Left(next) - Left(cell) - cell.Padding.Left - cell.Padding.Right;
        }
        return SheetDocumentViewer.CellRoom(cell) ?? double.PositiveInfinity;
    }

    private static double Left(TableCell cell) => cell.ContentStart.GetCharacterRect(LogicalDirection.Forward).Left;

    /// <summary>L'image de la page, la bulle posée dessus là où elle s'ouvre : elle est dans sa propre fenêtre.</summary>
    private static void CaptureWithBubble(SheetPage view, string name)
    {
        var popup = view.SheetText.AskBubble!;
        var bubble = (FrameworkElement)popup.Child;
        var place = popup.PlacementRectangle;
        // Comme la bulle, posée dans le repère du texte : le zoom de la feuille l'agrandit avec lui.
        var left = place.Left + popup.HorizontalOffset;
        var top = popup.Placement == System.Windows.Controls.Primitives.PlacementMode.Top
            ? place.Top + popup.VerticalOffset - bubble.ActualHeight
            : place.Bottom + popup.VerticalOffset;
        var shown = view.SheetText.TransformToAncestor(view).TransformBounds(new Rect(left, top, bubble.ActualWidth, bubble.ActualHeight));
        var page = RuledPaperPixels.Capture(view, name + "-fond");
        var picture = new DrawingVisual();
        using (var drawing = picture.RenderOpen())
        {
            drawing.DrawImage(page, new Rect(0, 0, page.PixelWidth, page.PixelHeight));
            drawing.DrawRectangle(new VisualBrush(bubble) { Stretch = Stretch.Fill }, null, shown);
        }
        var bitmap = new RenderTargetBitmap(page.PixelWidth, page.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(picture);
        if (Environment.GetEnvironmentVariable("KYFREV_CAPTURES") is { Length: > 0 } folder && Directory.Exists(folder))
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(folder, name + ".png"));
            encoder.Save(file);
        }
    }

    private static Run Run(SheetDocumentViewer viewer, string text) =>
        Descendants(viewer.Document!).OfType<Run>().First(run => run.Text == text);

    private static void Press(UIElement target, Key key)
    {
        var source = PresentationSource.FromVisual(target) ?? PresentationSource.FromVisual(Window.GetWindow(target)!) ?? PresentationSource.CurrentSources.OfType<PresentationSource>().First();
        target.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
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

    /// <summary>La page d'une fiche en révision, sur une feuille A4 lignée, à 110 %.</summary>
    internal sealed class Scene : IDisposable
    {
        private readonly ReadingVault _vault;

        public Scene(string body, ThemeKind theme, double width, double height = 760)
        {
            _vault = new ReadingVault(body, passage: false);
            Page = _vault.Page(revising: true, activeRecall: () => true, pageSetup: new PageSetupViewModel(new PageLayout(PageFormat.A4)));
            Page.SheetZoomPercent = 110;
            var test = new TestShell();
            test.Design.Theme = theme;
            View = new SheetPage { DataContext = Page, Width = width, Height = height };
            Window = new Window { ShowActivated = false, Left = -10000, Top = -10000, Width = Math.Max(width, 800), Height = height + 40, WindowStartupLocation = WindowStartupLocation.Manual, Content = new Canvas { Children = { View } } };
            Window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
            Window.Resources[SheetPaper.ResourceKey] = new SheetPaper(new PaperChoices(IsOn: true, Endless: PaperStyle.Lines, A4: PaperStyle.Lines), new PageLayout(PageFormat.A4), SheetPageLayouts.None);
            Window.Resources.Add(new DataTemplateKey(typeof(ReviewBarViewModel)), new DataTemplate(typeof(ReviewBarViewModel)) { VisualTree = new FrameworkElementFactory(typeof(ReviewBar)) });
            Window.Show();
            Page.LoadCommand.Execute(null);
            UiThread.Until(() => Page.Reading is not null && !Page.IsLoading && Page.Review is not null);
            View.SheetText.CompleteDocument();
            for (var pass = 0; pass < 6; pass++)
            {
                TestShell.Flush();
                View.UpdateLayout();
            }
            Assert.IsTrue(Page.Holes.HasHoles);
        }

        public SheetPageViewModel Page { get; }

        public SheetPage View { get; }

        public Window Window { get; }

        public void Dispose()
        {
            Window.Close();
            _vault.Dispose();
        }
    }
}
