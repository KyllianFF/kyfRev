using KyfRev.Application.Model;
using KyfRev.Application.Ports;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Les dossiers temporaires de conversion, notés dans les réglages de ce poste (rangée 61), jamais dans le coffre : sur le fil
/// de la conversion, sans passer par celui de l'interface, qui peut attendre la conversion (la fin de la session Windows).
/// Une note qui ne s'écrit pas n'arrête rien : <see cref="Report"/> le dit au journal, sans le chemin.
/// </summary>
/// <param name="machine">Les réglages de ce poste.</param>
/// <param name="time">L'horloge : l'heure de chaque note, qui range les signalements.</param>
public sealed class MachineConversionNotes(MachineSettings machine, TimeProvider time) : IConversionNotes
{
    /// <summary>Ce qui n'a pas pu être retenu, sans chemin, pour le journal ; rien : rien n'est dit.</summary>
    public Action<string>? Report { get; init; }

    /// <inheritdoc/>
    public IReadOnlyList<ConversionLeftover> Noted => machine.Current.ConversionLeftovers.Items;

    /// <inheritdoc/>
    public bool Note(string folder, string destination, ConversionKind kind)
    {
        var leftover = new ConversionLeftover(folder, destination, kind, time.GetLocalNow());
        var kept = false;
        var saved = machine.Remember(preferences =>
        {
            var next = preferences.ConversionLeftovers.With(leftover);
            kept = next.Contains(folder);
            return preferences with { ConversionLeftovers = next };
        });
        if (!kept)
        {
            Report?.Invoke($"pas noté, déjà {ConversionLeftovers.Maximum} dossiers notés");
        }
        else if (!saved)
        {
            Report?.Invoke("pas noté, les réglages de ce poste ne s'écrivent pas");
        }
        return kept && saved;
    }

    /// <inheritdoc/>
    public void Forget(string folder)
    {
        if (!machine.Remember(preferences => preferences with { ConversionLeftovers = preferences.ConversionLeftovers.Without(folder) }))
        {
            Report?.Invoke("pas oublié, les réglages de ce poste ne s'écrivent pas");
        }
    }
}
