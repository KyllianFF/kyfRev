namespace KyfRev.Application.Model;

/// <summary>
/// Ce que la synchronisation (un autre poste) vient d'apporter dans le coffre ouvert, une fois relu : les fiches dont le
/// texte a changé sur le disque, et celles dont le suivi relu a changé ici.
/// </summary>
/// <param name="Sheets">Les fiches dont le fichier a changé sur le disque, par identifiant : la vue qui en montre une la relit.</param>
/// <param name="Tracking">Les fiches dont le suivi a été relu, par identifiant.</param>
/// <param name="Everything">
/// Trop de changements à la fois pour les nommer (le système l'a dit) : tout ce qui est montré se relit.
/// </param>
public sealed record DiskChanges(IReadOnlyList<string> Sheets, IReadOnlyList<string> Tracking, bool Everything = false)
{
    /// <summary>
    /// Les fiches dont le suivi, révisé sur les deux postes sans qu'ils se voient, a été réuni sans perte (rangée 37A) ; elles
    /// sont aussi dans <see cref="Tracking"/>.
    /// </summary>
    public IReadOnlyList<string> Merged { get; init; } = [];

    /// <summary>Rien n'a changé.</summary>
    public static DiskChanges None { get; } = new([], []);

    /// <summary>Rien à relire.</summary>
    public bool IsEmpty => !Everything && Sheets.Count == 0 && Tracking.Count == 0;

    /// <summary>Le texte de la fiche <paramref name="id"/> a changé sur le disque.</summary>
    public bool ChangesText(string id) => Everything || Sheets.Contains(id, StringComparer.Ordinal);

    /// <summary>La fiche <paramref name="id"/> a changé : son texte ou son suivi.</summary>
    public bool Concerns(string id) => ChangesText(id) || Tracking.Contains(id, StringComparer.Ordinal);
}
