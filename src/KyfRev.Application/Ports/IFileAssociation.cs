namespace KyfRev.Application.Ports;

/// <summary>
/// kyfRev proposé à Windows pour ouvrir les fichiers <c>.md</c> (rangée 35C), pour l'utilisateur seul : demandé dans
/// Paramètres › Démarrage, jamais imposé. Windows garde le dernier mot, dans « Ouvrir avec ».
/// </summary>
public interface IFileAssociation
{
    /// <summary>kyfRev est proposé pour les fichiers <c>.md</c>.</summary>
    bool IsOffered { get; }

    /// <summary>Le propose, ou ne le propose plus ; seul ce que kyfRev a écrit est retiré.</summary>
    void Offer(bool offered);
}
