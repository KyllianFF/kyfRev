using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using KyfRev.Application.Model;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Controls;
using KyfRev.DesignSystem.Tokens;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>L'apparence suit Windows et le choix de l'utilisateur ; le contraste élevé passe avant tout.</summary>
[TestClass]
public sealed class AppearanceTests
{
    [STATestMethod]
    public void The_theme_follows_windows_unless_chosen()
    {
        var test = new TestShell(darkWindows: true);
        Assert.AreEqual((ThemePreference.System, ThemeKind.Slate), (test.Appearance.Preference, test.Appearance.Theme), "Windows en sombre : « Ardoise »");
        Assert.IsTrue(test.Appearance.IsDark);

        test.Appearance.Preference = ThemePreference.Light;
        Assert.AreEqual(ThemeKind.Light, test.Design.Theme);
        test.Appearance.Preference = ThemePreference.Dark;
        Assert.AreEqual(ThemeKind.Dark, test.Design.Theme, "« Sombre » choisi reste « Sombre », même quand Windows est en sombre");
        test.System.PrefersDarkTheme = false;
        test.Appearance.Preference = ThemePreference.Light;
        test.Appearance.Preference = ThemePreference.Dark;
        Assert.AreEqual(ThemeKind.Dark, test.Design.Theme);
        test.Appearance.Preference = ThemePreference.System;
        Assert.AreEqual(ThemeKind.Light, test.Design.Theme, "Windows en clair : le clair");
        Assert.AreSame(test.Design.Dictionary, test.Appearance.Resources);

        // Windows passe en sombre pendant que kyfRev est ouvert, puis revient au clair.
        test.System.PrefersDarkTheme = true;
        test.System.RaiseChanged();
        TestShell.Flush();
        Assert.AreEqual(ThemeKind.Slate, test.Design.Theme);
        test.System.PrefersDarkTheme = false;
        test.System.RaiseChanged();
        TestShell.Flush();
        Assert.AreEqual(ThemeKind.Light, test.Design.Theme);
    }

    [STATestMethod]
    public void The_theme_button_leads_to_slate_unless_another_dark_was_chosen()
    {
        static (ThemePreference Preference, ThemeKind Theme) Toggle(TestShell test)
        {
            test.Shell.ToggleThemeCommand.Execute(null);
            return (test.Appearance.Preference, test.Design.Theme);
        }

        // Parti du clair, aucun sombre choisi avant : « Ardoise ».
        var fresh = new TestShell();
        Assert.AreEqual((ThemePreference.Slate, ThemeKind.Slate), Toggle(fresh));
        Assert.AreEqual((ThemePreference.Light, ThemeKind.Light), Toggle(fresh));
        Assert.AreEqual((ThemePreference.Slate, ThemeKind.Slate), Toggle(fresh));

        // « Comme Windows », Windows en sombre : le bouton rend l'« Ardoise » que l'on vient de quitter.
        var windows = new TestShell(darkWindows: true);
        Assert.AreEqual((ThemePreference.Light, ThemeKind.Light), Toggle(windows));
        Assert.AreEqual((ThemePreference.Slate, ThemeKind.Slate), Toggle(windows));

        // « Sombre » choisi, puis quitté par le bouton : c'est lui que l'on retrouve.
        var chosen = new TestShell(dark: true);
        Assert.AreEqual((ThemePreference.Light, ThemeKind.Light), Toggle(chosen));
        Assert.AreEqual((ThemePreference.Dark, ThemeKind.Dark), Toggle(chosen));

        // Quitté dans les Paramètres, pour « Clair » ou pour « Comme Windows » : lui encore.
        chosen.Appearance.Preference = ThemePreference.Light;
        Assert.AreEqual((ThemePreference.Dark, ThemeKind.Dark), Toggle(chosen));
        chosen.Appearance.Preference = ThemePreference.System;
        Assert.AreEqual(ThemeKind.Light, chosen.Design.Theme);
        Assert.AreEqual((ThemePreference.Dark, ThemeKind.Dark), Toggle(chosen));
        chosen.System.PrefersDarkTheme = true;
        chosen.Appearance.Preference = ThemePreference.System;
        Assert.AreEqual(ThemeKind.Slate, chosen.Design.Theme, "« Comme Windows », lui, montre « Ardoise »");
        Assert.AreEqual((ThemePreference.Light, ThemeKind.Light), Toggle(chosen));
        Assert.AreEqual((ThemePreference.Dark, ThemeKind.Dark), Toggle(chosen), "le sombre choisi, pas celui de Windows");

        // « Ardoise » choisie ensuite : le dernier sombre choisi l'emporte.
        chosen.Appearance.Preference = ThemePreference.Slate;
        chosen.Appearance.Preference = ThemePreference.Light;
        Assert.AreEqual((ThemePreference.Slate, ThemeKind.Slate), Toggle(chosen));
    }

    [STATestMethod]
    public void High_contrast_stays_the_same_when_windows_is_dark()
    {
        var test = new TestShell(darkWindows: true);
        Color Ground() => (Color)test.Design.Dictionary[DesignKeys.Color(ColorRole.Background)];

        // Forcé dans kyfRev : le contraste élevé sombre, pas le fond d'« Ardoise ».
        test.Appearance.ForcesHighContrast = true;
        Assert.AreEqual((ThemeKind.HighContrast, HighContrastPalette.Dark), (test.Design.Theme, test.Design.HighContrastPalette));
        Assert.AreEqual(Palette.HighContrastDark.Window.ToColor(), Ground());
        Assert.IsTrue(test.Appearance.IsDark);

        // Windows en contraste élevé : ses couleurs, et plus de bouton de thème.
        test.System.HighContrast = true;
        test.System.RaiseChanged();
        TestShell.Flush();
        Assert.AreEqual((ThemeKind.HighContrast, HighContrastPalette.Windows), (test.Design.Theme, test.Design.HighContrastPalette));
        Assert.AreEqual(SystemColors.WindowColor, Ground());
        Assert.IsFalse(test.Shell.CanToggleTheme);

        // Le contraste coupé des deux côtés : « Ardoise » revient.
        test.System.HighContrast = false;
        test.Appearance.ForcesHighContrast = false;
        Assert.AreEqual(ThemeKind.Slate, test.Design.Theme);
    }

    [STATestMethod]
    public void Slate_is_a_dark_theme_of_its_own_and_the_theme_button_comes_back_to_it()
    {
        var test = new TestShell();
        Color Of(ColorRole role) => (Color)test.Design.Dictionary[DesignKeys.Color(role)];

        // « Sombre ardoise » : ses couleurs à lui, le saphir pour ce qui est choisi.
        test.Appearance.Preference = ThemePreference.Slate;
        Assert.AreEqual(ThemeKind.Slate, test.Design.Theme);
        Assert.IsTrue(test.Appearance.IsDark);
        Assert.AreEqual(Palette.Slate.Background.ToColor(), Of(ColorRole.Background));
        Assert.AreEqual(Palette.Sapphire[300].ToColor(), Of(ColorRole.Primary));
        Assert.AreEqual(Palette.Sapphire[200].ToColor(), Of(ColorRole.Link), "en texte, le saphir prend une nuance plus claire");
        Assert.AreNotEqual(ThemeColors.For(ThemeKind.Dark)[ColorRole.Background], ThemeColors.For(ThemeKind.Slate)[ColorRole.Background]);
        Assert.IsTrue(Elevation.Flyout.CastsShadowIn(ThemeKind.Slate));
        Assert.IsFalse(Elevation.Card.CastsShadowIn(ThemeKind.Slate), "comme en sombre : une carte se détache par sa surface");
        Assert.AreEqual(Icons.Sun, test.Shell.ThemeGlyph);

        // Le bouton de thème : clair, puis de nouveau l'ardoise, pas « Veillée ».
        test.Shell.ToggleThemeCommand.Execute(null);
        Assert.AreEqual((ThemePreference.Light, ThemeKind.Light), (test.Appearance.Preference, test.Design.Theme));
        test.Shell.ToggleThemeCommand.Execute(null);
        Assert.AreEqual((ThemePreference.Slate, ThemeKind.Slate), (test.Appearance.Preference, test.Design.Theme));

        // Le contraste forcé garde un fond sombre.
        test.Appearance.ForcesHighContrast = true;
        Assert.AreEqual((ThemeKind.HighContrast, HighContrastPalette.Dark), (test.Design.Theme, test.Design.HighContrastPalette));
        test.Appearance.ForcesHighContrast = false;
        Assert.AreEqual(ThemeKind.Slate, test.Design.Theme);

        // Les réglages et la palette de commandes le proposent.
        Assert.AreEqual("Comme Windows|Clair|Sombre|Ardoise", string.Join('|', KyfRev.Presentation.Wpf.Pages.GeneralSettingsViewModel.Themes.Select(choice => choice.Label)));
        Assert.AreEqual(ThemePreference.Slate, KyfRev.Presentation.Wpf.Pages.GeneralSettingsViewModel.Themes[3].Value);
    }

    [STATestMethod]
    public void High_contrast_and_reduced_motion_follow_windows_as_they_change()
    {
        var test = new TestShell();
        var changes = new List<string?>();
        test.Appearance.PropertyChanged += (_, e) => changes.Add(e.PropertyName);
        test.Appearance.Preference = ThemePreference.Dark;

        test.System.HighContrast = true;
        test.System.ReducedMotion = true;
        test.System.RaiseChanged();
        TestShell.Flush();

        Assert.AreEqual(ThemeKind.HighContrast, test.Design.Theme);
        Assert.IsTrue(test.Design.ReducedMotion);
        CollectionAssert.Contains(changes, nameof(AppearanceController.Theme));
        test.Appearance.Dispose();
        test.System.HighContrast = false;
        test.System.RaiseChanged();
        TestShell.Flush();
        Assert.AreEqual(ThemeKind.HighContrast, test.Design.Theme, "plus suivi après Dispose");
    }

    [STATestMethod]
    public void The_title_bar_matches_the_theme()
    {
        var test = new TestShell(dark: true);
        var window = new Window();
        test.Appearance.Attach(window);
        Assert.IsEmpty(test.Chrome.Calls);

        var handle = new WindowInteropHelper(window).EnsureHandle();
        Assert.AreEqual((handle, true), test.Chrome.Calls.Last());
        test.Appearance.Preference = ThemePreference.Light;
        Assert.AreEqual((handle, false), test.Chrome.Calls.Last());

        window.Close();
        var calls = test.Chrome.Calls.Count;
        test.Appearance.Preference = ThemePreference.Dark;
        Assert.HasCount(calls, test.Chrome.Calls);
        Assert.ThrowsExactly<ArgumentNullException>(() => test.Appearance.Attach(null!));
    }

    [STATestMethod]
    public void The_gallery_changes_the_theme_of_the_whole_application()
    {
        var test = new TestShell();
        var gallery = test.Gallery;
        var changes = 0;
        gallery.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(GalleryPageViewModel.SelectedTheme) ? 1 : 0;
        Assert.AreEqual(ThemePreference.System, gallery.SelectedTheme.Preference);
        Assert.AreEqual("Comme Windows", gallery.SelectedTheme.ToString());
        Assert.AreEqual("Comme Windows|Clair|Sombre|Ardoise", string.Join('|', gallery.Themes.Select(choice => choice.Label)));

        gallery.SelectedTheme = gallery.Themes[2];

        Assert.AreEqual(ThemeKind.Dark, test.Design.Theme);
        Assert.AreEqual(1, changes);
        test.Appearance.Preference = ThemePreference.Light;
        Assert.AreEqual("Clair", gallery.SelectedTheme.Label);
        Assert.ThrowsExactly<ArgumentNullException>(() => gallery.SelectedTheme = null!);
        Assert.ThrowsExactly<ArgumentNullException>(() => new GalleryPageViewModel(null!));
    }

    [STATestMethod]
    public void High_contrast_forced_in_kyfrev_keeps_the_chosen_theme_light_or_dark()
    {
        var test = new TestShell();
        var window = new Window();
        test.Appearance.Attach(window);
        var handle = new WindowInteropHelper(window).EnsureHandle();
        Color Ground() => (Color)test.Design.Dictionary[DesignKeys.Color(ColorRole.Background)];

        // Sombre, puis le contraste forcé : un contraste élevé sombre, pas les couleurs claires de Windows.
        test.Appearance.Preference = ThemePreference.Dark;
        test.Appearance.ForcesHighContrast = true;
        Assert.AreEqual(ThemeKind.HighContrast, test.Design.Theme);
        Assert.AreEqual(HighContrastPalette.Dark, test.Design.HighContrastPalette);
        Assert.AreEqual(Palette.HighContrastDark.Window.ToColor(), Ground());
        Assert.IsTrue(test.Appearance.IsDark);
        Assert.AreEqual((handle, true), test.Chrome.Calls.Last(), "la barre de titre sombre aussi");
        Assert.IsTrue(test.Shell.CanToggleTheme, "forcé dans kyfRev, il passe du sombre au clair d'un clic");
        Assert.AreEqual(Icons.Sun, test.Shell.ThemeGlyph);

        // Le bouton de thème : le même contraste, en clair.
        test.Shell.ToggleThemeCommand.Execute(null);
        Assert.AreEqual(ThemePreference.Light, test.Appearance.Preference);
        Assert.AreEqual(ThemeKind.HighContrast, test.Design.Theme);
        Assert.AreEqual(Palette.HighContrastLight.Window.ToColor(), Ground());
        Assert.IsFalse(test.Appearance.IsDark);
        Assert.AreEqual((handle, false), test.Chrome.Calls.Last());
        test.Shell.ToggleThemeCommand.Execute(null);
        Assert.AreEqual(Palette.HighContrastDark.Window.ToColor(), Ground());

        // Windows en contraste élevé : ses couleurs, et plus de bouton de thème.
        test.System.HighContrast = true;
        test.System.RaiseChanged();
        TestShell.Flush();
        Assert.AreEqual(HighContrastPalette.Windows, test.Design.HighContrastPalette);
        Assert.AreEqual(SystemColors.WindowColor, Ground());
        Assert.IsFalse(test.Shell.CanToggleTheme);
        window.Close();
    }

    [STATestMethod]
    public void The_controller_needs_all_its_parts()
    {
        var design = new DesignResources(ThemeKind.Light, reducedMotion: false);
        Assert.ThrowsExactly<ArgumentNullException>(() => new AppearanceController(null!, new FakeAppearance(), new FakeChrome()));
        Assert.ThrowsExactly<ArgumentNullException>(() => new AppearanceController(design, null!, new FakeChrome()));
        Assert.ThrowsExactly<ArgumentNullException>(() => new AppearanceController(design, new FakeAppearance(), null!));
    }
}
