using KyfRev.Application.Model;

namespace KyfRev.Application.Ports;

/// <summary>
/// Ce qui répond à l'assistant. Rien ne part sans une demande explicite : ni à l'ouverture, ni en arrière-plan. Celui qui
/// répond lit ce qu'on lui confie et rend du texte ; il n'écrit rien, ne lit aucun fichier et ne va pas sur le web.
/// </summary>
public interface IAssistantEngine
{
    /// <summary>Le programme qui répond est installé sur ce poste. Ne lance rien.</summary>
    bool IsInstalled();

    /// <summary>Pose une demande. Ne lève pas : une panne est dans la réponse.</summary>
    Task<AssistantAnswer> AskAsync(AssistantRequest request, CancellationToken cancellation);
}
