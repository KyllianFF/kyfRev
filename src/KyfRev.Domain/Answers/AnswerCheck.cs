using System.Collections.Immutable;

namespace KyfRev.Domain.Answers;

/// <summary>Ce que vaut une réponse tapée, comparée à ce qui était masqué.</summary>
public enum AnswerVerdict
{
    /// <summary>La même chose, à ce qui ne compte pas près (majuscules, accents, espaces, article en tête, point final).</summary>
    Identical,

    /// <summary>Une commande abrégée que la table des abréviations du coffre fait valoir pour la commande entière.</summary>
    Accepted,

    /// <summary>Presque : une lettre en trop, en moins ou changée dans un mot ; une abréviation absente de la table.</summary>
    Almost,

    /// <summary>Autre chose.</summary>
    Different,
}

/// <summary>Comment un morceau de la réponse tapée est marqué, pour que l'écart se voie sans la couleur.</summary>
public enum AnswerMark
{
    /// <summary>Rien à signaler.</summary>
    None,

    /// <summary>En trop : barré et encadré.</summary>
    Extra,

    /// <summary>Ce qui manque à cet endroit : souligné.</summary>
    Missing,
}

/// <summary>Un morceau de la réponse tapée, avec sa marque.</summary>
/// <param name="Text">Le texte du morceau.</param>
/// <param name="Mark">Sa marque.</param>
public readonly record struct AnswerPiece(string Text, AnswerMark Mark);

/// <summary>L'écart d'une seule lettre qui fait un « presque ».</summary>
public enum LetterSlip
{
    /// <summary>Une lettre en trop.</summary>
    Extra,

    /// <summary>Une lettre en moins.</summary>
    Missing,

    /// <summary>Une lettre changée.</summary>
    Changed,
}

/// <summary>La lettre qui fait l'écart.</summary>
/// <param name="Slip">L'écart.</param>
/// <param name="Typed">La lettre tapée en trop ou à la place ; rien pour une lettre en moins.</param>
/// <param name="Expected">La lettre attendue qui manque ou qui a été changée ; rien pour une lettre en trop.</param>
public sealed record LetterGap(LetterSlip Slip, char? Typed, char? Expected);

/// <summary>L'écart d'un mot entier.</summary>
public enum WordSlip
{
    /// <summary>Un mot en trop.</summary>
    Extra,

    /// <summary>Un mot en moins.</summary>
    Missing,

    /// <summary>Un mot à la place d'un autre.</summary>
    Changed,

    /// <summary>Une abréviation que la table du coffre ne connaît pas, mais qui commence bien le mot attendu.</summary>
    NotInTable,
}

/// <summary>Le mot qui fait l'écart.</summary>
/// <param name="Slip">L'écart.</param>
/// <param name="Typed">Le mot tapé ; rien pour un mot en moins.</param>
/// <param name="Expected">Le mot attendu ; rien pour un mot en trop.</param>
public sealed record WordGap(WordSlip Slip, string? Typed, string? Expected);

/// <summary>Une abréviation de la table qui a servi.</summary>
/// <param name="Abbreviated">Ce qui a été tapé.</param>
/// <param name="Full">Ce qu'il vaut.</param>
public readonly record struct UsedAbbreviation(string Abbreviated, string Full);

/// <summary>Le résultat de la comparaison d'une réponse tapée.</summary>
/// <param name="Verdict">Ce qu'elle vaut.</param>
/// <param name="Typed">La réponse telle qu'elle a été tapée (sans ses espaces de bord), en morceaux marqués.</param>
/// <param name="Letter">La lettre qui fait un « presque » ; rien sinon.</param>
/// <param name="Word">Le mot qui fait l'écart, quand un seul mot le fait ; rien sinon.</param>
/// <param name="FoundWords">Les mots attendus retrouvés, dans l'ordre.</param>
/// <param name="ExpectedWords">Les mots attendus.</param>
public sealed record AnswerCheck(AnswerVerdict Verdict, ImmutableArray<AnswerPiece> Typed, LetterGap? Letter, WordGap? Word, int FoundWords, int ExpectedWords)
{
    /// <summary>Les abréviations de la table qui ont servi, dans l'ordre de la réponse.</summary>
    public ImmutableArray<UsedAbbreviation> Used { get; init; } = [];

    /// <summary>Identique, mais tapé autrement : majuscules, accents, espaces, article ou point final.</summary>
    public bool DiffersInForm { get; init; }

    /// <summary>La réponse tapée, entière.</summary>
    public string TypedText => string.Concat(Typed.Where(piece => piece.Mark != AnswerMark.Missing).Select(piece => piece.Text));

    /// <summary>Retrouvé : identique, accepté ou presque. « J'avais oublié » et Valider restent seuls à décider du calendrier.</summary>
    public bool IsFound => Verdict != AnswerVerdict.Different;
}
