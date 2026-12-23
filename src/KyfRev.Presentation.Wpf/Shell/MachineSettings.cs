using System.ComponentModel;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Presentation.Wpf.Reading;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Les préférences de ce poste : lues une fois au démarrage, écrites à chaque changement, appliquées aussitôt. Un changement
/// peut venir de n'importe quel fil : la note d'une conversion du coffre s'écrit sur le sien (<see cref="Remember"/>), pendant
/// que l'interface change un réglage, ou attend cette conversion.
/// </summary>
public sealed class MachineSettings
{
    private readonly IMachinePreferencesStore _store;

    /// <summary>Le calcul, l'affectation et l'écriture d'un changement : deux fils ne s'y croisent pas, aucun ne perd l'autre.</summary>
    private readonly Lock _gate = new();

    private volatile MachinePreferences _current;

    /// <summary>Les préférences gardées dans <paramref name="store"/>.</summary>
    public MachineSettings(IMachinePreferencesStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _current = store.Load();
    }

    /// <summary>Les préférences en vigueur, lisibles depuis tout fil.</summary>
    public MachinePreferences Current => _current;

    /// <summary>Une préférence vient de changer.</summary>
    public event EventHandler? Changed;

    /// <summary>
    /// La mise en page de toutes les fiches du coffre ouvert, rangée dans le coffre et non sur ce poste (rangée 36E) : tenue ici
    /// pour que les vues qui lisent une fiche la trouvent avec le papier. La feuille sans fin sans coffre ouvert.
    /// </summary>
    public PageLayout VaultPage { get; private set; } = PageLayout.Default;

    /// <summary>Le coffre ouvert a cette mise en page pour toutes ses fiches : les vues la suivent aussitôt.</summary>
    public void SetVaultPage(PageLayout? page)
    {
        var next = page ?? PageLayout.Default;
        if (next == VaultPage)
        {
            return;
        }
        VaultPage = next;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Change une préférence : elle s'applique même si elle n'a pas pu être retenue, ce que dit le résultat faux. Les vues
    /// l'apprennent par <see cref="Changed"/>, sur le fil de l'appel : celui de l'interface.
    /// </summary>
    public bool Update(Func<MachinePreferences, MachinePreferences> change)
    {
        var (changed, saved) = Change(change);
        if (changed)
        {
            // Hors du verrou : une vue qui suit le changement peut en demander un autre.
            Changed?.Invoke(this, EventArgs.Empty);
        }
        return saved;
    }

    /// <summary>
    /// Retient ce que les vues ne montrent pas (les dossiers temporaires d'une conversion du coffre), depuis n'importe quel
    /// fil : sans <see cref="Changed"/>, rien ne passe par le fil de l'interface, qui peut attendre celui-ci. Le changement
    /// s'applique même s'il n'a pas pu être retenu, ce que dit le résultat faux.
    /// </summary>
    public bool Remember(Func<MachinePreferences, MachinePreferences> change) => Change(change).Saved;

    /// <summary>Calcule, applique et écrit un changement sous le verrou : s'il change quelque chose, et s'il est retenu.</summary>
    private (bool Changed, bool Saved) Change(Func<MachinePreferences, MachinePreferences> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        lock (_gate)
        {
            var next = change(_current);
            if (next == _current)
            {
                return (false, true);
            }
            _current = next;
            return (true, _store.Save(next));
        }
    }

    /// <summary>Écrit les réglages de ce poste dans un fichier choisi, à reprendre sur un autre ; faux si c'est impossible.</summary>
    public bool Export(string path) => _store.Export(Current, path);

    /// <summary>
    /// Remplace les réglages de ce poste par ceux d'un fichier exporté, en gardant ce qui ne vaut que pour ses coffres ; rend
    /// les réglages d'avant, pour « Annuler », ou rien si le fichier ne contient pas de réglages.
    /// </summary>
    public MachinePreferences? Import(string path)
    {
        if (_store.Import(path) is not { } imported)
        {
            return null;
        }
        var before = Current;
        Update(current => imported.KeepingLocal(current));
        return before;
    }

    /// <summary>
    /// Applique les préférences à l'apparence et à la coquille, maintenant et à chaque changement, et retient
    /// le zoom changé au clavier.
    /// </summary>
    public void Follow(AppearanceController appearance, ShellViewModel shell)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        ArgumentNullException.ThrowIfNull(shell);
        Apply(appearance, shell);
        Changed += (_, _) => Apply(appearance, shell);
        appearance.PropertyChanged += (_, e) =>
        {
            if (e is PropertyChangedEventArgs { PropertyName: nameof(AppearanceController.Preference) })
            {
                Update(preferences => preferences with { Theme = appearance.Preference });
            }
        };
        shell.PropertyChanged += (_, e) =>
        {
            if (e is PropertyChangedEventArgs { PropertyName: nameof(ShellViewModel.ChosenZoom) })
            {
                Update(preferences => preferences with { Zoom = shell.ChosenZoom });
            }
            if (e is PropertyChangedEventArgs { PropertyName: nameof(ShellViewModel.IsFocusMode) })
            {
                Update(preferences => preferences with { FocusMode = shell.IsFocusMode });
            }
            // « La dernière vue » : celle du menu qu'on vient d'ouvrir, retenue seulement quand on la demande.
            if (e is PropertyChangedEventArgs { PropertyName: nameof(ShellViewModel.Current) } && Current.FirstView == StartView.Last && !shell.IsWelcome
                && shell.AllNavigation.Concat(shell.HiddenNavigation).Any(item => ReferenceEquals(item, shell.Current)))
            {
                Update(preferences => preferences with { LastView = shell.Current.Id });
            }
        };
    }

    /// <summary>L'identifiant de la vue d'arrivée choisie ; vide pour Aujourd'hui, la première du menu.</summary>
    internal static string StartViewOf(MachinePreferences preferences) => preferences.FirstView switch
    {
        StartView.Sheets => CorePages.Sheets,
        StartView.Last => preferences.LastView,
        _ => string.Empty,
    };

    private void Apply(AppearanceController appearance, ShellViewModel shell)
    {
        var preferences = Current;
        appearance.Preference = preferences.Theme;
        appearance.ForcesHighContrast = preferences.HighContrast;
        appearance.ForcesReducedMotion = preferences.ReducedMotion;
        appearance.MotionOff = preferences.MotionOff;
        appearance.LargerTargets = preferences.LargerTargets;
        appearance.Resources[ReadingComfort.ResourceKey] = ReadingComfort.Of(preferences);
        // Les feuilles et leur papier : toute vue qui lit une fiche les trouve là, et suit leurs changements.
        if (!Equals(appearance.Resources[SheetPaper.ResourceKey], SheetPaper.Of(preferences, VaultPage)))
        {
            appearance.Resources[SheetPaper.ResourceKey] = SheetPaper.Of(preferences, VaultPage);
        }
        shell.SetMenuOrder(preferences.MenuOrder, preferences.HiddenMenu);
        ShortcutMap.Use(preferences.Shortcuts);
        shell.RefreshShortcuts();
        shell.SetZoom(preferences.Zoom);
        shell.IsFocusMode = preferences.FocusMode;
        shell.StartViewId = StartViewOf(preferences);
    }
}
