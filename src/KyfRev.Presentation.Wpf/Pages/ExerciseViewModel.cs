using System.Collections.Immutable;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Domain.Exercises;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Un champ d'un exercice : ce qu'on demande, ce qu'on a tapé, et une fois corrigé, ce que ça vaut.</summary>
public sealed partial class ExerciseFieldEntry : ObservableObject
{
    /// <summary>Le champ de l'énoncé.</summary>
    public ExerciseFieldEntry(ExerciseField field, int index)
    {
        ArgumentNullException.ThrowIfNull(field);
        Field = field;
        Index = index;
    }

    /// <summary>Le champ.</summary>
    public ExerciseField Field { get; }

    /// <summary>Son rang, à partir de 0.</summary>
    public int Index { get; }

    /// <summary>« Adresse du réseau ».</summary>
    public string Label => Field.Label;

    /// <summary>Ce qui est tapé.</summary>
    [ObservableProperty]
    public partial string Typed { get; set; } = string.Empty;

    /// <summary>La correction de ce champ ; rien avant « Corriger ».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCorrected), nameof(IsRight), nameof(IsWrong), nameof(ResultText), nameof(Spoken))]
    public partial FieldResult? Result { get; private set; }

    /// <summary>Corrigé.</summary>
    public bool IsCorrected => Result is not null;

    /// <summary>Juste.</summary>
    public bool IsRight => Result?.IsRight == true;

    /// <summary>Faux, ou laissé vide.</summary>
    public bool IsWrong => Result is { IsRight: false };

    /// <summary>« juste », ou « attendu : 62 ».</summary>
    public string ResultText => Result is null ? string.Empty : Result.IsRight ? ExerciseText.Right : ExerciseText.ExpectedOf(Field.Expected);

    /// <summary>Ce que lit le lecteur d'écran du résultat.</summary>
    public string Spoken => Result is null ? Label : ExerciseText.SpokenOf(Label, Result.IsRight, Field.Expected);

    /// <summary>Pose la correction ; rien efface.</summary>
    internal void Show(FieldResult? result) => Result = result;

    partial void OnTypedChanged(string value) => Result = null;
}

/// <summary>Une étape de la correction, numérotée, avec ce qui explique les erreurs qu'elle corrige.</summary>
/// <param name="Number">« 1. ».</param>
/// <param name="Parts">Son texte.</param>
/// <param name="Notes">D'où viennent les erreurs des champs qu'elle explique ; souvent rien.</param>
public sealed record ExerciseStepLine(string Number, ImmutableArray<ExercisePart> Parts, IReadOnlyList<string> Notes)
{
    /// <summary>Ce que lit le lecteur d'écran.</summary>
    public string Spoken => $"{Number} {ExercisePart.Spoken(Parts)} {string.Join(" ", Notes)}".Trim();
}

/// <summary>
/// Un bloc <c>exercice</c> d'une fiche (rangée 33D). En lecture et en écriture, il montre son type et un exemple d'énoncé, et
/// « Essayer » ; en révision, l'énoncé du jour (la graine est le jour et le bloc), un champ par réponse, « Corriger » (Entrée)
/// et la correction pas à pas, puis « Recommencer » (le même énoncé) ou « Un autre énoncé » pour s'entraîner encore. Rien ne s'écrit dans la fiche, et le
/// calendrier reste décidé par Valider et « J'avais oublié » : « 3 sur 4 justes » aide seulement à choisir.
/// </summary>
public sealed partial class ExerciseViewModel : ObservableObject
{
    /// <summary>La variante de l'exemple montré en lecture : jamais l'énoncé de la révision du jour.</summary>
    internal const int ExampleVariant = -1;

    /// <summary>Le bloc lu dans la fiche, son identifiant (la fiche et son rang parmi ses exercices), et le jour.</summary>
    public ExerciseViewModel(ExerciseBlock block, string blockId, DateOnly day)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(blockId);
        Block = block;
        BlockId = blockId;
        Day = day;
        Draw();
    }

    /// <summary>Le bloc.</summary>
    public ExerciseBlock Block { get; }

    /// <summary>Son identifiant : la fiche et son rang parmi ses exercices.</summary>
    public string BlockId { get; }

    /// <summary>Le jour de l'énoncé.</summary>
    public DateOnly Day { get; }

    /// <summary>Une correction de l'énoncé du jour, en révision : « 3 sur 4 justes » pour la bande.</summary>
    public Action<ExerciseCorrection>? Corrected { get; set; }

    /// <summary>Le type est connu : l'exercice se tire.</summary>
    public bool IsKnown => Block.Kind is not null;

    /// <summary>Le type manque ou n'est pas connu.</summary>
    public bool IsUnknown => !IsKnown;

    /// <summary>Ce que dit un bloc au type inconnu.</summary>
    public string UnknownText => ExerciseText.UnknownOf(Block.TypeText);

    /// <summary>« Exercice · sous-réseaux IPv4 ».</summary>
    public string Caption => Block.Kind is { } kind ? ExerciseText.CaptionOf(kind) : ExerciseText.CaptionOf(ExerciseKind.Subnet);

    /// <summary>La fiche est en révision : l'énoncé du jour, ses champs.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsFields), nameof(ShowsExample), nameof(ShowsInstruction), nameof(ShowsCorrection))]
    public partial bool IsRevising { get; set; }

    /// <summary>« Essayer » : l'exemple de la lecture devient un exercice, sans compter.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsFields), nameof(ShowsExample), nameof(ShowsInstruction), nameof(ShowsCorrection))]
    public partial bool IsTrying { get; private set; }

    /// <summary>La variante de l'énoncé : 0 pour celui du jour, plus après « Un autre énoncé », l'exemple sinon.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPractice))]
    public partial int Variant { get; private set; } = ExampleVariant;

    /// <summary>Ce n'est plus l'énoncé du jour : on s'entraîne, sans compter.</summary>
    public bool IsPractice => Variant != 0;

    /// <summary>Les champs se montrent : en révision, ou après « Essayer ».</summary>
    public bool ShowsFields => IsKnown && (IsRevising || IsTrying);

    /// <summary>L'exemple se montre, avec « Essayer » : en lecture.</summary>
    public bool ShowsExample => IsKnown && !ShowsFields;

    /// <summary>La consigne se montre au-dessus de l'énoncé, en révision.</summary>
    public bool ShowsInstruction => IsKnown && IsRevising;

    /// <summary>L'énoncé tiré ; rien pour un type inconnu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Statement), nameof(StatementText))]
    public partial Exercise? Exercise { get; private set; }

    /// <summary>Ce qu'on donne, en morceaux.</summary>
    public ImmutableArray<ExercisePart> Statement => Exercise?.Statement ?? [];

    /// <summary>Ce qu'on donne, en texte.</summary>
    public string StatementText => Exercise?.StatementText ?? string.Empty;

    /// <summary>Les champs de l'énoncé.</summary>
    public ObservableCollection<ExerciseFieldEntry> Fields { get; } = [];

    /// <summary>La correction ; rien avant « Corriger ».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCorrected), nameof(ShowsCorrect), nameof(ShowsCorrection), nameof(Steps), nameof(Score))]
    public partial ExerciseCorrection? Correction { get; private set; }

    /// <summary>Corrigé : la correction, « Recommencer » et « Un autre énoncé » se montrent.</summary>
    public bool IsCorrected => Correction is not null;

    /// <summary>« Corriger » se montre : rien n'est encore corrigé. Après, « Recommencer » prend sa place.</summary>
    public bool ShowsCorrect => !IsCorrected;

    /// <summary>La correction se déplie : corrigé, et les champs sont là.</summary>
    public bool ShowsCorrection => IsCorrected && ShowsFields;

    /// <summary>Les étapes de la correction, numérotées.</summary>
    public IReadOnlyList<ExerciseStepLine> Steps => Correction is { } correction
        ? [.. correction.Steps.Select((parts, index) => new ExerciseStepLine($"{index + 1}.", parts, [.. correction.NotesOf(index)]))]
        : [];

    /// <summary>« 3 réponses sur 4 justes. ».</summary>
    public string Score => Correction is { } correction ? ExerciseText.ScoreOf(correction.Right, correction.Total) : string.Empty;

    /// <summary>La première correction de l'énoncé du jour, pour la bande ; rien avant.</summary>
    public ExerciseCorrection? FirstCorrection { get; private set; }

    /// <summary>« Essayer » : l'exemple devient un exercice, ses champs vides.</summary>
    [RelayCommand]
    private void Try()
    {
        IsTrying = true;
        Draw();
    }

    /// <summary>« Corriger » (Entrée) : chaque champ dit s'il est juste, la correction se déroule.</summary>
    [RelayCommand]
    private void Correct()
    {
        if (Exercise is not { } exercise)
        {
            return;
        }
        var correction = exercise.Correct([.. Fields.Select(entry => entry.Typed)]);
        foreach (var entry in Fields)
        {
            entry.Show(correction.Fields[entry.Index]);
        }
        Correction = correction;
        if (IsRevising && Variant == 0 && FirstCorrection is null)
        {
            FirstCorrection = correction;
            Corrected?.Invoke(correction);
        }
    }

    /// <summary>« Recommencer » : le même énoncé, ses champs vides et sa correction repliée ; il ne compte pas davantage.</summary>
    [RelayCommand]
    private void Restart()
    {
        foreach (var entry in Fields)
        {
            entry.Typed = string.Empty;
            entry.Show(null);
        }
        Correction = null;
    }

    /// <summary>« Un autre énoncé » : la variante suivante, ses champs vides ; il ne compte pas.</summary>
    [RelayCommand]
    private void Another()
    {
        Variant = Variant < 0 ? 1 : Variant + 1;
        Draw();
    }

    partial void OnIsRevisingChanged(bool value)
    {
        // Entrer en révision ou en sortir repart de l'énoncé qui convient : celui du jour, ou l'exemple.
        IsTrying = false;
        FirstCorrection = null;
        Variant = value ? 0 : ExampleVariant;
        Draw();
    }

    private void Draw()
    {
        Exercise = ExerciseDraw.Draw(Block, Day, BlockId, Variant);
        Correction = null;
        Fields.Clear();
        if (Exercise is { } exercise)
        {
            for (var index = 0; index < exercise.Fields.Length; index++)
            {
                Fields.Add(new ExerciseFieldEntry(exercise.Fields[index], index));
            }
        }
    }
}
