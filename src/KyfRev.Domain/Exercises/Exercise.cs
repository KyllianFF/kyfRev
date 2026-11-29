using System.Collections.Immutable;

namespace KyfRev.Domain.Exercises;

/// <summary>Comment un morceau de texte d'un exercice se montre.</summary>
public enum ExerciseStyle
{
    /// <summary>Texte ordinaire.</summary>
    Plain,

    /// <summary>Une valeur à lire : une adresse, un nombre ; en gras.</summary>
    Value,

    /// <summary>Un exposant (le 6 de 2⁶).</summary>
    Superscript,
}

/// <summary>Un morceau de texte d'un exercice.</summary>
/// <param name="Text">Le texte.</param>
/// <param name="Style">Comment il se montre.</param>
public readonly record struct ExercisePart(string Text, ExerciseStyle Style = ExerciseStyle.Plain)
{
    /// <summary>Le texte lu d'une suite de morceaux : un exposant se dit « puissance ».</summary>
    public static string Spoken(IEnumerable<ExercisePart> parts) =>
        string.Concat((parts ?? throw new ArgumentNullException(nameof(parts))).Select(part => part.Style == ExerciseStyle.Superscript ? $" puissance {part.Text} " : part.Text));

    /// <summary>Le texte d'une suite de morceaux, un exposant écrit « ^(…) ».</summary>
    public static string Flat(IEnumerable<ExercisePart> parts) =>
        string.Concat((parts ?? throw new ArgumentNullException(nameof(parts))).Select(part => part.Style == ExerciseStyle.Superscript ? $"^({part.Text})" : part.Text));
}

/// <summary>Ce que l'on tape dans un champ, pour le comparer.</summary>
public enum AnswerFormat
{
    /// <summary>Une adresse IPv4 : quatre nombres de 0 à 255.</summary>
    Address,

    /// <summary>Un nombre entier, en décimal.</summary>
    Number,

    /// <summary>Un réseau : une adresse IPv4 et un préfixe, « 192.168.10.0/26 ».</summary>
    Network,

    /// <summary>Un nombre en binaire ; les 0 de tête, les espaces et « 0b » ne comptent pas.</summary>
    Binary,

    /// <summary>Un nombre en hexadécimal ; la casse, « 0x » et « h » ne comptent pas.</summary>
    Hexadecimal,
}

/// <summary>Un champ de l'exercice : ce qu'on demande, et la bonne réponse.</summary>
/// <param name="Label">« Adresse du réseau ».</param>
/// <param name="Expected">La réponse attendue, telle qu'elle se montre (« 172.16.45.128 »).</param>
/// <param name="Format">Comment la réponse tapée se compare.</param>
/// <param name="Step">L'étape de la correction qui l'explique : c'est là que se dit d'où vient une erreur.</param>
public sealed record ExerciseField(string Label, string Expected, AnswerFormat Format, int Step)
{
    /// <summary>La réponse tapée est juste : elle vaut la même chose que la réponse attendue.</summary>
    public bool Accepts(string? typed) => ExerciseAnswers.Same(Format, Expected, typed);
}

/// <summary>Un champ corrigé.</summary>
/// <param name="Field">Le champ.</param>
/// <param name="Typed">Ce qui a été tapé, sans ses espaces de bord.</param>
/// <param name="IsRight">La réponse est juste.</param>
/// <param name="Note">D'où vient l'erreur, quand on sait le dire ; rien sinon.</param>
public sealed record FieldResult(ExerciseField Field, string Typed, bool IsRight, string? Note)
{
    /// <summary>Rien n'a été tapé.</summary>
    public bool IsEmpty => Typed.Length == 0;
}

/// <summary>La correction : chaque champ, et les étapes du calcul.</summary>
/// <param name="Fields">Les champs corrigés, dans l'ordre.</param>
/// <param name="Steps">Les étapes du calcul, dans l'ordre.</param>
public sealed record ExerciseCorrection(ImmutableArray<FieldResult> Fields, ImmutableArray<ImmutableArray<ExercisePart>> Steps)
{
    /// <summary>Les réponses justes.</summary>
    public int Right => Fields.Count(result => result.IsRight);

    /// <summary>Les champs.</summary>
    public int Total => Fields.Length;

    /// <summary>Les notes d'une étape : d'où viennent les erreurs des champs qu'elle explique.</summary>
    public IEnumerable<string> NotesOf(int step) => Fields.Where(field => field.Field.Step == step && field.Note is not null).Select(field => field.Note!);
}

/// <summary>
/// Un énoncé tiré d'un bloc <c>exercice</c> : ce qu'on donne, les champs à remplir, et la correction pas à pas. Tout se
/// calcule sur l'ordinateur ; rien ne s'écrit dans la fiche.
/// </summary>
public sealed class Exercise
{
    private readonly Func<int, string, string?> _diagnose;

    /// <summary>Un énoncé.</summary>
    /// <param name="kind">Son type.</param>
    /// <param name="statement">Ce qu'on donne.</param>
    /// <param name="fields">Ce qu'on demande.</param>
    /// <param name="steps">La correction, étape par étape.</param>
    /// <param name="diagnose">D'où vient l'erreur d'une réponse fausse à un champ ; rien quand on ne sait pas le dire.</param>
    internal Exercise(ExerciseKind kind, ImmutableArray<ExercisePart> statement, ImmutableArray<ExerciseField> fields, ImmutableArray<ImmutableArray<ExercisePart>> steps, Func<int, string, string?> diagnose)
    {
        Kind = kind;
        Statement = statement;
        Fields = fields;
        Steps = steps;
        _diagnose = diagnose;
    }

    /// <summary>Son type.</summary>
    public ExerciseKind Kind { get; }

    /// <summary>Ce qu'on donne : « Un poste a l'adresse 172.16.45.130/26. ».</summary>
    public ImmutableArray<ExercisePart> Statement { get; }

    /// <summary>Ce qu'on demande, un champ chacun.</summary>
    public ImmutableArray<ExerciseField> Fields { get; }

    /// <summary>Les étapes de la correction.</summary>
    public ImmutableArray<ImmutableArray<ExercisePart>> Steps { get; }

    /// <summary>L'énoncé en texte : « Un poste a l'adresse 172.16.45.130/26. ».</summary>
    public string StatementText => ExercisePart.Flat(Statement);

    /// <summary>Corrige les réponses tapées, une par champ dans l'ordre ; un champ sans réponse est faux, sans note.</summary>
    public ExerciseCorrection Correct(IReadOnlyList<string?> typed)
    {
        ArgumentNullException.ThrowIfNull(typed);
        var results = ImmutableArray.CreateBuilder<FieldResult>(Fields.Length);
        for (var index = 0; index < Fields.Length; index++)
        {
            var field = Fields[index];
            var answer = (index < typed.Count ? typed[index] : null)?.Trim() ?? string.Empty;
            var right = answer.Length > 0 && field.Accepts(answer);
            var note = right || answer.Length == 0 ? null : _diagnose(index, answer);
            results.Add(new FieldResult(field, answer, right, note));
        }
        return new ExerciseCorrection(results.MoveToImmutable(), Steps);
    }
}
