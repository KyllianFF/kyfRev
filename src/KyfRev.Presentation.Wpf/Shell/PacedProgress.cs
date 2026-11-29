using System.Diagnostics;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Une progression dite à l'interface au rythme de ses images, pas à celui du travail : au plus une fois par
/// <see cref="Interval"/>, et toujours la dernière valeur reçue. Un téléchargement dit où il en est à chaque morceau reçu, une
/// conversion à chaque fichier : relayé tel quel (<see cref="Progress{T}"/>), chaque compte part dans la file de l'interface
/// avant les saisies et le dessin, l'interface ne reprend plus la main, et la jauge qui le montre relance son animation des
/// milliers de fois (le journal du 22/11 : « Animation relancée en boucle : ProgressBar « UpdateDialogBar » »).
/// </summary>
/// <typeparam name="T">Ce qui est dit.</typeparam>
public sealed class PacedProgress<T> : IProgress<T>
{
    /// <summary>L'écart le plus court entre deux comptes montrés : une dizaine par seconde.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    private static readonly long Started = Stopwatch.GetTimestamp();

    private readonly SynchronizationContext _context;
    private readonly Action<T> _show;
    private readonly Func<TimeSpan> _clock;
    private readonly Lock _gate = new();
    private T _latest = default!;
    private bool _unshown;
    private bool _waiting;
    private TimeSpan? _shown;

    /// <summary>Montre chaque compte par <paramref name="show"/>, sur le fil qui crée la progression.</summary>
    public PacedProgress(Action<T> show)
        : this(show, static () => Stopwatch.GetElapsedTime(Started))
    {
    }

    /// <summary>Pour les essais : l'horloge est donnée.</summary>
    internal PacedProgress(Action<T> show, Func<TimeSpan> clock)
    {
        ArgumentNullException.ThrowIfNull(show);
        ArgumentNullException.ThrowIfNull(clock);
        _show = show;
        _clock = clock;
        _context = SynchronizationContext.Current ?? new SynchronizationContext();
    }

    /// <summary>Combien de comptes ont été montrés (pour les essais).</summary>
    internal int Shown { get; private set; }

    /// <inheritdoc/>
    public void Report(T value)
    {
        TimeSpan wait;
        lock (_gate)
        {
            _latest = value;
            _unshown = true;
            if (_waiting)
            {
                // Un compte part déjà : il prendra celui-ci, le plus récent.
                return;
            }
            _waiting = true;
            wait = _shown is { } shown ? Interval - (_clock() - shown) : TimeSpan.Zero;
        }
        if (wait <= TimeSpan.Zero)
        {
            _context.Post(Deliver, null);
        }
        else
        {
            _ = Task.Delay(wait).ContinueWith(_ => _context.Post(Deliver, null), TaskScheduler.Default);
        }
    }

    /// <summary>Le travail est fini : le dernier compte se montre tout de suite, s'il ne l'est pas déjà. Sur le fil de l'interface.</summary>
    public void Flush() => Show(stillWaiting: true);

    private void Deliver(object? state) => Show(stillWaiting: false);

    private void Show(bool stillWaiting)
    {
        T value;
        lock (_gate)
        {
            _waiting &= stillWaiting;
            if (!_unshown)
            {
                return;
            }
            value = _latest;
            _unshown = false;
            _shown = _clock();
        }
        Shown++;
        _show(value);
    }
}
