using KyfRev.Application.UseCases;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Quand <c>Aujourd'hui.md</c> se réécrit (rangée 35D) : à l'ouverture d'un coffre, puis chaque matin à 7 h, tant que kyfRev
/// tourne ; seulement si le réglage le demande. L'écriture elle-même attend les cases cochées qui n'ont pas eu de réponse, et
/// refuse un coffre chiffré : ce n'est pas ici qu'on le décide.
/// </summary>
public sealed class TodayFileFollower
{
    /// <summary>L'heure de la réécriture du matin.</summary>
    public static readonly TimeOnly MorningTime = new(7, 0);

    private readonly MachineSettings _machine;
    private readonly TimeProvider _time;
    private readonly Func<string?> _root;
    private readonly Func<TodayFileWrite?> _write;
    private string? _writtenFor;
    private DateTimeOffset? _writtenAt;
    private bool _writing;

    /// <summary>
    /// Le suivi, sur les préférences de cet ordinateur et l'horloge ; ce qui dit le coffre ouvert (rien : aucun), et ce qui écrit
    /// le fichier, hors du fil de l'interface (rien : il n'a pas pu l'être).
    /// </summary>
    public TodayFileFollower(MachineSettings machine, TimeProvider time, Func<string?> root, Func<TodayFileWrite?> write)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(write);
        _machine = machine;
        _time = time;
        _root = root;
        _write = write;
    }

    /// <summary>
    /// Réécrit le fichier s'il le faut maintenant : un coffre qui vient de s'ouvrir, ou le matin passé 7 h depuis la dernière
    /// écriture. Rend ce qui a été fait ; rien s'il n'y avait rien à faire.
    /// </summary>
    public async Task<TodayFileWrite?> CheckAsync()
    {
        if (_writing || !_machine.Current.TodayFile || _root() is not { } root)
        {
            return null;
        }
        var now = _time.GetLocalNow();
        var morning = new DateTimeOffset(DateOnly.FromDateTime(now.DateTime).ToDateTime(MorningTime), now.Offset);
        var due = root != _writtenFor || _writtenAt is not { } last || (now >= morning && last < morning);
        if (!due)
        {
            return null;
        }
        _writing = true;
        try
        {
            var done = await Task.Run(_write).ConfigureAwait(true);
            if (done is not null)
            {
                _writtenFor = root;
                _writtenAt = now;
            }
            return done;
        }
        finally
        {
            _writing = false;
        }
    }

    /// <summary>Le réglage a changé, ou un autre coffre s'est ouvert : la prochaine vérification réécrit le fichier.</summary>
    public void Forget()
    {
        _writtenFor = null;
        _writtenAt = null;
    }
}
