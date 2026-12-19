namespace KyfRev.Application.Ports;

/// <summary>
/// La raison que montre l'écran de Windows quand kyfRev retient l'arrêt de la session, la déconnexion ou le redémarrage : posée
/// sur la fenêtre qui répond à Windows, avant de lui répondre, et retirée dès que la fermeture est réglée. Toujours depuis le fil
/// qui a créé la fenêtre.
/// </summary>
public interface IShutdownBlock
{
    /// <summary>Pose la raison <paramref name="reason"/> sur la fenêtre <paramref name="window"/> ; faux si Windows la refuse.</summary>
    bool Block(nint window, string reason);

    /// <summary>Retire la raison posée sur la fenêtre <paramref name="window"/> ; faux s'il n'y en avait pas.</summary>
    bool Unblock(nint window);
}
