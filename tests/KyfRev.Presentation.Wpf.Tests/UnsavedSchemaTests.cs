using System.IO;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Schemas;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Ce que la vue « Schémas réseau » dit du schéma ouvert quand il n'a pas pu s'enregistrer. L'application le sait par les appels
/// de l'îlot : figé, il ne pourrait plus le dire lui-même.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class UnsavedSchemaTests
{
    private static bool Wait(Task<bool> task)
    {
        UiThread.Until(() => task.IsCompleted, TimeSpan.FromSeconds(30));
        return task.Result;
    }

    private static FileStream Hold(string file) => new(file, FileMode.Open, FileAccess.Read, FileShare.Read);

    private static string SchemaText(string id, string title) => $"{{\"format\": 2, \"id\": \"{id}\", \"titre\": \"{title}\", \"equipements\": []}}";

    /// <summary>Un appel de l'îlot ; vrai s'il a abouti.</summary>
    private static async Task<bool> CallAsync(SchemaBridge bridge, string method, params JsonNode[] args)
    {
        var call = new JsonObject { ["kind"] = "call", ["id"] = 1, ["method"] = method, ["args"] = new JsonArray(args) };
        return JsonNode.Parse((await bridge.ReceiveAsync(call.ToJsonString()))!)!["ok"]!.GetValue<bool>();
    }

    [TestMethod]
    public async Task The_bridge_follows_the_schema_open_in_the_editor()
    {
        using var vaults = new TestVaults(AppMode.Development);
        vaults.App.Vaults.Create(vaults.PathOf("Coffre"));
        var schemas = new SchemaUseCases(vaults.App.Host);
        var site = schemas.Create(SchemaText(string.Empty, "Réseau du site")).Value;
        var other = schemas.Create(SchemaText(string.Empty, "Étage 2")).Value;
        var told = new List<bool>();
        var bridge = new SchemaBridge(schemas, vaults.Picker, () => null, _ => { }) { Editing = told.Add };
        Assert.IsFalse(bridge.HasOpenSchema, "un îlot préparé d'avance n'a rien d'ouvert");

        // La liste lit, et renomme : rien n'est ouvert pour autant.
        Assert.IsTrue(await CallAsync(bridge, "lireSchema", site.Id));
        Assert.IsFalse(await CallAsync(bridge, "enregistrerSchema", other.Id, "pas du JSON", other.Fingerprint));
        Assert.IsFalse(bridge.HasOpenSchema);
        Assert.IsNull(bridge.LastRefusal);
        Assert.IsTrue(bridge.WhenWritten.IsCompleted);

        Assert.IsTrue(await CallAsync(bridge, "editerSchema", true));
        Assert.IsTrue(bridge.HasOpenSchema);
        Assert.AreEqual(string.Empty, bridge.OpenTitle);
        Assert.IsTrue(await CallAsync(bridge, "lireSchema", site.Id));
        Assert.IsTrue(await CallAsync(bridge, "lireSchema", other.Id));
        Assert.AreEqual("Réseau du site", bridge.OpenTitle, "le premier lu est celui de l'éditeur, pas celui dont il prend des pages");

        // Un refus du schéma ouvert se retient ; celui d'un autre, non.
        using (Hold(Path.Combine(vaults.PathOf("Coffre"), "schemas", site.Id + ".json")))
        {
            Assert.IsFalse(await CallAsync(bridge, "enregistrerSchema", site.Id, SchemaText(site.Id, "Réseau du site, v2"), site.Fingerprint));
        }
        Assert.AreEqual(RefusalCause.Held, bridge.LastRefusal!.Value.Cause);
        Assert.AreEqual("Réseau du site, v2", bridge.OpenTitle, "son nouveau titre, même refusé");
        Assert.IsFalse(await CallAsync(bridge, "creerSchema", "pas du JSON"));
        Assert.IsTrue(await CallAsync(bridge, "creerSchema", SchemaText(string.Empty, "Une page détachée")));
        Assert.AreEqual(RefusalCause.Held, bridge.LastRefusal!.Value.Cause);
        Assert.AreEqual("Réseau du site, v2", bridge.OpenTitle);
        Assert.IsFalse(bridge.IsWriting);
        Assert.IsTrue(await CallAsync(bridge, "enregistrerSchema", site.Id, SchemaText(site.Id, "Réseau du site, v2"), site.Fingerprint));
        Assert.IsNull(bridge.LastRefusal);

        // Un autre schéma prend la place du premier : le nouvel éditeur s'ouvre avant que l'ancien ne se ferme.
        Assert.IsTrue(await CallAsync(bridge, "editerSchema", true));
        Assert.IsTrue(await CallAsync(bridge, "lireSchema", other.Id));
        Assert.IsTrue(await CallAsync(bridge, "editerSchema", false));
        Assert.IsTrue(bridge.HasOpenSchema);
        Assert.AreEqual("Étage 2", bridge.OpenTitle);

        // Fermé pour de bon, et une fois de trop.
        Assert.IsTrue(await CallAsync(bridge, "editerSchema", false));
        Assert.IsFalse(bridge.HasOpenSchema);
        Assert.AreEqual(string.Empty, bridge.OpenTitle, "fermé, son titre s'oublie");
        Assert.IsTrue(await CallAsync(bridge, "editerSchema", false));
        Assert.IsTrue(await CallAsync(bridge, "editerSchema", true));
        Assert.IsTrue(bridge.HasOpenSchema, "une fermeture de trop ne compte pas");

        // Un ancien format : le schéma naît au premier enregistrement, sans avoir été lu.
        Assert.IsTrue(await CallAsync(bridge, "creerSchema", SchemaText(string.Empty, "Ancien plan")));
        Assert.AreEqual("Ancien plan", bridge.OpenTitle);
        Assert.IsTrue(await CallAsync(bridge, "lireSchema", site.Id));
        Assert.AreEqual("Ancien plan", bridge.OpenTitle);

        Assert.IsFalse(await CallAsync(bridge, "editerSchema", "oui"));
        Assert.HasCount(6, told, "un appel mal formé n'arrive pas à la fenêtre");
    }

    [TestMethod]
    public async Task A_schema_that_cannot_be_read_leaves_an_unnamed_editor()
    {
        using var vaults = new TestVaults(AppMode.Development);
        vaults.App.Vaults.Create(vaults.PathOf("Coffre"));
        var bridge = new SchemaBridge(new SchemaUseCases(vaults.App.Host), vaults.Picker, () => null, _ => { });

        Assert.IsTrue(await CallAsync(bridge, "editerSchema", true));
        Assert.IsFalse(await CallAsync(bridge, "lireSchema", "s_01M6A2PRES3NTAT10NWPF0TE5T"));

        Assert.IsTrue(bridge.HasOpenSchema);
        Assert.AreEqual(string.Empty, bridge.OpenTitle);
    }

    [TestMethod]
    public void The_title_of_a_schema_is_read_without_trusting_it()
    {
        Assert.AreEqual("Réseau du site", SchemaBridge.TitleOf(SchemaText("s_1", "Réseau du site")));
        foreach (var text in new[] { "{}", "[]", "pas du JSON", "{\"titre\": 3}", string.Empty, "{\"titre\": \"Plan \\ud83d\"}" })
        {
            Assert.IsNull(SchemaBridge.TitleOf(text), text);
        }
    }

    [TestMethod]
    public async Task A_schema_whose_title_was_cut_in_an_emoji_opens_and_saves_as_before()
    {
        using var vaults = new TestVaults(AppMode.Development);
        vaults.App.Vaults.Create(vaults.PathOf("Coffre"));
        var schemas = new SchemaUseCases(vaults.App.Host);
        var bridge = new SchemaBridge(schemas, vaults.Picker, () => null, _ => { });
        // Écrit par un autre outil, son titre a gardé la moitié d'un émoji : il ne se lit pas comme un titre.
        var id = schemas.Create(SchemaText(string.Empty, "Plan")).Value.Id;
        var cut = SchemaText(id, "Plan \\ud83d");
        await File.WriteAllTextAsync(Path.Combine(vaults.PathOf("Coffre"), "schemas", id + ".json"), cut);

        Assert.IsTrue(await CallAsync(bridge, "editerSchema", true));
        Assert.IsTrue(await CallAsync(bridge, "lireSchema", id), "il s'ouvre, comme avant");
        Assert.AreEqual(string.Empty, bridge.OpenTitle, "sans nom, faute de se lire");
        var read = schemas.Read(id).Value;

        // Tel quel, le coffre le refuse, comme avant, avec sa propre phrase ; son titre corrigé, il s'enregistre.
        Assert.IsFalse(await CallAsync(bridge, "enregistrerSchema", id, cut, read.Fingerprint));
        StringAssert.StartsWith(bridge.LastRefusal!.Value.Error, "Schéma réseau refusé", StringComparison.Ordinal);
        Assert.IsTrue(await CallAsync(bridge, "enregistrerSchema", id, SchemaText(id, "Plan 🛜"), read.Fingerprint));
        Assert.IsNull(bridge.LastRefusal);
        Assert.AreEqual("Plan 🛜", bridge.OpenTitle);
    }

    [TestMethod]
    public async Task A_schema_view_without_its_island_still_says_something_is_left()
    {
        using var vaults = new TestVaults(AppMode.Development);
        using var page = new SchemasPageViewModel(new SchemaUseCases(vaults.App.Host), vaults.Picker, new FakeOpener(), FakeEnvironment.WebData);
        Assert.IsTrue(await page.LeaveAsync());
        Assert.IsEmpty(page.Unsaved);

        page.FinishIsland = () => Task.FromResult(false);
        Assert.IsFalse(await page.LeaveAsync());
        Assert.AreEqual(new Unsaved(UnsavedKind.Schema, string.Empty, UnsavedCause.Refused), page.Unsaved.Single(), "faux, la vue nomme toujours quelque chose, même sans nom");
        page.ReturnTo(page.Unsaved[0]);

        page.FinishIsland = () => Task.FromResult(true);
        Assert.IsTrue(await page.LeaveAsync());
        Assert.IsEmpty(page.Unsaved);
    }

    /// <summary>La vue et son îlot, dans le vrai moteur web, sur un coffre qui a deux schémas.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly UiThread _ui = new();
        private readonly TestVaults _vaults = new(AppMode.Development);
        private readonly Window _window;

        public Scene()
        {
            _vaults.App.Vaults.Create(_vaults.PathOf("Coffre"));
            Schemas = new SchemaUseCases(_vaults.App.Host);
            Site = Schemas.Create(SchemaText(string.Empty, "Réseau du site")).Value.Id;
            Floor = Schemas.Create(SchemaText(string.Empty, "Étage 2")).Value.Id;
            Model = new SchemasPageViewModel(Schemas, _vaults.Picker, new FakeOpener(), FakeEnvironment.WebData);
            Page = new SchemasPage { DataContext = Model, Width = 1300, Height = 860 };
            _window = new Window { Content = new Canvas { Children = { Page } }, Left = -10000, Top = -10000, Width = 1300, Height = 900, ShowActivated = false, ShowInTaskbar = false };
            _window.Resources.MergedDictionaries.Add(new TestShell().Design.Dictionary);
            _window.Show();
            TestShell.Flush();
            UiThread.Until(() => Page.Island?.IsReady == true, TimeSpan.FromMinutes(2));
            Island = Page.Island!;
        }

        public SchemaUseCases Schemas { get; }

        public string Site { get; }

        public string Floor { get; }

        public SchemasPageViewModel Model { get; }

        public SchemasPage Page { get; }

        public SchemaIsland Island { get; }

        public VaultHold Busy() => new(_vaults.App);

        public string FileOf(string id) => Path.Combine(_vaults.PathOf("Coffre"), "schemas", id + ".json");

        public string Script(string expression)
        {
            var run = Island.RunScriptAsync(expression);
            UiThread.Until(() => run.IsCompleted);
            return run.Result;
        }

        /// <summary>Ouvre l'éditeur sur ce schéma, et attend que l'application le sache.</summary>
        public void Open(string id, string title)
        {
            Model.OpenFrom(id, () => { });
            UiThread.Until(() => Script($"document.querySelector('dialog[open] input.titre')?.value === '{title}'") == "true", TimeSpan.FromSeconds(20));
            UiThread.Until(() => Island.Bridge.OpenTitle == title);
            Assert.IsTrue(Island.Bridge.HasOpenSchema);
        }

        /// <summary>
        /// Ce que la page demande d'elle-même : ici, d'enregistrer depuis la liste un schéma qu'elle a déjà relu. La lecture se fait
        /// avant, comme dans la liste : faite pendant que le coffre est occupé, elle attendrait qu'il se libère, et l'écriture
        /// ne trouverait plus rien à attendre.
        /// </summary>
        public void SaveFromTheList(SchemaDocument read, string title)
        {
            var call = new JsonObject { ["kind"] = "call", ["id"] = 9001, ["method"] = "enregistrerSchema", ["args"] = new JsonArray(read.Id, SchemaText(read.Id, title), read.Fingerprint) };
            Script($"chrome.webview.postMessage({call.ToJsonString()})");
        }

        /// <summary>Écrit le titre du schéma, sans quitter son champ.</summary>
        public void Write(string title) =>
            Script($"(() => {{ const champ = document.querySelector('dialog[open] input.titre'); champ.focus(); champ.value = '{title}'; champ.dispatchEvent(new Event('input', {{ bubbles: true }})); return true; }})()");

        public void Dispose()
        {
            _window.Close();
            Model.Dispose();
            _vaults.Dispose();
            _ui.Dispose();
        }
    }

    [EngineTest]
    public void The_schema_open_in_the_editor_says_what_it_keeps_and_why()
    {
        using var scene = new Scene();
        Assert.IsFalse(scene.Island.Bridge.HasOpenSchema, "la liste n'est pas un schéma ouvert");
        Assert.IsTrue(Wait(scene.Model.LeaveAsync()));
        scene.Open(scene.Site, "Réseau du site");

        // Tenu par un autre programme : il le dit, sous son nouveau titre, puis s'enregistre dès qu'il est rendu.
        scene.Write("Réseau du site, v2");
        using (Hold(scene.FileOf(scene.Site)))
        {
            Assert.IsFalse(Wait(scene.Model.LeaveAsync()));
            Assert.AreEqual(new Unsaved(UnsavedKind.Schema, "Réseau du site, v2", UnsavedCause.Held), scene.Model.Unsaved.Single());
            Assert.IsFalse(Wait(scene.Model.LeaveAsync()), "retenté, toujours tenu");
        }
        Assert.IsTrue(Wait(scene.Model.LeaveAsync()));
        Assert.IsEmpty(scene.Model.Unsaved);
        StringAssert.Contains(scene.Schemas.Read(scene.Site).Value.Text, "Réseau du site, v2", StringComparison.Ordinal);

        // Changé ailleurs : c'est un conflit, qu'un nouvel essai ne tranche pas.
        var disk = scene.Schemas.Read(scene.Site).Value;
        Assert.IsInstanceOfType<SheetSaved>(scene.Schemas.Save(scene.Site, disk.Text.Replace("v2", "ailleurs", StringComparison.Ordinal), disk.Fingerprint).Value);
        scene.Write("Réseau du site, v3");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            Assert.IsFalse(Wait(scene.Model.LeaveAsync()));
            Assert.AreEqual(new Unsaved(UnsavedKind.Schema, "Réseau du site, v3", UnsavedCause.Conflict), scene.Model.Unsaved.Single());
        }
        scene.Model.ReturnTo(scene.Model.Unsaved[0]);
    }

    [EngineTest]
    public void Without_a_schema_open_a_page_off_the_screen_is_asked_nothing()
    {
        using var scene = new Scene();
        scene.Open(scene.Site, "Réseau du site");

        // Un autre schéma prend sa place dans l'éditeur, puis celui-ci se ferme.
        scene.Open(scene.Floor, "Étage 2");
        scene.Script("document.querySelector('dialog[open] button.retour').click()");
        UiThread.Until(() => !scene.Island.Bridge.HasOpenSchema, TimeSpan.FromSeconds(20));

        scene.Page.DataContext = null;
        UiThread.Until(() => !scene.Island.IsLoaded);
        var frozen = FrozenPage.Freeze(scene.Island.View, TimeSpan.FromSeconds(3));
        var leaving = scene.Model.LeaveAsync();

        Assert.IsTrue(leaving.IsCompleted, "rien ne peut y attendre : elle ne retarde pas la fermeture, même figée");
        Assert.IsTrue(leaving.Result);
        UiThread.Until(() => frozen.IsCompleted, TimeSpan.FromSeconds(20));
    }

    [EngineTest]
    public void A_frozen_page_is_silent_and_one_whose_save_waits_for_the_vault_is_not()
    {
        using var scene = new Scene();
        scene.Open(scene.Site, "Réseau du site");
        var frozen = FrozenPage.Freeze(scene.Island.View, TimeSpan.FromSeconds(8));
        Assert.IsFalse(Wait(scene.Model.LeaveAsync()));
        Assert.IsFalse(frozen.IsCompleted);
        Assert.IsTrue(scene.Island.IsSilent);
        Assert.AreEqual(new Unsaved(UnsavedKind.Schema, "Réseau du site", UnsavedCause.Silent), scene.Model.Unsaved.Single());
        UiThread.Until(() => frozen.IsCompleted, TimeSpan.FromSeconds(20));
        UiThread.Until(() => Wait(scene.Model.LeaveAsync()), TimeSpan.FromSeconds(10));
        Assert.IsFalse(scene.Island.IsSilent);

        // L'enregistrement attend un coffre occupé : la page n'y est pour rien, et n'est pas tenue pour figée.
        scene.Island.FinishPatience = TimeSpan.FromMilliseconds(300);
        scene.Island.FinishLimit = TimeSpan.FromSeconds(1);
        scene.Write("Réseau du site, v2");
        using (scene.Busy())
        {
            Assert.IsFalse(Wait(scene.Model.LeaveAsync()));
            Assert.IsFalse(scene.Island.IsSilent);
            Assert.AreEqual(UnsavedCause.Refused, scene.Model.Unsaved.Single().Cause);
        }
        scene.Island.FinishPatience = TimeSpan.FromSeconds(2);
        scene.Island.FinishLimit = TimeSpan.FromSeconds(10);
        Assert.IsTrue(Wait(scene.Model.LeaveAsync()));
        StringAssert.Contains(scene.Schemas.Read(scene.Site).Value.Text, "Réseau du site, v2", StringComparison.Ordinal);
    }

    [EngineTest]
    public void A_list_on_screen_that_says_nothing_does_not_keep_the_vault_open()
    {
        using var scene = new Scene();
        var frozen = FrozenPage.Freeze(scene.Island.View, TimeSpan.FromSeconds(8));

        // Sans schéma ouvert ni rien en écriture, la liste n'a qu'un formulaire à perdre : le coffre chiffré ne reste pas ouvert.
        Assert.IsTrue(Wait(scene.Model.LeaveAsync()));
        Assert.IsEmpty(scene.Model.Unsaved);
        Assert.IsTrue(scene.Island.IsSilent, "elle a bien été demandée, et ne répondait pas");
        Assert.IsFalse(frozen.IsCompleted);
        UiThread.Until(() => frozen.IsCompleted, TimeSpan.FromSeconds(20));
    }

    [EngineTest]
    public void What_the_list_is_saving_is_waited_for()
    {
        using var scene = new Scene();

        // La page dit avoir fini, et un nom changé dans la liste s'écrit encore : le coffre est occupé.
        Task<bool> leaving;
        var read = scene.Schemas.Read(scene.Site).Value;
        using (scene.Busy())
        {
            scene.SaveFromTheList(read, "Réseau du site, v2");
            UiThread.Until(() => scene.Island.Bridge.IsWriting);
            leaving = scene.Model.LeaveAsync();
            scene.Script("1");
            Assert.IsTrue(scene.Island.Bridge.IsWriting, "le coffre occupé retient l'écriture");
            Assert.IsFalse(leaving.IsCompleted, "rien n'est fini tant qu'il s'écrit");
        }
        Assert.IsTrue(Wait(leaving));
        StringAssert.Contains(scene.Schemas.Read(scene.Site).Value.Text, "Réseau du site, v2", StringComparison.Ordinal);

        // Refusé, il est abandonné, comme tout formulaire : la liste ne garde pas le coffre ouvert.
        read = scene.Schemas.Read(scene.Site).Value;
        using (Hold(scene.FileOf(scene.Site)))
        {
            Task<bool> refused;
            using (scene.Busy())
            {
                scene.SaveFromTheList(read, "Réseau du site, v3");
                UiThread.Until(() => scene.Island.Bridge.IsWriting);
                refused = scene.Model.LeaveAsync();
            }
            Assert.IsTrue(Wait(refused));
            Assert.IsEmpty(scene.Model.Unsaved);
        }
        StringAssert.Contains(scene.Schemas.Read(scene.Site).Value.Text, "Réseau du site, v2", StringComparison.Ordinal, "refusé, rien n'en est écrit");

        // Et si elle dit elle-même qu'il reste quelque chose, c'est un échec, même sans schéma ouvert. Sa réponse à la troisième
        // demande arrive ici avant celle qu'elle enverra d'elle-même, qui n'est plus attendue.
        var asked = scene.Model.LeaveAsync();
        _ = scene.Island.Bridge.ReceiveAsync("{\"kind\":\"call\",\"id\":9002,\"method\":\"etatSauvegarde\",\"args\":[3,\"erreur\"]}");
        Assert.IsFalse(Wait(asked));
        Assert.AreEqual(new Unsaved(UnsavedKind.Schema, string.Empty, UnsavedCause.Refused), scene.Model.Unsaved.Single());
    }

    [EngineTest]
    public void An_island_closed_while_it_finishes_keeps_the_name_of_its_schema()
    {
        using var scene = new Scene();
        scene.Open(scene.Site, "Réseau du site");
        var frozen = FrozenPage.Freeze(scene.Island.View, TimeSpan.FromSeconds(3));

        // Le moteur s'arrête pendant qu'on attend la page : ce qu'elle finissait n'est pas tenu pour enregistré.
        var leaving = scene.Model.LeaveAsync();
        Assert.IsFalse(leaving.IsCompleted);
        scene.Model.CloseIsland();

        Assert.IsFalse(Wait(leaving));
        Assert.AreEqual(new Unsaved(UnsavedKind.Schema, "Réseau du site", UnsavedCause.Silent), scene.Model.Unsaved.Single());
        Assert.IsTrue(Wait(scene.Model.LeaveAsync()), "plus d'îlot : plus rien à finir");
        scene.Island.TakeFocus();
        Assert.IsTrue(scene.Island.IsDisposed);
        _ = frozen;
    }
}
