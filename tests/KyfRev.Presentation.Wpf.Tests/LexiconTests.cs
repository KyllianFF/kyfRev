using System.Windows;
using System.Windows.Controls;
using KyfRev.Application.Text;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>Définir un mot écrit nulle part (rangée 36D) : l'écrire dans un lexique, puis y accrocher la définition.</summary>
[TestClass]
public sealed class LexiconTests
{
    private const string Body = "# La mitose\n\nUn mot dans ce paragraphe, sur la prophase qui précède la métaphase.\n";

    [STATestMethod]
    public void A_word_written_nowhere_is_written_in_the_lexicon_of_the_folder_then_defined()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: true);
        var opener = new FakeOpener();
        var page = new DefinitionsPageViewModel(vault.App.Annotations, opener, vault.App.Sheets) { PlacesPause = TimeSpan.Zero };
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        page.SelectedFolder = page.Folders.Single(folder => folder.Path == "Biologie");
        page.Search = "Apoptose";
        page.StartNewCommand.Execute(null);
        var draft = page.Draft!;
        UiThread.Until(() => draft.Searched == "Apoptose" && !draft.IsSearching);

        // Écrit nulle part : la fiche « Lexique » de Biologie est proposée d'abord ; rien n'est encore écrit.
        Assert.IsTrue(draft.OffersLexicon && draft.HasFolder && draft.WritesInFolder);
        Assert.AreEqual(LexiconText.Offer("Apoptose"), draft.LexiconOffer);
        Assert.AreEqual(LexiconText.InFolder("Biologie"), draft.FolderChoiceLabel);
        Assert.AreEqual(LexiconText.WriteAndDefine, draft.SaveLabel);
        Assert.IsFalse(draft.SaveCommand.CanExecute(null), "sans explication, rien à écrire");
        draft.Explanation = "Mort cellulaire programmée, où la cellule se démonte d'elle-même.";
        UiThread.Until(() => draft.PreviewLines.Count == 2);
        Assert.AreEqual(Lexicon.Heading, draft.PreviewLines[0].Text);
        Assert.IsTrue(draft.PreviewLines[1].IsNew);
        Assert.AreEqual(LexiconText.InFolderNew, draft.FolderChoiceHelp);
        Assert.IsTrue(draft.SectionSheets.Any(sheet => sheet.Id == vault.SheetId));
        Assert.IsNull(vault.App.Sheets.LexiconOf("Biologie").Value, "rien n'est écrit avant « Écrire et définir »");
        Capture(page, "lexique");

        // Une section d'une fiche se choisit avec sa fiche ; la racine, sans plus.
        draft.WritesInSection = true;
        Assert.IsNull(draft.Target);
        Assert.IsFalse(draft.SaveCommand.CanExecute(null), "une section attend sa fiche");
        draft.SectionSheet = draft.SectionSheets.Single(sheet => sheet.Id == vault.SheetId);
        Assert.AreEqual(vault.SheetId, draft.Target!.SheetId);
        draft.WritesAtRoot = true;
        Assert.AreEqual((string.Empty, null), (draft.Target!.Folder, draft.Target.SheetId));
        draft.WritesInFolder = true;

        draft.SaveCommand.Execute(null);
        UiThread.Until(() => page.Draft is null && page.HasAnnouncedSheet);
        var lexicon = vault.App.Sheets.LexiconOf("Biologie").Value!;
        var definition = vault.App.Annotations.Definitions().Value.Single(item => item.Term == "Apoptose");
        Assert.AreEqual(lexicon, definition.SheetId, "accrochée au mot écrit dans le lexique");
        Assert.AreEqual(LexiconText.Created("Apoptose", "Lexique (Biologie)"), page.Announcement);
        Assert.IsTrue(vault.App.Sheets.Open(lexicon).Value.Review.IsNote);
        page.OpenAnnouncedCommand.Execute(null);
        Assert.AreEqual(lexicon, opener.Opened.Single());

        // Le suivant va dans le même lexique, à sa place, sous le terme d'avant.
        page.Search = "Anaphase";
        page.StartNewCommand.Execute(null);
        var next = page.Draft!;
        next.Explanation = "Les chromatides se séparent.";
        UiThread.Until(() => next.OffersLexicon && next.PreviewLines.Count == 3 && next.FolderHasLexicon);
        Assert.AreEqual(LexiconText.InFolderExisting, next.FolderChoiceHelp);
        Assert.IsTrue(next.PreviewLines[1].IsNew, "Anaphase avant Apoptose");
        next.SaveCommand.Execute(null);
        UiThread.Until(() => page.Draft is null && vault.App.Annotations.Definitions().Value.Any(item => item.Term == "Anaphase"));
        StringAssert.Contains(vault.App.Sheets.Open(lexicon).Value.Body, "- **Anaphase** : Les chromatides se séparent.\n- **Apoptose**", StringComparison.Ordinal);

        // Dans la section d'une fiche choisie, la définition garde la fiche, qui se révise toujours.
        page.Search = "Centromère";
        page.StartNewCommand.Execute(null);
        var section = page.Draft!;
        section.Explanation = "Point où les chromatides sont liées.";
        UiThread.Until(() => section.OffersLexicon);
        section.WritesInSection = true;
        section.SectionSheet = section.SectionSheets.Single(sheet => sheet.Id == vault.SheetId);
        UiThread.Until(() => section.PreviewLines.Count == 2);
        section.SaveCommand.Execute(null);
        UiThread.Until(() => page.Draft is null && vault.App.Annotations.Definitions().Value.Any(item => item.Term == "Centromère"));
        Assert.AreEqual(vault.SheetId, vault.App.Annotations.Definitions().Value.Single(item => item.Term == "Centromère").SheetId);
        Assert.AreEqual(LexiconText.Created("Centromère", "Mitose (Biologie)"), page.Announcement);

        // Sans dossier filtré : la racine du coffre.
        page.SelectedFolder = page.Folders[0];
        page.Search = "Gène";
        page.StartNewCommand.Execute(null);
        Assert.IsTrue(page.Draft!.WritesAtRoot && !page.Draft.HasFolder);
        page.Draft.CancelCommand.Execute(null);
        Assert.AreEqual("Lexique", LexiconText.Place("Lexique", string.Empty));
    }

    [STATestMethod]
    public void A_term_that_cannot_be_written_leaves_the_draft_open_with_the_reason()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Body, passage: false);
        var page = new DefinitionsPageViewModel(vault.App.Annotations, new FakeOpener(), vault.App.Sheets) { PlacesPause = TimeSpan.Zero };
        page.Search = "Zygote";
        page.StartNewCommand.Execute(null);
        var draft = page.Draft!;
        page.CreateInLexiconAsync(draft).Wait();
        Assert.IsFalse(draft.HasProblem, "un brouillon incomplet n'écrit rien");
        draft.Explanation = "Né de la fécondation.";
        UiThread.Until(() => draft.OffersLexicon);
        draft.WritesInSection = true;
        draft.SectionSheet = new LexiconSheet("f_inconnue", "Inconnue");
        Assert.AreEqual("Inconnue", draft.SectionSheet.ToString());
        draft.SaveCommand.Execute(null);
        UiThread.Until(() => draft.HasProblem);
        Assert.AreSame(draft, page.Draft);
        Assert.IsFalse(page.HasAnnouncedSheet);
    }

    private static void Capture(DefinitionsPageViewModel page, string name)
    {
        foreach (var (width, dark) in new[] { (620d, false), (620d, true), (470d, true) })
        {
            var design = new DesignSystem.DesignResources(dark ? ThemeKind.Dark : ThemeKind.Light, reducedMotion: false);
            var view = new DefinitionsPage { DataContext = page };
            var host = new Border { Width = width, Height = 980, Child = view };
            host.Resources.MergedDictionaries.Add(design.Dictionary);
            host.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
            var window = new Window { Content = new Canvas { Children = { host } }, Left = -10000, Top = -10000, Width = 800, Height = 600, ShowActivated = false, ShowInTaskbar = false };
            window.Show();
            try
            {
                TestShell.Flush();
                host.UpdateLayout();
                TestShell.Flush();
                host.Capture($"{name}-{width}-{(dark ? "sombre" : "clair")}");
            }
            finally
            {
                window.Close();
            }
        }
    }
}
