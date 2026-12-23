using System.Collections.Concurrent;
using KyfRev.Application.Ports;

namespace KyfRev.Application.UseCases;

/// <summary>
/// Le coffre ouvert, partagé par tous les cas d'usage, ceux des modules compris. Une seule
/// opération à la fois : l'écran, les tâches de fond et les modules passent par lui.
/// </summary>
public sealed class VaultHost : IDisposable
{
    /// <summary>Message de refus quand aucun coffre n'est ouvert (celui de la 0.x).</summary>
    public const string NoVaultOpen = "Aucun coffre n'est ouvert.";

    private readonly Lock _gate = new();
    private IVault? _vault;

    /// <summary>Ce qui a été promis au coffre (<see cref="UseSoonAsync"/>) et ne s'est pas encore fait, dans l'ordre.</summary>
    private readonly ConcurrentQueue<Task> _promised = new();

    /// <summary>Le dossier de <see cref="_vault"/>, tenu à part : il se lit sans passer par <see cref="_gate"/>.</summary>
    private volatile string? _root;

    /// <summary>Les opérations en cours sur le coffre : une au plus, puisqu'elles passent l'une après l'autre.</summary>
    private volatile int _running;

    /// <summary>
    /// Une opération tient le coffre en ce moment : une autre qui le demande attend qu'elle finisse. Se lit sans attendre, comme
    /// <see cref="Root"/> : à la fermeture de kyfRev, un enregistrement qui ne revient pas est le plus souvent pris derrière une
    /// longue opération (un import), et l'écran le dit au lieu de parler d'un refus.
    /// </summary>
    public bool IsBusy => _running > 0;

    /// <summary>
    /// Dossier du coffre ouvert ; rien si aucun ne l'est. Se lit sans attendre : une longue opération (un import) tient le
    /// coffre, et le fil de l'interface n'a pas à la laisser finir pour savoir lequel est ouvert.
    /// </summary>
    public string? Root => _root;

    /// <summary>
    /// Le dossier des sauvegardes choisi sur ce poste pour un coffre, d'après son dossier ; rien (ou une réponse vide) : celui
    /// par défaut, « Sauvegardes » à côté du coffre. Le choix est un chemin de cet ordinateur : il n'est pas dans le coffre.
    /// </summary>
    public Func<string, string?>? ChosenBackupFolder { get; set; }

    /// <summary>Le dossier des sauvegardes du coffre <paramref name="root"/> : celui choisi sur ce poste, sinon à côté de lui.</summary>
    public string BackupFolderOf(string root) =>
        ChosenBackupFolder?.Invoke(root) is { Length: > 0 } chosen && Path.IsPathFullyQualified(chosen) ? chosen : BackupFolders.For(root);

    /// <summary>Ferme le coffre ouvert (son verrou est libéré).</summary>
    public void Dispose() => Close();

    /// <summary>
    /// Ferme le coffre ouvert, une fois finie l'opération en cours : son verrou est libéré, et la clé d'un coffre chiffré
    /// effacée. Un autre coffre peut ensuite prendre sa place.
    /// </summary>
    internal void Close()
    {
        lock (_gate)
        {
            KeepPromises();
            // Retiré d'abord : même si sa fermeture échoue, plus rien ne l'atteint.
            var vault = _vault;
            _vault = null;
            _root = null;
            vault?.Dispose();
        }
    }

    /// <summary>
    /// Exécute <paramref name="action"/> sur le coffre ouvert. Un refus du coffre devient un
    /// <see cref="Outcome{T}"/> refusé, avec son message et sa cause.
    /// </summary>
    public Outcome<T> Use<T>(Func<IVault, T> action)
    {
        IVault vault;
        OperationException refused;
        lock (_gate)
        {
            KeepPromises();
            if (_vault is null)
            {
                return Outcome.Refused<T>(NoVaultOpen, isRule: true);
            }
            vault = _vault;
            _running++;
            try
            {
                return Outcome.Of(action(vault));
            }
            catch (OperationException exception)
            {
                refused = exception;
            }
            finally
            {
                _running--;
            }
        }
        // Le coffre est rendu d'abord : un partage réseau disparu met de longues secondes à le dire, et personne n'a à les
        // attendre pour lire un autre coffre, ou fermer celui-ci.
        return Outcome.Refused<T>(refused.Message, CauseOf(refused, vault), refused.IsRule);
    }

    /// <summary>
    /// Promet <paramref name="action"/> au coffre ouvert, sans l'attendre : elle se fait dès qu'il est libre, avant toute opération
    /// qui l'attendait déjà, et au plus tard juste avant qu'il se ferme. Ce que l'utilisateur vient de décider se fait donc, sans
    /// qu'une longue opération le retienne. L'issue, pour qui veut l'attendre.
    /// </summary>
    public async Task<Outcome<Done>> UseSoonAsync(Action<IVault> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        // Une tâche qui n'a pas commencé : une erreur inattendue y reste, pour qui attend l'issue, et n'atteint pas l'opération qui
        // trouve la promesse sur son chemin.
        var promise = new Task<(IVault? Vault, OperationException? Refused)>(
            () =>
            {
                var vault = _vault;
                try
                {
                    if (vault is not null)
                    {
                        action(vault);
                    }
                    return (vault, null);
                }
                catch (OperationException exception)
                {
                    return (vault, exception);
                }
            },
            CancellationToken.None,
            TaskCreationOptions.RunContinuationsAsynchronously);
        _promised.Enqueue(promise);
        _ = Task.Run(() =>
        {
            lock (_gate)
            {
                KeepPromises();
            }
        });
        return await promise.ConfigureAwait(false) switch
        {
            (null, _) => Outcome.Refused<Done>(NoVaultOpen, isRule: true),
            ({ } vault, { } refused) => Outcome.Refused<Done>(refused.Message, CauseOf(refused, vault), refused.IsRule),
            _ => Outcome.Done(),
        };
    }

    /// <summary>
    /// Fait ce qui a été promis ; à appeler en tenant <see cref="_gate"/>. Une opération qui en appelle une autre ne s'interrompt
    /// pas pour cela.
    /// </summary>
    private void KeepPromises()
    {
        if (_running > 0)
        {
            return;
        }
        _running++;
        try
        {
            while (_promised.TryDequeue(out var promise))
            {
                promise.RunSynchronously(TaskScheduler.Default);
            }
        }
        finally
        {
            _running--;
        }
    }

    /// <summary>
    /// Un dossier introuvable ne dit pas que le coffre l'est : celui d'une fiche a pu être déplacé. Il ne l'est que si son
    /// propre dossier manque aussi. Se lit hors de <see cref="_gate"/>, même sur un coffre fermé entre-temps.
    /// </summary>
    private static RefusalCause CauseOf(OperationException exception, IVault vault) =>
        exception.Cause == RefusalCause.Unreachable && vault.IsReachable ? RefusalCause.Refused : exception.Cause;

    /// <summary>Comme <see cref="Use{T}"/>, pour une opération sans valeur.</summary>
    public Outcome<Done> Use(Action<IVault> action) => Use(vault =>
    {
        action(vault);
        return default(Done);
    });

    /// <summary>Vrai si le coffre ouvert est celui de <paramref name="root"/>.</summary>
    internal bool IsOpen(string root, Func<string, string, bool> sameLocation)
    {
        lock (_gate)
        {
            return _vault is not null && sameLocation(root, _vault.Root);
        }
    }

    /// <summary>Le coffre ouvert est remplacé ; l'ancien n'est fermé qu'une fois le nouveau en place.</summary>
    internal void Replace(IVault vault)
    {
        IVault? previous;
        lock (_gate)
        {
            KeepPromises();
            previous = _vault;
            _vault = vault;
            _root = vault.Root;
        }
        previous?.Dispose();
    }
}
