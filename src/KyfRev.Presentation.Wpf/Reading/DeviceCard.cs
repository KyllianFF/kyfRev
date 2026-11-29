using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Reading;

/// <summary>
/// La carte d'un équipement marqué dans une fiche (rangée 34D) : son nom, son type et l'adresse que le dessin montre, ses VLAN,
/// et « Schéma › Page ». Un nom présent dans deux schémas (une adresse reprise ailleurs) montre les deux. Au survol, la carte
/// se lit ; ouverte au clavier ou au toucher, chacun a son bouton pour ouvrir le schéma.
/// </summary>
internal static class DeviceCard
{
    /// <summary>La largeur la plus grande de la carte : à l'étroit, elle prend la largeur qu'on lui laisse.</summary>
    public const double MaxWidth = 360;

    /// <summary>La carte d'un nom marqué.</summary>
    /// <param name="mark">Le nom.</param>
    /// <param name="interactive">Ouverte au clavier ou au toucher : un bouton par schéma ; sinon, le clic sur le mot ouvre.</param>
    /// <param name="open">Ce que font les boutons ; rien : pas de boutons.</param>
    public static FrameworkElement Build(DeviceMark mark, bool interactive, Action<DeviceMention>? open = null)
    {
        ArgumentNullException.ThrowIfNull(mark);
        var panel = new StackPanel { MaxWidth = MaxWidth };
        for (var rank = 0; rank < mark.Targets.Count; rank++)
        {
            var target = mark.Targets[rank];
            if (rank > 0)
            {
                var rule = new Border { Height = 1, Margin = new Thickness(0, 8, 0, 8) };
                rule.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Divider");
                panel.Children.Add(rule);
            }
            panel.Children.Add(Section(target));
            if (interactive && open is not null)
            {
                var button = new Button { Content = target.Device is null ? NetworkText.OpenSchemaButton : NetworkText.OpenDeviceMenu, Margin = new Thickness(-6, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
                button.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.Button.Subtle");
                AutomationProperties.SetName(button, $"{button.Content} : {NetworkText.Where(target.Schema.Title, target.Device is { } device ? target.Schema.PageName(device.Page) : null)}");
                button.Click += (_, _) => open(target);
                panel.Children.Add(button);
            }
        }
        if (!interactive)
        {
            var hint = Caption(mark.Targets.Any(target => target.Device is not null) ? NetworkText.OpenAtDevice : NetworkText.OpenSchema);
            hint.Margin = new Thickness(0, 8, 0, 0);
            panel.Children.Add(hint);
        }
        AutomationProperties.SetName(panel, string.Join(". ", mark.Targets.Select(Spoken)));
        return panel;
    }

    /// <summary>Ce que dit le lecteur d'écran d'un équipement : la carte entière, en une phrase.</summary>
    public static string Spoken(DeviceMention target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.Device is { } device)
        {
            var vlans = NetworkText.VlanLine(device.Vlans, device.Native, device.Ports);
            return string.Join(", ", new[] { device.Name, device.Type, device.ShownAddress, vlans, NetworkText.Where(target.Schema.Title, target.Schema.PageName(device.Page)) }.Where(part => !string.IsNullOrEmpty(part)));
        }
        var vlan = target.Vlan!;
        return $"{NetworkText.VlanTitle(vlan.Number, vlan.Name)}, {target.Schema.Title}";
    }

    private static StackPanel Section(DeviceMention target)
    {
        var section = new StackPanel();
        if (target.Device is { } device)
        {
            section.Children.Add(Strong(device.Name));
            var kind = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) };
            kind.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.Text.Secondary");
            kind.Inlines.Add(new System.Windows.Documents.Run(device.Type));
            if (device.ShownAddress is { } address)
            {
                var written = new System.Windows.Documents.Run(address);
                written.SetResourceReference(TextBlock.FontFamilyProperty, "Kyf.Font.Code");
                kind.Inlines.Add(new System.Windows.Documents.Run(" · "));
                kind.Inlines.Add(written);
            }
            section.Children.Add(kind);
            if (NetworkText.VlanLine(device.Vlans, device.Native, device.Ports) is { Length: > 0 } vlans)
            {
                var line = new TextBlock { Text = vlans, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
                line.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.Text.Body");
                section.Children.Add(line);
            }
            section.Children.Add(Where(NetworkText.Where(target.Schema.Title, target.Schema.PageName(device.Page))));
        }
        else if (target.Vlan is { } vlan)
        {
            section.Children.Add(Strong(NetworkText.VlanTitle(vlan.Number, vlan.Name)));
            if (vlan.Subnets.Count > 0)
            {
                var subnets = new TextBlock { Text = string.Join(", ", vlan.Subnets), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) };
                subnets.SetResourceReference(TextBlock.FontFamilyProperty, "Kyf.Font.Code");
                subnets.SetResourceReference(TextBlock.ForegroundProperty, "Kyf.Brush.TextSecondary");
                section.Children.Add(subnets);
            }
            section.Children.Add(Where(target.Schema.Title));
        }
        return section;
    }

    private static TextBlock Strong(string text)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.Text.BodyStrong");
        return block;
    }

    private static TextBlock Where(string text)
    {
        var block = Caption(text);
        block.FontWeight = FontWeights.SemiBold;
        block.Margin = new Thickness(0, 6, 0, 0);
        return block;
    }

    private static TextBlock Caption(string text)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        block.SetResourceReference(FrameworkElement.StyleProperty, "Kyf.Text.Caption");
        return block;
    }
}
