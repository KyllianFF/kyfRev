using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Shell;
using KyfRev.Rendering;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Ce dont a besoin un fichier ouvert d'ailleurs, autour de lui (rangée 35C).</summary>
/// <param name="Files">Les fichiers d'ailleurs, lus et écrits à leur place.</param>
/// <param name="Environment">L'environnement de l'écriture.</param>
/// <param name="Links">Les adresses web, ouvertes dans le navigateur.</param>
/// <param name="VersionsFolder">Où garder le texte tapé avant de recharger celui du disque, sur ce poste.</param>
public sealed record OutsideFileServices(OutsideFileUseCases Files, EditorEnvironment Environment, IExternalLinks Links, string VersionsFolder)
{
    /// <summary>Un coffre est ouvert : le fichier peut y entrer.</summary>
    public Func<bool> VaultOpen { get; init; } = () => false;

    /// <summary>Les dossiers du coffre ouvert, relatifs à <c>fiches/</c>.</summary>
    public Func<IReadOnlyList<string>> Folders { get; init; } = () => [];

    /// <summary>Le coffre ouvert est chiffré : le fichier n'y entre qu'en copie, l'original restant en clair où il est.</summary>
    public Func<bool> VaultEncrypted { get; init; } = () => false;

    /// <summary>Met le fichier dans le coffre : la source, le dossier, avec ses images, en note, déplacé.</summary>
    public Func<string, string?, bool, bool, bool, Outcome<OutsideFileAdded>>? Add { get; init; }

    /// <summary>Ouvre une fiche du coffre.</summary>
    public Action<string>? OpenSheet { get; init; }

    /// <summary>Ouvre un autre fichier d'ailleurs : un lien vers un <c>.md</c> de son dossier.</summary>
    public Action<string>? OpenOther { get; init; }

    /// <summary>
    /// Quitte la page affichée, celle du fichier, comme pour changer de vue (<see cref="LeavingFlow.DepartAsync"/>) : ce qui s'écrit
    /// s'enregistre, ou le message le dit. Vrai si l'on continue ; rien : la page finit seule.
    /// </summary>
    public Func<Task<bool>>? Leave { get; init; }

    /// <summary>Dit ce qui vient d'être fait, au bas de la fenêtre.</summary>
    public Action<string>? Tell { get; init; }

    /// <summary>Montre un fichier dans l'Explorateur.</summary>
    public Action<string> Reveal { get; init; } = _ => { };

    /// <summary>Le nom d'un dossier tel que l'Explorateur le montre (« Téléchargements »).</summary>
    public Func<string, string> FolderName { get; init; } = folder => System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(folder));
}

/// <summary>
/// Un fichier Markdown ouvert d'ailleurs (rangée 35C) : il se lit, ou s'écrit à sa place, avec les mêmes protections que dans
/// le coffre. Un bandeau dit qu'il n'est pas dans le coffre ; « Réviser » attend qu'il y soit, et rien de ce qui vit dans le
/// coffre (passages, définitions) ne s'y pose. Ses images et ses liens ne sortent pas de son dossier.
/// </summary>
public sealed partial class OutsideFilePageViewModel : ObservableObject, ILeaving
{
    /// <summary>En dessous, « Montrer dans l'Explorateur » passe sous « ⋯ », et l'aide des modes se raccourcit.</summary>
    public const double CompactBelow = 600;

    /// <summary>L'identifiant d'une fiche d'ailleurs, pour l'écriture : elle n'en a pas dans un coffre.</summary>
    internal const string SheetId = "ailleurs";

    private readonly OutsideFileServices _services;
    private Task? _loading;

    /// <summary>La page est quittée pour l'ajout au coffre, son texte enregistré ou laissé : ouvrir la fiche ne le redemande pas.</summary>
    private bool _left;

    /// <summary>Le fichier <paramref name="path"/>.</summary>
    public OutsideFilePageViewModel(string path, OutsideFileServices services)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(services);
        Path = System.IO.Path.GetFullPath(path);
        _services = services;
        AddFolders = [];
        IsLoading = true;
    }

    /// <summary>Son chemin complet.</summary>
    public string Path { get; }

    /// <summary>Son chemin, raccourci au milieu : « C:\Users\…\Téléchargements\cours-ospf.md ».</summary>
    public string ShownPath => Shorten(Path, _services.FolderName);

    /// <summary>Le fichier lu ; rien tant qu'il ne l'est pas.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(HasImages), nameof(ImagesLabel))]
    public partial OutsideFile? File { get; private set; }

    /// <summary>Son titre.</summary>
    public string Title => File?.Title ?? System.IO.Path.GetFileNameWithoutExtension(Path);

    /// <summary>Le fichier prêt à lire.</summary>
    [ObservableProperty]
    public partial SheetReading? Reading { get; private set; }

    /// <summary>Lecture en cours.</summary>
    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>Le fichier n'a pas pu être lu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    /// <summary>Un refus est affiché.</summary>
    public bool HasError => Error is not null;

    /// <summary>Un lien n'a pas pu être suivi, ou le fichier ajouté.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblem))]
    public partial string? Problem { get; private set; }

    /// <summary>Un problème est affiché.</summary>
    public bool HasProblem => Problem is not null;

    /// <summary>L'écriture du fichier ; rien en lecture.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWriting), nameof(IsReading), nameof(IsReadOn), nameof(IsWriteOn))]
    public partial SheetEditorViewModel? Editor { get; private set; }

    /// <summary>Le fichier s'écrit.</summary>
    public bool IsWriting => Editor is not null;

    /// <summary>Le fichier se lit.</summary>
    public bool IsReading => Editor is null;

    /// <summary>« Lire » est choisi ; le choisir revient à la lecture.</summary>
    public bool IsReadOn
    {
        get => IsReading;
        set
        {
            if (value && IsWriting)
            {
                _ = StopWritingAsync();
            }
            OnPropertyChanged();
        }
    }

    /// <summary>« Écrire » est choisi ; le choisir passe à l'écriture.</summary>
    public bool IsWriteOn
    {
        get => IsWriting;
        set
        {
            if (value && IsReading)
            {
                _ = StartWritingAsync();
            }
            OnPropertyChanged();
        }
    }

    /// <summary>La place manque : l'en-tête se resserre (« ⋯ », aide courte).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OnlyInVault))]
    public partial bool IsCompact { get; private set; }

    /// <summary>Ce qui attend le coffre, à côté des modes.</summary>
    public string OnlyInVault => IsCompact ? OutsideText.OnlyInVaultShort : OutsideText.OnlyInVault;

    /// <summary>La page a pris la largeur <paramref name="width"/> : l'en-tête se resserre en dessous de <see cref="CompactBelow"/>.</summary>
    public void FitWidth(double width) => IsCompact = width < CompactBelow;

    /// <summary>Aucun coffre n'est ouvert : la page offre de revenir à ce qui l'était.</summary>
    public Action? Close { get; init; }

    /// <summary>« Fermer ce fichier » se montre.</summary>
    public bool CanClose => Close is not null;

    /// <summary>Lit le fichier, ou le relit.</summary>
    [RelayCommand]
    public Task LoadAsync() => _loading ??= ReadAsync();

    private async Task ReadAsync()
    {
        try
        {
            IsLoading = true;
            var opened = await Task.Run(() => _services.Files.Open(Path)).ConfigureAwait(true);
            if (!opened.Succeeded)
            {
                Error = opened.Error;
                return;
            }
            Error = null;
            File = opened.Value;
            var sheet = SheetOf(opened.Value);
            var reading = await Task.Run(() => SheetReading.Of(sheet, ReadImage)).ConfigureAwait(true);
            Reading = reading;
        }
        finally
        {
            IsLoading = false;
            _loading = null;
        }
    }

    /// <summary>Une image de son dossier, et seulement une image.</summary>
    internal Outcome<byte[]> ReadImage(string relative) => _services.Files.ReadImage(Path, relative);

    /// <summary>
    /// Le fichier, vu comme une fiche : à la racine d'un coffre imaginaire qui serait son dossier. Ses liens et ses images y
    /// sont relatifs, et aucun ne remonte au-dessus.
    /// </summary>
    internal static OpenedSheet SheetOf(OutsideFile file) => new(
        SheetId,
        file.Title,
        file.Name,
        string.Empty,
        [],
        file.Body,
        file.FirstBodyLine,
        file.Fingerprint,
        null,
        file.ModifiedAt,
        NotReviewed,
        []);

    /// <summary>Un fichier d'ailleurs ne se révise pas : il est tenu pour une simple note, sans cycle.</summary>
    private static readonly ReviewState NotReviewed = new(ReviewStatus.Active, [], null, null, null, null, 0, false, null, false, false, null, false, 0, 0) { IsNote = true };

    /// <summary>Passe à l'écriture : le texte du disque, relu maintenant.</summary>
    [RelayCommand]
    private async Task StartWritingAsync()
    {
        if (Editor is not null)
        {
            return;
        }
        var opened = await Task.Run(() => _services.Files.Open(Path)).ConfigureAwait(true);
        if (!opened.Succeeded)
        {
            Problem = opened.Error;
            OnPropertyChanged(nameof(IsWriteOn));
            return;
        }
        File = opened.Value;
        Editor ??= new SheetEditorViewModel(SheetOf(opened.Value), new OutsideEditedFile(Path, _services.Files, _services.VersionsFolder), _services.Environment);
    }

    /// <summary>Revient à la lecture, une fois tout enregistré ; sinon, l'écriture reste, avec ce qui bloque.</summary>
    [RelayCommand]
    private async Task StopWritingAsync()
    {
        if (Editor is { } editor && await editor.FinishAsync().ConfigureAwait(true) && ReferenceEquals(Editor, editor))
        {
            Editor = null;
            await LoadAsync().ConfigureAwait(true);
        }
        OnPropertyChanged(nameof(IsReadOn));
        OnPropertyChanged(nameof(IsWriteOn));
    }

    /// <summary>Ctrl+E : de la lecture à l'écriture, et inversement.</summary>
    [RelayCommand]
    private Task ToggleWritingAsync() => IsWriting ? StopWritingAsync() : StartWritingAsync();

    /// <inheritdoc/>
    public async Task<bool> LeaveAsync() => _left || Editor is not { } editor || await editor.FinishAsync().ConfigureAwait(true);

    /// <inheritdoc/>
    public IReadOnlyList<Unsaved> Unsaved => !_left && Editor?.Remaining(UnsavedKind.OutsideFile, Title) is { } text ? [text] : [];

    /// <inheritdoc/>
    public void ReturnTo(Unsaved item) => Editor?.FocusText();

    /// <summary>Montre le fichier dans l'Explorateur.</summary>
    [RelayCommand]
    private void ShowInExplorer() => _services.Reveal(Path);

    /// <summary>
    /// Revient à ce qui était ouvert, sans coffre : la page se quitte comme toute autre (<see cref="ShellViewModel.Depart"/>), qui
    /// enregistre d'abord, et dit ce qui en empêche.
    /// </summary>
    [RelayCommand]
    private void CloseFile() => Close?.Invoke();

    /// <summary>Referme le problème affiché.</summary>
    [RelayCommand]
    private void DismissProblem() => Problem = null;

    /// <summary>Suit un lien : une adresse web dans le navigateur, un autre <c>.md</c> de son dossier ici ; rien d'autre.</summary>
    [RelayCommand]
    private void OpenLink(LinkTarget? target)
    {
        Problem = null;
        switch (target)
        {
            case ExternalLink external when !_services.Links.Open(external.Address):
                Problem = ReadingText.CannotOpenAddress;
                break;
            case SheetLink sheet:
                if (LinkedFile(sheet.Path) is { } linked && _services.OpenOther is { } open)
                {
                    open(linked);
                }
                else
                {
                    Problem = OutsideText.LinkOutside;
                }
                break;
        }
    }

    /// <summary>Le fichier <c>.md</c> de son dossier où mène un lien ; rien s'il en sort ou n'existe pas.</summary>
    internal string? LinkedFile(string relative)
    {
        if (relative.Contains(':', StringComparison.Ordinal) || relative.StartsWith('/') || relative.StartsWith('\\'))
        {
            return null;
        }
        var folder = System.IO.Path.GetDirectoryName(Path)!;
        var full = System.IO.Path.GetFullPath(System.IO.Path.Combine(folder, relative.Replace('/', System.IO.Path.DirectorySeparatorChar)));
        var inside = full.StartsWith(System.IO.Path.TrimEndingDirectorySeparator(folder) + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        return inside && full.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(full) ? full : null;
    }

    // ----- « Ajouter au coffre… » -----

    /// <summary>La fenêtre « Ajouter au coffre » est ouverte.</summary>
    [ObservableProperty]
    public partial bool IsAdding { get; private set; }

    /// <summary>Les dossiers où il peut aller : la racine, puis ceux du coffre.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<FolderChoice> AddFolders { get; private set; }

    /// <summary>Le dossier choisi.</summary>
    [ObservableProperty]
    public partial FolderChoice? AddFolder { get; set; }

    /// <summary>Le déplacer au lieu de le copier (copier, par défaut).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Copies))]
    public partial bool Moves { get; set; }

    /// <summary>Le copier : le choix par défaut.</summary>
    public bool Copies
    {
        get => !Moves;
        set => Moves = !value;
    }

    /// <summary>Copier aussi ses images.</summary>
    [ObservableProperty]
    public partial bool AddsImages { get; set; } = true;

    /// <summary>En faire une fiche de révision ; sinon, une note.</summary>
    [ObservableProperty]
    public partial bool AddsAsSheet { get; set; } = true;

    /// <summary>Il montre des images de son dossier.</summary>
    public bool HasImages => File is { Images.Length: > 0 };

    /// <summary>« Copier aussi ses 2 images (img/ospf-zones.png…) ».</summary>
    public string ImagesLabel => File is { } file ? OutsideText.WithImages(file.Images) : string.Empty;

    /// <summary>« L'original reste dans Téléchargements. »</summary>
    public string CopyHelp => OutsideText.CopyHelp(FolderShown);

    /// <summary>« Il quitte Téléchargements (une seule copie). » ; dans un coffre chiffré, pourquoi il ne peut qu'être copié.</summary>
    public string MoveHelp => CanMove ? OutsideText.MoveHelp(FolderShown) : OutsideText.MoveEncrypted;

    /// <summary>Il peut être déplacé : le coffre ouvert n'est pas chiffré.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MoveHelp))]
    public partial bool CanMove { get; private set; } = true;

    private string FolderShown => _services.FolderName(System.IO.Path.GetDirectoryName(Path)!);

    /// <summary>« Ajouter au coffre… » : la fenêtre, si un coffre est ouvert.</summary>
    [RelayCommand]
    private void RequestAdd()
    {
        if (!_services.VaultOpen() || _services.Add is null)
        {
            Problem = OutsideText.NoVault;
            return;
        }
        AddFolders = [new FolderChoice(string.Empty, OutsideText.RootFolder), .. _services.Folders().Select(folder => new FolderChoice(folder, folder.Replace("/", " › ", StringComparison.Ordinal)))];
        AddFolder = AddFolders[0];
        Moves = false;
        CanMove = !_services.VaultEncrypted();
        AddsImages = true;
        AddsAsSheet = true;
        IsAdding = true;
    }

    /// <summary>Referme la fenêtre sans rien faire.</summary>
    [RelayCommand]
    private void CancelAdd() => IsAdding = false;

    /// <summary>
    /// Ajoute le fichier au coffre, puis l'ouvre comme les autres ; déplacé, c'est l'original qui y entre. Ce qui s'écrit s'enregistre
    /// d'abord ; si c'est impossible, le message le dit, et « Revenir » referme la fenêtre sans rien ajouter.
    /// </summary>
    [RelayCommand]
    private async Task ConfirmAddAsync()
    {
        if (_services.Add is not { } add)
        {
            return;
        }
        if (!await (_services.Leave?.Invoke() ?? LeaveAsync()).ConfigureAwait(true))
        {
            IsAdding = false;
            return;
        }
        var (folder, images, note, moves) = (AddFolder?.Path, AddsImages && HasImages, !AddsAsSheet, Moves && CanMove);
        var added = await Task.Run(() => add(Path, string.IsNullOrEmpty(folder) ? null : folder, images, note, moves)).ConfigureAwait(true);
        IsAdding = false;
        if (!added.Succeeded)
        {
            Problem = added.Error;
            return;
        }
        var notice = moves ? OutsideText.AddedAndMoved(Title, FolderShown) : OutsideText.Added(Title);
        _left = true;
        _services.OpenSheet?.Invoke(added.Value.SheetId);
        _left = false;
        _services.Tell?.Invoke(notice);
    }

    /// <summary>Un chemin raccourci au milieu : le lecteur, « … », le dossier tel que l'Explorateur le nomme, le fichier.</summary>
    internal static string Shorten(string path, Func<string, string> folderName)
    {
        var folder = System.IO.Path.GetDirectoryName(path);
        var root = System.IO.Path.GetPathRoot(path) ?? string.Empty;
        if (folder is null || string.Equals(System.IO.Path.TrimEndingDirectorySeparator(folder), System.IO.Path.TrimEndingDirectorySeparator(root), StringComparison.OrdinalIgnoreCase))
        {
            return path;
        }
        var parent = System.IO.Path.GetDirectoryName(folder);
        var name = folderName(folder);
        var file = System.IO.Path.GetFileName(path);
        if (parent is null || string.Equals(System.IO.Path.TrimEndingDirectorySeparator(parent), System.IO.Path.TrimEndingDirectorySeparator(root), StringComparison.OrdinalIgnoreCase))
        {
            return System.IO.Path.Combine(root, name, file);
        }
        var first = parent[root.Length..].Split(System.IO.Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries)[0];
        var between = string.Equals(System.IO.Path.Combine(root, first), parent, StringComparison.OrdinalIgnoreCase) ? string.Empty : "…" + System.IO.Path.DirectorySeparatorChar;
        return string.Create(CultureInfo.InvariantCulture, $"{root}{first}{System.IO.Path.DirectorySeparatorChar}{between}{name}{System.IO.Path.DirectorySeparatorChar}{file}");
    }
}

/// <summary>Un dossier du coffre où ajouter un fichier.</summary>
/// <param name="Path">Relatif à <c>fiches/</c> ; vide : la racine.</param>
/// <param name="Label">Ce qu'en montre la liste (« Réseau › Routage »).</param>
public sealed record FolderChoice(string Path, string Label)
{
    /// <inheritdoc/>
    public override string ToString() => Label;
}

/// <summary>
/// L'écriture d'un fichier d'ailleurs (rangée 35C) : enregistré à sa place, sans historique ni images collées, qui vivent dans
/// le coffre. Avant de recharger la version du disque, le texte tapé est gardé sur ce poste.
/// </summary>
internal sealed class OutsideEditedFile(string path, OutsideFileUseCases files, string versionsFolder) : IEditedFile
{
    public EditingUseCases? Versions => null;

    public Outcome<SaveResult> Save(string body, string fingerprint, ulong session) => files.Save(path, body, fingerprint);

    public Outcome<string> AddImage(string name, ReadOnlyMemory<byte> content) => Outcome.Refused<string>(EditingText.NoImageOutside);

    public Task<Outcome<Done>> LetGoAsync(string body, string? known, bool mustKeep) => Task.Run(() => KeepAsVersion(body));

    /// <summary>Garde ce texte sur ce poste, dans un fichier daté.</summary>
    public Outcome<Done> KeepAsVersion(string body)
    {
        try
        {
            Directory.CreateDirectory(versionsFolder);
            var stamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture);
            var kept = System.IO.Path.Combine(versionsFolder, $"{System.IO.Path.GetFileNameWithoutExtension(path)} {stamp}.md");
            System.IO.File.WriteAllText(kept, body);
            return Outcome.Done();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Outcome.Refused<Done>(exception.Message);
        }
    }

    public Outcome<SaveResult> RestoreVersion(string name, string fingerprint) => Outcome.Refused<SaveResult>(EditingText.NoHistoryOutside);

    public Outcome<byte[]> ReadResource(string relative) => files.ReadImage(path, relative);

    public Outcome<IReadOnlyList<VaultSheet>> Sheets() => Outcome.Of<IReadOnlyList<VaultSheet>>([]);
}
