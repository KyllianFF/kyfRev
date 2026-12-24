using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// Le journal de diagnostic, comme dans la 0.x (<c>diagnostic.rs</c>, D57) : <c>kyfRev.log</c>
/// s'allonge d'un démarrage à l'autre, pour qu'un arrêt inattendu reste expliqué après la
/// relance ; chaque démarrage y commence par une ligne repère. Au-delà de 1 Mo, il devient
/// <c>kyfRev.precedent.log</c> (le précédent est remplacé) : deux fichiers au plus. Comme le
/// prévoit le plan, la rotation se fait aussi en cours d'exécution, et le dossier du profil de
/// l'utilisateur est masqué (<c>%USERPROFILE%</c>), comme tout ce qui suit un dossier du coffre :
/// le titre d'une fiche ne sort pas d'un coffre chiffré par une erreur écrite ici. Le nom du coffre
/// non plus : celui des coffres ouverts pendant la session, et le dossier qui contient un dossier du
/// coffre, deviennent <c>&lt;coffre&gt;</c>. Le journal ne
/// bloque jamais l'application : s'il ne peut plus être écrit, il se tait une minute, puis réessaie (un antivirus ou une
/// sauvegarde qui le tenait ouvert l'a rendu).
/// </summary>
public sealed partial class DiagnosticLog : ILoggerFactory
{
    /// <summary>Taille au-delà de laquelle le journal passe en <c>kyfRev.precedent.log</c>.</summary>
    public const long MaximumSize = 1024 * 1024;

    /// <summary>Ce qui remplace le nom d'un coffre : <c>&lt;</c> et <c>&gt;</c> n'entrent dans aucun nom de dossier.</summary>
    public const string VaultMask = "<coffre>";

    private const string ProfileMask = "%USERPROFILE%";

    private readonly Lock _gate = new();
    private readonly Lock _vaultsGate = new();
    private readonly HashSet<string> _vaultNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _file;
    private readonly string _previous;
    private readonly string _profile;
    private readonly TimeProvider _time;
    private DateTimeOffset _silentUntil = DateTimeOffset.MinValue;

    /// <summary>Les noms de <see cref="_vaultNames"/>, en une expression ; rien tant qu'aucun coffre n'est connu.</summary>
    private volatile Regex? _vaults;

    /// <summary>Le temps pendant lequel le journal se tait après un échec.</summary>
    internal static readonly TimeSpan Silence = TimeSpan.FromMinutes(1);

    /// <summary>Le journal du dossier <paramref name="folder"/> ; le dossier du profil <paramref name="profile"/> y est masqué.</summary>
    public DiagnosticLog(string folder, string profile, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(time);
        _file = Path.Combine(folder, "kyfRev.log");
        _previous = Path.Combine(folder, "kyfRev.precedent.log");
        _profile = Path.TrimEndingDirectorySeparator(profile);
        _time = time;
        Write(() =>
        {
            Directory.CreateDirectory(folder);
            RotateIfFull();
            // Un démarrage se repère d'un coup d'œil dans un journal qui s'allonge.
            File.AppendAllText(_file, $"\n=== {Now:yyyy-MM-dd HH:mm:ss} ===\n");
        });
    }

    /// <summary>Le fichier du journal.</summary>
    public string LogFile => _file;

    /// <summary>
    /// Le dossier du coffre ouvert, rien s'il n'y en a pas ; lu à chaque ligne, sans attendre : son nom est tu dès qu'il est
    /// ouvert (<see cref="Hide"/>), et le reste jusqu'à la fin de la session, même fermé.
    /// </summary>
    public Func<string?>? OpenVault { get; set; }

    /// <summary>
    /// Tait le coffre <paramref name="root"/> dans les lignes qui suivent : le nom de son dossier devient
    /// <see cref="VaultMask"/> partout où il commence un élément de chemin, la casse ignorée, ses voisins compris (« … chiffré »,
    /// « … (en clair) »), mais pas un mot qui le prolonge (« Coffrets »). Sans effet sans chemin, ou pour la racine d'un disque.
    /// </summary>
    /// <param name="root">Le dossier d'un coffre.</param>
    public void Hide(string? root)
    {
        if (string.IsNullOrWhiteSpace(root) || Path.GetFileName(Path.TrimEndingDirectorySeparator(root)) is not { Length: > 0 } name)
        {
            return;
        }
        lock (_vaultsGate)
        {
            if (_vaultNames.Add(name))
            {
                // Le plus long d'abord : « Coffre 2026 » avant « Coffre ».
                var names = string.Join('|', _vaultNames.OrderByDescending(known => known.Length).Select(Regex.Escape));
                _vaults = new Regex(
                    $@"(?<=[\\/])(?:{names})(?![\p{{L}}\p{{N}}_])",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
                    Regex.InfiniteMatchTimeout);
            }
        }
    }

    /// <summary>Les dernières lignes du journal, au plus <paramref name="count"/>, le précédent servant de début.</summary>
    public string Tail(int count)
    {
        var lines = new[] { _previous, _file }.SelectMany(ReadLines).ToList();
        return string.Join('\n', lines.Skip(Math.Max(0, lines.Count - count))) + '\n';
    }

    /// <summary>Les lignes d'un journal, même en cours d'écriture ; rien s'il n'existe pas.</summary>
    private static string[] ReadLines(string file)
    {
        if (!File.Exists(file))
        {
            return [];
        }
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    private DateTimeOffset Now => _time.GetLocalNow();

    /// <summary>Consigne le démarrage : version, mode, système.</summary>
    public void Started(string version, string mode)
    {
        var logger = CreateLogger("kyfRev");
        if (logger.IsEnabled(LogLevel.Information))
        {
            LogStarted(logger, version, mode, RuntimeInformation.OSDescription, RuntimeInformation.OSArchitecture);
        }
    }

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    /// <summary>Sans effet : le journal n'a qu'une destination.</summary>
    public void AddProvider(ILoggerProvider provider)
    {
    }

    /// <summary>Rien à libérer : chaque ligne est écrite et fermée aussitôt.</summary>
    public void Dispose()
    {
    }

    /// <summary>
    /// Le texte avec le dossier du profil masqué, le nom des coffres aussi, et la fin de ligne dès qu'un chemin entre dans le
    /// coffre.
    /// </summary>
    internal string Mask(string text)
    {
        var masked = _profile.Length == 0 ? text : text.Replace(_profile, ProfileMask, StringComparison.OrdinalIgnoreCase);
        if (_vaults is { } vaults)
        {
            masked = vaults.Replace(masked, VaultMask);
        }
        return VaultPath().Replace(VaultFolder().Replace(masked, VaultMask), "$1/…");
    }

    // Jusqu'à la fin de la ligne, et pas jusqu'au guillemet : un titre français contient des apostrophes et des espaces.
    [GeneratedRegex(@"(?<![\p{L}\p{N}_.\-])(fiches|citations|modeles|schemas|\.suivi)[\\/][^\r\n]*")]
    private static partial Regex VaultPath();

    // Le dossier d'un coffre que le journal ne connaît pas encore : celui qui contient un dossier d'un coffre en clair, ou les
    // objets, l'index ou l'en-tête d'un coffre chiffré (EncryptedVault).
    [GeneratedRegex(@"(?<=[\\/])[^\\/\r\n]+(?=[\\/](?:(?:fiches|citations|modeles|schemas|\.suivi|objets)[\\/]|(?:index\.kyf|kyfrev-chiffre\.json)\b))")]
    private static partial Regex VaultFolder();

    private void Append(LogLevel level, string category, string message, Exception? exception)
    {
        var line = new StringBuilder()
            .Append(CultureInfo.InvariantCulture, $"{Now:yyyy-MM-dd HH:mm:ss.fff} {Name(level),-13} {category} : {message}\n");
        if (exception is not null)
        {
            // L'exception et sa pile, en retrait sous la ligne.
            line.Append(("    " + exception + "\n").Replace("\n", "\n    ", StringComparison.Ordinal).TrimEnd(' '));
        }
        Hide(OpenVault?.Invoke());
        var text = Mask(line.ToString());
        Write(() =>
        {
            RotateIfFull();
            File.AppendAllText(_file, text);
        });
    }

    /// <summary>Écrit sous verrou ; un échec rend le journal muet un moment plutôt que d'arrêter l'application.</summary>
    private void Write(Action write)
    {
        lock (_gate)
        {
            if (_time.GetUtcNow() < _silentUntil)
            {
                return;
            }
            try
            {
                write();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                _silentUntil = _time.GetUtcNow() + Silence;
            }
        }
    }

    private void RotateIfFull()
    {
        if (new FileInfo(_file) is { Exists: true, Length: > MaximumSize })
        {
            File.Move(_file, _previous, overwrite: true);
        }
    }

    /// <summary>Consigne un arrêt inattendu de l'application (exception non rattrapée).</summary>
    [LoggerMessage(Level = LogLevel.Critical, Message = "Arrêt inattendu de kyfRev.")]
    public static partial void UnexpectedStop(ILogger logger, Exception? exception);

    /// <summary>
    /// Consigne une animation relancée en boucle, que l'interface a coupée au lieu de laisser l'application se fermer : de
    /// quel élément il s'agit, pour en trouver la cause.
    /// </summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Animation relancée en boucle, coupée : {Element}.")]
    public static partial void AnimationLoopCut(ILogger logger, string element);

    /// <summary>Consigne pourquoi la notification de Windows n'a pas pu partir : la bulle de l'icône l'a remplacée.</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Notification de Windows : {Reason}.")]
    public static partial void ToastTrouble(ILogger logger, string reason);

    /// <summary>Consigne pourquoi Windows ne suit pas le réglage du lancement avec la session (Microsoft Store).</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Lancement avec la session : {Reason}.")]
    public static partial void StartupTrouble(ILogger logger, string reason);

    /// <summary>Consigne l'erreur d'une tâche de fond dont personne n'a observé l'issue.</summary>
    [LoggerMessage(Level = LogLevel.Error, Message = "Erreur d'une tâche de fond non observée.")]
    public static partial void UnobservedTask(ILogger logger, Exception exception);

    /// <summary>Consigne un incident du moteur web : sa raison, jamais le contenu d'une fiche.</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Moteur web : {Reason}.")]
    public static partial void WebEngineTrouble(ILogger logger, string reason);

    /// <summary>Consigne l'erreur d'une vue qui devait finir avant le verrouillage : le coffre est resté ouvert. Jamais son message.</summary>
    [LoggerMessage(Level = LogLevel.Error, Message = "Une vue n'a pas pu finir, le coffre reste ouvert : {Incident}")]
    public static partial void ViewTrouble(ILogger logger, string incident);

    /// <summary>
    /// Consigne une erreur imprévue pendant la fermeture de kyfRev, d'une vue ou de la fermeture elle-même : elle compte comme un
    /// texte refusé, et le message le dit. Sa nature et l'endroit du code, jamais son message.
    /// </summary>
    [LoggerMessage(Level = LogLevel.Error, Message = "Erreur imprévue pendant la fermeture, comptée comme un texte non enregistré : {Incident}")]
    public static partial void ClosingTrouble(ILogger logger, string incident);

    /// <summary>
    /// Consigne un pas de la fin de session de Windows : la question, sa réponse, la fin du tour, le dernier essai. De quoi
    /// retracer un arrêt retenu ; jamais le nom de ce qui n'est pas enregistré.
    /// </summary>
    [LoggerMessage(Level = LogLevel.Information, Message = "Fin de session de Windows : {Step}.")]
    public static partial void SessionEnd(ILogger logger, string step);

    /// <summary>Consigne que Windows a refusé la raison de l'arrêt retenu : son code d'erreur seul.</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Raison de l'arrêt de Windows refusée : erreur {Error}.")]
    public static partial void ShutdownBlockTrouble(ILogger logger, int error);

    /// <summary>
    /// Consigne qu'un dossier temporaire de conversion n'a pas pu être noté, ou oublié, sur ce poste (rangée 61) : l'étape,
    /// jamais son chemin. La conversion se fait quand même.
    /// </summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Dossier temporaire de conversion sur ce poste : {Trouble}.")]
    public static partial void ConversionNoteTrouble(ILogger logger, string trouble);

    /// <summary>Consigne l'erreur d'une étape du rangement en partant : laquelle, et le type de l'erreur, jamais son message.</summary>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Rangement en partant, {Step} : {Type}.")]
    public static partial void TidyTrouble(ILogger logger, string step, string type);

    [LoggerMessage(Level = LogLevel.Information, Message = "Démarrage de kyfRev {Version} ({Mode}), {System} {Architecture}.")]
    private static partial void LogStarted(ILogger logger, string version, string mode, string system, Architecture architecture);

    private static string Name(LogLevel level) => level switch
    {
        LogLevel.Trace => "TRACE",
        LogLevel.Debug => "DÉBOGAGE",
        LogLevel.Information => "INFO",
        LogLevel.Warning => "AVERTISSEMENT",
        LogLevel.Error => "ERREUR",
        _ => "CRITIQUE",
    };

    private sealed class Logger(DiagnosticLog log, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        // Comme la 0.x : à partir de l'information.
        public bool IsEnabled(LogLevel logLevel) => logLevel is >= LogLevel.Information and < LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            if (IsEnabled(logLevel))
            {
                log.Append(logLevel, category, formatter(state, exception), exception);
            }
        }
    }
}
