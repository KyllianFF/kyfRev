namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Où en est la fin de session de Windows (arrêt, redémarrage, déconnexion), pour la fenêtre qui en décide et pour
/// l'application qui range en partant : ce qu'on a répondu à Windows, si la fermeture de l'application a commencé, et ce qui en
/// découle pour une mise à jour prévue, qui ne s'installe jamais pendant que Windows termine la session.
/// </summary>
public sealed class SessionEndState
{
    /// <summary>Windows termine la session, de l'avis de kyfRev : un tour accepté, ou une fermeture finie après un refus.</summary>
    public bool IsEnding { get; private set; }

    /// <summary>
    /// Un tour de Windows a été refusé pendant cette fermeture : si elle finit (le texte enregistré, ou laissé), c'est que Windows
    /// reprend l'arrêt. Effacé par « Revenir », ou par une nouvelle fermeture demandée.
    /// </summary>
    public bool WasRefused { get; private set; }

    /// <summary>La session est finie pour de bon (<c>WM_ENDSESSION</c>, vrai) : plus rien ne change.</summary>
    public bool HasEnded { get; private set; }

    /// <summary>
    /// La fermeture de l'application a commencé : la session finie, ou WPF qui lance la sienne (sa fenêtre cachée a accepté). La
    /// fenêtre se ferme alors sans rien redemander.
    /// </summary>
    public bool AppClosing { get; private set; }

    /// <summary>Une mise à jour prévue peut s'installer quand kyfRev se ferme : pas pendant que Windows termine la session.</summary>
    public bool MayInstallUpdateOnExit => !IsEnding && !HasEnded;

    /// <summary>La fenêtre accepte le tour : rien ne reste à enregistrer.</summary>
    public void Accept()
    {
        IsEnding = true;
    }

    /// <summary>La fenêtre refuse le tour : la session ne se termine pas, et cette fermeture le retient. Sans effet, la session finie.</summary>
    public void Refuse()
    {
        if (!HasEnded)
        {
            IsEnding = false;
            WasRefused = true;
        }
    }

    /// <summary>
    /// Le tour est fini sans que la session se termine (<c>WM_ENDSESSION</c>, faux) : kyfRev continue, sauf si sa fermeture a déjà
    /// commencé.
    /// </summary>
    public void GoOn()
    {
        if (!AppClosing)
        {
            IsEnding = false;
        }
    }

    /// <summary>La fenêtre cachée de WPF a accepté : WPF lance sa propre fermeture.</summary>
    public void WpfCloses()
    {
        IsEnding = true;
        AppClosing = true;
    }

    /// <summary>La session est finie pour de bon : l'application range, puis se ferme.</summary>
    public void End()
    {
        HasEnded = true;
        IsEnding = true;
        AppClosing = true;
    }

    /// <summary>
    /// La fermeture retenue par un refus a fini, le texte enregistré ou laissé : Windows reprend l'arrêt, et la mise à jour
    /// attendra.
    /// </summary>
    public void ClosingFinished()
    {
        if (WasRefused)
        {
            IsEnding = true;
        }
    }

    /// <summary>« Revenir », ou une nouvelle fermeture demandée : le refus de tout à l'heure ne compte plus.</summary>
    public void Restart()
    {
        WasRefused = false;
        if (!AppClosing)
        {
            IsEnding = false;
        }
    }
}
