using System.Collections.Concurrent;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Threading;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Shell;
using Microsoft.Extensions.Logging.Abstractions;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 61 : le modèle de vue des dossiers de conversion restés. La file du lancement (le plus ancien d'abord, « Plus tard »),
/// les trois phrases de la bande, « Afficher dans l'Explorateur », la fenêtre de retrait (le compte, « Retirer », « Retrait… »,
/// « Réessayer »), les deux échecs, le dossier changé ou parti, et « Annuler » pendant l'effacement. Les chemins sont inventés.
/// </summary>
[TestClass]
public sealed class LeftoverConversionsTests
{
    /// <summary>Le dossier d'un déchiffrement coupé, le plus ancien.</summary>
    internal static readonly ConversionLeftover Decrypted = new(
        @"D:\Notes\.Coffre (en clair).conversion-dspadral.inq", @"D:\Notes\Coffre (en clair)", ConversionKind.Decryption, new DateTimeOffset(2026, 12, 19, 10, 42, 7, TimeSpan.FromHours(1)));

    /// <summary>Le dossier d'un chiffrement coupé, noté ensuite.</summary>
    internal static readonly ConversionLeftover Encrypted = new(
        @"D:\Notes\.Coffre chiffré.conversion-bjixd3fm.2s0", @"D:\Notes\Coffre chiffré", ConversionKind.Encryption, new DateTimeOffset(2026, 12, 19, 11, 5, 0, TimeSpan.FromHours(1)));

    /// <summary>Le dossier d'un renouvellement des clés coupé, le plus récent.</summary>
    internal static readonly ConversionLeftover Renewed = new(
        @"D:\Notes\.Coffre (nouvelles clés).conversion-k2mq8z1t.4fa", @"D:\Notes\Coffre (nouvelles clés)", ConversionKind.Renewal, new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.FromHours(1)));

    private static readonly bool[] ClosedThenOpened = [false, true];

    /// <summary>Un dossier noté qui n'existe plus, plus ancien que tous.</summary>
    private static readonly ConversionLeftover Gone = new(@"D:\Notes\.Ancien.conversion-aaaaaaaa.aaa", @"D:\Notes\Ancien", ConversionKind.Decryption, new DateTimeOffset(2026, 12, 18, 9, 0, 0, TimeSpan.FromHours(1)));

    [STATestMethod]
    public void The_banner_shows_the_oldest_folder_first_and_Later_brings_the_next_one_without_forgetting_anything()
    {
        using var ui = new UiThread();
        var notes = new LeftoverNotes(Renewed, Decrypted, Encrypted, Gone);
        var disk = new LeftoverDisk();
        disk.States[Gone.Folder] = LeftoverState.Gone;
        var model = Model(notes, disk);
        Assert.IsFalse(model.HasBanner, "rien avant la tournée du lancement");
        Assert.AreEqual(string.Empty, model.Before + model.Strong + model.After + model.Folder + model.Announcement);

        Run(model.StartAsync());

        Assert.AreSame(Decrypted, model.Current, "le plus ancien d'abord");
        Assert.IsTrue(model.HasBanner);
        Assert.AreEqual(Decrypted.Folder, model.Folder, "l'infobulle et le lecteur d'écran donnent le chemin complet");
        Assert.AreEqual(LeftoverText.BannerOf(Decrypted).Text, model.Announcement, "annoncée une fois, quand elle paraît");
        CollectionAssert.DoesNotContain(notes.Noted.ToList(), Gone, "parti : oublié sans rien dire");

        model.LaterCommand.Execute(null);
        Assert.AreSame(Encrypted, model.Current, "la suivante paraît");
        Assert.AreEqual(LeftoverText.BannerOf(Encrypted).Text, model.Announcement);
        model.LaterCommand.Execute(null);
        Assert.AreSame(Renewed, model.Current);
        model.LaterCommand.Execute(null);

        Assert.IsNull(model.Current);
        Assert.IsFalse(model.HasBanner, "plus rien à signaler");
        Assert.AreEqual(string.Empty, model.Announcement);
        CollectionAssert.AreEquivalent(new[] { Renewed, Decrypted, Encrypted }, notes.Noted.ToList(), "« Plus tard » n'oublie rien : ils reviendront au lancement suivant");
    }

    [STATestMethod]
    public void Two_folders_of_the_same_name_are_each_announced()
    {
        using var ui = new UiThread();
        var twin = Decrypted with { Folder = @"E:\Copie\.Coffre (en clair).conversion-dspadral.inq", Destination = @"E:\Copie\Coffre (en clair)", NotedAt = Decrypted.NotedAt.AddHours(1) };
        var model = Model(new LeftoverNotes(Decrypted, twin), new LeftoverDisk());
        Run(model.StartAsync());
        var announced = new List<string>();
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LeftoverConversionsViewModel.Announcement))
            {
                announced.Add(model.Announcement);
            }
        };

        model.LaterCommand.Execute(null);

        Assert.AreSame(twin, model.Current);
        CollectionAssert.AreEqual(new[] { string.Empty, LeftoverText.BannerOf(twin).Text }, announced, "vidée d'abord : le même texte s'annonce encore");
    }

    [TestMethod]
    public void The_three_sentences_of_the_banner_read_word_for_word_with_the_name_isolated()
    {
        var name = (char)0x2068 + ".Coffre (en clair).conversion-dspadral.inq" + (char)0x2069;

        var decrypted = LeftoverText.BannerOf(Decrypted);
        Assert.AreEqual("Un déchiffrement interrompu a laissé une partie du coffre ", decrypted.Before);
        Assert.AreEqual("en clair", decrypted.Strong, "en gras");
        Assert.AreEqual($" dans «\u00a0{name}\u00a0» : elle se lit sans mot de passe.", decrypted.After);
        Assert.AreEqual($"Un déchiffrement interrompu a laissé une partie du coffre en clair dans «\u00a0{name}\u00a0» : elle se lit sans mot de passe.", decrypted.Text);

        var encrypted = LeftoverText.BannerOf(Encrypted);
        Assert.AreEqual((string.Empty, string.Empty), (encrypted.Strong, encrypted.After), "sans gras");
        Assert.AreEqual("Un chiffrement interrompu a laissé un coffre chiffré inachevé dans «\u00a0\u2068.Coffre chiffré.conversion-bjixd3fm.2s0\u2069\u00a0». Votre coffre n'a pas changé.", encrypted.Text);
        Assert.AreEqual("Un renouvellement des clés interrompu a laissé un coffre inachevé dans «\u00a0\u2068.Coffre (nouvelles clés).conversion-k2mq8z1t.4fa\u2069\u00a0». Votre coffre garde ses clés.", LeftoverText.BannerOf(Renewed).Text);
        Assert.ThrowsExactly<ArgumentNullException>(() => LeftoverText.BannerOf(null!));
    }

    [TestMethod]
    public void The_window_texts_read_word_for_word()
    {
        Assert.AreEqual("Afficher dans l'Explorateur", LeftoverText.Reveal);
        Assert.AreEqual("Retirer…", LeftoverText.Ask);
        Assert.AreEqual("Plus tard", LeftoverText.Later);
        Assert.AreEqual("Retirer ce dossier ?", LeftoverText.ConfirmTitle);
        Assert.AreEqual(("Retirer", "Retrait…", "Réessayer"), (LeftoverText.Confirm, LeftoverText.Retiring, LeftoverText.Retry));
        Assert.AreEqual("Ses fichiers seront effacés pour de bon, sans passer par la Corbeille : une partie du coffre en clair s'y trouve. Votre coffre chiffré n'est pas touché.", LeftoverText.ConfirmOf(ConversionKind.Decryption));
        Assert.AreEqual("Ses fichiers seront effacés pour de bon, sans passer par la Corbeille. Votre coffre n'est pas touché.", LeftoverText.ConfirmOf(ConversionKind.Encryption));
        Assert.AreEqual(LeftoverText.ConfirmOf(ConversionKind.Encryption), LeftoverText.ConfirmOf(ConversionKind.Renewal));
        Assert.AreEqual("Le dossier n'a pas pu être retiré entièrement", LeftoverText.ErrorTitle);
        Assert.AreEqual("«\u00a0\u2068objets\\3f\\9a1c0e\u2069\u00a0» est utilisé par un autre programme. Fermez-le, puis recommencez. Ce qui reste sera encore signalé au prochain lancement.", LeftoverText.HeldOf(@"objets\3f\9a1c0e"));
        Assert.AreEqual("«\u00a0\u2068fiche.md\u2069\u00a0» ne s'efface pas (Accès refusé). Fermez ce qui l'utilise, puis recommencez. Ce qui reste sera encore signalé au prochain lancement.", LeftoverText.RefusedOf("fiche.md", "Accès refusé"));
        Assert.AreEqual("Dossier retiré.", LeftoverText.Removed);
        Assert.AreEqual("Ce dossier a changé depuis la conversion : kyfRev n'y touche pas. Retirez-le à la main si vous n'en avez plus besoin.", LeftoverText.Changed);
    }

    [TestMethod]
    public void The_count_is_singular_for_one_file_and_written_the_French_way()
    {
        var thousands = CultureInfo.GetCultureInfo("fr-FR").NumberFormat.NumberGroupSeparator;
        Assert.IsTrue(thousands is "\u00A0" or "\u202F", "une espace insécable : le nombre ne se coupe pas");

        Assert.AreEqual("714 fichiers · 179,6 Mo", LeftoverText.ContentsOf(new LeftoverContents(714, 188_323_020)));
        Assert.AreEqual("1 fichier · 12 octets", LeftoverText.ContentsOf(new LeftoverContents(1, 12)));
        Assert.AreEqual("0 fichier · 0 octets", LeftoverText.ContentsOf(new LeftoverContents(0, 0)));
        Assert.AreEqual($"1{thousands}530 fichiers · 2,5 Ko", LeftoverText.ContentsOf(new LeftoverContents(1530, 2560)));
        Assert.ThrowsExactly<ArgumentNullException>(() => LeftoverText.ContentsOf(null!));
    }

    [STATestMethod]
    public void Show_in_the_explorer_selects_the_folder_and_the_banner_stays()
    {
        using var ui = new UiThread();
        var revealed = new List<string>();
        var model = Model(new LeftoverNotes(Decrypted), new LeftoverDisk(), revealed.Add);
        model.ShowInExplorerCommand.Execute(null);
        Assert.IsEmpty(revealed, "sans bande, rien à montrer");
        Run(model.StartAsync());

        model.ShowInExplorerCommand.Execute(null);

        CollectionAssert.AreEqual(new[] { Decrypted.Folder }, revealed);
        Assert.AreSame(Decrypted, model.Current, "la bande reste");

        // Sans Explorateur donné, le bouton ne fait rien.
        var silent = Model(new LeftoverNotes(Decrypted), new LeftoverDisk());
        Run(silent.StartAsync());
        silent.ShowInExplorerCommand.Execute(null);
        Assert.AreSame(Decrypted, silent.Current);
        Assert.ThrowsExactly<ArgumentNullException>(() => new LeftoverConversionsViewModel(null!));
    }

    [STATestMethod]
    public void Retire_opens_the_window_on_the_folder_with_what_it_holds_and_without_the_line_when_it_cannot_be_counted()
    {
        using var ui = new UiThread();
        var disk = new LeftoverDisk { Contents = new LeftoverContents(714, 188_323_020) };
        var model = Model(new LeftoverNotes(Decrypted, Encrypted), disk);
        Run(model.RetireCommand.ExecuteAsync(null));
        Assert.IsFalse(model.IsConfirming, "sans bande, pas de fenêtre");
        Assert.AreEqual(string.Empty, model.AskedName + model.AskedFolder + model.ConfirmText, "elle ne parle encore d'aucun dossier");
        Run(model.StartAsync());

        Run(model.RetireCommand.ExecuteAsync(null));

        Assert.IsTrue(model.IsConfirming);
        Assert.AreSame(Decrypted, model.Asked);
        Assert.AreEqual(Decrypted.Name, model.AskedName);
        Assert.AreEqual(Decrypted.Folder, model.AskedFolder);
        Assert.AreEqual(LeftoverText.ConfirmOf(ConversionKind.Decryption), model.ConfirmText);
        Assert.AreEqual("714 fichiers · 179,6 Mo", model.ContentsLine);
        Assert.IsTrue(model.HasContents);
        Assert.AreEqual(LeftoverText.Confirm, model.ConfirmLabel);
        Assert.IsTrue(model.CanConfirm);
        Assert.IsFalse(model.HasError);

        // Déjà ouverte : rien ne change ; « Plus tard » non plus, la fenêtre couvre la bande.
        Run(model.RetireCommand.ExecuteAsync(null));
        model.LaterCommand.Execute(null);
        Assert.AreSame(Decrypted, model.Current);

        // Annulée, puis rouverte sur un dossier qui ne se compte pas : pas de ligne.
        model.Answer(DialogChoice.Secondary);
        Assert.IsFalse(model.IsConfirming);
        Assert.AreSame(Decrypted, model.Current, "« Annuler » garde la bande");
        model.LaterCommand.Execute(null);
        disk.Contents = null;
        Run(model.RetireCommand.ExecuteAsync(null));
        Assert.AreSame(Encrypted, model.Asked);
        Assert.AreEqual(LeftoverText.ConfirmOf(ConversionKind.Encryption), model.ConfirmText);
        Assert.IsNull(model.ContentsLine);
        Assert.IsFalse(model.HasContents);
        model.Answer(DialogChoice.None);
        Assert.IsFalse(model.IsConfirming, "Échap ferme");
        Assert.AreEqual(0, disk.Purges, "rien n'est effacé sans « Retirer »");
    }

    [STATestMethod]
    public void A_count_that_arrives_after_another_folder_was_asked_is_not_shown()
    {
        using var ui = new UiThread();
        using var gate = new ManualResetEventSlim();
        var disk = new LeftoverDisk { MeasureGate = gate };
        var model = Model(new LeftoverNotes(Decrypted, Encrypted), disk);
        Run(model.StartAsync());
        var first = model.RetireCommand.ExecuteAsync(null);
        UiThread.Until(() => disk.Measures == 1);
        model.Answer(DialogChoice.Secondary);
        model.LaterCommand.Execute(null);
        disk.MeasureGate = null;
        Run(model.RetireCommand.ExecuteAsync(null));
        Assert.AreSame(Encrypted, model.Asked);
        model.Answer(DialogChoice.None);
        Assert.AreEqual("714 fichiers · 179,6 Mo", model.ContentsLine);

        // Le premier compte arrive enfin, autre : il ne remplace pas celui du second.
        disk.Contents = new LeftoverContents(1, 12);
        gate.Set();
        Run(first);

        Assert.AreEqual("714 fichiers · 179,6 Mo", model.ContentsLine, "le compte du premier ne va pas au second");
    }

    [STATestMethod]
    public void Retire_keeps_the_window_open_while_it_erases_then_the_banner_goes_and_a_pill_says_it()
    {
        using var ui = new UiThread();
        using var gate = new ManualResetEventSlim();
        var notes = new LeftoverNotes(Decrypted, Encrypted);
        var disk = new LeftoverDisk { PurgeGate = gate };
        var model = Model(notes, disk);
        Run(model.StartAsync());
        Run(model.RetireCommand.ExecuteAsync(null));
        using var shown = new ShownDialog(model);
        var card = shown.Card;
        var placed = card.RenderTransform;

        // Le bouton de la fenêtre la ferme ; rouverte dans le même geste, elle reste à l'écran : sa carte n'est ni retirée ni
        // remise à zéro, les transitions actives. Puis l'effacement commence.
        shown.PressPrimary();
        Assert.IsTrue(shown.Dialog.IsOpen);
        Assert.IsFalse(shown.Dialog.IsLeaving, "elle ne s'efface pas");
        Assert.IsFalse(shown.Dialog.HasAnimatedProperties, "ni elle, ni son voile");
        Assert.AreSame(card, shown.Card, "la même carte");
        Assert.AreSame(placed, card.RenderTransform, "sa carte ne remonte pas");
        Assert.AreEqual(1d, card.Opacity, "ni ne repart de zéro");
        ShownDialog.Pause(40);
        Assert.AreEqual(1d, card.Opacity, "aucun fondu ne la refait paraître");
        Assert.AreEqual(1d, shown.Dialog.Opacity);
        UiThread.Until(() => disk.Purges == 1);
        Assert.IsTrue(model.IsConfirming);
        Assert.IsTrue(model.IsWorking);
        Assert.AreEqual(LeftoverText.Retiring, model.ConfirmLabel);
        Assert.IsFalse(model.CanConfirm);

        // Un second appui pendant le travail n'en lance pas un autre.
        model.Answer(DialogChoice.Primary);
        Assert.IsTrue(model.IsConfirming);

        gate.Set();
        UiThread.Until(() => !model.IsWorking);

        Assert.AreEqual(1, disk.Purges);
        Assert.IsFalse(model.IsConfirming, "réussi : la fenêtre se ferme");
        Assert.IsFalse(shown.Dialog.IsOpen);
        Assert.AreSame(Encrypted, model.Current, "la bande passe au suivant");
        Assert.AreSame(Decrypted, model.Asked, "la fenêtre qui s'efface parle encore du dossier retiré");
        Assert.IsTrue(model.HasRemoved, "« Dossier retiré. »");
        Assert.IsFalse(model.HasChanged);
        CollectionAssert.DoesNotContain(notes.Noted.ToList(), Decrypted, "retiré : oublié");

        // Le second, retiré à son tour : la pastille reparaît, même effacée d'elle-même entre-temps.
        var removed = new List<bool>();
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LeftoverConversionsViewModel.HasRemoved))
            {
                removed.Add(model.HasRemoved);
            }
        };
        Run(model.RetireCommand.ExecuteAsync(null));
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => !model.IsConfirming);
        CollectionAssert.AreEqual(ClosedThenOpened, removed);
        Assert.IsFalse(model.HasBanner, "plus rien à signaler");
        model.CloseRemovedCommand.Execute(null);
        Assert.IsFalse(model.HasRemoved);
    }

    [STATestMethod]
    public void A_held_file_then_a_refused_one_stay_in_the_window_with_Retry_and_the_banner_stays()
    {
        using var ui = new UiThread();
        var notes = new LeftoverNotes(Decrypted, Encrypted);
        var disk = new LeftoverDisk();
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Held, @"objets\3f\9a1c0e"));
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Refused, "fiche.md", "Accès refusé"));
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Held));
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Refused));
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Held, "fiche.md"));
        var model = Model(notes, disk);
        Run(model.StartAsync());
        Run(model.RetireCommand.ExecuteAsync(null));

        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 1 && !model.IsWorking);

        Assert.IsTrue(model.IsConfirming, "la fenêtre reste");
        Assert.AreEqual(LeftoverText.HeldOf(@"objets\3f\9a1c0e"), model.Error);
        Assert.IsTrue(model.HasError);
        Assert.AreEqual(LeftoverText.Retry, model.ConfirmLabel);
        Assert.IsTrue(model.CanConfirm);
        Assert.AreSame(Decrypted, model.Current, "la bande reste");
        CollectionAssert.Contains(notes.Noted.ToList(), Decrypted, "et la note");

        // « Réessayer » : l'échec se tait pendant le travail, puis le suivant le remplace.
        var errors = new List<string?>();
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LeftoverConversionsViewModel.Error))
            {
                errors.Add(model.Error);
            }
        };
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 2 && !model.IsWorking);
        Assert.AreEqual(LeftoverText.RefusedOf("fiche.md", "Accès refusé"), model.Error);
        Assert.IsNull(errors[0], "effacé pendant le travail");

        // Sans élément nommé, c'est le dossier lui-même ; sans raison, des parenthèses vides plutôt que rien.
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 3 && !model.IsWorking);
        Assert.AreEqual(LeftoverText.HeldOf(Decrypted.Name), model.Error);
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 4 && !model.IsWorking);
        Assert.AreEqual(LeftoverText.RefusedOf(Decrypted.Name, string.Empty), model.Error);

        // « Annuler » sur l'échec : la fenêtre qui s'efface le montre encore ; rouverte, elle repart sans lui, sur « Retirer ».
        model.Answer(DialogChoice.Secondary);
        Assert.IsFalse(model.IsConfirming);
        Assert.IsTrue(model.HasError, "la fenêtre qui s'efface ne change pas sous les yeux");
        Run(model.RetireCommand.ExecuteAsync(null));
        Assert.AreSame(Decrypted, model.Asked);
        Assert.IsFalse(model.HasError, "une autre ouverture repart sans échec");
        Assert.IsNull(model.Error);
        Assert.AreEqual(LeftoverText.Confirm, model.ConfirmLabel);

        // Encore un échec, puis le dernier essai réussit : la fenêtre se ferme, la bande passe au suivant ; ouverte sur lui, la
        // fenêtre ne garde rien de l'échec du premier.
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 5 && !model.IsWorking);
        Assert.AreEqual(LeftoverText.HeldOf("fiche.md"), model.Error);
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => !model.IsConfirming);
        Assert.IsTrue(model.HasRemoved);
        Assert.AreSame(Encrypted, model.Current);
        Run(model.RetireCommand.ExecuteAsync(null));
        Assert.AreSame(Encrypted, model.Asked);
        Assert.IsNull(model.Error);
        Assert.IsFalse(model.HasError);
        Assert.AreEqual(LeftoverText.Confirm, model.ConfirmLabel);
        Assert.AreEqual(LeftoverText.ConfirmOf(ConversionKind.Encryption), model.ConfirmText);
    }

    [STATestMethod]
    public void After_a_partial_failure_the_count_says_what_is_left_and_goes_when_it_cannot_be_counted()
    {
        using var ui = new UiThread();
        var disk = new LeftoverDisk();
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Held, @"objets\3f\9a1c0e"));
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Refused, "fiche.md", "Accès refusé"));
        var model = Model(new LeftoverNotes(Decrypted), disk);
        Run(model.StartAsync());
        Run(model.RetireCommand.ExecuteAsync(null));
        Assert.AreEqual("714 fichiers · 179,6 Mo", model.ContentsLine);
        var lines = new List<string?>();
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LeftoverConversionsViewModel.ContentsLine))
            {
                lines.Add(model.ContentsLine);
            }
        };

        // Une partie est retirée avant le fichier tenu : la ligne dit ce qui reste, sans s'effacer entre-temps.
        disk.Contents = new LeftoverContents(12, 4096);
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 1 && disk.Measures == 2 && model.ContentsLine != "714 fichiers · 179,6 Mo");

        Assert.AreEqual("12 fichiers · 4 Ko", model.ContentsLine);
        Assert.AreEqual("12 fichiers · 4 Ko", lines.Single(), "remplacée d'un coup, sans s'effacer entre-temps : pas de saut");
        Assert.IsTrue(model.HasError, "l'échec reste dit");

        // Le dossier ne se compte plus : la ligne s'en va, comme à l'ouverture.
        disk.Contents = null;
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 2 && disk.Measures == 3 && !model.HasContents);
        Assert.IsNull(model.ContentsLine);
        Assert.AreEqual(LeftoverText.RefusedOf("fiche.md", "Accès refusé"), model.Error);
    }

    [STATestMethod]
    public void A_count_overtaken_by_another_erasing_is_not_shown()
    {
        using var ui = new UiThread();
        using var gate = new ManualResetEventSlim();
        var disk = new LeftoverDisk();
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Held, "fiche.md"));
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Held, "fiche.md"));
        var model = Model(new LeftoverNotes(Decrypted), disk);
        Run(model.StartAsync());
        Run(model.RetireCommand.ExecuteAsync(null));

        // Le compte d'après l'échec attend ; « Réessayer » part avant lui.
        disk.MeasureGate = gate;
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Measures == 2);
        disk.MeasureGate = null;
        disk.Contents = new LeftoverContents(3, 30);
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 2 && disk.Measures == 3 && model.ContentsLine == "3 fichiers · 30 octets");

        // Le premier compte arrive enfin, plus ancien : il ne remplace pas celui d'après le second effacement.
        disk.Contents = new LeftoverContents(500, 5000);
        gate.Set();
        UiThread.Until(() => disk.Measured == 3);
        TestShell.Flush();
        Assert.AreEqual("3 fichiers · 30 octets", model.ContentsLine);
    }

    [STATestMethod]
    public void A_changed_folder_is_not_touched_and_a_warning_pill_says_so_while_a_gone_one_leaves_quietly()
    {
        using var ui = new UiThread();
        var notes = new LeftoverNotes(Decrypted, Encrypted);
        var disk = new LeftoverDisk();
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Changed));
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Gone));
        var model = Model(notes, disk);
        Run(model.StartAsync());

        Run(model.RetireCommand.ExecuteAsync(null));
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => !model.IsConfirming);

        Assert.IsTrue(model.HasChanged, "« Ce dossier a changé depuis la conversion… »");
        Assert.IsFalse(model.HasRemoved);
        Assert.AreSame(Encrypted, model.Current, "la bande s'en va");
        CollectionAssert.DoesNotContain(notes.Noted.ToList(), Decrypted, "changé : oublié");
        model.CloseChangedCommand.Execute(null);
        Assert.IsFalse(model.HasChanged);

        // Parti entre-temps : oublié, la fenêtre fermée, la bande retirée, sans pastille (A5).
        Run(model.RetireCommand.ExecuteAsync(null));
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => !model.IsConfirming);
        Assert.IsFalse(model.HasBanner);
        Assert.IsFalse(model.HasChanged || model.HasRemoved, "rien à dire");
        Assert.IsEmpty(notes.Noted);
    }

    [STATestMethod]
    public void Cancel_while_erasing_stops_between_two_items_closes_the_window_and_keeps_the_banner()
    {
        using var ui = new UiThread();
        using var gate = new ManualResetEventSlim();
        var notes = new LeftoverNotes(Decrypted);
        var disk = new LeftoverDisk { PurgeGate = gate };
        var model = Model(notes, disk);
        Run(model.StartAsync());
        Run(model.RetireCommand.ExecuteAsync(null));
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 1);

        model.Answer(DialogChoice.Secondary);
        Assert.IsFalse(model.IsConfirming, "la fenêtre se ferme tout de suite");
        gate.Set();
        UiThread.Until(() => !model.IsWorking);

        Assert.IsTrue(disk.WasCancelled, "l'arrêt est demandé à l'effacement");
        Assert.AreSame(Decrypted, model.Current, "arrêté : la bande reste");
        Assert.IsFalse(model.HasRemoved || model.HasChanged);
        CollectionAssert.Contains(notes.Noted.ToList(), Decrypted, "et la note : ce qui reste sera signalé");

        // Arrêté trop tard, sur un fichier tenu : la fenêtre fermée ne se rouvre pas, rien n'est dit, la bande reste.
        disk.StopsWhenCancelled = false;
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Held, "fiche.md"));
        gate.Reset();
        Run(model.RetireCommand.ExecuteAsync(null));
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 2);
        model.Answer(DialogChoice.None);
        gate.Set();
        UiThread.Until(() => !model.IsWorking);
        Assert.IsFalse(model.IsConfirming);
        Assert.IsNull(model.Error);
        Assert.AreSame(Decrypted, model.Current);

        // Arrêté trop tard, mais tout était déjà retiré : la bande s'en va, et la pastille le dit.
        gate.Reset();
        Run(model.RetireCommand.ExecuteAsync(null));
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 3);
        model.Answer(DialogChoice.Secondary);
        gate.Set();
        UiThread.Until(() => !model.IsWorking);
        Assert.IsFalse(model.HasBanner);
        Assert.IsTrue(model.HasRemoved);
    }

    [STATestMethod]
    public void Retire_waits_for_a_stopped_erasing_and_the_window_opened_again_does_not_close_by_itself()
    {
        using var ui = new UiThread();
        using var gate = new ManualResetEventSlim();
        var notes = new LeftoverNotes(Decrypted);
        var disk = new LeftoverDisk { PurgeGate = gate };
        var model = Model(notes, disk);
        Run(model.StartAsync());
        Run(model.RetireCommand.ExecuteAsync(null));
        Assert.IsTrue(model.RetireCommand.CanExecute(null));
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 1);
        Assert.IsFalse(model.RetireCommand.CanExecute(null), "pendant l'effacement, « Retirer… » ne répond pas");

        // Échap pendant l'effacement, puis « Retirer… » aussitôt, avant que l'arrêt ne soit vu : la fenêtre ne se rouvre pas.
        model.Answer(DialogChoice.None);
        Assert.IsFalse(model.RetireCommand.CanExecute(null), "l'arrêt n'est pas encore vu");
        Run(model.RetireCommand.ExecuteAsync(null));
        Assert.IsFalse(model.IsConfirming);
        gate.Set();
        UiThread.Until(() => !model.IsWorking);

        Assert.IsFalse(model.IsConfirming);
        Assert.IsTrue(model.RetireCommand.CanExecute(null), "l'arrêt vu, « Retirer… » répond de nouveau");
        Assert.AreSame(Decrypted, model.Current, "arrêté : la bande reste");
        Assert.AreEqual(1, disk.Purges);

        // Rouverte maintenant, elle reste ouverte : rien de l'effacement arrêté ne la ferme.
        Run(model.RetireCommand.ExecuteAsync(null));
        TestShell.Flush();
        Assert.IsTrue(model.IsConfirming);
        Assert.AreSame(Decrypted, model.Asked);
        Assert.IsFalse(model.HasError);
    }

    [STATestMethod]
    public void A_folder_erased_after_Later_moved_the_banner_on_does_not_close_the_next_one_nor_say_it_is_gone()
    {
        using var ui = new UiThread();
        using var gate = new ManualResetEventSlim();
        var notes = new LeftoverNotes(Decrypted, Encrypted);
        var disk = new LeftoverDisk { PurgeGate = gate, StopsWhenCancelled = false };
        var model = Model(notes, disk);
        Run(model.StartAsync());
        Run(model.RetireCommand.ExecuteAsync(null));
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 1);

        // Échap sur le premier, « Plus tard », puis « Retirer… » sur le second, pendant que le premier finit de s'effacer.
        model.Answer(DialogChoice.None);
        model.LaterCommand.Execute(null);
        Assert.AreSame(Encrypted, model.Current);
        Assert.IsFalse(model.RetireCommand.CanExecute(null), "« Retirer… » attend la fin du premier");
        Run(model.RetireCommand.ExecuteAsync(null));
        Assert.IsFalse(model.IsConfirming, "la fenêtre ne s'ouvre pas sur le second");
        Assert.AreSame(Decrypted, model.Asked);

        // Le premier finit, tout entier retiré (l'arrêt est venu trop tard).
        gate.Set();
        UiThread.Until(() => !model.IsWorking);

        CollectionAssert.DoesNotContain(notes.Noted.ToList(), Decrypted, "le premier est retiré, et oublié");
        Assert.AreSame(Encrypted, model.Current, "la bande du second reste");
        Assert.IsFalse(model.HasRemoved, "« Dossier retiré. » ne parle pas du second, toujours là");
        Assert.IsFalse(model.HasChanged);
        CollectionAssert.Contains(notes.Noted.ToList(), Encrypted);

        // « Retirer… » répond de nouveau, sur le second.
        Run(model.RetireCommand.ExecuteAsync(null));
        Assert.IsTrue(model.IsConfirming);
        Assert.AreSame(Encrypted, model.Asked);
    }

    [STATestMethod]
    public void A_folder_erased_after_Later_closed_the_last_banner_still_says_it_is_gone()
    {
        using var ui = new UiThread();
        using var gate = new ManualResetEventSlim();
        var disk = new LeftoverDisk { PurgeGate = gate, StopsWhenCancelled = false };
        var model = Model(new LeftoverNotes(Decrypted), disk);
        Run(model.StartAsync());
        Run(model.RetireCommand.ExecuteAsync(null));
        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => disk.Purges == 1);
        model.Answer(DialogChoice.Secondary);
        model.LaterCommand.Execute(null);
        Assert.IsFalse(model.HasBanner);

        gate.Set();
        UiThread.Until(() => !model.IsWorking);

        Assert.IsTrue(model.HasRemoved, "aucune autre bande : « Dossier retiré. » ne peut parler que de lui");
        Assert.IsFalse(model.IsConfirming);
    }

    [STATestMethod]
    public void An_unexpected_error_while_erasing_is_not_swallowed_and_leaves_the_window_usable()
    {
        using var ui = new UiThread();
        var caught = Unhandled();
        var fault = new InvalidOperationException("imprévue");
        var disk = new LeftoverDisk { PurgeFault = fault };
        var model = Model(new LeftoverNotes(Decrypted), disk);
        Run(model.StartAsync());
        Run(model.RetireCommand.ExecuteAsync(null));

        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => caught.Count > 0);

        Assert.AreSame(fault, caught.Single(), "remontée au fil de l'interface : l'application la consigne comme un arrêt inattendu");
        Assert.IsFalse(model.IsWorking, "la fenêtre n'est pas figée sur « Retrait… »");
        Assert.IsTrue(model.CanConfirm);
        Assert.IsTrue(model.RetireCommand.CanExecute(null));
        Assert.IsTrue(model.IsConfirming);
        Assert.AreSame(Decrypted, model.Current, "rien n'est oublié");
    }

    [STATestMethod]
    public void An_unexpected_error_while_counting_again_after_a_failure_is_not_swallowed()
    {
        using var ui = new UiThread();
        var caught = Unhandled();
        var disk = new LeftoverDisk();
        disk.Outcomes.Enqueue(new LeftoverPurge(LeftoverOutcome.Held, "fiche.md"));
        var model = Model(new LeftoverNotes(Decrypted), disk);
        Run(model.StartAsync());
        Run(model.RetireCommand.ExecuteAsync(null));
        var fault = new InvalidOperationException("imprévue");
        disk.MeasureFault = fault;

        model.Answer(DialogChoice.Primary);
        UiThread.Until(() => caught.Count > 0);

        Assert.AreSame(fault, caught.Single());
        Assert.IsFalse(model.IsWorking);
        Assert.AreEqual(LeftoverText.HeldOf("fiche.md"), model.Error, "l'échec reste dit");
    }

    [STATestMethod]
    public void An_unexpected_error_while_counting_from_the_button_is_not_swallowed()
    {
        using var ui = new UiThread();
        var caught = Unhandled();
        var fault = new InvalidOperationException("imprévue");
        var disk = new LeftoverDisk { MeasureFault = fault };
        var model = Model(new LeftoverNotes(Decrypted), disk);
        Run(model.StartAsync());

        // Comme le bouton : la commande est lancée sans être attendue.
        model.RetireCommand.Execute(null);
        UiThread.Until(() => caught.Count > 0);

        Assert.AreSame(fault, caught.Single());
        Assert.IsTrue(model.IsConfirming, "la fenêtre est ouverte, sans la ligne du compte");
        Assert.IsFalse(model.HasContents);
        Assert.IsTrue(model.CanConfirm, "elle répond");
    }

    [STATestMethod]
    public void An_unexpected_error_in_the_launch_round_is_not_swallowed()
    {
        using var ui = new UiThread();
        var caught = Unhandled();
        var fault = new InvalidOperationException("imprévue");
        var model = Model(new LeftoverNotes(Decrypted), new LeftoverDisk { CheckFault = fault });

        // Comme l'application au lancement : la tournée est lancée sans être attendue.
        model.Start();
        UiThread.Until(() => caught.Count > 0);

        Assert.AreSame(fault, caught.Single());
        Assert.IsFalse(model.HasBanner);

        // Sans erreur, la même tournée fait paraître la bande.
        var fine = Model(new LeftoverNotes(Decrypted), new LeftoverDisk());
        fine.Start();
        UiThread.Until(() => fine.HasBanner);
        Assert.AreSame(Decrypted, fine.Current);
        Assert.AreEqual(1, caught.Count);
    }

    [STATestMethod]
    public void The_banner_can_be_announced_again()
    {
        using var ui = new UiThread();
        var model = Model(new LeftoverNotes(Decrypted), new LeftoverDisk());
        Run(model.StartAsync());
        var announced = new List<string>();
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LeftoverConversionsViewModel.Announcement))
            {
                announced.Add(model.Announcement);
            }
        };

        model.AnnounceAgain();

        CollectionAssert.AreEqual(new[] { string.Empty, LeftoverText.BannerOf(Decrypted).Text }, announced, "vidée, puis redite : le lecteur d'écran l'entend de nouveau");
    }

    [STATestMethod]
    public void The_primary_button_without_an_asked_folder_only_closes()
    {
        using var ui = new UiThread();
        var disk = new LeftoverDisk();
        var model = Model(new LeftoverNotes(Decrypted), disk);
        Run(model.StartAsync());

        model.Answer(DialogChoice.Primary);

        Assert.IsFalse(model.IsConfirming);
        Assert.AreEqual(0, disk.Purges);
    }

    [TestMethod]
    public void The_sentence_of_the_banner_joins_its_three_pieces()
    {
        Assert.AreEqual("avant gras après", new LeftoverSentence("avant ", "gras", " après").Text);
    }

    internal static LeftoverConversionsViewModel Model(LeftoverNotes notes, LeftoverDisk disk, Action<string>? reveal = null) =>
        new(new ConversionLeftoverUseCases(notes, disk, NullLogger<ConversionLeftoverUseCases>.Instance)) { Reveal = reveal };

    internal static void Run(Task task)
    {
        UiThread.Until(() => task.IsCompleted, TimeSpan.FromSeconds(30));
        task.GetAwaiter().GetResult();
    }

    /// <summary>
    /// Les erreurs qui remontent au fil de l'interface, là où l'application les consigne comme un arrêt inattendu : notées ici, et
    /// tenues pour traitées, sans quoi elles arrêteraient l'essai.
    /// </summary>
    private static List<Exception> Unhandled()
    {
        var caught = new List<Exception>();
        Dispatcher.CurrentDispatcher.UnhandledException += (_, e) =>
        {
            caught.Add(e.Exception);
            e.Handled = true;
        };
        return caught;
    }

    /// <summary>
    /// La fenêtre de retrait telle que la pose la fenêtre de kyfRev : un dialogue destructif ouvert par le modèle, qui lui rend le
    /// bouton choisi, avec les transitions actives (les essais les coupent d'habitude), le temps de l'essai. Montrée, sa carte a
    /// fini d'arriver.
    /// </summary>
    private sealed class ShownDialog : IDisposable
    {
        private readonly Window _window;

        public ShownDialog(LeftoverConversionsViewModel model)
        {
            var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
            Dialog = new Dialog { DataContext = model, Content = "Ses fichiers seront effacés pour de bon.", IsDestructive = true };
            Dialog.SetBinding(Dialog.IsOpenProperty, new Binding(nameof(LeftoverConversionsViewModel.IsConfirming)) { Mode = BindingMode.OneWay });
            Dialog.SetBinding(Dialog.IsWorkingProperty, new Binding(nameof(LeftoverConversionsViewModel.IsWorking)) { Mode = BindingMode.OneWay });
            Dialog.SetBinding(Dialog.IsPrimaryEnabledProperty, new Binding(nameof(LeftoverConversionsViewModel.CanConfirm)) { Mode = BindingMode.OneWay });
            Dialog.Closed += (_, e) => model.Answer(e.Choice);
            _window = new Window { Content = Dialog, Left = -10000, Top = -10000, Width = 800, Height = 600, ShowActivated = false, ShowInTaskbar = false };
            _window.Resources.MergedDictionaries.Add(design.Dictionary);
            Transitions.Skip = false;
            _window.Show();
            TestShell.Flush();
            // Le temps de son arrivée, si elle en a fait une.
            Pause(600);
        }

        public Dialog Dialog { get; }

        /// <summary>Laisse passer le temps, le fil de l'interface tournant : les animations avancent.</summary>
        public static void Pause(int milliseconds)
        {
            var until = DateTime.UtcNow.AddMilliseconds(milliseconds);
            UiThread.Until(() => DateTime.UtcNow >= until);
        }

        public FrameworkElement Card => (FrameworkElement)Dialog.Template.FindName("Card", Dialog);

        /// <summary>Un clic sur le bouton principal.</summary>
        public void PressPrimary() =>
            ((Button)Dialog.Template.FindName(Dialog.PrimaryButtonPart, Dialog)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        public void Dispose()
        {
            Transitions.Skip = true;
            _window.Close();
        }
    }
}

/// <summary>Ce que ce poste a noté des dossiers de conversion, en mémoire.</summary>
internal sealed class LeftoverNotes(params ConversionLeftover[] noted) : IConversionNotes
{
    private readonly List<ConversionLeftover> _noted = [.. noted];
    private readonly Lock _lock = new();

    /// <inheritdoc/>
    public IReadOnlyList<ConversionLeftover> Noted
    {
        get
        {
            lock (_lock)
            {
                return ConversionLeftovers.Of(_noted).Items;
            }
        }
    }

    /// <inheritdoc/>
    public bool Note(string folder, string destination, ConversionKind kind, FolderIdentity? identity = null)
    {
        lock (_lock)
        {
            _noted.Add(new ConversionLeftover(folder, destination, kind, DateTimeOffset.Now) { Identity = identity });
            return true;
        }
    }

    /// <inheritdoc/>
    public void Forget(string folder)
    {
        lock (_lock)
        {
            _noted.RemoveAll(leftover => string.Equals(leftover.Folder, folder, StringComparison.OrdinalIgnoreCase));
        }
    }
}

/// <summary>
/// Le disque, simulé : l'état de chaque dossier (là par défaut), ce qu'il contient, et ce que rend chaque retrait (retiré par
/// défaut). Un retrait peut attendre qu'on le laisse finir ; un arrêt demandé entre-temps le rend arrêté.
/// </summary>
internal sealed class LeftoverDisk : IConversionLeftovers
{
    private int _purges;
    private int _measures;
    private int _measured;
    private volatile bool _cancelled;

    public Dictionary<string, LeftoverState> States { get; } = new(StringComparer.OrdinalIgnoreCase);

    public LeftoverContents? Contents { get; set; } = new(714, 188_323_020);

    public ConcurrentQueue<LeftoverPurge> Outcomes { get; } = new();

    public ManualResetEventSlim? PurgeGate { get; set; }

    public ManualResetEventSlim? MeasureGate { get; set; }

    /// <summary>Une erreur imprévue, levée par la vérification, le compte ou le retrait ; rien : ils se passent bien.</summary>
    public Exception? CheckFault { get; set; }

    /// <inheritdoc cref="CheckFault"/>
    public Exception? MeasureFault { get; set; }

    /// <inheritdoc cref="CheckFault"/>
    public Exception? PurgeFault { get; set; }

    public bool StopsWhenCancelled { get; set; } = true;

    public int Purges => Volatile.Read(ref _purges);

    public bool WasCancelled => _cancelled;

    public LeftoverState Check(ConversionLeftover leftover) =>
        CheckFault is { } fault ? throw fault : States.GetValueOrDefault(leftover.Folder, LeftoverState.Present);

    /// <summary>Les comptes commencés.</summary>
    public int Measures => Volatile.Read(ref _measures);

    /// <summary>Les comptes rendus.</summary>
    public int Measured => Volatile.Read(ref _measured);

    public LeftoverContents? Measure(ConversionLeftover leftover)
    {
        // La porte est prise avant d'être compté : l'essai qui voit le compte peut la retirer sans que ce compte l'ignore.
        var gate = MeasureGate;
        Interlocked.Increment(ref _measures);
        gate?.Wait(TimeSpan.FromSeconds(30));
        Interlocked.Increment(ref _measured);
        return MeasureFault is { } fault ? throw fault : Contents;
    }

    public LeftoverPurge Purge(ConversionLeftover leftover, CancellationToken cancellation = default)
    {
        Interlocked.Increment(ref _purges);
        PurgeGate?.Wait(TimeSpan.FromSeconds(30), CancellationToken.None);
        if (PurgeFault is { } fault)
        {
            throw fault;
        }
        if (cancellation.IsCancellationRequested)
        {
            _cancelled = true;
            if (StopsWhenCancelled)
            {
                return new LeftoverPurge(LeftoverOutcome.Stopped);
            }
        }
        return Outcomes.TryDequeue(out var outcome) ? outcome : new LeftoverPurge(LeftoverOutcome.Done);
    }
}
