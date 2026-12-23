using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Ouvre dans la fenêtre les fichiers Markdown pris d'ailleurs (rangée 35C) : un double clic dans l'Explorateur, « Ouvrir avec »,
/// un lien d'un tel fichier vers un autre de son dossier. Chacun s'ouvre en lecture.
/// </summary>
public sealed class OutsideFileOpener
{
    private readonly ShellViewModel _shell;
    private readonly OutsideFileServices _services;

    /// <param name="shell">La fenêtre.</param>
    /// <param name="services">Ce dont un fichier d'ailleurs a besoin ; ses liens vers d'autres fichiers passent par cet ouvreur.</param>
    public OutsideFileOpener(ShellViewModel shell, OutsideFileServices services)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(services);
        _shell = shell;
        _services = services with
        {
            OpenOther = Open,
            Leave = shell.Leaving is null ? null : () => shell.Leaving.DepartAsync(),
            Tell = said => shell.Notice = said,
        };
    }

    /// <summary>Ouvre le fichier <paramref name="path"/>, en lecture ; il ne se lit qu'une fois sa page affichée.</summary>
    public void Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Action? back = null;
        // Sans coffre ouvert, il passe par-dessus l'accueil : la page offre d'y revenir.
        var page = new OutsideFilePageViewModel(path, _services) { Close = _shell.IsWelcome ? () => back?.Invoke() : null };
        back = _shell.ShowOutside(new NavigationItem(CorePages.Outside, OutsideText.Page, Icons.Document, int.MaxValue, page), () => page.LoadCommand.Execute(null));
    }
}
