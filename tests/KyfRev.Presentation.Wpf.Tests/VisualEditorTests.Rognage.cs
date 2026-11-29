using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Editing;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangées 36A et 36B en écriture : rogner une image à sa place dans la fiche, comme dans un traitement de texte, et les
/// paragraphes coupés entre deux pages, avec « Page 3 sur 7 » dans la barre d'état. Avec <c>KYFREV_CAPTURES</c> (un
/// dossier), chaque essai y écrit les images qu'il a regardées.
/// </summary>
public sealed partial class VisualEditorTests
{
    /// <summary>Une image de cellule, assez grande pour la rogner : un fond, un noyau, deux organites.</summary>
    private static byte[] CellPicture()
    {
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            context.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x70, 0x70, 0x70)), null, new Rect(0, 0, 480, 300));
            context.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xEE, 0xD9, 0xAE)), new Pen(new SolidColorBrush(Color.FromRgb(0x8A, 0x6A, 0x3A)), 4), new Point(240, 150), 200, 120);
            context.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xC9, 0xB3, 0xE6)), null, new Point(230, 140), 60, 40);
            context.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xE8, 0x8F, 0x6A)), null, new Point(340, 110), 30, 14);
            context.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xE8, 0x8F, 0x6A)), null, new Point(150, 200), 28, 14);
        }
        var bitmap = new RenderTargetBitmap(480, 300, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(drawing);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new System.IO.MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    /// <summary>L'image de la page entière, ruban et barre d'état compris, le texte mis en forme tel qu'il est à l'écran.</summary>
    private static void Snap(Scene scene, string name)
    {
        var cover = scene.Visual!.SetCoveredAsync(true);
        UiThread.Until(() => cover.IsCompleted);
        TestShell.Flush();
        scene.SheetPage.Capture(name);
        var uncover = scene.Visual!.SetCoveredAsync(false);
        UiThread.Until(() => uncover.IsCompleted);
    }

    /// <summary>Une touche, là où est le focus dans la page : une poignée du rognage.</summary>
    private static void Press(Scene scene, string key, bool shift = false) =>
        scene.Script($"document.activeElement.dispatchEvent(new KeyboardEvent('keydown', {{ key: {JsonSerializer.Serialize(key)}, shiftKey: {(shift ? "true" : "false")}, bubbles: true, cancelable: true }}))");

    private static string Focused(Scene scene) => JsonSerializer.Deserialize<string>(scene.Script("document.activeElement.getAttribute('aria-label') ?? ''"))!;

    /// <summary>Le carré de la cellule (480 × 300) : toute la hauteur, 62,5 % de la largeur, au milieu du cadre d'avant.</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"cellule\.png ""kyfrev-cadre:13\.[0-9],0,62\.5,100""\)", System.Text.RegularExpressions.RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial System.Text.RegularExpressions.Regex SquareFrame();

    /// <summary>Une fiche avec l'image de la cellule, choisie par un clic droit, et le menu refermé.</summary>
    private static Scene CellScene(double width = 1056, ThemeKind theme = ThemeKind.Light)
    {
        var scene = new Scene("La cellule eucaryote.\n", width, theme);
        UiThread.Until(() => scene.Shown.Contains("La cellule", StringComparison.Ordinal));
        scene.Script("document.querySelector('.ProseMirror').focus()");
        var inserted = scene.Editor.InsertImageAsync("cellule.png", CellPicture());
        UiThread.Until(() => inserted.IsCompleted);
        UiThread.Until(() => scene.Script("(() => { const image = document.querySelector('.ProseMirror .image img'); return image !== null && image.complete && image.naturalWidth > 0; })()") == "true");
        scene.Script("document.querySelector('.ProseMirror .image img').dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, cancelable: true, clientX: 5, clientY: 5 }))");
        UiThread.Until(() => scene.Visual!.LastMenuItems is { Count: > 0 });
        return scene;
    }

    [EngineTest]
    public void An_image_is_cropped_in_place_with_its_handles_and_the_keyboard()
    {
        using var scene = CellScene();
        var menu = scene.Visual!.LastMenuItems!.OfType<MenuItem>().ToList();
        var crop = menu.Single(item => (string)item.Header == EditingText.ImageCrop);
        ((ContextMenu)menu[0].Parent).IsOpen = false;
        UiThread.Until(() => scene.Editor.IsOnImage);

        // « Rogner » du clic droit : pas de fenêtre, l'image entière à sa place, huit poignées.
        var asked = new List<ImageMasksQuestion>();
        scene.Editor.ImageDialogAsked += (_, question) => asked.Add(question);
        crop.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        UiThread.Until(() => scene.Editor.IsCropping);
        Assert.IsEmpty(asked, "le rognage se fait dans la fiche, plus dans une fenêtre");
        Assert.AreEqual("8", scene.Script("document.querySelectorAll('.rognage .rognage-poignee').length"));
        Assert.AreEqual(Visibility.Visible, scene.SheetPage.Ribbon.CropGroup.Visibility, "le ruban montre le groupe Rognage");
        Assert.IsTrue(scene.SheetPage.Ribbon.ImagePanel.IsVisible, "l'onglet Image est ouvert");
        Assert.AreEqual(Visibility.Visible, scene.SheetPage.CropStatus.Visibility, "la barre d'état rappelle Entrée et Échap");
        Assert.IsFalse(scene.Editor.CanSetImage, "le reste du ruban attend");
        Assert.AreEqual("Proportions : libre", scene.Editor.CropRatioLabel);
        Snap(scene, "rognage-1056-clair");

        // Au clavier : Tab de poignée en poignée, le lecteur d'écran dit la poignée et sa place.
        UiThread.Until(() => Focused(scene) == "Coin haut gauche du cadre");
        Press(scene, "Tab");
        Press(scene, "Tab");
        Press(scene, "Tab");
        Assert.AreEqual("Bord droit du cadre", Focused(scene));
        Press(scene, "ArrowLeft", shift: true);
        Press(scene, "ArrowLeft");
        Assert.AreEqual("\"Bord droit du cadre, à 89 % de la largeur de l'image.\"", scene.Script("document.querySelector('.rognage-annonce').textContent"));
        Assert.AreEqual("\"89\"", scene.Script("document.activeElement.getAttribute('aria-valuenow')"));
        Press(scene, "Tab");
        Press(scene, "ArrowUp", shift: true);
        Press(scene, "Tab", shift: true);
        // Ce qui est écarté se voit sous le voile ; le texte n'a pas bougé.
        Snap(scene, "rognage-1056-clair-cadre");
        // Maj+Tab revient en arrière ; après le coin bas gauche et le bord gauche vient le cadre entier.
        Press(scene, "Tab", shift: true);
        Assert.AreEqual("Coin haut droit du cadre", Focused(scene));

        // Entrée garde le cadre : il s'écrit dans le titre de l'image, en un seul pas d'historique.
        Press(scene, "Enter");
        UiThread.Until(() => !scene.Editor.IsCropping);
        UiThread.Until(() => scene.OnDisk.Contains("cellule.png \"kyfrev-cadre:0,0,89,90\")", StringComparison.Ordinal));
        Assert.AreEqual("0", scene.Script("document.querySelectorAll('.rognage').length"));
        Assert.IsTrue(scene.Editor.IsOnImage, "l'image reste choisie");

        // Échap rend l'image d'avant ; « Image entière » et les proportions ne s'écrivent qu'en gardant.
        scene.Editor.CropImageCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsCropping);
        scene.Editor.SetCropRatioCommand.Execute("carre");
        UiThread.Until(() => scene.Editor.CropRatioShort == EditingText.CropRatioSquare);
        Assert.AreEqual("Proportions : carré", scene.Editor.CropRatioLabel);
        Press(scene, "Escape");
        UiThread.Until(() => !scene.Editor.IsCropping);
        StringAssert.Contains(scene.OnDisk, "kyfrev-cadre:0,0,89,90", StringComparison.Ordinal);

        // Le carré gardé : la hauteur entière, la largeur d'autant, au milieu (480 × 300 : 62,5 % de la largeur).
        scene.Editor.CropImageCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsCropping);
        scene.Editor.SetCropRatioCommand.Execute("carre");
        UiThread.Until(() => scene.Editor.CropRatioShort == EditingText.CropRatioSquare);
        scene.Editor.KeepCropCommand.Execute(null);
        UiThread.Until(() => SquareFrame().IsMatch(scene.OnDisk));

        // « Rogner » une seconde fois garde aussi ; « Image entière » puis Garder retire le cadre.
        scene.Editor.CropImageCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsCropping);
        scene.Editor.WholeCropCommand.Execute(null);
        scene.Editor.CropImageCommand.Execute(null);
        UiThread.Until(() => !scene.Editor.IsCropping);
        UiThread.Until(() => scene.OnDisk.Contains("cellule.png)", StringComparison.Ordinal));

        // Ctrl+Z rend le cadre d'avant.
        scene.Editor.UndoCommand.Execute(null);
        UiThread.Until(() => SquareFrame().IsMatch(scene.OnDisk));

        // Un clic hors de l'image garde le cadre, comme dans un traitement de texte.
        scene.Editor.CropImageCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsCropping);
        Press(scene, "ArrowDown", shift: true);
        scene.Script("document.querySelector('.ProseMirror p').dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, cancelable: true, button: 0 }))");
        UiThread.Until(() => !scene.Editor.IsCropping);
        UiThread.Until(() => scene.OnDisk.Contains(",10,62.5,90\")", StringComparison.Ordinal));
    }

    [EngineTest]
    [DataRow(ThemeKind.Dark)]
    [DataRow(ThemeKind.Light)]
    public void At_470_pixels_the_crop_has_its_short_bar(ThemeKind theme)
    {
        using var scene = CellScene(470, theme);
        ((ContextMenu)scene.Visual!.LastMenuItems![0].Parent).IsOpen = false;
        UiThread.Until(() => scene.Editor.IsOnImage);
        scene.Editor.CropImageCommand.Execute(null);
        UiThread.Until(() => scene.Editor.IsCropping);
        var ribbon = scene.SheetPage.Ribbon;
        Assert.IsTrue(ribbon.IsCompact);
        Assert.IsTrue(ribbon.CompactCropTools.IsVisible, "la barre Rognage courte");
        Assert.IsFalse(ribbon.CompactTools.IsVisible, "à la place des outils de la barre courte");
        Assert.IsFalse(ribbon.FormatToggle.IsVisible);
        Assert.IsFalse(scene.SheetPage.CropStatusTitle.IsVisible, "à l'étroit, la barre d'état ne rappelle que les touches");
        UiThread.Until(() => Focused(scene) == "Coin haut gauche du cadre");
        Press(scene, "ArrowRight", shift: true);
        Press(scene, "ArrowDown", shift: true);
        Assert.AreNotEqual("\"none\"", scene.Script("getComputedStyle(document.querySelector('.rognage-voile')).boxShadow"), "ce qui est écarté est sous un voile");
        Snap(scene, $"rognage-470-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");
        scene.Editor.CancelCropCommand.Execute(null);
        UiThread.Until(() => !scene.Editor.IsCropping);
        Assert.IsTrue(ribbon.CompactTools.IsVisible);
    }

    /// <summary>Une fiche de plusieurs pages : des titres, et des paragraphes assez longs pour se couper.</summary>
    private static string LongSheet()
    {
        var text = new System.Text.StringBuilder("# La mitose\n\n");
        string[] phases = ["La prophase", "La métaphase", "L'anaphase", "La télophase", "La cytocinèse"];
        foreach (var phase in phases)
        {
            text.Append("## ").Append(phase).Append("\n\n");
            for (var paragraph = 0; paragraph < 3; paragraph++)
            {
                text.Append(string.Join(' ', Enumerable.Repeat("Les chromosomes se condensent et deviennent visibles au microscope ; chacun est formé de deux chromatides sœurs.", 4))).Append("\n\n");
            }
        }
        return text.ToString();
    }

    [EngineTest]
    [DataRow(1280, ThemeKind.Light)]
    [DataRow(470, ThemeKind.Dark)]
    public void A_paragraph_is_cut_between_two_pages_and_the_status_says_which_page(int width, ThemeKind theme)
    {
        var setup = new Pages.PageSetupViewModel(Application.Model.PageLayout.Default with { Format = Application.Model.PageFormat.A5 });
        using var scene = new Scene(LongSheet(), width, theme, pageSetup: setup);
        UiThread.Until(() => scene.Shown.Contains("La cytocinèse", StringComparison.Ordinal));
        UiThread.Until(() => setup.Pages >= 3 && setup.CurrentPage >= 1, TimeSpan.FromSeconds(30));

        // Un paragraphe coupé entre deux lignes : l'espace s'ouvre au début d'une ligne, au milieu du paragraphe.
        UiThread.Until(() => scene.Script("document.querySelectorAll('.ProseMirror p > .saut-de-texte').length > 0") == "true", TimeSpan.FromSeconds(30));
        Assert.AreEqual("true", scene.Script("[...document.querySelectorAll('.ProseMirror p > .saut-de-texte')].every((espace) => espace.previousSibling !== null && espace.nextSibling !== null)"));
        // Aucun titre seul en bas d'une page : rien ne s'ouvre juste après un titre.
        Assert.AreEqual("false", scene.Script("[...document.querySelectorAll('.ProseMirror :is(h1, h2) + .saut-de-page')].length > 0"));

        // « Page 1 sur N » (« 1/N » à l'étroit), et « Aller à la page ».
        Assert.IsTrue(setup.HasPagePosition);
        var narrow = width < Pages.SheetPage.FooterCompactWidth;
        Assert.AreEqual(narrow, scene.SheetPage.PagePositionShortLabel.IsVisible);
        Assert.AreEqual(!narrow, scene.SheetPage.PagePositionLabel.IsVisible);
        Snap(scene, $"pages-ecrire-{width}-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");
        scene.SheetPage.EditorView.GoToVisualPage(3);
        UiThread.Until(() => setup.CurrentPage == 3, TimeSpan.FromSeconds(10));
        // Un peu plus haut : le bas de la page 2, l'écart, et le haut de la page 3, où le paragraphe continue.
        scene.Script("document.body.scrollTop -= 260");
        Pump(TimeSpan.FromMilliseconds(200));
        Snap(scene, $"pages-ecrire-coupe-{width}-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");
        setup.OpenGoToCommand.Execute(null);
        UiThread.Until(() => scene.SheetPage.GoToPopup.IsOpen);
        Assert.AreEqual("3", setup.GoToText);
        if (!narrow)
        {
            ((FrameworkElement)scene.SheetPage.GoToPopup.Child).Capture($"pages-aller-a-la-page-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");
        }
        setup.GoToText = "2";
        setup.GoToCommand.Execute(null);
        UiThread.Until(() => setup.CurrentPage == 2, TimeSpan.FromSeconds(10));

        // En lecture, la même coupe : les paragraphes se coupent entre deux lignes, et la page se dit pareil.
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => !scene.Page.IsWriting);
        var reading = scene.SheetPage.SheetText;
        UiThread.Until(() => reading.PageCount >= 3 && reading.SplitParagraphs > 0, TimeSpan.FromSeconds(30));
        UiThread.Until(() => setup.Pages == reading.PageCount && setup.HasPagePosition);
        Assert.IsTrue(reading.GoToPage(3));
        UiThread.Until(() => setup.CurrentPage == 3);
        TestShell.Flush();
        scene.SheetPage.Capture($"pages-lire-{width}-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");

        // « Sans fin » : pas de numéro, et les paragraphes coupés se rejoignent.
        setup.SetFormatCommand.Execute("Endless");
        UiThread.Until(() => reading.SplitParagraphs == 0);
        Assert.IsFalse(setup.HasPagePosition);
    }
}
