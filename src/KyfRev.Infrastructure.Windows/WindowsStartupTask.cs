using System.Runtime.InteropServices;
using static KyfRev.Infrastructure.Windows.WindowsRuntime;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// Une tâche de démarrage du paquet, chez Windows (<c>Windows.ApplicationModel.StartupTask</c>), par COM : les appels et
/// rien d'autre, <see cref="PackagedStartup"/> décide.
/// </summary>
internal sealed class WindowsStartupTask : IStartupTaskSwitch
{
    /// <summary>Le temps laissé à Windows pour répondre.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly IStartupTask _task;

    private WindowsStartupTask(IStartupTask task)
    {
        _task = task;
    }

    /// <inheritdoc/>
    public StartupState State => _task.State;

    /// <summary>La tâche <paramref name="id"/> du paquet d'où vient ce processus.</summary>
    public static WindowsStartupTask Find(string id)
    {
        var tasks = (IStartupTaskStatics)Factory("Windows.ApplicationModel.StartupTask", typeof(IStartupTaskStatics).GUID);
        using var name = new HString(id);
        var finding = tasks.GetAsync(name.Handle);
        Wait(finding);
        return new WindowsStartupTask(finding.GetResults());
    }

    /// <inheritdoc/>
    public StartupState RequestEnable()
    {
        var enabling = _task.RequestEnableAsync();
        Wait(enabling);
        return enabling.GetResults();
    }

    /// <inheritdoc/>
    public void Disable() => _task.Disable();

    /// <summary>Attend la fin d'une opération de Windows Runtime ; son échec devient l'exception de son code d'erreur.</summary>
    private static void Wait(object operation)
    {
        var info = (IAsyncInfo)operation;
        if (!SpinWait.SpinUntil(() => info.Status != AsyncStatus.Started, Patience))
        {
            throw new TimeoutException("Windows n'a pas répondu à temps");
        }
        Marshal.ThrowExceptionForHR(info.ErrorCode);
    }

    private enum AsyncStatus
    {
        Started,
        Completed,
        Canceled,
        Error,
    }

    // Les interfaces de Windows Runtime héritent d'IInspectable : ses trois méthodes ouvrent chaque table, dans l'ordre de
    // Windows, et ne servent pas ici. Ordre et identifiants : windows.applicationmodel.h et asyncinfo.h du SDK 10.0.26100.
    [ComImport]
    [Guid("EE5B60BD-A148-41A7-B26E-E8B88A1E62F8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IStartupTaskStatics
    {
        void GetIids();

        void GetRuntimeClassName();

        void GetTrustLevel();

        nint GetForCurrentPackageAsync();

        IStartupTaskOperation GetAsync(nint taskId);
    }

    [ComImport]
    [Guid("F75C23C8-B5F2-4F6C-88DD-36CB1D599D17")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IStartupTask
    {
        void GetIids();

        void GetRuntimeClassName();

        void GetTrustLevel();

        IStartupStateOperation RequestEnableAsync();

        void Disable();

        StartupState State { get; }
    }

    /// <summary>IAsyncOperation&lt;StartupTask&gt;.</summary>
    [ComImport]
    [Guid("CBEC7A4E-A046-5330-873D-0FCE228792FA")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IStartupTaskOperation
    {
        void GetIids();

        void GetRuntimeClassName();

        void GetTrustLevel();

        void PutCompleted(nint handler);

        nint GetCompleted();

        IStartupTask GetResults();
    }

    /// <summary>IAsyncOperation&lt;StartupTaskState&gt;.</summary>
    [ComImport]
    [Guid("5239A934-80E2-518F-B819-1F316F379A3F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IStartupStateOperation
    {
        void GetIids();

        void GetRuntimeClassName();

        void GetTrustLevel();

        void PutCompleted(nint handler);

        nint GetCompleted();

        StartupState GetResults();
    }

    [ComImport]
    [Guid("00000036-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAsyncInfo
    {
        void GetIids();

        void GetRuntimeClassName();

        void GetTrustLevel();

        uint Id { get; }

        AsyncStatus Status { get; }

        int ErrorCode { get; }
    }
}
