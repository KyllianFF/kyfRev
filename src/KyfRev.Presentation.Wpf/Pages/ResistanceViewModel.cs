using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application;
using KyfRev.Application.Model;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Une piste pour rendre un élément plus facile à retenir.</summary>
public enum ResistPathKind
{
    /// <summary>Découper la fiche : chaque partie devient une fiche.</summary>
    Split,

    /// <summary>Ajouter une question, dans Écrire.</summary>
    AddQuestion,

    /// <summary>Ajouter une image, dans Écrire.</summary>
    AddImage,

    /// <summary>Grouper avec l'élément souvent oublié le même jour : ils se suivront en séance (rangée 33E).</summary>
    Group,
}

/// <summary>Une piste d'une ligne : son libellé, ce qu'elle fait, et la ligne à qui elle s'adresse.</summary>
/// <param name="Kind">La piste.</param>
/// <param name="Row">La ligne.</param>
public sealed record ResistPath(ResistPathKind Kind, ResistRow Row)
{
    /// <summary>« Découper la fiche… ».</summary>
    public string Label => Kind switch
    {
        ResistPathKind.Split => ResistanceText.Split,
        ResistPathKind.AddQuestion => ResistanceText.AddQuestion,
        ResistPathKind.Group => ConfusablesText.GroupWithOf(Row.Source.ForgottenWith?.Title ?? string.Empty),
        _ => ResistanceText.AddImage,
    };

    /// <summary>« Chaque partie devient une fiche, qui garde l'étape. ».</summary>
    public string Help => Kind switch
    {
        ResistPathKind.Split => ResistanceText.SplitHelp,
        ResistPathKind.AddQuestion => ResistanceText.AddQuestionHelp,
        ResistPathKind.Group => ConfusablesText.GroupWithHelp,
        _ => ResistanceText.AddImageHelp,
    };
}

/// <summary>Une ligne de « Qui résistent » : ce qu'on sait de l'élément, et des pistes.</summary>
public sealed class ResistRow
{
    /// <summary>Le nombre de pistes montrées en boutons quand la place le permet ; les autres sont dans « ⋯ ».</summary>
    public const int ShownPaths = 3;

    internal ResistRow(ResistingItem source, DateOnly today, bool canGroup = false)
    {
        Source = source;
        var item = source.Item;
        Title = item.Kind == MeasuredKind.Passage ? $"« {item.Title} »" : item.Title;
        var kind = item.Kind switch
        {
            MeasuredKind.Sheet => ResistanceText.Sheet,
            MeasuredKind.Passage => ResistanceText.Passage,
            _ => ResistanceText.Definition,
        };
        var parts = new List<string> { kind };
        if (item.Folder.Length > 0)
        {
            parts.Add(RetentionViewModel.FolderLabel(item.Folder));
        }
        parts.Add(ResistanceText.CountsOf(source.Forgotten, source.Reviews));
        ShortMeta = string.Join(" · ", parts);
        Meta = $"{ShortMeta} · {ResistanceText.LastOf(source.Last.Step ?? string.Empty, DayOf(source.Last.Day, today))}";
        Fact = FactOf(source);
        var paths = new List<ResistPath>();
        if (source.Shape is { CanSplit: true })
        {
            paths.Add(new ResistPath(ResistPathKind.Split, this));
        }
        // Souvent oublié le même jour qu'un autre : ils se confondent peut-être.
        if (canGroup && source.ForgottenWith is not null)
        {
            paths.Add(new ResistPath(ResistPathKind.Group, this));
        }
        paths.Add(new ResistPath(ResistPathKind.AddQuestion, this));
        paths.Add(new ResistPath(ResistPathKind.AddImage, this));
        Paths = paths;
    }

    /// <summary>L'élément et ce qu'en dit l'historique.</summary>
    public ResistingItem Source { get; }

    /// <summary>« Le subjonctif présent », « « la chaîne respiratoire » ».</summary>
    public string Title { get; }

    /// <summary>« Fiche · Espagnol · 5 oublis sur 9 révisions · le dernier à J7, le 24 nov. ».</summary>
    public string Meta { get; }

    /// <summary>« Fiche · Espagnol · 5 oublis sur 9 révisions », à l'étroit.</summary>
    public string ShortMeta { get; }

    /// <summary>Un fait simple : longue, sans commentaire, oubliée avec une autre ; rien sinon.</summary>
    public string? Fact { get; }

    /// <summary>Un fait est à dire.</summary>
    public bool HasFact => Fact is not null;

    /// <summary>Ses pistes, la plus utile en premier.</summary>
    public IReadOnlyList<ResistPath> Paths { get; }

    /// <summary>Les pistes montrées en boutons quand la place le permet.</summary>
    public IReadOnlyList<ResistPath> ShownPathsList => [.. Paths.Take(ShownPaths)];

    /// <summary>La première piste, seule montrée à l'étroit.</summary>
    public ResistPath FirstPath => Paths[0];

    /// <summary>« Ne plus la signaler », ou « Ne plus le signaler » pour un passage.</summary>
    public string DismissLabel => Source.Item.Kind == MeasuredKind.Passage ? ResistanceText.DismissMasculine : ResistanceText.Dismiss;

    /// <summary>Le nom du bouton « ⋯ ».</summary>
    public string MoreName => ResistanceText.MoreOf(Title);

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>« aujourd'hui », « hier », « le 24 nov. ».</summary>
    internal static string DayOf(DateOnly day, DateOnly today) =>
        day == today ? ResistanceText.Today
        : day == today.AddDays(-1) ? ResistanceText.Yesterday
        : ResistanceText.OnDayOf(day.ToString("d MMM", French));

    private static string? FactOf(ResistingItem source)
    {
        var item = source.Item;
        if (source.Shape is { IsLong: true } shape)
        {
            return ResistanceText.LongOf(shape.Parts, shape.Words.ToString("N0", French).Replace(' ', ' '));
        }
        if (source.Shape is { IsList: true } list)
        {
            return ResistanceText.ListOf(list.ListItems);
        }
        if (source.ForgottenWith is { } other)
        {
            return ResistanceText.TogetherOf(item.Kind != MeasuredKind.Passage, source.ForgottenTogether, other.Title);
        }
        return item.Kind == MeasuredKind.Passage && !item.HasComment ? ResistanceText.NoComment : null;
    }
}

/// <summary>Une partie de la fiche à découper, cochée ou non.</summary>
public sealed partial class SplitChoice : ObservableObject
{
    internal SplitChoice(SheetSplitPart part)
    {
        Part = part;
        IsChosen = part.CanMove;
    }

    /// <summary>La partie.</summary>
    public SheetSplitPart Part { get; }

    /// <summary>Elle devient une fiche.</summary>
    [ObservableProperty]
    public partial bool IsChosen { get; set; }

    /// <summary>« Prophase », ou « Début de la fiche ».</summary>
    public string Label => Part.Title.Length > 0 ? Part.Title : ResistanceText.Beginning;

    /// <summary>« 120 mots · reste dans la fiche ».</summary>
    public string Note => ResistanceText.PartNoteOf(Part.Words, Part.Index == 0, Part.IsAnchored);
}

/// <summary>
/// La carte « Qui résistent » (rangée 32B) : les éléments oubliés au moins quelques fois, ce qu'on en sait, et des pistes,
/// à prendre ou non. Rien n'est suspendu ni modifié seul ; « Ne plus la signaler » la retire de la liste, rien d'autre.
/// </summary>
public sealed partial class ResistanceViewModel : ObservableObject
{
    /// <summary>Les lignes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRows), nameof(Count))]
    public partial IReadOnlyList<ResistRow> Rows { get; private set; } = [];

    /// <summary>Le seuil d'oublis en vigueur.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThresholdText), nameof(Intro))]
    public partial int Threshold { get; private set; } = Resistance.DefaultThreshold;

    /// <summary>À l'étroit : une seule piste en bouton, les autres derrière « Autres pistes ».</summary>
    [ObservableProperty]
    public partial bool IsCompact { get; set; }

    /// <summary>Il y a des éléments qui résistent.</summary>
    public bool HasRows => Rows.Count > 0;

    /// <summary>Leur nombre.</summary>
    public int Count => Rows.Count;

    /// <summary>« Signalés après 4 oublis ».</summary>
    public string ThresholdText => ResistanceText.ThresholdOf(Threshold);

    /// <summary>La phrase sous le titre.</summary>
    public string Intro => ResistanceText.IntroOf(Threshold);

    /// <summary>Ouvre une fiche dans Écrire.</summary>
    public Action<string>? WriteSheet { get; set; }

    /// <summary>Les parties d'une fiche, pour la découper ; lu hors du fil de l'interface.</summary>
    public Func<string, Outcome<IReadOnlyList<SheetSplitPart>>>? PlanOf { get; set; }

    /// <summary>Découpe une fiche en faisant une fiche de chacune des parties données.</summary>
    public Func<string, IReadOnlyCollection<int>, Outcome<IReadOnlyList<string>>>? SplitSheet { get; set; }

    /// <summary>La fiche que l'on découpe ; rien quand la fenêtre « Découper la fiche » est fermée.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSplitting), nameof(SplitTitle))]
    public partial ResistRow? SplitRow { get; private set; }

    /// <summary>La fenêtre « Découper la fiche » est ouverte.</summary>
    public bool IsSplitting => SplitRow is not null;

    /// <summary>« Découper « Le subjonctif présent » ».</summary>
    public string SplitTitle => SplitRow is { } row ? ResistanceText.SplitTitleOf(row.Title) : ResistanceText.Split;

    /// <summary>Les parties de la fiche, cochées pour devenir des fiches.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SplitChoice> SplitParts { get; private set; } = [];

    /// <summary>Le découpage est en cours.</summary>
    [ObservableProperty]
    public partial bool IsSplitWorking { get; private set; }

    /// <summary>Ce que le dernier découpage a fait, ou pourquoi il n'a pas pu se faire ; rien sinon.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSplitMessage))]
    public partial string? SplitMessage { get; private set; }

    /// <summary>Un message de découpage est à dire.</summary>
    public bool HasSplitMessage => SplitMessage is not null;

    /// <summary>Retient de ne plus signaler un élément.</summary>
    public Action<string>? Dismissed { get; set; }

    /// <summary>La fenêtre « Notions à ne pas confondre », que la piste « Grouper avec… » ouvre (rangée 33E) ; rien sans elle.</summary>
    public ConfusablesDialogViewModel? Confusables { get; set; }

    /// <summary>L'élément de révision d'un élément mesuré : une définition se révise comme un passage.</summary>
    private static (ItemKind Kind, string Id, string SheetId) ItemOf(MeasuredItem item) =>
        (item.Kind == MeasuredKind.Sheet ? ItemKind.Sheet : ItemKind.Passage, item.Id, item.SheetId);

    /// <summary>Ouvre le réglage, dans Paramètres › Révisions.</summary>
    public Action? OpenSettings { get; set; }

    /// <summary>Relit les mesures, après un découpage.</summary>
    public Func<Task>? Reload { get; set; }

    /// <summary>Montre les éléments qui résistent au seuil <paramref name="threshold"/>.</summary>
    public void Show(IEnumerable<ResistingItem> resisting, int threshold, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(resisting);
        Threshold = threshold;
        Rows = [.. resisting.Select(item => new ResistRow(item, today, Confusables is not null))];
    }

    /// <summary>Oublie la liste, et la fiche que l'on découpait.</summary>
    public void Forget()
    {
        Rows = [];
        SplitRow = null;
        SplitParts = [];
        SplitMessage = null;
    }

    /// <summary>Prend une piste.</summary>
    [RelayCommand]
    private async Task TakeAsync(ResistPath? path)
    {
        if (path is null)
        {
            return;
        }
        var item = path.Row.Source.Item;
        if (path.Kind == ResistPathKind.Group)
        {
            if (Confusables is { } confusables && path.Row.Source.ForgottenWith is { } other)
            {
                await confusables.OpenAsync([ItemOf(item), ItemOf(other)]).ConfigureAwait(true);
            }
            return;
        }
        if (path.Kind != ResistPathKind.Split)
        {
            WriteSheet?.Invoke(item.SheetId);
            return;
        }
        if (PlanOf is not { } planOf)
        {
            return;
        }
        SplitMessage = null;
        var plan = await Task.Run(() => planOf(item.SheetId)).ConfigureAwait(true);
        if (!plan.Succeeded)
        {
            SplitMessage = plan.Error;
            return;
        }
        SplitParts = [.. plan.Value.Select(part => new SplitChoice(part))];
        SplitRow = path.Row;
    }

    /// <summary>
    /// La réponse à « Découper la fiche » : « Découper » fait une fiche de chaque partie cochée, qui garde l'étape, puis relit
    /// la liste ; « Annuler » ne change rien.
    /// </summary>
    [RelayCommand]
    private async Task AnswerSplitAsync(bool confirmed)
    {
        if (SplitRow is not { } row)
        {
            return;
        }
        var chosen = SplitParts.Where(part => part.IsChosen).Select(part => part.Part.Index).ToList();
        if (!confirmed || chosen.Count == 0 || SplitSheet is not { } split)
        {
            SplitRow = null;
            return;
        }
        IsSplitWorking = true;
        try
        {
            var outcome = await Task.Run(() => split(row.Source.Item.SheetId, chosen)).ConfigureAwait(true);
            SplitMessage = outcome.Succeeded ? ResistanceText.SplitDoneOf(outcome.Value.Count, row.Title) : outcome.Error;
            SplitRow = null;
            if (outcome.Succeeded && Reload is { } reload)
            {
                await reload().ConfigureAwait(true);
            }
        }
        finally
        {
            IsSplitWorking = false;
        }
    }

    /// <summary>« Ne plus la signaler » : la ligne part, rien d'autre ne change.</summary>
    [RelayCommand]
    private void Dismiss(ResistRow? row)
    {
        if (row is null)
        {
            return;
        }
        Dismissed?.Invoke(row.Source.Item.Id);
        Rows = [.. Rows.Where(other => !ReferenceEquals(other, row))];
    }

    /// <summary>« Régler ».</summary>
    [RelayCommand]
    private void Settings() => OpenSettings?.Invoke();
}
