using System.Globalization;
using KyfRev.Domain.Exercises;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les textes des exercices qui changent à chaque fois (rangée 33D).</summary>
public static class ExerciseText
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>« sous-réseaux IPv4 » : le nom d'un type, dans une phrase.</summary>
    public static string KindOf(ExerciseKind kind) => kind switch
    {
        ExerciseKind.Subnet => "sous-réseaux IPv4",
        ExerciseKind.Vlsm => "découpage VLSM",
        ExerciseKind.Binary => "binaire et décimal",
        _ => "hexadécimal et décimal",
    };

    /// <summary>« Exercice · sous-réseaux IPv4 ».</summary>
    public static string CaptionOf(ExerciseKind kind) => $"Exercice · {KindOf(kind)}";

    /// <summary>En lecture : ce que montre le bloc.</summary>
    public const string Example = "Exemple d'énoncé";

    /// <summary>En lecture : ce que fait le bloc.</summary>
    public const string ExampleNote = "Rien n'est écrit dans la fiche : l'énoncé change à chaque révision.";

    /// <summary>« Essayer ».</summary>
    public const string Try = "Essayer";

    /// <summary>Ce que fait « Essayer ».</summary>
    public const string TryHelp = "S'entraîner sur cet exemple, sans compter pour le calendrier.";

    /// <summary>En révision : la consigne au-dessus des champs.</summary>
    public const string Instruction = "Un énoncé nouveau à chaque révision. Tapez, puis « Corriger » (Entrée).";

    /// <summary>« Corriger ».</summary>
    public const string Correct = "Corriger";

    /// <summary>« Recommencer » : à la place de « Corriger », une fois corrigé.</summary>
    public const string Restart = "Recommencer";

    /// <summary>Ce que fait « Recommencer ».</summary>
    public const string RestartHelp = "Vider les champs et refaire le même énoncé, sans compter pour le calendrier.";

    /// <summary>« La correction ».</summary>
    public const string Correction = "La correction";

    /// <summary>« Un autre énoncé ».</summary>
    public const string Another = "Un autre énoncé";

    /// <summary>Ce que fait « Un autre énoncé ».</summary>
    public const string AnotherNote = "« Un autre énoncé » s'entraîne encore, sans compter pour le calendrier.";

    /// <summary>« juste ».</summary>
    public const string Right = "juste";

    /// <summary>« attendu : 62 ».</summary>
    public static string ExpectedOf(string expected) => $"attendu : {expected}";

    /// <summary>« Adresse du réseau : juste » ou « … : faux, attendu 172.16.45.128 », pour le lecteur d'écran.</summary>
    public static string SpokenOf(string label, bool right, string expected) => right ? $"{label} : juste" : $"{label} : faux, attendu {expected}";

    /// <summary>« 3 réponses sur 4 justes. ».</summary>
    public static string ScoreOf(int right, int total) => right switch
    {
        0 => string.Create(French, $"Aucune réponse juste sur {total}."),
        1 => string.Create(French, $"1 réponse sur {total} juste."),
        _ when right == total => string.Create(French, $"{total} réponses sur {total} justes."),
        _ => string.Create(French, $"{right} réponses sur {total} justes."),
    };

    /// <summary>« 3 sur 4 justes à l'exercice » : ce que la bande résume.</summary>
    public static string SummaryOf(int right, int total) => string.Create(French, $"{right} sur {total} justes à l'exercice");

    /// <summary>Un type inconnu : ce que dit le bloc.</summary>
    public static string UnknownOf(string type) => type.Length == 0
        ? $"Bloc d'exercice sans type : écrivez « type= » suivi de {Types}."
        : $"Type d'exercice « {type} » inconnu : {Types}.";

    /// <summary>Les types livrés.</summary>
    private static string Types => string.Join(", ", ExerciseBlock.TypeNames);
}
