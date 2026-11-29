using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Une progression dite à l'interface à son rythme (la boucle relevée dans le journal du 22/11 : la jauge du téléchargement
/// relancée à chaque morceau reçu) : au plus un compte par dixième de seconde, toujours le dernier, et rien de perdu à la fin.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class PacedProgressTests
{
    [STATestMethod]
    public void A_download_told_at_every_chunk_reaches_the_interface_a_few_times_with_the_last_count()
    {
        using var ui = new UiThread();
        var now = TimeSpan.Zero;
        var shown = new List<long>();
        var progress = new PacedProgress<long>(shown.Add, () => now);

        // Dix mille morceaux reçus hors du fil de l'interface, sans que celle-ci ait la main entre deux.
        Task.Run(() =>
        {
            for (var received = 1L; received <= 10_000; received++)
            {
                ((IProgress<long>)progress).Report(received);
            }
        }).Wait();
        UiThread.Until(() => shown.Count > 0);

        Assert.HasCount(1, shown, "tout ce qui est arrivé d'un coup se montre en une fois");
        Assert.AreEqual(10_000, shown[0], "la dernière valeur");

        // Juste après, le compte suivant attend son tour : un dixième de seconde après le précédent, pas avant.
        now = TimeSpan.FromMilliseconds(30);
        ((IProgress<long>)progress).Report(10_001);
        ((IProgress<long>)progress).Report(10_002);
        UiThread.Until(() => shown.Count == 2);
        Assert.AreEqual(10_002, shown[1]);
        Assert.AreEqual(2, progress.Shown);

        // Le travail fini, le dernier compte se montre tout de suite ; déjà montré, rien de plus.
        now = TimeSpan.FromMilliseconds(40);
        ((IProgress<long>)progress).Report(10_003);
        progress.Flush();
        Assert.AreEqual(10_003, shown[^1]);
        progress.Flush();
        Assert.HasCount(3, shown);
        var later = DateTime.UtcNow.AddMilliseconds(250);
        UiThread.Until(() => DateTime.UtcNow > later);
        Assert.HasCount(3, shown, "le compte prévu ne remontre pas ce qui l'a déjà été");
    }

    [TestMethod]
    public void Without_an_interface_thread_it_tells_on_the_thread_pool()
    {
        var shown = new TaskCompletionSource<int>();
        var progress = new PacedProgress<int>(shown.SetResult);

        ((IProgress<int>)progress).Report(7);

        Assert.IsTrue(shown.Task.Wait(TimeSpan.FromSeconds(5)));
        Assert.AreEqual(7, shown.Task.Result);
        Assert.ThrowsExactly<ArgumentNullException>(() => new PacedProgress<int>(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => new PacedProgress<int>(_ => { }, null!));
    }
}
