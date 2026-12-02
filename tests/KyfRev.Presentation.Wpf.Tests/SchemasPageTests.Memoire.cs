using KyfRev.DesignSystem.Tokens;
using KyfRev.Domain.Reviews;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// La planche 34C dans l'éditeur des schémas : refaire un schéma de mémoire dans une copie jamais enregistrée, la comparer au
/// modèle, et l'issue qui revient à la fiche en révision.
/// </summary>
public sealed partial class SchemasPageTests
{
    /// <summary>Le détail du seul schéma de la scène, puis « Plus » › « Refaire ce schéma de mémoire… ».</summary>
    private static void OpenMemory(IslandScene scene)
    {
        scene.WaitFor("document.querySelector('li.carte button.apercu') !== null");
        scene.Script("document.querySelector('li.carte button.apercu').click()");
        scene.WaitFor("document.querySelector('figure.grand-apercu') !== null");
        UiThread.Until(() =>
        {
            if (scene.Script("document.querySelector('dialog.dialogue-memoire[open]') !== null") == "true")
            {
                return true;
            }
            if (scene.Script("document.querySelector('.menu[role=menu]') !== null") != "true")
            {
                scene.Script("[...document.querySelectorAll('button')].find((b) => b.textContent.trim() === 'Plus').click()");
            }
            scene.Script("[...document.querySelectorAll('.menu[role=menu] button')].find((b) => b.textContent.trim() === 'Refaire ce schéma de mémoire…' && !b.disabled)?.click()");
            TestShell.Flush();
            return scene.Script("document.querySelector('dialog.dialogue-memoire[open]') !== null") == "true";
        }, TimeSpan.FromSeconds(30));
    }

    /// <summary>Le mode simplifié, par « ⋯ » de l'en-tête : le plateau et l'outil Câble.</summary>
    private static void Simplified(IslandScene scene)
    {
        scene.Script("document.querySelector('.plus-memoire button').click()");
        scene.WaitFor("document.querySelector('.plus-memoire .menu') !== null");
        scene.Script("[...document.querySelectorAll('.plus-memoire .menu button')].find((b) => b.textContent.trim() === 'Mode simplifié').click()");
        scene.WaitFor("document.querySelector('nav.outils button[data-outil=\"cable\"]') !== null");
    }

    /// <summary>Un câble tiré au clavier avec l'outil Câble : un équipement, puis l'autre.</summary>
    private static void Cable(IslandScene scene, string from, string to)
    {
        var before = int.Parse(scene.Script("document.querySelectorAll('svg.canevas g.lien').length"), System.Globalization.CultureInfo.InvariantCulture);
        scene.Script("document.querySelector('nav.outils button[data-outil=\"cable\"]').click()");
        ChooseOnPlan(scene, from);
        ChooseOnPlan(scene, to);
        scene.WaitFor($"document.querySelectorAll('svg.canevas g.lien').length === {before + 1}");
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    [DataRow(ThemeKind.HighContrast)]
    public void Rebuilding_from_memory_compares_with_the_model_and_never_saves(ThemeKind theme)
    {
        using var scene = new IslandScene(LyceePanne, theme: theme);
        var suffix = theme switch { ThemeKind.Dark => "sombre", ThemeKind.HighContrast => "contraste", _ => "clair" };
        var original = scene.Schemas.Schemas().Value.Single();
        var before = scene.Schemas.Read(original.Id).Value;

        // Au départ : les équipements à leur place, câbles, VLAN et adresses à refaire.
        OpenMemory(scene);
        Assert.AreEqual("Reconstruire « Réseau du lycée » de mémoire", TextOf(scene, "document.querySelector('#titre-memoire').textContent"));
        Assert.AreEqual("equipements", TextOf(scene, "document.querySelector('dialog.dialogue-memoire input[name=depart-memoire]:checked').value"));
        Assert.AreEqual(3, Count(scene, "dialog.dialogue-memoire .cases input:checked"));
        Settle(scene);
        scene.Picture($"schemas-memoire-depart-{suffix}");
        // Rien à refaire : « Commencer » attend.
        scene.Script("document.querySelectorAll('dialog.dialogue-memoire .cases input').forEach((c) => c.click())");
        scene.WaitFor("document.querySelector('dialog.dialogue-memoire button[type=submit]').disabled === true && document.querySelector('dialog.dialogue-memoire .alerte') !== null");
        scene.Script("document.querySelector('dialog.dialogue-memoire .cases input').click()");
        scene.Script("document.querySelector('dialog.dialogue-memoire button[type=submit]').click()");

        // En cours : l'en-tête, la copie sans câbles, l'éditeur simplifié et son plateau ; pas d'onglets de pages ni de diagnostic.
        scene.WaitFor("document.querySelector('.entete.memoire') !== null && document.querySelector('svg.canevas [data-id=\"d_coeur\"]') !== null");
        Assert.AreEqual(0, Count(scene, "svg.canevas g.lien"));
        StringAssert.Contains(TextOf(scene, "document.querySelector('.entete.memoire').textContent"), "De mémoire", StringComparison.Ordinal);
        Assert.AreEqual("moins d'une minute", TextOf(scene, "document.querySelector('.entete.memoire .compte-exercice').textContent"));
        Assert.AreEqual(0, Count(scene, ".etat-diagnostic, .pages .onglet"));
        Simplified(scene);
        Cable(scene, "d_rt", "d_coeur");
        Cable(scene, "d_coeur", "d_sw1");
        Cable(scene, "d_sw1", "d_pc1");
        Cable(scene, "d_sw2", "d_pc2");
        scene.Script("document.querySelector('nav.outils button[data-outil=\"choisir\"]').click()");
        Settle(scene);
        scene.Picture($"schemas-memoire-encours-{suffix}");

        // Comparer : deux câbles manquent, en tirets orangés, numérotés sur le modèle et dans la liste.
        scene.Script("[...document.querySelectorAll('.entete.memoire button')].find((b) => b.textContent.trim() === 'Comparer').click()");
        scene.WaitFor("document.querySelector('.panneau-memoire') !== null");
        StringAssert.Contains(TextOf(scene, "document.querySelector('.entete.memoire').textContent"), "Comparé au modèle", StringComparison.Ordinal);
        Assert.AreEqual("2 écarts", TextOf(scene, "document.querySelector('.panneau-memoire .titre').textContent"));
        Assert.AreEqual(
            "Câble manquant : Cœur 1/0/2 ↔ SW-Étage2 1/25|Câble manquant : SW-Étage1 1/8 ↔ Wi-Fi Hall eth0",
            TextOf(scene, "[...document.querySelectorAll('.panneau-memoire .lien-ecart')].map((b) => b.textContent.trim()).join('|')"));
        Assert.AreEqual(2, Count(scene, "svg.canevas .lien.ecart-manquant"));
        Assert.AreEqual(2, Count(scene, "svg.canevas .repere.ecart"));
        Assert.AreEqual(0, Count(scene, "nav.outils, .plateau"));
        Assert.AreEqual("Refaire|Fermer", TextOf(scene, "[...document.querySelectorAll('.panneau-memoire .actions button')].map((b) => b.textContent.trim()).join('|')"), "hors d'une fiche en révision, rien ne s'écrit");
        Settle(scene);
        scene.Picture($"schemas-memoire-ecarts-{suffix}");

        // « Le mien », « Le modèle » : l'un ou l'autre, sans repères ; un écart de la liste ramène aux écarts.
        scene.Script("[...document.querySelectorAll('.vues-memoire button')].find((b) => b.textContent.trim() === 'Le mien').click()");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 4 && document.querySelectorAll('svg.canevas .repere').length === 0");
        scene.Script("[...document.querySelectorAll('.vues-memoire button')].find((b) => b.textContent.trim() === 'Le modèle').click()");
        scene.WaitFor("document.querySelectorAll('svg.canevas g.lien').length === 6 && document.querySelectorAll('svg.canevas .ecart-manquant').length === 0");
        scene.Script("document.querySelector('.panneau-memoire .lien-ecart').click()");
        scene.WaitFor("document.querySelectorAll('svg.canevas .repere.ecart').length === 2");

        // Étroit : la liste monte en tiroir sous le plan, rien ne déborde.
        Narrow(scene);
        scene.WaitFor("getComputedStyle(document.querySelector('.volet')).display !== 'none' && document.querySelector('.panneau-memoire') !== null");
        Assert.AreEqual("0", scene.Script("document.documentElement.scrollWidth - document.documentElement.clientWidth"));
        Settle(scene);
        scene.Picture($"schemas-memoire-etroit-{suffix}");

        // Refaire : une copie vide de nouveau ; puis Fermer.
        scene.Script("[...document.querySelectorAll('.panneau-memoire .actions button')].find((b) => b.textContent.trim() === 'Refaire').click()");
        scene.WaitFor("document.querySelector('.panneau-memoire') === null && document.querySelectorAll('svg.canevas g.lien').length === 0");
        scene.Script("document.querySelector('.plus-memoire button').click()");
        scene.WaitFor("document.querySelector('.plus-memoire .menu') !== null");
        scene.Script("[...document.querySelectorAll('.plus-memoire .menu button')].find((b) => b.textContent.trim() === 'Abandonner').click()");
        scene.WaitFor("document.querySelector('.entete.memoire') === null");

        // L'original n'a jamais été écrit.
        Assert.AreEqual(before, scene.Schemas.Read(original.Id).Value);
    }

    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void From_a_sheet_in_review_the_outcome_goes_back_to_its_revision(ThemeKind theme)
    {
        using var scene = new IslandScene(LyceePanne, theme: theme);
        var suffix = theme == ThemeKind.Dark ? "sombre" : "clair";
        var id = scene.Schemas.Schemas().Value.Single().Id;
        var page = (SchemasPageViewModel)scene.Page.DataContext;
        var outcomes = new List<ReviewRecall>();
        var backs = 0;
        page.OpenFrom(new SchemaOpening(id, FromMemory: true, InReview: true), () => backs++, outcomes.Add);
        scene.WaitFor("document.querySelector('dialog.dialogue-memoire[open]') !== null");
        scene.Script("document.querySelector('dialog.dialogue-memoire button[type=submit]').click()");
        scene.WaitFor("document.querySelector('.entete.memoire') !== null && document.querySelector('svg.canevas [data-id=\"d_coeur\"]') !== null");

        // Comparé sans rien refaire : bien des écarts, « J'avais oublié » proposé.
        scene.Script("[...document.querySelectorAll('.entete.memoire button')].find((b) => b.textContent.trim() === 'Comparer').click()");
        scene.WaitFor("document.querySelector('.panneau-memoire') !== null");
        StringAssert.Contains(TextOf(scene, "document.querySelector('.panneau-memoire .proposee').textContent"), "« J'avais oublié »", StringComparison.Ordinal);
        Assert.AreEqual("Refaire|Valider quand même|J'avais oublié", TextOf(scene, "[...document.querySelectorAll('.panneau-memoire .actions button')].map((b) => b.textContent.trim()).join('|')"));
        Assert.AreEqual("J'avais oublié", TextOf(scene, "document.querySelector('.panneau-memoire .actions .principal').textContent.trim()"));
        Settle(scene);
        scene.Picture($"schemas-memoire-issue-{suffix}");

        scene.Script("[...document.querySelectorAll('.panneau-memoire .actions button')].find((b) => b.textContent.trim() === \"J'avais oublié\").click()");
        UiThread.Until(() => backs == 1 && outcomes.Count == 1, TimeSpan.FromSeconds(20));
        Assert.AreEqual(ReviewRecall.Forgotten, outcomes.Single());
    }
}
