using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>L'onglet « Assistant » des Paramètres (rangée 47D).</summary>
[TestClass]
public sealed class AssistantSettingsTests
{
    private sealed class FakeEngine : IAssistantEngine
    {
        public bool Installed { get; set; } = true;

        public List<AssistantRequest> Asked { get; } = [];

        public TaskCompletionSource<AssistantAnswer> Answer { get; set; } = new();

        public CancellationToken Token { get; private set; }

        public bool IsInstalled() => Installed;

        public Task<AssistantAnswer> AskAsync(AssistantRequest request, CancellationToken cancellation)
        {
            Asked.Add(request);
            Token = cancellation;
            return Answer.Task;
        }
    }

    private sealed class Scene : IDisposable
    {
        public Scene(bool encrypted = false, bool open = true)
        {
            Vaults = new TestVaults(AppMode.Development);
            if (encrypted)
            {
                Root = Vaults.CreateEncryptedVault(Vaults.PathOf("Cours"));
                Assert.AreEqual(Root, Vaults.App.Vaults.Unlock(Root, VaultSecret.Password(TestVaults.Password), remember: false).Vault);
            }
            else if (open)
            {
                Root = Vaults.CreateVault("Cours");
                Assert.AreEqual(Root, Vaults.App.Vaults.Open(Root).Vault);
            }
            Machine = new MachineSettings(Store);
            Model = new AssistantSettingsViewModel(Machine, Engine, Vaults.App.Vaults);
        }

        public TestVaults Vaults { get; }

        public string Root { get; } = string.Empty;

        public MemoryMachinePreferences Store { get; } = new();

        public MachineSettings Machine { get; }

        public FakeEngine Engine { get; } = new();

        public AssistantSettingsViewModel Model { get; }

        public void Dispose()
        {
            Model.Dispose();
            Vaults.Dispose();
        }
    }

    [TestMethod]
    public void The_assistant_is_off_at_first_and_each_switch_is_kept_on_this_computer()
    {
        using var scene = new Scene();
        var model = scene.Model;

        Assert.IsFalse(model.Enabled);
        Assert.IsTrue(model.HasVault);
        Assert.IsFalse(model.VaultAllowed);
        Assert.AreEqual(AssistantText.AllowIn("Cours"), model.VaultLabel);
        Assert.AreEqual(AssistantText.VaultHelp, model.VaultHelp);
        Assert.AreEqual(0, scene.Store.Saves, "montrer l'onglet n'écrit rien");

        model.VaultAllowed = true;
        Assert.IsFalse(AssistantAccess.IsAllowed(scene.Machine.Current, scene.Root), "autorisé dans le coffre, mais éteint sur le poste");
        model.Enabled = true;
        Assert.IsTrue(AssistantAccess.IsAllowed(scene.Store.Stored, scene.Root));

        using var again = new AssistantSettingsViewModel(scene.Machine, scene.Engine, scene.Vaults.App.Vaults);
        Assert.IsTrue(again.Enabled && again.VaultAllowed);

        model.VaultAllowed = false;
        Assert.AreEqual(NamedValues.None, scene.Store.Stored.AssistantVaults);
        again.OnNavigatedTo();
        Assert.IsFalse(again.VaultAllowed);

        model.Forget();
        Assert.IsFalse(model.HasVault);
        model.VaultAllowed = true;
        Assert.AreEqual(NamedValues.None, scene.Store.Stored.AssistantVaults, "sans coffre, aucun accord n'est retenu");
    }

    [TestMethod]
    public void An_encrypted_vault_says_that_the_text_leaves_it_and_no_vault_offers_no_agreement()
    {
        using var encrypted = new Scene(encrypted: true);
        Assert.AreEqual(AssistantText.EncryptedVaultHelp, encrypted.Model.VaultHelp);

        using var none = new Scene(open: false);
        Assert.IsFalse(none.Model.HasVault);
        Assert.IsFalse(none.Model.VaultAllowed);
    }

    [STATestMethod]
    public void Trying_sends_a_test_sentence_and_nothing_of_the_vault()
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        var model = scene.Model;
        Assert.AreEqual((AssistantText.Found, false, AssistantText.Try), (model.EngineState, model.IsMissing, model.TryLabel));
        Assert.IsFalse(model.StopTryCommand.CanExecute(null));

        model.TryCommand.Execute(null);

        Assert.IsTrue(model.IsTrying);
        Assert.AreEqual(AssistantText.Trying, model.TryLabel);
        Assert.IsFalse(model.TryCommand.CanExecute(null), "un seul essai à la fois");
        Assert.AreEqual(new AssistantRequest(AssistantText.TryInstructions, AssistantText.TryContent), scene.Engine.Asked.Single());
        scene.Engine.Answer.SetResult(AssistantAnswer.Of("prêt"));
        UiThread.Until(() => !model.IsTrying);
        Assert.AreEqual((true, false, AssistantText.TryWorked), (model.TryWorked, model.TryFailed, model.TryResult));

        scene.Engine.Answer = new();
        model.TryCommand.Execute(null);
        Assert.IsFalse(model.HasTryResult, "un nouvel essai efface le précédent");
        model.StopTryCommand.Execute(null);
        Assert.IsTrue(scene.Engine.Token.IsCancellationRequested);
        scene.Engine.Answer.SetResult(AssistantAnswer.Failed(AssistantFailure.Stopped));
        UiThread.Until(() => !model.IsTrying);
        Assert.AreEqual((false, true, AssistantText.FailureOf(AssistantFailure.Stopped)), (model.TryWorked, model.TryFailed, model.TryResult));

        scene.Engine.Answer = new();
        scene.Engine.Installed = false;
        model.TryCommand.Execute(null);
        scene.Engine.Answer.SetResult(AssistantAnswer.Failed(AssistantFailure.NotFound));
        UiThread.Until(() => !model.IsTrying);
        Assert.AreEqual((AssistantText.Missing, true), (model.EngineState, model.IsMissing));
        Assert.IsFalse(model.TryCommand.CanExecute(null), "sans le programme, rien à essayer");
    }

    [TestMethod]
    public void A_text_is_rewritten_in_its_window_and_restored_from_the_list_or_from_the_window()
    {
        using var scene = new Scene();
        var model = scene.Model;
        var sheet = model.Contexts.Single(line => line.Kind == AssistantContextKind.Sheet);
        Assert.AreEqual(6, model.Contexts.Count);
        Assert.AreEqual((AssistantText.TitleOf(AssistantContextKind.Sheet), AssistantText.HelpOf(AssistantContextKind.Sheet), false), (sheet.Title, sheet.Help, sheet.IsModified));

        model.EditCommand.Execute(null);
        Assert.IsFalse(model.IsEditing);
        model.EditCommand.Execute(sheet);
        Assert.IsTrue(model.IsEditing);
        Assert.AreEqual((sheet.Title, AssistantText.EditHelpOf(AssistantContextKind.Sheet), AssistantContexts.DefaultOf(AssistantContextKind.Sheet), AssistantText.OriginalNote), (model.EditTitle, model.EditHelp, model.EditText, model.EditNote));

        model.EditText = "Trois propositions.";
        Assert.AreEqual(AssistantText.EditedNote, model.EditNote);
        model.AnswerEditCommand.Execute(false);
        Assert.IsFalse(model.IsEditing || sheet.IsModified, "Annuler ne retient rien");

        model.EditCommand.Execute(sheet);
        model.EditText = "Trois propositions.";
        model.AnswerEditCommand.Execute(true);
        Assert.IsTrue(sheet.IsModified);
        Assert.AreEqual("Trois propositions.", AssistantContexts.Of(scene.Store.Stored.AssistantTexts, AssistantContextKind.Sheet));

        model.EditCommand.Execute(sheet);
        Assert.AreEqual("Trois propositions.", model.EditText);
        model.RestoreEditedCommand.Execute(null);
        Assert.AreEqual((AssistantContexts.DefaultOf(AssistantContextKind.Sheet), AssistantText.OriginalNote), (model.EditText, model.EditNote));
        Assert.IsTrue(sheet.IsModified, "rien n'est rétabli avant « Enregistrer »");
        model.AnswerEditCommand.Execute(true);
        Assert.IsFalse(sheet.IsModified);

        var me = model.Contexts[^1];
        model.EditCommand.Execute(me);
        model.EditText = "Je débute.";
        model.AnswerEditCommand.Execute(true);
        model.RestoreCommand.Execute(null);
        Assert.IsTrue(me.IsModified);
        model.RestoreCommand.Execute(me);
        Assert.IsFalse(me.IsModified);
        Assert.AreEqual(NamedValues.None, scene.Store.Stored.AssistantTexts);
        model.RestoreEditedCommand.Execute(null);
        model.AnswerEditCommand.Execute(true);
        Assert.AreEqual(NamedValues.None, scene.Store.Stored.AssistantTexts, "sans fenêtre ouverte, rien ne change");
    }

    [TestMethod]
    public void Every_failure_has_plain_words_and_every_text_a_name()
    {
        foreach (var failure in Enum.GetValues<AssistantFailure>())
        {
            Assert.IsTrue(AssistantText.FailureTitle(failure).Length > 0 && AssistantText.FailureHelp(failure).Length > 0);
            StringAssert.StartsWith(AssistantText.FailureOf(failure), AssistantText.FailureTitle(failure), StringComparison.Ordinal);
        }
        Assert.AreEqual(6, AssistantContexts.All.Select(AssistantText.TitleOf).Distinct().Count());
        Assert.AreEqual(6, AssistantContexts.All.Select(AssistantText.HelpOf).Distinct().Count());
        Assert.AreEqual(3, AssistantContexts.All.Select(AssistantText.EditHelpOf).Distinct().Count());
        Assert.AreNotEqual(AssistantText.FailureHelp(AssistantFailure.NotFound), AssistantText.FailureHelp(AssistantFailure.NotSignedIn));
    }

    [TestMethod]
    public void The_model_needs_its_three_parts()
    {
        using var scene = new Scene(open: false);
        var vaults = scene.Vaults.App.Vaults;

        Assert.ThrowsExactly<ArgumentNullException>(() => new AssistantSettingsViewModel(null!, scene.Engine, vaults));
        Assert.ThrowsExactly<ArgumentNullException>(() => new AssistantSettingsViewModel(scene.Machine, null!, vaults));
        Assert.ThrowsExactly<ArgumentNullException>(() => new AssistantSettingsViewModel(scene.Machine, scene.Engine, null!));
    }

    [STATestMethod]
    [DataRow(360.0, false)]
    [DataRow(360.0, true)]
    [DataRow(720.0, false)]
    [DataRow(720.0, true)]
    public void The_page_shows_the_four_cards_and_its_window_keeps_or_leaves_the_text(double width, bool dark)
    {
        using var ui = new UiThread();
        using var scene = new Scene();
        scene.Engine.Installed = false;
        var model = scene.Model;
        model.OnNavigatedTo();
        var test = new TestShell();
        test.Appearance.Preference = dark ? ThemePreference.Dark : ThemePreference.Light;
        var page = new AssistantSettingsPage { DataContext = model };
        var host = new Border { Width = width, Height = 1400, Child = page };
        host.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Background");
        host.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        var canvas = new Canvas();
        canvas.Children.Add(host);
        var window = new Window { Content = canvas, Left = -10000, Top = -10000, Width = width + 100, Height = 1500, ShowActivated = false };
        window.Show();
        TestShell.Flush();
        try
        {
            Assert.AreEqual(Visibility.Visible, page.VaultCard.Visibility);
            Assert.AreEqual(AssistantText.AllowIn("Cours"), page.VaultLine.Text);
            Assert.AreEqual(6, page.ContextsList.Items.Count);
            Assert.IsTrue(page.MissingNote.IsOpen, "sans Claude Code, l'écran dit comment l'installer");
            Assert.IsFalse(page.TryButton.IsEnabled);
            Assert.AreEqual(Visibility.Collapsed, page.StopButton.Visibility);
            foreach (var card in new FrameworkElement[] { page.EnableCard, page.EngineCard, page.VaultCard, page.ContextsCard })
            {
                Assert.IsTrue(card.ActualWidth > 0 && card.ActualWidth <= width, "chaque carte tient dans la largeur");
            }

            Capture(host, FormattableString.Invariant($"assistant-reglages-{width}-{(dark ? "sombre" : "clair")}"));

            page.EnableBox.IsChecked = true;
            page.VaultBox.IsChecked = true;
            Assert.IsTrue(AssistantAccess.IsAllowed(scene.Machine.Current, scene.Root));

            model.EditCommand.Execute(model.Contexts[1]);
            TestShell.Flush();
            Assert.IsTrue(page.EditDialog.IsOpen);
            page.EditBox.Text = "Deux propositions.";
            TestShell.Flush();
            Capture(host, FormattableString.Invariant($"assistant-texte-{width}-{(dark ? "sombre" : "clair")}"));
            page.EditDialog.Close(DialogChoice.Primary);
            TestShell.Flush();
            Assert.IsFalse(model.IsEditing);
            Assert.IsTrue(model.Contexts[1].IsModified);

            model.EditCommand.Execute(model.Contexts[1]);
            TestShell.Flush();
            page.EditBox.Text = "Autre chose.";
            page.EditDialog.Close(DialogChoice.Secondary);
            TestShell.Flush();
            Assert.AreEqual("Deux propositions.", AssistantContexts.Of(scene.Machine.Current.AssistantTexts, AssistantContextKind.Sheet));

            scene.Model.Forget();
            TestShell.Flush();
            Assert.AreEqual(Visibility.Collapsed, page.VaultCard.Visibility);

            page.DataContext = null;
            page.EditDialog.Close(DialogChoice.Primary);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Avec KYFREV_CAPTURES (un dossier), l'image de ce que l'essai a regardé y est écrite.</summary>
    private static void Capture(FrameworkElement shown, string name)
    {
        if (Environment.GetEnvironmentVariable("KYFREV_CAPTURES") is not { Length: > 0 } folder || !Directory.Exists(folder))
        {
            return;
        }
        var bitmap = new RenderTargetBitmap((int)shown.ActualWidth, (int)shown.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(shown);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }

    [TestMethod]
    public void The_settings_show_the_assistant_tab_before_about_only_when_it_is_given()
    {
        using var scene = new Scene();
        var app = scene.Vaults.App;
        SettingsHubViewModel Hub(AssistantSettingsViewModel? assistant) => new(
            new GeneralSettingsViewModel(scene.Machine, new FakeVoices("Hortense")),
            new SettingsPageViewModel(app.Settings, TimeProvider.System),
            new ModulesSettingsViewModel(app.Settings, _ => { }, FakeExtensions.Settings()),
            new DataSettingsViewModel(app.Vaults, app.Backups, app.Trash, app.Annotations, app.Exports, app.Settings, new FakePicker(), new FakeOpener(), () => { }),
            new AboutSettingsViewModel(app.Vaults),
            assistant: assistant);

        var with = Hub(scene.Model).Tabs;
        var without = Hub(null).Tabs;

        Assert.AreEqual(without.Count + 1, with.Count);
        Assert.AreEqual((AssistantText.Tab, SettingsHubText.About), (with[^2].Label, with[^1].Label));
        Assert.AreSame(scene.Model, with[^2].Page);
        Assert.IsTrue(with[^2].StartsGroup && !with[^1].StartsGroup, "l'onglet ouvre le groupe de l'application");
        CollectionAssert.DoesNotContain(without.Select(tab => tab.Label).ToArray(), AssistantText.Tab);
    }
}
