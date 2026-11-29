using System.Text.Json.Nodes;

namespace KyfRev.Presentation.Wpf.Schemas;

/// <summary>Ce qu'une fiche demande en ouvrant un schéma : son éditeur, un équipement choisi (34D), ou le dépannage (34B).</summary>
/// <param name="Id">Le schéma.</param>
/// <param name="Device">L'équipement à choisir dès l'ouverture ; rien : aucun.</param>
/// <param name="Page">La page où il est ; rien : celle de l'éditeur.</param>
/// <param name="Troubleshoot">Les réglages de « S'entraîner au dépannage » s'ouvrent, puis l'exercice.</param>
public sealed record SchemaOpening(string Id, string? Device = null, string? Page = null, bool Troubleshoot = false)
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
        return message.ToJsonString();
    }
}
