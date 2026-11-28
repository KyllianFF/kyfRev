using System.Windows;
using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Reading;

/// <remarks>
/// Les équipements des schémas marqués dans la fiche (rangée 34D) : leurs noms, noms d'hôte et adresses (et leurs VLAN si le
/// schéma le veut) se marquent d'un tiret vert, comme les mots définis d'un pointillé ; hors de ce qui est déjà marqué, et
/// jamais en révision, pour ne rien souffler. Les schémas se lisent en arrière-plan : la fiche se montre d'abord, ses marques
/// viennent ensuite.
/// </remarks>
internal sealed partial class SheetDocumentViewer
{
    /// <summary>Les équipements des schémas se marquent : en lecture, pas en révision.</summary>
    public static readonly DependencyProperty MarksDevicesProperty = DependencyProperty.Register(
        nameof(MarksDevices), typeof(bool), typeof(SheetDocumentViewer), new PropertyMetadata(false, (sender, _) => ((SheetDocumentViewer)sender).ShowDevices()));

    private int _devicesRequest;

    /// <inheritdoc cref="MarksDevicesProperty"/>
    public bool MarksDevices
    {
        get => (bool)GetValue(MarksDevicesProperty);
        set => SetValue(MarksDevicesProperty, value);
    }

    /// <summary>Les équipements marqués dans le texte.</summary>
    internal IReadOnlyList<DeviceMark> DeviceMarks => _built?.Layer.Devices ?? [];

    /// <summary>Le marquage en cours : les schémas se lisent, puis le texte se marque.</summary>
    internal Task MarkingDevices { get; private set; } = Task.CompletedTask;

    /// <summary>Les morceaux du document entre deux positions du texte affiché.</summary>
    internal IReadOnlyList<System.Windows.Documents.Run> RunsBetween(int start, int end) => _built?.Layer.RunsBetween(start, end) ?? [];

    /// <summary>L'équipement marqué à l'endroit visé ; rien s'il n'y en a pas.</summary>
    public DeviceMark? DeviceAt(object? source) => _built?.Layer.DeviceAt(source);

    /// <summary>Marque les équipements, ou retire les marques : en révision, sans module, ou sans schéma.</summary>
    private void ShowDevices() => MarkingDevices = ShowDevicesAsync();

    private async Task ShowDevicesAsync()
    {
        var request = ++_devicesRequest;
        if (!MarksDevices || Reading is not { } reading || _built is null || TryFindResource(NetworkBlock.ResourceKey) is not INetworkSchemas { IsActive: true } schemas)
        {
            _built?.Layer.SetDevices([]);
            return;
        }
        var devices = await schemas.DevicesAsync().ConfigureAwait(true);
        if (request != _devicesRequest || _built is not { } built || !ReferenceEquals(reading, Reading))
        {
            return;
        }
        var taken = (Highlights ?? []).Select(highlight => (highlight.Start, highlight.End))
            .Concat((Words ?? []).Select(word => (word.Start, word.End)))
            .ToList();
        built.Layer.SetDevices(devices.Count == 0 ? [] : DeviceMentions.Find(reading.Map, devices, taken));
    }
}
