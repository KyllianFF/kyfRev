using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Xml.Linq;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La planche 45E dans la fenêtre d'export : sous « draw.io », un bouton exporte la bibliothèque d'icônes de kyfRev
/// (« Icônes kyfRev.xml », tout le catalogue) sans fermer la fenêtre, et dit dessous le fichier écrit. En clair et en
/// sombre, de 470 pixels à la très grande largeur.
/// </summary>
public sealed partial class SchemasPageTests
{
    private const string LibraryButton = "document.querySelector('dialog[open] .bibliotheque button')";

    private const string LibraryStatus = "document.querySelector('dialog[open] .bibliotheque [role=status]')";

    [EngineTest]
    [DataRow(ThemeKind.Light, 1280d)]
    [DataRow(ThemeKind.Dark, 1280d)]
    [DataRow(ThemeKind.Dark, 470d)]
    [DataRow(ThemeKind.Light, 2400d)]
    public void The_icon_library_for_draw_io_is_exported_from_the_export_dialog_which_stays_open(ThemeKind theme, double width)
    {
        using var scene = new IslandScene(Text, theme: theme);
        scene.WaitFor("document.querySelector('li.carte') !== null");
        var suffix = $"{(theme == ThemeKind.Dark ? "sombre" : "clair")}-{width.ToString(CultureInfo.InvariantCulture)}";
        if (width < 600)
        {
            Narrow(scene);
        }
        else if (width > 2000)
        {
            Wide(scene);
        }
        const string fits = "(() => { const d = document.querySelector('dialog[open]'); const r = d.getBoundingClientRect(); return r.left >= 0 && r.right <= innerWidth && r.bottom <= innerHeight && d.scrollWidth <= d.clientWidth; })()";

        // « Exporter… » : sous PNG, rien de plus ; sous draw.io, les deux puces puis le bouton de la bibliothèque.
        RightClickUntilMenu(scene, "li.carte", 60, 60);
        scene.Script("[...document.querySelectorAll('.menu [role=menuitem]')].find((entree) => entree.textContent.includes('Exporter')).click()");
        scene.WaitFor("document.querySelector('dialog[open] input[value=drawio]') !== null");
        Assert.AreEqual(0, Count(scene, "dialog[open] .bibliotheque"), "Le bouton ne paraît que sous « draw.io ».");
        scene.Script("document.querySelector('dialog[open] input[value=drawio]').click()");
        scene.WaitFor($"{LibraryButton} !== null");
        Assert.AreEqual("Exporter la bibliothèque d'icônes (.xml)…", TextOf(scene, $"{LibraryButton}.textContent.trim()"));
        Assert.AreEqual("button", TextOf(scene, $"{LibraryButton}.type"), "Le bouton n'envoie pas le formulaire : la fenêtre reste ouverte.");
        Assert.AreEqual("true", scene.Script($"{LibraryButton}.querySelector('svg[aria-hidden=true]') !== null"));
        Assert.AreEqual(string.Empty, TextOf(scene, $"{LibraryStatus}.textContent.trim()"));
        Assert.AreEqual("true", scene.Script("(() => { const p = document.querySelector('dialog[open] .icones').getBoundingClientRect(); const b = document.querySelector('dialog[open] .bibliotheque button').getBoundingClientRect(); return b.top >= p.bottom && Math.abs(b.left - document.querySelector('dialog[open] .puce').getBoundingClientRect().left) < 1; })()"), "Le bouton est sous les puces, au même retrait.");
        Assert.AreEqual("true", scene.Script(fits), "la fenêtre d'export tient dans la vue");
        Settle(scene);
        scene.Picture($"schemas-bibliotheque-drawio-avant-{suffix}");

        // Le choix du dossier annulé : rien n'est écrit, rien n'est dit, la fenêtre reste là.
        scene.Picker.Answers.Enqueue(null);
        scene.Script($"{LibraryButton}.click()");
        UiThread.Until(() => scene.Picker.Titles.Contains("Dossier où enregistrer la bibliothèque d'icônes pour draw.io"), TimeSpan.FromSeconds(30));
        scene.WaitFor($"{LibraryButton}.disabled === false");
        Assert.AreEqual(string.Empty, TextOf(scene, $"{LibraryStatus}.textContent.trim()"));

        // Un dossier choisi : « Icônes kyfRev.xml » y est écrit, et la ligne dessous le dit, chemin raccourci.
        var folder = scene.Outside("Exports");
        Directory.CreateDirectory(folder);
        scene.Picker.Answers.Enqueue(folder);
        scene.Script($"{LibraryButton}.click()");
        var library = Path.Combine(folder, "Icônes kyfRev.xml");
        UiThread.Until(() => File.Exists(library), TimeSpan.FromSeconds(30));
        scene.WaitFor("document.querySelector('dialog[open] .bibliotheque .faite') !== null");
        Assert.AreEqual($"Bibliothèque enregistrée : Exports\\Icônes kyfRev.xml", TextOf(scene, $"{LibraryStatus}.textContent.trim()"));
        Assert.AreEqual(library, TextOf(scene, "document.querySelector('dialog[open] .bibliotheque .faite').title"), "Le chemin entier reste au survol.");
        Assert.AreEqual("true", scene.Script("(() => { const s = document.createElement('span'); s.style.color = 'var(--principale)'; document.body.append(s); const attendu = getComputedStyle(s).color; s.remove(); return getComputedStyle(document.querySelector('dialog[open] .bibliotheque .faite')).color === attendu; })()"), "La ligne prend la couleur d'accent du thème.");
        Assert.AreEqual("true", scene.Script("document.querySelector('dialog[open]') !== null && document.querySelector('dialog[open] input[value=drawio]').checked"), "La fenêtre reste ouverte, sur draw.io.");
        Assert.AreEqual("true", scene.Script(fits), "la fenêtre d'export tient encore dans la vue");
        Assert.AreEqual("true", scene.Script("(() => { const b = document.querySelector('dialog[open] .bibliotheque').getBoundingClientRect(); return b.right <= document.querySelector('dialog[open] fieldset').getBoundingClientRect().right + 0.5; })()"), "La ligne ne dépasse pas des choix.");
        Settle(scene);
        scene.Picture($"schemas-bibliotheque-drawio-apres-{suffix}");

        // Le fichier : un <mxlibrary> dont le texte est une liste JSON, une entrée par type du catalogue.
        var root = XDocument.Parse(File.ReadAllText(library)).Root!;
        Assert.AreEqual("mxlibrary", root.Name.LocalName);
        Assert.IsFalse(root.HasElements);
        using var entries = JsonDocument.Parse(root.Value);
        Assert.AreEqual(52, entries.RootElement.GetArrayLength(), "Tout le catalogue, même ce que le schéma n'utilise pas.");
        var types = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries.RootElement.EnumerateArray())
        {
            Assert.AreEqual(56, entry.GetProperty("w").GetInt32());
            Assert.AreEqual(56, entry.GetProperty("h").GetInt32());
            Assert.AreEqual("fixed", entry.GetProperty("aspect").GetString());
            Assert.IsFalse(string.IsNullOrWhiteSpace(entry.GetProperty("title").GetString()));
            var shape = XDocument.Parse(entry.GetProperty("xml").GetString()!).Root!;
            Assert.AreEqual("mxGraphModel", shape.Name.LocalName);
            var icon = shape.Descendants("object").Single();
            Assert.IsTrue(types.Add(icon.Attribute("type")!.Value), "Chaque type n'y est qu'une fois.");
            StringAssert.StartsWith(icon.Element("mxCell")!.Attribute("style")!.Value, "shape=image;image=data:image/svg+xml,", StringComparison.Ordinal);
            StringAssert.Contains(icon.Attribute("label")!.Value, entry.GetProperty("title").GetString()!.Replace("&", "&amp;", StringComparison.Ordinal), StringComparison.Ordinal);
        }
        CollectionAssert.Contains(types.ToList(), "switch");
        CollectionAssert.Contains(types.ToList(), "cloud");

        // Une deuxième fois : un autre fichier, le premier n'est pas écrasé.
        var first = File.ReadAllBytes(library);
        scene.Picker.Answers.Enqueue(folder);
        scene.Script($"{LibraryButton}.click()");
        UiThread.Until(() => Directory.GetFiles(folder, "*.xml").Length == 2, TimeSpan.FromSeconds(30));
        var second = Directory.GetFiles(folder, "*.xml").Single(file => file != library);
        scene.WaitFor($"document.querySelector('dialog[open] .bibliotheque .faite').title === {JsonSerializer.Serialize(second)}");
        CollectionAssert.AreEqual(first, File.ReadAllBytes(library));
        CollectionAssert.AreEqual(first, File.ReadAllBytes(second));

        // Un dossier qui n'existe plus : la ligne dit que rien n'a été enregistré, la fenêtre reste ouverte.
        scene.Picker.Answers.Enqueue(scene.Outside("Disparu"));
        scene.Script($"{LibraryButton}.click()");
        scene.WaitFor("document.querySelector('dialog[open] .bibliotheque .echec') !== null");
        StringAssert.StartsWith(TextOf(scene, $"{LibraryStatus}.textContent.trim()"), "Bibliothèque non enregistrée : ", StringComparison.Ordinal);
        Assert.AreEqual(0, Count(scene, "dialog[open] .bibliotheque .faite"));
        Assert.AreEqual("true", scene.Script(fits), "la fenêtre d'export tient avec la ligne d'erreur");

        // Un autre format : le bouton s'en va. « Annuler » : la fenêtre se ferme, aucun schéma n'a été exporté.
        scene.Script("document.querySelector('dialog[open] input[value=json]').click()");
        scene.WaitFor("document.querySelector('dialog[open] .bibliotheque') === null");
        scene.Script("[...document.querySelectorAll('dialog[open] button')].find((bouton) => bouton.textContent.trim() === 'Annuler').click()");
        scene.WaitFor("document.querySelector('dialog[open]') === null");
        Assert.HasCount(2, Directory.GetFiles(folder), "Seules les deux bibliothèques ont été écrites.");
    }
}
