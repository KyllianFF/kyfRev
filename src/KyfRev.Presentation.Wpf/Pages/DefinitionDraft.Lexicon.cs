using CommunityToolkit.Mvvm.ComponentModel;
using KyfRev.Application.Text;
using KyfRev.Application.UseCases;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les textes du lexique (rangée 36D).</summary>
public static class LexiconText
{
    /// <summary>Le terme n'est écrit nulle part : kyfRev propose de l'écrire.</summary>
    public static string Offer(string term) => $"« {term} » n'est écrit dans aucune fiche. kyfRev peut l'écrire dans un lexique, et y accrocher la définition.";

    /// <summary>Le titre des choix.</summary>
    public const string Where = "Où l'écrire";

    /// <summary>La fiche « Lexique » du dossier filtré.</summary>
    public static string InFolder(string folder) => $"Fiche « Lexique » de {folder}";

    /// <summary>Elle n'existe pas encore.</summary>
    public const string InFolderNew = "Nouvelle, en simple note (hors révision) ; la définition, elle, se révise.";

    /// <summary>Elle existe déjà.</summary>
    public const string InFolderExisting = "Le terme s'y range à sa place ; la définition se révise.";

    /// <summary>La section d'une fiche choisie.</summary>
    public const string InSection = "Section « Lexique » d'une fiche";

    /// <summary>Où dans la fiche.</summary>
    public const string InSectionHelp = "À la fin de la fiche choisie, sous un titre « Lexique ».";

    /// <summary>Le choix de la fiche.</summary>
    public const string ChooseSheet = "Choisir une fiche";

    /// <summary>La fiche « Lexique » à la racine.</summary>
    public const string AtRoot = "Fiche « Lexique » à la racine du coffre";

    /// <summary>Le titre de l'aperçu.</summary>
    public const string PreviewTitle = "Ce qui sera écrit, à sa place dans l'ordre alphabétique";

    /// <summary>Le bouton qui écrit et définit.</summary>
    public const string WriteAndDefine = "Écrire et définir";

    /// <summary>Ce qui a été fait.</summary>
    public static string Created(string term, string where) => $"Définition de « {term} » ajoutée, écrite dans {where}.";

    /// <summary>Ouvrir la fiche où le terme est écrit.</summary>
    public const string Open = "Ouvrir";

    /// <summary>« Lexique (Biologie) », « Lexique », « Mitose ».</summary>
    public static string Place(string sheet, string folder) => folder.Length == 0 ? sheet : $"{sheet} ({folder})";
}

/// <summary>Où écrire un terme dans un lexique.</summary>
public enum LexiconChoice
{
    /// <summary>La fiche « Lexique » du dossier filtré.</summary>
    Folder,

    /// <summary>La section « Lexique » d'une fiche choisie.</summary>
    Section,

    /// <summary>La fiche « Lexique » à la racine du coffre.</summary>
    Root,
}

/// <summary>Une fiche que l'on peut choisir pour y écrire une section « Lexique ».</summary>
/// <param name="Id">Son identifiant.</param>
/// <param name="Label">Son titre, et son dossier.</param>
public sealed record LexiconSheet(string Id, string Label)
{
    /// <inheritdoc/>
    public override string ToString() => Label;
}

/// <summary>
/// Un mot écrit nulle part (rangée 36D) : au lieu du refus, la définition propose d'écrire le mot dans un lexique et de s'y
/// accrocher. Rien n'est écrit avant « Écrire et définir » ; la ligne écrite se montre d'abord, à sa place.
/// </summary>
public sealed partial class DefinitionDraft
{
    private int _previewRequest;

    /// <summary>Le dossier filtré dans la vue, où la fiche « Lexique » est proposée d'abord ; vide : tout le coffre.</summary>
    public string Folder { get; init; } = string.Empty;

    /// <summary>Son nom, tel que la vue le montre.</summary>
    public string FolderLabel { get; init; } = string.Empty;

    /// <summary>Les fiches pour une section « Lexique » ; aucune : le lexique n'est pas proposé.</summary>
    internal Func<IReadOnlyList<LexiconSheet>>? Sheets { get; init; }

    /// <summary>Ce que l'écriture donnerait ; rien : le lexique n'est pas proposé.</summary>
    internal Func<LexiconTarget, string, string, LexiconEntry?, LexiconInsertion?>? Preview { get; init; }

    /// <summary>
    /// La ligne que cette définition a déjà écrite dans un lexique, quand elle n'a pas pu s'y accrocher : l'essai suivant la
    /// remplace, au lieu d'écrire le terme une fois de plus. Rien tant qu'elle n'a rien écrit.
    /// </summary>
    internal LexiconEntry? Written { get; set; }

    /// <summary>Le lexique se propose : le terme n'est écrit nulle part, et la vue sait écrire.</summary>
    public bool OffersLexicon => HasNoPlace && Preview is not null;

    /// <summary>Un dossier est filtré : sa fiche « Lexique » est proposée.</summary>
    public bool HasFolder => Folder.Length > 0;

    /// <summary>« Fiche « Lexique » de Biologie ».</summary>
    public string FolderChoiceLabel => LexiconText.InFolder(FolderLabel);

    /// <summary>« « Apoptose » n'est écrit dans aucune fiche… ».</summary>
    public string LexiconOffer => LexiconText.Offer(Searched ?? Term.Trim());

    /// <summary>Le choix fait.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WritesInFolder), nameof(WritesInSection), nameof(WritesAtRoot))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial LexiconChoice Choice { get; set; }

    /// <summary>La fiche « Lexique » du dossier.</summary>
    public bool WritesInFolder
    {
        get => Choice == LexiconChoice.Folder;
        set => Choose(value, LexiconChoice.Folder);
    }

    /// <summary>La section « Lexique » d'une fiche.</summary>
    public bool WritesInSection
    {
        get => Choice == LexiconChoice.Section;
        set => Choose(value, LexiconChoice.Section);
    }

    /// <summary>La fiche « Lexique » à la racine.</summary>
    public bool WritesAtRoot
    {
        get => Choice == LexiconChoice.Root;
        set => Choose(value, LexiconChoice.Root);
    }

    /// <summary>La fiche « Lexique » du dossier existe déjà.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FolderChoiceHelp))]
    public partial bool FolderHasLexicon { get; private set; }

    /// <summary>Ce que deviendra la fiche « Lexique » du dossier.</summary>
    public string FolderChoiceHelp => FolderHasLexicon ? LexiconText.InFolderExisting : LexiconText.InFolderNew;

    /// <summary>Les fiches qu'on peut choisir pour une section « Lexique ».</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LexiconSheet> SectionSheets { get; private set; } = [];

    /// <summary>La fiche choisie pour une section « Lexique ».</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial LexiconSheet? SectionSheet { get; set; }

    /// <summary>Ce qui sera écrit : le titre, le terme d'avant, le nouveau, celui d'après.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<LexiconPreviewLine> PreviewLines { get; private set; } = [];

    /// <summary>Le bouton : « Écrire et définir » quand le terme sera écrit, sinon « Enregistrer ».</summary>
    public string SaveLabel => OffersLexicon ? LexiconText.WriteAndDefine : DefinitionsText.Save;

    /// <summary>Le lexique visé ; rien tant qu'une section n'a pas sa fiche.</summary>
    public LexiconTarget? Target => Choice switch
    {
        LexiconChoice.Folder when HasFolder => new LexiconTarget(Folder),
        LexiconChoice.Section => SectionSheet is { } sheet ? new LexiconTarget(string.Empty, sheet.Id) : null,
        LexiconChoice.Root => new LexiconTarget(string.Empty),
        _ => null,
    };

    /// <summary>Le lexique peut s'écrire : un terme, une explication, un lexique.</summary>
    internal bool CanWriteLexicon() => !IsSaving && OffersLexicon && Term.Trim().Length > 0 && Explanation.Trim().Length > 0 && Target is not null;

    private void Choose(bool chosen, LexiconChoice choice)
    {
        if (chosen)
        {
            Choice = choice;
        }
    }

    /// <summary>Le terme vient d'être cherché : s'il n'est écrit nulle part, le lexique se prépare.</summary>
    private void OfferLexicon()
    {
        OnPropertyChanged(nameof(OffersLexicon));
        OnPropertyChanged(nameof(LexiconOffer));
        OnPropertyChanged(nameof(SaveLabel));
        SaveCommand.NotifyCanExecuteChanged();
        if (!OffersLexicon)
        {
            PreviewLines = [];
            return;
        }
        if (SectionSheets.Count == 0 && Sheets is { } sheets)
        {
            SectionSheets = sheets();
        }
        _ = RefreshPreviewAsync();
    }

    /// <summary>L'aperçu se refait à chaque changement ; seule la dernière demande compte.</summary>
    internal async Task RefreshPreviewAsync()
    {
        var request = ++_previewRequest;
        if (!OffersLexicon || Preview is not { } preview || Target is not { } target)
        {
            PreviewLines = [];
            return;
        }
        var (term, explanation, written) = (Term.Trim(), Explanation.Trim(), Written);
        var folder = HasFolder ? new LexiconTarget(Folder) : null;
        var (insertion, exists) = await Task.Run(() => (preview(target, term, explanation, written), folder is not null && Exists?.Invoke(folder.Folder) == true)).ConfigureAwait(true);
        if (request == _previewRequest)
        {
            PreviewLines = insertion?.Around ?? [];
            FolderHasLexicon = exists;
        }
    }

    /// <summary>Dit si la fiche « Lexique » de ce dossier existe déjà.</summary>
    internal Func<string, bool>? Exists { get; init; }

    partial void OnChoiceChanged(LexiconChoice value) => _ = RefreshPreviewAsync();

    partial void OnSectionSheetChanged(LexiconSheet? value) => _ = RefreshPreviewAsync();
}
