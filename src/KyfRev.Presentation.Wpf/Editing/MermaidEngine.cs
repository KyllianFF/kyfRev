using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Tokens;
using Microsoft.Web.WebView2.Core;

namespace KyfRev.Presentation.Wpf.Editing;

/// <summary>Un dessin de Mermaid.</summary>
/// <param name="Png">Son image, pour la lecture.</param>
/// <param name="Image">Son adresse <c>data:</c>, pour l'éditeur.</param>
/// <param name="Width">Sa largeur naturelle.</param>
/// <param name="Height">Sa hauteur naturelle.</param>
public sealed record MermaidPicture(ReadOnlyMemory<byte> Png, string Image, double Width, double Height);

/// <summary>Ce qui dessine les schémas et les graphiques.</summary>
public interface IMermaidEngine
{
    /// <summary>Dessine ce code avec ces couleurs ; rien s'il ne se dessine pas.</summary>
    /// <param name="code">Le code Mermaid.</param>
    /// <param name="theme">Les couleurs du thème, sous les noms de Mermaid.</param>
    Task<MermaidPicture?> DrawAsync(string code, IReadOnlyDictionary<string, string> theme);

    /// <summary>Fait une image d'un fichier SVG, où ni script ni adresse n'agissent ; rien s'il ne se lit pas.</summary>
    /// <param name="svg">Le contenu du fichier.</param>
    Task<MermaidPicture?> DrawSvgAsync(ReadOnlyMemory<byte> svg);

    /// <summary>Fait l'image d'un schéma réseau ; rien s'il ne se dessine pas.</summary>
    /// <param name="schema">Le texte du schéma.</param>
    /// <param name="colors">Ses couleurs, sous les noms de la page.</param>
    Task<MermaidPicture?> DrawNetworkAsync(string schema, IReadOnlyDictionary<string, string> colors);

    /// <summary>
    /// Fait l'image d'une formule que la lecture ne sait pas dessiner, composée par KaTeX à cette taille et dans cette couleur ;
    /// rien si elle ne se compose pas (une formule fausse) ou sans moteur.
    /// </summary>
    /// <param name="tex">La formule, en LaTeX.</param>
    /// <param name="block">Sur sa propre ligne (le style d'affichage de LaTeX).</param>
    /// <param name="size">La taille du texte, en pixels.</param>
    /// <param name="color">La couleur du texte, en <c>#rrggbb</c>.</param>
    Task<MermaidPicture?> DrawFormulaAsync(string tex, bool block, double size, string color) => Task.FromResult<MermaidPicture?>(null);
}

/// <summary>
/// Dessine les schémas et les graphiques dans une page cachée : le même moteur web que l'éditeur, aussi fermé, et qui ne voit
/// jamais le coffre. Il ne démarre qu'au premier schéma. Un dessin qui ne finit pas (une fiche piégée) ne bloque rien : le
/// moteur est fermé, et il repartira pour le suivant.
/// </summary>
public sealed class MermaidEngine : IMermaidEngine, IDisposable
{
    /// <summary>La clé sous laquelle les vues le trouvent, dans les ressources de l'application.</summary>
    public const string ResourceKey = "Kyf.Mermaid";

    private const string Host = "dessins.kyfrev.invalid";
    private const string StartAddress = $"https://{Host}/diagrammes.html";
    private const int CacheSize = 64;
    private const int LargestSvg = 5 * 1024 * 1024;
    private const int HiddenWidth = 1600;
    private const int HiddenHeight = 1200;
    private const int PopupWindow = unchecked((int)0x80000000);

    private readonly string _dataFolder;
    private readonly Dictionary<int, TaskCompletionSource<MermaidPicture?>> _pending = [];
    private readonly Dictionary<string, MermaidPicture> _cache = new(StringComparer.Ordinal);
    private TaskCompletionSource? _ready;
    private Task? _starting;
    private HwndSource? _window;
    private CoreWebView2Controller? _controller;
    private int _nextId;
    private int _generation;
    private bool _disposed;

    /// <summary>Un moteur qui garde ses données dans ce dossier.</summary>
    public MermaidEngine(string dataFolder)
    {
        _dataFolder = dataFolder;
    }

    /// <summary>Le temps qu'un dessin peut prendre.</summary>
    public TimeSpan Patience { get; set; } = TimeSpan.FromSeconds(20);

    /// <summary>Le nombre de dessins gardés, pour les essais.</summary>
    internal int CachedCount => _cache.Count;

    /// <summary>Les couleurs d'un thème, sous les noms de Mermaid.</summary>
    /// <param name="element">L'élément dont les ressources donnent le thème.</param>
    public static IReadOnlyDictionary<string, string> ThemeOf(FrameworkElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        string Color(ColorRole role) => element.TryFindResource(DesignKeys.Brush(role)) is SolidColorBrush brush
            ? string.Create(CultureInfo.InvariantCulture, $"#{brush.Color.R:x2}{brush.Color.G:x2}{brush.Color.B:x2}")
            : "gray";
        var ground = element.TryFindResource(DesignKeys.Brush(ColorRole.Background)) is SolidColorBrush { Color: var color } ? color : default;
        return new Dictionary<string, string>
        {
            ["darkMode"] = (0.2126 * ground.R) + (0.7152 * ground.G) + (0.0722 * ground.B) < 128 ? "true" : "false",
            ["background"] = Color(ColorRole.Background),
            ["primaryColor"] = Color(ColorRole.NavigationActiveBackground),
            ["primaryTextColor"] = Color(ColorRole.NavigationActiveText),
            ["primaryBorderColor"] = Color(ColorRole.Primary),
            ["secondaryColor"] = Color(ColorRole.PillPassageBackground),
            ["secondaryTextColor"] = Color(ColorRole.PillPassageText),
            ["secondaryBorderColor"] = Color(ColorRole.PillPassageText),
            ["tertiaryColor"] = Color(ColorRole.SurfaceAlt),
            ["tertiaryTextColor"] = Color(ColorRole.Text),
            ["tertiaryBorderColor"] = Color(ColorRole.TextSecondary),
            ["lineColor"] = Color(ColorRole.TextSecondary),
            ["textColor"] = Color(ColorRole.Text),
            ["titleColor"] = Color(ColorRole.Text),
            ["mainBkg"] = Color(ColorRole.NavigationActiveBackground),
            ["nodeBorder"] = Color(ColorRole.Primary),
            ["nodeTextColor"] = Color(ColorRole.NavigationActiveText),
            ["clusterBkg"] = Color(ColorRole.SurfaceAlt),
            ["edgeLabelBackground"] = Color(ColorRole.Background),
            ["actorBkg"] = Color(ColorRole.NavigationActiveBackground),
            ["actorTextColor"] = Color(ColorRole.NavigationActiveText),
            ["actorLineColor"] = Color(ColorRole.TextSecondary),
            ["signalColor"] = Color(ColorRole.Text),
            ["signalTextColor"] = Color(ColorRole.Text),
            ["labelTextColor"] = Color(ColorRole.Text),
            ["noteBkgColor"] = Color(ColorRole.PillPassageBackground),
            ["noteTextColor"] = Color(ColorRole.PillPassageText),
            ["pie1"] = Color(ColorRole.Primary),
            ["pie2"] = Color(ColorRole.PillPassageText),
            ["pie3"] = Color(ColorRole.TextSecondary),
            ["pie4"] = Color(ColorRole.Info),
            ["pie5"] = Color(ColorRole.Success),
            ["pie6"] = Color(ColorRole.Warning),
            ["pieTitleTextColor"] = Color(ColorRole.Text),
            ["pieSectionTextColor"] = Color(ColorRole.OnPrimary),
            ["pieLegendTextColor"] = Color(ColorRole.Text),
        };
    }

    /// <inheritdoc/>
    public async Task<MermaidPicture?> DrawAsync(string code, IReadOnlyDictionary<string, string> theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        if (_disposed)
        {
            return null;
        }
        return await AskAsync(string.Join('\n', theme.Values) + '\n' + code, id => new { id, code, theme }).ConfigureAwait(true);
    }

    /// <inheritdoc/>
    public async Task<MermaidPicture?> DrawSvgAsync(ReadOnlyMemory<byte> svg)
    {
        if (_disposed || svg.Length > LargestSvg)
        {
            return null;
        }
        var content = Convert.ToBase64String(svg.Span);
        return await AskAsync(content, id => new { id, svg = content }).ConfigureAwait(true);
    }

    /// <inheritdoc/>
    public async Task<MermaidPicture?> DrawNetworkAsync(string schema, IReadOnlyDictionary<string, string> colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        if (_disposed)
        {
            return null;
        }
        return await AskAsync(string.Join('\n', colors.Values) + '\n' + schema, id => new { id, reseau = schema, couleurs = colors }).ConfigureAwait(true);
    }

    /// <inheritdoc/>
    public async Task<MermaidPicture?> DrawFormulaAsync(string tex, bool block, double size, string color)
    {
        ArgumentNullException.ThrowIfNull(tex);
        ArgumentNullException.ThrowIfNull(color);
        if (_disposed)
        {
            return null;
        }
        var key = string.Create(CultureInfo.InvariantCulture, $"formule\n{block}\n{size}\n{color}\n{tex}");
        return await AskAsync(key, id => new { id, formule = tex, bloc = block, taille = size, couleur = color }).ConfigureAwait(true);
    }

    /// <summary>
    /// Oublie les dessins gardés, dont les clés sont le texte des schémas, et ferme la page cachée avec ce qu'elle a vu ; le
    /// moteur reste utilisable et repartira au prochain schéma. Un dessin demandé avant ne rend rien et n'est pas gardé.
    /// </summary>
    public void Reset()
    {
        _generation++;
        _cache.Clear();
        Stop();
    }

    private async Task<MermaidPicture?> AskAsync(string key, Func<int, object> request)
    {
        if (_cache.TryGetValue(key, out var known))
        {
            return known;
        }
        var generation = _generation;
        if (!await EnsureStartedAsync().ConfigureAwait(true) || _controller is null || generation != _generation)
        {
            return null;
        }
        var id = ++_nextId;
        var answer = new TaskCompletionSource<MermaidPicture?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = answer;
        _controller.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(request(id)));
        var first = await Task.WhenAny(answer.Task, Task.Delay(Patience)).ConfigureAwait(true);
        if (generation != _generation)
        {
            return null;
        }
        if (first != answer.Task)
        {
            Stop();
            return null;
        }
        var picture = await answer.Task.ConfigureAwait(true);
        if (picture is not null)
        {
            if (_cache.Count >= CacheSize)
            {
                _cache.Clear();
            }
            _cache[key] = picture;
        }
        return picture;
    }

    /// <summary>Exécute un script dans la page, pour les essais.</summary>
    internal async Task<string> RunScriptAsync(string script)
    {
        await EnsureStartedAsync().ConfigureAwait(true);
        return await _controller!.CoreWebView2.ExecuteScriptAsync(script).ConfigureAwait(true);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _disposed = true;
        Stop();
    }

    private void Stop()
    {
        foreach (var answer in _pending.Values)
        {
            answer.TrySetResult(null);
        }
        _pending.Clear();
        _controller?.Close();
        _controller = null;
        _window?.Dispose();
        _window = null;
        _starting = null;
        _ready = null;
    }

    private async Task<bool> EnsureStartedAsync()
    {
        var generation = _generation;
        try
        {
            _starting ??= StartAsync();
            await _starting.ConfigureAwait(true);
            return _controller is not null;
        }
        catch (Exception exception) when (exception is TimeoutException or WebView2RuntimeNotFoundException or InvalidOperationException or COMException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            // Un démarrage d'avant une remise à zéro n'arrête pas le moteur qui a pu repartir depuis.
            if (generation == _generation)
            {
                Stop();
            }
            return false;
        }
    }

    private async Task StartAsync()
    {
        var generation = _generation;
        var window = new HwndSource(new HwndSourceParameters("kyfRev")
        {
            WindowStyle = PopupWindow,
            PositionX = -32000,
            PositionY = -32000,
            Width = HiddenWidth,
            Height = HiddenHeight,
        });
        _window = window;
        var environment = await VisualEditor.EnvironmentOf(_dataFolder).ConfigureAwait(true);
        StillCurrent(generation);
        var controller = await environment.CreateCoreWebView2ControllerAsync(window.Handle).ConfigureAwait(true);
        if (generation != _generation)
        {
            controller.Close();
        }
        StillCurrent(generation);
        controller.Bounds = new Rectangle(0, 0, HiddenWidth, HiddenHeight);
        controller.IsVisible = true;
        _controller = controller;
        var web = controller.CoreWebView2;
        VisualEditor.Harden(web);
        web.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
        web.WebResourceRequested += (_, e) => VisualEditor.Serve(web, e, Host, path => VisualEditor.PageContent(path));
        web.WebMessageReceived += OnMessage;
        web.NavigationStarting += (_, e) => e.Cancel = e.Uri != StartAddress;
        web.ProcessFailed += (_, e) =>
        {
            if (WebProcesses.StopsThePage(e.ProcessFailedKind))
            {
                Stop();
            }
        };
        _ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        web.Navigate(StartAddress);
        await _ready.Task.WaitAsync(Patience).ConfigureAwait(true);
    }

    /// <summary>Un démarrage que <see cref="Reset"/> a interrompu s'arrête là : sa fenêtre est déjà fermée.</summary>
    private void StillCurrent(int generation)
    {
        if (generation != _generation)
        {
            throw new InvalidOperationException("Le moteur de dessin a été remis à zéro pendant son démarrage.");
        }
    }

    private void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        using var message = JsonDocument.Parse(e.WebMessageAsJson);
        var root = message.RootElement;
        var kind = root.GetProperty("kind").GetString();
        if (kind == "ready")
        {
            _ready?.TrySetResult();
            return;
        }
        var id = root.GetProperty("id").GetInt32();
        if (!_pending.Remove(id, out var answer))
        {
            return;
        }
        answer.TrySetResult(kind == "drawn"
            ? new MermaidPicture(
                Convert.FromBase64String(root.GetProperty("png").GetString()!),
                root.GetProperty("image").GetString()!,
                root.GetProperty("width").GetDouble(),
                root.GetProperty("height").GetDouble())
            : null);
    }
}
