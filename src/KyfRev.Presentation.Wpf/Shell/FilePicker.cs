using Microsoft.Win32;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>Le choix d'un fichier par l'utilisateur, à écrire ou à lire.</summary>
public interface IFilePicker
{
    /// <summary>Le fichier où écrire ; rien si l'utilisateur renonce.</summary>
    string? Save(string title, string filter, string name);

    /// <summary>Le fichier à lire ; rien si l'utilisateur renonce.</summary>
    string? Open(string title, string filter);
}

/// <summary>Les sélecteurs de fichiers de Windows, ouverts au-dessus de la fenêtre principale.</summary>
public sealed class FilePicker : IFilePicker
{
    private readonly Func<FileDialog, bool?> _show;

    /// <summary>Les sélecteurs de Windows.</summary>
    public FilePicker()
        : this(dialog => System.Windows.Application.Current?.MainWindow is { } owner ? dialog.ShowDialog(owner) : dialog.ShowDialog())
    {
    }

    /// <summary>Des sélecteurs dont l'affichage est fourni (essais).</summary>
    internal FilePicker(Func<FileDialog, bool?> show)
    {
        _show = show;
    }

    /// <inheritdoc/>
    public string? Save(string title, string filter, string name)
    {
        var dialog = new SaveFileDialog { Title = title, Filter = filter, FileName = name, OverwritePrompt = true, AddExtension = true };
        return _show(dialog) == true ? dialog.FileName : null;
    }

    /// <inheritdoc/>
    public string? Open(string title, string filter)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = filter, Multiselect = false, CheckFileExists = true };
        return _show(dialog) == true ? dialog.FileName : null;
    }
}
