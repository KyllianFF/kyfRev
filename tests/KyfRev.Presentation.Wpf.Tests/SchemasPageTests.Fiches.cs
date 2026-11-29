using System.Windows;
using System.Windows.Controls;
using KyfRev.Application.Model;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Modules.Schemas;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>
/// Les schémas ouverts depuis une fiche (34B, 34D) : l'éditeur sur l'équipement cliqué, avec les fiches qui en parlent dans son
/// onglet Général ; les réglages du dépannage ; le réglage de ce que le schéma marque dans les fiches.
/// </summary>
public sealed partial class SchemasPageTests
{
    [EngineTest]
    [DataRow(ThemeKind.Light)]
    [DataRow(ThemeKind.Dark)]
    public void From_a_sheet_the_editor_opens_on_the_device_with_the_sheets_that_name_it(ThemeKind theme)
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        vaults.App.Vaults.Create(vaults.PathOf("Coffre"));
        var schemas = new SchemaUseCases(vaults.App.Host);
        var id = schemas.Create(LyceePanne).Value.Id;
        var sheet = vaults.App.Sheets.Create("Réseau", "Fiche 12 — VLAN et trunks", null).Value;
        Assert.IsTrue(vaults.App.Editing.Save(sheet, "Le switch SW-Étage2 (10.0.99.12) porte le VLAN 30.\n", vaults.App.Sheets.Open(sheet).Value.Fingerprint, 1).Succeeded);
        var opener = new FakeOpener();
        using var model = new SchemasPageViewModel(schemas, vaults.Picker, opener, FakeEnvironment.WebData) { Sheets = vaults.App.Sheets };
        var test = new TestShell();
        test.Design.Theme = theme;
        var page = new SchemasPage { DataContext = model, Width = 1300, Height = 860 };
        var window = new Window { Content = new Canvas { Children = { page } }, Left = -10000, Top = -10000, Width = 1300, Height = 860, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        TestShell.Flush();
        try
        {
            UiThread.Until(() => page.Island?.IsReady == true, TimeSpan.FromMinutes(2));
            string Script(string expression)
            {
                var run = page.Island!.RunScriptAsync(expression);
                UiThread.Until(() => run.IsCompleted);
                return run.Result;
            }

            void WaitFor(string condition) => UiThread.Until(() => Script(condition) == "true", TimeSpan.FromSeconds(30));

            // Le mode avancé : le volet de l'équipement s'ouvre sur lui.
            Script("localStorage.setItem('kyfrev.schemas.mode', 'avance')");
            var back = 0;
            model.OpenFrom(new SchemaOpening(id, "d_sw2"), () => back++);
            WaitFor("document.body.textContent.includes('Fiches qui en parlent · 1')");
            WaitFor("[...document.querySelectorAll('.fiches button')].some((b) => b.innerText.includes('Fiche 12 — VLAN et trunks') && b.innerText.includes('nom, adresse'))");
            Picture(page, $"34d-volet-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");

            // Un clic ouvre la fiche, là où il est cité.
            Script("document.querySelector('.fiches button').click()");
            UiThread.Until(() => opener.Opened.Contains(sheet));

            // « Plus » › « Marquer dans les fiches… » : le réglage du schéma, VLAN non par défaut.
            Script("[...document.querySelectorAll('button')].find((b) => b.innerText.trim() === 'Plus').click()");
            Script("[...document.querySelectorAll('[role=menuitem]')].find((b) => b.innerText.includes('Marquer dans les fiches')).click()");
            WaitFor("document.querySelector('.dialogue-marquage[open]') !== null");
            Assert.AreEqual("true", Script("[...document.querySelectorAll('.dialogue-marquage input[type=checkbox]')].map((c) => c.checked).join() === 'true,true,false'"), "noms et adresses, VLAN non");
            Picture(page, $"34d-reglage-{(theme == ThemeKind.Dark ? "sombre" : "clair")}");
            Script("document.querySelectorAll('.dialogue-marquage input[type=checkbox]')[2].click()");
            Script("[...document.querySelectorAll('.dialogue-marquage button')].find((b) => b.innerText.trim() === 'Fermer').click()");
            WaitFor("document.querySelector('.dialogue-marquage[open]') === null");
        }
        finally
        {
            window.Close();
        }
    }

    [EngineTest]
    public void From_a_sheet_the_troubleshooting_settings_open_and_closing_them_comes_back()
    {
        using var ui = new UiThread();
        using var vaults = new TestVaults(AppMode.Development);
        vaults.App.Vaults.Create(vaults.PathOf("Coffre"));
        var schemas = new SchemaUseCases(vaults.App.Host);
        var id = schemas.Create(LyceePanne).Value.Id;
        using var model = new SchemasPageViewModel(schemas, vaults.Picker, new FakeOpener(), FakeEnvironment.WebData);
        var test = new TestShell();
        var page = new SchemasPage { DataContext = model, Width = 1300, Height = 860 };
        var window = new Window { Content = new Canvas { Children = { page } }, Left = -10000, Top = -10000, Width = 1300, Height = 860, ShowActivated = false, ShowInTaskbar = false };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        TestShell.Flush();
        try
        {
            UiThread.Until(() => page.Island?.IsReady == true, TimeSpan.FromMinutes(2));
            string Script(string expression)
            {
                var run = page.Island!.RunScriptAsync(expression);
                UiThread.Until(() => run.IsCompleted);
                return run.Result;
            }

            var back = 0;
            model.OpenFrom(new SchemaOpening(id, Troubleshoot: true), () => back++);
            UiThread.Until(() => Script("document.querySelector('dialog[open] h2')?.innerText === \"S'entraîner au dépannage\"") == "true", TimeSpan.FromSeconds(30));
            Script("[...document.querySelectorAll('dialog[open] button')].find((b) => b.innerText.trim() === 'Annuler').click()");
            UiThread.Until(() => back == 1, TimeSpan.FromSeconds(30));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>L'image de l'îlot, rendue par le moteur, comme celle de la scène des îlots.</summary>
    private static void Picture(SchemasPage page, string name)
    {
        var covered = page.Island!.SetCoveredAsync(true);
        UiThread.Until(() => covered.IsCompleted);
        TestShell.Flush();
        page.Capture(name);
        var shown = page.Island.SetCoveredAsync(false);
        UiThread.Until(() => shown.IsCompleted);
        TestShell.Flush();
    }
}
