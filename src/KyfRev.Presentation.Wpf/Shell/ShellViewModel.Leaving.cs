using CommunityToolkit.Mvvm.ComponentModel;

namespace KyfRev.Presentation.Wpf.Shell;

/// <remarks>
/// La fermeture de kyfRev quand quelque chose n'est pas enregistré (rangée 60) : son déroulé est dans <see cref="LeavingFlow"/> ;
/// la coquille en montre l'attente. Changer de vue passe par un seul chemin (<see cref="GoTo"/>, <see cref="Depart"/>), où
/// <see cref="Arrive"/> est le seul à poser la vue affichée : pendant une fermeture, aucune sortie ne change de vue, dès la
/// demande, et ce qui se fait « une fois arrivé » ne part jamais si l'on n'arrive pas.
/// </remarks>
public sealed partial class ShellViewModel
{
    /// <summary>La fermeture (la racine de composition la donne) : son message se pose sur toutes les vues ; rien, la fenêtre se ferme tout de suite.</summary>
    public LeavingFlow? Leaving { get; set; }

    /// <summary>
    /// kyfRev attend un enregistrement avant de se fermer depuis plus d'une demi-seconde, ou demande quoi faire : la saisie
    /// s'arrête, les éditeurs web sont recouverts de leur image, et rien ne change de vue tant que l'on n'est pas revenu.
    /// </summary>
    [ObservableProperty]
    public partial bool IsLeaving { get; internal set; }

    /// <summary>
    /// Une frappe (vrai) ou un clic (faux) dans la fenêtre : l'utilisateur est là, et un verrouillage qui restait à faire
    /// (<see cref="VaultLocking"/>) s'annule.
    /// </summary>
    internal event EventHandler<bool>? Touched;

    /// <summary>La fenêtre vient de recevoir une frappe (<paramref name="byKey"/>) ou un clic.</summary>
    internal void Touch(bool byKey) => Touched?.Invoke(this, byKey);

    /// <summary>
    /// Le clavier entre dans un éditeur web, dont les frappes ne passent pas par la fenêtre : par un clic de l'utilisateur, ou de
    /// lui-même, quand le voile se retire. Seul <see cref="VaultLocking"/> sait si quelqu'un a touché à quelque chose.
    /// </summary>
    internal event EventHandler? WebEntered;

    /// <summary>La fenêtre vient de voir le clavier entrer dans un éditeur web.</summary>
    internal void EnterWeb() => WebEntered?.Invoke(this, EventArgs.Empty);

    /// <summary>Le clavier est dans un éditeur web, la fenêtre au premier plan (la fenêtre le donne) ; rien : jamais.</summary>
    internal Func<bool>? WebHoldsKeyboard { get; set; }

    /// <summary><see cref="Arrive"/> pose la sélection du menu et la vue : les changements qu'il fait ne redemandent pas d'y aller.</summary>
    private bool _arriving;

    /// <summary>
    /// Une fermeture est en cours, de la demande à la fermeture de la fenêtre ou au retour, et pas seulement une fois la saisie
    /// arrêtée : rien ne quitte la page dont elle attend le texte. Un départ, lui, laisse changer sa destination.
    /// </summary>
    private bool HoldsTheView => (IsLeaving && Leaving is not { IsDeparting: true }) || Leaving is { IsBusy: true, IsDeparting: false };

    /// <summary>
    /// Va à la vue <paramref name="item"/>, puis fait <paramref name="arrived"/> une fois qu'elle est affichée et prévenue
    /// (<see cref="INavigationAware"/>) : ce qui la prépare passe après son arrivée, et jamais si l'on n'y va pas. Déjà
    /// affichée, <paramref name="arrived"/> se fait aussitôt, et un départ en cours s'arrête : on y reste. Rien tant que l'accueil
    /// est affiché, ni pendant une fermeture : la sélection du menu revient alors à la vue affichée. La page affichée se quitte
    /// d'abord (<see cref="LeavingFlow.Leave"/>) : rien à enregistrer, on arrive dans le même appel ; sinon, une fois enregistrée.
    /// </summary>
    /// <param name="item">La vue où aller.</param>
    /// <param name="arrived">Ce qui se fait une fois arrivé ; rien : rien de plus.</param>
    public void GoTo(NavigationItem item, Action? arrived = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (IsWelcome || HoldsTheView)
        {
            KeepSelection();
            return;
        }
        if (ReferenceEquals(item, Current))
        {
            Leaving?.Stay();
            arrived?.Invoke();
            return;
        }
        var listed = IsListed(item);
        void Go()
        {
            // Partie entre-temps (un module désactivé pendant l'attente) : on reste sur la page, qui est enregistrée.
            if (listed && !IsListed(item))
            {
                KeepSelection();
                return;
            }
            Arrive(item);
            arrived?.Invoke();
        }
        Leave(Go, NameOf(item));
    }

    /// <summary>
    /// Quitte la page affichée sans entrée du menu (l'élément suivant d'une séance, un fichier pris d'ailleurs, son retour à
    /// l'accueil) : <paramref name="arrive"/> change la page, une fois la page affichée quittée comme par <see cref="GoTo"/>. Rien
    /// pendant une fermeture.
    /// </summary>
    /// <param name="arrive">Ce qui change la page.</param>
    /// <param name="destination">Le nom de ce qui s'ouvre, pour le message ; rien : « … quittera la fiche ».</param>
    public void Depart(Action arrive, string? destination = null)
    {
        ArgumentNullException.ThrowIfNull(arrive);
        if (!HoldsTheView)
        {
            Leave(arrive, destination);
        }
    }

    /// <summary>La vue est dans le menu, masquée comprise, ou c'est la galerie.</summary>
    private bool IsListed(NavigationItem item) => ReferenceEquals(item, Gallery) || AllNavigation.Concat(HiddenNavigation).Contains(item);

    /// <summary>La page affichée se quitte, puis <paramref name="arrive"/> ; sans fermeture donnée, tout de suite.</summary>
    private void Leave(Action arrive, string? destination)
    {
        if (Leaving is { } flow)
        {
            // Refusé sans départ (un verrouillage en cours) : la sélection du menu revient à la vue affichée.
            if (!flow.Leave(arrive, destination) && !flow.IsDeparting)
            {
                KeepSelection();
            }
        }
        else
        {
            arrive();
        }
    }

    /// <summary>
    /// Le nom de la vue <paramref name="item"/> tel que le message le dit, connu sans lire le coffre : celui du menu, le titre d'une
    /// fiche déjà lue, le nom d'un fichier pris d'ailleurs ; rien pour une page qui ne porte encore que son genre (« Fiche »).
    /// </summary>
    internal static string? NameOf(NavigationItem item) => item.Page switch
    {
        Pages.SheetPageViewModel { Reading: { } reading } => reading.Title,
        Pages.OutsideFilePageViewModel outside => outside.Title,
        _ when item.Id is CorePages.Sheet or CorePages.Outside or "passage" or "seance" => null,
        _ => item.Label,
    };

    /// <summary>Affiche la vue <paramref name="item"/> : la sélection du menu la suit, puis la vue change et est prévenue.</summary>
    private void Arrive(NavigationItem item)
    {
        _arriving = true;
        try
        {
            if (MainNavigation.Contains(item))
            {
                SelectedMain = item;
                SelectedSecondary = null;
            }
            else if (SecondaryNavigation.Contains(item))
            {
                SelectedSecondary = item;
                SelectedMain = null;
            }
            else
            {
                SelectedMain = null;
                SelectedSecondary = null;
            }
            Current = item;
        }
        finally
        {
            _arriving = false;
        }
    }

    /// <summary>
    /// La sélection du menu, des onglets compris, revient à la vue affichée : un clic dans le menu (même montré au survol) ou
    /// dans les onglets n'a pas changé de vue.
    /// </summary>
    internal void KeepSelection()
    {
        SelectedMain = MainNavigation.Contains(Current) ? Current : null;
        SelectedSecondary = SecondaryNavigation.Contains(Current) ? Current : null;
        SelectedTab = TabNavigation.Contains(Current) ? Current : null;
    }
}
