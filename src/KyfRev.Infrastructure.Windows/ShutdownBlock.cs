using System.Runtime.InteropServices;
using KyfRev.Application.Ports;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// La raison de Windows (<c>ShutdownBlockReasonCreate</c>, <c>ShutdownBlockReasonDestroy</c>) : l'écran qui liste les
/// applications qui retiennent l'arrêt montre le titre et l'icône de la fenêtre, puis cette raison. Posée, elle fait aussi de
/// kyfRev, même caché dans la barre d'état, une application qui peut prendre le temps de répondre, au lieu d'être terminée au
/// bout de cinq secondes.
/// </summary>
public sealed partial class ShutdownBlock : IShutdownBlock
{
    /// <summary>La plus longue raison que Windows accepte (mesuré : 256 caractères ; au-delà, elle est refusée, pas coupée).</summary>
    public const int Longest = 256;

    /// <summary>Rapporte le code d'erreur de Windows quand il refuse une raison, pour le journal ; jamais la raison ; rien : rien.</summary>
    public Action<int>? Trouble { get; init; }

    /// <inheritdoc/>
    public bool Block(nint window, string reason)
    {
        ArgumentNullException.ThrowIfNull(reason);
        if (reason.Length is 0 or > Longest)
        {
            return false;
        }
        if (ShutdownBlockReasonCreate(window, reason))
        {
            return true;
        }
        Trouble?.Invoke(Marshal.GetLastPInvokeError());
        return false;
    }

    /// <inheritdoc/>
    public bool Unblock(nint window) => ShutdownBlockReasonDestroy(window);

    /// <summary>La raison posée sur la fenêtre <paramref name="window"/>, telle que Windows la montrera ; rien s'il n'y en a pas.</summary>
    public static unsafe string? ReasonOf(nint window)
    {
        uint size = 0;
        if (!ShutdownBlockReasonQuery(window, null, ref size) || size == 0)
        {
            return null;
        }
        // La taille rendue ne compte pas toujours la fin de la chaîne : une place de plus.
        var buffer = new char[size + 1];
        size = (uint)buffer.Length;
        bool read;
        fixed (char* start = buffer)
        {
            read = ShutdownBlockReasonQuery(window, start, ref size);
        }
        // Jusqu'à la fin de la chaîne, ou tout le tampon s'il n'en a pas.
        var text = new string(buffer);
        var end = text.IndexOf('\0', StringComparison.Ordinal);
        return read ? text[..(end < 0 ? text.Length : end)] : null;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShutdownBlockReasonCreate(nint window, string reason);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShutdownBlockReasonDestroy(nint window);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool ShutdownBlockReasonQuery(nint window, char* buffer, ref uint size);
}
