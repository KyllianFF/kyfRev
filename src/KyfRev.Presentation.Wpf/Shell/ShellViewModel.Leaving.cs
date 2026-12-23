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

    /// <summary><see cref="Arrive"/> pose la sélection du menu et la vue : les changements qu'il fait ne redemandent pas d'y aller.</summary>
    private bool _arriving;

    /// <summary>
    /// Une fermeture est en cours, de la demande à la fermeture de la fenêtre ou au retour, et pas seulement une fois la saisie
    /// arrêtée : rien ne quitte la page dont elle attend le texte.
    /// </summary>
    private bool HoldsTheView => IsLeaving || Leaving is { IsBusy: true };

    /// <summary>
    /// Va à la vue <paramref name="item"/>, puis fait <paramref name="arrived"/> une fois qu'elle est affichée et prévenue
    /// (<see cref="INavigationAware"/>) : ce qui la prépare passe après son arrivée, et jamais si l'on n'y va pas. Déjà
    /// affichée, <paramref name="arrived"/> se fait aussitôt. Rien tant que l'accueil est affiché, ni pendant une fermeture :
    /// la sélection du menu revient alors à la vue affichée. Aujourd'hui, on arrive toujours dans le même appel.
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
        if (!ReferenceEquals(item, Current))
        {
            Arrive(item);
        }
        arrived?.Invoke();
    }

    /// <summary>
    /// Quitte la page affichée sans entrée du menu (l'élément suivant d'une séance, un fichier pris d'ailleurs, son retour à
    /// l'accueil) : <paramref name="arrive"/> change la page. Rien pendant une fermeture. Aujourd'hui, on part toujours dans le
    /// même appel.
    /// </summary>
    /// <param name="arrive">Ce qui change la page.</param>
    public void Depart(Action arrive)
    {
        ArgumentNullException.ThrowIfNull(arrive);
        if (!HoldsTheView)
        {
            arrive();
        }
    }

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
    private void KeepSelection()
    {
        SelectedMain = MainNavigation.Contains(Current) ? Current : null;
        SelectedSecondary = SecondaryNavigation.Contains(Current) ? Current : null;
        SelectedTab = TabNavigation.Contains(Current) ? Current : null;
    }
}
