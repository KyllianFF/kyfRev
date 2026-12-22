using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60 : les textes de la fermeture, tels que l'utilisateur les a validés (spécification du 17 décembre, textes du plan, et
/// phrases de repli validées le 18 décembre). « la fiche » devient « le schéma », « la définition » ou « le fichier » ; le nom est
/// isolé de la phrase qui le montre, et c'est celui de l'élément où « Revenir » ramène.
/// </summary>
[TestClass]
public sealed class ClosingTextTests
{
    private const string Ospf = "Routage OSPF";
    private const string Site = "Réseau du site";
    private const string Retry = "kyfRev réessaie, et se fermera dès que ce sera fait.";

    /// <summary>Le nom tel qu'il est isolé dans une phrase (U+2068, U+2069), écrit sans caractère invisible dans ce fichier.</summary>
    private static string Named(string name) => (char)0x2068 + name + (char)0x2069;

    private static ClosingMessage Of(UnsavedKind kind, string name, UnsavedCause cause, string? reason = null) => ClosingText.Of(new Unsaved(kind, name, cause, reason));

    private static ClosingMessage Several(params Unsaved[] items) => ClosingText.OfSeveral(items);

    [TestMethod]
    public void The_waiting_pill_and_the_update_notice_are_the_validated_ones()
    {
        Assert.AreEqual("Enregistrement avant de fermer…", ClosingText.Waiting);
        Assert.AreEqual("kyfRev est resté ouvert : un texte n'est pas enregistré. La mise à jour s'installera quand vous le fermerez.", ClosingText.UpdateKept);
    }

    [TestMethod]
    public void A_held_sheet_schema_file_or_definition_says_who_holds_it_and_that_kyfRev_tries_again()
    {
        var tail = ", peut-être la synchronisation ou l'antivirus. " + Retry;
        Assert.AreEqual(new ClosingMessage("Votre texte n'est pas enregistré", $"Un autre programme utilise la fiche « {Named(Ospf)} »{tail}", "Revenir à la fiche", "Fermer sans enregistrer"), Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        Assert.AreEqual(new ClosingMessage("Votre texte n'est pas enregistré", $"Un autre programme utilise le schéma « {Named(Site)} »{tail}", "Revenir au schéma", "Fermer sans enregistrer"), Of(UnsavedKind.Schema, Site, UnsavedCause.Held));
        Assert.AreEqual(new ClosingMessage("Votre texte n'est pas enregistré", $"Un autre programme utilise le fichier « {Named("notes.md")} »{tail}", "Revenir au fichier", "Fermer sans enregistrer"), Of(UnsavedKind.OutsideFile, "notes.md", UnsavedCause.Held));
        Assert.AreEqual(new ClosingMessage("Votre texte n'est pas enregistré", $"Un autre programme utilise la définition « {Named("Aire")} »{tail}", "Revenir à la définition", "Fermer sans enregistrer"), Of(UnsavedKind.Definition, "Aire", UnsavedCause.Held));
        Assert.AreEqual(new ClosingMessage("Votre commentaire n'est pas enregistré", $"Un autre programme utilise la fiche « {Named(Ospf)} »{tail}", "Revenir au commentaire", "Fermer sans enregistrer"), Of(UnsavedKind.Comment, Ospf, UnsavedCause.Held), "un commentaire : la raison de sa fiche");
    }

    [TestMethod]
    public void A_full_disk_or_a_lost_folder_names_the_vault_or_the_file()
    {
        Assert.AreEqual($"Il n'y a plus de place sur le disque du coffre. Libérez-en : kyfRev enregistrera « {Named(Ospf)} », puis se fermera.", Of(UnsavedKind.Sheet, Ospf, UnsavedCause.DiskFull).Text);
        Assert.AreEqual($"Le dossier du coffre est introuvable. S'il est sur un disque débranché, rebranchez-le : kyfRev enregistrera « {Named(Site)} », puis se fermera.", Of(UnsavedKind.Schema, Site, UnsavedCause.Unreachable).Text);
        Assert.AreEqual($"Il n'y a plus de place sur le disque de ce fichier. Libérez-en : kyfRev enregistrera « {Named("notes.md")} », puis se fermera.", Of(UnsavedKind.OutsideFile, "notes.md", UnsavedCause.DiskFull).Text);
        Assert.AreEqual($"Le dossier de ce fichier est introuvable. S'il est sur un disque débranché, rebranchez-le : kyfRev enregistrera « {Named("notes.md")} », puis se fermera.", Of(UnsavedKind.OutsideFile, "notes.md", UnsavedCause.Unreachable).Text);
        var full = Of(UnsavedKind.Sheet, Ospf, UnsavedCause.DiskFull);
        Assert.AreEqual(("Votre texte n'est pas enregistré", "Revenir à la fiche", "Fermer sans enregistrer"), (full.Title, full.Return, full.Close));
    }

    [TestMethod]
    public void Another_refusal_gives_kyfRev_s_sentence_never_for_a_schema()
    {
        Assert.AreEqual($"« {Named(Ospf)} » n'a pas pu être enregistrée. Ce coffre est ouvert en lecture seule.", Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused, "Ce coffre est ouvert en lecture seule.").Text);
        Assert.AreEqual($"« {Named(Ospf)} » n'a pas pu être enregistrée.", Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused).Text);
        Assert.AreEqual($"« {Named("Aire")} » n'a pas pu être enregistrée. Ce terme n'est écrit dans aucune fiche.", Of(UnsavedKind.Definition, "Aire", UnsavedCause.Refused, "Ce terme n'est écrit dans aucune fiche.").Text);
        Assert.AreEqual($"« {Named(Site)} » n'a pas pu être enregistré.", Of(UnsavedKind.Schema, Site, UnsavedCause.Refused, "Schéma réseau refusé : équipement sans nom.").Text, "un schéma invalide : la première phrase seule");
        Assert.AreEqual($"« {Named("notes.md")} » n'a pas pu être enregistré.", Of(UnsavedKind.OutsideFile, "notes.md", UnsavedCause.Refused).Text);
        Assert.AreEqual($"« {Named(Ospf)} » n'a pas pu être enregistrée.", Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused, @"Impossible d'accéder à « C:\Users\x\fiches\a.md »").Text, "jamais de chemin");
    }

    [TestMethod]
    public void A_name_quoted_in_the_reason_is_isolated_too()
    {
        Assert.AreEqual(
            $"« {Named(Ospf)} » n'a pas pu être enregistrée. Une fiche « {Named("Les VLAN")} » porte déjà ce titre dans « {Named("Réseau")} ».",
            Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused, "Une fiche « Les VLAN » porte déjà ce titre dans « Réseau ».").Text);
    }

    [TestMethod]
    public void Two_versions_offer_to_choose_or_to_close_and_name_the_element_in_the_title()
    {
        Assert.AreEqual(new ClosingMessage($"Deux versions de « {Named(Ospf)} »", "Cette fiche a été modifiée hors de kyfRev. Choisissez la version à garder, ou fermez : la vôtre ira dans l'historique.", "Choisir la version", "Fermer"), Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Conflict));
        Assert.AreEqual(new ClosingMessage($"Deux versions de « {Named(Site)} »", "Ce schéma a été modifié hors de kyfRev. Choisissez la version à garder avant de fermer.", "Revenir au schéma", "Fermer sans ma version"), Of(UnsavedKind.Schema, Site, UnsavedCause.Conflict));
        Assert.AreEqual(new ClosingMessage($"Deux versions de « {Named("notes.md")} »", "Ce fichier a été modifié hors de kyfRev. Choisissez la version à garder avant de fermer.", "Revenir au fichier", "Fermer sans ma version"), Of(UnsavedKind.OutsideFile, "notes.md", UnsavedCause.Conflict));
        Assert.AreEqual(new ClosingMessage($"Deux versions de la définition « {Named("OSPF")} »", "Cette définition a été modifiée hors de kyfRev. Choisissez la version à garder avant de fermer.", "Revenir à la définition", "Fermer sans ma version"), Of(UnsavedKind.Definition, "OSPF", UnsavedCause.Conflict));
    }

    [TestMethod]
    public void A_long_name_is_cut_in_the_title_at_the_end_of_a_word_and_kept_whole_in_the_sentence()
    {
        const string longTitle = "Routage OSPF : zones, coût des liens, élection du routeur désigné et de son suppléant, avec trois exemples commentés pas à pas";
        Assert.AreEqual($"Deux versions de « {Named("Routage OSPF : zones, coût des liens, élection du…")} »", Of(UnsavedKind.Sheet, longTitle, UnsavedCause.Conflict).Title);
        Assert.AreEqual($"Deux versions de la définition « {Named(new string('a', 50) + "…")} »", Of(UnsavedKind.Definition, new string('a', 60), UnsavedCause.Conflict).Title, "un seul mot démesuré : coupé à 50 signes");
        Assert.AreEqual($"Deux versions de « {Named(new string('a', 50))} »", Of(UnsavedKind.Sheet, new string('a', 50), UnsavedCause.Conflict).Title, "50 signes tiennent");
        var sentence = new Unsaved(UnsavedKind.Sheet, longTitle, UnsavedCause.Held);
        Assert.IsGreaterThan(100, sentence.Name.Length, "dans la phrase, le nom garde ses 120 signes, puis « … »");
        StringAssert.EndsWith(sentence.Name, "…", StringComparison.Ordinal);
        StringAssert.Contains(ClosingText.Of(sentence).Text, Named(sentence.Name), StringComparison.Ordinal);
    }

    [TestMethod]
    public void A_frozen_editor_an_unfinished_definition_and_a_busy_vault_say_so()
    {
        Assert.AreEqual(new ClosingMessage("L'éditeur ne répond plus", $"kyfRev a enregistré ce qu'il avait reçu de « {Named(Ospf)} ». Les tout derniers mots peuvent manquer : revenez les noter avant de fermer.", "Revenir à la fiche", "Fermer quand même"), Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Silent));
        Assert.AreEqual("Revenir au schéma", Of(UnsavedKind.Schema, Site, UnsavedCause.Silent).Return);
        Assert.AreEqual(new ClosingMessage("Cette définition n'est pas finie", "Il manque le terme ou l'explication.", "Revenir à la définition", "Fermer sans la garder"), Of(UnsavedKind.Definition, string.Empty, UnsavedCause.Incomplete));
        Assert.AreEqual(new ClosingMessage("Votre texte n'est pas encore enregistré", "kyfRev termine une autre opération sur le coffre, et se fermera ensuite.", "Revenir à la fiche", "Fermer sans enregistrer"), Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Busy));
        Assert.AreEqual("Revenir au schéma", Of(UnsavedKind.Schema, string.Empty, UnsavedCause.Busy).Return);
    }

    [TestMethod]
    public void A_quote_is_named_by_its_first_words_and_says_when_it_is_not_finished()
    {
        Assert.AreEqual(new ClosingMessage("Votre texte n'est pas enregistré", $"Un autre programme utilise la citation « {Named("Rien ne se perd…")} », peut-être la synchronisation ou l'antivirus. {Retry}", "Revenir à la citation", "Fermer sans enregistrer"), Of(UnsavedKind.Quote, "Rien ne se perd…", UnsavedCause.Held));
        Assert.AreEqual($"Un autre programme, peut-être la synchronisation ou l'antivirus, utilise la citation. {Retry}", Of(UnsavedKind.Quote, string.Empty, UnsavedCause.Held).Text);
        Assert.AreEqual($"« {Named("Rien ne se perd…")} » n'a pas pu être enregistrée. Ce coffre est ouvert en lecture seule.", Of(UnsavedKind.Quote, "Rien ne se perd…", UnsavedCause.Refused, "Ce coffre est ouvert en lecture seule.").Text);
        Assert.AreEqual("La citation n'a pas pu être enregistrée.", Of(UnsavedKind.Quote, string.Empty, UnsavedCause.Refused).Text);
        Assert.AreEqual(new ClosingMessage("Cette citation n'est pas finie", "Le texte de la citation est obligatoire.", "Revenir à la citation", "Fermer sans la garder"), Of(UnsavedKind.Quote, string.Empty, UnsavedCause.Incomplete));
    }

    [TestMethod]
    public void Several_held_or_waiting_for_the_vault_name_the_first_and_count_the_others()
    {
        Assert.AreEqual(
            new ClosingMessage("3 éléments ne sont pas enregistrés", $"« {Named(Ospf)} » et 2 autres attendent encore. {Retry}", "Revenir à la fiche", "Fermer sans enregistrer"),
            Several(new(UnsavedKind.Sheet, Ospf, UnsavedCause.Held), new(UnsavedKind.Comment, Ospf, UnsavedCause.Held), new(UnsavedKind.Sheet, "Les VLAN", UnsavedCause.Busy)));
        Assert.AreEqual($"« {Named(Ospf)} » et un autre élément attendent encore. {Retry}", Several(new(UnsavedKind.Sheet, Ospf, UnsavedCause.Held), new(UnsavedKind.Comment, Ospf, UnsavedCause.Held)).Text);
        Assert.AreEqual($"« {Named(Ospf)} » et un autre élément attendent encore. {Retry}", Several(new(UnsavedKind.Sheet, Ospf, UnsavedCause.Busy), new(UnsavedKind.Definition, "Aire", UnsavedCause.Busy)).Text);

        // Le premier n'a pas de nom : la phrase s'en passe, et « Revenir » mène à lui.
        var nameless = Several(new(UnsavedKind.Schema, string.Empty, UnsavedCause.Held), new(UnsavedKind.Sheet, Ospf, UnsavedCause.Held), new(UnsavedKind.Sheet, "Les VLAN", UnsavedCause.Held));
        Assert.AreEqual(new ClosingMessage("3 éléments ne sont pas enregistrés", "kyfRev réessaie de les enregistrer, et se fermera dès que ce sera fait.", "Revenir au schéma", "Fermer sans enregistrer"), nameless);
        Assert.ThrowsExactly<ArgumentException>(() => Several(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held)));
    }

    [TestMethod]
    public void A_full_disk_or_a_lost_folder_first_says_its_cause_with_the_count_of_the_others()
    {
        var disk = Several(new(UnsavedKind.Sheet, Ospf, UnsavedCause.DiskFull), new(UnsavedKind.Sheet, "Les VLAN", UnsavedCause.Held), new(UnsavedKind.Definition, "Aire", UnsavedCause.Unreachable));
        Assert.AreEqual(new ClosingMessage("3 éléments ne sont pas enregistrés", $"Il n'y a plus de place sur le disque du coffre. Libérez-en : kyfRev enregistrera « {Named(Ospf)} » et 2 autres éléments, puis se fermera.", "Revenir à la fiche", "Fermer sans enregistrer"), disk);
        Assert.AreEqual($"Il n'y a plus de place sur le disque du coffre. Libérez-en : kyfRev enregistrera « {Named(Ospf)} » et un autre élément, puis se fermera.", Several(new(UnsavedKind.Sheet, Ospf, UnsavedCause.DiskFull), new(UnsavedKind.Sheet, "Les VLAN", UnsavedCause.DiskFull)).Text);
        Assert.AreEqual($"Le dossier du coffre est introuvable. S'il est sur un disque débranché, rebranchez-le : kyfRev enregistrera « {Named(Ospf)} » et 2 autres éléments, puis se fermera.", Several(new(UnsavedKind.Sheet, Ospf, UnsavedCause.Unreachable), new(UnsavedKind.Sheet, "Les VLAN", UnsavedCause.Unreachable), new(UnsavedKind.Sheet, "BGP", UnsavedCause.Held)).Text);
        Assert.AreEqual($"Le dossier de ce fichier est introuvable. S'il est sur un disque débranché, rebranchez-le : kyfRev enregistrera « {Named("notes.md")} » et un autre élément, puis se fermera.", Several(new(UnsavedKind.OutsideFile, "notes.md", UnsavedCause.Unreachable), new(UnsavedKind.Sheet, Ospf, UnsavedCause.Held)).Text);
        Assert.AreEqual("Il n'y a plus de place sur le disque de ce fichier. Libérez-en : kyfRev les enregistrera, puis se fermera.", Several(new(UnsavedKind.OutsideFile, string.Empty, UnsavedCause.DiskFull), new(UnsavedKind.Sheet, Ospf, UnsavedCause.Held)).Text);
        Assert.AreEqual("Le dossier du coffre est introuvable. S'il est sur un disque débranché, rebranchez-le : kyfRev les enregistrera, puis se fermera.", Several(new(UnsavedKind.Schema, string.Empty, UnsavedCause.Unreachable), new(UnsavedKind.Sheet, Ospf, UnsavedCause.Held)).Text);

        // Tenu en premier, avec un disque plein derrière : pas de phrase pour les deux, le premier seul.
        Assert.AreEqual(Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Held), Several(new(UnsavedKind.Sheet, Ospf, UnsavedCause.Held), new(UnsavedKind.Sheet, "Les VLAN", UnsavedCause.DiskFull)));
    }

    [TestMethod]
    public void Without_a_name_each_sentence_does_without_it()
    {
        var held = " kyfRev réessaie, et se fermera dès que ce sera fait.";
        Assert.AreEqual("Un autre programme, peut-être la synchronisation ou l'antivirus, utilise la fiche." + held, Of(UnsavedKind.Sheet, string.Empty, UnsavedCause.Held).Text);
        Assert.AreEqual("Un autre programme, peut-être la synchronisation ou l'antivirus, utilise le schéma." + held, Of(UnsavedKind.Schema, string.Empty, UnsavedCause.Held).Text);
        Assert.AreEqual("Un autre programme, peut-être la synchronisation ou l'antivirus, utilise le fichier." + held, Of(UnsavedKind.OutsideFile, string.Empty, UnsavedCause.Held).Text);
        Assert.AreEqual("Un autre programme, peut-être la synchronisation ou l'antivirus, utilise la définition." + held, Of(UnsavedKind.Definition, string.Empty, UnsavedCause.Held).Text);
        Assert.AreEqual("Il n'y a plus de place sur le disque du coffre. Libérez-en : kyfRev enregistrera votre texte, puis se fermera.", Of(UnsavedKind.Schema, string.Empty, UnsavedCause.DiskFull).Text);
        Assert.AreEqual("Le dossier de ce fichier est introuvable. S'il est sur un disque débranché, rebranchez-le : kyfRev enregistrera votre texte, puis se fermera.", Of(UnsavedKind.OutsideFile, string.Empty, UnsavedCause.Unreachable).Text);
        Assert.AreEqual("La fiche n'a pas pu être enregistrée.", Of(UnsavedKind.Sheet, string.Empty, UnsavedCause.Refused).Text);
        Assert.AreEqual("Le schéma n'a pas pu être enregistré.", Of(UnsavedKind.Schema, string.Empty, UnsavedCause.Refused).Text);
        Assert.AreEqual("La définition n'a pas pu être enregistrée.", Of(UnsavedKind.Definition, " ", UnsavedCause.Refused).Text);
        Assert.AreEqual("La fiche n'a pas pu être enregistrée. Ce coffre est ouvert en lecture seule.", Of(UnsavedKind.Comment, string.Empty, UnsavedCause.Refused, "Ce coffre est ouvert en lecture seule.").Text);
        Assert.AreEqual(("Deux versions du schéma", "Ce schéma a été modifié hors de kyfRev. Choisissez la version à garder avant de fermer."), (Of(UnsavedKind.Schema, string.Empty, UnsavedCause.Conflict).Title, Of(UnsavedKind.Schema, string.Empty, UnsavedCause.Conflict).Text));
        Assert.AreEqual("Deux versions de la fiche", Of(UnsavedKind.Sheet, string.Empty, UnsavedCause.Conflict).Title);
        Assert.AreEqual("Deux versions du fichier", Of(UnsavedKind.OutsideFile, string.Empty, UnsavedCause.Conflict).Title);
        Assert.AreEqual("Deux versions de la définition", Of(UnsavedKind.Definition, string.Empty, UnsavedCause.Conflict).Title);
        Assert.AreEqual("kyfRev a enregistré ce qu'il avait reçu du schéma. Les tout derniers mots peuvent manquer : revenez les noter avant de fermer.", Of(UnsavedKind.Schema, string.Empty, UnsavedCause.Silent).Text);
        Assert.AreEqual("kyfRev a enregistré ce qu'il avait reçu de la fiche. Les tout derniers mots peuvent manquer : revenez les noter avant de fermer.", Of(UnsavedKind.Sheet, string.Empty, UnsavedCause.Silent).Text);
        Assert.AreEqual("kyfRev a enregistré ce qu'il avait reçu du fichier. Les tout derniers mots peuvent manquer : revenez les noter avant de fermer.", Of(UnsavedKind.OutsideFile, string.Empty, UnsavedCause.Silent).Text);
    }

    [TestMethod]
    public void Cases_that_do_not_occur_fall_back_on_the_refusal_of_their_kind()
    {
        // Un commentaire n'a ni conflit ni éditeur muet ; une fiche n'est jamais « incomplète » : le refus ordinaire en tient lieu.
        Assert.AreEqual(new ClosingMessage("Votre commentaire n'est pas enregistré", $"« {Named(Ospf)} » n'a pas pu être enregistrée.", "Revenir au commentaire", "Fermer sans enregistrer"), Of(UnsavedKind.Comment, Ospf, UnsavedCause.Conflict));
        Assert.AreEqual("Votre commentaire n'est pas enregistré", Of(UnsavedKind.Comment, Ospf, UnsavedCause.Silent).Title);
        Assert.AreEqual(new ClosingMessage("Votre texte n'est pas enregistré", $"« {Named(Ospf)} » n'a pas pu être enregistrée.", "Revenir à la fiche", "Fermer sans enregistrer"), Of(UnsavedKind.Sheet, Ospf, UnsavedCause.Incomplete));
        Assert.AreEqual($"« {Named("Aire")} » n'a pas pu être enregistrée.", Of(UnsavedKind.Definition, "Aire", UnsavedCause.Silent).Text);
    }

    [TestMethod]
    public void A_name_written_right_to_left_does_not_carry_the_sentence_with_it()
    {
        // Des marques de sens glissées dans le titre s'en vont (UnsavedText) ; le nom est ensuite isolé de ce qui l'entoure.
        const string hebrew = "שלום 12";
        var message = Of(UnsavedKind.Sheet, (char)0x202E + hebrew + (char)0x202C, UnsavedCause.Held).Text;
        StringAssert.StartsWith(message, $"Un autre programme utilise la fiche « {Named(hebrew)} »", StringComparison.Ordinal);
        Assert.AreEqual(1, message.Count(c => c == (char)0x2068));
        Assert.AreEqual(1, message.Count(c => c == (char)0x2069));
    }
}
