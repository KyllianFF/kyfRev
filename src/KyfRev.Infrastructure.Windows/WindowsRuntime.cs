using System.Runtime.InteropServices;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// Les appels élémentaires à Windows Runtime, par COM et sans la projection du SDK de Windows (voir
/// <see cref="WindowsToasts"/>) : créer un objet, prendre une fabrique, passer un texte.
/// </summary>
internal static partial class WindowsRuntime
{
    /// <summary>La fabrique de la classe <paramref name="className"/>, par son interface <paramref name="iid"/>.</summary>
    public static object Factory(string className, Guid iid)
    {
        using var name = new HString(className);
        Marshal.ThrowExceptionForHR(RoGetActivationFactory(name.Handle, iid, out var factory));
        try
        {
            return Marshal.GetObjectForIUnknown(factory);
        }
        finally
        {
            Marshal.Release(factory);
        }
    }

    /// <summary>Un nouvel objet de la classe <paramref name="className"/>.</summary>
    public static object Activate(string className)
    {
        using var name = new HString(className);
        Marshal.ThrowExceptionForHR(RoActivateInstance(name.Handle, out var instance));
        try
        {
            return Marshal.GetObjectForIUnknown(instance);
        }
        finally
        {
            Marshal.Release(instance);
        }
    }

    /// <summary>Rend à Windows un texte qu'il a donné.</summary>
    public static void Free(nint hstring) => _ = WindowsDeleteString(hstring);

    /// <summary>Une chaîne de Windows Runtime (HSTRING), le temps d'un appel.</summary>
    public readonly struct HString : IDisposable
    {
        public HString(string text)
        {
            Marshal.ThrowExceptionForHR(WindowsCreateString(text, text.Length, out var handle));
            Handle = handle;
        }

        public nint Handle { get; }

        public static unsafe string Read(nint handle)
        {
            if (handle == 0)
            {
                return string.Empty;
            }
            var buffer = WindowsGetStringRawBuffer(handle, out var length);
            return new string(buffer, 0, (int)length);
        }

        public void Dispose() => _ = WindowsDeleteString(Handle);
    }

    [LibraryImport("combase.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RoGetActivationFactory(nint activatableClassId, in Guid iid, out nint factory);

    [LibraryImport("combase.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int RoActivateInstance(nint activatableClassId, out nint instance);

    [LibraryImport("combase.dll", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int WindowsCreateString(string sourceString, int length, out nint hstring);

    [LibraryImport("combase.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int WindowsDeleteString(nint hstring);

    [LibraryImport("combase.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static unsafe partial char* WindowsGetStringRawBuffer(nint hstring, out uint length);
}
