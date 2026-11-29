using System.Windows;
using System.Windows.Interop;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>La recherche Ctrl+K (rangée 19) : pendant la frappe, sa carte garde sa hauteur au lieu de sauter à chaque lettre.</summary>
[TestClass]
public sealed class PaletteHeightTests
{
    [STATestMethod]
    [DataRow(470d, 600d, false)]
    [DataRow(1500d, 900d, true)]
    public void The_search_card_keeps_its_height_while_typing_and_gives_it_back_once_emptied(double width, double height, bool dark)
    {
        var test = new TestShell(dark);
        var window = new ShellWindow(test.Shell) { ShowActivated = true, Left = -10000, Top = -10000, Width = width, Height = height, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Resources.MergedDictionaries.Add(test.Design.Dictionary);
        window.Show();
        try
        {
            Assert.AreNotEqual(0, new WindowInteropHelper(window).Handle);
            test.Shell.OpenPalette();
            TestShell.Flush();
            var card = (FrameworkElement)window.FindName("PaletteCard");

            test.Shell.PaletteQuery = "a";
            TestShell.Flush();
            var tall = card.ActualHeight;
            Assert.IsGreaterThan(0, tall);
            ((FrameworkElement)window.Content).Capture(FormattableString.Invariant($"recherche-frappe-{width:0}-{(dark ? "sombre" : "clair")}"));

            // Moins de résultats : la carte ne rétrécit pas sous la main.
            test.Shell.PaletteQuery = "aucun résultat pour ceci";
            TestShell.Flush();
            Assert.AreEqual(tall, card.ActualHeight, 0.5, "la carte garde sa hauteur pendant la frappe");
            Assert.AreEqual(tall, card.MinHeight, 0.5);

            // Le champ vidé : elle reprend la hauteur de ce qu'elle montre ; refermée, elle oublie tout.
            test.Shell.PaletteQuery = string.Empty;
            TestShell.Flush();
            Assert.AreEqual(0, card.MinHeight);
            test.Shell.PaletteQuery = "a";
            TestShell.Flush();
            test.Shell.ClosePaletteCommand.Execute(null);
            TestShell.Flush();
            Assert.AreEqual(0, card.MinHeight);
        }
        finally
        {
            window.Close();
        }
    }
}
