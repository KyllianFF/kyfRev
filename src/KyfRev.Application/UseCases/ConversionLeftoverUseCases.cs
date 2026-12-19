using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using Microsoft.Extensions.Logging;

namespace KyfRev.Application.UseCases;

/// <summary>
/// Les dossiers temporaires de conversion restés sur ce poste (rangée 61) : la tournée du lancement, qui dit lesquels signaler,
/// du plus ancien au plus récent ; leur mesure ; leur retrait, à la demande expresse de la personne. Chaque méthode touche au
/// disque : à appeler hors du fil de l'interface. Le journal dit ce qui arrive à chacun, jamais son chemin ni le message d'une
/// erreur.
/// </summary>
/// <param name="notes">Ce que ce poste retient des dossiers temporaires.</param>
/// <param name="leftovers">Le disque, qui les vérifie, les mesure et les retire.</param>
/// <param name="logger">Le journal de diagnostic.</param>
/// <param name="time">L'horloge, qui dit depuis quand un dossier injoignable l'est ; rien : celle du système.</param>
public sealed partial class ConversionLeftoverUseCases(IConversionNotes notes, IConversionLeftovers leftovers, ILogger<ConversionLeftoverUseCases> logger, TimeProvider? time = null)
{
    /// <summary>Au-delà, un dossier noté que le disque ne laisse toujours pas voir est oublié : la clé ne reviendra pas.</summary>
    public static readonly TimeSpan UnreachableFor = TimeSpan.FromDays(30);

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>
    /// La tournée du lancement : les dossiers notés sur ce poste à signaler, du plus ancien au plus récent. Un dossier parti,
    /// ou qui a changé depuis la conversion, est oublié sans rien dire (et sans y toucher) ; un dossier où une conversion
    /// travaille, ou que le disque ne laisse pas voir (une clé débranchée), garde sa note pour le lancement suivant, sans être
    /// signalé, sauf s'il ne se voit plus depuis <see cref="UnreachableFor"/> : il est alors oublié. Les dossiers notés sur un
    /// autre poste (une copie portable) ne sont ni regardés ni oubliés.
    /// </summary>
    public IReadOnlyList<ConversionLeftover> ToSignal()
    {
        var signaled = new List<ConversionLeftover>();
        // Une copie : oublier un dossier change la liste notée.
        foreach (var leftover in notes.Noted.Where(leftover => leftover.IsOnThisMachine).ToList())
        {
            var state = leftovers.Check(leftover);
            if (state is LeftoverState.Gone or LeftoverState.Changed)
            {
                notes.Forget(leftover.Folder);
            }
            else if (state == LeftoverState.Present)
            {
                signaled.Add(leftover);
            }
            LogChecked(logger, leftover.Kind, state);
            if (state == LeftoverState.Unreachable && _time.GetUtcNow() - leftover.NotedAt > UnreachableFor)
            {
                notes.Forget(leftover.Folder);
                LogExpired(logger, leftover.Kind, UnreachableFor.Days);
            }
        }
        return signaled;
    }

    /// <summary>Ce que contient le dossier, pour la confirmation : rien s'il ne se compte pas.</summary>
    public LeftoverContents? Measure(ConversionLeftover leftover)
    {
        ArgumentNullException.ThrowIfNull(leftover);
        return leftovers.Measure(leftover);
    }

    /// <summary>
    /// Retire le dossier, à la demande expresse de la personne, vérifications refaites : retiré, parti, ou changé depuis la
    /// conversion (rien n'est alors effacé), il est oublié ; un élément qui ne s'efface pas, ou un retrait arrêté par
    /// <paramref name="cancellation"/> entre deux éléments, garde la note : ce qui reste sera signalé au lancement suivant.
    /// </summary>
    public LeftoverPurge Purge(ConversionLeftover leftover, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(leftover);
        var purge = leftovers.Purge(leftover, cancellation);
        if (purge.Forgets)
        {
            notes.Forget(leftover.Folder);
        }
        LogPurged(logger, leftover.Kind, purge.Outcome, purge.Forgets);
        return purge;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Dossier temporaire d'une conversion ({Kind}) resté, au lancement : {State}.")]
    private static partial void LogChecked(ILogger logger, ConversionKind kind, LeftoverState state);

    [LoggerMessage(Level = LogLevel.Information, Message = "Dossier temporaire d'une conversion ({Kind}) injoignable depuis plus de {Days} jours : note oubliée.")]
    private static partial void LogExpired(ILogger logger, ConversionKind kind, int days);

    [LoggerMessage(Level = LogLevel.Information, Message = "Retrait du dossier temporaire d'une conversion ({Kind}) : {Outcome}, note oubliée {Forgotten}.")]
    private static partial void LogPurged(ILogger logger, ConversionKind kind, LeftoverOutcome outcome, bool forgotten);
}
