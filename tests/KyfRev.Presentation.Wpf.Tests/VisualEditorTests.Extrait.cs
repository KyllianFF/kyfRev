namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// L'assistant écrit dans le texte mis en forme par un échange d'extrait : seuls les blocs touchés changent, et Annuler le
/// défait d'un coup.
/// </summary>
public sealed partial class VisualEditorTests
{
    private const string Routing = "# Routage\n\nLe routage fait *passer* le trafic.\n\n- VLAN 10\n- VLAN 20\n\nFin du cours.\n";

    [EngineTest]
    public void An_excerpt_is_replaced_in_one_gesture_that_undo_takes_back()
    {
        using var scene = new Scene(Routing);
        UiThread.Until(() => scene.Shown.Contains("Fin du cours", StringComparison.Ordinal));

        var replaced = scene.Editor.ReplaceExcerptAsync("fait *passer* le trafic", "fait passer le trafic d'un ==VLAN== à l'autre");
        UiThread.Until(() => replaced.IsCompleted);

        Assert.IsTrue(replaced.Result);
        var expected = Routing.Replace("fait *passer* le trafic", "fait passer le trafic d'un ==VLAN== à l'autre", StringComparison.Ordinal);
        UiThread.Until(() => scene.OnDisk == expected);
        UiThread.Until(() => scene.Shown.Contains("fait passer le trafic", StringComparison.Ordinal) && scene.Shown.Contains("VLAN", StringComparison.Ordinal));

        var missing = scene.Editor.ReplaceExcerptAsync("un passage absent", "autre chose");
        UiThread.Until(() => missing.IsCompleted);
        Assert.IsFalse(missing.Result, "un extrait qui n'est plus dans la fiche ne change rien");
        var text = scene.Editor.CurrentTextAsync();
        UiThread.Until(() => text.IsCompleted);
        Assert.AreEqual(expected, text.Result);

        UiThread.Until(() => scene.Editor.UndoCommand.CanExecute(null));
        scene.Editor.UndoCommand.Execute(null);
        UiThread.Until(() => scene.OnDisk == Routing);
    }
}
