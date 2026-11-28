using System.Collections.Immutable;

namespace KyfRev.Application.Model;

/// <summary>
/// Un fichier Markdown pris hors du coffre (rangée 35C), lu tel qu'il est sur le disque : on le lit et on l'écrit à sa place,
/// sans révision, ni passages, ni définitions, qui vivent dans le coffre.
/// </summary>
/// <param name="Path">Son chemin complet.</param>
/// <param name="Title">Son titre : celui de l'en-tête, sinon le nom du fichier.</param>
/// <param name="Body">Son texte, sans l'en-tête YAML.</param>
/// <param name="FirstBodyLine">La ligne du fichier (à partir de 1) où commence ce texte.</param>
/// <param name="Fingerprint">L'empreinte du fichier lu : un enregistrement qui ne la retrouve plus est un conflit.</param>
/// <param name="ModifiedAt">Sa dernière modification sur le disque.</param>
/// <param name="Images">
/// Les images de son dossier qu'il montre, telles qu'elles s'écrivent dans son texte (« img/ospf-zones.png »), sans doublon :
/// celles qu'« Ajouter au coffre… » peut copier avec lui.
/// </param>
public sealed record OutsideFile(
    string Path,
    string Title,
    string Body,
    int FirstBodyLine,
    string Fingerprint,
    DateTimeOffset ModifiedAt,
    ImmutableArray<string> Images)
{
    /// <summary>Le dossier où il est.</summary>
    public string Folder => System.IO.Path.GetDirectoryName(Path) ?? string.Empty;

    /// <summary>Son nom de fichier (« cours-ospf.md »).</summary>
    public string Name => System.IO.Path.GetFileName(Path);
}

/// <summary>Ce qu'« Ajouter au coffre… » a fait d'un fichier d'ailleurs.</summary>
/// <param name="SheetId">La fiche ou la note créée dans le coffre.</param>
/// <param name="Images">Les images copiées avec lui.</param>
public sealed record OutsideFileAdded(string SheetId, int Images);
