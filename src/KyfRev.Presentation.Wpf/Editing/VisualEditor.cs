using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KyfRev.Application;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Extensions;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;
using KyfRev.Presentation.Wpf.Schemas;
using KyfRev.Rendering.Diagrams;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace KyfRev.Presentation.Wpf.Editing;

/// <summary>
/// Le texte mis en forme, qui se modifie à sa place : ProseMirror dans WebView2. La page ne vient que de
/// l'application, ne navigue nulle part, n'a ni outils de développement ni objet de l'hôte, et ne parle que par
/// le bus de messages. Une fiche piégée n'y exécute rien : son HTML n'est que du texte.
/// </summary>
internal sealed class VisualEditor : UserControl, IEditorSurface, IDisposable
{
    /// <summary>La page servie : un nom réservé, qui ne mène à rien hors de l'application.</summary>
    internal const string Host = "editeur.kyfrev.invalid";

    private const string StartAddress = $"https://{Host}/index.html";
    private const string ResourcePrefix = "kyfrev-web/";
    private const string SecurityPolicy = "default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

    private static readonly TimeSpan SyncPatience = TimeSpan.FromSeconds(2);

    /// <summary>Les variables d'environnement qui ouvriraient un port de débogage ou changeraient de moteur.</summary>
    private static readonly string[] NeutralizedVariables =
    [
        "WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS",
        "WEBVIEW2_BROWSER_EXECUTABLE_FOLDER",
        "WEBVIEW2_USER_DATA_FOLDER",
        "WEBVIEW2_RELEASE_CHANNEL_PREFERENCE",
        "WEBVIEW2_PIPE_FOR_SCRIPT_DEBUGGER",
        "WEBVIEW2_WAIT_FOR_SCRIPT_DEBUGGER",
    ];

    private static readonly (string Variable, string Resource)[] ThemeColors =
    [
        ("--fond", "Kyf.Brush.Background"),
        ("--surface", "Kyf.Brush.Surface"),
        ("--surface-2", "Kyf.Brush.SurfaceAlt"),
        ("--bordure", "Kyf.Brush.Divider"),
        ("--texte", "Kyf.Brush.Text"),
        ("--texte-secondaire", "Kyf.Brush.TextSecondary"),
        ("--actif-fond", "Kyf.Brush.NavigationActiveBackground"),
        ("--actif-texte", "Kyf.Brush.NavigationActiveText"),
        ("--pastille-fond", "Kyf.Brush.PillPassageBackground"),
        ("--pastille-texte", "Kyf.Brush.PillPassageText"),
        ("--lien", "Kyf.Brush.Link"),
        ("--principale", "Kyf.Brush.Primary"),
        ("--focus", "Kyf.Brush.Focus"),
        ("--selection", "Kyf.Brush.Selection"),
        ("--sur-selection", "Kyf.Brush.OnSelection"),
        ("--surlignage", "Kyf.Brush.Highlight"),
        ("--surlignage-actif", "Kyf.Brush.HighlightActive"),
        ("--retard", "Kyf.Brush.Critical"),
        ("--avertissement", "Kyf.Brush.Warning"),
        ("--avertissement-fond", "Kyf.Brush.WarningBackground"),
        ("--succes", "Kyf.Brush.Success"),
        ("--repere-rappel", "Kyf.Brush.MarkerReminder"),
        ("--repere-passage", "Kyf.Brush.MarkerPassage"),
        ("--pastille-fiche-fond", "Kyf.Brush.PillSheetBackground"),
        ("--pastille-passage-fond", "Kyf.Brush.PillPassageBackground"),
        ("--tableau-sobre-bande", "Kyf.Brush.TableSoberBand"),
        ("--tableau-foret-entete", "Kyf.Brush.TableForestHeader"),
        ("--tableau-foret-entete-texte", "Kyf.Brush.TableForestHeaderText"),
        ("--tableau-foret-bande", "Kyf.Brush.TableForestBand"),
        ("--tableau-foret-trait", "Kyf.Brush.TableForestLine"),
        ("--tableau-ambre-entete", "Kyf.Brush.TableAmberHeader"),
        ("--tableau-ambre-entete-texte", "Kyf.Brush.TableAmberHeaderText"),
        ("--tableau-ambre-bande", "Kyf.Brush.TableAmberBand"),
        ("--tableau-ambre-trait", "Kyf.Brush.TableAmberLine"),
        ("--tableau-ardoise-entete", "Kyf.Brush.TableSlateHeader"),
        ("--tableau-ardoise-entete-texte", "Kyf.Brush.TableSlateHeaderText"),
        ("--tableau-ardoise-bande", "Kyf.Brush.TableSlateBand"),
        ("--tableau-ardoise-trait", "Kyf.Brush.TableSlateLine"),
        ("--tableau-prune-entete", "Kyf.Brush.TablePlumHeader"),
        ("--tableau-prune-entete-texte", "Kyf.Brush.TablePlumHeaderText"),
        ("--tableau-prune-bande", "Kyf.Brush.TablePlumBand"),
        ("--tableau-prune-trait", "Kyf.Brush.TablePlumLine"),
        ("--tableau-encre-entete", "Kyf.Brush.TableInkHeader"),
        ("--tableau-encre-entete-texte", "Kyf.Brush.TableInkHeaderText"),
        ("--tableau-encre-bande", "Kyf.Brush.TableInkBand"),
        ("--tableau-encre-trait", "Kyf.Brush.TableInkLine"),
    ];

    private const string VaultResources = "/coffre/";

    /// <summary>Un fichier du coffre ouvert seul ne peut rien : ni script, ni requête, ni formulaire.</summary>
    private const string VaultPolicy = "default-src 'none'; img-src data:; style-src 'unsafe-inline'; sandbox";

    private static readonly DependencyProperty ThemeProbeProperty = DependencyProperty.Register(
        "ThemeProbe", typeof(Brush), typeof(VisualEditor), new PropertyMetadata(null, (sender, _) => ((VisualEditor)sender).QueueTheme()));

    /// <summary>Un seul par fil : l'objet COM ne se partage pas entre deux fils d'interface.</summary>
    [ThreadStatic]
    private static Task<CoreWebView2Environment>? _environment;

    private readonly WebView2 _view = new();
    private readonly Image _snapshot = new() { Visibility = Visibility.Collapsed, Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
    private readonly string _dataFolder;
    // La fiche que l'éditeur sert : inconnue tant qu'il n'est qu'une réserve, préparée d'avance.
    private Func<string, Outcome<byte[]>>? _readResource;
    private string _folder = string.Empty;
    private ISpelling? _spelling;
    private readonly Queue<EditorRequest> _pending = new();
    private readonly Dictionary<int, TaskCompletionSource> _syncs = [];
    private readonly Dictionary<int, TaskCompletionSource<bool>> _excerpts = [];
    private bool _ready;
    private bool _stale;
    private bool _themeQueued;
    private int _lastSync;

    /// <summary>
    /// La page n'a rien dit pendant toute l'attente de son texte, ni depuis : elle est sans doute figée, et ne rendrait pas non
    /// plus son image. Le premier mot d'elle, quel qu'il soit, l'efface. Cela ne dispense jamais d'attendre son texte : une page
    /// lente, prise par un gros collage, se tait de même, puis le donne.
    /// </summary>
    private bool _silent;

    /// <summary>Compte ce que la page a dit : une page lente, qui parle sans encore donner son texte, n'est pas figée.</summary>
    private int _heard;

    /// <summary>La dernière demande du texte partie avant la dernière insertion ; rien quand un texte reçu la comprend.</summary>
    private int? _syncBeforeEdit;

    /// <summary>Les textes envoyés à la page qu'elle n'a pas encore pris : d'ici là, le sien est celui d'avant.</summary>
    private int _loading;

    /// <summary>La dernière demande du texte partie avant le dernier envoi d'un texte à la page.</summary>
    private int _syncBeforeLoad;
    private bool _covered;
    private bool _configured;
    private bool _disposed;
    private bool _textShown;
    private bool _focusAsked;
    private bool _heldBack;
    private bool _awaitsAnchor;
    private bool _textWaits;
    private int _lastAnchor;
    private readonly Dictionary<int, TaskCompletionSource<AnchorEvent>> _anchors = [];
    private readonly DispatcherTimer _patience = new() { Interval = TextPatience };

    public VisualEditor(string folder, Func<string, Outcome<byte[]>> readResource, ISpelling spelling, string dataFolder)
        : this(dataFolder)
    {
        Adopt(folder, readResource, spelling);
    }

    /// <summary>
    /// Un éditeur de réserve : son moteur s'ouvre et sa page se charge sans fiche, pour être prêts quand l'écriture
    /// commence. <see cref="Adopt"/> lui donne sa fiche.
    /// </summary>
    internal VisualEditor(string dataFolder)
    {
        _dataFolder = dataFolder;
        Text = string.Empty;
        Focusable = false;
        IsTabStop = false;
        System.Windows.Automation.AutomationProperties.SetAutomationId(_view, "VisualText");
        System.Windows.Automation.AutomationProperties.SetName(_view, EditingText.VisualText);
        _snapshot.MouseLeftButtonDown += (_, _) => SnapshotClicked?.Invoke(this, EventArgs.Empty);
        // Le moteur a sa propre fenêtre, toujours au premier plan : il reste caché tant qu'il n'a pas son texte, pour que la
        // fiche lue reste à l'écran d'ici là, sans blanc entre les deux. S'il tarde, il se montre quand même.
        Park();
        _patience.Tick += (_, _) =>
        {
            GaveUpWaiting = !_textShown;
            _heldBack = false;
            _awaitsAnchor = false;
            ShowText();
        };
        var ground = new Grid { Children = { _view, _snapshot } };
        ground.SetResourceReference(Panel.BackgroundProperty, "Kyf.Brush.Background");
        Content = ground;
        SetResourceReference(ThemeProbeProperty, "Kyf.Brush.Text");
        SetResourceReference(ComfortProbeProperty, ReadingComfort.ResourceKey);
        Loaded += OnLoaded;
    }

    /// <inheritdoc/>
    public event EventHandler? TextEdited;

    /// <inheritdoc/>
    public event EventHandler<EditorTools>? ToolsChanged;

    /// <inheritdoc/>
    public event EventHandler<LinkInput?>? LinkInputChanged;

    /// <inheritdoc/>
    public event EventHandler<LinkQuestion>? LinkAsked;

    /// <inheritdoc/>
    public event EventHandler<FormulaQuestion>? FormulaAsked;

    /// <inheritdoc/>
    public event EventHandler<DiagramQuestion>? DiagramAsked;

    /// <inheritdoc/>
    public event EventHandler? SaveAsked;

    /// <inheritdoc/>
    public event EventHandler? ExerciseSettingsAsked;

    /// <inheritdoc/>
    public event EventHandler<Key>? ListKeyPressed;

    /// <summary>« Masquer des zones… » est demandé sur une image du coffre, au clic droit.</summary>
    public event EventHandler<ImageMasksQuestion>? ImageMasksAsked;

    /// <summary>Ctrl+molette dans le texte : un cran de zoom de la fiche en plus (1) ou en moins (-1).</summary>
    public event EventHandler<int>? ZoomAsked;

    /// <summary>Une image est collée ou déposée ; sans contenu, elle est trop lourde.</summary>
    public event Action<string, byte[]?, int?>? ImageDropped;

    /// <summary>Le moteur n'a pas pu démarrer, ou s'est arrêté.</summary>
    public event EventHandler<string>? Failed;

    /// <summary>L'éditeur n'a pas démarré faute de moteur WebView2 sur l'ordinateur.</summary>
    public bool MissesEngine { get; private set; }

    /// <summary>Un processus du moteur s'est arrêté puis a été relancé par WebView2 (le GPU, un utilitaire) : la page continue.</summary>
    public event EventHandler<string>? Restarted;

    /// <summary>Un clic sur l'image du texte, pendant qu'un volet le recouvre.</summary>
    public event EventHandler? SnapshotClicked;

    /// <summary>La page est prête et a reçu ce qu'elle attendait.</summary>
    public bool IsReady => _ready;

    /// <inheritdoc/>
    public string Text { get; private set; }

    /// <inheritdoc/>
    public Point InputPoint { get; private set; }

    /// <summary>Les éléments du dernier menu demandé par la page.</summary>
    internal IReadOnlyList<Control> LastMenuItems { get; private set; } = [];

    /// <summary>Le moteur, pour les essais.</summary>
    internal WebView2 View => _view;

    /// <summary>Le dossier de données de son moteur.</summary>
    internal string DataFolder => _dataFolder;

    /// <summary>Le moteur ne s'est pas ouvert, ou s'est arrêté : une réserve dans cet état ne sert pas.</summary>
    internal bool HasFailed { get; private set; }

    /// <summary>La page n'a pas répondu à la dernière demande de son texte, et n'a rien dit depuis.</summary>
    internal bool IsSilent => _silent;

    /// <inheritdoc/>
    public bool IsUpToDate => _ready ? !_stale : _disposed || !_pending.Any(IsEdit);

    /// <summary>Donne à l'éditeur la fiche qu'il sert : son dossier, ses ressources, son correcteur.</summary>
    internal void Adopt(string folder, Func<string, Outcome<byte[]>> readResource, ISpelling spelling)
    {
        _folder = folder;
        _readResource = readResource;
        _spelling = spelling;
    }

    /// <summary>Le temps laissé au moteur pour montrer son texte, avant de se montrer quand même.</summary>
    internal static readonly TimeSpan TextPatience = TimeSpan.FromSeconds(2);

    /// <summary>Le texte chargé est à l'écran : le moteur est montré.</summary>
    internal bool HasShownText => _textShown;

    /// <summary>Le moteur s'est montré sans son texte, qui tardait (pour les essais).</summary>
    internal bool GaveUpWaiting { get; private set; }

    /// <summary>Le moteur se montre, avec son texte : ce qui tenait sa place peut la lui laisser.</summary>
    internal event EventHandler? TextShown;

    /// <summary>Le texte est dans la page, pas encore à l'écran : c'est le moment de le retenir (<see cref="HoldBack"/>).</summary>
    internal event EventHandler? TextReady;

    /// <summary>
    /// Retient le moteur caché, même son texte arrivé : ce qui tient sa place finit d'abord son mouvement. Il se montre à
    /// <see cref="Release"/>, ou au bout de sa patience.
    /// </summary>
    internal void HoldBack() => _heldBack = !_textShown;

    /// <summary>Laisse le moteur se montrer, dès que son texte est là.</summary>
    internal void Release()
    {
        _heldBack = false;
        if (_textWaits)
        {
            ShowText();
        }
    }

    /// <summary>Le temps laissé à la page pour dire son ancre, avant de s'en passer.</summary>
    internal static readonly TimeSpan AnchorPatience = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// Le moteur attendra, son texte chargé, d'avoir été mis à la place de la lecture (<see cref="GoToAnchor"/>) : il ne se
    /// montre qu'une fois là, ou au bout de sa patience.
    /// </summary>
    internal void AwaitAnchor() => _awaitsAnchor = !_textShown;

    /// <summary>Le moteur attend son ancre (pour les essais).</summary>
    internal bool AwaitsAnchor => _awaitsAnchor;

    /// <summary>
    /// Met le bloc de texte de l'ancre à son haut, en pixels de la page, avant que le moteur ne se montre ; sans ancre, il se
    /// montre sans attendre. La page répond par <see cref="Anchored"/>.
    /// </summary>
    internal void GoToAnchor(SheetAnchor? anchor)
    {
        if (anchor is null || _disposed)
        {
            ForgetAnchor();
            return;
        }
        Post(new GoToAnchorRequest(anchor.Key, anchor.Occurrence, anchor.Rank, anchor.Offset));
    }

    /// <summary>Le nombre d'images de lecture posées sur la page, le temps d'une bascule (pour les essais).</summary>
    internal int VeilCount { get; private set; }

    /// <summary>
    /// Pose cette image de la lecture qu'on quitte par-dessus le texte de la page, encore cachée : à la taille de sa vue,
    /// elle y sera à la même place qu'à l'écran. Une fois la page montrée, <see cref="Unveil"/> l'efface en fondu enchaîné
    /// sur <paramref name="duration"/> : sa fenêtre, elle, ne peut ni s'estomper ni se recouvrir. À envoyer avant
    /// <see cref="GoToAnchor"/> : la page n'y répond qu'une fois l'image prête.
    /// </summary>
    internal async Task VeilAsync(BitmapSource picture, TimeSpan duration)
    {
        ArgumentNullException.ThrowIfNull(picture);
        if (_disposed || _textShown)
        {
            return;
        }
        // Encodée à côté : une image de toute la vue prend quelques dizaines de millisecondes.
        var address = await Task.Run(() => JpegAddress(picture)).ConfigureAwait(true);
        if (_disposed || _textShown)
        {
            return;
        }
        VeilCount++;
        Post(new VeilRequest(address, (int)Math.Round(duration.TotalMilliseconds)));
    }

    /// <summary>La page est à l'écran : l'image de la lecture s'efface en fondu enchaîné sur elle.</summary>
    internal void Unveil()
    {
        if (!_disposed)
        {
            Post(new UnveilRequest());
        }
    }

    private static string JpegAddress(BitmapSource picture)
    {
        var encoder = new JpegBitmapEncoder { QualityLevel = 92 };
        encoder.Frames.Add(BitmapFrame.Create(picture));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return "data:image/jpeg;base64," + Convert.ToBase64String(stream.GetBuffer(), 0, (int)stream.Length);
    }

    /// <summary>Le moteur n'attend plus d'ancre : il se montre dès que rien d'autre ne le retient.</summary>
    private void ForgetAnchor()
    {
        _awaitsAnchor = false;
        if (_textWaits)
        {
            ShowText();
        }
    }

    /// <summary>La page a mis le bloc de l'ancre à sa place : le haut où il est arrivé, en pixels de la page ; rien s'il ne s'est pas retrouvé.</summary>
    internal event EventHandler<double?>? Anchored;

    /// <summary>
    /// L'ancre de la vue, en pixels de la page : le bloc de texte en haut, et son haut. Rien si la page ne la donne pas à
    /// temps, n'est pas prête, ou n'a pas de texte.
    /// </summary>
    internal async Task<SheetAnchor?> AnchorAsync()
    {
        if (!_ready || _disposed)
        {
            return null;
        }
        var id = ++_lastAnchor;
        var answered = new TaskCompletionSource<AnchorEvent>();
        _anchors[id] = answered;
        Post(new AskAnchorRequest(id));
        var first = await Task.WhenAny(answered.Task, Task.Delay(AnchorPatience)).ConfigureAwait(true);
        _anchors.Remove(id);
        if (first != answered.Task)
        {
            return null;
        }
        var anchor = await answered.Task.ConfigureAwait(true);
        return anchor.Key is { Length: > 0 } key ? new SheetAnchor(key, anchor.Occurrence, anchor.Rank, anchor.Offset) : null;
    }

    /// <summary>Le zoom du moteur : un pixel de la page vaut autant de pixels de sa fenêtre.</summary>
    internal double ZoomFactor => _view.ZoomFactor;

    /// <summary>Le texte est recouvert, et remplacé par son image.</summary>
    internal bool IsCovered => _covered;

    /// <summary>Loin de l'écran, de combien la fenêtre du moteur est posée à gauche, le temps d'attendre son texte.</summary>
    private const double ParkedDistance = 100_000;

    private static readonly Transform ParkedAway = FrozenParking();

    private static TranslateTransform FrozenParking()
    {
        var away = new TranslateTransform(-ParkedDistance, 0);
        away.Freeze();
        return away;
    }

    /// <summary>
    /// Cache le moteur en attendant son texte : sa fenêtre est posée loin de l'écran, mais à sa taille. Cachée par WPF, elle
    /// garderait la taille qu'elle avait en naissant, et la page rangerait son texte sur une autre largeur que celle qu'elle
    /// aura en se montrant : l'endroit de la lecture, retrouvé sur cette largeur-là, serait perdu en se montrant.
    /// </summary>
    private void Park()
    {
        _view.RenderTransform = ParkedAway;
        _view.Visibility = Visibility.Visible;
    }

    /// <summary>Le moteur attend son texte, sa fenêtre loin de l'écran (pour les essais).</summary>
    internal bool IsParked => ReferenceEquals(_view.RenderTransform, ParkedAway);

    /// <summary>Montre le moteur : son texte est là, il a renoncé à l'attendre, ou il ne s'ouvrira pas.</summary>
    private void ShowText()
    {
        if (_textShown || _disposed)
        {
            _patience.Stop();
            return;
        }
        if (_heldBack || _awaitsAnchor)
        {
            // Retenu : la patience court toujours, il se montrera quand même.
            _textWaits = true;
            return;
        }
        _patience.Stop();
        _textWaits = false;
        _textShown = true;
        // Ce qui tenait sa place la lui laisse, puis sa fenêtre se pose là où la mise en page la met maintenant : elle ne
        // suit pas d'elle-même un décalage qui vient de finir.
        TextShown?.Invoke(this, EventArgs.Empty);
        _view.ClearValue(RenderTransformProperty);
        InvalidateArrange();
        UpdateLayout();
        if (!_covered)
        {
            _view.Visibility = Visibility.Visible;
            // Sa fenêtre se pose là où la mise en page la met, sans attendre un autre changement.
            Dispatcher.BeginInvoke(DispatcherPriority.Render, _view.UpdateWindowPos);
        }
        if (_focusAsked)
        {
            // Le focus demandé pendant qu'il était caché : l'écriture commence sans avoir à cliquer dans le texte.
            _focusAsked = false;
            _view.Focus();
            Post(new FocusRequest());
        }
    }

    /// <summary>
    /// Le moteur a sa propre fenêtre, toujours au premier plan : pendant qu'un dialogue ou un volet de l'application
    /// le recouvre, son image prend sa place, et rien ne se voit du changement. Une page figée ne rend pas son image : le
    /// moteur se cache sans elle, au bout de <see cref="EnginePicture.Patience"/>, ou tout de suite si elle n'a déjà pas donné
    /// son texte, pour que le dialogue se voie.
    /// </summary>
    internal async Task SetCoveredAsync(bool covered)
    {
        if (covered == _covered || _disposed)
        {
            return;
        }
        _covered = covered;
        if (covered)
        {
            var picture = _configured && !_silent ? await EnginePicture.TakeAsync(_view, EnginePicture.Patience).ConfigureAwait(true) : null;
            if (_covered && !_disposed)
            {
                if (picture is not null)
                {
                    ShowPicture(picture);
                }
                _view.Visibility = Visibility.Hidden;
            }
        }
        else
        {
            _snapshot.Visibility = Visibility.Collapsed;
            _snapshot.Source = null;
            if (_textShown)
            {
                _view.Visibility = Visibility.Visible;
            }
            else
            {
                Park();
            }
            Post(new FocusRequest());
        }
    }

    /// <summary>La taille de l'interface vaut aussi pour le texte.</summary>
    internal void SetZoom(double zoom)
    {
        if (!_disposed)
        {
            _view.ZoomFactor = zoom;
        }
    }

    private PageLayout _page = PageLayout.Default;

    /// <summary>Le nombre de pages de la fiche, ou la page où l'on est, a changé ; zéro pour une feuille sans fin.</summary>
    public event EventHandler<int>? PagesChanged;

    /// <summary>La page où l'on est : celle du curseur, ou celle du milieu de l'écran ; zéro sans pages.</summary>
    public int CurrentPage { get; private set; }

    /// <summary>La feuille de la fiche : son format, son orientation et ses marges. Le texte s'y coule en pages.</summary>
    internal void SetPage(PageLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (_disposed || layout == _page)
        {
            return;
        }
        _page = layout;
        SendPage();
    }

    private string _paper = string.Empty;

    /// <summary>Le papier montré derrière le texte, par son nom écrit ; sans nom, aucun.</summary>
    internal void SetPaper(string? style)
    {
        var wanted = style ?? string.Empty;
        if (_disposed || wanted == _paper)
        {
            return;
        }
        _paper = wanted;
        if (_ready)
        {
            Send(PaperMessage());
        }
    }

    /// <summary>Le papier et son pas d'écriture : les mêmes nombres que la lecture.</summary>
    private PaperRequest PaperMessage() =>
        new(_paper, _paper.Length == 0 ? 0 : KyfRev.Application.Model.PaperStyles.LineStepPixels(KyfRev.Application.Model.PaperStyles.Parse(_paper)));

    private void SendPage()
    {
        if (_ready)
        {
            Send(_page.IsPaged ? new PageRequest(_page.WidthPixels, _page.HeightPixels, _page.MarginPixels) : new PageRequest(0, 0, 0));
        }
    }

    /// <summary>
    /// L'image du texte tel que le moteur le peint, en pixels de l'écran ; rien si le moteur n'est pas ouvert ni montré, s'il
    /// s'est arrêté entre-temps, ou si sa page, figée, ne la rend pas à temps : la vue qui prend la suite paraît alors d'un coup,
    /// sans l'image du texte.
    /// </summary>
    internal Task<BitmapSource?> CaptureAsync() =>
        !_configured || _disposed || _silent || _view.Visibility != Visibility.Visible || IsParked
            ? Task.FromResult<BitmapSource?>(null)
            : EnginePicture.TakeAsync(_view, EnginePicture.Patience);

    /// <summary>Met l'image du texte à sa place, pour les captures.</summary>
    internal async Task ShowSnapshotAsync()
    {
        if (_configured)
        {
            using var stream = new MemoryStream();
            await _view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream).ConfigureAwait(true);
            stream.Position = 0;
            ShowPicture(BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad));
        }
    }

    private void ShowPicture(BitmapSource picture)
    {
        _snapshot.Source = picture;
        _snapshot.Width = ActualWidth;
        _snapshot.Height = ActualHeight;
        _snapshot.Stretch = Stretch.Fill;
        _snapshot.Visibility = Visibility.Visible;
    }

    /// <inheritdoc/>
    public async Task<bool> SyncAsync()
    {
        // Rien de tapé ni d'inséré depuis le dernier texte reçu : Text est le dernier texte qu'il y aura. Une modification qui
        // attend que la page soit prête n'y est pas encore, et rien ne peut l'y mettre d'ici là.
        if (!_ready || !_stale)
        {
            return IsUpToDate;
        }
        // Elle attend toujours, même une page qui n'a pas répondu à la demande d'avant : lente, et non figée, elle va le faire.
        var id = ++_lastSync;
        var heard = _heard;
        var answered = new TaskCompletionSource();
        _syncs[id] = answered;
        Post(new SyncRequest(id));
        await Task.WhenAny(answered.Task, Task.Delay(SyncPatience)).ConfigureAwait(true);
        _syncs.Remove(id);
        // Sans la réponse, un texte que la page a envoyé d'elle-même vaut aussi, si rien n'a été tapé après.
        var synced = answered.Task.IsCompleted || !_stale;
        _silent = !synced && _heard == heard;
        return synced;
    }

    /// <inheritdoc/>
    public async Task<bool> ReplaceExcerptAsync(string excerpt, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!_ready || _disposed || string.IsNullOrEmpty(excerpt))
        {
            return false;
        }
        var id = ++_lastSync;
        var answered = new TaskCompletionSource<bool>();
        _excerpts[id] = answered;
        Post(new ReplaceExcerptRequest(id, excerpt, text));
        await Task.WhenAny(answered.Task, Task.Delay(SyncPatience)).ConfigureAwait(true);
        _excerpts.Remove(id);
        return answered.Task.IsCompleted && await answered.Task.ConfigureAwait(true);
    }

    /// <inheritdoc/>
    public void ReplaceAll(string text)
    {
        Text = text;
        _stale = false;
        _syncBeforeEdit = null;
        _loading++;
        _syncBeforeLoad = _lastSync;
        if (!_textShown)
        {
            // La patience court depuis le texte demandé : une réserve attend sa fiche sans se montrer.
            _patience.Start();
        }
        Post(new LoadRequest(text, _folder, TryFindResource(ExtensionBlocks.ResourceKey) is ExtensionBlocks blocks ? blocks.Languages : []));
    }

    /// <inheritdoc/>
    public void ToggleMark(InlineMark mark) => Post(new MarkRequest(mark));

    /// <inheritdoc/>
    public void SetHeading(int level) => Post(new HeadingRequest(level));

    /// <inheritdoc/>
    public void ToggleList(ListKind kind) => Post(new ListRequest(kind));

    /// <inheritdoc/>
    public void ToggleQuote() => Post(new QuoteRequest());

    /// <inheritdoc/>
    public void ToggleInOrder() => Post(new InOrderRequest());

    /// <inheritdoc/>
    public void InsertDiagram(string info, string code, int? position) => Post(new InsertDiagramRequest(info, code, position));

    /// <inheritdoc/>
    public void ShowDrawingCode(int position) => Post(new ShowBlockCodeRequest(position));

    /// <inheritdoc/>
    public void InsertExercise(string type) => Post(new InsertExerciseRequest(type));

    /// <inheritdoc/>
    public void SetExercise(string change, string? value) => Post(new ExerciseRequest(change, value));

    /// <inheritdoc/>
    public void SetColor(string? color) => Post(new ColorRequest(color));

    /// <inheritdoc/>
    public void SetFontSize(string? size) => Post(new SizeRequest(size));

    /// <inheritdoc/>
    public void SetAlign(TextAlign align) => Post(new AlignRequest(align));

    /// <inheritdoc/>
    public void ChangeCase(CaseStyle? style) => Post(new CaseRequest(style));

    /// <inheritdoc/>
    public void InsertTable(int rows, int columns) => Post(new TableRequest(rows, columns));

    /// <inheritdoc/>
    public void SetTableLook(string change, string? value) => Post(new TableLookRequest(change, value));

    /// <inheritdoc/>
    public void SetImageLook(string change, string? value) => Post(new ImageLookRequest(change, value));

    /// <inheritdoc/>
    /// <remarks>
    /// L'image se rogne à sa place (rangée 36A). Au début, le clavier va au texte mis en forme : ses poignées se prennent
    /// avec Tab et les flèches, Entrée garde, Échap annule.
    /// </remarks>
    public bool Crop(string action, string? value)
    {
        ArgumentNullException.ThrowIfNull(action);
        Post(new CropRequest(action, value));
        if (action == "start" && !_disposed && _view.Visibility == Visibility.Visible && !IsParked)
        {
            _view.Focus();
        }
        return true;
    }

    /// <summary>« Aller à la page » : la fiche glisse jusqu'à cette page, et le curseur se pose au début de son texte.</summary>
    public void GoToPage(int page)
    {
        if (page > 0)
        {
            Post(new GoToPageRequest(page));
            if (!_disposed && _view.Visibility == Visibility.Visible && !IsParked)
            {
                _view.Focus();
            }
        }
    }

    /// <summary>Le fichier d'une image d'après l'adresse d'où la page la lit, depuis la racine du coffre ; rien si elle ne vient pas du coffre.</summary>
    internal static string? VaultPathOf(string? address) =>
        address is not null && address.StartsWith(VaultResources, StringComparison.Ordinal) ? Uri.UnescapeDataString(address[VaultResources.Length..]) : null;

    /// <inheritdoc/>
    public void InsertCode(string language) => Post(new CodeRequest(language));

    /// <inheritdoc/>
    public void InsertRule() => Post(new RuleRequest());

    /// <inheritdoc/>
    public void InsertPageBreak(bool blank) => Post(new PageBreakRequest(blank));

    /// <inheritdoc/>
    public void AskFormula() => Post(new AskFormulaRequest());

    /// <inheritdoc/>
    public void InsertFormula(string tex, bool block, int? position) => Post(new FormulaRequest(tex, block, position));

    /// <inheritdoc/>
    public void AskLink() => Post(new AskLinkRequest());

    /// <inheritdoc/>
    public void InsertLink(string label, string address) => Post(new LinkRequest(label, address));

    /// <inheritdoc/>
    public void InsertImage(string link, string alternative, int? position) => Post(new ImageRequest(link, alternative, position));

    /// <inheritdoc/>
    public void InsertSheetLink(string label, string address) => Post(new SheetLinkRequest(label, address));

    /// <inheritdoc/>
    public void SetProposalsOpen(bool open) => Post(new ListOpenRequest(open));

    /// <inheritdoc/>
    public void GoToHeading(string title, int occurrence) => Post(new GoToHeadingRequest(title, occurrence));

    /// <inheritdoc/>
    public void Undo() => Post(new UndoRequest());

    /// <inheritdoc/>
    public void Redo() => Post(new RedoRequest());

    /// <inheritdoc/>
    void IEditorSurface.Focus()
    {
        if (!_disposed)
        {
            // Caché en attendant son texte, le moteur ne prend pas le focus : il le prendra en se montrant.
            _focusAsked = !_textShown;
            if (_textShown)
            {
                _view.Focus();
            }
            Post(new FocusRequest());
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _disposed = true;
        _patience.Stop();
        _ready = false;
        _configured = false;
        _pending.Clear();
        ClearValue(ThemeProbeProperty);
        _view.Dispose();
    }

    /// <summary>Lit une expression dans la page, pour les essais.</summary>
    internal Task<string> RunScriptAsync(string script) => _view.ExecuteScriptAsync(script);

    /// <summary>Traite un message de la page.</summary>
    internal void Receive(EditorEvent message)
    {
        _heard++;
        _silent = false;
        switch (message)
        {
            case ReadyEvent:
                _ready = true;
                SendTheme();
                SendPage();
                if (_paper.Length > 0)
                {
                    Send(PaperMessage());
                }
                while (_pending.TryDequeue(out var request))
                {
                    Send(request);
                }
                break;
            case TextLoadedEvent:
                _loading = Math.Max(0, _loading - 1);
                TextReady?.Invoke(this, EventArgs.Empty);
                ShowText();
                break;
            case AnchoredEvent anchored:
                // Ce qui tient sa place l'y rejoint d'abord s'il le faut, en le retenant ; puis il se montre.
                Anchored?.Invoke(this, anchored.Top);
                ForgetAnchor();
                break;
            case AnchorEvent anchor:
                if (_anchors.TryGetValue(anchor.Id, out var asked))
                {
                    asked.TrySetResult(anchor);
                }
                break;
            case EditedEvent:
                _stale = true;
                TextEdited?.Invoke(this, EventArgs.Empty);
                break;
            case TextEvent text:
                ReceiveText(text);
                break;
            case ExcerptEvent excerpt:
                if (_excerpts.TryGetValue(excerpt.Id, out var replaced))
                {
                    replaced.TrySetResult(excerpt.Done);
                }
                break;
            case SaveEvent:
                SaveAsked?.Invoke(this, EventArgs.Empty);
                break;
            case ToolsEvent tools:
                ToolsChanged?.Invoke(this, new EditorTools(tools.Bold, tools.Italic, tools.Underline, tools.Strike, tools.Superscript, tools.Subscript, tools.Heading, tools.List, tools.CanUndo, tools.CanRedo, tools.Color, tools.Size, tools.Align, tools.TableLook, tools.Code, tools.Quote, tools.ImageLook, tools.Network, tools.InOrder, tools.Exercise));
                break;
            case AskDiagramEvent diagram:
                _ = AnswerDiagramAsync(diagram);
                break;
            case EditDiagramEvent edit:
                DiagramAsked?.Invoke(this, new DiagramQuestion(edit.Language, edit.Code, edit.Position));
                break;
            case ExerciseSettingsEvent:
                ExerciseSettingsAsked?.Invoke(this, EventArgs.Empty);
                break;
            case AskLinkEvent link:
                LinkAsked?.Invoke(this, new LinkQuestion(link.Label, link.Address));
                break;
            case AskFormulaEvent formula:
                FormulaAsked?.Invoke(this, new FormulaQuestion(formula.Tex, formula.Block, formula.Position));
                break;
            case LinkInputEvent input:
                InputPoint = new Point(input.X, input.Y);
                LinkInputChanged?.Invoke(this, input.Query is null ? null : new LinkInput(input.Query, input.Start));
                break;
            case ListKeyEvent key:
                ListKeyPressed?.Invoke(this, KeyOf(key.Key));
                break;
            case MenuEvent menu:
                _ = OpenMenuAsync(menu);
                break;
            case AssistantEvent passage:
                LastMenuItems = [.. KyfRev.Presentation.Wpf.Pages.AssistantMenus.Items(Assistant, passage.Selection, passage.Paragraph)];
                KyfRev.Presentation.Wpf.Pages.AssistantMenus.Open(this, LastMenuItems, () => _view.Focus());
                break;
            case PagesEvent pages:
                CurrentPage = Math.Clamp(pages.Current, 0, Math.Max(0, pages.Count));
                PagesChanged?.Invoke(this, Math.Max(0, pages.Count));
                break;
            case ZoomEvent zoom:
                ZoomAsked?.Invoke(this, Math.Sign(zoom.Step));
                break;
            case DroppedEvent dropped:
                ImageDropped?.Invoke(dropped.Name, dropped.Base64 is null ? null : Convert.FromBase64String(dropped.Base64), dropped.Position);
                break;
        }
    }

    /// <summary>La page donne son texte, qu'on le lui ait demandé ou non.</summary>
    private void ReceiveText(TextEvent text)
    {
        if (_loading > 0)
        {
            if (text.Id is null || text.Id <= _syncBeforeLoad)
            {
                // Parti avant qu'elle prenne le texte qu'on vient de lui donner (celui du disque, une version remise) : c'est
                // celui d'avant, que l'utilisateur vient de quitter. Il ne revient pas par-dessus.
                return;
            }
            // Une réponse à une demande partie après ce texte : la page l'a pris, même si elle n'a pas pu le dire.
            _loading = 0;
        }
        Text = text.Markdown;
        // Parti de la page avant la dernière insertion, il ne l'a pas : seul un texte demandé après elle la comprend.
        if (_syncBeforeEdit is not { } before || text.Id > before)
        {
            _syncBeforeEdit = null;
            _stale = false;
        }
        // Les demandes parties avant celle-ci ont leur réponse avec elle. Pas les suivantes : la page a pu prendre une frappe
        // entre les deux, et ne la dire qu'après. Une demande sans réponse à elle prend quand même ce texte, au bout de son
        // attente, si rien n'a été tapé depuis (SyncAsync).
        foreach (var (id, waiting) in _syncs.ToList())
        {
            if (id <= text.Id)
            {
                waiting.TrySetResult();
            }
        }
    }

    /// <summary>Écrit le titre Markdown de l'image à cet endroit ; sans titre, elle n'a plus de masques.</summary>
    public void SetImageTitle(int position, string? title) => Post(new SetImageTitleRequest(position, title));

    /// <inheritdoc/>
    public KyfRev.Presentation.Wpf.Pages.AssistantSheetViewModel? Assistant { get; set; }

    /// <summary>Les éléments du menu natif, selon ce que la page a dit de l'endroit visé.</summary>
    internal List<Control> MenuItems(MenuEvent menu, SpellingCorrection? correction)
    {
        if (menu.ExercisePosition is { } exercise)
        {
            return ExerciseMenuItems(exercise);
        }
        if (!menu.InCode && menu.DrawingPosition is { } drawing)
        {
            return DrawingMenuItems(menu, drawing);
        }
        if (menu.ImagePosition is { } image)
        {
            return ImageMenuItems(menu, image);
        }
        if (menu.PageMarkPosition is { } mark)
        {
            // Une marque de page n'a pas de texte à couper ni à mettre en gras : elle se supprime, c'est tout.
            return [ActionMenus.Item(menu.PageMarkBlank ? EditingText.DeleteBlankPage : EditingText.DeletePageBreak, () => Post(new DeleteBlockRequest(mark)))];
        }
        var items = TextMenuItems(menu, correction);
        if (menu.DrawingPosition is { } current)
        {
            items.Add(new Separator());
            items.Add(DeleteDrawing(menu.DrawingLanguage ?? string.Empty, menu.DrawingCode ?? string.Empty, current));
        }
        else if (menu.CodePosition is { } code)
        {
            // Un bloc de code ordinaire s'efface d'ici, sans avoir à en sélectionner tout le texte.
            items.Add(new Separator());
            items.Add(ActionMenus.Item(EditingText.DeleteCode, () => Post(new DeleteBlockRequest(code))));
        }
        return items;
    }

    /// <summary>
    /// Le menu d'une image : couper, copier, coller en tête, comme le menu d'une fiche, puis ce qui la règle. La mise en
    /// forme du texte n'y a pas sa place. Seule une image du coffre se masque et se rogne : celle d'une adresse ou d'un
    /// texte collé n'a pas de fichier à lire.
    /// </summary>
    private List<Control> ImageMenuItems(MenuEvent menu, int image)
    {
        List<Control> items =
        [
            ActionMenus.Quick(EditingText.Cut, Icons.Cut, () => Post(new ClipboardRequest("cut"))),
            ActionMenus.Quick(EditingText.Copy, Icons.Copy, () => Post(new ClipboardRequest("copy"))),
            ActionMenus.Quick(EditingText.Paste, Icons.Paste, () => Post(new ClipboardRequest("paste"))),
        ];
        if (VaultPathOf(menu.ImageAddress) is { } path && KyfRev.Rendering.ImageLooks.IsOurs(menu.ImageTitle))
        {
            items.Add(new Separator());
            items.Add(ActionMenus.Item(ImageMaskText.Action, () => ImageMasksAsked?.Invoke(this, new ImageMasksQuestion(image, path, menu.ImageTitle))));
            // Le clic droit a déjà choisi l'image : elle se rogne à sa place (rangée 36A).
            items.Add(ActionMenus.Item(EditingText.ImageCrop, () => Crop("start", null)));
        }
        items.Add(new Separator());
        items.Add(ActionMenus.Item(EditingText.DeleteImage, () => Post(new DeleteBlockRequest(image))));
        return items;
    }

    /// <summary>
    /// Le menu d'un exercice (rangée 38A) : le clic droit l'a déjà choisi. Le régler (l'onglet Exercice), un autre exemple,
    /// le copier tel qu'il s'écrit dans la fiche, le retirer. Rien de la mise en forme du texte.
    /// </summary>
    private List<Control> ExerciseMenuItems(int position)
    {
        static MenuItem With(MenuItem item, string glyph)
        {
            item.Icon = new KyfRev.DesignSystem.Controls.Icon { Text = glyph };
            return item;
        }
        return
        [
            With(ActionMenus.Item(ExerciseWritingText.Settle, () => ExerciseSettingsAsked?.Invoke(this, EventArgs.Empty), "Entrée"), Icons.Settings),
            With(ActionMenus.Item(ExerciseWritingText.AnotherExample, () => Post(new ExerciseRequest("exemple"))), Icons.Sync),
            With(ActionMenus.Item(EditingText.Copy, () => Post(new ClipboardRequest("copy"))), Icons.Copy),
            new Separator(),
            With(ActionMenus.Item(ExerciseWritingText.DeleteExercise, () => Post(new DeleteBlockRequest(position)), ExerciseWritingText.DeleteKey), Icons.Trash),
        ];
    }

    private List<Control> TextMenuItems(MenuEvent menu, SpellingCorrection? correction)
    {
        List<Control> items =
        [
            ActionMenus.Quick(EditingText.Cut, Icons.Cut, () => Post(new ClipboardRequest("cut"))),
            ActionMenus.Quick(EditingText.Copy, Icons.Copy, () => Post(new ClipboardRequest("copy"))),
            ActionMenus.Quick(EditingText.Paste, Icons.Paste, () => Post(new ClipboardRequest("paste"))),
        ];
        if (!menu.InCode)
        {
            // Chaque outil montre si la mise en forme est déjà là, comme dans le ruban.
            items.Add(ActionMenus.Tool(EditingText.Bold, Icons.Bold, () => Post(new MarkRequest(InlineMark.Bold)), menu.Bold));
            items.Add(ActionMenus.Tool(EditingText.Italic, Icons.Italic, () => Post(new MarkRequest(InlineMark.Italic)), menu.Italic));
            items.Add(ActionMenus.Tool(EditingText.Underline, Icons.Underline, () => Post(new MarkRequest(InlineMark.Underline)), menu.Underline));
            items.Add(ActionMenus.Tool(EditingText.Strike, Icons.Strike, () => Post(new MarkRequest(InlineMark.Strike)), menu.Strike));
        }
        items.Add(new Separator());
        if (correction is not null && menu.Word is { } word)
        {
            foreach (var suggestion in correction.Suggestions)
            {
                var start = menu.WordStart + correction.Start;
                var item = Item(suggestion, new ReplaceWordRequest(start, start + correction.Length, suggestion));
                item.FontWeight = FontWeights.SemiBold;
                items.Add(item);
            }
            // Ici, le soulignement vient du moteur web, qu'un mot accepté pour la session n'atteint pas : sur un coffre chiffré,
            // accepter un mot se propose dans le code Markdown, dont le correcteur est le nôtre.
            if (_spelling is { AddsUntilClosing: false } spelling)
            {
                var add = new MenuItem { Header = EditingText.AddToDictionary };
                add.Click += (_, _) => _ = Task.Run(() => spelling.Add(word));
                items.Add(add);
            }
            if (items[^1] is not Separator)
            {
                items.Add(new Separator());
            }
        }
        items.Add(Item(EditingText.PastePlain, new ClipboardRequest("pastePlain")));
        if (!menu.InCode)
        {
            var format = new MenuItem { Header = EditingText.MoreFormat };
            format.Items.Add(Item(EditingText.Superscript, new MarkRequest(InlineMark.Superscript)));
            format.Items.Add(Item(EditingText.Subscript, new MarkRequest(InlineMark.Subscript)));
            format.Items.Add(Item(EditingText.InlineCode, new MarkRequest(InlineMark.Code)));
            format.Items.Add(Item(EditingText.Quote, new QuoteRequest()));
            format.Items.Add(Item(EditingText.ClearFormat, new ClearFormatRequest()));
            items.Add(format);
            items.Add(Item(menu.OnLink ? EditingText.EditLink : EditingText.Link, new AskLinkRequest()));
            if (menu.OnLink)
            {
                items.Add(Item(EditingText.RemoveLink, new UnlinkRequest()));
            }
        }
        if (menu.InTable)
        {
            items.Add(new Separator());
            items.Add(Item(EditingText.RowBefore, new TableActionRequest("rowBefore")));
            items.Add(Item(EditingText.RowAfter, new TableActionRequest("rowAfter")));
            items.Add(Item(EditingText.ColumnBefore, new TableActionRequest("columnBefore")));
            items.Add(Item(EditingText.ColumnAfter, new TableActionRequest("columnAfter")));
            items.Add(Item(EditingText.DeleteRow, new TableActionRequest("deleteRow")));
            items.Add(Item(EditingText.DeleteColumn, new TableActionRequest("deleteColumn")));
            items.Add(Item(EditingText.DeleteTable, new TableActionRequest("deleteTable")));
        }
        if (!menu.InCode && KyfRev.Presentation.Wpf.Pages.AssistantMenus.Entry(Assistant, menu.Selection, menu.Paragraph) is { } assistant)
        {
            // L'assistant vient en dernier, comme l'entrée « Fiche » du menu de lecture (rangée 47B).
            items.Add(new Separator());
            items.Add(assistant);
        }
        return items;
    }

    private static Key KeyOf(string key) => key switch
    {
        "ArrowDown" => Key.Down,
        "ArrowUp" => Key.Up,
        "Tab" => Key.Tab,
        "Escape" => Key.Escape,
        _ => Key.Enter,
    };

    /// <summary>
    /// Le type d'un fichier servi. Un fichier du coffre n'est servi que comme image, ou comme données : un script, une page ou
    /// une feuille de style posés dans le dossier des fiches (par une synchronisation, une archive importée) ne s'exécutent
    /// jamais dans l'éditeur, que la page sert avec l'interdiction de deviner un type.
    /// </summary>
    private static string ContentTypeOf(string path) =>
        path.StartsWith(VaultResources, StringComparison.Ordinal) && !IsImage(path) ? "application/octet-stream" : KnownTypeOf(path);

    private static bool IsImage(string path) => KnownTypeOf(path).StartsWith("image/", StringComparison.Ordinal);

    /// <summary>La politique d'un fichier servi : celle de la page, ou, pour un fichier du coffre, aucun droit.</summary>
    private static string PolicyOf(string path) => path.StartsWith(VaultResources, StringComparison.Ordinal) ? VaultPolicy : SecurityPolicy;

    private static string KnownTypeOf(string path) => Path.GetExtension(path).ToUpperInvariant() switch
    {
        ".HTML" => "text/html; charset=utf-8",
        ".JS" => "text/javascript; charset=utf-8",
        ".CSS" => "text/css; charset=utf-8",
        ".WOFF2" => "font/woff2",
        ".TTF" => "font/ttf",
        ".PNG" => "image/png",
        ".JPG" or ".JPEG" => "image/jpeg",
        ".GIF" => "image/gif",
        ".WEBP" => "image/webp",
        ".AVIF" => "image/avif",
        ".BMP" => "image/bmp",
        ".SVG" => "image/svg+xml",
        _ => "application/octet-stream",
    };

    /// <summary>L'environnement partagé. Rien de ce qui vient de l'extérieur ne le règle : ni port de débogage, ni autre moteur.</summary>
    /// <summary>L'environnement du moteur : un par fil d'interface.</summary>
    internal static Task<CoreWebView2Environment> EnvironmentOf(string dataFolder)
    {
        if (_environment is null)
        {
            _environment = CoreWebView2Environment.CreateAsync(null, dataFolder, EngineOptions());
        }
        return _environment;
    }

    /// <summary>
    /// Les options de tout moteur web de l'application, variables d'environnement neutralisées. Aucun rapport de plantage ne
    /// part chez Microsoft : il pourrait porter la mémoire du moteur, donc le texte d'une fiche.
    /// </summary>
    internal static CoreWebView2EnvironmentOptions EngineOptions(string? browserArguments = null)
    {
        foreach (var variable in NeutralizedVariables)
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
        return new CoreWebView2EnvironmentOptions { Language = "fr-FR", IsCustomCrashReportingEnabled = true, AdditionalBrowserArguments = string.IsNullOrEmpty(browserArguments) ? DrawsWhenShown : $"{DrawsWhenShown} {browserArguments}" };
    }

    /// <summary>
    /// Le moteur décide lui-même si sa fenêtre est cachée, et cesse alors de dessiner ; il ne le revoit qu'à certains
    /// événements de fenêtre, un mouvement de souris par exemple. Caché le temps que son texte arrive, puis montré, il restait
    /// blanc jusqu'à ce que la souris bouge. kyfRev montre et cache lui-même ses moteurs : ce calcul est coupé.
    /// </summary>
    internal const string DrawsWhenShown = "--disable-features=CalculateNativeWinOcclusion";

    /// <summary>Le menu d'un dessin : le modifier si kyfRev sait le faire, voir son code, le retirer de la fiche.</summary>
    private List<Control> DrawingMenuItems(MenuEvent menu, int position)
    {
        var language = menu.DrawingLanguage ?? string.Empty;
        var code = menu.DrawingCode ?? string.Empty;
        var items = new List<Control>();
        if (OpensInAnEditor(language, code))
        {
            items.Add(ActionMenus.Quick(EditingText.EditDrawing, Icons.Edit, () => Receive(new EditDiagramEvent(language, code, position))));
        }
        items.Add(ActionMenus.Quick(EditingText.ShowDrawingCode, Icons.Code, () => Post(new ShowBlockCodeRequest(position))));
        items.Add(new Separator());
        items.Add(DeleteDrawing(language, code, position));
        return items;
    }

    private MenuItem DeleteDrawing(string language, string code, int position) =>
        ActionMenus.Item(DeleteDrawingLabel(language, code), () => Post(new DeleteBlockRequest(position)));

    private static string DeleteDrawingLabel(string language, string text)
    {
        var code = string.Join('\n', text.ReplaceLineEndings("\n").Split('\n').Where(line => !line.StartsWith("%%", StringComparison.Ordinal)));
        if (language.StartsWith(SmartArt.Language, StringComparison.Ordinal))
        {
            return EditingText.DeleteSmartArt;
        }
        if (language.Trim() == NetworkBlock.Language)
        {
            return EditingText.DeleteNetwork;
        }
        return code.TrimStart().StartsWith("pie", StringComparison.Ordinal) || code.TrimStart().StartsWith("xychart", StringComparison.Ordinal) || code.TrimStart().StartsWith("treemap", StringComparison.Ordinal)
            ? EditingText.DeleteChart
            : EditingText.DeleteSchema;
    }

    private MenuItem Item(string header, EditorRequest request)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => Post(request);
        return item;
    }

    /// <summary>
    /// Le focus de la fenêtre est sur autre chose que le menu ou l'éditeur : une action du menu l'y a mis. Le focus logique
    /// compte aussi, pour une fenêtre qui n'est pas au premier plan.
    /// </summary>
    private bool FocusTakenElsewhere(ContextMenu menu)
    {
        var focused = Keyboard.FocusedElement as DependencyObject ?? FocusManager.GetFocusedElement(FocusManager.GetFocusScope(this)) as DependencyObject;
        if (focused is null || ReferenceEquals(focused, menu) || ReferenceEquals(focused, this))
        {
            return false;
        }
        var element = (focused is Visual ? VisualTreeHelper.GetParent(focused) : null) ?? LogicalTreeHelper.GetParent(focused);
        while (element is not null)
        {
            if (ReferenceEquals(element, menu) || ReferenceEquals(element, this))
            {
                return false;
            }
            element = (element is Visual ? VisualTreeHelper.GetParent(element) : null) ?? LogicalTreeHelper.GetParent(element);
        }
        return true;
    }

    private async Task OpenMenuAsync(MenuEvent menu)
    {
        // Le menu attend la réponse du correcteur, qui vit sur les fils de travail ; l'interface, elle, ne l'attend pas.
        var correction = menu.Word is { } word && _spelling is { } checker ? await Task.Run(() => checker.Correct(word)).ConfigureAwait(true) : null;
        if (_disposed)
        {
            return;
        }
        LastMenuItems = MenuItems(menu, correction);
        var context = new ContextMenu { Placement = PlacementMode.MousePoint, PlacementTarget = this };
        foreach (var item in LastMenuItems)
        {
            context.Items.Add(item);
        }
        context.Closed += (_, _) =>
        {
            // Le clavier revient au texte, sauf si une action du menu l'a donné ailleurs (« Régler l'exercice… » : le type de
            // l'onglet Exercice). Les menus se ferment en fondu : sans cela, il le reprenait après coup.
            if (!FocusTakenElsewhere(context))
            {
                _view.Focus();
            }
        };
        context.IsOpen = true;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        if (_disposed)
        {
            return;
        }
        try
        {
            // Le fond du moteur prend celui de l'application dès avant sa première page : aucun éclair blanc à l'ouverture.
            if (TryFindResource("Kyf.Brush.Background") is SolidColorBrush { Color: var ground })
            {
                _view.DefaultBackgroundColor = new TokenColor(ground.A, ground.R, ground.G, ground.B).ToDrawingColor();
            }
            var environment = await EnvironmentOf(_dataFolder).ConfigureAwait(true);
            await _view.EnsureCoreWebView2Async(environment).ConfigureAwait(true);
            if (_disposed)
            {
                return;
            }
            Configure(_view.CoreWebView2);
            _configured = true;
            _view.CoreWebView2.Navigate(StartAddress);
        }
        catch (Exception exception) when (exception is WebView2RuntimeNotFoundException or InvalidOperationException or System.Runtime.InteropServices.COMException or ArgumentException or IOException or UnauthorizedAccessException or ObjectDisposedException)
        {
            if (!_disposed)
            {
                MissesEngine = exception is WebView2RuntimeNotFoundException;
                HasFailed = true;
                ShowText();
                Failed?.Invoke(this, exception.Message);
            }
        }
    }

    private void Configure(CoreWebView2 web)
    {
        Harden(web);
        web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        web.WebResourceRequested += (_, e) => OnResourceRequested(web, e);
        web.WebMessageReceived += OnMessage;
        web.NavigationStarting += (_, e) => e.Cancel = e.Uri != StartAddress;
        web.PermissionRequested += (_, e) => e.State = e.PermissionKind == CoreWebView2PermissionKind.ClipboardRead ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
        web.ProcessFailed += (_, e) =>
        {
            if (WebProcesses.StopsThePage(e.ProcessFailedKind))
            {
                HasFailed = true;
                ShowText();
                Failed?.Invoke(this, e.ProcessFailedKind.ToString());
            }
            else
            {
                Restarted?.Invoke(this, e.ProcessFailedKind.ToString());
            }
        };
    }

    /// <summary>Une image du coffre peut être lourde, ou loin : elle se lit sur un fil de travail, l'interface reste libre.</summary>
    /// <summary>
    /// Les réponses abandonnées parce que le moteur web s'est fermé pendant qu'elles se préparaient : sans gravité, mais
    /// comptées, pour qu'un moteur qui se ferme trop souvent se remarque.
    /// </summary>
    internal int AbandonedAnswers { get; private set; }

    private async void OnResourceRequested(CoreWebView2 web, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var address = new Uri(e.Request.Uri);
        var path = Uri.UnescapeDataString(address.AbsolutePath);
        if (address.Host != Host || !path.StartsWith(VaultResources, StringComparison.Ordinal))
        {
            Serve(web, e, Host, ContentOf);
            return;
        }
        // L'éditeur peut être fermé pendant la lecture : répondre à un moteur parti, ou même rendre la main, peut alors
        // échouer. Rien n'est à faire de plus, et surtout pas arrêter l'application.
        try
        {
            using var deferral = e.GetDeferral();
            var content = await Task.Run(() => ContentOf(path)).ConfigureAwait(true);
            if (!_disposed)
            {
                Respond(web, e, address, content);
            }
        }
        catch (Exception exception) when (exception is System.Runtime.InteropServices.COMException or InvalidOperationException or ObjectDisposedException or IOException or UnauthorizedAccessException)
        {
            // Le moteur est parti pendant la réponse : il n'y a plus personne à qui répondre. L'abandon se compte.
            AbandonedAnswers++;
        }
    }

    /// <summary>Le dessin d'un bloc : un SmartArt tout de suite, un schéma quand la page cachée l'a fait.</summary>
    private async Task AnswerDiagramAsync(AskDiagramEvent diagram)
    {
        var svg = SvgOf(diagram.Language, diagram.Code);
        string? image = null;
        var language = diagram.Language.Trim();
        if (TryFindResource(ExtensionBlocks.ResourceKey) is ExtensionBlocks blocks && blocks.Draws(language))
        {
            image = await ExtensionPicture.DrawAsync(blocks, language, diagram.Code, this).ConfigureAwait(true);
        }
        else if (TryFindResource(MermaidEngine.ResourceKey) is IMermaidEngine engine)
        {
            if (language == MermaidTemplates.Language)
            {
                image = (await engine.DrawAsync(diagram.Code, MermaidEngine.ThemeOf(this)).ConfigureAwait(true))?.Image;
            }
            else if (language == NetworkBlock.Language
                && TryFindResource(NetworkBlock.ResourceKey) is INetworkSchemas { IsActive: true } schemas
                && await NetworkBlock.TextOfAsync(schemas, diagram.Code).ConfigureAwait(true) is { } network)
            {
                // Un schéma à plusieurs pages : la page choisie en lecture (celle qui s'imprime), sinon la première.
                var page = NetworkBlock.ReferenceOf(diagram.Code) is { } id ? schemas.ChosenPage(id) : null;
                image = (await engine.DrawNetworkAsync(NetworkPages.Showing(network, page), SchemaIsland.ThemeOf(this)).ConfigureAwait(true))?.Image;
            }
        }
        Send(new DiagramRequest(diagram.Language, diagram.Code, svg, image, OpensInAnEditor(diagram.Language, diagram.Code)));
    }

    /// <summary>Ce bloc se rouvre dans un éditeur de l'application. Un schéma retouché à la main ne se rouvre plus : il reste dans son code.</summary>
    private static bool OpensInAnEditor(string language, string code) =>
        language.StartsWith(SmartArt.Language, StringComparison.Ordinal) || language.Trim() == NetworkBlock.Language || MermaidTemplates.ReadBack(code) is not null;

    /// <summary>Le dessin d'un SmartArt, en SVG ; rien pour un autre bloc.</summary>
    private static string? SvgOf(string info, string code)
    {
        var parts = info.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts is [SmartArt.Language, var layout] && SmartArt.Draw(layout, code) is { } scene ? DiagramSvg.Write(scene) : null;
    }

    /// <summary>Ferme le moteur : pas d'outils de développement, pas de script de l'hôte, ni fenêtre, ni téléchargement.</summary>
    internal static void Harden(CoreWebView2 web)
    {
        var settings = web.Settings;
        settings.AreDevToolsEnabled = false;
        settings.AreDefaultContextMenusEnabled = false;
        settings.AreDefaultScriptDialogsEnabled = false;
        settings.AreHostObjectsAllowed = false;
        settings.AreBrowserAcceleratorKeysEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.IsZoomControlEnabled = false;
        settings.IsPinchZoomEnabled = false;
        settings.IsSwipeNavigationEnabled = false;
        settings.IsBuiltInErrorPageEnabled = false;
        settings.IsGeneralAutofillEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
        settings.IsWebMessageEnabled = true;
        web.NewWindowRequested += (_, e) => e.Handled = true;
        web.DownloadStarting += (_, e) => e.Cancel = true;
    }

    /// <summary>Seul ce que l'application donne est servi ; tout le reste est refusé.</summary>
    internal static void Serve(CoreWebView2 web, CoreWebView2WebResourceRequestedEventArgs e, string host, Func<string, byte[]?> contentOf)
    {
        var address = new Uri(e.Request.Uri);
        Respond(web, e, address, address.Host == host ? contentOf(Uri.UnescapeDataString(address.AbsolutePath)) : null);
    }

    private static void Respond(CoreWebView2 web, CoreWebView2WebResourceRequestedEventArgs e, Uri address, byte[]? content)
    {
        e.Response = content is null
            ? web.Environment.CreateWebResourceResponse(null, 403, "Forbidden", "Cache-Control: no-store")
            : web.Environment.CreateWebResourceResponse(
                new MemoryStream(content),
                200,
                "OK",
                string.Create(CultureInfo.InvariantCulture, $"Content-Type: {ContentTypeOf(address.AbsolutePath)}\r\nCache-Control: no-store\r\nContent-Security-Policy: {PolicyOf(address.AbsolutePath)}\r\nX-Content-Type-Options: nosniff"));
    }

    /// <summary>Un fichier de la page, venu de l'application.</summary>
    internal static byte[]? PageContent(string path)
    {
        if (path.StartsWith("/polices/Atkinson", StringComparison.Ordinal))
        {
            return FontOf(path["/polices/".Length..]);
        }
        if (path == "/reseau.js")
        {
            return SchemaIsland.PageContent(path);
        }
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourcePrefix + path.TrimStart('/'));
        if (stream is null)
        {
            return null;
        }
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private byte[]? ContentOf(string path)
    {
        if (path.StartsWith(VaultResources, StringComparison.Ordinal))
        {
            if (_readResource is not { } read)
            {
                return null;
            }
            var outcome = read(path[VaultResources.Length..]);
            return outcome.Succeeded ? outcome.Value : null;
        }
        return PageContent(path);
    }

    private static byte[]? FontOf(string file)
    {
        var resource = System.Windows.Application.GetResourceStream(new Uri($"/KyfRev.DesignSystem;component/Fonts/{file}", UriKind.Relative));
        if (resource is null)
        {
            return null;
        }
        using var memory = new MemoryStream();
        resource.Stream.CopyTo(memory);
        return memory.ToArray();
    }

    private void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (JsonSerializer.Deserialize<EditorEvent>(e.WebMessageAsJson, VisualContract.Options) is { } message)
        {
            Receive(message);
        }
    }

    /// <summary>
    /// Ce qui change le texte de la page : tout, sauf ce qui est nommé ici. La liste est fermée, et chaque demande y est entrée
    /// après lecture de ce que la page en fait : la demande du texte et son chargement ; le focus ; aller à un titre ou à une
    /// page (seule la sélection bouge), à une ancre (seul le défilement) ou demander où elle est ; le voile, une image posée hors
    /// du texte ; le thème. Une demande nouvelle compte comme une modification tant qu'elle n'a pas été lue ainsi : relire un
    /// texte pour rien ne coûte qu'un aller-retour, en croire un enregistré à tort le perdrait.
    /// </summary>
    private static bool IsEdit(EditorRequest request) => request is not (
        SyncRequest or LoadRequest
        or FocusRequest
        or GoToHeadingRequest or GoToPageRequest or GoToAnchorRequest or AskAnchorRequest
        or VeilRequest or UnveilRequest
        or ThemeRequest);

    private void Post(EditorRequest request)
    {
        if (_disposed)
        {
            return;
        }
        if (IsEdit(request))
        {
            // Une insertion ou une mise en forme change le texte : il faudra le relire avant de dire qu'il est enregistré.
            _stale = true;
            _syncBeforeEdit = _lastSync;
        }
        if (_ready)
        {
            Send(request);
        }
        else
        {
            _pending.Enqueue(request);
        }
    }

    /// <summary>Ce qui arrive après la fermeture du moteur (un changement de thème, une frappe en attente) ne va nulle part.</summary>
    private void Send(EditorRequest request)
    {
        // Sa fenêtre fermée, le moteur n'est plus là : ce qui arrive encore ne va nulle part.
        if (!_disposed && _view.CoreWebView2 is { } web)
        {
            web.PostWebMessageAsJson(JsonSerializer.Serialize(request, VisualContract.Options));
        }
    }

    private void QueueTheme()
    {
        if (_ready && !_themeQueued)
        {
            _themeQueued = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                _themeQueued = false;
                SendTheme();
            });
        }
    }

    /// <summary>Le confort de lecture a changé : la page reprend la police des fiches.</summary>
    private static readonly DependencyProperty ComfortProbeProperty = DependencyProperty.Register(
        "ComfortProbe", typeof(ReadingComfort), typeof(VisualEditor), new PropertyMetadata(null, (sender, _) => ((VisualEditor)sender).QueueTheme()));

    /// <summary>
    /// La largeur que le texte d'une feuille sans fin ne dépasse pas dans la page, en pixels de la page (avant zoom) ;
    /// infinie : il prend toute la vue. La page en fait une colonne centrée (<c>--largeur-fiche</c>).
    /// </summary>
    public double TextWidth
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                QueueTheme();
            }
        }
    } = double.PositiveInfinity;

    /// <summary>
    /// La largeur, bords compris, jusqu'où peut aller sur une feuille sans fin et sans papier ce qui est plus large que la
    /// colonne de texte (un tableau, une image seule sur sa ligne, un dessin), comme en lecture ; infinie ou nulle : rien
    /// ne déborde. La page la reçoit en <c>--largeur-large</c>.
    /// </summary>
    public double WideWidth
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                QueueTheme();
            }
        }
    } = double.PositiveInfinity;

    /// <summary>Une largeur pour la page, en pixels ; « none » quand elle n'en est pas une.</summary>
    private static string CssWidth(double width) =>
        double.IsFinite(width) && width > 0 ? string.Create(CultureInfo.InvariantCulture, $"{Math.Round(width)}px") : "none";

    private void SendTheme()
    {
        var comfort = TryFindResource(ReadingComfort.ResourceKey) as ReadingComfort ?? ReadingComfort.Default;
        var variables = new Dictionary<string, string>
        {
            ["--taille-lecture"] = string.Create(CultureInfo.InvariantCulture, $"{Math.Round(comfort.Size, 2)}px"),
            ["--interligne-lecture"] = string.Create(CultureInfo.InvariantCulture, $"{Typography.ReadingLineSpacing}"),
            // La police des fiches, la même qu'en lecture ; les titres la prennent quand elle est manuscrite ou à chasse fixe.
            ["--police-lecture"] = comfort.CssFamily,
            ["--police-titre"] = comfort.HeadingsFollow ? comfort.CssFamily : "var(--police)",
            // La colonne du texte d'une feuille sans fin : la vue est plus large qu'elle, sa barre au bord de la fenêtre.
            ["--largeur-fiche"] = CssWidth(TextWidth),
            // Ce qui est plus large que la colonne (un tableau, une image, un dessin) peut aller jusque-là, comme en lecture.
            ["--largeur-large"] = CssWidth(WideWidth),
            // La feuille paraît en fondu à chaque texte chargé : la page a sa propre fenêtre, c'est elle qui l'anime. Durée
            // nulle quand les animations sont coupées.
            ["--duree-entree"] = string.Create(CultureInfo.InvariantCulture, $"{Math.Round(Transitions.DurationOf(this, DesignKeys.NormalDuration).TotalMilliseconds)}ms"),
            // Le plan fait glisser la fiche jusqu'au titre, comme en lecture : la même durée, la même famille d'animations.
            ["--duree-defilement"] = string.Create(CultureInfo.InvariantCulture, $"{Math.Round(Transitions.DurationOf(this, DesignKeys.NormalDuration, MotionKinds.Views).TotalMilliseconds)}ms"),
        };
        foreach (var (variable, resource) in ThemeColors)
        {
            if (TryFindResource(resource) is SolidColorBrush brush)
            {
                variables[variable] = string.Create(CultureInfo.InvariantCulture, $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}");
            }
        }
        if (TryFindResource("Kyf.Brush.Background") is SolidColorBrush { Color: var ground })
        {
            var dark = (0.2126 * ground.R) + (0.7152 * ground.G) + (0.0722 * ground.B) < 128;
            variables["--schema"] = dark ? "dark" : "light";
            variables["--clarte-min"] = string.Create(CultureInfo.InvariantCulture, $"{(dark ? TokenColor.ReadableLightnessOnDark : 0)}");
            variables["--clarte-max"] = string.Create(CultureInfo.InvariantCulture, $"{(dark ? 1 : TokenColor.ReadableLightnessOnLight)}");
            _view.DefaultBackgroundColor = new TokenColor(ground.A, ground.R, ground.G, ground.B).ToDrawingColor();
        }
        variables["--couleur-forcee"] = TryFindResource(DesignKeys.IsHighContrast) is true ? "currentColor" : string.Empty;
        Send(new ThemeRequest(variables));
    }
}
