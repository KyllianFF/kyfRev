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
}
