namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Ce que kyfRev range en partant, étape par étape (le coffre, l'icône de la barre d'état, les notifications, le reste) : l'erreur
/// d'une étape, consignée par son seul type, jamais son message, n'empêche pas les suivantes. À la fin de la session de Windows,
/// le processus peut s'arrêter à tout moment : chaque étape compte.
/// </summary>
public static class LeavingTidy
{
    /// <summary>Range chaque étape, dans l'ordre ; une erreur est rapportée par <paramref name="report"/> (l'étape, le type).</summary>
    public static void Run(IEnumerable<(string Step, Action Tidy)> steps, Action<string, string>? report)
    {
        ArgumentNullException.ThrowIfNull(steps);
        foreach (var (step, tidy) in steps)
        {
            // L'étape tourne ici même, dans une tâche qui garde son erreur au lieu de la laisser filer.
            var running = new Task(tidy);
            running.RunSynchronously();
            if (running.Exception?.InnerException is { } failure)
            {
                report?.Invoke(step, failure.GetType().FullName ?? failure.GetType().Name);
            }
        }
    }
}
