using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Un dossier ou une étiquette au choix.</summary>
/// <param name="Value">Le dossier relatif à <c>fiches/</c>, ou l'étiquette.</param>
/// <param name="Label">« Sciences › Biologie », « Sans dossier », ou l'étiquette.</param>
public sealed record RetentionChoice(string Value, string Label)
{
    /// <inheritdoc/>
    public override string ToString() => Label;
}

/// <summary>Une ligne du tableau « Ce qui reste à chaque étape ».</summary>
/// <param name="Row">Son rang dans le tableau, à partir de 0.</param>
/// <param name="Step">« J14 », ou « Rappels ».</param>
/// <param name="Validated">« 59 % », ou « — ».</param>
/// <param name="Forgotten">« 41 % », ou « — ».</param>
/// <param name="Reviews">« 32 ».</param>
/// <param name="IsEnough">Assez de révisions pour un chiffre.</param>
/// <param name="IsFragile">L'étape la plus fragile.</param>
/// <param name="ValidatedShare">La part retrouvée, de 0 à 1.</param>
public sealed record RetentionLine(int Row, string Step, string Validated, string Forgotten, string Reviews, bool IsEnough, bool IsFragile, double ValidatedShare)
{
    /// <summary>Pas de chiffre : trop peu de révisions.</summary>
    public bool IsTooFew => !IsEnough;

    /// <summary>La barre retrouvée, en étoiles.</summary>
    public GridLength ValidatedWidth => new(ValidatedShare, GridUnitType.Star);

    /// <summary>La barre oubliée, en étoiles.</summary>
    public GridLength ForgottenWidth => new(1 - ValidatedShare, GridUnitType.Star);

    /// <summary>Ce que dit la case de la répartition : la barre est décorative, sauf quand il n'y a pas de chiffre.</summary>
    public string Share => IsEnough ? $"{Validated} validées, {Forgotten} oubliées" : MeasuresText.TooFew;
}

/// <summary>Une case du tableau de tous les dossiers : la part d'oublis à une étape.</summary>
/// <param name="Row">Sa ligne, à partir de 0.</param>
/// <param name="Column">Sa colonne, à partir de 1 (la 0 est le nom du dossier).</param>
/// <param name="Figure">« 12 % », ou « trop peu (14) ».</param>
/// <param name="Detail">« sur 64 », ou rien.</param>
/// <param name="IsEnough">Assez de révisions pour un chiffre.</param>
/// <param name="IsFragile">L'étape la plus fragile de la ligne.</param>
public sealed record RetentionCell(int Row, int Column, string Figure, string Detail, bool IsEnough, bool IsFragile)
{
    /// <summary>Ce que lit le lecteur d'écran.</summary>
    public string Spoken => Detail.Length == 0 ? Figure : $"{Figure} {Detail}";
}

/// <summary>Une colonne du tableau de tous les dossiers : une étape, ou les rappels.</summary>
/// <param name="Column">Son rang, à partir de 1.</param>
/// <param name="Label">« J14 », ou « Rappels ».</param>
public sealed record RetentionColumn(int Column, string Label);

/// <summary>Une ligne du tableau de tous les dossiers.</summary>
/// <param name="Row">Son rang, à partir de 0.</param>
/// <param name="Choice">Le dossier ou l'étiquette.</param>
/// <param name="Cells">Ses cases, une par étape puis les rappels.</param>
/// <param name="IsChosen">C'est celui qui est mesuré en haut.</param>
public sealed record RetentionAllRow(int Row, RetentionChoice Choice, IReadOnlyList<RetentionCell> Cells, bool IsChosen)
{
    /// <summary>« Choisir Anglais en haut ».</summary>
    public string ChooseName => MeasuresText.ChooseRowOf(Choice.Label);
}

/// <summary>
/// La carte « Ce qui reste à chaque étape » (rangée 32A) : pour tout le coffre, un dossier ou une étiquette, sur 4, 12 ou 52
/// semaines, la part retrouvée et la part oubliée à chaque étape. En dessous, tous les dossiers d'un coup.
/// </summary>
public sealed partial class RetentionViewModel : ObservableObject
{
    private ReviewHistory? _history;

    /// <summary>Les étapes, en tête des colonnes du tableau de tous les dossiers.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<RetentionColumn> Columns { get; private set; } = [];

    /// <summary>À l'étroit : le tableau perd sa barre, les réglages passent sur deux lignes, les libellés raccourcissent.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VaultLabel), nameof(FourWeeksLabel), nameof(TwelveWeeksLabel), nameof(YearLabel), nameof(ForgottenHeader), nameof(Note))]
    public partial bool IsCompact { get; set; }

    /// <summary>« Tout le coffre », ou « Coffre » à l'étroit.</summary>
    public string VaultLabel => IsCompact ? MeasuresText.ScopeVaultShort : MeasuresText.ScopeVault;

    /// <summary>« 4 semaines », ou « 4 sem. ».</summary>
    public string FourWeeksLabel => WeeksLabel(4);

    /// <summary>« 12 semaines », ou « 12 sem. ».</summary>
    public string TwelveWeeksLabel => WeeksLabel(12);

    /// <summary>« 52 semaines », ou « 52 sem. ».</summary>
    public string YearLabel => WeeksLabel(52);

    /// <summary>« « J'avais oublié » », ou « Oublis » à l'étroit.</summary>
    public string ForgottenHeader => IsCompact ? MeasuresText.ForgottenColumnShort : MeasuresText.ForgottenColumn;

    /// <summary>La note sous le tableau ; à l'étroit, elle explique « Oublis ».</summary>
    public string Note => IsCompact ? MeasuresText.NoteShort : MeasuresText.Note;

    /// <summary>Ce qui est mesuré.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVault), nameof(IsFolder), nameof(IsTag), nameof(HasChoices))]
    public partial RetentionScope Scope { get; set; }

    /// <summary>Les dossiers ou les étiquettes au choix.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChoices))]
    public partial IReadOnlyList<RetentionChoice> Choices { get; private set; } = [];

    /// <summary>Le dossier ou l'étiquette mesuré.</summary>
    [ObservableProperty]
    public partial RetentionChoice? Choice { get; set; }

    /// <summary>La période, en semaines.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFourWeeks), nameof(IsTwelveWeeks), nameof(IsYear), nameof(AllPeriod))]
    public partial int Weeks { get; set; } = Retention.DefaultWeeks;

    /// <summary>Les lignes du tableau.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<RetentionLine> Lines { get; private set; } = [];

    /// <summary>« À J14 en Anglais : », ou la phrase entière s'il n'y a pas d'étape fragile.</summary>
    [ObservableProperty]
    public partial string HeadlinePlace { get; private set; } = string.Empty;

    /// <summary>« 41 % d'oublis sur 32 révisions. », en gras.</summary>
    [ObservableProperty]
    public partial string HeadlineFigures { get; private set; } = string.Empty;

    /// <summary>« C'est l'étape la plus fragile de ce dossier. ».</summary>
    [ObservableProperty]
    public partial string HeadlineTail { get; private set; } = string.Empty;

    /// <summary>Ce que dit le lecteur d'écran du tableau.</summary>
    [ObservableProperty]
    public partial string TableName { get; private set; } = MeasuresText.RetentionTitle;

    /// <summary>Le tableau de tous les dossiers, ou de toutes les étiquettes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAllRows))]
    public partial IReadOnlyList<RetentionAllRow> AllRows { get; private set; } = [];

    /// <summary>« Tous les dossiers d'un coup ».</summary>
    [ObservableProperty]
    public partial string AllTitle { get; private set; } = MeasuresText.AllFoldersTitle;

    /// <summary>« Dossier » ou « Étiquette », en tête de la première colonne.</summary>
    [ObservableProperty]
    public partial string AllColumn { get; private set; } = MeasuresText.FolderColumn;

    /// <summary>« · part d'oublis, sur 12 semaines ».</summary>
    public string AllPeriod => MeasuresText.AllPeriodOf(Weeks);

    /// <summary>Le tableau de tous les dossiers a au moins une ligne.</summary>
    public bool HasAllRows => AllRows.Count > 0;

    /// <summary>Tout le coffre.</summary>
    public bool IsVault
    {
        get => Scope == RetentionScope.Vault;
        set => Choose(value, RetentionScope.Vault);
    }

    /// <summary>Un dossier.</summary>
    public bool IsFolder
    {
        get => Scope == RetentionScope.Folder;
        set => Choose(value, RetentionScope.Folder);
    }

    /// <summary>Une étiquette.</summary>
    public bool IsTag
    {
        get => Scope == RetentionScope.Tag;
        set => Choose(value, RetentionScope.Tag);
    }

    /// <summary>La liste des dossiers ou des étiquettes se montre : un dossier ou une étiquette est mesuré.</summary>
    public bool HasChoices => Scope != RetentionScope.Vault;

    /// <summary>Sur 4 semaines.</summary>
    public bool IsFourWeeks
    {
        get => Weeks == 4;
        set => Period(value, 4);
    }

    /// <summary>Sur 12 semaines.</summary>
    public bool IsTwelveWeeks
    {
        get => Weeks == 12;
        set => Period(value, 12);
    }

    /// <summary>Sur 52 semaines.</summary>
    public bool IsYear
    {
        get => Weeks == 52;
        set => Period(value, 52);
    }

    /// <summary>Montre l'historique <paramref name="history"/>, en gardant la portée et la période choisies quand elles existent encore.</summary>
    public void Show(ReviewHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        _history = history;
        Columns = [.. Retention.StepsOf(history).Append(Retention.RemindersLabel).Select((label, index) => new RetentionColumn(index + 1, label))];
        UpdateChoices();
        Update();
    }

    /// <summary>Oublie l'historique : la carte revient à son état d'avant toute lecture, portée et période comprises.</summary>
    public void Forget()
    {
        _history = null;
        Scope = RetentionScope.Vault;
        Weeks = Retention.DefaultWeeks;
        Choices = [];
        Choice = null;
        Columns = [];
        Lines = [];
        AllRows = [];
        HeadlinePlace = string.Empty;
        HeadlineFigures = string.Empty;
        HeadlineTail = string.Empty;
        TableName = MeasuresText.RetentionTitle;
    }

    /// <summary>Un dossier ou une étiquette au nom d'un dossier : « Sciences › Biologie », « Sans dossier ».</summary>
    internal static string FolderLabel(string folder) =>
        folder.Length == 0 ? MeasuresText.NoFolder : folder.Replace("/", " › ", StringComparison.Ordinal);

    /// <summary>« 41 % » : la part d'oublis, arrondie comme les autres statistiques.</summary>
    internal static int PercentOf(int part, int total) => total <= 0 ? 0 : (int)Math.Floor((part * 100.0 / total) + 0.5);

    partial void OnScopeChanged(RetentionScope value)
    {
        UpdateChoices();
        Update();
    }

    partial void OnChoiceChanged(RetentionChoice? value) => Update();

    partial void OnWeeksChanged(int value) => Update();

    /// <summary>Choisit en haut le dossier ou l'étiquette d'une ligne du tableau de tous les dossiers.</summary>
    [RelayCommand]
    private void ChooseRow(RetentionAllRow? row)
    {
        if (row is null)
        {
            return;
        }
        if (Scope == RetentionScope.Vault)
        {
            Scope = RetentionScope.Folder;
        }
        Choice = Choices.FirstOrDefault(choice => choice.Value == row.Choice.Value) ?? Choice;
    }

    private string WeeksLabel(int weeks) => IsCompact ? MeasuresText.WeeksShortOf(weeks) : MeasuresText.WeeksOf(weeks);

    private void Choose(bool chosen, RetentionScope scope)
    {
        if (chosen)
        {
            Scope = scope;
        }
    }

    private void Period(bool chosen, int weeks)
    {
        if (chosen)
        {
            Weeks = weeks;
        }
    }

    private void UpdateChoices()
    {
        if (_history is not { } history)
        {
            return;
        }
        IReadOnlyList<RetentionChoice> choices = Scope switch
        {
            RetentionScope.Folder => [.. Retention.Folders(history).Select(folder => new RetentionChoice(folder, FolderLabel(folder)))],
            RetentionScope.Tag => [.. Retention.Tags(history).Select(tag => new RetentionChoice(tag, tag))],
            _ => [],
        };
        var kept = Choice is { } current ? choices.FirstOrDefault(choice => choice.Value == current.Value) : null;
        Choices = choices;
        Choice = kept ?? (choices.Count > 0 ? choices[0] : null);
    }

    private void Update()
    {
        if (_history is not { } history)
        {
            return;
        }
        var choice = Scope == RetentionScope.Vault ? null : Choice;
        var rows = Retention.Rows(history, Retention.Filter(Scope, choice?.Value), Weeks);
        var fragile = Retention.Fragile(rows);
        Lines = [.. rows.Select((row, index) => LineOf(row, index, ReferenceEquals(row, fragile)))];
        var place = choice is null ? null : Scope == RetentionScope.Tag ? MeasuresText.WithTagOf(choice.Label) : MeasuresText.InFolderOf(choice.Label);
        if (fragile is not null)
        {
            HeadlinePlace = MeasuresText.FragilePlaceOf(fragile.Label, place);
            HeadlineFigures = MeasuresText.FragileFiguresOf(StatisticsText.PercentOf(PercentOf(fragile.Forgotten, fragile.Total)), fragile.Total);
            HeadlineTail = MeasuresText.FragileTailOf(Scope);
        }
        else
        {
            HeadlinePlace = rows.Any(row => !row.IsReminders && row.IsEnough) ? MeasuresText.NothingForgottenOf(Weeks) : MeasuresText.NotEnoughOf(Weeks);
            HeadlineFigures = string.Empty;
            HeadlineTail = string.Empty;
        }
        var scopeName = choice is null ? MeasuresText.VaultScope : Scope == RetentionScope.Tag ? MeasuresText.TagScopeOf(choice.Label) : MeasuresText.FolderScopeOf(choice.Label);
        TableName = MeasuresText.TableNameOf(scopeName, Weeks);
        UpdateAll(history, choice);
    }

    private void UpdateAll(ReviewHistory history, RetentionChoice? chosen)
    {
        var byTag = Scope == RetentionScope.Tag;
        AllTitle = byTag ? MeasuresText.AllTagsTitle : MeasuresText.AllFoldersTitle;
        AllColumn = byTag ? MeasuresText.TagColumn : MeasuresText.FolderColumn;
        var groups = byTag
            ? Retention.Tags(history).Select(tag => new RetentionChoice(tag, tag))
            : Retention.TopFolders(history).Select(folder => new RetentionChoice(folder, FolderLabel(folder)));
        var all = new List<RetentionAllRow>();
        foreach (var group in groups)
        {
            var rows = Retention.Rows(history, Retention.Filter(byTag ? RetentionScope.Tag : RetentionScope.Folder, group.Value), Weeks);
            if (rows.All(row => row.Total == 0))
            {
                continue;
            }
            var fragile = Retention.Fragile(rows);
            var cells = rows.Select((row, index) => row.IsEnough
                ? new RetentionCell(all.Count, index + 1, StatisticsText.PercentOf(PercentOf(row.Forgotten, row.Total)).Replace(' ', ' '), MeasuresText.OverOf(row.Total), true, ReferenceEquals(row, fragile))
                : new RetentionCell(all.Count, index + 1, row.Total == 0 ? StatisticsText.None : MeasuresText.TooFewOf(row.Total), string.Empty, false, false));
            var isChosen = chosen is not null && (byTag ? chosen.Value == group.Value : Retention.InFolder(chosen.Value, group.Value));
            all.Add(new RetentionAllRow(all.Count, group, [.. cells], isChosen));
        }
        AllRows = all;
    }

    private static RetentionLine LineOf(RetentionRow row, int index, bool fragile)
    {
        var reviews = row.Total.ToString(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"));
        if (!row.IsEnough)
        {
            return new RetentionLine(index, row.Label, StatisticsText.None, StatisticsText.None, reviews, false, false, 0);
        }
        var forgotten = PercentOf(row.Forgotten, row.Total);
        return new RetentionLine(index, row.Label, StatisticsText.PercentOf(100 - forgotten), StatisticsText.PercentOf(forgotten), reviews, true, fragile, 1 - (row.Forgotten / (double)row.Total));
    }
}
