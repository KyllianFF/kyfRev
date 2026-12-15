using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Applique l'apparence : le thème choisi ou celui de Windows, le contraste élevé dès que Windows
/// l'active ou qu'il est demandé ici (il passe avant tout choix), les animations réduites de même,
/// les petits boutons agrandis et la barre de titre assortie. Suit les changements faits dans
/// Windows sans redémarrage.
/// </summary>
public sealed partial class AppearanceController : ObservableObject, IDisposable
{
    /// <summary>
    /// Le sombre de kyfRev tant qu'on n'en a pas choisi un autre : celui de « comme Windows » quand Windows est en sombre, et
    /// celui où mène le bouton de thème. Il ne s'écrit qu'ici, pour que les deux ne divergent pas.
    /// </summary>
    public const ThemePreference DefaultDark = ThemePreference.Slate;

    private readonly DesignResources _design;
    private readonly ISystemAppearance _system;
    private readonly IWindowChrome _chrome;
    private readonly Dispatcher _dispatcher;
    private readonly List<Window> _windows = [];

    /// <summary>Applique tout de suite l'apparence de Windows.</summary>
    public AppearanceController(DesignResources design, ISystemAppearance system, IWindowChrome chrome)
    {
        ArgumentNullException.ThrowIfNull(design);
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(chrome);
        _design = design;
        _system = system;
        _chrome = chrome;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _system.Changed += OnSystemChanged;
        Apply();
    }

    /// <summary>Thème choisi ; comme Windows par défaut.</summary>
    [ObservableProperty]
    public partial ThemePreference Preference { get; set; }

    /// <summary>
    /// Le dernier sombre choisi, celui où revient le bouton de thème : « Sombre » quitté ramène à « Sombre », qu'on l'ait
    /// quitté par le bouton ou dans les Paramètres. Retenu tant que kyfRev est ouvert.
    /// </summary>
    public ThemePreference ChosenDark { get; private set; } = DefaultDark;

    /// <summary>Contraste élevé, même si Windows ne l'active pas.</summary>
    [ObservableProperty]
    public partial bool ForcesHighContrast { get; set; }

    /// <summary>Animations réduites, même si Windows ne le demande pas.</summary>
    [ObservableProperty]
    public partial bool ForcesReducedMotion { get; set; }

    /// <summary>Les familles d'animations coupées dans les Paramètres.</summary>
    [ObservableProperty]
    public partial MotionFamilies MotionOff { get; set; }

    /// <summary>Les petits boutons sont agrandis.</summary>
    [ObservableProperty]
    public partial bool LargerTargets { get; set; }

    /// <summary>Thème en vigueur.</summary>
    public ThemeKind Theme => _design.Theme;

    /// <summary>Le fond en vigueur est sombre : « Sombre », « Ardoise », ou un contraste élevé sombre.</summary>
    public bool IsDark => _design.IsDark;

    /// <summary>Windows est en contraste élevé : ses couleurs passent avant tout choix de thème.</summary>
    public bool FollowsWindowsContrast => _system.HighContrast;

    /// <summary>Ressources du design system, à fusionner dans celles de l'application.</summary>
    public ResourceDictionary Resources => _design.Dictionary;

    /// <summary>Accorde la barre de titre de <paramref name="window"/> au thème, dès qu'elle existe.</summary>
    public void Attach(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        _windows.Add(window);
        window.SourceInitialized += (_, _) => ApplyTitleBar(window);
        window.Closed += (_, _) => _windows.Remove(window);
        ApplyTitleBar(window);
    }

    /// <summary>Cesse de suivre Windows.</summary>
    public void Dispose() => _system.Changed -= OnSystemChanged;

    partial void OnPreferenceChanged(ThemePreference value)
    {
        if (value is ThemePreference.Dark or ThemePreference.Slate)
        {
            ChosenDark = value;
        }
        Apply();
    }

    partial void OnForcesHighContrastChanged(bool value) => Apply();

    partial void OnForcesReducedMotionChanged(bool value) => Apply();

    // Les mêmes familles, sous leur nom du design system : mêmes valeurs (un essai le vérifie).
    partial void OnMotionOffChanged(MotionFamilies value) => _design.MotionOff = (MotionKinds)(int)value;

    partial void OnLargerTargetsChanged(bool value) => _design.LargerTargets = value;

    /// <summary>Le thème va changer : rien n'a encore changé de couleur.</summary>
    public event EventHandler? ThemeChanging;

    private void OnSystemChanged(object? sender, EventArgs e) => _dispatcher.BeginInvoke(Apply);

    private void Apply()
    {
        // « Comme Windows » : le clair, ou le sombre par défaut de kyfRev.
        var windows = _system.PrefersDarkTheme ? DefaultDark : ThemePreference.Light;
        var chosen = (Preference == ThemePreference.System ? windows : Preference) switch
        {
            ThemePreference.Dark => ThemeKind.Dark,
            ThemePreference.Slate => ThemeKind.Slate,
            _ => ThemeKind.Light,
        };
        // Le contraste de Windows prend ses couleurs ; forcé dans kyfRev, il garde le thème choisi, clair ou sombre.
        var palette = _system.HighContrast
            ? HighContrastPalette.Windows
            : chosen is ThemeKind.Dark or ThemeKind.Slate ? HighContrastPalette.Dark : HighContrastPalette.Light;
        var theme = _system.HighContrast || ForcesHighContrast ? ThemeKind.HighContrast : chosen;
        if (theme != _design.Theme || (theme == ThemeKind.HighContrast && palette != _design.HighContrastPalette))
        {
            // Les couleurs vont changer : qui veut garder l'image d'avant (la fenêtre, pour un fondu) la prend maintenant.
            ThemeChanging?.Invoke(this, EventArgs.Empty);
        }
        _design.HighContrastPalette = palette;
        _design.Theme = theme;
        _design.ReducedMotion = _system.ReducedMotion || ForcesReducedMotion;
        foreach (var window in _windows)
        {
            ApplyTitleBar(window);
        }
        OnPropertyChanged(nameof(Theme));
    }

    /// <summary>Ce qui dépasse de l'écran d'une fenêtre agrandie, en pixels.</summary>
    internal WindowOverhang MaximizedOverhang(nint window) => _chrome.MaximizedOverhang(window);

    /// <summary>Agrandie, la fenêtre laisse de quoi faire apparaître une barre des tâches masquée ; vrai si elle a rogné sa zone cliente.</summary>
    internal bool LeaveRoomForHiddenTaskbar(nint window, nint calcSizeParameters) => _chrome.LeaveRoomForHiddenTaskbar(window, calcSizeParameters);

    /// <summary>Le cadre et la zone cliente de la fenêtre recalculés par Windows, comme après un redimensionnement.</summary>
    internal void RefreshFrame(nint window) => _chrome.RefreshFrame(window);

    /// <summary>Ce qui se voit vraiment de la fenêtre, en pixels ; vide si Windows ne le dit pas.</summary>
    internal ScreenBounds VisibleBounds(nint window) => _chrome.VisibleBounds(window);

    /// <summary>L'espace de travail de l'écran où se trouve la fenêtre, en pixels.</summary>
    internal ScreenArea WorkArea(nint window) => _chrome.WorkArea(window);

    private void ApplyTitleBar(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle != 0)
        {
            _chrome.UseDarkTitleBar(handle, _design.IsDark);
        }
    }
}
