using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Domain.Answers;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Un trou du texte, en révision : un passage bien ancré, du gras, ou toute une partie sous son titre.</summary>
/// <param name="Key">Son nom, stable d'un affichage à l'autre.</param>
/// <param name="Start">Son début dans le texte affiché.</param>
/// <param name="End">Sa fin dans le texte affiché.</param>
/// <param name="PassageId">Le passage qu'il cache ; rien pour du gras.</param>
public sealed record TextHole(string Key, int Start, int End, string? PassageId)
{
    /// <summary>Le début du nom d'une partie masquée sous son titre.</summary>
    internal const string SectionPrefix = "partie:";

    /// <summary>Le début du nom d'une ligne de commande à taper.</summary>
    internal const string CommandPrefix = "commande:";

    /// <summary>Le début du nom d'un élément d'une liste à réviser dans l'ordre.</summary>
    internal const string InOrderPrefix = "ordre:";

    /// <summary>Le début du nom d'une zone masquée d'une image.</summary>
    internal const string ZonePrefix = "masque:";

    /// <summary>Le trou est toute une partie de la fiche, sous son titre.</summary>
    public bool IsSection => Key.StartsWith(SectionPrefix, StringComparison.Ordinal);

    /// <summary>Le trou est une ligne de commande, comparée avec la table des abréviations du coffre.</summary>
    public bool IsCommand => Key.StartsWith(CommandPrefix, StringComparison.Ordinal);

    /// <summary>Le début du nom d'un champ caché d'un schéma inséré (rangée 34A).</summary>
    internal const string NetworkPrefix = "reseau:";

    /// <summary>Le trou est une zone d'une image : ce qu'elle cache ne se compare pas, la réponse se montre à côté.</summary>
    public bool IsZone => Key.StartsWith(ZonePrefix, StringComparison.Ordinal);

    /// <summary>Le trou est un champ d'un schéma inséré : il se dévoile et se tape sur le schéma, la comparaison se pose dessous.</summary>
    public bool IsNetwork => Key.StartsWith(NetworkPrefix, StringComparison.Ordinal);

    /// <summary>Ce qui se compare à la réponse tapée : le texte masqué, ou ce qui précède le tiret d'un élément de liste.</summary>
    public string Expected { get; init; } = string.Empty;

    /// <summary>Sa place dans une liste à réviser dans l'ordre ; rien pour un autre trou.</summary>
    public OrderedPlace? Order { get; init; }
}

/// <summary>La place d'un élément dans une liste à réviser dans l'ordre (rangée 33C).</summary>
/// <param name="List">La liste, parmi celles de la fiche, à partir de 0.</param>
/// <param name="Item">L'élément, à partir de 1.</param>
/// <param name="Count">Le nombre d'éléments de la liste.</param>
public readonly record struct OrderedPlace(int List, int Item, int Count);

/// <summary>Une étendue du texte qui se révise à part : une ligne de commande, ou un élément d'une liste dans l'ordre.</summary>
/// <param name="Start">Son début dans le texte affiché.</param>
/// <param name="End">Sa fin.</param>
/// <param name="Order">Sa place dans sa liste ; rien pour une ligne de commande.</param>
public readonly record struct ReviewRange(int Start, int End, OrderedPlace? Order = null);

/// <summary>La réponse tapée dans un trou, et ce qu'elle vaut.</summary>
/// <param name="Key">Le trou.</param>
/// <param name="Typed">Ce qui a été tapé, sans ses espaces de bord.</param>
/// <param name="Expected">Ce qui était masqué.</param>
/// <param name="Check">La comparaison ; rien pour une zone d'image, qui ne se compare pas.</param>
/// <param name="Accepted">« Je l'avais quand même » : l'écart compte comme retrouvé, pour cette fois.</param>
/// <param name="WithHint">Tapée avec l'indice, après « Hésitant » (rangée 39).</param>
public sealed record HoleAnswer(string Key, string Typed, string Expected, AnswerCheck? Check, bool Accepted = false, bool WithHint = false)
{
    /// <summary>Retrouvé : identique, accepté, presque, ou compté par l'utilisateur.</summary>
    public bool IsFound => Accepted || Check?.IsFound == true;
}

/// <summary>
/// Le texte à trous d'une fiche en révision : ses passages et son gras restent masqués jusqu'au clic, pour se les rappeler
/// avant de les relire. Ce qui est affiché le reste quand la fiche se redessine ; chaque révision repart de zéro.
/// </summary>
public sealed partial class TextHoles : ObservableObject
{
    private readonly HashSet<string> _revealed = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HoleAnswer> _answers = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Domain.Reviews.ReviewConfidence> _said = new(StringComparer.Ordinal);
    private ImmutableArray<TextHole> _all = [];

    /// <summary>
    /// Les réponses tapées (rangée 33A), par trou : elles aident à décider, rien n'est noté seul. Elles durent ce que dure la
    /// révision : rien ne s'écrit dans la fiche.
    /// </summary>
    public IReadOnlyDictionary<string, HoleAnswer> Answers => _answers;

    /// <summary>La table des abréviations du coffre, pour les lignes de commande ; vide tant qu'elle n'est pas lue ou s'il n'y en a pas.</summary>
    public CommandAbbreviations Abbreviations { get; set; } = CommandAbbreviations.Empty;

    /// <summary>
    /// Ce qui a été dit avant de voir, pour la révision de la fiche : hésitant dès qu'un trou l'a été, sûr si l'on n'a dit que
    /// sûr ; rien si l'on n'a rien dit.
    /// </summary>
    public Domain.Reviews.ReviewConfidence? Confidence => _said.Count == 0 ? null
        : _said.ContainsValue(Domain.Reviews.ReviewConfidence.Hesitant) ? Domain.Reviews.ReviewConfidence.Hesitant
        : Domain.Reviews.ReviewConfidence.Sure;

    /// <summary>Ce qui a été dit avant de voir un trou ; rien sinon.</summary>
    public Domain.Reviews.ReviewConfidence? SaidOf(string key) => _said.TryGetValue(key, out var said) ? said : null;

    /// <summary>« Sûr » ou « Hésitant » sur un trou encore masqué : c'est dit, et il s'affiche.</summary>
    internal void Say(string key, Domain.Reviews.ReviewConfidence confidence)
    {
        if (!IsActive || _revealed.Contains(key) || !_all.Any(hole => hole.Key == key))
        {
            return;
        }
        _said[key] = confidence;
        _revealed.Add(key);
        Notify();
    }

    /// <summary>« Sûr » ou « Hésitant » au clavier : le premier trou encore masqué s'affiche, et c'est dit.</summary>
    internal TextHole? RevealNext(Domain.Reviews.ReviewConfidence confidence)
    {
        var hidden = Hidden;
        var next = hidden.Count > 0 ? hidden[0] : null;
        if (next is not null)
        {
            Say(next.Key, confidence);
        }
        return next;
    }

    /// <summary>Le coffre a une table des abréviations.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption), nameof(CanCreateTable))]
    public partial bool HasTable { get; set; }

    /// <summary>Un champ est ouvert sur un trou : la barre dit comment répondre.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Caption), nameof(HasCaption))]
    public partial bool IsTyping { get; set; }

    /// <summary>La fiche a des lignes de commande à taper.</summary>
    public bool HasCommands => IsActive && _all.Any(hole => hole.IsCommand);

    /// <summary>La fiche a une liste à réviser dans l'ordre.</summary>
    public bool HasInOrder => IsActive && _all.Any(hole => hole.Order is not null);

    /// <summary>On peut demander la table des abréviations : la fiche a des commandes, le coffre n'a pas de table.</summary>
    public bool CanCreateTable => HasCommands && !HasTable;

    /// <summary>Ce que dit la barre sous le compte : comment répondre, ou comment la fiche se révise ; rien d'autre.</summary>
    public string? Caption => !IsActive ? null
        : IsTyping ? AnswerText.TypingHint
        : HasCommands ? (HasTable ? AnswerText.CommandsCaption : AnswerText.CommandsWithoutTable)
        : HasInOrder ? AnswerText.InOrderCaption
        : CanRevealAll ? ConfidenceText.SheetCaption
        : null;

    /// <summary>La barre a quelque chose à dire sous le compte.</summary>
    public bool HasCaption => Caption is not null;

    /// <summary>
    /// « 1 identique, 1 presque, 1 différent », et « 3 sur 4 justes à l'exercice » une fois l'énoncé du jour corrigé
    /// (rangée 33D) ; rien sans réponse tapée.
    /// </summary>
    public string? AnswersSummary
    {
        get
        {
            var typed = AnswerText.Summary(_answers.Values);
            if (_exercises.Count == 0)
            {
                return typed;
            }
            var exercise = ExerciseText.SummaryOf(_exercises.Values.Sum(score => score.Right), _exercises.Values.Sum(score => score.Total));
            return typed is null ? exercise : $"{typed} · {exercise}";
        }
    }

    private readonly Dictionary<string, (int Right, int Total)> _exercises = new(StringComparer.Ordinal);

    /// <summary>L'énoncé du jour d'un exercice est corrigé : la bande le résume avec les réponses tapées.</summary>
    internal void SetExercise(string blockId, int right, int total)
    {
        if (IsActive)
        {
            _exercises[blockId] = (right, total);
            Notify();
        }
    }

    /// <summary>Compare une réponse tapée à ce que cache le trou : une commande avec la table, le reste mot à mot ; rien pour une zone d'image.</summary>
    public AnswerCheck? Compare(TextHole hole, string typed)
    {
        ArgumentNullException.ThrowIfNull(hole);
        ArgumentNullException.ThrowIfNull(typed);
        return hole.IsZone ? null
            : hole.IsCommand ? CommandComparison.Compare(hole.Expected, typed, Abbreviations)
            : AnswerComparison.Compare(hole.Expected, typed);
    }

    /// <summary>Répond dans un trou : la réponse est comparée, et le trou s'affiche. Rien de tapé : il s'affiche, comme avant.</summary>
    internal HoleAnswer? Answer(TextHole hole, string typed, bool withHint = false)
    {
        ArgumentNullException.ThrowIfNull(hole);
        var shown = typed.Trim();
        HoleAnswer? answer = null;
        if (withHint)
        {
            // Tapée avec l'indice : c'est « hésitant », quoi qu'il arrive ; l'indice aide à retrouver, il ne change pas ce qui est dit.
            _said[hole.Key] = Domain.Reviews.ReviewConfidence.Hesitant;
        }
        if (shown.Length > 0)
        {
            answer = new HoleAnswer(hole.Key, shown, hole.Expected, Compare(hole, shown), WithHint: withHint);
            _answers[hole.Key] = answer;
        }
        _revealed.Add(hole.Key);
        Notify();
        return answer;
    }

    /// <summary>« Je l'avais quand même » : l'écart d'une réponse compte comme retrouvé, pour cette révision seulement.</summary>
    internal void Accept(string key)
    {
        if (_answers.TryGetValue(key, out var answer) && !answer.IsFound)
        {
            _answers[key] = answer with { Accepted = true };
            Notify();
        }
    }

    /// <summary>Les trous existent ; ils changent ou sont affichés.</summary>
    public event EventHandler? Changed;

    /// <summary>Le texte est à trous.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasHoles))]
    public partial bool IsActive { get; set; }

    /// <summary>Tous les trous du texte, dans l'ordre.</summary>
    public IReadOnlyList<TextHole> All => _all;

    /// <summary>Le texte a des trous, à montrer.</summary>
    public bool HasHoles => IsActive && !_all.IsEmpty;

    /// <summary>Les trous encore masqués, dans l'ordre.</summary>
    public IReadOnlyList<TextHole> Hidden => IsActive ? [.. _all.Where(hole => !_revealed.Contains(hole.Key))] : [];

    /// <summary>Le nombre de trous déjà affichés.</summary>
    public int RevealedCount => _all.Count(hole => _revealed.Contains(hole.Key));

    /// <summary>Les trous sont les parties de la fiche : elle n'a ni gras ni passage.</summary>
    public bool IsBySection => _all.Any(hole => hole.IsSection);

    /// <summary>Où l'on en est.</summary>
    public string Summary => IsSecondPass ? SummaryBefore + SummaryCount + SummaryAfter
        : IsBySection ? ReadingText.SectionsSummary(RevealedCount, _all.Length) : ReadingText.HolesSummary(RevealedCount, _all.Length);

    private (string Before, string After) SummaryAround
    {
        get
        {
            // Tant que la fiche se construit, le total change à chaque morceau : « … » tient sa place (rangée 41B).
            var total = IsCounting ? PageSetupViewModel.Counting : _all.Length.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var around = IsBySection ? ReadingText.SectionsSummaryAround(total) : ReadingText.HolesSummaryAround(total);
            return IsSecondPass ? (RelearnText.HolesAgain, around.After) : around;
        }
    }

    /// <summary>Le nombre de trous change encore : la fiche n'a pas fini de se construire.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SummaryBefore), nameof(SummaryAfter))]
    public partial bool IsCounting { get; set; }

    /// <summary>Le second passage d'un oubli, en fin de séance (rangée 32C) : la barre dit que tout est de nouveau masqué.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary), nameof(SummaryBefore), nameof(IsFirstPass))]
    public partial bool IsSecondPass { get; set; }

    /// <summary>Ce n'est pas le second passage : le compte roule seul, au milieu de sa phrase.</summary>
    public bool IsFirstPass => !IsSecondPass;

    /// <summary>Le début de <see cref="Summary"/>, jusqu'au compte.</summary>
    public string SummaryBefore => SummaryAround.Before;

    /// <summary>Le compte de ce qui est déjà affiché : la seule partie de <see cref="Summary"/> qui change quand on affiche un trou.</summary>
    public string SummaryCount => RevealedCount.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>La fin de <see cref="Summary"/>, après le compte.</summary>
    public string SummaryAfter => SummaryAround.After;

    /// <summary>Il reste quelque chose à afficher.</summary>
    public bool CanRevealAll => RevealedCount < _all.Length;

    /// <summary>Quelque chose est déjà affiché.</summary>
    public bool CanHideAll => RevealedCount > 0;

    /// <summary>
    /// Les trous d'un texte. Un passage est un trou, même coupé en morceaux ; le gras qui est dans un passage disparaît avec lui.
    /// Un passage dont la position est incertaine n'en est pas un.
    /// </summary>
    /// <param name="highlights">Les surlignages du texte.</param>
    /// <param name="bold">Les étendues de texte en gras.</param>
    public static ImmutableArray<TextHole> Compute(IReadOnlyList<Highlight> highlights, IReadOnlyList<(int Start, int End)> bold) =>
        Compute(highlights, bold, []);

    /// <summary>
    /// Les trous du texte, avec les cases des colonnes de tableau cachées en révision. Une case qu'un passage couvre n'en
    /// fait pas un de plus, et le gras d'une case cachée non plus.
    /// </summary>
    /// <param name="highlights">Les surlignages du texte.</param>
    /// <param name="bold">Les étendues de texte en gras.</param>
    /// <param name="cells">Les cases cachées en révision.</param>
    public static ImmutableArray<TextHole> Compute(IReadOnlyList<Highlight> highlights, IReadOnlyList<(int Start, int End)> bold, IReadOnlyList<(int Start, int End)> cells) =>
        Compute(highlights, bold, cells, []);

    /// <summary>
    /// Les trous du texte, avec les cases cachées, les lignes des blocs de commandes et les éléments des listes à réviser dans
    /// l'ordre. Une étendue qu'un passage couvre n'en fait pas un de plus ; le gras qu'elle contient non plus.
    /// </summary>
    /// <param name="highlights">Les surlignages du texte.</param>
    /// <param name="bold">Les étendues de texte en gras.</param>
    /// <param name="cells">Les cases cachées en révision.</param>
    /// <param name="ranges">Les lignes de commande et les éléments des listes dans l'ordre.</param>
    public static ImmutableArray<TextHole> Compute(IReadOnlyList<Highlight> highlights, IReadOnlyList<(int Start, int End)> bold, IReadOnlyList<(int Start, int End)> cells, IReadOnlyList<ReviewRange> ranges)
    {
        ArgumentNullException.ThrowIfNull(highlights);
        ArgumentNullException.ThrowIfNull(bold);
        ArgumentNullException.ThrowIfNull(cells);
        ArgumentNullException.ThrowIfNull(ranges);
        var passages = highlights.Where(highlight => !highlight.IsCandidate).ToList();
        var holes = passages.Select(highlight => new TextHole($"passage:{highlight.Id}", highlight.Start, highlight.End, highlight.Id)).ToList();
        var shown = new List<(int Start, int End)>();
        var cell = 0;
        foreach (var (start, end) in cells)
        {
            if (!passages.Exists(passage => passage.Start < end && start < passage.End))
            {
                holes.Add(new TextHole(string.Create(CultureInfo.InvariantCulture, $"case:{cell}"), start, end, null));
                shown.Add((start, end));
            }
            cell++;
        }
        var command = 0;
        foreach (var range in ranges)
        {
            if (!passages.Exists(passage => passage.Start < range.End && range.Start < passage.End))
            {
                var key = range.Order is { } order
                    ? string.Create(CultureInfo.InvariantCulture, $"{TextHole.InOrderPrefix}{order.List}:{order.Item}")
                    : string.Create(CultureInfo.InvariantCulture, $"{TextHole.CommandPrefix}{command}");
                holes.Add(new TextHole(key, range.Start, range.End, null) { Order = range.Order });
                shown.Add((range.Start, range.End));
            }
            command += range.Order is null ? 1 : 0;
        }
        var rank = 0;
        foreach (var (start, end) in bold)
        {
            if (!passages.Exists(passage => passage.Start <= start && end <= passage.End) && !shown.Exists(hidden => hidden.Start <= start && end <= hidden.End))
            {
                holes.Add(new TextHole(string.Create(CultureInfo.InvariantCulture, $"gras:{rank}"), start, end, null));
            }
            rank++;
        }
        return [.. holes.OrderBy(hole => hole.Start)];
    }

    /// <summary>
    /// Les parties d'une fiche sans gras ni passage : le texte entre un titre et le suivant, à se rappeler avant de le relire.
    /// Les titres restent lisibles, ce sont les indices ; ce qui précède le premier titre aussi. Une fiche sans titre n'a pas
    /// de partie : elle se relit.
    /// </summary>
    /// <param name="headings">L'étendue de chaque titre dans le texte affiché, dans l'ordre.</param>
    /// <param name="textLength">La longueur du texte affiché.</param>
    public static ImmutableArray<TextHole> Sections(IReadOnlyList<(int Start, int End)> headings, int textLength)
    {
        ArgumentNullException.ThrowIfNull(headings);
        var sections = ImmutableArray.CreateBuilder<TextHole>();
        for (var rank = 0; rank < headings.Count; rank++)
        {
            var start = headings[rank].End;
            var end = rank + 1 < headings.Count ? headings[rank + 1].Start : textLength;
            // Deux titres qui se suivent ne sont séparés que par un saut de ligne : il n'y a rien à se rappeler.
            if (end - start > 1)
            {
                sections.Add(new TextHole(string.Create(CultureInfo.InvariantCulture, $"{TextHole.SectionPrefix}{rank}"), start, end, null));
            }
        }
        return sections.ToImmutable();
    }

    /// <summary>Les passages encore masqués : le volet des passages les tait aussi.</summary>
    public bool Masks(string passageId) =>
        Hidden.Any(hole => hole.PassageId == passageId);

    /// <summary>Change les trous du texte ; ce qui était affiché le reste.</summary>
    internal void Set(ImmutableArray<TextHole> holes)
    {
        _all = holes;
        Notify();
    }

    /// <summary>Affiche un trou.</summary>
    internal void Reveal(string key)
    {
        if (_revealed.Add(key))
        {
            Notify();
        }
    }

    /// <summary>Affiche plusieurs trous d'un coup (« Tout dévoiler » d'un schéma) : un seul changement.</summary>
    internal void Reveal(IEnumerable<string> keys)
    {
        var added = false;
        foreach (var key in keys)
        {
            added |= _revealed.Add(key);
        }
        if (added)
        {
            Notify();
        }
    }

    /// <summary>Affiche les trous d'un passage, s'il en a de masqués.</summary>
    internal void RevealPassage(string passageId)
    {
        var added = false;
        foreach (var hole in _all.Where(hole => hole.PassageId == passageId))
        {
            added |= _revealed.Add(hole.Key);
        }
        if (added)
        {
            Notify();
        }
    }

    /// <summary>Affiche le premier trou encore masqué, et le rend.</summary>
    internal TextHole? RevealNext()
    {
        var hidden = Hidden;
        var next = hidden.Count > 0 ? hidden[0] : null;
        if (next is not null)
        {
            Reveal(next.Key);
        }
        return next;
    }

    /// <summary>Tout est de nouveau masqué : une nouvelle révision.</summary>
    internal void Restart()
    {
        _revealed.Clear();
        _answers.Clear();
        _said.Clear();
        Notify();
    }

    /// <summary>Affiche tous les trous.</summary>
    [RelayCommand]
    private void RevealAll()
    {
        _revealed.UnionWith(_all.Select(hole => hole.Key));
        Notify();
    }

    /// <summary>Masque de nouveau tous les trous.</summary>
    [RelayCommand]
    private void HideAll() => Restart();

    partial void OnIsActiveChanged(bool value)
    {
        _revealed.Clear();
        _answers.Clear();
        _said.Clear();
        _exercises.Clear();
        IsTyping = false;
        Notify();
    }

    private void Notify()
    {
        OnPropertyChanged(nameof(HasHoles));
        OnPropertyChanged(nameof(IsBySection));
        OnPropertyChanged(nameof(AnswersSummary));
        OnPropertyChanged(nameof(HasCommands));
        OnPropertyChanged(nameof(HasInOrder));
        OnPropertyChanged(nameof(CanCreateTable));
        OnPropertyChanged(nameof(Caption));
        OnPropertyChanged(nameof(HasCaption));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(SummaryBefore));
        OnPropertyChanged(nameof(SummaryCount));
        OnPropertyChanged(nameof(SummaryAfter));
        OnPropertyChanged(nameof(CanRevealAll));
        OnPropertyChanged(nameof(CanHideAll));
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
