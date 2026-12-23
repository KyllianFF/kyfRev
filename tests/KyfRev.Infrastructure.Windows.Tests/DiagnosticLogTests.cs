using System.IO;
using System.Text;
using Microsoft.Extensions.Logging;

namespace KyfRev.Infrastructure.Windows.Tests;

/// <summary>
/// Le journal de diagnostic (D57) : il s'allonge d'un démarrage à l'autre, tourne au-delà de
/// 1 Mo (au démarrage comme en cours d'exécution), masque le dossier du profil, et se tait plutôt
/// que d'arrêter l'application.
/// </summary>
[TestClass]
public sealed class DiagnosticLogTests
{
    private static readonly DateTimeOffset Morning = new(2026, 11, 1, 8, 30, 0, TimeSpan.Zero);

    [TestMethod]
    public void The_tail_takes_the_last_lines_and_starts_in_the_previous_log()
    {
        using var folder = new Folder();
        using var log = new DiagnosticLog(folder.Path, @"C:\Users\Élève", new Clock(Morning));
        File.WriteAllText(Path.Combine(folder.Path, "kyfRev.precedent.log"), "une\ndeux\n");
        File.WriteAllText(log.LogFile, "trois\n\nquatre\n");

        Assert.AreEqual("trois\nquatre\n", log.Tail(2));
        Assert.AreEqual("deux\ntrois\nquatre\n", log.Tail(3));
        Assert.AreEqual("une\ndeux\ntrois\nquatre\n", log.Tail(300));
    }

    [TestMethod]
    public void The_tail_of_a_log_that_does_not_exist_is_empty()
    {
        using var folder = new Folder();
        using var log = new DiagnosticLog(folder.Path, @"C:\Users\Élève", new Clock(Morning));
        File.Delete(log.LogFile);

        Assert.AreEqual("\n", log.Tail(10));
    }

    [TestMethod]
    public void Each_start_is_marked_and_lines_follow()
    {
        using var folder = new Folder();
        using var log = new DiagnosticLog(folder.Path, @"C:\Users\Élève", new Clock(Morning));

        log.Started("1.0.0-alpha.1", "installée");
        var logger = log.CreateLogger("KyfRev.Application.UseCases.VaultUseCases");
        Write(logger, LogLevel.Warning, @"Sauvegarde impossible : C:\Users\élève\Documents\kyfRev\Sauvegardes est en lecture seule");
        Write(logger, LogLevel.Debug, "Détail sans intérêt");
        var failure = new InvalidOperationException("Panne");
        DiagnosticLog.UnexpectedStop(logger, failure);
        var timeout = new TimeoutException("Trop long");
        DiagnosticLog.UnobservedTask(logger, timeout);
        DiagnosticLog.AnimationLoopCut(logger, "Border « Bloc » (Kyf.Duration.Fast, Views)");
        DiagnosticLog.ViewTrouble(logger, "System.InvalidOperationException");
        DiagnosticLog.ClosingTrouble(logger, "System.NullReferenceException");
        DiagnosticLog.SessionEnd(logger, "question 0x40000000 (critique), refusée");
        DiagnosticLog.ShutdownBlockTrouble(logger, 1400);
        DiagnosticLog.TidyTrouble(logger, "coffre", "System.IO.IOException");
        DiagnosticLog.ConversionNoteTrouble(logger, "pas noté, les réglages de ce poste ne s'écrivent pas");
        using var next = new DiagnosticLog(folder.Path, @"C:\Users\Élève", new Clock(Morning.AddHours(1)));

        var lines = File.ReadAllText(log.LogFile).Split('\n');
        Assert.AreEqual(string.Empty, lines[0]);
        Assert.AreEqual("=== 2026-11-01 08:30:00 ===", lines[1]);
        StringAssert.StartsWith(lines[2], "2026-11-01 08:30:00.000 INFO          kyfRev : Démarrage de kyfRev 1.0.0-alpha.1 (installée), ", StringComparison.Ordinal);
        Assert.AreEqual(@"2026-11-01 08:30:00.000 AVERTISSEMENT KyfRev.Application.UseCases.VaultUseCases : Sauvegarde impossible : %USERPROFILE%\Documents\kyfRev\Sauvegardes est en lecture seule", lines[3]);
        Assert.AreEqual("2026-11-01 08:30:00.000 CRITIQUE      KyfRev.Application.UseCases.VaultUseCases : Arrêt inattendu de kyfRev.", lines[4]);
        Assert.AreEqual("    System.InvalidOperationException: Panne", lines[5]);
        Assert.AreEqual("2026-11-01 08:30:00.000 ERREUR        KyfRev.Application.UseCases.VaultUseCases : Erreur d'une tâche de fond non observée.", lines[6]);
        Assert.AreEqual("    System.TimeoutException: Trop long", lines[7]);
        Assert.AreEqual("2026-11-01 08:30:00.000 AVERTISSEMENT KyfRev.Application.UseCases.VaultUseCases : Animation relancée en boucle, coupée : Border « Bloc » (Kyf.Duration.Fast, Views).", lines[8]);
        Assert.AreEqual("2026-11-01 08:30:00.000 ERREUR        KyfRev.Application.UseCases.VaultUseCases : Une vue n'a pas pu finir, le coffre reste ouvert : System.InvalidOperationException", lines[9]);
        Assert.AreEqual("2026-11-01 08:30:00.000 ERREUR        KyfRev.Application.UseCases.VaultUseCases : Erreur imprévue pendant la fermeture, comptée comme un texte non enregistré : System.NullReferenceException", lines[10]);
        Assert.AreEqual("2026-11-01 08:30:00.000 INFO          KyfRev.Application.UseCases.VaultUseCases : Fin de session de Windows : question 0x40000000 (critique), refusée.", lines[11]);
        Assert.AreEqual("2026-11-01 08:30:00.000 AVERTISSEMENT KyfRev.Application.UseCases.VaultUseCases : Raison de l'arrêt de Windows refusée : erreur 1400.", lines[12]);
        Assert.AreEqual("2026-11-01 08:30:00.000 AVERTISSEMENT KyfRev.Application.UseCases.VaultUseCases : Rangement en partant, coffre : System.IO.IOException.", lines[13]);
        Assert.AreEqual("2026-11-01 08:30:00.000 AVERTISSEMENT KyfRev.Application.UseCases.VaultUseCases : Dossier temporaire de conversion sur ce poste : pas noté, les réglages de ce poste ne s'écrivent pas.", lines[14]);
        Assert.AreEqual("=== 2026-11-01 09:30:00 ===", lines[^2], "le démarrage suivant continue le même journal");
        Assert.IsFalse(File.ReadAllText(log.LogFile).Contains("Détail", StringComparison.Ordinal), "à partir de l'information, comme la 0.x");
        Assert.IsNull(logger.BeginScope("portée"));
        Assert.IsFalse(logger.IsEnabled(LogLevel.None));
        Assert.IsTrue(logger.IsEnabled(LogLevel.Critical));
    }

    [TestMethod]
    public void Beyond_one_megabyte_the_log_becomes_the_previous_one()
    {
        using var folder = new Folder();
        var file = Path.Combine(folder.Path, "kyfRev.log");
        var previous = Path.Combine(folder.Path, "kyfRev.precedent.log");
        File.WriteAllText(previous, "très ancien");
        File.WriteAllText(file, new string('a', (int)DiagnosticLog.MaximumSize + 1));

        // Au démarrage.
        using var log = new DiagnosticLog(folder.Path, string.Empty, new Clock(Morning));
        Assert.AreEqual(DiagnosticLog.MaximumSize + 1, new FileInfo(previous).Length, "le précédent est remplacé");
        Assert.IsLessThan(100, new FileInfo(file).Length);

        // En cours d'exécution.
        var logger = log.CreateLogger("essai");
        var big = new string('b', 64 * 1024);
        for (var line = 0; line < 17; line++)
        {
            Write(logger, LogLevel.Information, big);
        }
        Assert.IsGreaterThan(DiagnosticLog.MaximumSize, new FileInfo(previous).Length);
        Assert.IsLessThan(DiagnosticLog.MaximumSize, new FileInfo(file).Length);
        Assert.HasCount(2, Directory.GetFiles(folder.Path), "deux fichiers au plus");
    }

    [TestMethod]
    public void A_log_that_cannot_be_written_falls_silent()
    {
        using var folder = new Folder();
        // Un fichier à la place du dossier du journal.
        var blocked = Path.Combine(folder.Path, "bloqué");
        File.WriteAllText(blocked, string.Empty);

        using var log = new DiagnosticLog(blocked, string.Empty, new Clock(Morning));
        log.Started("1.0.0", "portable");
        Write(log.CreateLogger("essai"), LogLevel.Error, "Rien ne s'écrit.");

        Assert.AreEqual(string.Empty, File.ReadAllText(blocked));
        Assert.AreEqual(Path.Combine(blocked, "kyfRev.log"), log.LogFile);
    }

    [TestMethod]
    public void A_log_held_by_another_program_speaks_again_a_minute_later()
    {
        using var folder = new Folder();
        var clock = new MovingClock(Morning);
        using var log = new DiagnosticLog(folder.Path, string.Empty, clock);
        var logger = log.CreateLogger("essai");
        using (new FileStream(log.LogFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Write(logger, LogLevel.Error, "Pendant qu'il est tenu.");
        }

        Write(logger, LogLevel.Error, "Aussitôt après.");
        clock.Now += DiagnosticLog.Silence;
        Write(logger, LogLevel.Error, "Une minute après.");

        var text = File.ReadAllText(log.LogFile, Encoding.UTF8);
        Assert.DoesNotContain("Pendant qu'il est tenu.", text);
        Assert.DoesNotContain("Aussitôt après.", text, "il se tait encore");
        Assert.Contains("Une minute après.", text, "puis il reprend");
    }

    [TestMethod]
    public void Lines_from_several_threads_are_never_mixed()
    {
        using var folder = new Folder();
        using var log = new DiagnosticLog(folder.Path, string.Empty, new Clock(Morning));
        var logger = log.CreateLogger("essai");

        Parallel.For(0, 200, n => Write(logger, LogLevel.Information, $"Ligne {n} {new string('x', 200)}"));

        var lines = File.ReadAllLines(log.LogFile, Encoding.UTF8).Where(line => line.Contains("Ligne", StringComparison.Ordinal)).ToList();
        Assert.HasCount(200, lines);
        Assert.IsTrue(lines.All(line => line.EndsWith(new string('x', 200), StringComparison.Ordinal)));
    }

    [TestMethod]
    [DataRow(@"Accès refusé à 'C:\Coffre\fiches\Histoire\L'été secret.md'.", @"Accès refusé à 'C:\<coffre>\fiches/…")]
    [DataRow("Introuvable : citations/Une pensée.md", "Introuvable : citations/…")]
    [DataRow(@"D:\x\.suivi\annotations\f_1.json", @"D:\<coffre>\.suivi/…")]
    [DataRow(@"Introuvable : 'E:\Cours\Mon coffre\objets\01J5.kyf'", @"Introuvable : 'E:\Cours\<coffre>\objets\01J5.kyf'")]
    [DataRow(@"E:\Mon coffre\index.kyf est tenu", @"E:\<coffre>\index.kyf est tenu")]
    [DataRow(@"E:/Mon coffre/kyfrev-chiffre.json", @"E:/<coffre>/kyfrev-chiffre.json")]
    [DataRow("Fichier « modeles/Cours privé.md » absent", "Fichier « modeles/…")]
    [DataRow("schemas/Réseau.json\nligne suivante", "schemas/…\nligne suivante")]
    public void A_path_inside_a_vault_loses_its_names(string text, string masked)
    {
        using var folder = new Folder();
        using var log = new DiagnosticLog(folder.Path, string.Empty, new Clock(Morning));

        Assert.AreEqual(masked, log.Mask(text));
    }

    [TestMethod]
    [DataRow("/_/src/KyfRev.Modules.Citations/OnlineQuoteSearch.cs:line 90")]
    [DataRow("mes.fiches/classeur")]
    [DataRow("deux fiches sans chemin")]
    [DataRow(@"C:\Program Files\kyfRev\objets.dll")]
    [DataRow(@"D:\Cours\index.kyfx")]
    [DataRow(@"Coffre\fiches sans dossier devant")]
    public void What_is_not_a_vault_path_stays(string text)
    {
        using var folder = new Folder();
        using var log = new DiagnosticLog(folder.Path, string.Empty, new Clock(Morning));

        Assert.AreEqual(text, log.Mask(text));
    }

    [TestMethod]
    public void An_exception_does_not_carry_a_title_into_the_log()
    {
        using var folder = new Folder();
        using var log = new DiagnosticLog(folder.Path, @"C:\Users\Élève", new Clock(Morning));

        log.CreateLogger("essai").Log(LogLevel.Error, default, "échec", new FileNotFoundException("absent", "fiches/Titre confidentiel.md"), (text, _) => text);

        var written = File.ReadAllText(log.LogFile, Encoding.UTF8);
        Assert.Contains("fiches/…", written);
        Assert.DoesNotContain("Titre confidentiel", written);
    }

    [TestMethod]
    public void A_vault_once_open_is_never_named_again()
    {
        using var folder = new Folder();
        using var log = new DiagnosticLog(folder.Path, @"C:\Users\Élève", new Clock(Morning));
        var logger = log.CreateLogger("essai");
        var open = @"C:\Users\Élève\Documents\Mon coffre\";
        log.OpenVault = () => open;

        // Un arrêt inattendu écrit l'erreur entière : le chemin qu'elle cite perd le nom du coffre.
        var missing = new DirectoryNotFoundException(@"Impossible de trouver une partie du chemin 'C:\Users\Élève\Documents\Mon coffre'.");
        DiagnosticLog.UnexpectedStop(logger, missing);
        // Fermé, il reste tu : ses voisins aussi, la casse ignorée, mais pas un mot qui le prolonge.
        open = null;
        Write(logger, LogLevel.Warning, @"Déjà pris : D:\Ailleurs\MON COFFRE chiffré (en clair), E:\Mon coffre (2)");
        Write(logger, LogLevel.Warning, @"Autres : D:\Mon coffret, D:\Mon coffre_ancien, Mon coffre sans chemin");

        var lines = File.ReadAllLines(log.LogFile, Encoding.UTF8);
        Assert.AreEqual(@"    System.IO.DirectoryNotFoundException: Impossible de trouver une partie du chemin '%USERPROFILE%\Documents\<coffre>'.", lines[3]);
        Assert.EndsWith(@"Déjà pris : D:\Ailleurs\<coffre> chiffré (en clair), E:\<coffre> (2)", lines[4]);
        Assert.EndsWith(@"Autres : D:\Mon coffret, D:\Mon coffre_ancien, Mon coffre sans chemin", lines[5]);
    }

    [TestMethod]
    public void Every_vault_named_to_the_log_is_hidden_and_nothing_else()
    {
        using var folder = new Folder();
        using var log = new DiagnosticLog(folder.Path, string.Empty, new Clock(Morning));

        log.Hide(null);
        log.Hide(" ");
        log.Hide(@"C:\");
        Assert.AreEqual(@"C:\Windows\Temp", log.Mask(@"C:\Windows\Temp"), "ni rien ni la racine d'un disque");

        log.Hide(@"D:\Cours\Bio");
        log.Hide(@"D:\Cours\Bio 2026");
        log.Hide(@"E:\Autre\bio");
        Assert.AreEqual(@"D:\Cours\<coffre> et D:\Cours\<coffre>\objets\a.kyf", log.Mask(@"D:\Cours\Bio 2026 et D:\Cours\Bio\objets\a.kyf"));
        Assert.AreEqual(@"D:\Cours\Biologie", log.Mask(@"D:\Cours\Biologie"));
    }

    [TestMethod]
    public void The_log_factory_needs_its_parameters_and_ignores_providers()
    {
        using var folder = new Folder();
        Assert.ThrowsExactly<ArgumentNullException>(() => new DiagnosticLog(null!, string.Empty, TimeProvider.System));
        Assert.ThrowsExactly<ArgumentNullException>(() => new DiagnosticLog(folder.Path, null!, TimeProvider.System));
        Assert.ThrowsExactly<ArgumentNullException>(() => new DiagnosticLog(folder.Path, string.Empty, null!));
        using var log = new DiagnosticLog(folder.Path, string.Empty, TimeProvider.System);
        log.AddProvider(null!);
        Assert.ThrowsExactly<ArgumentNullException>(() => log.CreateLogger("essai").Log(LogLevel.Information, default, "état", null, null!));
        Assert.AreEqual("rien à masquer", log.Mask("rien à masquer"));
    }

    /// <summary>Écrit un message tel quel, comme le ferait un message journalisé.</summary>
    private static void Write(ILogger logger, LogLevel level, string message) => logger.Log(level, default, message, null, (text, _) => text);

    private sealed class MovingClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Folder : IDisposable
    {
        public string Path { get; } = Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kyfrev-journal", Guid.NewGuid().ToString("N"))).FullName;

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
