using System.IO;
using KyfRev.Application.Ports;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Tests;

/// <remarks>
/// Rangée 61 : une conversion refusée dont le dossier temporaire est resté, et que ce poste a noté, le dit à la fin de son
/// message : la bande le signalera au prochain lancement. Rien n'est ajouté quand la note n'a pas pu être écrite, et le texte
/// d'aide ne dit plus de le retirer à la main.
/// </remarks>
public sealed partial class ConversionTests
{
    /// <summary>Le refus d'une conversion coupée, son dossier temporaire resté à côté.</summary>
    private const string LeftMessage = "La conversion a été arrêtée par la fin de la session Windows : rien n'a été écrit dans « Coffre chiffré ».";

    [STATestMethod]
    [DataRow(true, DisplayName = "noté")]
    [DataRow(false, DisplayName = "pas noté")]
    public void A_refused_conversion_whose_folder_stayed_says_it_will_be_signaled_only_if_this_computer_noted_it(bool noted)
    {
        using var ui = new UiThread();
        var conversion = new LeftConversion(noted);
        using var scene = new Scene(encrypted: false, conversion: conversion);
        var page = scene.Show(ConversionDirection.Encrypt);

        Encrypt(page);

        Assert.AreEqual(ConversionStage.Failed, page.Stage);
        Assert.AreEqual(noted ? LeftMessage + " kyfRev le signalera au prochain lancement." : LeftMessage, page.Result);
    }

    [TestMethod]
    public void The_help_of_the_conversion_says_kyfRev_signals_the_folder_at_the_next_launch()
    {
        Assert.AreEqual("kyfRev le signalera au prochain lancement.", EncryptionText.SignaledAtNextLaunch);
        Assert.AreEqual(
            "La copie s'écrit dans un nouveau dossier, puis chaque fichier est relu et comparé à l'original. Laissez kyfRev ouvert jusqu'au bout : coupée, la conversion ne perd rien, mais laisse à côté de la destination un dossier temporaire dont le nom commence par un point, que kyfRev signale au lancement suivant pour le retirer.",
            EncryptionText.ConversionHelp);
    }

    /// <summary>Une conversion refusée, son dossier temporaire resté ; noté ou non sur ce poste.</summary>
    private sealed class LeftConversion(bool noted) : IVaultConversion
    {
        public EncryptionDraft PrepareEncryption(string source, string password) => new FakeDraft(source);

        public string FreeDestination(string parent, string name) => Path.Combine(parent, name);

        public ConversionReport Encrypt(EncryptionDraft draft, string destination, IProgress<ConversionProgress>? progress = null, CancellationToken sessionEnd = default) =>
            new(false, LeftMessage, destination) { LeftBehind = true, NotedForNextLaunch = noted };

        public ConversionReport Decrypt(string source, string destination, VaultSecret secret, IProgress<ConversionProgress>? progress = null, CancellationToken sessionEnd = default) =>
            throw new NotSupportedException();
    }
}
