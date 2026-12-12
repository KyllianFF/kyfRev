using System.Globalization;
using System.IO;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

// Cartouche et légende (rangée 52E) : deux cases dans « Exporter… » et dans « Imprimer le schéma » ; « Établi par » vide au départ.
public sealed partial class SchemasPageTests
{
    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void An_exported_or_printed_sheet_carries_its_title_block_when_asked(ThemeKind theme)
    {
        using var scene = new IslandScene(SalleServeursEmmelee(), theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = OpenInAdvancedMode(scene);
        // Le nom gardé sur le poste vit dans le stockage de la vue, que les essais partagent : il repart de vide.
        scene.Script("localStorage.removeItem('kyfrev.schemas.etabli-par')");
        var before = scene.Schemas.Read(id).Value.Text;
        var model = (SchemasPageViewModel)scene.Page.DataContext;
        var folder = scene.Outside("Feuilles");
        Directory.CreateDirectory(folder);
        const string box = "dialog[open] [data-feuille]";
        const string checks = "[...document.querySelectorAll('dialog[open] [data-feuille] input[type=checkbox]')].map((c) => c.checked).join('|')";
        void OpenExport()
        {
            scene.Script("document.querySelector('button.outil[title^=Exporter]').click()");
            scene.WaitFor("document.querySelector('dialog[open] input[type=radio]') !== null");
        }
        void Format(string value) =>
            scene.Script("[...document.querySelectorAll('dialog[open] input[type=radio]')].find((choix) => choix.value === '" + value + "').click()");
        string[] Svgs() => Directory.GetFiles(folder, "*.svg");

        // « Exporter… » : pour une image, la légende comme toujours, le cartouche à la demande ; rien pour un modèle.
        OpenExport();
        scene.WaitFor("document.querySelector('" + box + "') !== null");
        Assert.AreEqual("false|true", TextOf(scene, checks), "PNG : la légende seule");
        Assert.AreEqual(0, Count(scene, box + " input[type=text]"), "« Établi par » ne se montre qu'avec le cartouche");
        Format("json");
        scene.WaitFor("document.querySelector('" + box + "') === null");
        Format("svg");
        scene.WaitFor("document.querySelector('" + box + "') !== null");
        scene.Script("document.querySelector('" + box + " input[type=checkbox]').click()");
        scene.WaitFor("document.querySelector('" + box + " input[type=text]') !== null");
        Assert.AreEqual(string.Empty, TextOf(scene, "document.querySelector('" + box + " input[type=text]').value"), "vide au départ : aucun nom n'est écrit sans son auteur");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-cartouche-export-{suffix}");

        // Sans nom saisi : le cartouche sort avec un tiret, et la date du jour.
        scene.Picker.Answers.Enqueue(folder);
        scene.Script("document.querySelector('dialog[aria-labelledby=titre-export] form').requestSubmit()");
        UiThread.Until(() => Svgs().Length == 1, TimeSpan.FromSeconds(30));
        var first = File.ReadAllText(Svgs().Single());
        StringAssert.Contains(first, "data-cartouche", StringComparison.Ordinal);
        StringAssert.Contains(first, ">Salle serveurs<", StringComparison.Ordinal);
        StringAssert.Contains(first, ">Schéma réseau · vue physique<", StringComparison.Ordinal);
        StringAssert.Contains(first, ">Page 1 · 1 / 1<", StringComparison.Ordinal);
        StringAssert.Contains(first, ">" + DateTime.Now.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) + "<", StringComparison.Ordinal);
        StringAssert.Contains(first, ">ÉTABLI PAR<", StringComparison.Ordinal);
        Assert.IsFalse(first.Contains("Service réseau", StringComparison.Ordinal));

        // Un nom saisi sort dans le cartouche, et se retrouve à l'export suivant ; les cases, elles, repartent de leur défaut.
        OpenExport();
        Format("svg");
        scene.Script("document.querySelector('" + box + " input[type=checkbox]').click()");
        scene.WaitFor("document.querySelector('" + box + " input[type=text]') !== null");
        scene.Script("(() => { const champ = document.querySelector('" + box + " input[type=text]'); champ.value = 'Service réseau'; champ.dispatchEvent(new Event('input', { bubbles: true })); })()");
        scene.Picker.Answers.Enqueue(folder);
        scene.Script("document.querySelector('dialog[aria-labelledby=titre-export] form').requestSubmit()");
        UiThread.Until(() => Svgs().Length == 2, TimeSpan.FromSeconds(30));
        Assert.IsTrue(Svgs().Any(file => File.ReadAllText(file).Contains(">Service réseau<", StringComparison.Ordinal)));

        // Ni cartouche ni légende : l'image est le plan seul, plus courte.
        OpenExport();
        Format("svg");
        Assert.AreEqual("false|true", TextOf(scene, checks));
        scene.Script("document.querySelectorAll('" + box + " input[type=checkbox]')[1].click()");
        scene.Picker.Answers.Enqueue(folder);
        scene.Script("document.querySelector('dialog[aria-labelledby=titre-export] form').requestSubmit()");
        UiThread.Until(() => Svgs().Length == 3, TimeSpan.FromSeconds(30));
        var bare = Svgs().Select(File.ReadAllText).Single(text => !text.Contains("data-cartouche", StringComparison.Ordinal));
        Assert.IsLessThan(first.Length, bare.Length);

        // « Imprimer… » : la boîte d'abord, cartouche et légende cochés, le nom gardé ; « Annuler » n'ouvre rien.
        scene.Script("document.querySelector('button.outil[title^=Imprimer]').click()");
        scene.WaitFor("document.querySelector('dialog[data-impression][open]') !== null");
        Assert.AreEqual("true|true", TextOf(scene, checks));
        Assert.AreEqual("Service réseau", TextOf(scene, "document.querySelector('" + box + " input[type=text]').value"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-cartouche-impression-{suffix}");
        ClickIn(scene, "dialog[data-impression]", "Annuler");
        scene.WaitFor("document.querySelector('dialog[data-impression]') === null");
        Assert.IsFalse(model.Print.IsOpen);

        // En fenêtre étroite, la boîte d'export tient dans la largeur. (Avant la fenêtre « Imprimer » : une capture demandée
        // juste après elle n'aboutit pas toujours.)
        OpenExport();
        Format("svg");
        scene.Script("document.querySelector('" + box + " input[type=checkbox]').click()");
        scene.WaitFor("document.querySelector('" + box + " input[type=text]') !== null");
        Narrow(scene);
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"), "pas de défilement horizontal");
        Assert.AreEqual("true", scene.Script("document.querySelector('dialog[aria-labelledby=titre-export]').getBoundingClientRect().right <= document.documentElement.clientWidth && document.querySelector('dialog[aria-labelledby=titre-export]').scrollWidth <= document.querySelector('dialog[aria-labelledby=titre-export]').clientWidth"));
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-cartouche-export-etroit-{suffix}");
        ClickIn(scene, "dialog[aria-labelledby=titre-export]", "Annuler");
        scene.WaitFor("document.querySelector('dialog[aria-labelledby=titre-export]') === null");
        Wide(scene);

        // « Continuer… » : la fenêtre « Imprimer » de l'application, sur la feuille avec son cartouche, plus haute que sans.
        scene.Script("document.querySelector('button.outil[title^=Imprimer]').click()");
        ContinuePrint(scene);
        UiThread.Until(() => model.Print.IsOpen, TimeSpan.FromSeconds(30));
        var with = (double)model.Print.Picture!.PixelHeight / model.Print.Picture.PixelWidth;
        model.Print.Close();
        UiThread.Until(() => !scene.Page.Island!.IsCovered, TimeSpan.FromSeconds(10));
        scene.Script("document.querySelector('button.outil[title^=Imprimer]').click()");
        scene.WaitFor("document.querySelector('dialog[data-impression][open]') !== null");
        scene.Script("document.querySelectorAll('" + box + " input[type=checkbox]').forEach((c) => c.click())");
        ContinuePrint(scene);
        UiThread.Until(() => model.Print.IsOpen, TimeSpan.FromSeconds(30));
        Assert.IsLessThan(with, (double)model.Print.Picture!.PixelHeight / model.Print.Picture.PixelWidth, "sans cartouche ni légende, la feuille est le plan seul");
        model.Print.Close();
        UiThread.Until(() => !scene.Page.Island!.IsCovered, TimeSpan.FromSeconds(10));
        scene.Script("localStorage.removeItem('kyfrev.schemas.etabli-par')");
        Assert.AreEqual(before, scene.Schemas.Read(id).Value.Text, "ni l'export ni l'impression n'écrivent dans le schéma");
    }
}
