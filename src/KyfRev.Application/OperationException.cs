namespace KyfRev.Application;

/// <summary>
/// Opération refusée par un port (coffre, disque…), avec un message en français prêt à afficher.
/// Les cas d'usage la changent en <see cref="Outcome{T}"/> refusé ; toute autre exception est
/// une erreur de programmation et remonte telle quelle.
/// </summary>
public abstract class OperationException : Exception
{
    /// <summary>Refus sans précision.</summary>
    protected OperationException()
    {
    }

    /// <summary>Refus avec le message donné.</summary>
    protected OperationException(string message)
        : base(message)
    {
    }

    /// <summary>Refus avec le message donné et sa cause.</summary>
    protected OperationException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// Ce qui a empêché l'opération, pour autant que le port le sache. <see cref="RefusalCause.Unreachable"/> n'est ici qu'un
    /// soupçon quand il vient d'un coffre (un dossier manque, et c'est peut-être tout le coffre) :
    /// <see cref="UseCases.VaultHost"/> le vérifie.
    /// </summary>
    public virtual RefusalCause Cause => RefusalCause.Refused;

    /// <summary>
    /// Le message dit une règle de kyfRev, de sa main (« Ce coffre est ouvert en lecture seule… ») : ni texte du disque, ni
    /// chemin. Il peut se redire ailleurs que là où l'opération a été demandée. Faux sans précision : un message que l'on ne
    /// connaît pas ne se redit pas.
    /// </summary>
    public virtual bool IsRule => false;

    /// <summary>
    /// La sorte de refus, pour un journal : un nom de code, jamais un chemin ni un texte venu d'ailleurs, à la différence du
    /// message. Sans précision, le nom du type.
    /// </summary>
    public virtual string Nature => GetType().Name;
}
