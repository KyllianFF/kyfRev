using System.Text;
using System.Text.Json.Nodes;
using KyfRev.Infrastructure.Vault.Format;
using KyfRev.Infrastructure.Vault.Json;
using KyfRev.Infrastructure.Vault.Links;

namespace KyfRev.Infrastructure.Vault.Tests;

/// <summary>
/// Ce que la rangée 36 ajoute à <c>.suivi/coffre.json</c> : la durée de garde des sauvegardes (« garder ») et la mise en page
/// de toutes les fiches (« miseEnPage »). Un coffre qui ne s'en sert pas garde son fichier, octet pour octet.
/// </summary>
[TestClass]
public sealed class KeepAndPageTests
{
    private const string Settings = """
        {
          "format": 1,
          "id": "v_01JA8Z3K5Q6WXYZABCDEFGHJKM",
          "creeLe": "2026-10-09"
        }
        """;

    [TestMethod]
    public void Without_them_the_file_is_written_as_before()
    {
        var settings = VaultSettingsFile.Read(Encoding.UTF8.GetBytes(Settings));
        Assert.AreEqual(RotationPolicy.Default, settings.Keep);
        Assert.AreEqual(PageLayout.Default, settings.Page);
        var written = Encoding.UTF8.GetString(settings.Write());
        Assert.DoesNotContain("garder", written);
        Assert.DoesNotContain("miseEnPage", written);
        Assert.AreEqual(written, Encoding.UTF8.GetString((settings with { Keep = new RotationPolicy(), Page = new PageLayout() }).Write()));
    }

    [TestMethod]
    public void The_keep_and_the_layout_are_written_and_read_back()
    {
        var settings = VaultSettingsFile.Read(Encoding.UTF8.GetBytes(Settings)) with
        {
            Keep = new RotationPolicy(7, 4, 12),
            Page = new PageLayout(PageFormat.A5, Landscape: true, MarginCm: 1.27),
        };
        var written = settings.Write();
        var root = JsonNode.Parse(written)!.AsObject();

        Assert.AreEqual(7, (int?)root["sauvegardes"]!["garder"]!["jours"]);
        Assert.AreEqual(4, (int?)root["sauvegardes"]!["garder"]!["semaines"]);
        Assert.AreEqual(12, (int?)root["sauvegardes"]!["garder"]!["mois"]);
        Assert.AreEqual("a5 paysage 1.27", (string?)root["miseEnPage"]);
        var read = VaultSettingsFile.Read(written);
        Assert.AreEqual(settings.Keep, read.Keep);
        Assert.AreEqual(settings.Page, read.Page);
        CollectionAssert.AreEqual(written, read.Write());
    }

    [TestMethod]
    public void Unknown_properties_of_the_keep_are_kept_and_a_strange_layout_does_not_close_the_vault()
    {
        const string json = """
            {
              "format": 1, "id": "v_X", "creeLe": "2026-10-09",
              "sauvegardes": { "rotation": true, "garder": { "jours": 14, "semaines": 8, "mois": 24, "ans": 2 } },
              "miseEnPage": 12
            }
            """;
        var settings = VaultSettingsFile.Read(Encoding.UTF8.GetBytes(json));
        Assert.AreEqual(RotationPolicy.Default, settings.Keep);
        Assert.AreEqual(PageLayout.Default, settings.Page, "une mise en page illisible : la feuille sans fin");
        var written = JsonNode.Parse(settings.Write())!.AsObject();
        Assert.AreEqual(2, (int?)written["sauvegardes"]!["garder"]!["ans"], "la section reste pour ce qu'elle a d'inconnu");
        Assert.IsFalse(written["sauvegardes"]!["garder"]!.AsObject().ContainsKey("jours"));
    }

    [TestMethod]
    [DataRow("0")]
    [DataRow("1000")]
    [DataRow("\"14\"")]
    public void A_keep_out_of_bounds_is_refused(string days)
    {
        var json = $$"""{ "format": 1, "id": "v_X", "creeLe": "2026-10-09", "sauvegardes": { "rotation": true, "garder": { "jours": {{days}}, "semaines": 8, "mois": 24 } } }""";
        Assert.ThrowsExactly<VaultFormatException>(() => VaultSettingsFile.Read(Encoding.UTF8.GetBytes(json)));
    }

    [TestMethod]
    public void The_lines_of_kyfrev_are_not_read_in_an_excerpt()
    {
        const string body = "<!-- kyfrev page A5 paysage marges=1,27 -->\n\n# Mitose\n\nTexte.\n\n<!-- kyfrev saut-de-page -->\n\n<!-- un commentaire -->\n";
        Assert.AreEqual("Texte. <!-- un commentaire -->", SheetExcerpts.PlainText(body, "Mitose"));
    }
}
