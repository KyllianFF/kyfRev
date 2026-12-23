using System.Collections;
using System.Globalization;
using System.Resources;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, lot 2 : les textes d'un départ, validés le 19 décembre (G1, H1, J1). Les titres, « Revenir à… » et les refus restent
/// ceux de la fermeture ; ce qui parlait de fermer dit où l'on va, et le bouton écarté continue. Les noms sont inventés.
/// </summary>
[TestClass]
public sealed class ClosingDepartureTextTests
{
    private const string Ospf = "Routage OSPF";
    private static readonly Departure ToNotebook = new("Carnet");
    private static readonly Departure Nowhere = new(null);

    /// <summary>Le nom tel qu'il est isolé dans une phrase (U+2068, U+2069).</summary>
    private static string Named(string name) => (char)0x2068 + name + (char)0x2069;

    private static ClosingMessage Of(UnsavedKind kind, string name, UnsavedCause cause, Departure departure, string? reason = null) =>
        ClosingText.Of(new Unsaved(kind, name, cause, reason), departure);

    /// <summary>Tous les textes de la fermeture, par clé.</summary>
    private static Dictionary<string, string> Texts()
    {
        var resources = new ResourceManager("KyfRev.Presentation.Wpf.Resources.ClosingText", typeof(ClosingText).Assembly);
        var set = resources.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: true)!;
        return set.Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!);
    }

    [TestMethod]
    public void Every_text_that_speaks_of_closing_has_a_departure_variant_that_never_does()
    {
        var texts = Texts();
        // La mise à jour, l'arrêt de Windows : la fermeture seule en parle.
        string[] closingOnly = ["UpdateKept", "SessionBlocked"];
        var missing = texts.Where(text => text.Value.Contains("ferm", StringComparison.OrdinalIgnoreCase) && !text.Key.EndsWith("View", StringComparison.Ordinal)
            && !closingOnly.Contains(text.Key) && !texts.ContainsKey(text.Key + "View")).Select(text => text.Key).ToList();
        Assert.IsEmpty(missing, string.Join(", ", missing));
        var speaking = texts.Where(text => text.Key.EndsWith("View", StringComparison.Ordinal) && text.Value.Contains("ferm", StringComparison.OrdinalIgnoreCase)).Select(text => text.Key).ToList();
        Assert.IsEmpty(speaking, string.Join(", ", speaking));
        Assert.IsFalse(texts["Opens"].Contains("ferm", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void The_pill_says_the_sheet_is_saved_before_leaving_it()
    {
        Assert.AreEqual("Enregistrement avant de quitter la fiche…", ClosingText.WaitingView);
    }

    [TestMethod]
    public void A_held_sheet_names_the_destination_or_says_it_leaves_the_sheet()
    {
        Assert.AreEqual(
            new ClosingMessage("Votre texte n'est pas enregistré", $"Un autre programme utilise la fiche « {Named(Ospf)} », peut-être la synchronisation ou l'antivirus. kyfRev réessaie, et ouvrira « {Named("Carnet")} » dès que ce sera fait.", "Revenir à la fiche", "Continuer sans enregistrer"),
            Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Held, ToNotebook));
        Assert.AreEqual(
            "Un autre programme, peut-être la synchronisation ou l'antivirus, utilise la fiche. kyfRev réessaie, et quittera la fiche dès que ce sera fait.",
            Of(UnsavedKind.Sheet, string.Empty, UnsavedCause.Held, Nowhere).Text);
        Assert.AreEqual(
            $"Un autre programme utilise le fichier « {Named("notes.md")} », peut-être la synchronisation ou l'antivirus. kyfRev réessaie, et quittera le fichier dès que ce sera fait.",
            Of(UnsavedKind.OutsideFile, "notes.md", UnsavedCause.Held, Nowhere).Text);
    }

    [TestMethod]
    public void Each_cause_of_the_table_reads_as_validated()
    {
        Assert.AreEqual($"Il n'y a plus de place sur le disque du coffre. Libérez-en : kyfRev enregistrera « {Named(Ospf)} », puis ouvrira « {Named("Carnet")} ».", Of(UnsavedKind.Sheet, Ospf, UnsavedCause.DiskFull, ToNotebook).Text);
        Assert.AreEqual($"Le dossier du coffre est introuvable. S'il est sur un disque débranché, rebranchez-le : kyfRev enregistrera « {Named(Ospf)} », puis ouvrira « {Named("Carnet")} ».", Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Unreachable, ToNotebook).Text);
        var busy = Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Busy, ToNotebook);
        Assert.AreEqual("Votre texte n'est pas encore enregistré", busy.Title);
        Assert.AreEqual($"kyfRev termine une autre opération sur le coffre, et ouvrira « {Named("Carnet")} » ensuite.", busy.Text);
        Assert.AreEqual(new ClosingMessage("Votre texte n'est pas enregistré", $"« {Named(Ospf)} » n'a pas pu être enregistrée. Accès refusé.", "Revenir à la fiche", "Continuer sans enregistrer"), Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused, ToNotebook, "Accès refusé."));
        Assert.AreEqual(new ClosingMessage($"Deux versions de « {Named(Ospf)} »", "Cette fiche a été modifiée hors de kyfRev. Choisissez la version à garder, ou continuez : la vôtre ira dans l'historique.", "Choisir la version", "Continuer"), Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Conflict, ToNotebook));
        Assert.AreEqual(new ClosingMessage("L'éditeur ne répond plus", $"kyfRev a enregistré ce qu'il avait reçu de « {Named(Ospf)} ». Les tout derniers mots peuvent manquer : revenez les noter avant de continuer.", "Revenir à la fiche", "Continuer quand même"), Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Silent, ToNotebook));
        Assert.AreEqual(new ClosingMessage("Cette définition n'est pas finie", "Il manque le terme ou l'explication.", "Revenir à la définition", "Continuer sans la garder"), Of(UnsavedKind.Definition, "Aire", UnsavedCause.Incomplete, ToNotebook));
        Assert.AreEqual(new ClosingMessage("Deux versions du fichier", "Ce fichier a été modifié hors de kyfRev. Choisissez la version à garder avant de continuer.", "Revenir au fichier", "Continuer sans ma version"), Of(UnsavedKind.OutsideFile, string.Empty, UnsavedCause.Conflict, Nowhere));
        Assert.AreEqual(new ClosingMessage("Votre commentaire n'est pas enregistré", $"Un autre programme utilise la fiche « {Named(Ospf)} », peut-être la synchronisation ou l'antivirus. kyfRev réessaie, et ouvrira « {Named("Carnet")} » dès que ce sera fait.", "Revenir au commentaire", "Continuer sans enregistrer"), Of(UnsavedKind.Comment, Ospf, UnsavedCause.Held, ToNotebook));
    }

    /// <summary>Changer de coffre (V1) : un schéma, une définition ou une citation en attente disent quel coffre s'ouvrira.</summary>
    [TestMethod]
    public void Changing_vaults_names_the_other_vault_for_every_kind_of_draft()
    {
        var vault = new Departure("Réseaux");
        var tail = $", peut-être la synchronisation ou l'antivirus. kyfRev réessaie, et ouvrira « {Named("Réseaux")} » dès que ce sera fait.";
        Assert.AreEqual($"Un autre programme utilise le schéma « {Named("Site")} »{tail}", Of(UnsavedKind.Schema, "Site", UnsavedCause.Held, vault).Text);
        Assert.AreEqual($"Un autre programme utilise la définition « {Named("Aire")} »{tail}", Of(UnsavedKind.Definition, "Aire", UnsavedCause.Held, vault).Text);
        Assert.AreEqual(new ClosingMessage("Votre texte n'est pas enregistré", $"Un autre programme utilise la citation « {Named("Rien ne se perd")} »{tail}", "Revenir à la citation", "Continuer sans enregistrer"), Of(UnsavedKind.Quote, "Rien ne se perd", UnsavedCause.Held, vault));
        Assert.AreEqual($"Un autre programme, peut-être la synchronisation ou l'antivirus, utilise la citation. kyfRev réessaie, et ouvrira « {Named("Réseaux")} » dès que ce sera fait.", Of(UnsavedKind.Quote, string.Empty, UnsavedCause.Held, vault).Text);
        Assert.AreEqual("Continuer sans la garder", Of(UnsavedKind.Quote, string.Empty, UnsavedCause.Incomplete, vault).Close);
        Assert.AreEqual("Ce schéma a été modifié hors de kyfRev. Choisissez la version à garder avant de continuer.", Of(UnsavedKind.Schema, "Site", UnsavedCause.Conflict, vault).Text);
        Assert.AreEqual("Cette définition a été modifiée hors de kyfRev. Choisissez la version à garder avant de continuer.", Of(UnsavedKind.Definition, "Aire", UnsavedCause.Conflict, vault).Text);
    }

    [TestMethod]
    public void Several_items_waiting_name_the_destination_too()
    {
        var two = ClosingText.OfSeveral([new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held), new Unsaved(UnsavedKind.Comment, Ospf, UnsavedCause.Held)], ToNotebook);
        Assert.AreEqual(new ClosingMessage("2 éléments ne sont pas enregistrés", $"« {Named(Ospf)} » et un autre élément attendent encore. kyfRev réessaie, et ouvrira « {Named("Carnet")} » dès que ce sera fait.", "Revenir à la fiche", "Continuer sans enregistrer"), two);
        var full = ClosingText.OfSeveral([new Unsaved(UnsavedKind.Sheet, string.Empty, UnsavedCause.DiskFull), new Unsaved(UnsavedKind.Comment, string.Empty, UnsavedCause.Held), new Unsaved(UnsavedKind.Comment, string.Empty, UnsavedCause.Held)], Nowhere);
        Assert.AreEqual("Il n'y a plus de place sur le disque du coffre. Libérez-en : kyfRev les enregistrera, puis quittera la fiche.", full.Text);
        var refused = ClosingText.OfSeveral([new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused), new Unsaved(UnsavedKind.Comment, Ospf, UnsavedCause.Held)], ToNotebook);
        Assert.AreEqual("Continuer sans enregistrer", refused.Close, "un seul élément, celui qui demande un choix");
    }

    [TestMethod]
    public void A_long_destination_is_cut_at_the_end_of_a_word()
    {
        var destination = string.Join(' ', Enumerable.Repeat("Interconnexion", 12));
        var text = Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Held, new Departure(destination)).Text;
        var opened = text[(text.IndexOf("ouvrira « ", StringComparison.Ordinal) + "ouvrira « ".Length)..text.IndexOf(" » dès", StringComparison.Ordinal)];
        Assert.IsLessThanOrEqualTo(ClosingText.DestinationLongest + 3, opened.Length, opened);
        Assert.EndsWith("Interconnexion…" + (char)0x2069, opened);
    }
}
