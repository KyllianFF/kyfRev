using System.Globalization;

namespace KyfRev.Application.Model;

/// <summary>
/// Durées de conservation des sauvegardes : la plus récente de chacun des derniers jours, des dernières semaines et des
/// derniers mois. Par défaut 14 quotidiennes, 8 hebdomadaires, 24 mensuelles.
/// </summary>
public sealed record RotationPolicy(int Days = 14, int Weeks = 8, int Months = 24)
{
    /// <summary>La politique par défaut.</summary>
    public static RotationPolicy Default { get; } = new();

    /// <summary>Les jours proposés.</summary>
    public static IReadOnlyList<int> DayChoices { get; } = [7, 14, 30, 60];

    /// <summary>Les semaines proposées.</summary>
    public static IReadOnlyList<int> WeekChoices { get; } = [4, 8, 12, 26, 52];

    /// <summary>Les mois proposés.</summary>
    public static IReadOnlyList<int> MonthChoices { get; } = [6, 12, 24, 36, 60];

    /// <summary>Le plus grand nombre accepté pour chacune des trois durées.</summary>
    public const int Maximum = 999;

    /// <summary>Chaque durée garde au moins une sauvegarde, et pas plus de <see cref="Maximum"/>.</summary>
    public bool IsValid => Days is >= 1 and <= Maximum && Weeks is >= 1 and <= Maximum && Months is >= 1 and <= Maximum;

    /// <summary>
    /// Sauvegardes à conserver : la plus récente de chacun des derniers jours, des dernières semaines (ISO) et des derniers
    /// mois, et toujours la toute dernière.
    /// </summary>
    public IReadOnlySet<string> ToKeep(IEnumerable<(DateTime Timestamp, string Path)> backups)
    {
        ArgumentNullException.ThrowIfNull(backups);
        var sorted = backups.OrderByDescending(b => b.Timestamp).ThenByDescending(b => b.Path, StringComparer.Ordinal).ToList();
        var kept = new HashSet<string>(StringComparer.Ordinal);
        if (sorted.Count > 0)
        {
            kept.Add(sorted[0].Path);
        }
        void Keep(Func<DateTime, (int, int, int)> key, int count)
        {
            var seen = new HashSet<(int, int, int)>();
            foreach (var (timestamp, path) in sorted)
            {
                if (seen.Count == count && !seen.Contains(key(timestamp)))
                {
                    break;
                }
                if (seen.Add(key(timestamp)))
                {
                    kept.Add(path);
                }
            }
        }
        Keep(t => (t.Year, t.Month, t.Day), Days);
        Keep(t => (ISOWeek.GetYear(t), ISOWeek.GetWeekOfYear(t), 0), Weeks);
        Keep(t => (t.Year, t.Month, 0), Months);
        return kept;
    }
}

/// <summary>Une sauvegarde écrite et vérifiée.</summary>
/// <param name="Path">Fichier <c>.zip</c>.</param>
/// <param name="Timestamp">Heure locale inscrite dans son nom.</param>
/// <param name="FileCount">Fichiers du coffre qu'elle contient.</param>
public sealed record BackupFile(string Path, DateTime Timestamp, int FileCount);

/// <summary>Une sauvegarde du dossier des sauvegardes.</summary>
/// <param name="Name">Nom du fichier (« coffre-2026-10-09T18-30-05.zip »).</param>
/// <param name="Timestamp">Date et heure locales inscrites dans son nom.</param>
/// <param name="Size">Taille en octets.</param>
public sealed record BackupEntry(string Name, DateTime Timestamp, long Size);

/// <summary>Les sauvegardes du coffre ouvert.</summary>
/// <param name="Folder">Dossier des sauvegardes, hors du coffre.</param>
/// <param name="Rotation">La rotation est active.</param>
/// <param name="Backups">De la plus récente à la plus ancienne.</param>
public sealed record BackupList(string Folder, bool Rotation, IReadOnlyList<BackupEntry> Backups)
{
    /// <summary>Ce que la rotation garde : 14 jours, 8 semaines, 24 mois au départ.</summary>
    public RotationPolicy Keep { get; init; } = RotationPolicy.Default;

    /// <summary>Le dossier a été choisi sur cet ordinateur ; sinon, c'est « Sauvegardes », à côté du coffre.</summary>
    public bool IsChosenFolder { get; init; }
}
