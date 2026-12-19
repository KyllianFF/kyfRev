using CommunityToolkit.Mvvm.ComponentModel;

namespace KyfRev.Presentation.Wpf.Shell;

/// <remarks>
/// La fermeture de kyfRev quand quelque chose n'est pas enregistré (rangée 60) : son déroulé est dans <see cref="ClosingFlow"/> ;
/// la coquille en montre l'attente.
/// </remarks>
public sealed partial class ShellViewModel
{
    /// <summary>La fermeture (la racine de composition la donne) : son message se pose sur toutes les vues ; rien, la fenêtre se ferme tout de suite.</summary>
    public ClosingFlow? Closing { get; set; }

    /// <summary>
    /// kyfRev attend un enregistrement avant de se fermer depuis plus d'une demi-seconde, ou demande quoi faire : la saisie
    /// s'arrête, les éditeurs web sont recouverts de leur image, et rien ne change de vue tant que l'on n'est pas revenu.
    /// </summary>
    [ObservableProperty]
    public partial bool IsClosing { get; internal set; }
}
