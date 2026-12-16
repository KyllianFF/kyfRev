using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>Ce que les essais laissent au service de saisie de Windows à la fin de leur fil.</summary>
[TestClass]
public sealed class TextInputTests
{
    [TestMethod]
    public void A_field_collected_too_late_leaves_no_text_input_behind_its_thread()
    {
        var (left, after) = (-1, -1);
        var thread = new Thread(() =>
        {
            OpenAndDropAField();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            Dispatcher.CurrentDispatcher.InvokeShutdown();
            left = TextInput.Release();
            after = TextInput.Release();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.AreEqual(1, left, "WPF laisse le service actif : c'est le cas que cet essai garde");
        Assert.AreEqual(0, after, "il ne reste rien à défaire à la mort du fil");
    }

    /// <summary>À part : rien ne doit plus tenir le champ quand le ramasse-miettes passe.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void OpenAndDropAField()
    {
        var window = new Window { Content = new TextBox { Text = "quitté" }, ShowActivated = false, ShowInTaskbar = false, Left = -10000, Top = -10000, Width = 300, Height = 100 };
        window.Show();
        TestShell.Flush();
        window.Close();
        TestShell.Flush();
    }
}
