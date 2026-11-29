using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;
using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>Les schémas dans les fiches, à l'écran : les champs cachés en révision (34A) et les équipements marqués (34D).</summary>
[TestClass]
[DoNotParallelize]
public sealed class SchemasInSheetsViewTests
{
    private const string SchemaId = SchemasInSheetsTests.SchemaId;

    private static readonly string[] OneAddress = ["adresse:d_sw2"];

    private static readonly string[] Rows = ["Adresse de SW-Étage1, masquée", "Adresse de SW-Étage2, masquée", "VLAN natif, Cœur – SW-Étage2, masqué"];

    private static readonly string[] MarkedTexts = ["SW-Étage2", "10.0.99.12", "PC-Prof"];

    private static readonly string[] TheSchema = [SchemaId];

    private static readonly string[] SchemaItems = [NetworkText.EditSchema, NetworkText.Troubleshoot, NetworkText.RebuildFromMemory, ReadingText.CopyDrawing];

    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    /// <summary>Le dessin d'un schéma qui cache deux adresses et un VLAN : ce que la page des dessins rend, selon ce qui est dévoilé.</summary>
    private static MermaidPicture Masked(string text)
    {
        var revealed = System.Text.Json.Nodes.JsonNode.Parse(text)?[NetworkFields.MaskKey]?["devoiles"]?.AsArray().Select(node => (string)node!).ToHashSet() ?? [];
        var image = SchemasInSheetsTests.Picture(
            ("adresse:d_sw1", "adresses", "Adresse de SW-Étage1", "10.0.99.11/24", revealed.Contains("adresse:d_sw1"), "[0.1,0.5,0.2,0.08]"),
            ("adresse:d_sw2", "adresses", "Adresse de SW-Étage2", "10.0.99.12/24", revealed.Contains("adresse:d_sw2"), "[0.6,0.5,0.2,0.08]"),
            ("vlan-natif:l_e2", "vlan", "VLAN natif, Cœur – SW-Étage2", "99", revealed.Contains("vlan-natif:l_e2"), "[0.5,0.2,0.05,0.08]"));
        return new MermaidPicture(Png, image, 600, 300);
    }

    [STATestMethod]
    public void In_revision_the_schema_shows_its_hidden_fields_and_asks_the_sheet()
    {
        using var scene = new Scene();
        var view = scene.Show(SchemasInSheetsTests.Hiding, masking: true);
        Assert.HasCount(3, view.Fields);
        StringAssert.Contains(view.Summary, "Réseau du lycée", StringComparison.Ordinal);
        StringAssert.Contains(view.Summary, "3 champs cachés · 0 dévoilé", StringComparison.Ordinal);
        StringAssert.Contains(scene.Engine.Drawn[^1], NetworkFields.MaskKey, StringComparison.Ordinal);
        Assert.IsTrue(scene.Engine.Colors!.ContainsKey("--cache"), "les barres prennent le fond des trous");

        // Un clic, Entrée : la fiche dévoile ; R : le champ s'ouvre sur la barre.
        var asked = new List<string>();
        var answered = new List<(string, string)>();
        var all = 0;
        view.RevealField = asked.Add;
        view.AnswerField = (id, typed) => answered.Add((id, typed));
        view.RevealEvery = () => all++;
        var spot = view.SpotOf("adresse:d_sw2")!;
        Assert.AreEqual("Adresse de SW-Étage2, masquée", AutomationProperties.GetName(spot));
        spot.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        CollectionAssert.AreEqual(OneAddress, asked);
        Press(spot, Key.Enter);
        Assert.HasCount(2, asked);
        Press(spot, Key.R);
        Assert.IsNotNull(view.AnswerBox);
        Assert.AreEqual("Votre réponse : Adresse de SW-Étage2", AutomationProperties.GetName(view.AnswerBox));
        view.AnswerBox!.Text = "10.0.99.21";
        Press(view.AnswerBox, Key.Enter);
        Assert.AreEqual(("adresse:d_sw2", "10.0.99.21"), answered.Single());
        Assert.IsNull(view.AnswerBox);
        Assert.IsTrue(view.OpenAnswer("adresse:d_sw2", "x"));
        Press(view.AnswerBox!, Key.Escape);
        Assert.IsNull(view.AnswerBox, "Échap revient sans rien envoyer");
        Assert.IsTrue(view.OpenAnswer("adresse:d_sw2", "  "));
        view.SubmitAnswer();
        Assert.HasCount(3, asked, "rien de tapé : le champ se dévoile");
        Assert.IsFalse(view.OpenAnswer("inconnu", "x"));
        view.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(view)!, 0, Key.Enter) { RoutedEvent = UIElement.PreviewKeyDownEvent });
        Assert.AreEqual(0, all, "Entrée seule ne dévoile pas tout");

        // La liste, au clavier et au lecteur d'écran.
        Assert.IsFalse(view.ShowsList);
        var list = Descendants(view).OfType<ToggleButton>().Single(button => button.Content as string == NetworkText.List);
        list.IsChecked = true;
        list.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.IsTrue(view.ShowsList);
        CollectionAssert.AreEqual(
            Rows,
            view.Rows.Select(row => AutomationProperties.GetName(row)).ToArray());
        Press(view.Rows[2], Key.R);
        Assert.IsNotNull(view.AnswerBox);
        Assert.AreEqual("VLAN natif, Cœur – SW-Étage2, réponse en cours", AutomationProperties.GetName(view.Rows[2]));
        view.CloseAnswer(refocus: false);
        view.Rows[0].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.AreEqual("adresse:d_sw1", asked[^1]);
        Descendants(view).OfType<Button>().Single(button => button.Content as string == NetworkText.RevealAll && button.IsVisible).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.AreEqual(1, all);
    }

    [STATestMethod]
    public void What_the_sheet_reveals_is_drawn_again_and_a_wrong_answer_shows_beside_it()
    {
        using var scene = new Scene();
        var view = scene.Show(SchemasInSheetsTests.Hiding, masking: true);
        var drawings = scene.Engine.Drawn.Count;
        var check = Domain.Answers.AnswerComparison.Compare("10.0.99.12/24", "10.0.99.21");
        view.ShowState(new HashSet<string> { "adresse:d_sw2" }, new Dictionary<string, HoleAnswer> { ["adresse:d_sw2"] = new("k", "10.0.99.21", "10.0.99.12/24", check) });
        UiThread.Until(() => view.Drawing.IsCompleted && scene.Engine.Drawn.Count > drawings);
        TestShell.Flush();
        StringAssert.Contains(scene.Engine.Drawn[^1], "\"devoiles\":[\"adresse:d_sw2\"]", StringComparison.Ordinal);
        Assert.IsTrue(view.Fields.Single(field => field.Id == "adresse:d_sw2").Revealed);
        StringAssert.Contains(view.Summary, "1 dévoilé", StringComparison.Ordinal);
        StringAssert.Contains(AutomationProperties.GetName(view.SpotOf("adresse:d_sw2")!), "Différent", StringComparison.Ordinal);
        Assert.IsTrue(Descendants(view).OfType<TextBlock>().Any(text => text.Text == "✗ 10.0.99.21"), "la réponse tapée, à côté");
        Assert.IsTrue(Descendants(view).OfType<TextBlock>().Any(text => text.Text == NetworkText.ForgotOffered && text.IsVisible), "« J'avais oublié » proposé, pas imposé");

        // Le même état : rien ne se redessine.
        var count = scene.Engine.Drawn.Count;
        view.ShowState(new HashSet<string> { "adresse:d_sw2" }, new Dictionary<string, HoleAnswer>());
        TestShell.Flush();
        Assert.AreEqual(count, scene.Engine.Drawn.Count);

        // Hors révision : le dessin d'avant, sans champ.
        view.Masking = false;
        UiThread.Until(() => view.Drawing.IsCompleted);
        TestShell.Flush();
        Assert.IsEmpty(view.Fields);
        Assert.IsFalse(scene.Engine.Drawn[^1].Contains(NetworkFields.MaskKey, StringComparison.Ordinal));
    }

    [STATestMethod]
    public void Without_the_line_or_out_of_revision_nothing_is_hidden()
    {
        using var scene = new Scene();
        var reading = scene.Show(SchemasInSheetsTests.Hiding, masking: false);
        Assert.IsEmpty(reading.Fields);
        Assert.IsFalse(scene.Engine.Drawn[^1].Contains(NetworkFields.MaskKey, StringComparison.Ordinal));
        var plain = scene.Show(SchemasInSheetsTests.Reference, masking: true);
        Assert.IsEmpty(plain.Fields, "sans la ligne reviser-cache, les fiches ne changent pas");
        Assert.IsFalse(scene.Engine.Drawn[^1].Contains(NetworkFields.MaskKey, StringComparison.Ordinal));
    }

    [STATestMethod]
    public void In_a_revised_sheet_the_fields_are_holes_and_an_answer_is_compared_under_the_schema()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault($"# VLAN et trunks\n\nEntre deux switchs, un **trunk**.\n\n```reseau\n{SchemasInSheetsTests.Hiding}\n```\n\nFin.\n", passage: false);
        var schemas = new Schemas();
        var engine = new Engine();
        var page = vault.Page(markdown: false, revising: true, activeRecall: () => true, schemas: schemas);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var sheet = new SheetPage { DataContext = page, Width = 1000, Height = 800 };
        var window = Host(sheet, engine, schemas);
        try
        {
            NetworkView? Found() => sheet.SheetText.Document?.Blocks.OfType<BlockUIContainer>().Select(block => block.Child).OfType<NetworkView>().FirstOrDefault();
            UiThread.Until(() => Found() is { Fields.Count: 3 });
            var view = Found()!;
            var holes = page.Holes;
            Assert.HasCount(4, holes.All, "le gras et les trois champs");
            Assert.AreEqual("10.0.99.12/24", holes.All.Single(hole => hole.Key == SheetDocumentViewer.NetworkKey(0, "adresse:d_sw2")).Expected);

            // Dévoiler depuis le schéma : un trou de moins ; la vue se redessine.
            view.SpotOf("adresse:d_sw1")!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.AreEqual(1, holes.RevealedCount);
            UiThread.Until(() => view.Fields.Single(field => field.Id == "adresse:d_sw1").Revealed);

            // Taper une réponse fausse : comparée comme un trou du texte, sa comparaison sous le schéma.
            Assert.IsTrue(view.OpenAnswer("adresse:d_sw2", "10.0.99.21"));
            view.SubmitAnswer();
            var answer = holes.Answers[SheetDocumentViewer.NetworkKey(0, "adresse:d_sw2")];
            Assert.IsFalse(answer.IsFound);
            UiThread.Until(() => sheet.SheetText.AnswerViews.ContainsKey(answer.Key));
            var under = (BlockUIContainer)((Border)sheet.SheetText.AnswerViews[answer.Key]).Parent;
            Assert.AreSame(view.Parent, under.PreviousBlock, "sous le schéma");

            // Taper dans la fiche quand le premier trou caché est un champ : le champ s'ouvre sur sa barre.
            holes.Reveal(holes.Hidden.Where(hole => !hole.IsNetwork).Select(hole => hole.Key));
            Assert.IsTrue(sheet.SheetText.OpenAnswer("9"));
            Assert.IsNotNull(view.AnswerBox);
            view.CloseAnswer(refocus: false);

            // Tout dévoiler : les champs de ce schéma seulement.
            view.RevealEvery!();
            Assert.IsFalse(holes.Hidden.Any(hole => hole.IsNetwork));
            Assert.AreSame(view, sheet.SheetText.NetworkViews.Single());

            // Retour en lecture : plus de champ, plus de trou.
            page.IsReadOn = true;
            UiThread.Until(() => Found() is { Masking: false } again && again.Fields.Count == 0);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void In_reading_devices_are_marked_with_a_green_dash_and_open_their_schema()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault("Le switch SW-Étage2 (10.0.99.12) porte le VLAN 30 jusqu'au PC-Prof.\n", passage: false);
        var schemas = new Schemas { Devices = [SchemaDevices.Read(SchemaId, SchemasInSheetsTests.Lycee)!] };
        var page = vault.Page(markdown: false, schemas: schemas);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var sheet = new SheetPage { DataContext = page, Width = 1000, Height = 700 };
        var window = Host(sheet, new Engine(), schemas);
        try
        {
            UiThread.Until(() => sheet.SheetText.DeviceMarks.Count == 3);
            var marks = sheet.SheetText.DeviceMarks;
            var map = page.Reading!.Map.Text;
            CollectionAssert.AreEqual(MarkedTexts, marks.Select(mark => map[mark.Start..mark.End]).ToArray(), "VLAN non, par défaut");
            var run = sheet.SheetText.RunsBetween(marks[0].Start, marks[0].End).Single();
            Assert.IsTrue(run.TextDecorations.Any(decoration => decoration.Pen?.DashStyle?.Dashes.Count == 2), "un tiret, pas le pointillé des définitions");
            Assert.IsInstanceOfType<ToolTip>(run.ToolTip);
            Assert.AreSame(marks[0], sheet.SheetText.DeviceAt(run));

            // Un clic : le schéma s'ouvre, l'équipement choisi.
            sheet.OpenDevice(marks[0]);
            Assert.AreEqual((SchemaId, "d_sw2", (string?)null), schemas.OpenedAt.Single());

            // Au clavier : le clic droit (Maj+F10) donne la carte et l'ouverture.
            var items = sheet.TextMenuItems(run).OfType<MenuItem>().Select(item => item.Header as string).ToList();
            CollectionAssert.Contains(items, NetworkText.OpenDeviceMenu);
            sheet.ShowDevice(marks[0]);
            Assert.IsTrue(sheet.DeviceCardPopup!.IsOpen);
            TestShell.Flush();

            // En révision, les marques s'effacent.
            page.IsReviseOn = true;
            UiThread.Until(() => sheet.SheetText.DeviceMarks.Count == 0);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void A_name_in_two_schemas_shows_both_and_a_vlan_opens_its_schema()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault("Le switch SW-Étage2 porte le VLAN 30.\n", passage: false);
        var lycee = SchemaDevices.Read(SchemaId, SchemasInSheetsTests.Lycee)! with { MarksVlans = true };
        var other = lycee with { Id = "s_autre", Title = "Autre réseau", Pages = new Dictionary<string, string> { ["p"] = "Étage" } };
        var schemas = new Schemas { Devices = [lycee, other] };
        var page = vault.Page(markdown: false, schemas: schemas);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var sheet = new SheetPage { DataContext = page, Width = 900, Height = 600 };
        var window = Host(sheet, new Engine(), schemas);
        try
        {
            UiThread.Until(() => sheet.SheetText.DeviceMarks.Count == 2);
            var (device, vlan) = (sheet.SheetText.DeviceMarks[0], sheet.SheetText.DeviceMarks[1]);
            Assert.HasCount(2, device.Targets);

            // Deux schémas : le clic montre la carte, un bouton pour chacun.
            sheet.OpenDevice(device);
            Assert.IsTrue(sheet.DeviceCardPopup!.IsOpen);
            Assert.IsEmpty(schemas.OpenedAt);
            var buttons = Logical(sheet.DeviceCardPopup.Child).OfType<Button>().ToList();
            Assert.HasCount(2, buttons);
            StringAssert.Contains(AutomationProperties.GetName(buttons[1]), "Autre réseau", StringComparison.Ordinal);
            buttons[1].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.AreEqual(("s_autre", "d_sw2", (string?)null), schemas.OpenedAt.Single());
            Assert.IsFalse(sheet.DeviceCardPopup.IsOpen);
            var menu = sheet.TextMenuItems(sheet.SheetText.RunsBetween(device.Start, device.End)[0]).OfType<MenuItem>().Select(item => item.Header as string).ToList();
            CollectionAssert.Contains(menu, $"{NetworkText.OpenDeviceMenu} (Autre réseau)");

            // Un VLAN : sa carte dit son nom et ses sous-réseaux ; le clic ouvre le schéma.
            var card = DeviceCard.Build(new DeviceMark(0, 1, [vlan.Targets[0]]), interactive: false);
            StringAssert.Contains(AutomationProperties.GetName(card), "VLAN 30 · PROFS, Réseau du lycée", StringComparison.Ordinal);
            Assert.IsTrue(Logical(card).OfType<TextBlock>().Any(text => text.Text == "10.0.30.0/24"));
            Assert.AreEqual(NetworkText.OpenSchemaButton, Logical(DeviceCard.Build(new DeviceMark(0, 1, [vlan.Targets[0]]), interactive: true, _ => { })).OfType<Button>().Single().Content);
            sheet.ShowDevice(new DeviceMark(vlan.Start, vlan.End, [vlan.Targets[0]]));
            Logical(sheet.DeviceCardPopup.Child).OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CollectionAssert.AreEqual(TheSchema, schemas.Opened);
            sheet.ShowDevice(device);
            sheet.DeviceCardPopup.Child.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(sheet)!, 0, Key.Escape) { RoutedEvent = UIElement.KeyDownEvent });
            Assert.IsFalse(sheet.DeviceCardPopup.IsOpen, "Échap referme la carte");
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void The_right_click_on_an_old_schema_offers_to_write()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault("Avant.\n\n```reseau\n{\"version\": 1, \"equipements\": []}\n```\n", passage: false);
        var schemas = new Schemas();
        var page = vault.Page(markdown: false, schemas: schemas);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var sheet = new SheetPage { DataContext = page, Width = 900, Height = 600 };
        var window = Host(sheet, new Engine(), schemas);
        try
        {
            NetworkView? Found() => sheet.SheetText.Document?.Blocks.OfType<BlockUIContainer>().Select(block => block.Child).OfType<NetworkView>().FirstOrDefault();
            UiThread.Until(() => Found() is { ShowsPicture: true });
            var headers = sheet.TextMenuItems(Found()).OfType<MenuItem>().Select(item => item.Header as string).ToList();
            CollectionAssert.Contains(headers, ReadingText.EditDrawing);
            CollectionAssert.DoesNotContain(headers, NetworkText.Troubleshoot);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void The_right_click_on_a_schema_offers_the_troubleshooting()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault($"Avant.\n\n```reseau\n{SchemasInSheetsTests.Reference}\n```\n", passage: false);
        var schemas = new Schemas();
        var page = vault.Page(markdown: false, schemas: schemas);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var sheet = new SheetPage { DataContext = page, Width = 1000, Height = 700 };
        var window = Host(sheet, new Engine(), schemas);
        try
        {
            NetworkView? Found() => sheet.SheetText.Document?.Blocks.OfType<BlockUIContainer>().Select(block => block.Child).OfType<NetworkView>().FirstOrDefault();
            UiThread.Until(() => Found() is { ShowsPicture: true });
            var items = sheet.TextMenuItems(Found()).OfType<MenuItem>().ToList();
            CollectionAssert.IsSubsetOf(SchemaItems, items.Select(item => item.Header as string).ToList());
            items.Single(item => (string)item.Header == NetworkText.Troubleshoot).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            CollectionAssert.AreEqual(TheSchema, schemas.Troubleshot);
        }
        finally
        {
            window.Close();
        }
    }

    [STATestMethod]
    public void The_right_click_offers_to_rebuild_the_schema_and_in_review_its_outcome_counts()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault($"Avant.\n\n```reseau\n{SchemasInSheetsTests.Reference}\n```\n", passage: false);
        var schemas = new Schemas();
        var page = vault.Page(markdown: false, schemas: schemas);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var sheet = new SheetPage { DataContext = page, Width = 1000, Height = 700 };
        var window = Host(sheet, new Engine(), schemas);
        try
        {
            NetworkView? Found() => sheet.SheetText.Document?.Blocks.OfType<BlockUIContainer>().Select(block => block.Child).OfType<NetworkView>().FirstOrDefault();
            UiThread.Until(() => Found() is { ShowsPicture: true });
            sheet.TextMenuItems(Found()).OfType<MenuItem>().Single(item => (string)item.Header == NetworkText.RebuildFromMemory).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Assert.AreEqual(SchemaId, schemas.Rebuilt.Single().Id);
            Assert.IsNull(schemas.Rebuilt.Single().Outcome, "hors révision, l'issue ne s'écrit nulle part");
            Assert.IsNull(SheetPage.OutcomeFor(null));
        }
        finally
        {
            window.Close();
        }

        // En révision, le lendemain : l'issue choisie est celle des boutons de la barre de révision.
        vault.Advance(TimeSpan.FromDays(1));
        var revising = vault.Page(markdown: false, revising: true, schemas: schemas);
        revising.LoadCommand.Execute(null);
        UiThread.Until(() => !revising.IsLoading && revising.Review is not null);
        var outcome = SheetPage.OutcomeFor(revising);
        Assert.IsNotNull(outcome);
        Assert.IsTrue(revising.Review!.ForgotCommand.CanExecute(null));
        outcome(KyfRev.Domain.Reviews.ReviewRecall.Forgotten);
        UiThread.Until(() => revising.Review.WasForgotten);
        outcome(KyfRev.Domain.Reviews.ReviewRecall.Remembered);
        TestShell.Flush();
        Assert.IsTrue(revising.Review.WasForgotten, "une seule révision par jour : la seconde issue ne s'écrit pas");
    }

    [STATestMethod]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.Light, 1280)]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.Dark, 470)]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.HighContrast, 1280)]
    public void In_review_a_schema_to_rebuild_shows_a_band_first(KyfRev.DesignSystem.Tokens.ThemeKind theme, int width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault($"Avant.\n\n```reseau\n{SchemasInSheetsTests.Reference}\nreviser: de-memoire\n```\n\nAprès.\n", passage: false);
        vault.Advance(TimeSpan.FromDays(1));
        var schemas = new Schemas();
        var page = vault.Page(markdown: false, revising: true, activeRecall: () => true, schemas: schemas);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var sheet = new SheetPage { DataContext = page, Width = width, Height = 760 };
        var engine = new Engine();
        var window = Host(sheet, engine, schemas, theme, width, 760);
        try
        {
            NetworkView? Found() => sheet.SheetText.Document?.Blocks.OfType<BlockUIContainer>().Select(block => block.Child).OfType<NetworkView>().FirstOrDefault();
            UiThread.Until(() => Found() is { ShowsMemoryBand: true });
            var view = Found()!;
            TestShell.Flush();
            Assert.IsFalse(view.ShowsPicture, "le schéma ne se montre pas d'emblée");
            Assert.IsEmpty(engine.Drawn, "ni ne se dessine");
            Assert.AreEqual(NetworkText.FromMemoryTitle, AutomationProperties.GetName(view));
            Assert.IsTrue(view.MemoryRebuildButton is { ActualWidth: > 0 }, "le bouton tient dans la largeur");
            Assert.IsLessThanOrEqualTo(width + 1.0, view.MemoryRebuildButton!.TranslatePoint(new Point(view.MemoryRebuildButton.ActualWidth, 0), window).X, "rien ne sort de la fenêtre");
            sheet.Capture($"34c-bandeau-{Name(theme)}-{width}");

            view.MemoryRebuildButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            var asked = schemas.Rebuilt.Single();
            Assert.AreEqual(SchemaId, asked.Id);
            Assert.IsNotNull(asked.Outcome, "en révision, l'issue s'écrira dans la fiche");

            Descendants(view).OfType<Button>().Single(button => button.Content as string == NetworkText.ShowSchemaAnyway).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            UiThread.Until(() => view.ShowsPicture && view.Drawing.IsCompleted);
            Assert.IsFalse(view.ShowsMemoryBand);

            // Une autre révision la redemande ; hors révision, la ligne ne change rien.
            view.Masking = false;
            view.Masking = true;
            UiThread.Until(() => view.ShowsMemoryBand, TimeSpan.FromSeconds(10));
            view.Masking = false;
            UiThread.Until(() => view.ShowsPicture && view.Drawing.IsCompleted, TimeSpan.FromSeconds(10));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>La fiche des planches 34 : un paragraphe, le schéma qui cache adresses et VLAN, un autre paragraphe.</summary>
    private const string Trunks = $"""
        # Fiche 12 — VLAN et trunks

        Entre deux switchs, le lien est un **trunk** : il porte plusieurs VLAN, le natif passe **sans étiquette**.

        ```reseau
        {SchemasInSheetsTests.Hiding}
        ```

        Le VLAN natif doit être **le même** aux deux bouts d'un trunk.
        """;

    [EngineTest]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.Light, 1100)]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.Light, 1280)]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.Dark, 1100)]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.Dark, 470)]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.Light, 470)]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.HighContrast, 1100)]
    public void The_real_drawing_hides_measures_and_reveals_the_fields(KyfRev.DesignSystem.Tokens.ThemeKind theme, int width)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Trunks, passage: false);
        using var engine = new MermaidEngine(FakeEnvironment.WebData);
        var schemas = new Schemas();
        var page = vault.Page(markdown: false, revising: true, activeRecall: () => true, schemas: schemas);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        // À l'étroit, la hauteur d'une fenêtre : la liste y monte en tiroir, au-dessus de la barre de révision (34E).
        var height = width < NetworkView.DrawerBelow ? 820 : 1500;
        var sheet = new SheetPage { DataContext = page, Width = width, Height = height };
        var window = Host(sheet, engine, schemas, theme, width, height);
        var name = $"34a-revision-{Name(theme)}-{width}";
        try
        {
            NetworkView? Found() => sheet.SheetText.Document?.Blocks.OfType<BlockUIContainer>().Select(block => block.Child).OfType<NetworkView>().FirstOrDefault();
            UiThread.Until(() => Found() is { Fields.Count: > 0 } found && found.Drawing.IsCompleted, TimeSpan.FromMinutes(2));
            var view = Found()!;
            TestShell.Flush();
            // Adresses (six équipements, le PC sans gestion compris) et VLAN : chacun mesuré par la vraie page, sur l'image.
            Assert.IsTrue(view.Fields.All(field => field.Box is { } box && box.X >= 0 && box.Y >= 0 && box.Right <= 1.01 && box.Bottom <= 1.01 && box.Width > 0), "chaque champ a sa place");
            Assert.IsTrue(view.Fields.Any(field => field.Label == "Adresse de SW-Étage2" && field.Value == "10.0.99.12/24"));
            Assert.IsTrue(view.Fields.Any(field => field.Label == "VLAN natif, Cœur – SW-Étage2" && field.Value == "99"));
            Assert.IsTrue(view.Fields.All(field => view.SpotOf(field.Id) is { ActualWidth: > 0 }), "un bouton sur chaque barre");
            Assert.IsTrue(page.Holes.All.Count(hole => hole.IsNetwork) == view.Fields.Count);
            sheet.Capture(name + "-cache");

            // Deux dévoilés, la liste ouverte, une réponse en cours : la planche.
            view.SpotOf("adresse:d_sw1")!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            view.SpotOf(view.Fields.First(field => field.Id.StartsWith("vlan-natif:", StringComparison.Ordinal)).Id)!.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            UiThread.Until(() => view.Fields.Count(field => field.Revealed) == 2 && view.Drawing.IsCompleted, TimeSpan.FromMinutes(1));
            TestShell.Flush();
            var list = Descendants(view).OfType<ToggleButton>().Single(button => button.Content as string == NetworkText.List);
            list.IsChecked = true;
            list.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.IsTrue(view.OpenAnswer("adresse:d_sw2", "10.0.99.12/24"));
            TestShell.Flush();
            view.BringIntoView();
            TestShell.Flush();
            Assert.AreEqual(width < NetworkView.DrawerBelow, view.ShowsDrawer, "en tiroir à l'étroit seulement");
            Assert.IsTrue(view.ShowsList);
            sheet.Capture(name + "-liste");

            // Juste : le champ passe au vert ; faux : la bonne réponse à côté de la vôtre.
            view.SubmitAnswer();
            Assert.IsTrue(view.OpenAnswer("adresse:d_rt", "10.0.99.1"));
            view.SubmitAnswer();
            UiThread.Until(() => view.Fields.Single(field => field.Id == "adresse:d_rt").Revealed && view.Drawing.IsCompleted, TimeSpan.FromMinutes(1));
            TestShell.Flush();
            Assert.IsTrue(page.Holes.Answers.Values.Single(answer => answer.Expected == "10.0.99.12/24").IsFound);
            Assert.IsFalse(page.Holes.Answers.Values.Single(answer => answer.Expected == "10.0.99.254/24").IsFound);
            view.BringIntoView();
            TestShell.Flush();
            sheet.Capture(name + "-reponses");
        }
        finally
        {
            window.Close();
        }
    }

    [EngineTest]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.Light, 1280)]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.HighContrast, 1280)]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.Dark, 470)]
    public void In_reading_the_devices_are_marked_and_their_card_shows(KyfRev.DesignSystem.Tokens.ThemeKind theme, int width)
    {
        using var ui = new UiThread();
        const string body = """
            # Fiche 12 — VLAN et trunks

            Le switch SW-Étage2 (10.0.99.12) porte le VLAN 30 jusqu'au PC-Prof. Son lien vers le Cœur est un trunk : natif 99, tagués 10, 20 et 30.

            À l'étage 1, SW-Étage1 (10.0.99.11) remonte au cœur ; le switch de l'étage 2 n'est pas un nom exact.
            """;
        using var vault = new ReadingVault(body, passage: false);
        using var engine = new MermaidEngine(FakeEnvironment.WebData);
        var schemas = new Schemas { Devices = [SchemaDevices.Read(SchemaId, SchemasInSheetsTests.Lycee)!] };
        var page = vault.Page(markdown: false, schemas: schemas);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var sheet = new SheetPage { DataContext = page, Width = width, Height = 700 };
        var window = Host(sheet, engine, schemas, theme, width, 700);
        try
        {
            UiThread.Until(() => sheet.SheetText.DeviceMarks.Count >= 5);
            TestShell.Flush();
            sheet.Capture($"34d-lecture-{Name(theme)}-{width}");
            sheet.ShowDevice(sheet.SheetText.DeviceMarks[0]);
            TestShell.Flush();
            // L'illustration du switch, celle de l'éditeur, à gauche de son nom : faite par la page des dessins.
            var illustration = Logical(sheet.DeviceCardPopup!.Child).OfType<Image>().Single();
            UiThread.Until(() => illustration.Source is not null, TimeSpan.FromMinutes(1));
            TestShell.Flush();
            Assert.IsGreaterThan(illustration.Source!.Height * 1.2, illustration.Source.Width, "un switch, plus large que haut");
            ((FrameworkElement)sheet.DeviceCardPopup!.Child).Capture($"34d-carte-{Name(theme)}-{width}");
            var tip = (FrameworkElement)((ToolTip)sheet.SheetText.RunsBetween(sheet.SheetText.DeviceMarks[0].Start, sheet.SheetText.DeviceMarks[0].End)[0].ToolTip).Content;
            StringAssert.Contains(AutomationProperties.GetName(tip), "Switch administrable, 10.0.99.12/24, VLAN 10, 20, 30 · natif 99 · 2 ports, Réseau du lycée", StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    }

    [EngineTest]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.Light)]
    [DataRow(KyfRev.DesignSystem.Tokens.ThemeKind.Dark)]
    public void In_writing_the_schema_tab_writes_what_the_revision_hides(KyfRev.DesignSystem.Tokens.ThemeKind theme)
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault($"Avant\n\n```reseau\n{SchemasInSheetsTests.Reference}\n```\n\nAprès.\n", passage: false);
        using var engine = new MermaidEngine(FakeEnvironment.WebData);
        var schemas = new Schemas();
        var page = vault.Page(markdown: false, schemas: schemas);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var sheet = new SheetPage { DataContext = page, Width = 1300, Height = 800 };
        var window = Host(sheet, engine, schemas, theme, 1300, 800);
        try
        {
            page.ToggleWritingCommand.Execute(null);
            UiThread.Until(() => page.Editor is not null);
            TestShell.Flush();
            UiThread.Until(() => sheet.EditorView.Visual?.IsReady == true, TimeSpan.FromMinutes(2));
            var visual = sheet.EditorView.Visual!;
            string Script(string expression)
            {
                var run = visual.RunScriptAsync(expression);
                UiThread.Until(() => run.IsCompleted);
                return run.Result;
            }

            UiThread.Until(() => Script("document.querySelector('.apercu-dessin img') !== null") == "true", TimeSpan.FromMinutes(1));
            Assert.IsFalse(page.Editor!.IsOnNetwork, "l'onglet n'existe qu'un schéma choisi");
            Script("document.querySelector('.action-code').click()");
            UiThread.Until(() => page.Editor.IsOnNetwork);
            Assert.AreEqual(SchemaId, page.Editor.NetworkId);
            Assert.IsFalse(page.Editor.HidesAddresses);

            page.Editor.HidesAddresses = true;
            page.Editor.HidesVlans = true;
            UiThread.Until(() => page.Editor.Tools?.Network?.Code == SchemasInSheetsTests.Hiding, TimeSpan.FromSeconds(20));
            UiThread.Until(() => Script("[...document.querySelectorAll('pre, code')].some((e) => e.textContent.includes('reviser-cache: adresses, vlan'))") == "true" || page.Editor.IsOnNetwork);
            Assert.IsTrue(page.Editor.IsOnNetwork, "le schéma reste choisi : l'onglet reste ouvert");
            sheet.Ribbon.NetworkTab.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            TestShell.Flush();
            Assert.IsTrue(sheet.Ribbon.NetworkPanel.IsVisible);
            sheet.Ribbon.Capture($"34a-ruban-{Name(theme)}");
            sheet.Ribbon.NetworkEditButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            CollectionAssert.AreEqual(TheSchema, schemas.Opened, "« Modifier… » ouvre l'éditeur du schéma");

            page.Editor.HidesAddresses = false;
            page.Editor.HidesVlans = false;
            UiThread.Until(() => page.Editor.Tools?.Network?.Code == SchemasInSheetsTests.Reference, TimeSpan.FromSeconds(20));

            // « Refaire de mémoire » (34C) : la ligne reviser: de-memoire, posée puis retirée.
            Assert.IsFalse(page.Editor.RebuildsFromMemory);
            page.Editor.RebuildsFromMemory = true;
            UiThread.Until(() => page.Editor.Tools?.Network?.Code == $"{SchemasInSheetsTests.Reference}\nreviser: de-memoire", TimeSpan.FromSeconds(20));
            Assert.IsTrue(page.Editor.RebuildsFromMemory);
            TestShell.Flush();
            Assert.IsTrue(sheet.Ribbon.FromMemoryBox.IsChecked);
            sheet.Ribbon.Capture($"34c-ruban-{Name(theme)}");
            page.Editor.RebuildsFromMemory = false;
            UiThread.Until(() => page.Editor.Tools?.Network?.Code == SchemasInSheetsTests.Reference, TimeSpan.FromSeconds(20));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// À l'étroit (34E), la liste des champs monte en tiroir en bas de la page, au-dessus de la barre de révision ; au large,
    /// elle reste sous le plan. Un seul schéma l'occupe à la fois, Échap la referme, et la vue qui part rend la place.
    /// </summary>
    [STATestMethod]
    public void Narrow_the_list_of_fields_rises_in_a_drawer_and_wide_it_stays_under_the_plan()
    {
        using var scene = new Scene();
        var (first, second, host) = scene.ShowTwoWithDrawer(SchemasInSheetsTests.Hiding, 470);
        var all = 0;
        first.RevealEvery = () => all++;
        Assert.IsFalse(first.ShowsList);
        Assert.IsNull(host.Child, "fermée, la liste ne prend pas la place du tiroir");

        // Ouverte à l'étroit : dans le tiroir, pas sous le plan ; la main va à une ligne ; « Tout dévoiler » à côté du titre.
        var list = ListButton(first);
        list.Focus();
        list.IsChecked = true;
        list.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();
        Assert.IsTrue(first.ShowsDrawer);
        Assert.IsTrue(first.ShowsList);
        Assert.AreSame(first.Drawer, host.Child);
        Assert.IsFalse(Descendants(first).OfType<Border>().Any(border => AutomationProperties.GetName(border) == NetworkText.FieldsTitle && border.IsVisible), "rien sous le plan");
        CollectionAssert.AreEqual(Rows, first.Rows.Select(row => AutomationProperties.GetName(row)).ToArray());
        Assert.IsTrue(first.Rows.Any(row => row.IsKeyboardFocused), "la main va aux lignes du tiroir");
        Assert.AreEqual("Adresse de SW-Étage1", AutomationProperties.GetName(first.Rows[0]).Split(',')[0]);
        Assert.IsTrue(Descendants(first.Drawer).OfType<ScrollViewer>().Any(), "les lignes défilent dans le tiroir");
        var revealAll = Descendants(first.Drawer).OfType<Button>().Single(button => button.Content as string == NetworkText.RevealAll && button.IsVisible);
        revealAll.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Assert.AreEqual(1, all);

        // Un autre schéma ouvre sa liste : il prend le tiroir, la première se referme.
        var other = ListButton(second);
        other.IsChecked = true;
        other.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();
        Assert.AreSame(second.Drawer, host.Child);
        Assert.IsFalse(first.ShowsList);
        Assert.IsTrue(second.ShowsDrawer);

        // Échap la referme et rend la main au bouton « Liste ».
        Press(second.Rows[0], Key.Escape);
        TestShell.Flush();
        Assert.IsFalse(second.ShowsList);
        Assert.IsTrue(other.IsKeyboardFocused);
        Assert.IsFalse(other.IsChecked == true);

        // Au large, la liste ouverte reste sous le plan, et le tiroir est rendu.
        other.IsChecked = true;
        other.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        TestShell.Flush();
        Assert.IsTrue(second.ShowsDrawer);
        scene.Widen(900);
        Assert.IsFalse(second.ShowsDrawer);
        Assert.IsNull(host.Child);
        Assert.IsTrue(second.ShowsList, "toujours ouverte, sous le plan");
        CollectionAssert.AreEqual(Rows, second.Rows.Select(row => AutomationProperties.GetName(row)).ToArray());
        Assert.IsFalse(Descendants(second).OfType<ScrollViewer>().Any(), "sous le plan, les lignes ne défilent pas à part : la molette fait défiler la fiche");

        // De nouveau étroit : le tiroir revient ; la vue qui part le rend.
        scene.Widen(470);
        Assert.IsTrue(second.ShowsDrawer);
        scene.Remove(second);
        Assert.IsNull(host.Child);
    }

    /// <summary>Dans une fiche en révision à 470 px, la page donne la place du tiroir à ses schémas.</summary>
    [STATestMethod]
    public void A_revised_sheet_gives_its_schemas_the_drawer_place()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault($"# VLAN et trunks\n\n```reseau\n{SchemasInSheetsTests.Hiding}\n```\n\nFin.\n", passage: false);
        var schemas = new Schemas();
        var page = vault.Page(markdown: false, revising: true, activeRecall: () => true, schemas: schemas);
        page.LoadCommand.Execute(null);
        UiThread.Until(() => !page.IsLoading);
        var sheet = new SheetPage { DataContext = page, Width = 470, Height = 800 };
        var window = Host(sheet, new Engine(), schemas);
        try
        {
            NetworkView? Found() => sheet.SheetText.NetworkViews is [var found, ..] ? found : null;
            UiThread.Until(() => Found() is { Fields.Count: 3 } found && found.Drawing.IsCompleted);
            TestShell.Flush();
            var view = Found()!;
            Assert.AreSame(sheet.FieldsDrawerHost, view.DrawerHost);
            var list = ListButton(view);
            list.IsChecked = true;
            list.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            TestShell.Flush();
            Assert.IsTrue(view.ShowsDrawer);
            Assert.AreSame(view.Drawer, sheet.FieldsDrawerHost.Child);
            // Le bas du tiroir est le haut de la barre de révision.
            var bottom = view.Drawer.TranslatePoint(new Point(0, view.Drawer.ActualHeight), sheet).Y;
            var review = sheet.ReviewHost.TranslatePoint(default, sheet).Y;
            Assert.AreEqual(review, bottom, 1);
            Assert.AreEqual(sheet.ActualWidth, view.Drawer.ActualWidth, 1, "sur toute la largeur");
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// La carte d'un équipement montre son illustration à gauche de son nom : la page des dessins la fait une fois par type,
    /// puis elle est reprise ; un dessin qui échoue laisse la carte sans image, et sans page, la carte n'a pas sa place.
    /// </summary>
    [STATestMethod]
    public void The_device_card_shows_the_illustration_of_its_type()
    {
        using var ui = new UiThread();
        var schema = SchemaDevices.Read(SchemaId, SchemasInSheetsTests.Lycee)!;
        DeviceMark Mark(string type) => new(0, 1, [new DeviceMention(schema, schema.Devices[0] with { TypeKey = type }, null, MentionKind.Name)]);
        Image? Illustration(FrameworkElement card) => Logical(card).OfType<Image>().SingleOrDefault();

        Assert.IsNull(Illustration(DeviceCard.Build(Mark("nas"), interactive: false)), "sans page des dessins, pas de place pour l'image");

        var drawing = new IconEngine(Png);
        var card = DeviceCard.Build(Mark("nas"), interactive: true, _ => { }, drawing);
        var image = Illustration(card)!;
        TestShell.Flush();
        Assert.IsEmpty(drawing.Asked, "rien n'est demandé tant que la carte n'a pas paru");
        using var shown = new Shown(card);
        UiThread.Until(() => image.Source is not null);
        Assert.AreEqual(1, drawing.Asked.Count);
        StringAssert.Contains(drawing.Asked[0], DeviceIllustrations.SvgOf("nas")!, StringComparison.Ordinal);
        // La même, déjà faite : reprise tout de suite, sans redemander, même sans page.
        Assert.AreSame(image.Source, Illustration(DeviceCard.Build(Mark("nas"), interactive: false))!.Source);
        Assert.AreSame(image.Source, Illustration(DeviceCard.Build(Mark("nas"), interactive: false, engine: drawing))!.Source);
        Assert.AreEqual(1, drawing.Asked.Count);

        // Une image qui ne se lit pas, ou pas d'image : la carte reste, sans illustration.
        var unreadable = new IconEngine([1, 2, 3]);
        var broken = DeviceCard.Build(Mark("baie"), interactive: false, engine: unreadable);
        var failed = new IconEngine(null);
        var none = DeviceCard.Build(Mark("onduleur"), interactive: false, engine: failed);
        using var both = new Shown(new StackPanel { Children = { broken, none } });
        UiThread.Until(() => failed.Asked.Count == 1 && unreadable.Asked.Count == 1);
        TestShell.Flush();
        Assert.IsNull(Illustration(broken)!.Source);
        Assert.IsNull(Illustration(none)!.Source);
        Assert.IsNull(DeviceIllustrations.Known("baie"));
        Assert.ThrowsExactly<ArgumentNullException>(() => DeviceIllustrations.ImageOfAsync(null!, drawing).GetAwaiter().GetResult());
        Assert.ThrowsExactly<ArgumentNullException>(() => DeviceIllustrations.ImageOfAsync("nas", null!).GetAwaiter().GetResult());

        // Les cartes d'une fiche se préparent ensemble : un type déjà demandé attend le même dessin.
        var gate = new TaskCompletionSource();
        var slow = new IconEngine(Png, gate.Task);
        var first = DeviceIllustrations.ImageOfAsync("imprimante", slow);
        var again = DeviceIllustrations.ImageOfAsync("imprimante", slow);
        Assert.AreSame(first, again);
        Assert.HasCount(1, slow.Asked);
        gate.SetResult();
        UiThread.Until(() => first.IsCompleted);
        Assert.IsNotNull(first.Result);
        Assert.AreSame(first.Result, DeviceIllustrations.Known("imprimante"));
    }

    /// <summary>Un élément montré dans une fenêtre, le temps d'un essai.</summary>
    private sealed class Shown : IDisposable
    {
        private readonly Window _window;

        public Shown(FrameworkElement content)
        {
            _window = new Window { Content = content, Left = -10000, Top = -10000, Width = 400, Height = 300, ShowActivated = false, ShowInTaskbar = false };
            _window.Show();
            TestShell.Flush();
        }

        public void Dispose() => _window.Close();
    }

    /// <summary>Une page des dessins qui ne fait que des images de SVG : toujours la même, ou rien ; quand on le lui dit.</summary>
    private sealed class IconEngine(byte[]? png, Task? gate = null) : IMermaidEngine
    {
        public List<string> Asked { get; } = [];

        public Task<MermaidPicture?> DrawAsync(string code, IReadOnlyDictionary<string, string> theme) => Task.FromResult<MermaidPicture?>(null);

        public async Task<MermaidPicture?> DrawSvgAsync(ReadOnlyMemory<byte> svg)
        {
            Asked.Add(System.Text.Encoding.UTF8.GetString(svg.Span));
            await (gate ?? Task.CompletedTask).ConfigureAwait(true);
            return png is null ? null : new MermaidPicture(png, "data:image/png;base64,", 62, 33);
        }

        public Task<MermaidPicture?> DrawNetworkAsync(string schema, IReadOnlyDictionary<string, string> colors) => Task.FromResult<MermaidPicture?>(null);
    }

    private static ToggleButton ListButton(NetworkView view) => Descendants(view).OfType<ToggleButton>().Single(button => button.Content as string == NetworkText.List);

    private static string Name(KyfRev.DesignSystem.Tokens.ThemeKind theme) => theme switch
    {
        KyfRev.DesignSystem.Tokens.ThemeKind.Dark => "sombre",
        KyfRev.DesignSystem.Tokens.ThemeKind.HighContrast => "contraste",
        _ => "clair",
    };

    private static Window Host(FrameworkElement content, IMermaidEngine engine, INetworkSchemas schemas, KyfRev.DesignSystem.Tokens.ThemeKind theme, int width, int height)
    {
        var test = new TestShell();
        test.Design.Theme = theme;
        var window = new Window { Content = new Canvas { Children = { content } }, Left = -10000, Top = -10000, Width = width, Height = height, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Resources[MermaidEngine.ResourceKey] = engine;
        window.Resources[NetworkBlock.ResourceKey] = schemas;
        window.Show();
        TestShell.Flush();
        return window;
    }

    private static Window Host(FrameworkElement content, IMermaidEngine engine, INetworkSchemas schemas)
    {
        var test = new TestShell();
        var window = new Window { Content = new Canvas { Children = { content } }, Left = -10000, Top = -10000, Width = 1000, Height = 800, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Resources[MermaidEngine.ResourceKey] = engine;
        window.Resources[NetworkBlock.ResourceKey] = schemas;
        window.Show();
        TestShell.Flush();
        return window;
    }

    private static void Press(UIElement element, Key key)
    {
        var source = PresentationSource.FromVisual(element) ?? throw new InvalidOperationException("hors fenêtre");
        element.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = UIElement.PreviewKeyDownEvent });
    }

    private static IEnumerable<DependencyObject> Logical(DependencyObject root)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (var below in Logical(child))
            {
                yield return below;
            }
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var below in Descendants(child))
            {
                yield return below;
            }
        }
    }

    /// <summary>Le module simulé : le lycée, ses équipements, ce qui a été ouvert.</summary>
    private sealed class Schemas : INetworkSchemas
    {
        public IReadOnlyList<SchemaDevices> Devices { get; init; } = [];

        public List<(string, string, string?)> OpenedAt { get; } = [];

        public List<string> Opened { get; } = [];

        public List<string> Troubleshot { get; } = [];

        public bool IsActive => true;

        public Task<string?> ReadAsync(string id) => Task.FromResult<string?>(id == SchemaId ? SchemasInSheetsTests.Lycee : null);

        public Task<IReadOnlyList<SchemaSummary>> ListAsync() => Task.FromResult<IReadOnlyList<SchemaSummary>>([]);

        public Task<string?> CreateAsync(string title) => Task.FromResult<string?>(null);

        public Task<string?> DuplicateAsync(string id) => Task.FromResult<string?>(null);

        public void Open(string id) => Opened.Add(id);

        public void OpenAt(string id, string device, string? page) => OpenedAt.Add((id, device, page));

        public void Troubleshoot(string id) => Troubleshot.Add(id);

        /// <summary>Les reconstructions demandées (34C) : le schéma, et ce qui recevra l'issue (rien hors révision).</summary>
        public List<(string Id, Action<KyfRev.Domain.Reviews.ReviewRecall>? Outcome)> Rebuilt { get; } = [];

        public void RebuildFromMemory(string id, Action<KyfRev.Domain.Reviews.ReviewRecall>? outcome = null) => Rebuilt.Add((id, outcome));

        public Task<IReadOnlyList<SchemaDevices>> DevicesAsync() => Task.FromResult(Devices);

        public string? ChosenPage(string id) => null;

        public void ChoosePage(string id, string page)
        {
        }
    }

    /// <summary>La page des dessins simulée : ce qui est demandé, et une image qui porte les champs.</summary>
    private sealed class Engine : IMermaidEngine
    {
        public List<string> Drawn { get; } = [];

        public IReadOnlyDictionary<string, string>? Colors { get; private set; }

        public Task<MermaidPicture?> DrawAsync(string code, IReadOnlyDictionary<string, string> theme) => Task.FromResult<MermaidPicture?>(null);

        public Task<MermaidPicture?> DrawSvgAsync(ReadOnlyMemory<byte> svg) => Task.FromResult<MermaidPicture?>(null);

        public Task<MermaidPicture?> DrawNetworkAsync(string schema, IReadOnlyDictionary<string, string> colors)
        {
            Drawn.Add(schema);
            Colors = colors;
            return Task.FromResult<MermaidPicture?>(schema.Contains(NetworkFields.MaskKey, StringComparison.Ordinal) ? Masked(schema) : new MermaidPicture(Png, "data:image/png;base64,", 600, 300));
        }
    }

    /// <summary>Une vue de schéma dans une fenêtre.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly UiThread _ui = new();
        private readonly Window _window;
        private StackPanel? _stack;

        public Scene()
        {
            var test = new TestShell();
            _window = new Window { Left = -10000, Top = -10000, Width = 800, Height = 700, ShowActivated = false, ShowInTaskbar = false };
            _window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
            _window.Resources[MermaidEngine.ResourceKey] = Engine;
            _window.Resources[NetworkBlock.ResourceKey] = new Schemas();
        }

        public Engine Engine { get; } = new();

        public NetworkView Show(string source, bool masking)
        {
            var view = new NetworkView { Source = source, Masking = masking, Width = 700 };
            _window.Content = view;
            _window.Show();
            TestShell.Flush();
            UiThread.Until(() => view.Drawing.IsCompleted);
            TestShell.Flush();
            return view;
        }

        /// <summary>Deux schémas l'un sous l'autre, et la place du tiroir en bas de la fenêtre, à cette largeur.</summary>
        public (NetworkView First, NetworkView Second, Decorator Host) ShowTwoWithDrawer(string source, double width)
        {
            var host = new Decorator { VerticalAlignment = VerticalAlignment.Bottom };
            var first = new NetworkView { Source = source, Masking = true, DrawerHost = host };
            var second = new NetworkView { Source = source, Masking = true, DrawerHost = host };
            _stack = new StackPanel { Children = { first, second } };
            _window.Content = new Grid { Children = { new ScrollViewer { Content = _stack }, host } };
            _window.Width = width;
            _window.Show();
            TestShell.Flush();
            UiThread.Until(() => first.Drawing.IsCompleted && second.Drawing.IsCompleted && first.Fields.Count > 0 && second.Fields.Count > 0);
            TestShell.Flush();
            return (first, second, host);
        }

        /// <summary>La fenêtre change de largeur.</summary>
        public void Widen(double width)
        {
            _window.Width = width;
            TestShell.Flush();
        }

        /// <summary>Une vue quitte la fenêtre.</summary>
        public void Remove(NetworkView view)
        {
            _stack?.Children.Remove(view);
            TestShell.Flush();
        }

        public void Dispose()
        {
            _window.Close();
            _ui.Dispose();
        }
    }
}
