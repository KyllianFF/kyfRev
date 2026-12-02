using System.Runtime.InteropServices;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// Les notifications de Windows, avec leurs boutons, pour une application non empaquetée : Windows les accepte pour
/// l'identité (AppUserModelID) que porte le raccourci de kyfRev au menu Démarrer, posé par l'installateur. Un clic sur la
/// notification ou sur un de ses boutons revient à kyfRev tant qu'il tourne (l'événement « Activated »), avec les arguments
/// du bouton. Les API de Windows sont appelées directement, par COM, sans la projection du SDK de Windows (plusieurs
/// dizaines de mégaoctets de plus dans l'installateur pour trois appels).
/// La version portable n'a pas de raccourci, et ne doit rien écrire hors de son dossier : elle garde la bulle de l'icône.
/// </summary>
public sealed partial class WindowsToasts : IDisposable
{
    /// <summary>L'identité de kyfRev chez Windows : celle du raccourci du menu Démarrer (<c>installer/kyfRev.iss</c>).</summary>
    public const string AppId = "KyllianFF.kyfRev";

    /// <summary>Le nom du raccourci du menu Démarrer, sans son extension.</summary>
    internal const string ShortcutName = "kyfRev";

    /// <summary>Les notifications de l'application sont permises (NotificationSetting.Enabled).</summary>
    private const int Enabled = 0;

    private readonly string _appId;
    private readonly Func<bool> _hasShortcut;
    private readonly Func<string, bool> _allowed;
    private readonly Lock _gate = new();
    private IToastNotifier? _notifier;
    private IToastNotification? _shown;
    private ActivatedHandler? _handler;
    private long _token;

    /// <summary>Les notifications de kyfRev installé.</summary>
    public WindowsToasts()
        : this(AppId, HasStartShortcut, AllowedByWindows)
    {
    }

    internal WindowsToasts(string appId, Func<bool> hasShortcut, Func<string, bool>? allowed = null)
    {
        _appId = appId;
        _hasShortcut = hasShortcut;
        _allowed = allowed ?? AllowedByWindows;
    }

    /// <summary>Une raison de ne pas notifier, ou une erreur de Windows, pour le journal.</summary>
    public Action<string>? Trouble { get; set; }

    /// <summary>
    /// Windows montrera une notification de kyfRev : le raccourci du menu Démarrer est là, et ni l'utilisateur (toutes les
    /// notifications, ou celles de kyfRev, dans Paramètres › Système › Notifications) ni une stratégie ne les ont coupées.
    /// Sinon, la bulle de l'icône prend le relais. Windows ne dit pas à une application non empaquetée si ses notifications
    /// sont permises (« Setting » répond « élément introuvable ») : ses réglages se lisent dans le registre, sans y écrire.
    /// </summary>
    public bool IsAvailable
    {
        get
        {
            if (!_hasShortcut() || !_allowed(_appId))
            {
                return false;
            }
            try
            {
                return Notifier().Setting == Enabled;
            }
            catch (COMException exception) when (exception.HResult == ElementNotFound)
            {
                // Le cas ordinaire d'une application de bureau : les réglages lus plus haut font foi.
                return true;
            }
            catch (Exception exception) when (exception is COMException or InvalidCastException or EntryPointNotFoundException or DllNotFoundException)
            {
                Trouble?.Invoke(exception.Message);
                return false;
            }
        }
    }

    /// <summary>« Élément introuvable » (HRESULT_FROM_WIN32(ERROR_NOT_FOUND)).</summary>
    private const int ElementNotFound = unchecked((int)0x80070490);

    /// <summary>
    /// Les réglages de Windows pour les notifications de <paramref name="appId"/> : toutes coupées
    /// (<c>PushNotifications\ToastEnabled</c> à 0), celles de l'application coupées (<c>Notifications\Settings\…\Enabled</c>
    /// à 0), ou coupées par une stratégie (<c>NoToastApplicationNotification</c>).
    /// </summary>
    internal static bool AllowedByWindows(string appId)
    {
        const string settings = @"Software\Microsoft\Windows\CurrentVersion\";
        const string policies = @"Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications";
        static int? Read(Microsoft.Win32.RegistryKey root, string key, string name)
        {
            using var found = root.OpenSubKey(key);
            return found?.GetValue(name) is int value ? value : null;
        }
        return Read(Microsoft.Win32.Registry.CurrentUser, settings + "PushNotifications", "ToastEnabled") != 0
            && Read(Microsoft.Win32.Registry.CurrentUser, settings + @"Notifications\Settings\" + appId, "Enabled") != 0
            && Read(Microsoft.Win32.Registry.CurrentUser, policies, "NoToastApplicationNotification") != 1
            && Read(Microsoft.Win32.Registry.LocalMachine, policies, "NoToastApplicationNotification") != 1;
    }

    /// <summary>
    /// Montre la notification décrite par <paramref name="xml"/> (le schéma des notifications de Windows). Un clic dessus, ou
    /// sur un de ses boutons, appelle <paramref name="activated"/> avec ses arguments, hors du fil de l'interface. Elle
    /// remplace celle d'avant.
    /// </summary>
    /// <returns>Vrai si Windows l'a prise ; faux sinon, et la bulle prend le relais.</returns>
    public bool Show(string xml, Action<string> activated)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(xml);
        ArgumentNullException.ThrowIfNull(activated);
        try
        {
            var toast = PrepareToast(xml, activated);
            Notifier().Show(toast);
            return true;
        }
        catch (Exception exception) when (exception is COMException or InvalidCastException or ArgumentException or EntryPointNotFoundException or DllNotFoundException)
        {
            Trouble?.Invoke(exception.Message);
            return false;
        }
    }

    /// <summary>La notification de <paramref name="xml"/>, prête à montrer, qui appelle <paramref name="activated"/> au clic ; elle remplace celle d'avant.</summary>
    internal object Prepare(string xml, Action<string> activated) => PrepareToast(xml, activated);

    private IToastNotification PrepareToast(string xml, Action<string> activated)
    {
        var document = (IXmlDocumentIO)Activate("Windows.Data.Xml.Dom.XmlDocument");
        using (var text = new HString(xml))
        {
            document.LoadXml(text.Handle);
        }
        var factory = (IToastNotificationFactory)Factory("Windows.UI.Notifications.ToastNotification", typeof(IToastNotificationFactory).GUID);
        var toast = factory.CreateToastNotification((IXmlDocument)document);
        var handler = new ActivatedHandler(activated);
        toast.AddActivated(handler, out var token);
        lock (_gate)
        {
            Forget();
            _shown = toast;
            _handler = handler;
            _token = token;
        }
        return toast;
    }

    /// <summary>Retire la notification montrée, s'il y en a une : kyfRev se ferme, personne ne répondrait plus à ses boutons.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_shown is { } shown && _notifier is { } notifier)
            {
                try
                {
                    notifier.Hide(shown);
                }
                catch (COMException exception)
                {
                    Trouble?.Invoke(exception.Message);
                }
            }
            Forget();
        }
    }

    /// <summary>Le raccourci de kyfRev au menu Démarrer, de l'utilisateur ou de tous : c'est lui qui porte l'identité.</summary>
    internal static bool HasStartShortcut() =>
        new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms }
            .Select(Environment.GetFolderPath)
            .Any(folder => folder.Length > 0 && File.Exists(Path.Combine(folder, ShortcutName + ".lnk")));

    /// <summary>Le texte des arguments d'une activation (IToastActivatedEventArgs).</summary>
    internal static string ArgumentsOf(nint args)
    {
        if (args == 0 || Marshal.GetObjectForIUnknown(args) is not IToastActivatedEventArgs activation)
        {
            return string.Empty;
        }
        var arguments = activation.Arguments;
        try
        {
            return HString.Read(arguments);
        }
        finally
        {
            _ = WindowsDeleteString(arguments);
        }
    }

    private void Forget()
    {
        if (_shown is { } shown && _handler is not null)
        {
            try
            {
                shown.RemoveActivated(_token);
            }
            catch (COMException exception)
            {
                Trouble?.Invoke(exception.Message);
            }
        }
        _shown = null;
        _handler = null;
    }

    private IToastNotifier Notifier()
    {
        lock (_gate)
        {
            if (_notifier is null)
            {
                var manager = (IToastNotificationManagerStatics)Factory("Windows.UI.Notifications.ToastNotificationManager", typeof(IToastNotificationManagerStatics).GUID);
                using var id = new HString(_appId);
                _notifier = manager.CreateToastNotifierWithId(id.Handle);
            }
            return _notifier;
        }
    }

    private static object Factory(string className, Guid iid)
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

    private static object Activate(string className)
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

    /// <summary>Une chaîne de Windows Runtime (HSTRING), le temps d'un appel.</summary>
    private readonly struct HString : IDisposable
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

    /// <summary>Ce qui reçoit un clic sur la notification : TypedEventHandler&lt;ToastNotification, Object&gt;.</summary>
    [ComVisible(true)]
    [Guid("AB54DE2D-97D9-5528-B6AD-105AFE156530")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IActivatedHandler
    {
        /// <summary>Un clic : la notification, et ses arguments (IToastActivatedEventArgs).</summary>
        void Invoke(nint sender, nint args);
    }

    /// <summary>Le clic arrive hors du fil de l'interface : les arguments de la notification ou du bouton, puis la suite.</summary>
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.None)]
    internal sealed class ActivatedHandler(Action<string> activated) : IActivatedHandler
    {
        /// <inheritdoc/>
        public void Invoke(nint sender, nint args) => activated(ArgumentsOf(args));
    }

    // Les interfaces de Windows Runtime héritent d'IInspectable : ses trois méthodes ouvrent chaque table, dans l'ordre de
    // Windows, et ne servent pas ici.
    [ComImport]
    [Guid("50AC103F-D235-4598-BBEF-98FE4D1A3AD4")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastNotificationManagerStatics
    {
        void GetIids();

        void GetRuntimeClassName();

        void GetTrustLevel();

        IToastNotifier CreateToastNotifier();

        IToastNotifier CreateToastNotifierWithId(nint applicationId);
    }

    [ComImport]
    [Guid("75927B93-03F3-41EC-91D3-6E5BAC1B38E7")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastNotifier
    {
        void GetIids();

        void GetRuntimeClassName();

        void GetTrustLevel();

        void Show(IToastNotification notification);

        void Hide(IToastNotification notification);

        int Setting { get; }
    }

    [ComImport]
    [Guid("04124B20-82C6-4229-B109-FD9ED4662B53")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastNotificationFactory
    {
        void GetIids();

        void GetRuntimeClassName();

        void GetTrustLevel();

        IToastNotification CreateToastNotification(IXmlDocument content);
    }

    [ComImport]
    [Guid("997E2675-059E-4E60-8B06-1760917C8B80")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastNotification
    {
        void GetIids();

        void GetRuntimeClassName();

        void GetTrustLevel();

        nint Content { get; }

        void PutExpirationTime(nint value);

        nint GetExpirationTime();

        void AddDismissed(nint handler, out long token);

        void RemoveDismissed(long token);

        void AddActivated(IActivatedHandler handler, out long token);

        void RemoveActivated(long token);
    }

    [ComImport]
    [Guid("E3BF92F3-C197-436F-8265-0625824F8DAC")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IToastActivatedEventArgs
    {
        void GetIids();

        void GetRuntimeClassName();

        void GetTrustLevel();

        nint Arguments { get; }
    }

    [ComImport]
    [Guid("F7F3A506-1E87-42D6-BCFB-B8C809FA5494")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IXmlDocument
    {
        void GetIids();

        void GetRuntimeClassName();

        void GetTrustLevel();
    }

    [ComImport]
    [Guid("6CD0E74E-EE65-4489-9EBF-CA43E87BA637")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IXmlDocumentIO
    {
        void GetIids();

        void GetRuntimeClassName();

        void GetTrustLevel();

        void LoadXml(nint xml);
    }
}
