using System.Text.Json.Nodes;

namespace KyfRev.Presentation.Wpf.Schemas;

/// <summary>
/// Ce qu'une fiche demande en ouvrant un schéma : son éditeur, un équipement choisi (34D), le dépannage (34B), ou de le refaire de
/// mémoire (34C).
/// </summary>
/// <param name="Id">Le schéma.</param>
/// <param name="Device">L'équipement à choisir dès l'ouverture ; rien : aucun.</param>
/// <param name="Page">La page où il est ; rien : celle de l'éditeur.</param>
/// <param name="Troubleshoot">Les réglages de « S'entraîner au dépannage » s'ouvrent, puis l'exercice.</param>
/// <param name="FromMemory">Les réglages de « Refaire ce schéma de mémoire » (34C) s'ouvrent, puis la copie à remplir.</param>
/// <param name="InReview">La reconstruction vient d'une fiche en révision : son issue s'y écrira.</param>
public sealed record SchemaOpening(string Id, string? Device = null, string? Page = null, bool Troubleshoot = false, bool FromMemory = false, bool InReview = false)
{
    /// <summary>Le message à l'îlot.</summary>
    internal string ToJson()
    {
        var message = new JsonObject { ["kind"] = "open", ["id"] = Id };
        if (Device is not null)
        {
            message["equipement"] = Device;
        }
        if (Page is not null)
        {
            message["page"] = Page;
        }
        if (Troubleshoot)
        {
            message["depannage"] = true;
        }
        if (FromMemory)
        {
            message["memoire"] = true;
        }
        if (InReview)
        {
            message["revision"] = true;
        }
        return message.ToJsonString();
    }
}
