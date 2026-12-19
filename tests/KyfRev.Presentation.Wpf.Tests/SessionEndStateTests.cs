using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Lot 1C : l'état de la fin de session de Windows, et ce qu'il décide pour une mise à jour prévue (jamais pendant que Windows
/// termine la session) ; puis le rangement en partant, étape par étape.
/// </summary>
[TestClass]
public sealed class SessionEndStateTests
{
    private static readonly string[] BothSteps = ["coffre", "services"];

    [TestMethod]
    public void Without_any_round_the_update_installs_when_kyfRev_closes()
    {
        var state = new SessionEndState();

        Assert.IsTrue(state.MayInstallUpdateOnExit);
        Assert.IsFalse(state.IsEnding || state.WasRefused || state.HasEnded || state.AppClosing);
    }

    [TestMethod]
    public void A_refused_round_then_a_closing_that_finishes_leaves_the_update_for_later()
    {
        var state = new SessionEndState();
        state.Refuse();
        Assert.IsTrue(state.MayInstallUpdateOnExit, "retenue, la session continue");

        // La fiche libérée, ou « Fermer sans enregistrer » : la fermeture finit, et Windows reprend l'arrêt.
        state.ClosingFinished();

        Assert.IsTrue(state.IsEnding);
        Assert.IsFalse(state.MayInstallUpdateOnExit);
    }

    [TestMethod]
    public void A_refused_round_then_a_return_then_a_later_closing_installs_the_update_as_usual()
    {
        var state = new SessionEndState();
        state.Refuse();
        state.Restart();

        state.ClosingFinished();

        Assert.IsFalse(state.WasRefused);
        Assert.IsTrue(state.MayInstallUpdateOnExit);
    }

    [TestMethod]
    public void An_accepted_round_that_ends_without_ending_the_session_lets_the_update_install()
    {
        var state = new SessionEndState();
        state.Accept();
        Assert.IsFalse(state.MayInstallUpdateOnExit);

        state.GoOn();

        Assert.IsTrue(state.MayInstallUpdateOnExit);
    }

    [TestMethod]
    public void Once_wpf_closes_kyfRev_neither_a_cancelled_round_nor_a_new_closing_brings_the_update_back()
    {
        var state = new SessionEndState();
        state.WpfCloses();

        state.GoOn();
        state.Restart();

        Assert.IsTrue(state.AppClosing && state.IsEnding);
        Assert.IsFalse(state.MayInstallUpdateOnExit);
    }

    [TestMethod]
    public void After_the_end_of_the_session_a_late_refusal_changes_nothing()
    {
        var state = new SessionEndState();
        state.End();

        state.Refuse();
        state.GoOn();

        Assert.IsTrue(state.HasEnded && state.AppClosing && state.IsEnding);
        Assert.IsFalse(state.WasRefused);
        Assert.IsFalse(state.MayInstallUpdateOnExit);
    }

    [TestMethod]
    public void A_tidying_step_that_fails_is_reported_by_its_type_and_the_next_steps_still_run()
    {
        var done = new List<string>();
        var reported = new List<(string Step, string Type)>();

        LeavingTidy.Run(
            [
                ("coffre", () => done.Add("coffre")),
                ("icône de la barre d'état", () => throw new InvalidOperationException("Routage OSPF")),
                ("services", () => done.Add("services")),
            ],
            (step, type) => reported.Add((step, type)));

        CollectionAssert.AreEqual(BothSteps, done);
        Assert.AreEqual(("icône de la barre d'état", "System.InvalidOperationException"), reported.Single(), "le type, jamais le message");
        LeavingTidy.Run([("seul", () => throw new InvalidOperationException())], report: null);
    }
}
