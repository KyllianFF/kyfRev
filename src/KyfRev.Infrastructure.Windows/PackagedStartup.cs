using System.Runtime.InteropServices;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// kyfRev venu du Microsoft Store, lancé à l'ouverture de la session Windows : une tâche que déclare son paquet
/// (<c>windows.startupTask</c>), coupée au départ. La clé « Run » de <see cref="SessionStartup"/> ne servirait à rien : ce
/// qu'un paquet écrit dans le registre reste à lui, et Windows ne le lit pas.
/// </summary>
/// <remarks>
/// Windows garde le dernier mot : une tâche que la personne a coupée dans ses Paramètres (Applications › Démarrage), ou
/// qu'une stratégie impose, ne se change pas d'ici.
/// </remarks>
public sealed class PackagedStartup
{
    /// <summary>Le nom de la tâche dans le manifeste (<c>TaskId</c>).</summary>
    public const string TaskId = "kyfRevSession";

    private readonly Func<IStartupTaskSwitch> _find;
    private readonly Lock _gate = new();

    /// <summary>La tâche du paquet d'où vient ce processus.</summary>
    public PackagedStartup()
        : this(() => WindowsStartupTask.Find(TaskId))
    {
    }

    internal PackagedStartup(Func<IStartupTaskSwitch> find)
    {
        _find = find;
    }

    /// <summary>Windows ne fait pas ce qui est voulu : la raison, pour le journal.</summary>
    public Action<string>? Trouble { get; set; }

    /// <summary>
    /// Demande à Windows de lancer kyfRev avec la session, ou de ne plus le faire. Attend sa réponse : à appeler hors du
    /// fil de l'interface. Une demande à la fois ; <paramref name="wanted"/> est lu à ce moment-là, si bien que de deux
    /// demandes rapprochées, la dernière voulue l'emporte.
    /// </summary>
    /// <returns>Vrai si la tâche est maintenant dans l'état voulu.</returns>
    public bool Apply(Func<bool> wanted)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        lock (_gate)
        {
            try
            {
                var enabled = wanted();
                var state = Switch(_find(), enabled);
                if ((state is StartupState.Enabled or StartupState.EnabledByPolicy) == enabled)
                {
                    return true;
                }
                Trouble?.Invoke(Reason(state));
                return false;
            }
            catch (Exception exception) when (exception is COMException or InvalidCastException or ArgumentException or InvalidOperationException or UnauthorizedAccessException or TimeoutException)
            {
                Trouble?.Invoke(exception.Message);
                return false;
            }
        }
    }

    /// <summary>L'état de la tâche une fois la demande faite ; seul un état que kyfRev peut changer est touché.</summary>
    private static StartupState Switch(IStartupTaskSwitch task, bool enabled)
    {
        var state = task.State;
        if (enabled && state == StartupState.Disabled)
        {
            return task.RequestEnable();
        }
        if (!enabled && state == StartupState.Enabled)
        {
            task.Disable();
            return StartupState.Disabled;
        }
        return state;
    }

    private static string Reason(StartupState state) => state switch
    {
        StartupState.DisabledByUser => "coupé par la personne dans les Paramètres de Windows",
        StartupState.DisabledByPolicy => "coupé par une stratégie",
        StartupState.EnabledByPolicy => "imposé par une stratégie",
        _ => "refusé par Windows",
    };
}

/// <summary>L'état d'une tâche de démarrage (<c>StartupTaskState</c>).</summary>
internal enum StartupState
{
    /// <summary>Coupée ; kyfRev peut l'allumer.</summary>
    Disabled,

    /// <summary>Coupée par la personne, dans les Paramètres de Windows : elle seule peut la rallumer.</summary>
    DisabledByUser,

    /// <summary>Allumée.</summary>
    Enabled,

    /// <summary>Coupée par une stratégie.</summary>
    DisabledByPolicy,

    /// <summary>Allumée par une stratégie.</summary>
    EnabledByPolicy,
}

/// <summary>Une tâche de démarrage que l'on allume ou que l'on coupe.</summary>
internal interface IStartupTaskSwitch
{
    /// <summary>Son état chez Windows.</summary>
    StartupState State { get; }

    /// <summary>Demande à Windows de l'allumer ; rend l'état qu'il lui donne.</summary>
    StartupState RequestEnable();

    /// <summary>La coupe.</summary>
    void Disable();
}
