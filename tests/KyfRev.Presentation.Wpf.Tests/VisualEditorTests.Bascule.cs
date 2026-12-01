using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Reading;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>La bascule entre la lecture et l'écriture, avec le vrai moteur : la fiche reste au même endroit, dans les deux sens.</summary>
public sealed partial class VisualEditorTests
{
    [EngineTest]
    public void A_long_sheet_stays_at_the_same_place_from_reading_to_writing_at_1280_in_light() => StaysInPlace(1280, ThemeKind.Light);

    [EngineTest]
    public void A_long_sheet_stays_at_the_same_place_from_reading_to_writing_at_470_in_dark() => StaysInPlace(470, ThemeKind.Dark);

    /// <summary>
    /// Lire, défilée au milieu, puis Écrire : l'éditeur s'ouvre sur le même bloc, au même haut. Défilé ailleurs dans
    /// l'éditeur, puis Lire : la lecture s'ouvre là, même relue parce que le texte a changé.
    /// </summary>
    private static void StaysInPlace(double width, ThemeKind theme)
    {
        using var scene = new Scene(SheetAnchorTests.LongBody, width, theme);
        var page = scene.SheetPage;
        UiThread.Until(() => scene.Visual!.HasShownText, TimeSpan.FromMinutes(2));
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => !scene.Page.IsWriting && !page.IsCovered);
        TestShell.Flush();

        // En lecture, au milieu de la fiche.
        var scroller = (ScrollViewer)page.SheetText.Template.FindName("PART_ContentHost", page.SheetText);
        scroller.ScrollToVerticalOffset(1500);
        page.UpdateLayout();
        TestShell.Flush();
        var reading = page.ReadingAnchor();
        Assert.IsNotNull(reading);

        // Écrire : l'éditeur se montre avec ce bloc au même haut de la zone du texte.
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => scene.Page.IsWriting && scene.Visual is { HasShownText: true }, TimeSpan.FromMinutes(2));
        var visual = scene.Visual!;
        Assert.IsFalse(visual.GaveUpWaiting, "l'éditeur s'est montré à sa place, sans attendre sa patience");
        Painted(visual, $"bascule-ecrire-{width}-{theme}");
        Assert.AreEqual(reading.Offset, EditorTopOf(scene, reading.Key), 3, "le bloc du haut de la lecture est au même haut dans l'éditeur");

        // Ailleurs dans l'éditeur, une modification, puis Lire : relue, la lecture se met là.
        scene.Type(" Fin.");
        // Seul le corps défile : la racine n'a pas de barre, et le texte inséré ne la déplace pas (avant, la page avait deux
        // barres de défilement, et cet essai devait la remettre à zéro).
        Assert.AreEqual("\"hidden\"", scene.Script("getComputedStyle(document.documentElement).overflowY"));
        UiThread.Until(() => scene.Script("document.documentElement.scrollTop") == "0");
        // Un tour de molette rend la fiche à l'utilisateur : l'éditeur ne la tient plus à la place de la lecture.
        scene.Script("(() => { document.dispatchEvent(new WheelEvent('wheel')); const bloc = [...document.querySelectorAll('.ProseMirror p')].find((p) => p.textContent.startsWith('Paragraphe 26 ')); document.body.scrollTop += bloc.getBoundingClientRect().top - innerHeight / 3; })()");
        Pump(TimeSpan.FromMilliseconds(100));
        var leaving = EditorAnchor(scene);
        // Le moteur donne l'image de son texte, que le retour pose sur la fiche.
        var shot = visual.CaptureAsync();
        UiThread.Until(() => shot.IsCompleted);
        Assert.IsNotNull(shot.Result, "l'image du texte mis en forme");
        Assert.IsGreaterThan(100, shot.Result.PixelWidth);
        StringAssert.StartsWith(leaving.Key, "paragraphe26", StringComparison.Ordinal);
        scene.Page.ToggleWritingCommand.Execute(null);
        UiThread.Until(() => !scene.Page.IsWriting);
        Assert.IsTrue(page.IsCovered, "l'image de l'éditeur reste, le temps que la lecture se mette en place");
        Assert.IsInstanceOfType<BitmapSource>(page.ModeCover.Source);
        Save((BitmapSource)page.ModeCover.Source, $"bascule-retour-image-{width}-{theme}");
        UiThread.Until(() => !page.IsCovered && !scene.Page.IsLoading);
        Assert.Contains("Fin.", scene.OnDisk);
        page.UpdateLayout();
        var top = page.SheetText.TopOfAnchor(leaving);
        Assert.IsNotNull(top);
        var back = page.SheetText.TranslatePoint(new Point(0, top.Value), page.SheetArea).Y - page.SheetArea.RowDefinitions[1].Offset;
        Assert.AreEqual(leaving.Offset, back, 3, "la lecture a le bloc de l'éditeur au même haut");
        Capture(page, $"bascule-retour-lecture-{width}-{theme}");
    }

    /// <summary>L'ancre de l'éditeur, son haut ramené à la zone du texte de la fiche, comme la page le fait au retour.</summary>
    private static SheetAnchor EditorAnchor(Scene scene)
    {
        var asked = scene.SheetPage.EditorView.AnchorAsync();
        UiThread.Until(() => asked.IsCompleted);
        var anchor = asked.Result;
        Assert.IsNotNull(anchor, "la page de l'éditeur donne son ancre");
        return anchor.At(InTextRow(scene, anchor.Offset));
    }

    /// <summary>
    /// Le haut, dans l'éditeur, du premier bloc de cette clé (mesuré comme la page le mesure : le haut de la boîte de sa
    /// première ligne), ramené à la zone du texte de la fiche.
    /// </summary>
    private static double EditorTopOf(Scene scene, string key)
    {
        var top = scene.Script($$"""
            (() => {
              const cle = (texte) => texte.normalize('NFD').replace(/[A-Z]/g, (lettre) => lettre.toLowerCase()).replace(/[^a-z0-9]/g, '').slice(0, 40);
              const bloc = [...document.querySelectorAll('.ProseMirror p, .ProseMirror h1, .ProseMirror h2, .ProseMirror pre')].find((element) => cle(element.textContent) === {{JsonSerializer.Serialize(key)}});
              const plage = document.createRange();
              plage.selectNodeContents(bloc);
              const lettres = plage.getClientRects()[0];
              const ligne = parseFloat(getComputedStyle(bloc).lineHeight);
              return ligne > lettres.height ? lettres.top - (ligne - lettres.height) / 2 : lettres.top;
            })()
            """);
        return InTextRow(scene, double.Parse(top, CultureInfo.InvariantCulture));
    }

    /// <summary>Un haut en pixels de la page de l'éditeur, ramené à la zone du texte de la fiche.</summary>
    private static double InTextRow(Scene scene, double offset)
    {
        var page = scene.SheetPage;
        var visual = scene.Visual!;
        var source = PresentationSource.FromVisual(page)!;
        var scale = page.TransformToAncestor(source.RootVisual).TransformBounds(new Rect(0, 0, 1, 1)).Height;
        var top = visual.TranslatePoint(default, page.SheetArea).Y - page.SheetArea.RowDefinitions[1].Offset;
        return top + (offset * visual.ZoomFactor / scale);
    }

    /// <summary>L'image de la partie WPF de la page (l'éditeur parti, son image comprise), dans le dossier des captures s'il est donné.</summary>
    private static void Capture(FrameworkElement page, string name)
    {
        var picture = new RenderTargetBitmap((int)page.ActualWidth, (int)page.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(page);
        Save(picture, name);
    }

    /// <summary>Une image, dans le dossier des captures s'il est donné.</summary>
    private static void Save(BitmapSource picture, string name)
    {
        if (Environment.GetEnvironmentVariable("KYFREV_CAPTURES") is not { Length: > 0 } folder || !Directory.Exists(folder))
        {
            return;
        }
        var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
        using var file = File.Create(Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{name}.png")));
        png.Save(file);
    }
}
