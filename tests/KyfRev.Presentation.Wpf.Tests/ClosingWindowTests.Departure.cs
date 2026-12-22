using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Rangée 60, lot 2B : le départ dans la fenêtre (critères 26, 27, 32, 35, 44). La pastille du départ, et la même carte que la
/// fermeture, avec une destination de 120 signes, de 470 × 540 à l'ultra-large, en clair, sombre, Ardoise et contraste élevé.
/// </summary>
public sealed partial class ClosingWindowTests
{
    /// <summary>Une destination de 120 signes : coupée là dans la phrase.</summary>
    private const string LongDestination = "Interconnexion des sites : routage dynamique, redondance des passerelles et supervision des liens, avec exemples réels";

    /// <summary>La fiche affichée, que l'on quitte, et la destination, hors du menu, au nom très long.</summary>
    private static (ClosingFlowTests.FakeView Page, NavigationItem Destination) Departing(WindowScene scene)
    {
        var page = new ClosingFlowTests.FakeView();
        scene.Shell.GoTo(new NavigationItem("fiche", Ospf, Icons.Document, int.MaxValue, page));
        return (page, new NavigationItem("destination", LongDestination, Icons.Document, int.MaxValue, new object()));
    }

    [STATestMethod]
    [DataRow(470, 540, Look.Clair)]
    [DataRow(470, 540, Look.Sombre)]
    [DataRow(470, 540, Look.Ardoise)]
    [DataRow(470, 540, Look.Contraste)]
    [DataRow(1280, 800, Look.Clair)]
    [DataRow(1280, 800, Look.Sombre)]
    [DataRow(1280, 800, Look.Ardoise)]
    [DataRow(1280, 800, Look.Contraste)]
    [DataRow(3440, 1440, Look.Clair)]
    [DataRow(3440, 1440, Look.Sombre)]
    [DataRow(3440, 1440, Look.Ardoise)]
    [DataRow(3440, 1440, Look.Contraste)]
    public void Leaving_a_held_sheet_shows_the_pill_then_the_message_naming_a_long_destination(int width, int height, Look look)
    {
        using var scene = new WindowScene(width, height, look);
        var (page, destination) = Departing(scene);
        var held = new Unsaved(UnsavedKind.Sheet, LongTitle, UnsavedCause.Held);
        page.Left.Add(held);

        scene.Shell.GoTo(destination);
        scene.Pass(TimeSpan.FromSeconds(0.5));

        var pill = scene.Window.ClosingPill;
        Assert.IsTrue(pill.IsOpen);
        Assert.AreEqual(ClosingText.WaitingView, pill.Message, "J1");
        Assert.AreEqual(ClosingText.WaitingView, System.Windows.Automation.AutomationProperties.GetName(scene.Window.ClosingVeil), "le nom du voile pour le Narrateur");
        Assert.AreSame(scene.Window.ClosingVeil, FocusManager.GetFocusedElement(scene.Window), "la saisie s'arrête");
        Capture(scene.Window, $"depart-pastille-{width}-{Name(look)}", Part<FrameworkElement>(pill, Notification.ToastPillPart));

        scene.Pass(TimeSpan.FromSeconds(4.5));
        var dialog = scene.Window.ClosingDialog;
        Assert.IsTrue(dialog.IsVisible);
        Assert.AreEqual(ClosingText.Of(held, new Departure(LongDestination)).Text, scene.Window.ClosingDialogMessage.Text);
        var (primary, secondary) = (Part<Button>(dialog, Dialog.PrimaryButtonPart), Part<Button>(dialog, Dialog.SecondaryButtonPart));
        Assert.AreEqual(("Revenir à la fiche", "Continuer sans enregistrer"), (primary.Content, secondary.Content));
        Assert.AreEqual(width < Dialog.NarrowWidth, dialog.IsStacked, "à moins de 600 px, les boutons s'empilent");
        AssertWhole(scene.Window, dialog);
        AssertFits(scene.Window, dialog);
        AssertCardWidth(scene.Window, dialog);
        Capture(scene.Window, $"depart-fiche-tenue-{width}-{Name(look)}");

        // Libérée, la destination s'ouvre seule, sans rien de plus.
        page.Left.Clear();
        scene.Pass(LeavingFlow.RetryGap);
        Assert.AreSame(destination, scene.Shell.Current);
        Assert.IsFalse(dialog.IsVisible || pill.IsOpen);
    }

    [STATestMethod]
    [DataRow(470, 540, Look.Clair)]
    [DataRow(470, 540, Look.Contraste)]
    [DataRow(1280, 800, Look.Sombre)]
    [DataRow(1280, 800, Look.Ardoise)]
    [DataRow(3440, 1440, Look.Clair)]
    public void A_conflict_and_an_unfinished_definition_say_so_at_once(int width, int height, Look look)
    {
        using var scene = new WindowScene(width, height, look);
        var (page, destination) = Departing(scene);
        var conflict = new Unsaved(UnsavedKind.Sheet, LongTitle, UnsavedCause.Conflict);
        page.Left.Add(conflict);

        scene.Shell.GoTo(destination);
        scene.Pass(TimeSpan.Zero);

        var dialog = scene.Window.ClosingDialog;
        Assert.IsTrue(dialog.IsVisible, "sans attente");
        Assert.AreEqual(ClosingText.Of(conflict, new Departure(LongDestination)), new ClosingMessage(dialog.Title, scene.Window.ClosingDialogMessage.Text, (string)Part<Button>(dialog, Dialog.PrimaryButtonPart).Content, (string)Part<Button>(dialog, Dialog.SecondaryButtonPart).Content));
        AssertWhole(scene.Window, dialog);
        AssertFits(scene.Window, dialog);
        Capture(scene.Window, $"depart-conflit-{width}-{Name(look)}");

        // « Choisir la version » : on reste, puis une définition inachevée dans la fiche.
        dialog.Close(DialogChoice.Primary);
        scene.Pass(TimeSpan.Zero);
        Assert.IsFalse(scene.Flow.IsBusy);
        page.Left.Clear();
        var incomplete = new Unsaved(UnsavedKind.Definition, "Aire d'un disque", UnsavedCause.Incomplete);
        page.Left.Add(incomplete);
        scene.Shell.GoTo(destination);
        scene.Pass(TimeSpan.Zero);

        Assert.IsTrue(dialog.IsVisible);
        Assert.AreEqual("Cette définition n'est pas finie", dialog.Title);
        Assert.AreEqual("Continuer sans la garder", Part<Button>(dialog, Dialog.SecondaryButtonPart).Content);
        AssertWhole(scene.Window, dialog);
        AssertFits(scene.Window, dialog);
        Capture(scene.Window, $"depart-definition-pas-finie-{width}-{Name(look)}");

        dialog.Close(DialogChoice.None);
        scene.Pass(TimeSpan.Zero);
        page.Left.Clear();
    }

    /// <summary>Critère 35 : pendant la pastille, le menu, les onglets, Ctrl+1 à 9 et la saisie sont sans effet.</summary>
    [STATestMethod]
    public void While_leaving_keys_and_typing_do_nothing()
    {
        using var scene = new WindowScene(1280, 800, Look.Clair);
        var (page, destination) = Departing(scene);
        page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        scene.Shell.GoTo(destination);
        scene.Pass(TimeSpan.FromSeconds(0.5));

        Assert.IsTrue(Pressed(scene.Window, Key.D2), "Ctrl+2 et les autres touches s'arrêtent au voile");
        Assert.IsTrue(Typed(scene.Window, "a"));
        Assert.IsTrue(scene.Window.ClosingVeil.IsVisible, "le voile prend la souris : menu et onglets compris");

        // B4 : le message ouvert, Ctrl+1 à 9 ne change pas la destination qu'il nomme.
        scene.Pass(TimeSpan.FromSeconds(4.5));
        Assert.IsTrue(scene.Window.ClosingDialog.IsVisible);
        var said = scene.Window.ClosingDialogMessage.Text;
        scene.Shell.NavigateToPositionCommand.Execute("1");
        TestShell.Flush();
        Assert.AreEqual(said, scene.Window.ClosingDialogMessage.Text);

        page.Left.Clear();
        scene.Pass(LeavingFlow.RetryGap);
        Assert.AreSame(destination, scene.Shell.Current);
    }

    /// <summary>La croix pendant un départ, dans la vraie fenêtre : la fermeture prend sa place, pastille puis message, ses textes.</summary>
    [STATestMethod]
    public void The_cross_during_a_departure_becomes_the_closing()
    {
        using var scene = new WindowScene(1280, 800, Look.Clair);
        var (page, destination) = Departing(scene);
        var held = new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held);
        page.Left.Add(held);
        scene.Shell.GoTo(destination);
        scene.Pass(TimeSpan.FromSeconds(0.2));

        scene.Window.Close();
        Assert.IsTrue(scene.Window.IsLoaded, "la fenêtre attend, sans refuser en silence");
        Assert.IsFalse(scene.Flow.IsDeparting);
        scene.Pass(TimeSpan.FromSeconds(0.5));
        Assert.IsTrue(scene.Window.ClosingPill.IsOpen);
        Assert.AreEqual(ClosingText.Waiting, scene.Window.ClosingPill.Message);
        scene.Pass(TimeSpan.FromSeconds(4.5));
        Assert.AreEqual(ClosingText.Of(held).Text, scene.Window.ClosingDialogMessage.Text);
        Assert.AreEqual("Fermer sans enregistrer", Part<Button>(scene.Window.ClosingDialog, Dialog.SecondaryButtonPart).Content);

        scene.Window.ClosingDialog.Close(DialogChoice.None);
        scene.Pass(TimeSpan.Zero);
        page.Left.Clear();
    }

    /// <summary>« Redémarrer maintenant » pendant un départ : la fermeture prend sa place, et rend son issue.</summary>
    [STATestMethod]
    public void Restarting_now_during_a_departure_answers_with_the_closing_outcome()
    {
        using var scene = new WindowScene(1280, 800, Look.Clair);
        var (page, destination) = Departing(scene);
        page.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        scene.Shell.GoTo(destination);
        scene.Pass(TimeSpan.FromSeconds(0.2));

        var quitting = scene.Window.QuitAsync();
        scene.Pass(TimeSpan.FromSeconds(1));
        Assert.IsFalse(quitting.IsCompleted, "tant que la fiche est tenue");
        page.Left.Clear();
        scene.Pass(LeavingFlow.HeldPause);
        UiThread.Until(() => quitting.IsCompleted);

        Assert.AreEqual(CloseOutcome.Closed, quitting.Result);
        Assert.AreNotSame(destination, scene.Shell.Current, "la destination est oubliée");
    }
}
