using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using KyfRev.Application.UseCases;
using KyfRev.Domain.Reviews;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Printing;
using KyfRev.Presentation.Wpf.Schemas;
using KyfRev.Presentation.Wpf.Shell;
using Microsoft.Win32;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Vue « Schémas réseau » : un îlot web, et ce qu'il faut pour qu'il parle au coffre. L'îlot vit avec cette vue, pas avec son
/// affichage : quitter l'onglet le garde ouvert, et y revenir ne relance pas le moteur web. Il se ferme avec elle, quand les
/// entrées du menu changent (un coffre verrouillé, un autre coffre, le module coupé). Un schéma s'imprime par la fenêtre
/// « Imprimer » de l'application, posée sur l'îlot.
/// </summary>
public sealed partial class SchemasPageViewModel : ObservableObject, ILeaving, IDisposable
{
    private readonly SchemaUseCases _schemas;
    private readonly IFolderPicker _folders;
    private readonly IReviewOpener _opener;
    private Action? _back;
    private Action<ReviewRecall>? _memoryOutcome;
    private ReviewRecall? _memoryRecall;
    private bool _disposed;
    private TaskCompletionSource<string?>? _printing;

    /// <summary>La vue d'un module, sur ses cas d'usage.</summary>
    /// <param name="schemas">Les cas d'usage du module.</param>
    /// <param name="folders">Le choix d'un dossier d'export.</param>
    /// <param name="opener">Ouvre une fiche qui cite un schéma.</param>
    /// <param name="webDataFolder">Le dossier de données du moteur web.</param>
    /// <param name="printing">Les imprimantes ; sans elles, la fenêtre « Imprimer » montre l'aperçu mais n'imprime pas.</param>
    public SchemasPageViewModel(SchemaUseCases schemas, IFolderPicker folders, IReviewOpener opener, string webDataFolder, IPrintService? printing = null)
    {
        _schemas = schemas;
        _folders = folders;
        _opener = opener;
        WebDataFolder = webDataFolder;
        FinishIsland = () => Island is { IsDisposed: false } island ? island.FinishAsync() : Task.FromResult(true);
        Print = new PrintViewModel(printing);
        // Fermée sans imprimer : l'îlot l'apprend aussi (rien à dire).
        Print.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PrintViewModel.IsOpen) && !Print.IsOpen)
            {
                _printing?.TrySetResult(null);
            }
        };
    }

    /// <summary>La fenêtre « Imprimer » de l'application, ouverte sur l'image d'un schéma.</summary>
    public PrintViewModel Print { get; }

    /// <summary>Le dossier de données du moteur web.</summary>
    public string WebDataFolder { get; }

    /// <summary>Le moteur web n'a pas pu démarrer : l'îlot ne peut pas s'ouvrir.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblem))]
    public partial string? Problem { get; set; }

    /// <summary>Un problème est affiché.</summary>
    public bool HasProblem => Problem is not null;

    /// <summary>Demande le fichier à importer ; à défaut, le dialogue de Windows.</summary>
    internal Func<string?> PickSchemaFile { get; set; } = AskFile;

    /// <summary>Demande la configuration à joindre à un équipement (35B) ; à défaut, le dialogue de Windows.</summary>
    internal Func<string?> PickConfigFile { get; set; } = AskConfigFile;

    /// <summary>Demande l'image à poser sur un schéma (37C) ; à défaut, le dialogue de Windows.</summary>
    internal Func<string?> PickImageFile { get; set; } = AskImageFile;

    /// <summary>Le schéma à ouvrir dans l'éditeur, demandé depuis une fiche ; l'îlot le prend en charge.</summary>
    [ObservableProperty]
    public partial SchemaOpening? ToOpen { get; set; }

    /// <summary>Finit ce qui est en cours dans l'îlot ouvert (<see cref="SchemaIsland.FinishAsync"/>) ; rien quand l'îlot n'est pas ouvert.</summary>
    internal Func<Task<bool>> FinishIsland { get; set; }

    /// <summary>L'îlot ouvert pour cette vue, affiché ou non ; la vue l'ouvre la première fois qu'elle s'affiche.</summary>
    internal SchemaIsland? Island { get; private set; }

    /// <summary>L'îlot de cette vue : celui qui est déjà ouvert, sinon un nouveau, qui démarre dès qu'il est posé dans une fenêtre.</summary>
    internal SchemaIsland TakeIsland()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Island is not { IsDisposed: false })
        {
            Island = new SchemaIsland(Bridge(), WebDataFolder);
        }
        return Island;
    }

    /// <summary>Ferme l'îlot : le moteur web s'est arrêté, ou la vue n'en a plus besoin. La vue en ouvrira un autre.</summary>
    internal void CloseIsland()
    {
        // Un îlot fermé en pleine présentation ne dira plus de la quitter : la fenêtre revient d'elle-même.
        Present?.Invoke(false);
        Editing?.Invoke(false);
        Island?.Dispose();
        Island = null;
    }

    /// <summary>La vue ne sert plus (ses entrées du menu ont été remplacées) : son îlot se ferme.</summary>
    public void Dispose()
    {
        _disposed = true;
        Assistant?.Dispose();
        Print.Close();
        CloseIsland();
    }

    /// <summary>
    /// Ouvre la fenêtre « Imprimer » sur l'image d'un schéma, sous son titre. Rend, une fois la fenêtre fermée, ce qu'il faut dire
    /// du travail parti, ou rien s'il n'est pas parti. Une image illisible est refusée comme un appel mal formé.
    /// </summary>
    /// <param name="title">Le titre du schéma.</param>
    /// <param name="png">Son image PNG.</param>
    internal Task<string?> PrintPictureAsync(string title, byte[] png) => PrintPagesAsync(title, [new PrintedSheet(title, png)], 1);

    /// <summary>
    /// Ouvre la fenêtre « Imprimer » sur les pages d'un schéma, une image par feuille, chacune sous son titre, l'aperçu sur la
    /// feuille <paramref name="shown"/>. Rend, une fois la fenêtre fermée, ce qu'il faut dire du travail parti, ou rien s'il
    /// n'est pas parti. Une image illisible est refusée comme un appel mal formé : rien ne s'ouvre.
    /// </summary>
    /// <param name="title">Le titre du schéma, donné au travail d'impression.</param>
    /// <param name="sheets">Les pages, dans l'ordre des onglets.</param>
    /// <param name="shown">La feuille de la page montrée, à partir de 1.</param>
    internal Task<string?> PrintPagesAsync(string title, IReadOnlyList<PrintedSheet> sheets, int shown)
    {
        var pictures = sheets.Select(sheet => new PrintPicture(sheet.Title, Decode(sheet.Png))).ToList();
        // Une fenêtre déjà ouverte pour une autre image : celle-là n'imprimera pas.
        _printing?.TrySetResult(null);
        var done = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _printing = done;
        Print.Printed = said => done.TrySetResult(said);
        Print.OpenPictures(title, pictures, shown);
        return done.Task;
    }

    private static BitmapFrame Decode(byte[] png)
    {
        try
        {
            using var stream = new MemoryStream(png);
            var picture = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            picture.Freeze();
            return picture;
        }
        catch (Exception exception) when (exception is NotSupportedException or FileFormatException)
        {
            throw new ArgumentException(SchemaText.BadCall, exception);
        }
    }

    /// <summary>
    /// Avant le verrouillage : le champ où l'on écrivait dans l'éditeur s'applique, et le schéma s'enregistre. Faux s'il n'a pas pu
    /// l'être (refusé, modifié ailleurs, ou l'îlot n'a pas répondu) : le coffre reste alors ouvert, et <see cref="Unsaved"/> le
    /// nomme. Vrai quand l'îlot n'est pas ouvert.
    /// </summary>
    public async Task<bool> LeaveAsync()
    {
        // Retenu avant : l'îlot dont le moteur s'arrête en chemin quitte la vue, et c'est le sien qui n'est pas enregistré.
        var island = Island;
        var done = await FinishIsland().ConfigureAwait(true);
        // Sans îlot pour le dire, ce qui a échoué n'a pas de nom ; il est quand même là.
        Unsaved = done ? [] : [island?.Remaining ?? new Unsaved(UnsavedKind.Schema, string.Empty, UnsavedCause.Refused)];
        return done;
    }

    /// <inheritdoc/>
    public IReadOnlyList<Unsaved> Unsaved { get; private set; } = [];

    /// <inheritdoc/>
    public void ReturnTo(Unsaved item) => Island?.TakeFocus();

    /// <summary>Le pont vers le coffre, pour un îlot.</summary>
    internal SchemaBridge Bridge() => new(_schemas, _folders, () => PickSchemaFile(), _opener.OpenSheet, EditorClosed, CopyImage, PrintPagesAsync, IsEncrypted, () => PickConfigFile(), LinkedSheetsAsync, DossierAsync)
    {
        SheetsAbout = SheetsAboutAsync,
        MemoryOutcome = recall => _memoryRecall = recall,
        OpenSheetAt = (sheet, start, end) => _opener.OpenSheetAt(sheet, start, end),
        PickImage = () => PickImageFile(),
        Present = Present,
        Editing = Editing,
        Assistant = Assistant,
    };

    /// <summary>L'assistant de la revue d'un schéma (rangée 47C) ; rien : la revue ne montre que ce que l'éditeur calcule.</summary>
    public SchemaAssistantViewModel? Assistant { get; init; }

    /// <summary>Les fiches du coffre, pour « Fiches qui en parlent » (34D) ; rien : la liste reste vide.</summary>
    public SheetUseCases? Sheets { get; init; }

    /// <summary>Les fiches où un équipement est marqué, cherchées hors du fil de l'interface.</summary>
    internal async Task<IReadOnlyList<DeviceSheet>> SheetsAboutAsync(string schemaId, string deviceId)
    {
        if (Sheets is not { } sheets)
        {
            return [];
        }
        return await Task.Run(() => DeviceSheets.Find(_schemas, sheets, schemaId, deviceId)).ConfigureAwait(true);
    }

    /// <summary>Ce qui copie l'image d'un schéma : le presse-papiers de Windows, sauf dans les essais.</summary>
    internal Action<byte[]> CopyImage { get; init; } = ToClipboard;

    /// <summary>
    /// Le mode présentation d'un schéma (53B) : la fenêtre passe en plein écran, sans barre de titre ni menu, puis revient comme
    /// elle était. Rien : le schéma se présente dans la fenêtre telle qu'elle est.
    /// </summary>
    public Action<bool>? Present { get; init; }

    /// <summary>
    /// L'éditeur ouvert ou fermé (rangée 54, N1) : la fenêtre replie son menu pendant qu'un schéma se modifie, puis le rend.
    /// Rien : la fenêtre ne change pas.
    /// </summary>
    public Action<bool>? Editing { get; init; }

    /// <summary>Dit si le coffre ouvert est chiffré : l'îlot prévient alors que ce qui sort d'un schéma est en clair. Rien : il ne prévient pas.</summary>
    public Func<bool>? IsEncrypted { get; init; }

    /// <summary>Met une image PNG dans le presse-papiers ; une image illisible est refusée comme un appel mal formé.</summary>
    private static void ToClipboard(byte[] png)
    {
        try
        {
            using var stream = new System.IO.MemoryStream(png);
            var picture = System.Windows.Media.Imaging.BitmapFrame.Create(stream, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            picture.Freeze();
            System.Windows.Clipboard.SetImage(picture);
        }
        catch (Exception exception) when (exception is NotSupportedException or System.IO.FileFormatException or System.Runtime.InteropServices.ExternalException)
        {
            throw new InvalidOperationException(Schemas.SchemaText.ClipboardBusy, exception);
        }
    }

    /// <summary>Ouvre l'éditeur sur un schéma ; le fermer revient d'où l'on vient.</summary>
    /// <param name="id">Le schéma.</param>
    /// <param name="back">Revient à la vue d'où il a été ouvert.</param>
    internal void OpenFrom(string id, Action back) => OpenFrom(new SchemaOpening(id), back);

    /// <summary>
    /// Ouvre l'îlot sur un schéma, comme demandé (un équipement choisi, le dépannage, la reconstruction de mémoire) ; le fermer
    /// revient d'où l'on vient.
    /// </summary>
    /// <param name="opening">Ce qui est demandé.</param>
    /// <param name="back">Revient à la vue d'où il a été ouvert.</param>
    /// <param name="outcome">
    /// L'issue d'une reconstruction de mémoire (34C), pour la révision de la fiche : appelée une fois revenu à elle, si une issue
    /// a été choisie. Rien : l'issue ne s'écrit nulle part.
    /// </param>
    internal void OpenFrom(SchemaOpening opening, Action back, Action<ReviewRecall>? outcome = null)
    {
        _back = back;
        _memoryOutcome = outcome;
        _memoryRecall = null;
        ToOpen = opening;
    }

    /// <summary>L'éditeur fermé : retour à la vue d'où il a été ouvert, puis l'issue d'une reconstruction, s'il y en a une.</summary>
    private void EditorClosed()
    {
        Present?.Invoke(false);
        Editing?.Invoke(false);
        var (back, outcome, recall) = (_back, _memoryOutcome, _memoryRecall);
        (_back, _memoryOutcome, _memoryRecall) = (null, null, null);
        back?.Invoke();
        if (outcome is not null && recall is { } chosen)
        {
            outcome(chosen);
        }
    }

    private static string? AskFile()
    {
        var dialog = new OpenFileDialog { Title = SchemaText.ChooseFile, Filter = SchemaText.FileFilter };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private static string? AskConfigFile()
    {
        var dialog = new OpenFileDialog { Title = SchemaText.ChooseConfig, Filter = SchemaText.ConfigFilter };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    private static string? AskImageFile()
    {
        var dialog = new OpenFileDialog { Title = SchemaText.ChooseImage, Filter = SchemaText.ImageFilter };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }
}
