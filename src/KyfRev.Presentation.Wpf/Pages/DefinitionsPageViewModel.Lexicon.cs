using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.Text;
using KyfRev.Application.UseCases;
using KyfRev.Presentation.Wpf.Shell;
using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Définir un mot écrit nulle part (rangée 36D) : le mot s'écrit d'abord dans un lexique (la fiche « Lexique » du dossier
/// filtré par défaut, en simple note), puis la définition s'y accroche, comme à tout autre mot.
/// </summary>
public sealed partial class DefinitionsPageViewModel
{
    /// <summary>La fiche où le dernier terme a été écrit : « Ouvrir » la montre ; rien sinon.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAnnouncedSheet))]
    public partial string? AnnouncedSheet { get; private set; }

    /// <summary>« Ouvrir » est proposé à côté de ce qui vient de se faire.</summary>
    public bool HasAnnouncedSheet => AnnouncedSheet is not null && HasAnnouncement;

    partial void OnAnnouncementChanged(string? value)
    {
        if (value is null)
        {
            AnnouncedSheet = null;
        }
        OnPropertyChanged(nameof(HasAnnouncedSheet));
    }

    /// <summary>Ouvre la fiche où le terme vient d'être écrit.</summary>
    [RelayCommand]
    private void OpenAnnounced()
    {
        if (AnnouncedSheet is { } sheet)
        {
            _opener.OpenSheet(sheet);
        }
    }

    /// <summary>Un nouveau brouillon : son terme repris de la recherche, et le lexique prêt si le terme n'est écrit nulle part.</summary>
    private DefinitionDraft NewDraft()
    {
        var (path, label) = SelectedFolder is { } chosen ? (chosen.Path, chosen.Label) : (string.Empty, string.Empty);
        var draft = new DefinitionDraft(this, PlacesFinder ?? FindPlaces, PlacesPause, Search.Trim())
        {
            Folder = path,
            FolderLabel = path.Length > 0 ? label : string.Empty,
            Sheets = _sheets is null ? null : LexiconSheets,
            Preview = _sheets is null ? null : PreviewLexicon,
            Exists = _sheets is null ? null : folderPath => _sheets.LexiconOf(folderPath) is { Succeeded: true, Value: not null },
        };
        draft.Choice = path.Length == 0 ? LexiconChoice.Root : LexiconChoice.Folder;
        return draft;
    }

    private IReadOnlyList<LexiconSheet> LexiconSheets() =>
        _sheets?.List() is { Succeeded: true } listed
            ? [.. listed.Value.Where(sheet => !sheet.Archived).OrderBy(sheet => sheet.Title, StringComparer.CurrentCultureIgnoreCase)
                .Select(sheet => new LexiconSheet(sheet.Id, LexiconText.Place(sheet.Title, sheet.Folder)))]
            : [];

    private LexiconInsertion? PreviewLexicon(LexiconTarget target, string term, string explanation, LexiconEntry? written) =>
        _sheets?.PreviewLexicon(target, term.Length > 0 ? term : "…", explanation, written) is { Succeeded: true } preview ? preview.Value : null;

    /// <summary>« Écrire et définir » : le terme s'écrit dans le lexique choisi, puis la définition s'y accroche.</summary>
    internal async Task CreateInLexiconAsync(DefinitionDraft draft)
    {
        if (_sheets is not { } sheets || draft.Target is not { } target || !draft.CanWriteLexicon())
        {
            return;
        }
        var term = draft.Term.Trim();
        var definition = new Definition(term, draft.Explanation.Trim()) { Everywhere = draft.IsMarkedEverywhere };
        var generation = _generation;
        draft.IsSaving = true;
        draft.Problem = null;
        var before = draft.Written;
        var (written, outcome) = await Task.Run(() => WriteAndDefine(sheets, target, definition, before)).ConfigureAwait(true);
        if (generation != _generation)
        {
            return;
        }
        draft.IsSaving = false;
        draft.Written = written ?? before;
        draft.Refused = Refusal.Of(outcome);
        if (!outcome.Succeeded)
        {
            draft.Problem = outcome.Error;
            return;
        }
        if (ReferenceEquals(Draft, draft))
        {
            CloseDraft();
        }
        Announcement = LexiconText.Created(term, outcome.Value.Where);
        AnnouncedSheet = outcome.Value.SheetId;
        OnPropertyChanged(nameof(HasAnnouncedSheet));
        await LoadAsync().ConfigureAwait(true);
    }

    /// <summary>Écrit le terme, puis y accroche la définition ; rend aussi la ligne écrite, si elle l'a été : refusée, la définition la retient.</summary>
    /// <param name="sheets">Les fiches.</param>
    /// <param name="target">Le lexique visé.</param>
    /// <param name="definition">La définition.</param>
    /// <param name="before">La ligne écrite par l'essai d'avant, à remplacer.</param>
    private (LexiconEntry? Written, Outcome<(string SheetId, string Where)> Outcome) WriteAndDefine(SheetUseCases sheets, LexiconTarget target, Definition definition, LexiconEntry? before)
    {
        var entry = sheets.WriteInLexicon(target, definition.Term, definition.Explanation, before);
        return entry.Succeeded
            ? (entry.Value.Line is null ? null : entry.Value, DefineIn(sheets, entry.Value.SheetId, definition))
            : (null, entry.ToRefusal<(string, string)>());
    }

    /// <summary>Relit la fiche où le terme vient d'être écrit, et y accroche la définition : sur sa ligne de lexique.</summary>
    private Outcome<(string SheetId, string Where)> DefineIn(SheetUseCases sheets, string sheetId, Definition definition)
    {
        var opened = sheets.Open(sheetId);
        if (!opened.Succeeded)
        {
            return opened.ToRefusal<(string, string)>();
        }
        var reading = SheetReading.Of(opened.Value, sheets);
        var taken = reading.Highlights.Select(highlight => (highlight.Start, highlight.End)).ToList();
        var found = DefinedWords.Find(reading.Map, [new DefinedTerm(sheetId, definition.Term)], taken)
            .Select(place => reading.AnchorAt(new TextPosition(place.Start, place.End)))
            .ToList();
        // Le terme peut être écrit ailleurs dans la fiche : la définition va sur sa ligne, celle que suivent « : » et l'explication.
        if ((found.FirstOrDefault(anchor => anchor.After.TrimStart().StartsWith(':')) ?? found.FirstOrDefault()) is not { } at)
        {
            return Outcome.Refused<(string, string)>(DefinitionsText.NoPlace(definition.Term), isRule: true);
        }
        var created = Create(new DefinitionPlace(sheetId, string.Empty, string.Empty, at), definition);
        return created.Succeeded
            ? Outcome.Of((sheetId, LexiconText.Place(opened.Value.Title, FolderLabelOf(opened.Value.Folder))))
            : created.ToRefusal<(string, string)>();
    }

    private static string FolderLabelOf(string folder) => folder.Replace("/", " › ", StringComparison.Ordinal);
}
