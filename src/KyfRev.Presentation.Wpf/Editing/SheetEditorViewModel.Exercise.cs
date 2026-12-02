using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace KyfRev.Presentation.Wpf.Editing;

/// <summary>L'exercice choisi dans le texte mis en forme (rangée 38A) : ses réglages, valeurs conseillées comprises.</summary>
/// <param name="Position">Où il commence dans le texte mis en forme.</param>
/// <param name="Kind">Son type, tel qu'il s'écrit après <c>type=</c> ; vide s'il n'est pas connu.</param>
/// <param name="MaskLow">Le plus petit masque d'un exercice de sous-réseaux.</param>
/// <param name="MaskHigh">Le plus grand.</param>
/// <param name="Network">Le préfixe du réseau à découper (VLSM).</param>
/// <param name="Needs">Le nombre de besoins d'hôtes (VLSM).</param>
/// <param name="Everywhere">Toutes les adresses, et non les seules plages privées.</param>
/// <param name="Bits">Les bits d'un nombre binaire.</param>
/// <param name="Digits">Les chiffres d'un nombre hexadécimal.</param>
/// <param name="Questions">Le nombre de conversions.</param>
/// <param name="Summary">Ses réglages en clair : « masques /24 à /30 · adresses privées ».</param>
public sealed record ExerciseState(int Position, string Kind, int MaskLow, int MaskHigh, int Network, int Needs, bool Everywhere, int Bits, int Digits, int Questions, string Summary);

/// <summary>Une valeur d'un réglage d'exercice, et ce que la liste en montre.</summary>
/// <param name="Value">Sa valeur.</param>
/// <param name="Label">Ce que la liste montre : « /26 », « 3 ».</param>
public sealed record ExerciseChoice(int Value, string Label);

/// <remarks>
/// L'onglet « Exercice » du ruban (rangée 38A), comme l'onglet « Image » : sur l'exercice choisi, son type et ses réglages.
/// Chaque changement réécrit le bloc à sa place, en un pas d'historique ; un réglage remis à sa valeur conseillée s'efface
/// du bloc. À l'étroit, les mêmes réglages s'ouvrent en tiroir par le bas.
/// </remarks>
public sealed partial class SheetEditorViewModel
{
    /// <summary>Les masques d'un exercice de sous-réseaux, de /8 à /30.</summary>
    public static IReadOnlyList<ExerciseChoice> MaskChoices { get; } = Choices(8, 30, "/");

    /// <summary>Le préfixe du réseau à découper (VLSM), de /16 à /28.</summary>
    public static IReadOnlyList<ExerciseChoice> NetworkChoices { get; } = Choices(16, 28, "/");

    /// <summary>Les besoins d'hôtes (VLSM), de 2 à 5.</summary>
    public static IReadOnlyList<ExerciseChoice> NeedsChoices { get; } = Choices(2, 5, string.Empty);

    /// <summary>Les bits d'un nombre binaire, de 4 à 16.</summary>
    public static IReadOnlyList<ExerciseChoice> BitsChoices { get; } = Choices(4, 16, string.Empty);

    /// <summary>Les chiffres d'un nombre hexadécimal, de 1 à 4.</summary>
    public static IReadOnlyList<ExerciseChoice> DigitsChoices { get; } = Choices(1, 4, string.Empty);

    /// <summary>Le nombre de conversions, de 1 à 6.</summary>
    public static IReadOnlyList<ExerciseChoice> QuestionsChoices { get; } = Choices(1, 6, string.Empty);

    private static ExerciseChoice[] Choices(int low, int high, string prefix) =>
        [.. Enumerable.Range(low, high - low + 1).Select(value => new ExerciseChoice(value, prefix + value.ToString(CultureInfo.InvariantCulture)))];

    /// <summary>Un exercice est choisi dans le texte mis en forme : l'onglet Exercice se montre.</summary>
    public bool IsOnExercise => Tools?.Exercise is not null;

    /// <summary>Ni rognage, ni exercice choisi : la barre courte montre ses outils de texte.</summary>
    public bool ShowsTextTools => !IsCropping && !IsOnExercise;

    /// <summary>L'exercice choisi, hors rognage : la barre courte devient la barre « Exercice ».</summary>
    public bool ShowsExerciseTools => IsOnExercise && !IsCropping;

    private string ExerciseKind => Tools?.Exercise?.Kind ?? string.Empty;

    /// <summary>Un exercice de sous-réseaux IPv4.</summary>
    public bool IsSubnetExercise => ExerciseKind == "sous-reseau";

    /// <summary>Un découpage VLSM.</summary>
    public bool IsVlsmExercise => ExerciseKind == "vlsm";

    /// <summary>Des conversions entre binaire et décimal.</summary>
    public bool IsBinaryExercise => ExerciseKind == "binaire";

    /// <summary>Des conversions entre hexadécimal et décimal.</summary>
    public bool IsHexadecimalExercise => ExerciseKind == "hexadecimal";

    /// <summary>Un type que kyfRev ne connaît pas : l'onglet propose d'en choisir un.</summary>
    public bool IsUnknownExercise => IsOnExercise && ExerciseKind.Length == 0;

    /// <summary>Un type connu : sa carte montre un exemple.</summary>
    public bool IsKnownExercise => IsOnExercise && ExerciseKind.Length > 0;

    /// <summary>Le type a des adresses à régler : sous-réseaux et VLSM.</summary>
    public bool HasExerciseAddresses => IsSubnetExercise || IsVlsmExercise;

    /// <summary>Le type a un nombre de conversions : binaire et hexadécimal.</summary>
    public bool HasExerciseQuestions => IsBinaryExercise || IsHexadecimalExercise;

    /// <summary>Les seules plages privées.</summary>
    public bool IsPrivateExercise => Tools?.Exercise is { Everywhere: false };

    /// <summary>Toutes les adresses.</summary>
    public bool IsEverywhereExercise => Tools?.Exercise is { Everywhere: true };

    /// <summary>« masques /24 à /30 · adresses privées ».</summary>
    public string ExerciseSummary => Tools?.Exercise?.Summary ?? string.Empty;

    /// <summary>Le plus petit masque ; le plus grand suit s'il passe dessous.</summary>
    public int ExerciseMaskLow
    {
        get => Tools?.Exercise?.MaskLow ?? 0;
        set => SetExerciseNumber("masques-de", ExerciseMaskLow, value);
    }

    /// <summary>Le plus grand masque ; le plus petit suit s'il passe dessus.</summary>
    public int ExerciseMaskHigh
    {
        get => Tools?.Exercise?.MaskHigh ?? 0;
        set => SetExerciseNumber("masques-a", ExerciseMaskHigh, value);
    }

    /// <summary>Le préfixe du réseau à découper.</summary>
    public int ExerciseNetwork
    {
        get => Tools?.Exercise?.Network ?? 0;
        set => SetExerciseNumber("reseau", ExerciseNetwork, value);
    }

    /// <summary>Le nombre de besoins d'hôtes.</summary>
    public int ExerciseNeeds
    {
        get => Tools?.Exercise?.Needs ?? 0;
        set => SetExerciseNumber("besoins", ExerciseNeeds, value);
    }

    /// <summary>Les bits d'un nombre binaire.</summary>
    public int ExerciseBits
    {
        get => Tools?.Exercise?.Bits ?? 0;
        set => SetExerciseNumber("bits", ExerciseBits, value);
    }

    /// <summary>Les chiffres d'un nombre hexadécimal.</summary>
    public int ExerciseDigits
    {
        get => Tools?.Exercise?.Digits ?? 0;
        set => SetExerciseNumber("chiffres", ExerciseDigits, value);
    }

    /// <summary>Le nombre de conversions.</summary>
    public int ExerciseQuestions
    {
        get => Tools?.Exercise?.Questions ?? 0;
        set => SetExerciseNumber("questions", ExerciseQuestions, value);
    }

    /// <summary>À l'étroit, le tiroir des réglages de l'exercice choisi est ouvert.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsExerciseDrawer))]
    public partial bool IsExerciseDrawerOpen { get; set; }

    /// <summary>Le tiroir se montre : ouvert, sur un exercice encore choisi.</summary>
    public bool ShowsExerciseDrawer => IsExerciseDrawerOpen && IsOnExercise;

    /// <summary>Les réglages de l'exercice choisi sont demandés : Entrée sur sa carte, « Régler », ou le clic droit.</summary>
    public event EventHandler? ExerciseSettingsAsked;

    private void SetExerciseNumber(string change, int current, int value)
    {
        if (IsOnExercise && value > 0 && value != current)
        {
            _surface?.SetExercise(change, value.ToString(CultureInfo.InvariantCulture));
        }
    }

    /// <summary>« Exercice ▾ » de l'onglet Insertion : un exercice neuf de ce type, au curseur, sans réglage écrit.</summary>
    [RelayCommand]
    private void InsertExercise(string type) => _surface?.InsertExercise(type);

    /// <summary>Un réglage de l'exercice choisi : <c>nom=valeur</c> (<c>type=vlsm</c>, <c>adresses=toutes</c>…).</summary>
    [RelayCommand]
    private void SetExercise(string change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var equal = change.IndexOf('=', StringComparison.Ordinal);
        if (IsOnExercise)
        {
            _surface?.SetExercise(equal < 0 ? change : change[..equal], equal < 0 ? null : change[(equal + 1)..]);
        }
    }

    /// <summary>« Un autre exemple » : la carte tire un autre énoncé ; rien ne s'écrit.</summary>
    [RelayCommand]
    private void AnotherExample()
    {
        if (IsOnExercise)
        {
            _surface?.SetExercise("exemple", null);
        }
    }

    /// <summary>Retire l'exercice choisi de la fiche ; Ctrl+Z le rend.</summary>
    [RelayCommand]
    private void DeleteExercise()
    {
        if (IsOnExercise)
        {
            IsExerciseDrawerOpen = false;
            _surface?.SetExercise("supprimer", null);
        }
    }

    /// <summary>Ouvre les réglages de l'exercice choisi : l'onglet Exercice, ou à l'étroit le tiroir.</summary>
    [RelayCommand]
    private void OpenExerciseSettings()
    {
        if (IsOnExercise)
        {
            ExerciseSettingsAsked?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>« Fait » : le tiroir se referme, l'exercice reste choisi.</summary>
    [RelayCommand]
    private void CloseExerciseDrawer()
    {
        IsExerciseDrawerOpen = false;
        _surface?.Focus();
    }

    private void OnExerciseSettingsAsked(object? sender, EventArgs e) => OpenExerciseSettings();
}
