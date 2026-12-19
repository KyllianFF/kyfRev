using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using KyfRev.Application.Ports;
using KyfRev.DesignSystem.Controls;
using KyfRev.Infrastructure.Windows;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Lot 1C : l'arrêt de Windows retenu tant qu'un texte n'a pas pu être enregistré. Les messages de Windows arrivent à la vraie
/// fenêtre depuis un autre fil, comme ceux de Windows (<c>SendMessageTimeout</c>) : la fenêtre répond pendant que l'essai la fait
/// attendre. La raison posée est la vraie, relue par <c>ShutdownBlockReasonQuery</c>. Rien n'arrête ni ne déconnecte la session.
/// </summary>
[TestClass]
public sealed partial class SessionEndTests
{
    private const string Ospf = "Routage OSPF";
    private const string Reason = "Un texte n'est pas enregistré.";
    private const int QueryEndSession = 0x0011;
    private const int EndSession = 0x0016;
    private const long Critical = 0x40000000;

    private static readonly bool[] Saved = [true];
    private static readonly bool[] NotSaved = [false];
    private static readonly string[] PostedThenRemoved = ["posée : " + Reason, "retirée"];
    private static readonly string[] PostedRemovedClosed = ["posée : " + Reason, "retirée", "fenêtre fermée"];

    [STATestMethod]
    public void With_nothing_to_save_windows_may_end_the_session_at_once_and_a_cancelled_round_changes_nothing()
    {
        using var scene = new SessionScene();

        Assert.AreEqual(1, scene.Send(QueryEndSession, 0, 0));
        Assert.IsEmpty(scene.Block.Calls, "aucune raison");
        Assert.IsTrue(scene.Window.Session.IsEnding);
        Assert.IsFalse(scene.Window.Session.MayInstallUpdateOnExit, "la mise à jour attendra");
        Assert.IsFalse(scene.Flow.IsDialogOpen);

        // Une autre application a refusé : le tour finit, la session continue.
        Assert.AreEqual(0, scene.Send(EndSession, 0, 0));
        Assert.IsTrue(scene.Window.Session.MayInstallUpdateOnExit);
        Assert.IsFalse(scene.Flow.MayClose);
        Assert.IsEmpty(scene.Ends);
    }

    [STATestMethod]
    public void After_a_cancelled_round_a_cross_with_a_text_goes_through_the_closing_again()
    {
        using var scene = new SessionScene();
        Assert.AreEqual(1, scene.Send(QueryEndSession, 0, 0));
        scene.Send(EndSession, 0, 0);

        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        scene.Window.Close();
        TestShell.Flush();

        Assert.IsFalse(scene.Closed, "la croix redemande tout");
        Assert.IsTrue(scene.Flow.IsDialogOpen);
    }

    [STATestMethod]
    public void A_round_accepted_by_this_window_alone_that_stays_in_the_air_lets_the_cross_ask_again()
    {
        using var scene = new SessionScene();
        Assert.AreEqual(1, scene.Send(QueryEndSession, 0, 0));

        // Ni fin de session, ni fermeture de WPF : on écrit encore, puis la croix.
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        scene.Window.Close();
        TestShell.Flush();

        Assert.IsFalse(scene.Closed, "la fenêtre ne se ferme pas sur un tour accepté puis resté en l'air");
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.IsTrue(scene.Window.Session.MayInstallUpdateOnExit, "une fermeture de l'utilisateur : la mise à jour pourra s'installer");
    }

    [STATestMethod]
    public void A_sheet_held_then_freed_within_three_seconds_lets_windows_end_the_session_and_the_reason_comes_and_goes()
    {
        using var scene = new SessionScene();
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Held));
        string? during = null;
        scene.Draft.Leaving = () =>
        {
            if (scene.Draft.Leaves == 1)
            {
                // Pendant l'essai : la raison est déjà là ; l'autre programme rend la fiche au bout d'une seconde.
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () =>
                {
                    during = scene.Reason;
                    scene.Draft.Left.Clear();
                    scene.Time.Advance(TimeSpan.FromSeconds(1));
                });
            }
            return Task.FromResult(scene.Draft.Left.Count == 0);
        };

        Assert.AreEqual(1, scene.Send(QueryEndSession, 0, 0));

        Assert.AreEqual(Reason, during, "posée avant l'essai : caché dans la barre d'état, kyfRev n'a plus cinq secondes pour répondre");
        Assert.IsNull(scene.Reason, "puis retirée");
        CollectionAssert.AreEqual(PostedThenRemoved, scene.Block.Calls);
        Assert.IsTrue(scene.Window.Session.IsEnding);
        Assert.AreEqual(2, scene.Draft.Leaves);
        Assert.IsFalse(scene.Flow.IsDialogOpen);
    }

    [STATestMethod]
    public void A_text_that_cannot_be_saved_holds_windows_back_then_the_message_opens_and_returning_lets_windows_go()
    {
        using var scene = new SessionScene();
        scene.Window.Hide();
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));

        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));

        Assert.AreEqual(Reason, scene.Reason, "l'écran de Windows dit pourquoi, sans titre de fiche");
        Assert.IsTrue(scene.Window.IsVisible, "la fenêtre revient, même cachée dans la barre d'état");
        Assert.IsTrue(scene.Window.Session.WasRefused);
        Assert.IsFalse(scene.Notes[0].DialogOpen, "aucun message pendant la question");
        Assert.AreEqual("question 0x00000000, refusée", scene.Notes[0].Note);
        UiThread.Until(() => scene.Flow.IsDialogOpen);
        TestShell.Flush();
        Assert.IsTrue(scene.Window.ClosingDialog.IsVisible, "le message habituel, une fois la réponse rendue");
        Assert.AreEqual(ClosingText.Of(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused)).Text, scene.Flow.DialogMessage);

        // Windows redemande : refusé tout de suite, sans nouvel essai.
        var leaves = scene.Draft.Leaves;
        var watch = Stopwatch.StartNew();
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));
        Assert.IsLessThan(TimeSpan.FromSeconds(1), watch.Elapsed);
        Assert.AreEqual(leaves, scene.Draft.Leaves);

        // Le tour fini sans que la session se termine : le refus reste en place.
        scene.Send(EndSession, 0, 0);
        Assert.AreEqual(Reason, scene.Reason);
        Assert.IsTrue(scene.Flow.IsDialogOpen);
        Assert.IsEmpty(scene.Ends);

        // « Revenir » : la fermeture est réglée, Windows n'est plus retenu ; kyfRev reste ouvert.
        scene.Flow.Answer(DialogChoice.Primary);
        TestShell.Flush();
        Assert.IsNull(scene.Reason);
        CollectionAssert.AreEqual(PostedThenRemoved, scene.Block.Calls);
        Assert.IsTrue(scene.Window.IsVisible);
        Assert.IsFalse(scene.Window.Session.WasRefused, "le refus de tout à l'heure ne compte plus");

        // Plus tard, la croix, tout enregistré : kyfRev se ferme, et la mise à jour prévue s'installe comme d'habitude.
        scene.Draft.Left.Clear();
        scene.Window.Close();
        Assert.IsTrue(scene.Closed);
        Assert.IsTrue(scene.Window.Session.MayInstallUpdateOnExit);
    }

    [STATestMethod]
    public void Saved_while_windows_shows_its_screen_the_reason_goes_then_kyfRev_closes_and_leaves_the_update_for_later()
    {
        using var scene = new SessionScene();
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.DiskFull));
        scene.Window.Closed += (_, _) => scene.Block.Calls.Add("fenêtre fermée");

        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));
        UiThread.Until(() => scene.Flow.IsDialogOpen);

        // De la place sur le disque : l'essai suivant du message passe.
        scene.Draft.Left.Clear();
        scene.Pass(ClosingFlow.RetryGap);

        CollectionAssert.AreEqual(PostedRemovedClosed, scene.Block.Calls);
        Assert.IsEmpty(scene.Ends, "kyfRev se ferme comme d'habitude ; il ne relance pas l'arrêt");
        Assert.IsFalse(scene.Window.Session.MayInstallUpdateOnExit, "Windows reprend l'arrêt : l'installateur ne part pas maintenant");
    }

    [STATestMethod]
    public void A_refusal_then_fermer_sans_enregistrer_closes_kyfRev_and_leaves_the_update_for_later()
    {
        using var scene = new SessionScene();
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));
        UiThread.Until(() => scene.Flow.IsDialogOpen);

        scene.Flow.Answer(DialogChoice.Secondary);
        TestShell.Flush();

        Assert.IsTrue(scene.Closed);
        Assert.IsNull(ShutdownBlock.ReasonOf(scene.Handle));
        Assert.IsFalse(scene.Window.Session.MayInstallUpdateOnExit);
    }

    [STATestMethod]
    public void A_critical_round_answers_within_a_second_and_the_last_attempt_comes_with_the_end_of_the_session()
    {
        using var scene = new SessionScene();
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));

        var watch = Stopwatch.StartNew();
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, (nint)Critical));
        Assert.IsLessThan(TimeSpan.FromSeconds(1), watch.Elapsed, "Windows ne laisse qu'une seconde");
        Assert.AreEqual(ClosingFlowTests.Scene.Start, scene.Time.Now, "aucun essai de trois secondes");
        Assert.AreEqual(Reason, scene.Reason);
        Assert.AreEqual("question 0x40000000 (critique), refusée", scene.Notes[0].Note);
        TestShell.Flush();
        Assert.IsFalse(scene.Flow.IsDialogOpen, "Windows passe outre : aucun message");

        // « … quand même » : la session se termine. Le dernier essai passe cette fois ; le rangement, puis la raison retirée.
        scene.Draft.Left.Clear();
        string? whileTidying = null;
        scene.Window.SessionEnded = saved =>
        {
            scene.Ends.Add(saved);
            whileTidying = scene.Reason;
        };
        scene.Send(EndSession, 1, 0);

        Assert.AreEqual(2, scene.Draft.Leaves, "un dernier essai");
        CollectionAssert.AreEqual(Saved, scene.Ends);
        Assert.AreEqual(Reason, whileTidying, "la raison garde le long délai de Windows pendant le rangement");
        Assert.IsNull(scene.Reason);
        Assert.IsTrue(scene.Window.Session.HasEnded && scene.Window.Session.AppClosing);
        Assert.AreEqual("fin de la session, tout est enregistré", scene.Notes[^1].Note);
    }

    [STATestMethod]
    public void The_end_of_the_session_after_a_refusal_makes_one_last_attempt_then_tidies_up_even_if_it_fails()
    {
        using var scene = new SessionScene();
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));
        UiThread.Until(() => scene.Flow.IsDialogOpen);

        scene.Send(EndSession, 1, 0);

        Assert.AreEqual(2, scene.Draft.Leaves, "la question, puis le dernier essai");
        Assert.IsNull(scene.Reason);
        CollectionAssert.AreEqual(NotSaved, scene.Ends, "le texte qui ne s'écrit pas est perdu (jusqu'au lot 3)");
        Assert.IsFalse(scene.Window.Session.MayInstallUpdateOnExit);
    }

    [STATestMethod]
    public void The_end_of_the_session_during_the_attempt_settles_everything_and_the_answer_opens_nothing()
    {
        using var scene = new SessionScene();
        scene.Window.Hide();
        var hang = new TaskCompletionSource<bool>();
        Task<nint>? ending = null;
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        scene.Draft.Leaving = () =>
        {
            // Pendant la boucle de trois secondes, Windows dit que la session se termine (« … quand même »).
            var handle = scene.Handle;
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => ending = Task.Run(() => SendFrom(handle, EndSession, 1, 0)));
            return hang.Task;
        };
        scene.Window.SessionNote = note =>
        {
            scene.Notes.Add((note, scene.Flow.IsDialogOpen));
            if (note == "fin de la session, dernier essai")
            {
                // Le dernier essai ne revient pas : ses trois secondes passent.
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => scene.Time.Advance(ClosingFlow.SessionPatience));
            }
        };

        Assert.AreEqual(1, scene.Send(QueryEndSession, 0, 0));
        UiThread.Until(() => ending is { IsCompleted: true });
        TestShell.Flush();

        CollectionAssert.AreEqual(NotSaved, scene.Ends, "rangé une fois, par la fin de la session");
        Assert.IsTrue(scene.Window.Session.HasEnded);
        Assert.IsFalse(scene.Window.Session.WasRefused, "la réponse, venue après, ne touche plus à rien");
        Assert.IsFalse(scene.Window.IsVisible, "ni fenêtre ramenée");
        Assert.IsFalse(scene.Flow.IsDialogOpen, "ni message");
        Assert.IsNull(scene.Reason);
        hang.SetResult(true);
        TestShell.Flush();
    }

    [STATestMethod]
    public void When_wpf_asks_through_its_hidden_window_a_refusal_holds_windows_back_the_same_way()
    {
        using var scene = new SessionScene();
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        scene.Window.WindowState = WindowState.Minimized;

        Assert.IsFalse(scene.Window.SessionMayEnd(), "un texte refusé : retenu, et WPF ne lance pas sa propre fermeture");

        Assert.AreEqual(Reason, scene.Reason);
        Assert.AreEqual(WindowState.Normal, scene.Window.WindowState, "la fenêtre réduite revient");
        Assert.IsTrue(scene.Window.Session.WasRefused);
        Assert.IsFalse(scene.Window.Session.AppClosing);
        Assert.IsFalse(scene.Window.SessionMayEnd(), "un refus en cours : retenu tout de suite");
        Assert.AreEqual(1, scene.Draft.Leaves, "rien n'est réessayé");
    }

    [STATestMethod]
    public void When_wpf_accepts_through_its_hidden_window_its_own_closing_closes_kyfRev_without_asking()
    {
        using var scene = new SessionScene();

        Assert.IsTrue(scene.Window.SessionMayEnd(), "rien à enregistrer");
        Assert.IsTrue(scene.Window.Session.AppClosing, "WPF lance sa fermeture");

        // Un tour fini ensuite ne la retient plus, et sa fermeture n'attend rien (elle ignorerait un refus).
        scene.Window.EndSession(ending: false);
        Assert.IsFalse(scene.Window.Session.MayInstallUpdateOnExit);
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        scene.Window.Close();
        Assert.IsTrue(scene.Closed);
        Assert.IsFalse(scene.Flow.IsBusy);
    }

    [STATestMethod]
    public void A_critical_round_that_ends_without_ending_the_session_opens_the_message_and_keeps_windows_held()
    {
        using var scene = new SessionScene();
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, (nint)Critical));

        scene.Send(EndSession, 0, 0);

        UiThread.Until(() => scene.Flow.IsDialogOpen);
        Assert.AreEqual(Reason, scene.Reason, "le refus reste en place");
        Assert.IsEmpty(scene.Ends);
    }

    [STATestMethod]
    public void The_reason_is_removed_on_the_window_thread_even_when_asked_from_another()
    {
        using var scene = new SessionScene();
        scene.Draft.Left.Add(new Unsaved(UnsavedKind.Sheet, Ospf, UnsavedCause.Refused));
        Assert.AreEqual(0, scene.Send(QueryEndSession, 0, 0));

        var asking = Task.Run(scene.Window.Unblock);
        UiThread.Until(() => asking.IsCompleted);
        TestShell.Flush();

        Assert.IsNull(scene.Reason);
        CollectionAssert.AreEqual(PostedThenRemoved, scene.Block.Calls);
    }

    /// <summary>Envoie un message à la fenêtre <paramref name="handle"/>, comme Windows, et rend sa réponse ; -1 si elle n'en a pas donné.</summary>
    private static nint SendFrom(nint handle, int message, nint wParam, nint lParam) =>
        SendMessageTimeout(handle, message, wParam, lParam, 0, 30_000, out var result) == 0 ? -1 : result;

    /// <summary>Une fenêtre de kyfRev sur une coquille d'essai, une vue de brouillon simulée, et la vraie raison de Windows.</summary>
    private sealed class SessionScene : IDisposable
    {
        private readonly UiThread _ui = new();

        public SessionScene()
        {
            var test = new TestShell();
            Flow = new ClosingFlow(test.Shell, () => [Draft], Time);
            test.Shell.Closing = Flow;
            Window = new ShellWindow(test.Shell) { ShowActivated = false, Left = -10000, Top = -10000, Width = 800, Height = 600, WindowStartupLocation = WindowStartupLocation.Manual };
            Window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
            Window.ShutdownBlock = Block;
            Window.SessionEnded = Ends.Add;
            Window.SessionNote = note => Notes.Add((note, Flow.IsDialogOpen));
            Window.Closed += (_, _) => Closed = true;
            Window.Show();
            TestShell.Flush();
            Handle = new WindowInteropHelper(Window).Handle;
        }

        public ShellWindow Window { get; }

        public ClosingFlow Flow { get; }

        public nint Handle { get; }

        public bool Closed { get; private set; }

        public ManualTime Time { get; } = new(ClosingFlowTests.Scene.Start);

        public ClosingFlowTests.FakeView Draft { get; } = new();

        public RecordingBlock Block { get; } = new();

        public List<bool> Ends { get; } = [];

        public List<(string Note, bool DialogOpen)> Notes { get; } = [];

        /// <summary>La raison posée sur la fenêtre, telle que l'écran de Windows la montrerait.</summary>
        public string? Reason => ShutdownBlock.ReasonOf(Handle);

        /// <summary>
        /// Envoie un message à la fenêtre depuis un autre fil, comme Windows, et rend sa réponse ; le fil de l'interface tourne
        /// pendant ce temps.
        /// </summary>
        public nint Send(int message, nint wParam, nint lParam)
        {
            var handle = Handle;
            var sending = Task.Run(() => SendFrom(handle, message, wParam, lParam));
            UiThread.Until(() => sending.IsCompleted, TimeSpan.FromSeconds(40));
            return sending.GetAwaiter().GetResult();
        }

        /// <summary>Le temps passe, par dixièmes de seconde ; le fil de l'interface fait ce qui attendait après chacun.</summary>
        public void Pass(TimeSpan duration)
        {
            TestShell.Flush();
            for (var left = duration; left > TimeSpan.Zero; left -= TimeSpan.FromMilliseconds(100))
            {
                Time.Advance(left < TimeSpan.FromMilliseconds(100) ? left : TimeSpan.FromMilliseconds(100));
                TestShell.Flush();
            }
        }

        public void Dispose()
        {
            Draft.Leaving = null;
            Draft.Left.Clear();
            if (Flow.IsDialogOpen)
            {
                Flow.Answer(DialogChoice.None);
                TestShell.Flush();
            }
            if (!Closed)
            {
                // Plus rien à enregistrer : comme à la fin de la session, la fenêtre se ferme sans rien demander.
                Window.SessionEnded = null;
                Window.EndSession(ending: true);
                Window.Close();
            }
            _ui.Dispose();
        }
    }

    /// <summary>La vraie raison de Windows, et ce qu'on lui a demandé, dans l'ordre.</summary>
    private sealed class RecordingBlock : IShutdownBlock
    {
        private readonly ShutdownBlock _windows = new();

        public List<string> Calls { get; } = [];

        public bool Block(nint window, string reason)
        {
            Calls.Add("posée : " + reason);
            return _windows.Block(window, reason);
        }

        public bool Unblock(nint window)
        {
            Calls.Add("retirée");
            return _windows.Unblock(window);
        }
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    private static extern nint SendMessageTimeout(nint window, int message, nint wParam, nint lParam, int flags, int timeout, out nint result);
}
