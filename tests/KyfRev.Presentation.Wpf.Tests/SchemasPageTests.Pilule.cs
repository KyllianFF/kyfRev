using System.Text.Json.Nodes;
using KyfRev.DesignSystem.Tokens;

namespace KyfRev.Presentation.Wpf.Tests;

// La pilule « port · débit » (rangée 51B) : partout où un port s'écrit sur un câble, le débit du câble s'écrit avec lui.
public sealed partial class SchemasPageTests
{
    [EngineTest]
    [DataRow(ThemeKind.Light, false)]
    [DataRow(ThemeKind.Dark, false)]
    [DataRow(ThemeKind.Light, true)]
    public void Every_port_badge_carries_the_speed_of_its_cable(ThemeKind theme, bool narrow)
    {
        var schema = JsonNode.Parse(SalleServeursEmmelee())!.AsObject();
        schema["affichage"] = new JsonObject { ["densite"] = "detaille", ["ports"] = true };
        // Les câbles de la salle n'ont pas de débit : sans lui, la pastille ne dit que le port. On leur en donne un.
        foreach (var cable in schema["liens"]!.AsArray())
        {
            cable!["debit"] = 10000;
        }

        using var scene = new IslandScene(schema.ToJsonString(), theme: theme);
        OpenInAdvancedMode(scene);
        if (narrow)
        {
            Narrow(scene);
        }

        // Les pastilles de port du plan : toutes finissent par un débit, aucune ne le tait.
        const string ports = "[...document.querySelectorAll('svg.canevas text')].map((t) => t.textContent.trim()).filter((t) => /^(\\d+\\/\\d+|eno\\d|vmnic\\d|WAN\\d|LAN\\d)( |$)/.test(t))";
        scene.WaitFor($"{ports}.length > 0");
        Assert.AreEqual("0", TextOf(scene, $"String({ports}.filter((t) => !/ · \\d+(,\\d)?[GM]$/.test(t)).length)"), TextOf(scene, $"{ports}.join(' | ')"));

        // « Débit des faisceaux » est une option du menu Affichage, éteinte au départ.
        scene.Script("document.querySelector('button[aria-label=Affichage]').click()");
        const string option = "[...document.querySelectorAll('.menu-affichage label')].find((l) => l.textContent.includes('Débit des faisceaux'))?.querySelector('input')";
        scene.WaitFor($"{option} !== undefined");
        Assert.AreEqual("false", TextOf(scene, $"String({option}.checked)"));
        scene.Script($"{option}.click()");
        scene.WaitFor($"{option}.checked");
        scene.WaitFor("document.getAnimations().length === 0");
        scene.Picture($"schemas-pilule-{(theme == ThemeKind.Dark ? "sombre" : "clair")}{(narrow ? "-470" : string.Empty)}");
    }
}
