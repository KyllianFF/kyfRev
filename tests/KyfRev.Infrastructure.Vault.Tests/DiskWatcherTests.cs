using System.Collections.Concurrent;
using KyfRev.Infrastructure.Vault.Files;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>Ce qui regarde le dossier du coffre : les chemins changés partent ensemble, après un moment de calme.</summary>
[TestClass]
public sealed class DiskWatcherTests
{
    private static readonly string[] Expected = [".suivi/fiches/f_1.json", "a.md", "b.md"];

    [TestMethod]
    public void Changed_paths_come_together_after_a_quiet_moment_and_stop_once_released()
    {
        var root = Directory.CreateTempSubdirectory("kyfrev-regard-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, ".suivi", "fiches"));
            using var batches = new BlockingCollection<IReadOnlyList<string>>();
            var watch = new DiskWatcher(TimeSpan.FromMilliseconds(200)).Watch(root, batches.Add);

            File.WriteAllText(Path.Combine(root, ".suivi", "fiches", "f_1.json"), "{}");
            File.WriteAllText(Path.Combine(root, "a.md"), "un");
            File.Move(Path.Combine(root, "a.md"), Path.Combine(root, "b.md"));

            Assert.IsTrue(batches.TryTake(out var batch, TimeSpan.FromSeconds(10)), "rien n'est venu");
            // Une seconde vague peut suivre si le système tarde : on les réunit.
            while (batches.TryTake(out var more, TimeSpan.FromMilliseconds(600)))
            {
                batch = [.. batch, .. more];
            }
            CollectionAssert.IsSubsetOf(Expected, batch.ToArray());
            Assert.IsTrue(batch.All(path => !path.Contains('\\', StringComparison.Ordinal)), "séparés par /");

            watch.Dispose();
            watch.Dispose();
            File.WriteAllText(Path.Combine(root, "c.md"), "trois");
            Assert.IsFalse(batches.TryTake(out _, TimeSpan.FromMilliseconds(800)), "libéré, il ne dit plus rien");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [TestMethod]
    public void A_folder_that_cannot_be_watched_is_refused_at_once()
    {
        var watcher = new DiskWatcher();

        Assert.ThrowsExactly<ArgumentNullException>(() => watcher.Watch(null!, _ => { }));
        Assert.ThrowsExactly<ArgumentNullException>(() => watcher.Watch(Path.GetTempPath(), null!));
        Assert.ThrowsExactly<ArgumentException>(() => watcher.Watch(Path.Combine(Path.GetTempPath(), "kyfrev-absent-" + Guid.NewGuid().ToString("N")), _ => { }));
    }
}
