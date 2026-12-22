using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, lot 2C : changer de coffre depuis les Paramètres, un texte en attente (V1). Le déroulé et la fenêtre d'un départ, toutes
/// les vues à brouillon comprises, et le nom de l'autre coffre pour destination. De vrais coffres d'essai, des vues simulées.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class ClosingVaultTests
{
    private static readonly Unsaved Held = new(UnsavedKind.Schema, "Réseau du site", UnsavedCause.Held);

    /// <summary>Rien à enregistrer : l'autre coffre s'ouvre tout de suite, sans rien montrer.</summary>
    [STATestMethod]
    public void With_nothing_to_save_the_other_vault_opens_at_once()
    {
        using var scene = new Scene();

        var opening = scene.Open();
        UiThread.Until(() => opening.IsCompleted);

        Assert.AreEqual(scene.Other, scene.Vault);
        Assert.AreEqual(1, scene.Changes);
        Assert.AreEqual(1, scene.Views.Draft.Leaves, "les vues hors de l'écran finissent aussi");
        Assert.IsEmpty(scene.Views.Seen);
    }

    /// <summary>Tenu : la pastille, puis le message qui nomme l'autre coffre ; libéré, il s'ouvre seul.</summary>
    [STATestMethod]
    public void A_held_draft_names_the_other_vault_and_it_opens_once_freed()
    {
        using var scene = new Scene();
        scene.Views.Draft.Left.Add(Held);

        var opening = scene.Open();
        scene.Views.Pass(TimeSpan.FromSeconds(0.5));
        Assert.IsTrue(scene.Views.Flow.IsWaiting);
        scene.Views.Pass(TimeSpan.FromSeconds(4.5));
        Assert.IsTrue(scene.Views.Flow.IsDialogOpen);
        Assert.AreEqual(ClosingText.Of(Held, new Departure("Réseaux")).Text, scene.Views.Flow.DialogMessage);
        StringAssert.EndsWith(scene.Views.Flow.DialogMessage, $"et ouvrira « {ClosingText.Isolated("Réseaux")} » dès que ce sera fait.", StringComparison.Ordinal);
        Assert.AreEqual(scene.First, scene.Vault, "l'actuel reste ouvert d'ici là");

        scene.Views.Draft.Left.Clear();
        scene.Views.Pass(LeavingFlow.RetryGap);
        UiThread.Until(() => opening.IsCompleted);
        Assert.AreEqual(scene.Other, scene.Vault);
        Assert.AreEqual(1, scene.Changes);
    }

    /// <summary>« Revenir » garde le coffre actuel et ramène à l'élément ; « Continuer sans enregistrer » ouvre l'autre.</summary>
    [STATestMethod]
    public void Coming_back_keeps_this_vault_and_going_on_opens_the_other()
    {
        using var scene = new Scene();
        var refused = new Unsaved(UnsavedKind.Definition, "Aire", UnsavedCause.Refused);
        scene.Views.Draft.Left.Add(refused);

        var opening = scene.Open();
        scene.Views.Pass(TimeSpan.Zero);
        scene.Views.Flow.Answer(DialogChoice.Primary);
        scene.Views.Pass(TimeSpan.Zero);
        Assert.IsTrue(opening.IsCompleted);
        Assert.AreEqual(scene.First, scene.Vault);
        Assert.IsTrue(scene.Data.IsIdle, "les boutons répondent de nouveau");
        Assert.AreSame(scene.Views.Draft, scene.Views.Shell.Current.Page);
        CollectionAssert.Contains(scene.Views.Draft.ReturnedTo, refused);

        opening = scene.Open();
        scene.Views.Pass(TimeSpan.Zero);
        Assert.AreEqual("Continuer sans enregistrer", scene.Views.Flow.DialogClose);
        scene.Views.Flow.Answer(DialogChoice.Secondary);
        UiThread.Until(() => opening.IsCompleted);
        Assert.AreEqual(scene.Other, scene.Vault);
    }

    /// <summary>Une autre vue demandée avant la pastille : la dernière demande l'emporte (K1), et le coffre actuel reste.</summary>
    [STATestMethod]
    public void Another_view_asked_meanwhile_wins_and_this_vault_stays()
    {
        using var scene = new Scene();
        scene.Views.Draft.Left.Add(Held);
        var notebook = scene.Views.Shell.MainNavigation[1];

        var opening = scene.Open();
        scene.Views.Pass(TimeSpan.FromSeconds(0.2));
        scene.Views.Shell.GoTo(notebook);
        scene.Views.Pass(TimeSpan.FromSeconds(1));

        Assert.AreSame(notebook, scene.Views.Shell.Current, "changer de vue n'attend pas le schéma");
        Assert.IsTrue(opening.IsCompleted);
        Assert.AreEqual(scene.First, scene.Vault);
    }

    /// <summary>Le coffre déjà ouvert, choisi de nouveau : rien à quitter, il le dit comme avant.</summary>
    [STATestMethod]
    public void The_vault_already_open_asks_nothing()
    {
        using var scene = new Scene();
        scene.Views.Draft.Left.Add(Held);
        scene.Vaults.Picker.Answers.Enqueue(scene.First);

        var opening = scene.Data.OpenVaultCommand.ExecuteAsync(null);
        UiThread.Until(() => opening.IsCompleted);

        Assert.AreEqual(SettingsHubText.VaultAlreadyOpen, scene.Data.Message);
        Assert.AreEqual(0, scene.Views.Draft.Leaves);
    }

    /// <summary>Un coffre ouvert, un autre à ouvrir (« Réseaux »), et une coquille sur une page neutre avec une vue de brouillon.</summary>
    private sealed class Scene : IDisposable
    {
        public Scene()
        {
            First = Vaults.PathOf("Cours");
            Other = Vaults.PathOf("Réseaux");
            Assert.IsNotNull(Vaults.App.Vaults.Create(Other).Vault);
            Assert.AreEqual(First, Vaults.App.Vaults.Create(First).Vault);
            var app = Vaults.App;
            Data = new DataSettingsViewModel(app.Vaults, app.Backups, app.Trash, app.Annotations, app.Exports, app.Settings, Vaults.Picker, new FakeOpener(), () => Changes++)
            {
                LeaveVault = name => Views.Flow.DepartAsync(name, everything: true),
            };
            Views.Shell.GoTo(new NavigationItem("reglages", "Paramètres", string.Empty, int.MaxValue, Data));
        }

        public TestVaults Vaults { get; } = new(KyfRev.Application.Model.AppMode.Development);

        /// <summary>La coquille, la vue de brouillon et l'horloge.</summary>
        public ClosingFlowTests.Scene Views { get; } = new(drafts: true);

        public DataSettingsViewModel Data { get; }

        public string First { get; }

        public string Other { get; }

        public int Changes { get; private set; }

        public string? Vault => Vaults.App.Vaults.State().Vault;

        /// <summary>« Ouvrir un autre coffre… », sur « Réseaux ».</summary>
        public Task Open()
        {
            Vaults.Picker.Answers.Enqueue(Other);
            return Data.OpenVaultCommand.ExecuteAsync(null);
        }

        public void Dispose()
        {
            Views.Dispose();
            Vaults.Dispose();
        }
    }
}
