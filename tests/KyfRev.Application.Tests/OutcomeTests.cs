using KyfRev.Application.Model;
using KyfRev.Application.Tests.Support;
using KyfRev.Application.UseCases;
using KyfRev.Infrastructure.Vault.Files;
using KyfRev.Infrastructure.Vault.Tests.Support;

namespace KyfRev.Application.Tests;

/// <summary>
/// Ce qu'un cas d'usage dit d'un refus : son message, comme avant, et sa cause, qui suit le refus jusqu'à l'interface. « Le coffre
/// est introuvable » ne se dit que s'il l'est.
/// </summary>
[TestClass]
public sealed class OutcomeTests
{
    [TestMethod]
    public void A_refusal_carries_its_message_and_its_cause_and_a_success_neither()
    {
        var done = Outcome.Of(3);
        Assert.IsTrue(done.Succeeded);
        Assert.AreEqual(3, done.Value);
        Assert.IsNull(done.Error);
        Assert.IsNull(done.Cause);
        Assert.ThrowsExactly<InvalidOperationException>(done.ToRefusal<string>);

        var plain = Outcome.Refused<int>("Non.");
        Assert.AreEqual(RefusalCause.Refused, plain.Cause, "sans précision, un refus est un refus");

        var held = Outcome.Refused<int>("Tenue.", RefusalCause.Held);
        Assert.IsFalse(held.Succeeded);
        Assert.AreEqual(("Tenue.", RefusalCause.Held), (held.Error, held.Cause));
        Assert.AreEqual("Tenue.", Assert.ThrowsExactly<InvalidOperationException>(() => held.Value).Message);

        var wider = held.ToRefusal<string>();
        Assert.AreEqual(("Tenue.", RefusalCause.Held), (wider.Error, wider.Cause), "l'étape refusée refuse le tout, pour la même raison");
    }

    [TestMethod]
    public void A_sheet_held_by_another_program_is_refused_for_that_cause_then_saved()
    {
        using var folder = new TestFolder();
        using var test = new TestApplication(FakeTime.AtLocal(2026, 12, 17, 18, 42));
        Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);
        var id = test.App.Sheets.Create("Réseau", "Routage OSPF", null).Value;
        var read = test.App.Sheets.Open(id).Value;

        using (new FileStream(Path.Combine(folder.Vault, "fiches", "Réseau", "Routage OSPF.md"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.AreEqual(RefusalCause.Held, test.App.Editing.Save(id, "Après.\n", read.Fingerprint, 1).Cause);
        }

        Assert.IsInstanceOfType<SheetSaved>(test.App.Editing.Save(id, "Après.\n", read.Fingerprint, 1).Value);
    }

    [TestMethod]
    public void A_folder_that_moved_is_a_refusal_not_a_lost_vault()
    {
        using var folder = new TestFolder();
        using var test = new TestApplication(FakeTime.AtLocal(2026, 12, 17, 18, 42));
        Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);
        var id = test.App.Sheets.Create("Réseau", "Routage OSPF", null).Value;
        var read = test.App.Sheets.Open(id).Value;
        var schemas = new KyfRev.Modules.Schemas.SchemaUseCases(test.App.Host);
        var schema = schemas.Create("{\"format\": 2, \"titre\": \"Réseau du site\", \"equipements\": []}").Value;

        // Le dossier de la fiche a été déplacé, et le schéma effacé, hors de kyfRev : le coffre, lui, est bien là.
        Directory.Move(Path.Combine(folder.Vault, "fiches", "Réseau"), folder.PathOf("Ailleurs"));
        File.Delete(Path.Combine(folder.Vault, "schemas", schema.Id + ".json"));

        Assert.AreEqual(RefusalCause.Refused, test.App.Editing.Save(id, "Après.\n", read.Fingerprint, 1).Cause);
        Assert.AreEqual(RefusalCause.Refused, schemas.Save(schema.Id, schema.Text, schema.Fingerprint).Cause);
        Assert.AreEqual((VaultHost.NoVaultOpen, RefusalCause.Refused), Closed());

        static (string?, RefusalCause?) Closed()
        {
            using var host = new VaultHost();
            var refused = host.Use(_ => 1);
            return (refused.Error, refused.Cause);
        }
    }

    /// <summary>Un échec dont le code peut vouloir dire que le coffre a disparu.</summary>
    private sealed class Suspicion : OperationException
    {
        public Suspicion()
            : this("Le réseau a trébuché.")
        {
        }

        public Suspicion(string message)
            : base(message)
        {
        }

        public Suspicion(string message, Exception innerException)
            : base(message, innerException)
        {
        }

        public RefusalCause Suspected { get; init; }

        public override RefusalCause Cause => Suspected;
    }

    [TestMethod]
    public void A_network_that_stumbles_does_not_make_a_vault_still_there_a_lost_one()
    {
        using var folder = new TestFolder();
        using var test = new TestApplication(FakeTime.AtLocal(2026, 12, 17, 18, 42));
        Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);

        var refused = test.App.Host.Use<int>(_ => throw new Suspicion { Suspected = RefusalCause.Unreachable });

        Assert.AreEqual(("Le réseau a trébuché.", RefusalCause.Refused), (refused.Error, refused.Cause));
        Assert.AreEqual(RefusalCause.Held, test.App.Host.Use<int>(_ => throw new Suspicion { Suspected = RefusalCause.Held }).Cause);
    }

    /// <summary>Seul : pendant que le lecteur est débranché, un autre essai prendrait sa lettre.</summary>
    [TestMethod]
    [DoNotParallelize]
    public async Task A_vault_whose_disk_is_unplugged_says_so_and_takes_the_text_once_plugged_back()
    {
        using var folder = new TestFolder();
        Directory.CreateDirectory(folder.Root);
        var drive = FileLinks.Subst(folder.Root) ?? throw new AssertInconclusiveException("Aucune lettre de lecteur n'est libre.");
        try
        {
            using var test = new TestApplication(FakeTime.AtLocal(2026, 12, 17, 18, 42));
            Assert.IsNull(test.App.Vaults.Create(Path.Combine(drive.Root, "Coffre")).OpenError);
            var id = test.App.Sheets.Create(null, "Routage OSPF", null).Value;
            var read = test.App.Sheets.Open(id).Value;
            var schemas = new KyfRev.Modules.Schemas.SchemaUseCases(test.App.Host);
            var schema = schemas.Create("{\"format\": 2, \"titre\": \"Réseau du site\", \"equipements\": []}").Value;

            drive.Dispose();
            Assert.AreEqual(RefusalCause.Unreachable, test.App.Editing.Save(id, "Après.\n", read.Fingerprint, 1).Cause);
            Assert.AreEqual(RefusalCause.Unreachable, schemas.Save(schema.Id, schema.Text, schema.Fingerprint).Cause);
            // Le texte gardé à part l'est dans le coffre : sans lui, rien ne se garde, et rien n'est tenu pour effacé.
            Assert.AreEqual(RefusalCause.Unreachable, test.App.Editing.KeepApart(id, "Après.\n", read.Fingerprint).Cause);
            Assert.AreEqual(RefusalCause.Unreachable, test.App.Editing.ForgetKept(id).Cause);
            Assert.AreEqual(RefusalCause.Unreachable, (await test.App.Editing.SetKeptAsideAsync(id, "Après.\n", null, mustKeep: true).ConfigureAwait(false)).Cause);

            drive = FileLinks.Subst(folder.Root)!;
            Assert.IsInstanceOfType<SheetSaved>(test.App.Editing.Save(id, "Après.\n", read.Fingerprint, 1).Value);
        }
        finally
        {
            drive.Dispose();
        }
    }

    [TestMethod]
    public void A_file_from_elsewhere_tells_why_it_could_not_be_written()
    {
        using var folder = new TestFolder();
        var path = folder.PathOf("cours.md");
        File.WriteAllText(path, "# Cours\n");
        var files = new OutsideFileUseCases(new OutsideFiles());
        var fingerprint = files.Open(path).Value.Fingerprint;

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Assert.AreEqual(RefusalCause.Held, files.Save(path, "Suite.\n", fingerprint).Cause);
        }

        Assert.IsInstanceOfType<SheetSaved>(files.Save(path, "Suite.\n", fingerprint).Value);
    }

    [TestMethod]
    public void A_term_is_written_in_the_lexicon_once_even_when_its_definition_is_tried_again()
    {
        using var folder = new TestFolder();
        using var test = new TestApplication(FakeTime.AtLocal(2026, 12, 17, 18, 42));
        Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);
        var sheets = test.App.Sheets;
        var biology = new LexiconTarget("Biologie");

        var mine = sheets.WriteInLexicon(biology, "Apoptose", "Mort cellulaire.").Value;
        var id = mine.SheetId;
        Assert.AreEqual("- **Apoptose** : Mort cellulaire.", mine.Line, "écrite par cet essai");
        Assert.AreEqual(new LexiconEntry(id, null), sheets.WriteInLexicon(biology, " Apoptose ", "Mort cellulaire.").Value, "déjà là : rien n'est écrit, et elle n'est pas à lui");
        Assert.AreEqual(new LexiconEntry(id, null), sheets.WriteInLexicon(biology, "Apoptose", "Mort cellulaire.", mine).Value, "sa propre ligne, inchangée, reste");
        Assert.AreEqual("## Lexique\n\n- **Apoptose** : Mort cellulaire.\n", sheets.Open(id).Value.Body.TrimStart('\n'));

        // Une autre explication est une autre ligne, comme avant ; et la même ligne, hors de la section, ne compte pas.
        var other = sheets.WriteInLexicon(biology, "Apoptose", "Une autre.").Value;
        Assert.AreEqual(new LexiconEntry(id, "- **Apoptose** : Une autre."), other);
        StringAssert.Contains(sheets.Open(id).Value.Body, "- **Apoptose** : Une autre.", StringComparison.Ordinal);
        Assert.IsFalse(KyfRev.Application.Text.Lexicon.Has("- **Apoptose** : Mort.\n\n## Lexique\r\n\r\n- **Gène** : g.\r\n\r\n## Suite\r\n- **Zygote** : z.\r\n", "Apoptose", "Mort."));
        Assert.IsFalse(KyfRev.Application.Text.Lexicon.Has("## Lexique\r\n\r\n- **Gène** : g.\r\n\r\n## Suite\r\n- **Zygote** : z.\r\n", "Zygote", "z."));
        Assert.IsTrue(KyfRev.Application.Text.Lexicon.Has("## Lexique\r\n\r\n- **Gène** : g.\r\n\r\n## Suite\r\n", "Gène", "g."), "les fins de ligne de Windows aussi");
    }

    [TestMethod]
    public void A_term_retouched_after_a_refusal_replaces_only_the_line_it_wrote()
    {
        using var folder = new TestFolder();
        using var test = new TestApplication(FakeTime.AtLocal(2026, 12, 17, 18, 42));
        Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);
        var sheets = test.App.Sheets;
        var biology = new LexiconTarget("Biologie");
        var mine = sheets.WriteInLexicon(biology, "Zygote", "Une cellule.").Value;
        var id = mine.SheetId;
        string Body() => sheets.Open(id).Value.Body.TrimStart('\n');

        // Retouchée, la ligne qu'il a écrite laisse la place à la nouvelle, même si le terme change ; le texte autour ne bouge pas.
        Assert.AreEqual(id, sheets.WriteInLexicon(biology, "Gène", "Un segment.").Value.SheetId);
        var retouched = sheets.WriteInLexicon(biology, "Zygote", "La première cellule.", mine).Value;
        Assert.AreEqual(new LexiconEntry(id, "- **Zygote** : La première cellule."), retouched);
        Assert.AreEqual("## Lexique\n\n- **Gène** : Un segment.\n- **Zygote** : La première cellule.\n", Body());
        var renamed = sheets.WriteInLexicon(biology, "Œuf", "La première cellule.", retouched).Value;
        Assert.AreEqual("## Lexique\n\n- **Gène** : Un segment.\n- **Œuf** : La première cellule.\n", Body());

        // Changée depuis, la ligne n'est plus à lui : elle reste, et la sienne s'ajoute, comme pour toute autre.
        var body = sheets.Open(id).Value;
        Assert.IsTrue(test.App.Editing.Save(id, body.Body.Replace("La première cellule.", "La première cellule, retouchée à la main.", StringComparison.Ordinal), body.Fingerprint, 1).Succeeded);
        Assert.AreEqual("- **Œuf** : Une cellule.", sheets.WriteInLexicon(biology, "Œuf", "Une cellule.", renamed).Value.Line);
        Assert.AreEqual("## Lexique\n\n- **Gène** : Un segment.\n- **Œuf** : La première cellule, retouchée à la main.\n- **Œuf** : Une cellule.\n", Body());

        // Sa ligne, si l'utilisateur en a déjà une pareille, ne s'écrit pas deux fois : la sienne s'en va.
        var twice = sheets.WriteInLexicon(biology, "Œuf", "La première cellule, retouchée à la main.", new LexiconEntry(id, "- **Œuf** : Une cellule.")).Value;
        Assert.AreEqual(new LexiconEntry(id, null), twice);
        Assert.AreEqual("## Lexique\n\n- **Gène** : Un segment.\n- **Œuf** : La première cellule, retouchée à la main.\n", Body());

        // Celle d'un autre lexique, ou d'une autre fiche, n'est pas touchée ; l'aperçu montre ce qui serait fait.
        Assert.HasCount(3, sheets.PreviewLexicon(biology, "Œuf", "Neuve.", new LexiconEntry(id, "- **Œuf** : La première cellule, retouchée à la main.")).Value.Around);
        StringAssert.DoesNotMatch(sheets.PreviewLexicon(biology, "Œuf", "Neuve.", new LexiconEntry(id, "- **Œuf** : La première cellule, retouchée à la main.")).Value.Body, new System.Text.RegularExpressions.Regex("retouchée"));
        StringAssert.Contains(sheets.PreviewLexicon(biology, "Œuf", "Neuve.", new LexiconEntry("f_autre", "- **Œuf** : La première cellule, retouchée à la main.")).Value.Body, "retouchée", StringComparison.Ordinal);
        Assert.IsNull(KyfRev.Application.Text.Lexicon.Without("- **Œuf** : x.\n## Lexique\n", "- **Œuf** : x."), "hors de la section, ce n'est pas une ligne du lexique");
        Assert.AreEqual("## Lexique\r\n\r\n## Suite\r\n", KyfRev.Application.Text.Lexicon.Without("## Lexique\r\n\r\n- **Œuf** : x.\r\n## Suite\r\n", "- **Œuf** : x."));
    }

    [TestMethod]
    public void A_message_is_told_elsewhere_only_when_it_is_a_rule_of_kyfrev()
    {
        using var folder = new TestFolder();
        using var test = new TestApplication(FakeTime.AtLocal(2026, 12, 17, 18, 42));
        Assert.IsFalse(Outcome.Refused<int>("Non.").IsRule, "sans précision, un message ne se redit pas");
        Assert.IsTrue(Outcome.Refused<int>("Non.", isRule: true).ToRefusal<string>().IsRule);
        Assert.IsTrue(test.App.Sheets.Open("f_inconnue").IsRule, VaultHost.NoVaultOpen);

        Assert.IsNull(test.App.Vaults.Create(folder.Vault).OpenError);
        var id = test.App.Sheets.Create("Réseau", "Routage OSPF", null).Value;
        var read = test.App.Sheets.Open(id).Value;
        Assert.IsTrue(test.App.Sheets.Open("f_inconnue").IsRule, "une règle du coffre");
        using (new FileStream(Path.Combine(folder.Vault, "fiches", "Réseau", "Routage OSPF.md"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.IsFalse(test.App.Editing.Save(id, "Après.\n", read.Fingerprint, 1).IsRule, "le disque, qui nomme le fichier");
        }
        var files = new OutsideFileUseCases(new OutsideFiles());
        Assert.IsFalse(files.Open(folder.PathOf("absent.md")).IsRule);
    }

    [TestMethod]
    public void The_journal_keeps_the_nature_of_a_refusal_never_its_message()
    {
        const string path = @"C:\Users\Quelqu'un\Mon coffre\fiches\Mitose.md";
        var plain = new RefusedException($"« {path} » refusé.");
        Assert.AreEqual("RefusedException", plain.Nature, "sans précision, le nom du type");
        Assert.AreEqual("RefusedException", VaultUseCases.NatureOf(plain));

        // L'erreur d'origine se dit par son type et son code, comme Windows le pose : jamais par sa phrase.
        var held = new RefusedException($"« {path} » tenu.", new IOException($"« {path} » est utilisé par un autre processus.", unchecked((int)0x80070020)));
        Assert.AreEqual("RefusedException, IOException 0x80070020", VaultUseCases.NatureOf(held));
    }

    [TestMethod]
    public void The_vault_says_it_is_busy_only_while_an_operation_holds_it()
    {
        using var host = new VaultHost();
        using var vault = System.Reflection.DispatchProxy.Create<KyfRev.Application.Ports.IVault, WatchedVault>();
        host.Replace(vault);
        Assert.IsFalse(host.IsBusy, "rien ne le tient");

        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holding = Task.Run(() => host.Use(_ =>
        {
            started.Set();
            release.Wait(TimeSpan.FromSeconds(10));
        }));
        Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(10)));
        Assert.IsTrue(host.IsBusy, "un gros import le tient : un enregistrement l'attendrait");

        release.Set();
        Assert.IsTrue(holding.Wait(TimeSpan.FromSeconds(10)));
        Assert.IsFalse(host.IsBusy, "rendu");

        ((WatchedVault)(object)vault).Failure = new Suspicion();
        Assert.IsFalse(host.Use<int>(opened => opened.SheetList().Count).Succeeded);
        Assert.IsFalse(host.IsBusy, "rendu aussi après un refus");
    }

    /// <summary>Écrits par mégarde dans le journal, ils n'y mettraient ni le texte ni le titre d'une fiche.</summary>
    [TestMethod]
    public void What_is_kept_apart_is_written_without_its_text_nor_its_title()
    {
        var kept = new KyfRev.Application.Model.KeptText("f_a", "Mitose", "Un secret.", "sha256:aa", DateTimeOffset.UnixEpoch, SheetChanged: true);

        Assert.AreEqual("f_a", kept.ToString());
        Assert.AreEqual("1, 1", new KyfRev.Application.Model.KeptReturn(["Mitose"], [kept]).ToString());
    }

    [TestMethod]
    public async Task What_is_promised_to_a_busy_vault_is_done_before_what_was_already_waiting()
    {
        using var host = new VaultHost();
        using var vault = System.Reflection.DispatchProxy.Create<KyfRev.Application.Ports.IVault, WatchedVault>();
        host.Replace(vault);
        var order = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var holding = Task.Run(() => host.Use(_ =>
        {
            started.Set();
            release.Wait(TimeSpan.FromSeconds(10));
            // Une opération qui en appelle une autre ne s'interrompt pas pour une promesse.
            host.Use(_ => order.Enqueue("longue"));
        }));
        Assert.IsTrue(started.Wait(TimeSpan.FromSeconds(10)));
        var waiting = Task.Run(() => host.Use(_ => order.Enqueue("attendait")));

        var promised = host.UseSoonAsync(_ => order.Enqueue("promise"));

        Assert.IsFalse(promised.IsCompleted, "l'appel, lui, est revenu");
        release.Set();
        Assert.IsTrue((await promised.ConfigureAwait(false)).Succeeded);
        await Task.WhenAll(holding, waiting).ConfigureAwait(false);
        Assert.AreEqual("longue, promise, attendait", string.Join(", ", order));
    }

    [TestMethod]
    public async Task What_is_promised_to_a_vault_is_done_before_it_closes_and_refused_after()
    {
        using var host = new VaultHost();
        using var vault = System.Reflection.DispatchProxy.Create<KyfRev.Application.Ports.IVault, WatchedVault>();
        host.Replace(vault);
        KyfRev.Application.Ports.IVault? received = null;
        Task<Outcome<Done>> promised = null!;
        host.Use(_ => promised = host.UseSoonAsync(opened => received = opened));
        host.Dispose();
        Assert.IsTrue((await promised.ConfigureAwait(false)).Succeeded);
        Assert.AreSame(vault, received);

        var late = await host.UseSoonAsync(_ => Assert.Fail("plus de coffre")).ConfigureAwait(false);

        Assert.AreEqual((VaultHost.NoVaultOpen, true), (late.Error, late.IsRule));
    }

    [TestMethod]
    public async Task A_promise_that_fails_tells_only_the_one_who_waits_for_it()
    {
        using var host = new VaultHost();
        using var vault = System.Reflection.DispatchProxy.Create<KyfRev.Application.Ports.IVault, WatchedVault>();
        host.Replace(vault);

        var refused = await host.UseSoonAsync(_ => throw new Suspicion { Suspected = RefusalCause.Held }).ConfigureAwait(false);
        Assert.AreEqual(RefusalCause.Held, refused.Cause);
        var broken = host.UseSoonAsync(_ => throw new InvalidOperationException("inattendue"));
        Assert.IsTrue(host.Use(_ => 1).Succeeded);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => broken).ConfigureAwait(false);
    }

    [TestMethod]
    public void The_vault_is_given_back_before_asking_whether_it_is_still_there()
    {
        using var host = new VaultHost();
        using var vault = System.Reflection.DispatchProxy.Create<KyfRev.Application.Ports.IVault, WatchedVault>();
        var watched = (WatchedVault)(object)vault;
        watched.Failure = new Suspicion { Suspected = RefusalCause.Unreachable };
        // Un partage réseau disparu met des secondes à le dire : pendant ce temps, une autre opération passe.
        watched.Look = () => Task.Run(() => host.Use(_ => 1).Succeeded).Wait(TimeSpan.FromSeconds(10));
        host.Replace(vault);

        var refused = host.Use<int>(opened => opened.SheetList().Count);

        Assert.IsTrue(watched.Free, "le coffre était rendu");
        Assert.AreEqual(RefusalCause.Refused, refused.Cause, "il est toujours là : un dossier manque, pas le coffre");
    }
}

/// <summary>
/// Le coffre d'un essai, dont la vérification « toujours là ? » regarde si le coffre est libre pendant qu'elle se fait ; tout le
/// reste échoue. L'interface, très longue, n'est pas écrite : <see cref="System.Reflection.DispatchProxy"/> la fabrique en
/// héritant de cette classe, qui ne peut donc pas être scellée.
/// </summary>
public class WatchedVault : System.Reflection.DispatchProxy
{
    /// <summary>Ce que fait la vérification ; ce qu'elle rend dit si le coffre était libre pendant ce temps.</summary>
    public Func<bool>? Look { get; set; }

    /// <summary>Le coffre était libre pendant la vérification.</summary>
    public bool Free { get; private set; }

    /// <summary>L'échec de toute autre opération.</summary>
    public Exception? Failure { get; set; }

    /// <inheritdoc/>
    protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
    {
        "get_IsReachable" => Free = Look!(),
        "get_Root" => "Coffre",
        "Dispose" => null,
        _ => throw Failure!,
    };
}
