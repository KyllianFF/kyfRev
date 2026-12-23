namespace KyfRev.Application.Model;

/// <summary>Issue d'un enregistrement du corps d'une fiche : <see cref="SheetSaved"/> ou <see cref="SaveConflict"/>.</summary>
public abstract record SaveResult
{
    private protected SaveResult()
    {
    }
}

/// <summary>Enregistré.</summary>
/// <param name="Fingerprint">Empreinte du nouveau contenu.</param>
public sealed record SheetSaved(string Fingerprint) : SaveResult;

/// <summary>Refusé : la fiche a changé sur le disque depuis sa lecture. Rien n'a été écrit.</summary>
/// <param name="DiskFingerprint">Empreinte du contenu actuel.</param>
/// <param name="DiskBody">Corps actuel, pour comparer.</param>
public sealed record SaveConflict(string DiskFingerprint, string DiskBody) : SaveResult;

/// <summary>Le texte d'une fiche gardé à part dans le coffre, faute d'avoir pu être enregistré.</summary>
/// <param name="SheetId">Sa fiche.</param>
/// <param name="Title">Le titre de la fiche.</param>
/// <param name="Body">Le corps gardé.</param>
/// <param name="Fingerprint">L'empreinte de la fiche dont ce texte est parti.</param>
/// <param name="At">Quand il a été gardé.</param>
/// <param name="SheetChanged">La fiche a changé depuis : l'utilisateur choisit la version à garder.</param>
public sealed record KeptText(string SheetId, string Title, string Body, string Fingerprint, DateTimeOffset At, bool SheetChanged)
{
    /// <summary>La fiche seulement, par son identifiant : écrit par mégarde dans le journal, il n'y mettrait ni son texte ni son titre.</summary>
    public override string ToString() => SheetId;
}

/// <summary>Ce que sont devenus, à l'ouverture du coffre, les textes gardés à part.</summary>
/// <param name="Saved">Les titres des fiches dont le texte est maintenant enregistré.</param>
/// <param name="ToChoose">Les textes qui restent gardés : la fiche a changé depuis, ou ne s'écrit toujours pas.</param>
public sealed record KeptReturn(IReadOnlyList<string> Saved, IReadOnlyList<KeptText> ToChoose)
{
    /// <summary>Combien, sans aucun titre.</summary>
    public override string ToString() => $"{Saved.Count}, {ToChoose.Count}";
}

/// <summary>Version antérieure d'une fiche, dans <c>.suivi/versions/&lt;id&gt;/</c>.</summary>
public sealed record SheetVersion(string Name, DateTimeOffset SavedAt, long Size);
