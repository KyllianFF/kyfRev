using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace KyfRev.Presentation.Wpf.Shell;

/// <remarks>
/// Un avis qui ne vient d'aucune vue : ce que kyfRev a fait de lui-même à l'ouverture d'un coffre (la mise en page de ce poste
/// versée dans le coffre et dans les fiches, rangée 36E). Il se pose en pastille au bas de la page, et se ferme.
/// </remarks>
public sealed partial class ShellViewModel
{
    /// <summary>L'avis à montrer ; rien s'il n'y en a pas.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    public partial string? Notice { get; set; }

    /// <summary>Il y a un avis.</summary>
    public bool HasNotice => Notice is not null;

    /// <summary>Ferme l'avis.</summary>
    [RelayCommand]
    private void CloseNotice() => Notice = null;

    /// <summary>
    /// Montre un fichier pris d'ailleurs (rangée 35C) : dans l'espace de travail quand un coffre est ouvert, sinon par-dessus
    /// l'accueil ou le déverrouillage, sans menu. Rend de quoi revenir à ce qui était montré ; rien dans l'espace de travail, où
    /// le menu y suffit.
    /// </summary>
    public Action? ShowOutside(NavigationItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!IsWelcome)
        {
            Navigate(item);
            return null;
        }
        ClosePalette();
        IsHelpOpen = false;
        var before = Current;
        Current = item;
        return () =>
        {
            if (ReferenceEquals(Current, item))
            {
                Current = before;
            }
        };
    }
}
