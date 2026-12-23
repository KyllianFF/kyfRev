using System.Buffers;
using System.Text;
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
    public bool Note(string folder, string destination, ConversionKind kind, FolderIdentity? identity = null)
    {
        if (!IsWellFormed(folder) || !IsWellFormed(destination))
        {
            // Une demi-paire de substitution s'écrirait U+FFFD dans les réglages : la note désignerait un autre chemin.
            Report?.Invoke("pas noté, un chemin que les réglages ne savent pas écrire");
            return false;
        }
        var leftover = new ConversionLeftover(folder, destination, kind, time.GetLocalNow()) { Identity = identity };
        var evicted = false;
        var saved = machine.Remember(preferences =>
        {
            var noted = preferences.ConversionLeftovers;
            evicted = noted.Items.Count >= ConversionLeftovers.Maximum && !noted.Contains(folder);
            return preferences with { ConversionLeftovers = noted.With(leftover) };
        });
        if (evicted)
        {
            Report?.Invoke($"déjà {ConversionLeftovers.Maximum} dossiers notés, le plus ancien est oublié");
        }
        if (!saved)
        {
            Report?.Invoke("pas noté, les réglages de ce poste ne s'écrivent pas");
        }
        return saved;
    }

    /// <inheritdoc/>
    public void Forget(string folder)
    {
        if (!machine.Remember(preferences => preferences with { ConversionLeftovers = preferences.ConversionLeftovers.Without(folder) }))
        {
            Report?.Invoke("pas oublié, les réglages de ce poste ne s'écrivent pas");
        }
    }

    /// <inheritdoc/>
    public void Unnoted(string trouble) => Report?.Invoke(trouble);

    /// <summary>Vrai si le texte est de l'UTF-16 valide : aucune demi-paire de substitution.</summary>
    private static bool IsWellFormed(ReadOnlySpan<char> text)
    {
        while (!text.IsEmpty)
        {
            if (Rune.DecodeFromUtf16(text, out _, out var used) != OperationStatus.Done)
            {
                return false;
            }
            text = text[used..];
        }
        return true;
    }
}
