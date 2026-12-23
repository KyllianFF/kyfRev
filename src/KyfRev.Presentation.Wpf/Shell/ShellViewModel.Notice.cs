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

    /// <summary>L'avis montré qui nomme une fiche du coffre ouvert.</summary>
    private string? _vaultNotice;

    /// <summary>Montre un avis qui nomme une fiche du coffre ouvert : il s'en va avec lui (<see cref="ForgetVaultNotice"/>).</summary>
    public void TellOfVault(string text) => _vaultNotice = Notice = text;

    /// <summary>Le coffre se verrouille, ou laisse sa place à un autre : l'avis qui nommait une de ses fiches s'en va.</summary>
    public void ForgetVaultNotice()
    {
        if (Notice == _vaultNotice)
        {
            Notice = null;
        }
        _vaultNotice = null;
    }

    /// <summary>Ferme l'avis.</summary>
    [RelayCommand]
    private void CloseNotice() => Notice = null;

    /// <summary>
    /// Montre un fichier pris d'ailleurs (rangée 35C) : dans l'espace de travail quand un coffre est ouvert, sinon par-dessus
    /// l'accueil ou le déverrouillage, sans menu. Rend de quoi revenir à ce qui était montré ; rien dans l'espace de travail, où
    /// le menu y suffit. Dans un cas comme dans l'autre, la page d'avant est quittée (<see cref="GoTo"/>, <see cref="Depart"/>),
    /// et <paramref name="arrived"/> se fait une fois le fichier affiché : jamais pendant une fermeture, où il ne s'affiche pas.
    /// </summary>
    /// <param name="item">La page du fichier.</param>
    /// <param name="arrived">Ce qui se fait une fois le fichier affiché : son chargement.</param>
    public Action? ShowOutside(NavigationItem item, Action? arrived = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (!IsWelcome)
        {
            GoTo(item, arrived);
            return null;
        }
        NavigationItem? before = null;
        Depart(() =>
        {
            ClosePalette();
            IsHelpOpen = false;
            before = Current;
            Arrive(item);
            arrived?.Invoke();
        }, NameOf(item));
        return () => Depart(() =>
        {
            if (before is not null && ReferenceEquals(Current, item))
            {
                Arrive(before);
            }
        });
    }
}
