using System.Globalization;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.Modules;
using KyfRev.Application.UseCases;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Une sauvegarde à choisir, pour restaurer une fiche manquante.</summary>
public sealed record BackupChoice(string Name, string Label)
{
    /// <inheritdoc/>
    public override string ToString() => Label;
}

/// <summary>Une ligne de la santé du coffre : ce qui est concerné, et ce qu'on peut y faire.</summary>
public sealed class HealthRow
{
    internal HealthRow(string title, string detail, string? actionLabel = null, IRelayCommand? action = null, bool subtle = false, IReadOnlyList<BackupChoice>? backups = null, string? hint = null)
    {
        Title = title;
        Detail = detail;
        ActionLabel = actionLabel;
        Action = action;
        IsSubtle = subtle;
        Backups = backups ?? [];
        SelectedBackup = Backups.Count > 0 ? Backups[0] : null;
        Hint = hint;
    }

    /// <summary>Le titre de la fiche, ou le nom du fichier.</summary>
    public string Title { get; }

    /// <summary>Son chemin, ou ce qui lui arrive.</summary>
    public string Detail { get; }

    /// <summary>« Restaurer », « Garder comme original »… ; rien pour une simple information.</summary>
    public string? ActionLabel { get; }

    /// <summary>Ce que fait le bouton.</summary>
    public IRelayCommand? Action { get; }

    /// <summary>L'action est une simple ouverture, pas une réparation.</summary>
    public bool IsSubtle { get; }

    /// <summary>La ligne a un bouton de réparation.</summary>
    public bool HasRepair => Action is not null && !IsSubtle;

    /// <summary>La ligne a un bouton d'ouverture.</summary>
    public bool HasOpening => Action is not null && IsSubtle;

    /// <summary>Les sauvegardes d'où restaurer une fiche manquante.</summary>
    public IReadOnlyList<BackupChoice> Backups { get; }

    /// <summary>Il y a une sauvegarde à choisir.</summary>
    public bool HasBackups => Backups.Count > 0;

    /// <summary>La sauvegarde choisie.</summary>
    public BackupChoice? SelectedBackup { get; set; }

    /// <summary>« Aucune sauvegarde disponible. ».</summary>
    public string? Hint { get; }

    /// <summary>Il y a une indication à montrer.</summary>
    public bool HasHint => Hint is not null;

    /// <summary>Le nom du bouton : toutes les lignes ont le même, le titre les distingue.</summary>
    public string ActionName => HealthText.ActionOnOf(ActionLabel ?? string.Empty, Title);

    /// <summary>L'icône dans sa vignette, à gauche (rangée 37A) ; rien pour une ligne de texte.</summary>
    public string? Glyph { get; init; }

    /// <summary>La ligne a une vignette.</summary>
    public bool HasGlyph => Glyph is not null;

    /// <summary>La réparation est l'action principale de la ligne (« Comparer et fusionner… »).</summary>
    public bool IsPrimary { get; init; }

    /// <summary>La réparation, en bouton principal.</summary>
    public bool HasPrimaryRepair => HasRepair && IsPrimary;

    /// <summary>La réparation, en bouton ordinaire.</summary>
    public bool HasPlainRepair => HasRepair && !IsPrimary;

    /// <summary>Une seconde action (« Garder la copie »).</summary>
    public string? SecondLabel { get; init; }

    /// <summary>Ce que fait le second bouton.</summary>
    public IRelayCommand? SecondAction { get; init; }

    /// <summary>La ligne a une seconde action.</summary>
    public bool HasSecond => SecondAction is not null;

    /// <summary>Le nom du second bouton.</summary>
    public string SecondName => HealthText.ActionOnOf(SecondLabel ?? string.Empty, Title);

    /// <summary>Les repères d'un suivi fusionné seul : ses révisions d'ici, celles de la copie, la prochaine étape.</summary>
    public IReadOnlyList<HealthChip> Chips { get; init; } = [];

    /// <summary>La ligne a des repères.</summary>
    public bool HasChips => Chips.Count > 0;

    /// <summary>Une note sous la ligne.</summary>
    public string? Note { get; init; }

    /// <summary>La ligne a une note.</summary>
    public bool HasNote => Note is not null;

    /// <summary>Le nom lu par le lecteur d'écran.</summary>
    public string Spoken => Detail.Length == 0 ? Title : HealthText.ActionOnOf(Title, Detail);

    /// <inheritdoc/>
    public override string ToString() => Spoken;
}

/// <summary>Ce qu'est un repère d'un suivi fusionné.</summary>
public enum HealthChipKind
{
    /// <summary>Un mot : « Ici », « PORTABLE », « → prochaine ».</summary>
    Label,

    /// <summary>Une révision de ce poste.</summary>
    Here,

    /// <summary>Une révision venue de la copie.</summary>
    Copy,

    /// <summary>La prochaine étape.</summary>
    Next,
}

/// <summary>Un repère d'un suivi fusionné : « J0 12/11 », « J14, le 6/12 ».</summary>
public sealed record HealthChip(string Text, HealthChipKind Kind)
{
    /// <summary>Un mot, pas une pastille.</summary>
    public bool IsLabel => Kind == HealthChipKind.Label;
}

/// <summary>Une section de la santé du coffre : un type de problème, ses lignes, et ce qu'il faut en savoir.</summary>
/// <param name="Title">« Fiches manquantes (2) ».</param>
/// <param name="Help">Ce qui se passe, et ce qu'on peut décider.</param>
/// <param name="Rows">Les lignes.</param>
/// <param name="IsInformation">Rien n'y attend de décision.</param>
public sealed record HealthSection(string Title, string? Help, IReadOnlyList<HealthRow> Rows, bool IsInformation = false)
{
    /// <summary>La section explique ce qui se passe.</summary>
    public bool HasHelp => Help is not null;
}

/// <summary>
/// Vue « Santé du coffre », comme dans la 0.x : chaque problème attend une décision, et rien n'est réparé ni effacé sans
/// la personne. En bas, le diagnostic à copier pour un signalement : rien ne part tout seul.
/// </summary>
public sealed partial class HealthPageViewModel : ObservableObject, INavigationAware, IForgetsVault
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private readonly MaintenanceUseCases _maintenance;
    private readonly BackupUseCases _backups;
    private readonly SheetUseCases _sheets;
    private readonly IReviewOpener _opener;
    private readonly Func<string> _diagnostic;
    private readonly Action<string> _copy;
    private readonly IEnumerable<IVaultHealthCheck> _checks;
    private IReadOnlyList<BackupEntry> _backupList = [];
    private bool _shown;

    // Change à chaque oubli : une lecture partie avant n'apporte plus rien.
    private int _generation;

    /// <summary>La vue ; <paramref name="diagnostic"/> rédige le diagnostic, <paramref name="copy"/> le met dans le presse-papiers.</summary>
    public HealthPageViewModel(MaintenanceUseCases maintenance, BackupUseCases backups, SheetUseCases sheets, IReviewOpener opener, Func<string> diagnostic, Action<string> copy, IEnumerable<IVaultHealthCheck>? checks = null)
    {
        ArgumentNullException.ThrowIfNull(maintenance);
        ArgumentNullException.ThrowIfNull(backups);
        ArgumentNullException.ThrowIfNull(sheets);
        ArgumentNullException.ThrowIfNull(opener);
        ArgumentNullException.ThrowIfNull(diagnostic);
        ArgumentNullException.ThrowIfNull(copy);
        _maintenance = maintenance;
        _backups = backups;
        _sheets = sheets;
        _opener = opener;
        _diagnostic = diagnostic;
        _copy = copy;
        _checks = checks ?? [];
    }

    /// <summary>Copie ce que dit une ligne, pour un signalement.</summary>
    internal void CopyRow(HealthRow row) => _copy($"{row.Title} : {row.Detail}");

    /// <summary>« Santé du coffre ».</summary>
    public static string Title => HealthText.Title;

    /// <summary>« Aucun problème : tout est en ordre. », ou le nombre de points qui attendent une décision.</summary>
    [ObservableProperty]
    public partial string Summary { get; private set; } = string.Empty;

    /// <summary>Aucun point n'attend de décision.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblems))]
    public partial bool IsHealthy { get; private set; }

    /// <summary>Au moins un point attend une décision.</summary>
    public bool HasProblems => IsLoaded && !IsHealthy;

    /// <summary>Les sections à montrer : celles qui ont quelque chose à dire.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSections))]
    public partial IReadOnlyList<HealthSection> Sections { get; private set; } = [];

    /// <summary>Il y a au moins une section : une liste vide n'a pas de place à l'écran, et n'a pas à être annoncée.</summary>
    public bool HasSections => Sections.Count > 0;

    /// <summary>Le rapport est là.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblems))]
    public partial bool IsLoaded { get; private set; }

    /// <summary>Première lecture en cours.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>Une analyse ou une réparation est en cours.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Rien n'est en cours : les boutons répondent.</summary>
    public bool IsIdle => !IsBusy;

    /// <summary>Refus de la dernière opération.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    /// <summary>Une opération a été refusée.</summary>
    public bool HasError => Error is not null;

    /// <summary>Résultat de la dernière réparation.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; private set; }

    /// <summary>Une réparation vient d'aboutir.</summary>
    public bool HasMessage => Message is not null;

    /// <summary>Le texte du diagnostic est affiché.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DiagnosticToggle))]
    public partial bool IsDiagnosticShown { get; private set; }

    /// <summary>« Afficher » ou « Masquer ».</summary>
    public string DiagnosticToggle => IsDiagnosticShown ? HealthText.Hide : HealthText.Show;

    /// <summary>Le texte du diagnostic.</summary>
    [ObservableProperty]
    public partial string DiagnosticText { get; private set; } = string.Empty;

    /// <summary>Ce que le diagnostic vient de faire.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDiagnosticMessage))]
    public partial string? DiagnosticMessage { get; private set; }

    /// <summary>Le diagnostic a quelque chose à dire.</summary>
    public bool HasDiagnosticMessage => DiagnosticMessage is not null;

    /// <summary>La fusion de deux copies de conflit, quand elle est ouverte : elle prend la place du rapport (rangée 37A).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMerge), nameof(ShowsReport))]
    public partial ConflictMergeViewModel? Merge { get; private set; }

    /// <summary>La fusion est ouverte.</summary>
    public bool HasMerge => Merge is not null;

    /// <summary>Le rapport est montré.</summary>
    public bool ShowsReport => Merge is null;

    /// <summary>L'heure qu'il est, pour dire « ce matin à 08:12 ».</summary>
    public Func<DateTimeOffset> Now { get; init; } = () => DateTimeOffset.Now;

    /// <inheritdoc/>
    public void OnNavigatedTo()
    {
        Message = null;
        Merge = null;
        RefreshCommand.Execute(null);
    }

    /// <summary>
    /// Le coffre se verrouille : le rapport, les sauvegardes proposées, les messages et le diagnostic s'oublient ; la
    /// prochaine ouverture relit tout, et une lecture encore en cours n'y remet rien.
    /// </summary>
    public void Forget()
    {
        _generation++;
        _shown = false;
        Badge.Text = null;
        _backupList = [];
        Merge = null;
        Summary = string.Empty;
        IsHealthy = false;
        Sections = [];
        IsLoaded = false;
        Error = null;
        Message = null;
        IsDiagnosticShown = false;
        DiagnosticText = string.Empty;
        DiagnosticMessage = null;
    }

    /// <summary>
    /// La pastille de l'entrée « Santé du coffre » du menu, comme dans la 0.x : le nombre de problèmes qui attendent une
    /// décision ; rien quand tout va bien, ou quand il n'est pas connu.
    /// </summary>
    public NavigationBadge Badge { get; } = new();

    /// <summary>
    /// Le nombre de problèmes vient d'être compté (par cette vue, ou par Aujourd'hui, qui le compte à chaque visite) : la
    /// pastille du menu le montre.
    /// </summary>
    public void Count(int problems) => Badge.Text = problems > 0 ? problems.ToString(French) : null;

    /// <summary>Montre ce rapport ; <paramref name="backups"/> sont les sauvegardes d'où restaurer une fiche manquante, <paramref name="notices"/> les remarques des modules.</summary>
    public void Show(HealthDetails report, IReadOnlyList<BackupEntry> backups, IReadOnlyList<HealthNotice>? notices = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(backups);
        _shown = true;
        _backupList = backups;
        Error = null;
        Count(report.Problems);
        IsHealthy = report.Problems == 0;
        Summary = report.Problems == 0 ? HealthText.AllGood : Dates.Plural(report.Problems, HealthText.PointOneOf, HealthText.PointManyOf);
        Sections = BuildSections(report, notices ?? []);
        IsLoaded = true;
    }

    /// <summary>Le nom du fichier d'un chemin du coffre.</summary>
    internal static string FileName(string path) => path[(path.LastIndexOf('/') + 1)..];

    private static string BackupLabel(BackupEntry backup) => backup.Timestamp.ToString("d MMM yyyy, HH:mm", French);

    private List<HealthSection> BuildSections(HealthDetails report, IReadOnlyList<HealthNotice> notices)
    {
        var sections = new List<HealthSection>();
        void Add(Func<object, string> title, string? help, IReadOnlyList<HealthRow> rows)
        {
            if (rows.Count > 0)
            {
                sections.Add(new HealthSection(title(rows.Count), help, rows));
            }
        }

        var choices = _backupList.Select(backup => new BackupChoice(backup.Name, BackupLabel(backup))).ToList();
        Add(HealthText.MissingTitleOf, HealthText.MissingHelp, [.. report.Missing.Select(sheet => MissingRow(sheet, choices))]);
        Add(HealthText.DuplicatesTitleOf, HealthText.DuplicatesHelp, [.. report.Duplicates.SelectMany(DuplicateRows)]);
        // Rien n'est fait à leur place : une fiche se compare et se fusionne, d'un schéma ou d'une citation on garde l'une ou
        // l'autre (rangée 37A) ; le reste est dit, sans action.
        var keepable = report.KeepableConflicts.ToDictionary(conflict => conflict.CopyPath, StringComparer.Ordinal);
        List<HealthRow> conflicts =
        [
            .. report.SheetConflicts.Select(conflict => new HealthRow(
                conflict.Title,
                MergeText.ConflictDetailOf(conflict.Source, conflict.CopyModifiedAt, conflict.Differences),
                MergeText.Compare,
                new AsyncRelayCommand(() => OpenMergeAsync(conflict.CopyPath)))
            {
                Glyph = Icons.Document,
                IsPrimary = true,
            }),
            .. report.ConflictCopies.Select(path => keepable.TryGetValue(path, out var conflict) ? KeepableRow(conflict) : new HealthRow(FileName(path), path)),
        ];
        var onlySheets = report.SheetConflicts.Count > 0 && report.ConflictCopies.Count == 0;
        Add(HealthText.ConflictsTitleOf, onlySheets ? MergeText.SheetsHelp : HealthText.ConflictsHelp, conflicts);
        // Un coffre chiffré : seul l'utilisateur sait si la version revenue est la bonne ; rien n'est gardé sans lui.
        Add(
            HealthText.OlderVersionsTitleOf,
            HealthText.OlderVersionsHelp,
            [
                .. report.OlderVersions.Select(path => new HealthRow(
                    FileName(path),
                    path,
                    HealthText.KeepThisVersion,
                    new AsyncRelayCommand(() => ActAsync(() => _maintenance.KeepCurrentVersion(path).Error, HealthText.VersionKeptOf(FileName(path)))))),
            ]);
        Add(
            HealthText.UntrackedTitleOf,
            HealthText.UntrackedHelp,
            [
                .. report.Untracked.Select(path => new HealthRow(
                    FileName(path),
                    path,
                    HealthText.Track,
                    new AsyncRelayCommand(() => ActAsync(() => _sheets.Track(path).Error, HealthText.TrackedOf(FileName(path)))))),
                .. report.WithoutTracking.Select(sheet => new HealthRow(
                    sheet.Title,
                    HealthText.TrackingLostOf(sheet.Path),
                    HealthText.RecreateTracking,
                    new AsyncRelayCommand(() => ActAsync(() => _maintenance.RecreateTracking(sheet.Path).Error, HealthText.TrackingRecreatedOf(sheet.Title))))),
            ]);
        Add(
            HealthText.BrokenLinksTitleOf,
            HealthText.BrokenLinksHelp,
            [.. report.BrokenLinks.Select(link => new HealthRow(link.Title, HealthText.LinkTargetOf(link.Target), HealthText.OpenSheet, new RelayCommand(() => _opener.OpenSheet(link.SheetId)), subtle: true))]);
        Add(
            HealthText.PassagesToCheckTitleOf,
            HealthText.PassagesToCheckHelp,
            [
                .. report.AnnotationsToCheck.Select(passage => new HealthRow(
                    HealthText.QuotedOf(passage.Exact),
                    HealthText.PassageStateOf(passage.Title, passage.State == AnchorState.NeedsReview ? HealthText.PositionToCheck : HealthText.NotFound),
                    HealthText.SeeInSheet,
                    new RelayCommand(() => _opener.OpenPassageInSheet(passage.SheetId, passage.Id)),
                    subtle: true)),
            ]);
        Add(
            HealthText.OrphansTitleOf,
            HealthText.OrphansHelp,
            [.. report.OrphanAnnotations.Select(passage => new HealthRow(HealthText.QuotedOf(passage.Exact), passage.Title))]);
        Add(
            HealthText.ToExamineTitleOf,
            HealthText.ToExamineHelp,
            [
                .. report.Unreadable.Select(file => new HealthRow(file.Path, file.Message)),
                .. report.LinksToCheck.Select(path => new HealthRow(path, HealthText.LinksToCheck)),
            ]);

        List<HealthRow> information =
        [
            .. report.MergedTrackings.Select(TrackingRow),
            .. report.Moved.Select(moved => new HealthRow(moved.Title, HealthText.MovedOf(moved.To))),
            .. report.ModifiedOutside.Select(sheet => new HealthRow(sheet.Title, HealthText.ModifiedOutside)),
            .. notices.Select(notice => new HealthRow(notice.Path, notice.Message)),
        ];
        if (information.Count > 0)
        {
            sections.Add(new HealthSection(HealthText.Information, null, information, IsInformation: true));
        }
        return sections;
    }

    private HealthRow MissingRow(ConcernedSheet sheet, List<BackupChoice> choices)
    {
        if (choices.Count == 0)
        {
            return new HealthRow(sheet.Title, sheet.Path, hint: HealthText.NoBackup);
        }
        HealthRow? row = null;
        row = new HealthRow(
            sheet.Title,
            sheet.Path,
            HealthText.Restore,
            new AsyncRelayCommand(() => ActAsync(() => _maintenance.RestoreFromBackup(sheet.Id, row!.SelectedBackup!.Name).Error, HealthText.RestoredOf(sheet.Title))),
            backups: choices);
        return row;
    }

    /// <summary>Une copie de schéma ou de citation : « Garder l'original », « Garder la copie ».</summary>
    private HealthRow KeepableRow(KeepableConflict conflict)
    {
        var name = FileName(conflict.CopyPath);
        return new HealthRow(
            name,
            conflict.CopyPath,
            MergeText.KeepOriginal,
            new AsyncRelayCommand(() => ActAsync(() => _maintenance.KeepConflictSide(conflict.CopyPath, keepCopy: false).Error, MergeText.SideKept)))
        {
            SecondLabel = MergeText.KeepCopy,
            SecondAction = new AsyncRelayCommand(() => ActAsync(() => _maintenance.KeepConflictSide(conflict.CopyPath, keepCopy: true).Error, MergeText.SideKept)),
        };
    }

    /// <summary>Un suivi fusionné seul : ce qu'en dit la carte « Pour information », et « Défaire ».</summary>
    private HealthRow TrackingRow(MergedTrackingNotice notice)
    {
        List<HealthChip> chips = [new(MergeText.HereChip, HealthChipKind.Label), .. notice.Here.Select(review => new HealthChip(MergeText.ReviewChipOf(review.Step, review.Day), HealthChipKind.Here))];
        if (notice.Copy.Count > 0)
        {
            chips.Add(new HealthChip($"· {notice.Source ?? MergeText.OtherComputer}", HealthChipKind.Label));
            chips.AddRange(notice.Copy.Select(review => new HealthChip(MergeText.ReviewChipOf(review.Step, review.Day), HealthChipKind.Copy)));
        }
        if (notice is { NextStep: { } step, NextDue: { } due })
        {
            chips.Add(new HealthChip(MergeText.NextChip, HealthChipKind.Label));
            chips.Add(new HealthChip(MergeText.NextChipOf(step, due), HealthChipKind.Next));
        }
        return new HealthRow(
            MergeText.TrackingTitleOf(notice.Title),
            MergeText.TrackingDetailOf(notice.At, Now()),
            MergeText.UndoShort,
            new AsyncRelayCommand(() => ActAsync(() => _maintenance.UndoConflict(notice.Record).Error, MergeText.TrackingUndone)))
        {
            Glyph = Icons.Clock,
            Chips = chips,
            Note = MergeText.TrackingNote,
        };
    }

    /// <summary>« Comparer et fusionner… » : les deux copies sont lues, la comparaison remplace le rapport.</summary>
    private async Task OpenMergeAsync(string copyPath)
    {
        IsBusy = true;
        Error = null;
        Message = null;
        try
        {
            var generation = _generation;
            var conflict = await Task.Run(() => _maintenance.ReadConflict(copyPath)).ConfigureAwait(true);
            if (generation != _generation)
            {
                return;
            }
            if (!conflict.Succeeded)
            {
                Error = conflict.Error;
                return;
            }
            Merge = new ConflictMergeViewModel(conflict.Value, _maintenance.MergeConflict, _maintenance.UndoConflict, CloseMerge, _opener.OpenSheet, Now);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>La comparaison se ferme : le rapport revient, relu ; <paramref name="message"/> dit ce qui vient d'être fait.</summary>
    private void CloseMerge(string? message)
    {
        Merge = null;
        Message = message;
        RefreshCommand.Execute(null);
    }

    private IEnumerable<HealthRow> DuplicateRows(DuplicateDetails duplicate) => duplicate.Paths.Select(path => new HealthRow(
        duplicate.Title,
        path,
        HealthText.KeepOriginal,
        new AsyncRelayCommand(() => ActAsync(() => _maintenance.KeepOriginal(duplicate.Id, path).Error, HealthText.KeptOf(FileName(path))))));

    /// <summary>Lit le rapport sans analyser : l'ouverture de la vue reste immédiate.</summary>
    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsLoading = !_shown;
        try
        {
            await ReadAsync(_maintenance.Health).ConfigureAwait(true);
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>« Analyser à nouveau » : le coffre est relu en entier.</summary>
    [RelayCommand]
    private async Task AnalyzeAsync()
    {
        IsBusy = true;
        Message = null;
        try
        {
            await ReadAsync(_maintenance.Analyze).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ReadAsync(Func<Outcome<HealthDetails>> read)
    {
        var generation = _generation;
        var (report, backups, notices) = await Task.Run(() => (read(), _backups.List(), _checks.SelectMany(check => check.Notices()).ToList())).ConfigureAwait(true);
        if (generation != _generation)
        {
            return;
        }
        if (report.Succeeded)
        {
            Show(report.Value, backups.Succeeded ? backups.Value.Backups : [], notices);
        }
        else
        {
            Error = report.Error;
        }
    }

    /// <summary>Une réparation, puis le rapport relu ; <paramref name="action"/> rend son refus, ou rien.</summary>
    private async Task ActAsync(Func<string?> action, string done)
    {
        IsBusy = true;
        Error = null;
        Message = null;
        try
        {
            var generation = _generation;
            var refusal = await Task.Run(action).ConfigureAwait(true);
            if (generation != _generation)
            {
                return;
            }
            if (refusal is not null)
            {
                Error = refusal;
                return;
            }
            Message = done;
            await ReadAsync(_maintenance.Health).ConfigureAwait(true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>« Copier le diagnostic » : si la copie échoue, le texte s'affiche pour être sélectionné à la main.</summary>
    [RelayCommand]
    private void CopyDiagnostic()
    {
        DiagnosticText = _diagnostic();
        try
        {
            _copy(DiagnosticText);
            DiagnosticMessage = HealthText.DiagnosticCopied;
        }
        catch (ExternalException)
        {
            IsDiagnosticShown = true;
            DiagnosticMessage = HealthText.DiagnosticNotCopied;
        }
    }

    /// <summary>« Afficher » ou « Masquer » le texte du diagnostic.</summary>
    [RelayCommand]
    private void ToggleDiagnostic()
    {
        IsDiagnosticShown = !IsDiagnosticShown;
        if (IsDiagnosticShown)
        {
            DiagnosticText = _diagnostic();
        }
    }
}
