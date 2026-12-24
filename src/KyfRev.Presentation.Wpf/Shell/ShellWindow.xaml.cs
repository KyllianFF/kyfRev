using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using KyfRev.Application.Ports;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Fenêtre principale. Sa largeur décide de la disposition du menu (<see cref="ShellLayout"/>).
/// Le focus suit l'utilisateur : il entre dans la recherche quand elle s'ouvre et revient d'où il
/// venait quand elle se ferme ; au démarrage, il est sur le menu. En plein écran, la fenêtre perd
/// son cadre et couvre tout l'écran ; elle retrouve ensuite son état. Elle dessine sa barre de titre ;
/// Windows garde ce qui fait une fenêtre, jusqu'au menu des dispositions sur le bouton « Agrandir ».
/// </summary>
public sealed partial class ShellWindow : Window
{
    private const int NonClientCalcSize = 0x0083;
    private const int NonClientHitTest = 0x0084;
    private const int NonClientLeftButtonDown = 0x00A1;
    private const int NonClientLeftButtonUp = 0x00A2;
    private const int NonClientMouseLeave = 0x02A2;
    private const int NonClientRightButtonDown = 0x00A4;
    private const int OnCaption = 2;
    private const int OnMaximizeButton = 9;
    private const int QueryEndSession = 0x0011;
    private const int EndSessionMessage = 0x0016;

    /// <summary><c>ENDSESSION_CRITICAL</c> : Windows termine la session quoi qu'on réponde, et ne laisse qu'une seconde pour répondre.</summary>
    private const long EndSessionCritical = 0x40000000;

    /// <summary><c>WVR_REDRAW</c> : la réponse à <c>WM_NCCALCSIZE</c> que donne le cadre, la fenêtre redessinée en entier.</summary>
    private const int RedrawWhole = 0x0300;

    /// <summary>L'épaisseur du bord qui redimensionne la fenêtre : celle du cadre (<c>ResizeBorderThickness</c>).</summary>
    internal const double ResizeBorder = 6;

    /// <summary>Ce qu'un coin prend sur chacun de ses deux bords : la diagonale se trouve sans viser au pixel.</summary>
    internal const double ResizeCorner = 16;

    private readonly ShellViewModel _shell;
    private const double PaletteEdge = 16;
    private const double PaletteMinWidth = 360;
    private const double PaletteMinHeight = 120;
    private const double PaletteMaxHeight = 520;

    /// <summary>Ce qui entoure la liste de la recherche, en hauteur : les marges de sa carte, et la ligne d'aide.</summary>
    private const double PaletteAround = 120;

    private IInputElement? _focusBeforePalette;
    private bool _paletteLeft;
    private WindowState _windowedState;
    private WindowState _lastState;
    private ResizeMode _windowedResize = ResizeMode.CanResize;

    /// <summary>Les entrées du menu de ce résultat de la recherche ; aucune si ce n'est pas une fiche.</summary>
    internal static IReadOnlyList<Control> ResultMenuItems(object? result, SheetActionsViewModel? actions) =>
        result is PaletteEntry { Sheet: { } sheet } && actions is not null ? SheetMenu.Items(actions.Today(sheet), actions) : [];

    /// <summary>La fenêtre de la coquille <paramref name="shell"/>.</summary>
    public ShellWindow(ShellViewModel shell)
    {
        ArgumentNullException.ThrowIfNull(shell);
        _shell = shell;
        InitializeComponent();
        // Un résultat de Ctrl+K qui est une fiche a le menu de la fiche, le même que partout (rangée 23A).
        PaletteResults.ContextMenu = new ContextMenu();
        PaletteResults.ContextMenuOpening += (_, e) => ActionMenus.Fill(
            PaletteResults.ContextMenu,
            ResultMenuItems((e.OriginalSource as FrameworkElement)?.DataContext, _shell.SheetActions),
            e);
        // Les raccourcis marqués prennent les touches choisies dans les paramètres.
        KyfRev.Presentation.Wpf.Shell.ShortcutMap.Follow(this);
        DataContext = shell;
        shell.Appearance.Attach(this);
        shell.PropertyChanged += OnShellChanged;
        // Le thème bascule en fondu : l'image de l'ancien s'efface par-dessus le nouveau.
        shell.Appearance.ThemeChanging += (_, _) => FadeTheme();
        // Une vue qui en remplace une autre arrive en montant un peu.
        // La vue quittée reste à l'écran, par son image, le temps que la suivante soit prête.
        Closed += (_, _) => StopWatchingArrival();
        shell.PropertyChanging += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellViewModel.Current))
            {
                HoldPage();
            }
        };
        shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellViewModel.Current))
            {
                ArrivePage();
            }
        };
        // MouseUp remonte jusqu'à la liste, même quand l'élément cliqué l'a déjà traité.
        PaletteResults.AddHandler(MouseUpEvent, new MouseButtonEventHandler(OnPaletteClick), handledEventsToo: true);
        MoreMenu.AddHandler(MenuItem.ClickEvent, new RoutedEventHandler(OnOverflowClick));
        Root.SizeChanged += (_, e) => shell.WindowWidth = e.NewSize.Width;
        // Le menu réduit, élargi ou masqué : son bord glisse de l'ancienne largeur à la nouvelle.
        Sidebar.LayoutUpdated += (_, _) => FollowSidebar();
        // Le guide prend la place que la fenêtre lui laisse : ni plus large, ni plus haut qu'elle.
        Root.SizeChanged += (_, e) => (GuidePane.Width, GuidePane.Height) = GuideSize(e.NewSize);
        PreviewMouseDown += OnClickAnywhere;
        // Un clic : l'utilisateur est là. Le clavier qui entre dans un éditeur web, dont les frappes ne passent pas par ici, se dit à part.
        PreviewMouseDown += (_, _) => shell.Touch(byKey: false);
        MenuPeekCard.PreviewMouseDown += (_, _) => shell.Touch(byKey: false);
        AddHandler(GotFocusEvent, new RoutedEventHandler((_, e) =>
        {
            if (e.OriginalSource is HwndHost)
            {
                shell.EnterWeb();
            }
        }), handledEventsToo: true);
        shell.WebHoldsKeyboard = () => IsActive && FocusManager.GetFocusedElement(this) is HwndHost;
        Deactivated += (_, _) => _shell.ClosePalette();
        Loaded += (_, _) => ShowIcon();
        DpiChanged += (_, _) => ShowIcon();
        LocationChanged += (_, _) =>
        {
            FitFrame();
            FitScreen();
        };
        Loaded += (_, _) => FocusNavigation();
        ContentRendered += (_, _) => IsRendered = true;
        // Le coffre ouvert, l'îlot de ses schémas démarre en arrière-plan : la vue s'affichera dès le premier clic.
        WarmUp = new Schemas.SchemaWarmUp(WarmHost, () => shell.AllNavigation
            .Select(entry => entry.Page).OfType<Pages.SchemasPageViewModel>().FirstOrDefault());
        shell.WorkspaceOpening += (_, _) => WarmUp.Schedule();
        if (shell.Leaving is { } closing)
        {
            Follow(closing);
        }
        if (shell.Leftovers is { } leftovers)
        {
            Follow(leftovers);
        }
    }

    /// <summary>
    /// La bande des dossiers de conversion restés (rangée 61) suit son modèle : le focus qu'elle tenait, ou que sa fenêtre allait
    /// lui rendre, ne se perd pas ; son annonce, faite fenêtre cachée, est refaite quand la fenêtre paraît.
    /// </summary>
    private void Follow(LeftoverConversionsViewModel leftovers)
    {
        leftovers.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LeftoverConversionsViewModel.Announcement) && leftovers.Announcement.Length > 0 && !IsVisible)
            {
                // Lancé dans la barre d'état : personne ne l'a entendue.
                _announceLeftover = true;
            }
            else if (e.PropertyName == nameof(LeftoverConversionsViewModel.HasBanner) && !leftovers.HasBanner && HoldsLeftoverFocus())
            {
                // La dernière bande s'en va (retirée, « Plus tard ») : le focus qu'elle tenait, ou que sa fenêtre lui rendrait,
                // va à la page. Une fois la fenêtre refermée et le focus rendu : avant, la fenêtre le reprendrait.
                Dispatcher.BeginInvoke(DispatcherPriority.Input, RestoreLeftoverFocus);
            }
            else if (e.PropertyName == nameof(LeftoverConversionsViewModel.IsWorking) && !leftovers.IsWorking && _retireRegainsFocus)
            {
                // Un effacement arrêté par « Annuler » rend la main : la fenêtre, fermée, n'a pas pu rendre le focus à « Retirer… »,
                // éteint jusque-là ; il y revient, ou va à la page si la bande s'en va.
                _retireRegainsFocus = false;
                Dispatcher.BeginInvoke(DispatcherPriority.Input, RestoreLeftoverFocus);
            }
        };
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && _announceLeftover)
            {
                _announceLeftover = false;
                if (leftovers.HasBanner)
                {
                    leftovers.AnnounceAgain();
                }
            }
        };
    }

    /// <summary>L'annonce de la bande s'est faite fenêtre cachée : elle est refaite quand la fenêtre paraît.</summary>
    private bool _announceLeftover;

    /// <summary>La fenêtre de retrait s'est fermée avec le focus pendant un effacement : « Retirer… » le reprend une fois rallumé.</summary>
    private bool _retireRegainsFocus;

    /// <summary>Le focus est dans la bande, ou dans sa fenêtre de retrait, qui le rendra à la bande en se fermant.</summary>
    private bool HoldsLeftoverFocus() => LeftoverBanner.IsKeyboardFocusWithin || LeftoverDialog.IsKeyboardFocusWithin || _retireRegainsFocus;

    /// <summary>
    /// Le focus perdu en quittant la bande ou sa fenêtre revient à « Retirer… », quand la bande est là et le bouton allumé ; sinon,
    /// à la page. Gardé ailleurs, il y reste.
    /// </summary>
    private void RestoreLeftoverFocus()
    {
        if (!KeyboardFocus.IsLost())
        {
            return;
        }
        if (LeftoverRetireButton is { IsVisible: true, IsEnabled: true })
        {
            LeftoverRetireButton.Focus();
        }
        else
        {
            Page.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
    }

    /// <summary>
    /// La fermeture de kyfRev passe par cette fenêtre : elle se ferme, une fois la fermeture acceptée, par le Dispatcher (jamais
    /// depuis sa propre fermeture) ; elle dit si un éditeur web se montre encore, et cache sa page s'il le faut ; revenu, la
    /// croix reprend son réglage.
    /// </summary>
    private void Follow(LeavingFlow closing)
    {
        closing.CloseWindow = () => Dispatcher.BeginInvoke(DispatcherPriority.Normal, Close);
        closing.ShowsNativeWindow = () => HostsNativeWindow(Page);
        // Revenu : la croix reprend son réglage, et un refus de Windows de tout à l'heure ne compte plus.
        closing.Kept += (_, _) =>
        {
            _leaving = false;
            Session.Restart();
        };
        // Réglée (enregistrée, « Revenir », « Fermer », un verrouillage), la fermeture ne retient plus Windows. Finie après un refus,
        // elle laisse Windows reprendre l'arrêt : marqué avant que la fenêtre ne se ferme, la mise à jour attendra. La session finie
        // pour de bon, la raison reste jusqu'à la fin du rangement (EndSession) ; une conversion qui retient Windows garde la sienne.
        closing.Settled += (_, _) =>
        {
            if (closing.MayClose)
            {
                Session.ClosingFinished();
            }
            if (!Session.HasEnded && _heldBy is null)
            {
                Unblock();
            }
        };
        closing.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LeavingFlow.IsPageHidden))
            {
                Page.Visibility = closing.IsPageHidden ? Visibility.Hidden : Visibility.Visible;
            }
        };
        _shell.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ShellViewModel.IsLeaving) && _shell.IsLeaving)
            {
                // Le menu montré au survol se referme : on n'y change plus de vue.
                ClosePeek();
                // Le clavier quitte ce qu'on écrivait, une fois le voile posé : la saisie s'arrête, même dans un champ de la page. Un
                // message déjà ouvert le garde.
                Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
                {
                    if (_shell.IsLeaving && !ClosingDialog.IsKeyboardFocusWithin)
                    {
                        ClosingVeil.Focus();
                    }
                });
            }
        };
    }

    /// <summary>La fermeture attend sans message ouvert : rien de ce qu'on tape n'arrive à la page ni aux raccourcis.</summary>
    private bool SwallowsKeys => _shell is { IsLeaving: true, Leaving.IsDialogOpen: false };

    /// <summary>Agrandir, réduire ou remettre la taille de l'interface : ces raccourcis répondent même pendant une attente.</summary>
    internal static bool IsZoomKey(Key key, ModifierKeys modifiers) =>
        modifiers == ModifierKeys.Control && key is Key.OemPlus or Key.Add or Key.OemMinus or Key.Subtract or Key.D0 or Key.NumPad0;

    /// <inheritdoc/>
    /// <remarks>
    /// Pendant l'attente de la fermeture, les touches s'arrêtent ici, Échap et Alt+F4 compris ; pas celles du zoom. Sinon, une
    /// frappe dit que l'utilisateur est là : un verrouillage qui restait à faire s'annule.
    /// </remarks>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (SwallowsKeys)
        {
            e.Handled = !IsZoomKey(e.Key, e.KeyboardDevice.Modifiers);
            return;
        }
        _shell.Touch(byKey: true);
        base.OnPreviewKeyDown(e);
    }

    /// <inheritdoc/>
    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (SwallowsKeys)
        {
            e.Handled = true;
            return;
        }
        base.OnPreviewTextInput(e);
    }

    /// <summary>La préparation de l'îlot des schémas, en arrière-plan.</summary>
    internal Schemas.SchemaWarmUp WarmUp { get; }

    /// <inheritdoc/>
    /// <remarks>Échap, que rien d'autre n'a pris (un dialogue, un volet, un menu) : la pastille la plus récente se ferme.</remarks>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (!e.Handled && e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None && Notification.CloseNewestToast())
        {
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    /// <summary>La croix cache kyfRev dans la barre d'état au lieu de le fermer (Paramètres › Démarrage et barre d'état).</summary>
    public Func<bool>? ClosesToTray { get; set; }

    /// <summary>La croix vient de cacher kyfRev dans la barre d'état.</summary>
    public event EventHandler? HiddenToTray;

    /// <summary>Fermer ferme pour de bon : « Quitter kyfRev », la fin de la session, une mise à jour.</summary>
    private bool _leaving;

    /// <summary>La prochaine fermeture ferme pour de bon, même si la croix cache d'habitude kyfRev.</summary>
    public void LetClose() => _leaving = true;

    /// <summary>Ferme kyfRev pour de bon.</summary>
    public void Quit()
    {
        LetClose();
        Close();
    }

    /// <summary>
    /// Ferme kyfRev pour de bon, et dit, une fois la fermeture finie, s'il se ferme, si une conversion le garde ouvert, si un
    /// texte qui n'a pas pu être enregistré le garde ouvert (on est revenu à lui), ou si le coffre, en se verrouillant, a arrêté la
    /// fermeture.
    /// </summary>
    public async Task<CloseOutcome> QuitAsync()
    {
        var closed = false;
        void OnClosed(object? sender, EventArgs e) => closed = true;
        Closed += OnClosed;
        try
        {
            Quit();
            if (closed)
            {
                return CloseOutcome.Closed;
            }
            if (_shell.Leaving is { IsBusy: true } closing)
            {
                return await closing.Ended.ConfigureAwait(true) ? CloseOutcome.Closed
                    : closing.EndedByLock ? CloseOutcome.Locked
                    : CloseOutcome.Kept;
            }
            return _shell.Leaving?.MayClose == true ? CloseOutcome.Closed : CloseOutcome.Converting;
        }
        finally
        {
            Closed -= OnClosed;
        }
    }

    /// <summary>La raison que montre l'écran de Windows quand kyfRev retient l'arrêt ; rien : aucune n'est posée.</summary>
    public IShutdownBlock? ShutdownBlock { get; set; }

    /// <summary>
    /// Où en est la fin de session de Windows : la fenêtre la décide, l'application la lit (une mise à jour attend tant que la
    /// session se termine).
    /// </summary>
    public SessionEndState Session { get; } = new();

    /// <summary>
    /// La session se termine pour de bon (<c>WM_ENDSESSION</c>), après le dernier essai : l'application range aussitôt ce que la
    /// fin de l'application rangerait, rien ne garantissant qu'elle passe. Vrai si tout était enregistré.
    /// </summary>
    public Action<bool>? SessionEnded { get; set; }

    /// <summary>Ce que la fenêtre note d'un message de fin de session, pour le journal : jamais un nom.</summary>
    public Action<string>? SessionNote { get; set; }

    /// <summary>Un refus est en cours, ou un tour critique : la raison est posée, la fermeture attend. Un autre tour est refusé tout de suite.</summary>
    private bool _blocking;

    /// <summary>La conversion du coffre qui retient Windows : sa raison est posée, et sa fin la retire ; rien sinon.</summary>
    private ConversionPageViewModel? _heldBy;

    /// <summary>
    /// Ce que la fin de la session laisse à une conversion qui tourne pour s'arrêter et effacer son dossier temporaire (mesuré :
    /// environ 80 ms pour 700 fichiers) ; Windows en donne 30 à une fenêtre qui a posé sa raison.
    /// </summary>
    internal TimeSpan ConversionPatience { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// La fenêtre cachée de WPF demande à son tour si la session peut se terminer (<c>Application.SessionEnding</c>), avant ou
    /// après cette fenêtre : la même décision, prise comme un tour ordinaire ; un refus ou un tour critique en cours la retiennent.
    /// Acceptée par cette fenêtre, elle l'est de nouveau tout de suite : plus rien ne reste à enregistrer. Acceptée, WPF lance sa
    /// propre fermeture : la fenêtre se fermera sans rien redemander.
    /// </summary>
    public bool SessionMayEnd()
    {
        var accepted = DecideSessionEnd(critical: false);
        if (accepted)
        {
            Session.WpfCloses();
        }
        SessionNote?.Invoke(accepted ? "question de la fenêtre cachée de WPF, acceptée" : "question de la fenêtre cachée de WPF, refusée");
        return accepted;
    }

    /// <summary>
    /// Windows demande si la session peut se terminer (<c>WM_QUERYENDSESSION</c>). Dans cet ordre : un refus déjà en cours refuse
    /// tout de suite ; une conversion du coffre en cours refuse, sa raison posée (<see cref="HoldFor"/>) ; rien à enregistrer
    /// accepte ; un tour critique (Windows passe outre) pose la raison et répond aussitôt, le dernier essai venant à
    /// <c>WM_ENDSESSION</c> ; sinon la raison est posée, puis un essai de trois secondes au plus. Réussi, la raison est retirée et
    /// la session peut se terminer ; échoué, la fenêtre revient, même cachée dans la barre d'état, et le message de la fermeture
    /// s'ouvre une fois la réponse rendue : jamais pendant qu'elle se prépare.
    /// </summary>
    private bool DecideSessionEnd(bool critical)
    {
        if (_blocking)
        {
            return false;
        }
        if (_shell.Conversion is { IsConverting: true } conversion)
        {
            HoldFor(conversion, critical);
            return false;
        }
        if (_shell.Leaving is not { } closing || closing.BeginSessionEnd())
        {
            AcceptSessionEnd();
            return true;
        }
        Block(ClosingText.SessionBlocked);
        if (critical)
        {
            return false;
        }
        var saved = closing.SaveBeforeSessionEnds();
        if (Session.HasEnded)
        {
            // La session s'est finie pendant l'essai (WM_ENDSESSION reçu dans la boucle) : tout est déjà réglé et rangé.
            return true;
        }
        if (saved)
        {
            Unblock();
            AcceptSessionEnd();
            return true;
        }
        Session.Refuse();
        Reappear();
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, closing.ShowRefused);
        return false;
    }

    /// <summary>
    /// Une conversion du coffre tourne : coupée, elle laisserait son dossier temporaire, en clair après un déchiffrement. Sa raison
    /// est posée et Windows refusé ; hors d'un tour critique, la fenêtre revient, sans autre message (sa page montre la
    /// progression, si rien ne la recouvre). Sa fin retire la raison, et kyfRev reste sur son résultat : l'arrêt est à relancer.
    /// Windows passe outre (« … quand même ») : la fin de la session l'arrête (<see cref="StopConversion"/>).
    /// </summary>
    private void HoldFor(ConversionPageViewModel conversion, bool critical)
    {
        _heldBy = conversion;
        conversion.PropertyChanged += OnHeldConversionChanged;
        Block(ClosingText.SessionConverting(conversion.Direction));
        SessionNote?.Invoke("une conversion tourne, Windows est retenu");
        if (!critical)
        {
            Reappear();
        }
    }

    /// <summary>La conversion qui retient Windows a fini, réussie ou non.</summary>
    private void OnHeldConversionChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ConversionPageViewModel.IsConverting) && sender is ConversionPageViewModel { IsConverting: false })
        {
            LetGoOfConversion();
        }
    }

    /// <summary>
    /// La conversion qui retenait Windows est finie : sa raison est retirée, et kyfRev reste ouvert sur le résultat. La session
    /// finie pour de bon, la raison reste jusqu'à la fin du rangement (<see cref="EndSession"/>).
    /// </summary>
    private void LetGoOfConversion()
    {
        if (_heldBy is { } held)
        {
            held.PropertyChanged -= OnHeldConversionChanged;
            _heldBy = null;
        }
        if (!Session.HasEnded)
        {
            SessionNote?.Invoke("conversion finie, Windows n'est plus retenu");
            Unblock();
        }
    }

    /// <summary>
    /// La session se termine pour de bon pendant une conversion : elle s'arrête entre deux fichiers et efface son dossier
    /// temporaire, ou finit si elle en est à lui donner son nom. kyfRev l'attend au plus <see cref="ConversionPatience"/> ; au-delà,
    /// le dossier reste, comme après une coupure de courant, et la conversion suivante vers la même destination le nommera.
    /// </summary>
    private void StopConversion()
    {
        if (_shell.Conversion is not { } conversion)
        {
            return;
        }
        if (!conversion.IsConverting)
        {
            // Elle se prépare peut-être (le coffre se ferme pour elle) : elle ne commencera plus.
            conversion.StopForSessionEnd(TimeSpan.Zero);
            return;
        }
        // Noté avant l'attente : si Windows termine kyfRev pendant qu'il attend, le journal le dit encore.
        SessionNote?.Invoke("fin de la session, arrêt de la conversion demandé");
        var note = conversion.StopForSessionEnd(ConversionPatience) switch
        {
            SessionEndStop.Erased => "fin de la session, conversion arrêtée, son dossier temporaire effacé",
            SessionEndStop.LeftBehind => "fin de la session, conversion arrêtée, mais son dossier temporaire n'a pas pu être effacé",
            SessionEndStop.Finished => "fin de la session, la conversion avait fini",
            SessionEndStop.Broke => "fin de la session, la conversion s'est arrêtée sur une erreur imprévue : son dossier temporaire peut rester",
            SessionEndStop.NotInTime => "fin de la session, la conversion n'a pas fini à temps : son dossier temporaire reste",
            _ => "fin de la session, la conversion était déjà finie",
        };
        SessionNote?.Invoke(note);
    }

    /// <summary>La fenêtre revient, même cachée dans la barre d'état ou réduite.</summary>
    private void Reappear()
    {
        if (!IsVisible)
        {
            Show();
        }
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
    }

    /// <summary>La réponse à <c>WM_QUERYENDSESSION</c>, critique ou non selon ses drapeaux ; notée au journal.</summary>
    private bool AnswerQueryEndSession(nint flags)
    {
        var critical = (flags & EndSessionCritical) != 0;
        var accepted = DecideSessionEnd(critical);
        SessionNote?.Invoke($"question 0x{(long)flags:X8}{(critical ? " (critique)" : string.Empty)}, {(accepted ? "acceptée" : "refusée")}");
        return accepted;
    }

    /// <summary>
    /// La session peut se terminer, et la mise à jour attendra. La fermeture finie pour Windows ne vaut que pour lui : si ce tour
    /// reste en l'air (ni fin de session, ni fermeture de WPF), la prochaine croix redemande tout, et le coffre peut se verrouiller.
    /// </summary>
    private void AcceptSessionEnd()
    {
        Session.Accept();
        _shell.Leaving?.SessionGoesOn();
    }

    /// <summary>
    /// Le tour de Windows est fini (<c>WM_ENDSESSION</c>). Faux : la session continue ; un refus en cours reste en place, et son
    /// message s'ouvre s'il ne l'est pas encore (un tour critique annulé) ; sinon la fermeture redevient celle de la croix, à moins
    /// que celle de l'application n'ait déjà commencé. Vrai : la session se termine pour de bon, quoi qu'on ait répondu ; une
    /// conversion en cours s'arrête d'abord et efface son dossier temporaire (<see cref="StopConversion"/>), puis un dernier essai
    /// de trois secondes au plus, puis l'application range aussitôt ce qu'elle rangerait en partant, la raison gardée jusque-là :
    /// elle laisse à kyfRev le long délai de Windows.
    /// </summary>
    internal void EndSession(bool ending)
    {
        var closing = _shell.Leaving;
        if (!ending)
        {
            SessionNote?.Invoke(_blocking ? "fin du tour, le refus continue" : "fin du tour, la session continue");
            if (_blocking)
            {
                if (closing is { AnswersWindows: true })
                {
                    Dispatcher.BeginInvoke(DispatcherPriority.Normal, closing.ShowRefused);
                }
                return;
            }
            Session.GoOn();
            closing?.SessionGoesOn();
            return;
        }
        Session.End();
        StopConversion();
        SessionNote?.Invoke("fin de la session, dernier essai");
        var saved = closing?.SaveBeforeSessionEnds() ?? true;
        SessionNote?.Invoke(saved ? "fin de la session, tout est enregistré" : "fin de la session, un texte n'a pas pu être enregistré");
        SessionEnded?.Invoke(saved);
        Unblock();
    }

    /// <summary>Pose la raison <paramref name="reason"/> sur cette fenêtre, celle dont l'écran de Windows montre le titre et l'icône.</summary>
    private void Block(string reason)
    {
        _blocking = true;
        ShutdownBlock?.Block(new WindowInteropHelper(this).Handle, reason);
    }

    /// <summary>
    /// Retire la raison : la fermeture est réglée, Windows n'est plus retenu. Toujours sur le fil de la fenêtre, comme Windows
    /// l'exige : demandé d'ailleurs (une minuterie qui rappelle sur le pool de fils), il y repasse.
    /// </summary>
    internal void Unblock()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Send, Unblock);
            return;
        }
        if (_blocking)
        {
            _blocking = false;
            ShutdownBlock?.Unblock(new WindowInteropHelper(this).Handle);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Dans cet ordre : une conversion en cours garde kyfRev ouvert, même recouverte par un fichier pris d'ailleurs (la fin de la
    /// session, qui passerait outre, la retient avant : <see cref="HoldFor"/>) ; une fermeture déjà en cours ne se redemande pas
    /// (un second clic sur la croix ne fait rien) ; une fermeture acceptée, ou celle de l'application commencée par la fin de la
    /// session, ferme ; la croix, réglage choisi, cache kyfRev dans la barre d'état ; sinon chaque vue finit ce qu'elle a en
    /// cours, et la fenêtre ne se ferme tout de suite que si tout est enregistré (<see cref="LeavingFlow"/>). Un refus de Windows
    /// d'avant ne compte plus pour cette nouvelle fermeture.
    /// </remarks>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        // Coupée, une conversion laisse un dossier temporaire, le coffre en clair s'il s'agit d'un déchiffrement : la page
        // demande de laisser kyfRev ouvert jusqu'au bout.
        e.Cancel = e.Cancel || _shell.Conversion is { IsConverting: true };
        if (!e.Cancel && !Session.AppClosing && _shell.Leaving?.MayClose != true)
        {
            if (_shell.Leaving is { IsBusy: true, IsDeparting: false })
            {
                e.Cancel = true;
            }
            else if (!_leaving && ClosesToTray?.Invoke() == true)
            {
                // La croix, réglage choisi : kyfRev se cache dans la barre d'état ; il reste prêt pour la capture et les rappels.
                e.Cancel = true;
                Hide();
                HiddenToTray?.Invoke(this, EventArgs.Empty);
            }
            else if (_shell.Leaving is { } closing)
            {
                Session.Restart();
                e.Cancel = !closing.Request();
            }
        }
        base.OnClosing(e);
    }

    /// <inheritdoc/>
    protected override void OnSourceInitialized(EventArgs e)
    {
        // Après la base : ce filtre passe donc avant celui du cadre, qui répondrait à sa place.
        base.OnSourceInitialized(e);
        HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(OnWindowMessage);
        FitScreen();
    }

    /// <summary>La taille du guide dans l'aide, pour une fenêtre de cette taille : 800 × 440 au plus, et ce qui reste autour de l'aide au moins.</summary>
    internal static (double Width, double Height) GuideSize(Size window) =>
        (Math.Clamp(window.Width - 96, 240, 800), Math.Clamp(window.Height - 300, 160, 440));

    /// <inheritdoc/>
    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        var maximized = WindowState == WindowState.Maximized;
        var label = maximized ? ShellText.WindowRestore : ShellText.WindowMaximize;
        MaximizeIcon.Text = maximized ? Icons.WindowRestore : Icons.WindowMaximize;
        MaximizeButton.ToolTip = label;
        AutomationProperties.SetName(MaximizeButton, label);
        FitFrame();
        // Rendue depuis la barre des tâches, la fenêtre pouvait garder la mise en page d'une taille d'avant : une grande bande vide
        // en bas, jusqu'à la navigation suivante. Le cadre est recalculé, puis le contenu remis à la taille de la fenêtre.
        if (_lastState == WindowState.Minimized && WindowState != WindowState.Minimized)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, Refill);
        }
        _lastState = WindowState;
    }

    /// <summary>La largeur du menu à la dernière mise en page (0 : masqué) ; négative avant la première.</summary>
    private double _sidebarWidth = -1;

    /// <summary>
    /// Après une mise en page : si le menu a changé de largeur (barre, colonne d'icônes, masqué), son bord glisse de
    /// l'ancienne à la nouvelle, et la page avec lui. La mise en page, elle, a déjà changé, une seule fois. Une page qui
    /// montre une fenêtre native (l'éditeur d'Écrire, les Schémas) ne glisse pas : le rendu ne déplace pas ces fenêtres.
    /// </summary>
    /// <returns>Vrai si une transition a commencé.</returns>
    /// <summary>
    /// Le nombre de points de l'image de la fenêtre dans l'ancien thème, au plus. La dessiner prend une quinzaine de millisecondes par million
    /// de points, avant que le thème ne change : sur un très grand écran, elle est dessinée moins fine (elle s'efface en un
    /// dixième de seconde) plutôt que de retarder le changement.
    /// </summary>
    internal const double PageGhostPixels = 1_500_000;

    /// <summary>
    /// Le thème va changer : l'image de la fenêtre telle qu'elle est, dans l'ancien thème, est posée par-dessus et s'efface
    /// pendant que les nouvelles couleurs prennent place dessous. Une fenêtre native (l'éditeur, les schémas) passe devant
    /// cette image : elle change de couleurs d'elle-même.
    /// </summary>
    /// <returns>Vrai si le fondu a commencé.</returns>
    internal bool FadeTheme()
    {
        Transitions.StopExit(ThemeGhost);
        ThemeGhost.Visibility = Visibility.Collapsed;
        ThemeGhost.Source = null;
        if (!IsLoaded || Frame.ActualWidth < 1 || Frame.ActualHeight < 1
            || Transitions.DurationOf(Frame, KyfRev.DesignSystem.DesignKeys.FastDuration) == TimeSpan.Zero)
        {
            return false;
        }
        ThemeGhost.Source = Portrait(Frame);
        ThemeGhost.Width = Frame.ActualWidth;
        ThemeGhost.Height = Frame.ActualHeight;
        ThemeGhost.Visibility = Visibility.Visible;
        return Transitions.Exit(
            ThemeGhost,
            () =>
            {
                ThemeGhost.Visibility = Visibility.Collapsed;
                ThemeGhost.Source = null;
            },
            KyfRev.DesignSystem.DesignKeys.FastDuration,
            kind: KyfRev.DesignSystem.MotionKinds.Views);
    }

    /// <summary>
    /// L'image d'un élément tel qu'il est à l'écran, point pour point, à sa place : posée par-dessus lui, elle ne le décale pas.
    /// Moins fine s'il est très grand (voir <see cref="PageGhostPixels"/>).
    /// </summary>
    private System.Windows.Media.Imaging.RenderTargetBitmap Portrait(FrameworkElement element)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        var fine = GhostScale(element.ActualWidth * dpi.DpiScaleX * element.ActualHeight * dpi.DpiScaleY);
        var picture = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)Math.Ceiling(element.ActualWidth * dpi.DpiScaleX * fine), (int)Math.Ceiling(element.ActualHeight * dpi.DpiScaleY * fine), dpi.PixelsPerInchX * fine, dpi.PixelsPerInchY * fine, PixelFormats.Pbgra32);
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            // La zone peinte est celle que la mise en page donne à l'élément, pas le contour de ce qu'il dessine : sans cela,
            // ses marges intérieures disparaissent de l'image, qui paraît alors décalée vers le haut et la gauche.
            var place = new Rect(element.RenderSize);
            var brush = new VisualBrush(element) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = place };
            context.DrawRectangle(brush, null, place);
        }
        picture.Render(drawing);
        picture.Freeze();
        return picture;
    }

    /// <summary>La finesse de l'image d'une vue de <paramref name="pixels"/> points : entière tant qu'elle tient dans <see cref="PageGhostPixels"/>.</summary>
    internal static double GhostScale(double pixels) => pixels <= PageGhostPixels ? 1 : Math.Sqrt(PageGhostPixels / pixels);

    /// <summary>
    /// La vue courante vient de changer : elle arrive en montant un peu et se pose (voir <see cref="Transitions.Arrive"/>).
    /// Une vue qui montre une fenêtre native (l'éditeur, les schémas) est montrée telle quelle : sa fenêtre ne suivrait pas.
    /// </summary>
    /// <remarks>
    /// Une fiche n'arrive pas ainsi (rangée 41A) : invisible le temps de sa mise en page, elle laissait la fenêtre vide un tiers
    /// de seconde. Son cadre est posé tout de suite, avec une feuille en attente, et c'est son texte qui paraît en fondu.
    /// </remarks>
    /// <returns>Vrai si une arrivée est prévue.</returns>
    internal bool ArrivePage()
    {
        // Un changement de vue en remplace un autre : ce que le précédent attendait encore ne touche plus à rien.
        var navigation = ++_navigation;
        StopWatchingArrival();
        if (_shell.Current.Page is SheetPageViewModel)
        {
            ReleasePage();
            Transitions.ArriveInPlace(Page);
            return false;
        }
        // L'image de la vue quittée s'en va à la première image où la nouvelle se voit.
        var arrives = Transitions.Arrive(Page, () =>
        {
            ReleaseWhenSeen(navigation);
            return HostsNativeWindow(Page);
        });
        if (!arrives)
        {
            ReleasePage();
        }
        return arrives;
    }

    /// <summary>
    /// La vue va changer : l'image de celle qu'on quitte est posée par-dessus, à sa place. La suivante reste invisible le
    /// temps de se mettre en page (voir <see cref="Transitions.Arrive"/>) ; sans cette image, la zone centrale restait vide
    /// pendant ce temps, près d'une demi-seconde à la première ouverture du Carnet. Rien quand les vues ne bougent pas
    /// (la suivante est montrée tout de suite), ni sous une fenêtre native, qu'une image ne montre pas. Une image déjà
    /// posée reste : deux changements coup sur coup gardent la dernière vue qu'on a vraiment vue.
    /// </summary>
    /// <remarks>
    /// Une vue quittée pendant qu'elle arrivait encore (des clics rapprochés dans le menu) est d'abord remise au repos,
    /// entière et à sa place : sans cela son image la montrait à demi transparente ou décalée, figée ainsi jusqu'à la
    /// vue suivante.
    /// </remarks>
    /// <returns>Vrai si une image tient la place.</returns>
    internal bool HoldPage()
    {
        if (PageGhost.Visibility == Visibility.Visible)
        {
            return true;
        }
        if (!IsLoaded || Page.ActualWidth < 1 || Page.ActualHeight < 1 || Page.Content is null
            || Transitions.DurationOf(Page, KyfRev.DesignSystem.DesignKeys.PageDuration) == TimeSpan.Zero
            || HostsNativeWindow(Page))
        {
            return false;
        }
        Transitions.ArriveInPlace(Page);
        PageGhost.Source = Portrait(Page);
        PageGhost.Width = Page.ActualWidth;
        PageGhost.Height = Page.ActualHeight;
        PageGhost.Visibility = Visibility.Visible;
        return true;
    }

    // Le numéro du dernier changement de vue : un rappel prévu pour un changement plus ancien ne fait plus rien.
    private int _navigation;

    // Ce qui regarde, image après image, si la nouvelle vue se voit ; rien quand personne n'attend.
    private EventHandler? _arrivalWatch;

    /// <summary>Vrai tant que l'image de la vue quittée attend que la nouvelle se voie.</summary>
    internal bool WatchesArrival => _arrivalWatch is not null;

    /// <summary>
    /// La nouvelle vue commence son fondu. À ses premières images elle est invisible, puis très pâle : retirer l'image de la
    /// vue quittée à cet instant laissait une image vide, un éclair de la couleur du fond, très visible en thème clair.
    /// L'image reste donc, sur son fond plein, jusqu'à ce que la nouvelle vue soit assez visible dessous (voir
    /// <see cref="SeenEnough"/>), et s'en va alors d'un coup : jamais de vide, jamais deux vues l'une sur l'autre, et seule
    /// la vue qui arrive s'anime. Le fondu et la montée ne changent pas ; leur début se passe sous l'image.
    /// </summary>
    /// <param name="navigation">Le changement de vue qui le demande.</param>
    /// <returns>Vrai si l'image attend.</returns>
    internal bool ReleaseWhenSeen(int navigation)
    {
        StopWatchingArrival();
        if (navigation != _navigation || PageGhost.Visibility != Visibility.Visible)
        {
            return false;
        }
        _arrivalWatch = (_, _) => ReleaseIfSeen(navigation);
        CompositionTarget.Rendering += _arrivalWatch;
        return true;
    }

    /// <summary>
    /// L'opacité à partir de laquelle la vue qui arrive remplace l'image de la vue quittée. À 0,6 le passage de l'une à
    /// l'autre ne fait plus d'éclair pâle ; le fondu de 120 ms y arrive en trois ou quatre images.
    /// </summary>
    internal const double SeenEnough = 0.6;

    /// <summary>À chaque image : la vue se voit-elle assez ? Si oui, ou si elle n'arrive plus, l'image de la vue quittée s'en va.</summary>
    /// <returns>Vrai si l'image a rendu la place.</returns>
    internal bool ReleaseIfSeen(int navigation)
    {
        if (navigation != _navigation)
        {
            StopWatchingArrival();
            return false;
        }
        if (Page.Opacity < SeenEnough && Transitions.GetIsArriving(Page))
        {
            return false;
        }
        ReleasePage();
        return true;
    }

    private void StopWatchingArrival()
    {
        if (_arrivalWatch is { } watch)
        {
            CompositionTarget.Rendering -= watch;
            _arrivalWatch = null;
        }
    }

    /// <summary>L'image de la vue quittée rend la place d'un coup, et sa mémoire avec : la nouvelle vue est là.</summary>
    internal void ReleasePage()
    {
        StopWatchingArrival();
        PageGhost.Visibility = Visibility.Collapsed;
        PageGhost.Source = null;
    }

    internal bool FollowSidebar()
    {
        var width = Sidebar.Visibility == Visibility.Visible ? Sidebar.ActualWidth : 0;
        var before = _sidebarWidth;
        if (Math.Abs(width - before) < 0.5)
        {
            return false;
        }
        _sidebarWidth = width;
        // La première largeur est celle qu'on trouve en ouvrant : elle ne s'anime pas.
        return before >= 0 && IsLoaded && Transitions.Resize(Sidebar, MenuCurtain, HostsNativeWindow(Page) ? null : Page, before, width);
    }

    /// <summary>Vrai si une fenêtre native (un moteur web) se montre sous cet élément.</summary>
    internal static bool HostsNativeWindow(DependencyObject root)
    {
        if (root is HwndHost { IsVisible: true })
        {
            return true;
        }
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is not UIElement { IsVisible: false } && HostsNativeWindow(child))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Le cadre recalculé par Windows, et le contenu remis à la taille de la fenêtre.</summary>
    internal void Refill()
    {
        _shell.Appearance.RefreshFrame(new WindowInteropHelper(this).Handle);
        FitFrame();
        InvalidateMeasure();
        Root.InvalidateMeasure();
        UpdateLayout();
    }

    /// <inheritdoc/>
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        FitFrame();
        FitScreen();
    }

    /// <summary>
    /// Donne à la coquille l'espace de travail de l'écran où se trouve la fenêtre, en pixels indépendants : le zoom ne dépasse pas
    /// ce que cet écran peut tenir, la fenêtre gardant sa largeur minimale.
    /// </summary>
    internal void FitScreen()
    {
        var area = _shell.Appearance.WorkArea(new WindowInteropHelper(this).Handle);
        if (area.Width <= 0 || area.Height <= 0)
        {
            return;
        }
        var dpi = VisualTreeHelper.GetDpi(this);
        _shell.FitScreen(area.Width / dpi.DpiScaleX, area.Height / dpi.DpiScaleY);
    }

    /// <summary>
    /// Agrandie, Windows étend la fenêtre au-delà de l'écran de l'épaisseur de son cadre ; comme l'application dessine le sien, le contenu
    /// se retire d'autant, mesuré sur l'écran où elle se trouve. Le haut de la barre reste visible, le bas reste au-dessus de la barre des tâches.
    /// </summary>
    internal void FitFrame()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (WindowState != WindowState.Maximized || _shell.IsFullScreen || handle == 0)
        {
            Frame.Margin = default;
            return;
        }
        var overhang = _shell.Appearance.MaximizedOverhang(handle);
        var dpi = VisualTreeHelper.GetDpi(this);
        Frame.Margin = new Thickness(overhang.Left / dpi.DpiScaleX, overhang.Top / dpi.DpiScaleY, overhang.Right / dpi.DpiScaleX, overhang.Bottom / dpi.DpiScaleY);
    }

    /// <summary>
    /// Ce que Windows demande à la fenêtre. « Agrandir » se déclare comme le vrai bouton : sans cela, Windows 11 n'y ouvre pas son menu
    /// des dispositions.
    /// </summary>
    internal nint OnWindowMessage(nint window, int message, nint wParam, nint lParam, ref bool handled)
    {
        switch (message)
        {
            case NonClientCalcSize when wParam != 0 && !_shell.IsFullScreen && _shell.Appearance.LeaveRoomForHiddenTaskbar(window, lParam):
                // Agrandie, avec une barre des tâches qui se masque : la zone cliente s'arrête juste avant son bord, sans quoi la barre ne
                // se montre plus. Comme le cadre l'aurait fait, la fenêtre est redessinée en entier.
                handled = true;
                return RedrawWhole;
            case NonClientHitTest:
                // Les bords d'abord : un bouton de la barre de titre se déclare « contenu » et l'emporte sur le cadre, si bien que le
                // coin supérieur droit, sous « Fermer », ne redimensionnait plus la fenêtre.
                if (ResizeEdgeAt(lParam) is var edge and not 0)
                {
                    MaximizeButton.Tag = null;
                    handled = true;
                    return edge;
                }
                var over = IsOnMaximizeButton(lParam);
                MaximizeButton.Tag = over ? bool.TrueString : null;
                if (over)
                {
                    handled = true;
                    return OnMaximizeButton;
                }
                break;
            case NonClientLeftButtonDown when wParam == OnMaximizeButton:
                handled = true;
                break;
            case NonClientLeftButtonUp when wParam == OnMaximizeButton:
                handled = true;
                ToggleMaximized();
                break;
            case NonClientMouseLeave:
                MaximizeButton.Tag = null;
                break;
            case QueryEndSession:
                // Décidé ici, et non par la fenêtre cachée de WPF : l'écran de Windows montre le titre et l'icône de celle qui refuse.
                handled = true;
                return AnswerQueryEndSession(lParam) ? 1 : 0;
            case EndSessionMessage:
                // WPF ne le traite pas : c'est ici que se fait le dernier essai.
                EndSession(wParam != 0);
                handled = true;
                break;
            case NonClientLeftButtonDown or NonClientRightButtonDown when _shell.IsPaletteOpen && wParam == OnCaption:
                // Un clic dans la barre de titre, hors de ses boutons : la recherche se ferme, comme sur un clic ailleurs. Un bord tiré pour
                // redimensionner la fenêtre la garde ouverte : la liste suit le champ.
                _shell.ClosePalette();
                break;
            default:
                break;
        }
        return 0;
    }

    /// <summary>La fenêtre se redimensionne par son cadre : ni agrandie, ni en plein écran, ni de taille fixe.</summary>
    internal bool ResizesByItsFrame =>
        WindowState == WindowState.Normal && !_shell.IsFullScreen && ResizeMode is not (ResizeMode.NoResize or ResizeMode.CanMinimize);

    /// <summary>
    /// Ce qu'un contenu qui a sa propre fenêtre (le moteur web) doit laisser au cadre d'une fenêtre de taille <paramref name="window"/>,
    /// d'après sa place <paramref name="bounds"/> : posé sur un bord, il prendrait la souris au cadre, et la fenêtre ne se
    /// redimensionnerait plus par ce bord.
    /// </summary>
    internal static Thickness FrameInset(Rect bounds, Size window) => new(
        Math.Max(0, ResizeBorder - bounds.Left),
        Math.Max(0, ResizeBorder - bounds.Top),
        Math.Max(0, bounds.Right - (window.Width - ResizeBorder)),
        Math.Max(0, bounds.Bottom - (window.Height - ResizeBorder)));

    /// <summary>Le bord ou le coin de la fenêtre sous ce point de l'écran, tant qu'elle se redimensionne ; 0 ailleurs.</summary>
    private int ResizeEdgeAt(nint position)
    {
        if (!ResizesByItsFrame || PresentationSource.FromVisual(this) is null)
        {
            return 0;
        }
        var point = PointFromScreen(new Point(unchecked((short)(position & 0xFFFF)), unchecked((short)((position >> 16) & 0xFFFF))));
        return ResizeEdge(point, new Size(ActualWidth, ActualHeight));
    }

    /// <summary>
    /// Ce que Windows doit comprendre d'un point de la fenêtre de taille <paramref name="window"/> : un de ses quatre bords
    /// (HTLEFT 10, HTRIGHT 11, HTTOP 12, HTBOTTOM 15), un de ses coins (HTTOPLEFT 13, HTTOPRIGHT 14, HTBOTTOMLEFT 16,
    /// HTBOTTOMRIGHT 17), ou 0 quand le point n'est pas sur le cadre.
    /// </summary>
    internal static int ResizeEdge(Point point, Size window)
    {
        if (point.X < 0 || point.Y < 0 || point.X > window.Width || point.Y > window.Height)
        {
            return 0;
        }
        var left = point.X < ResizeBorder;
        var right = point.X >= window.Width - ResizeBorder;
        var top = point.Y < ResizeBorder;
        var bottom = point.Y >= window.Height - ResizeBorder;
        if (!left && !right && !top && !bottom)
        {
            return 0;
        }
        // Sur un bord, près d'un coin : la diagonale.
        var nearLeft = point.X < ResizeCorner;
        var nearRight = point.X >= window.Width - ResizeCorner;
        var nearTop = point.Y < ResizeCorner;
        var nearBottom = point.Y >= window.Height - ResizeCorner;
        return (nearTop, nearBottom, nearLeft, nearRight) switch
        {
            (true, _, true, _) => 13,
            (true, _, _, true) => 14,
            (_, true, true, _) => 16,
            (_, true, _, true) => 17,
            _ => left ? 10 : right ? 11 : top ? 12 : 15,
        };
    }

    private bool IsOnMaximizeButton(nint position)
    {
        if (!MaximizeButton.IsVisible)
        {
            return false;
        }
        var point = MaximizeButton.PointFromScreen(new Point(unchecked((short)(position & 0xFFFF)), unchecked((short)((position >> 16) & 0xFFFF))));
        return new Rect(0, 0, MaximizeButton.ActualWidth, MaximizeButton.ActualHeight).Contains(point);
    }

    private void ToggleMaximized()
    {
        if (WindowState == WindowState.Maximized)
        {
            SystemCommands.RestoreWindow(this);
        }
        else
        {
            SystemCommands.MaximizeWindow(this);
        }
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);

    private void OnMaximizeClick(object sender, RoutedEventArgs e) => ToggleMaximized();

    private void OnCloseClick(object sender, RoutedEventArgs e) => SystemCommands.CloseWindow(this);

    /// <summary>Met le focus sur l'entrée choisie du menu (sur les onglets en fenêtre étroite).</summary>
    internal void FocusNavigation()
    {
        var list = _shell.Layout == NavigationLayout.Tabs ? TabNavigation
            : _shell.SelectedSecondary is not null ? SecondaryNavigation : MainNavigation;
        if (list.ItemContainerGenerator.ContainerFromItem(list.SelectedItem) is ListBoxItem item)
        {
            item.Focus();
        }
        else
        {
            list.Focus();
        }
    }

    /// <summary>Le délai avant de refermer le menu montré au survol : le temps d'aller du bouton au menu.</summary>
    private static readonly TimeSpan PeekGrace = TimeSpan.FromMilliseconds(250);

    private System.Windows.Threading.DispatcherTimer? _peekTimer;

    /// <summary>Menu masqué, survoler son bouton le montre par-dessus la page.</summary>
    private void OnMenuButtonEnter(object sender, MouseEventArgs e)
    {
        if (_shell.IsMenuFolded && _shell.CanToggleMenu && !_shell.IsWelcome && !_shell.IsLeaving)
        {
            _peekTimer?.Stop();
            OpenPeek();
        }
    }

    /// <summary>La souris quitte le bouton ou le menu : il se referme si elle n'est plus sur aucun des deux.</summary>
    private void OnMenuPeekLeave(object sender, MouseEventArgs e)
    {
        if (!IsMenuPeekOpen)
        {
            return;
        }
        _peekTimer ??= new System.Windows.Threading.DispatcherTimer(PeekGrace, System.Windows.Threading.DispatcherPriority.Background, (_, _) => ClosePeekIfLeft(), Dispatcher);
        _peekTimer.Stop();
        _peekTimer.Start();
    }

    private void ClosePeekIfLeft()
    {
        _peekTimer?.Stop();
        if (!ExitFocusButton.IsMouseOver && !MenuPeekCard.IsMouseOver)
        {
            ClosePeek();
        }
    }

    /// <summary>Un clic sur le bouton rend le menu pour de bon : celui du survol n'a plus lieu d'être.</summary>
    private void OnMenuButtonClick(object sender, RoutedEventArgs e) => ClosePeek();

    private void ClosePeek()
    {
        _peekTimer?.Stop();
        if (_peekWindow is { IsVisible: true } peek)
        {
            peek.Hide();
        }
    }

    /// <summary>La largeur du menu montré au survol, celle de la barre latérale.</summary>
    private const double PeekWidth = 248;

    /// <summary>L'épaisseur du contour que Windows dessine autour d'une fenêtre, en pixels de l'écran.</summary>
    private const int WindowOutline = 1;

    private Window? _peekWindow;

    /// <summary>Le menu montré au survol est à l'écran.</summary>
    internal bool IsMenuPeekOpen => _peekWindow is { IsVisible: true };

    /// <summary>
    /// Pose le menu dans sa fenêtre, contre le bord gauche de la page et sur toute sa hauteur. La fenêtre ne prend pas le
    /// clavier en s'ouvrant : survoler un bouton ne doit pas interrompre une frappe.
    /// </summary>
    private void OpenPeek()
    {
        if (_shell.IsLeaving)
        {
            return;
        }
        if (_peekWindow is null)
        {
            MenuPeek.Child = null;
            _peekWindow = new Window
            {
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                ShowActivated = false,
                // Une fenêtre sans fond ni cadre : Windows n'en arrondit pas les angles et ne lui donne pas d'ombre, la carte seule se voit.
                AllowsTransparency = true,
                Background = null,
                Owner = this,
                Content = MenuPeekCard,
                DataContext = _shell,
                Title = ShellText.MainNavigation,
            };
            _peekWindow.Resources.MergedDictionaries.Add(Resources);
        }
        // En pixels de l'écran : le coin haut gauche de la page et son bas, ramenés dans ce qui se voit de la fenêtre. Windows
        // garde autour d'elle une bordure invisible pour la redimensionner, où le menu dépasserait de quelques pixels.
        var top = Workspace.PointToScreen(default);
        var bottom = Workspace.PointToScreen(new Point(0, Workspace.ActualHeight));
        var visible = _shell.Appearance.VisibleBounds(new WindowInteropHelper(this).Handle);
        if (!visible.IsEmpty)
        {
            // Un pixel en retrait : Windows dessine le contour de la fenêtre sur son dernier pixel, que le menu ne doit pas couvrir.
            top.X = Math.Max(top.X, visible.Left + WindowOutline);
            bottom.Y = Math.Min(bottom.Y, visible.Bottom - WindowOutline);
        }
        if (PresentationSource.FromVisual(this)?.CompositionTarget is { } target)
        {
            top = target.TransformFromDevice.Transform(top);
            bottom = target.TransformFromDevice.Transform(bottom);
        }
        _peekWindow.Left = top.X;
        _peekWindow.Top = top.Y;
        _peekWindow.Width = PeekWidth * _shell.Zoom;
        _peekWindow.Height = Math.Max(bottom.Y - top.Y, 1);
        // Il paraît en fondu (famille « Menu et volets ») ; déjà là, il ne recommence pas.
        if (!_peekWindow.IsVisible)
        {
            _peekWindow.Show();
            Transitions.Enter(MenuPeekCard, KyfRev.DesignSystem.DesignKeys.FastDuration, kind: KyfRev.DesignSystem.MotionKinds.Panels);
        }
    }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.Current))
        {
            // Une vue choisie dans le menu montré au survol le referme.
            ClosePeek();
            // Ce que la vue quittée avait ouvert (partage, action sur une fiche) se referme avec elle.
            _shell.Sharing?.Dismiss();
            _shell.SheetActions?.Dismiss();
        }
        if (e.PropertyName is nameof(ShellViewModel.IsMenuFolded) or nameof(ShellViewModel.IsFullScreen) or nameof(ShellViewModel.Layout))
        {
            ClosePeek();
        }
        if (e.PropertyName == nameof(ShellViewModel.IsFullScreen))
        {
            ApplyFullScreen(_shell.IsFullScreen);
            return;
        }
        if (e.PropertyName == nameof(ShellViewModel.SelectedResult) && _shell.SelectedResult is { } selected)
        {
            // Aux flèches, la ligne choisie reste à l'écran : la liste peut être plus haute que sa place.
            PaletteResults.ScrollIntoView(selected);
        }
        if (e.PropertyName == nameof(ShellViewModel.PaletteQuery) && _shell.IsPaletteOpen)
        {
            // Une lettre de plus : la carte garde la hauteur qu'elle avait avant que la liste ne change (voir KeepPaletteHeight).
            PaletteCard.MinHeight = string.IsNullOrEmpty(_shell.PaletteQuery) ? 0 : Math.Max(PaletteCard.MinHeight, PaletteCard.ActualHeight);
        }
        if (e.PropertyName != nameof(ShellViewModel.IsPaletteOpen))
        {
            return;
        }
        if (_shell.IsPaletteOpen)
        {
            _focusBeforePalette = Keyboard.FocusedElement;
            LayoutUpdated += OnLayoutUpdated;
            PaletteCard.MinHeight = 0;
            PaletteCard.SizeChanged += KeepPaletteHeight;
            // Invisible le temps d'être placée, la carte paraît ensuite en fondu (famille « Menus, fenêtres et avis »).
            var fades = Transitions.DurationOf(PaletteCard, KyfRev.DesignSystem.DesignKeys.NormalDuration, KyfRev.DesignSystem.MotionKinds.Surfaces) > TimeSpan.Zero;
            if (fades)
            {
                PaletteCard.Opacity = 0;
            }
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                PlacePalette();
                PaletteQuery.Focus();
                PaletteCard.Opacity = 1;
                if (fades)
                {
                    Transitions.Enter(PaletteCard, KyfRev.DesignSystem.DesignKeys.NormalDuration, kind: KyfRev.DesignSystem.MotionKinds.Surfaces);
                }
            });
            return;
        }
        PaletteCard.SizeChanged -= KeepPaletteHeight;
        PaletteCard.MinHeight = 0;
        LayoutUpdated -= OnLayoutUpdated;
        // L'élément d'avant n'est gardé que le temps de la recherche : retenu, il garderait en vie une vue fermée depuis
        // (l'éditeur d'une fiche, son texte, son historique), même après le verrouillage du coffre.
        var before = _focusBeforePalette;
        _focusBeforePalette = null;
        if (_paletteLeft)
        {
            return;
        }
        if (before is UIElement { IsVisible: true } previous)
        {
            previous.Focus();
        }
        else
        {
            FocusNavigation();
        }
    }

    private void ApplyFullScreen(bool fullScreen)
    {
        if (fullScreen)
        {
            _windowedState = WindowState;
            _windowedResize = ResizeMode;
            WindowStyle = WindowStyle.None;
            // Sans cadre épais : Windows ferait déborder la fenêtre agrandie de l'épaisseur de ce cadre, tout autour de l'écran.
            ResizeMode = ResizeMode.NoResize;
            // Repasser par l'état normal fait couvrir aussi la barre des tâches.
            WindowState = WindowState.Normal;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = _windowedResize;
            WindowState = _windowedState;
        }
        // La barre de titre partie, sa bande ne sert plus à déplacer la fenêtre : sans cela, elle prenait les clics des boutons du
        // haut de la page, venus à sa place.
        Caption(fullScreen ? 0 : TitleBar.Height);
        // Du plein écran à une fenêtre déjà agrandie, l'état ne change pas : le cadre se recalcule quand même.
        FitFrame();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, FitFrame);
    }

    /// <summary>La hauteur de la bande qui déplace la fenêtre.</summary>
    private void Caption(double height)
    {
        if (WindowChrome.GetWindowChrome(this) is { } chrome && chrome.CaptionHeight != height)
        {
            var changed = (WindowChrome)chrome.Clone();
            changed.CaptionHeight = height;
            WindowChrome.SetWindowChrome(this, changed);
        }
    }

    /// <summary>« Plus » : les autres vues, dans un menu ouvert au-dessus de l'onglet.</summary>
    private void OnMoreClick(object sender, RoutedEventArgs e)
    {
        MoreMenu.PlacementTarget = MoreButton;
        MoreMenu.Placement = PlacementMode.Top;
        MoreMenu.IsOpen = true;
    }

    private void OnOverflowClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is MenuItem { DataContext: NavigationItem item })
        {
            _shell.Navigate(item);
        }
    }

    /// <summary>
    /// Pendant la frappe, la carte de la recherche garde la plus grande hauteur qu'elle a prise : elle ne saute plus à chaque
    /// lettre (rangée 19). Le champ vidé, elle reprend la hauteur de ce qu'elle montre.
    /// </summary>
    private void KeepPaletteHeight(object sender, SizeChangedEventArgs e)
    {
        PaletteCard.MinHeight = string.IsNullOrEmpty(_shell.PaletteQuery) ? 0 : Math.Max(PaletteCard.MinHeight, e.NewSize.Height);
    }

    /// <summary>
    /// La liste se place sous le champ de la barre de titre, aussi large que lui (360 pixels au moins), sans sortir de la fenêtre.
    /// </summary>
    internal void PlacePalette()
    {
        if (!_shell.IsPaletteOpen || !SearchHost.IsVisible || !Palette.IsVisible)
        {
            return;
        }
        var left = SearchHost.TranslatePoint(default, Palette).X;
        var room = Math.Max(0, Palette.ActualWidth - (2 * PaletteEdge));
        var width = Math.Min(Math.Max(SearchHost.ActualWidth, PaletteMinWidth), room);
        left = Math.Clamp(left, PaletteEdge, Math.Max(PaletteEdge, Palette.ActualWidth - PaletteEdge - width));
        PaletteCard.Width = width;
        PaletteCard.Margin = new Thickness(left, 2, PaletteEdge, PaletteEdge);
        PaletteResults.MaxHeight = Math.Clamp(Palette.ActualHeight - PaletteAround, PaletteMinHeight, PaletteMaxHeight);
    }

    /// <summary>
    /// Le champ perd le focus pour autre chose que la liste : la recherche se ferme, comme un menu, et le focus reste où l'on a cliqué.
    /// Une fenêtre qui passe derrière une autre la garde ouverte.
    /// </summary>
    private void OnPaletteQueryLeft(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!_shell.IsPaletteOpen || !IsActive || e.NewFocus is not DependencyObject target || PaletteCard.IsAncestorOf(target))
        {
            return;
        }
        _focusBeforePalette = null;
        _paletteLeft = true;
        _shell.ClosePalette();
        _paletteLeft = false;
    }

    /// <summary>Après chaque mise en page, la liste rejoint le champ, qui a pu bouger sans changer de taille.</summary>
    private void OnLayoutUpdated(object? sender, EventArgs e) => PlacePalette();

    /// <summary>Un clic ailleurs que dans le champ ou la liste ferme la recherche, comme un menu.</summary>
    private void OnClickAnywhere(object sender, MouseButtonEventArgs e)
    {
        if (_shell.IsPaletteOpen && e.OriginalSource is DependencyObject source && VisualOf(source) is { } target && !SearchHost.IsAncestorOf(target) && !PaletteCard.IsAncestorOf(target))
        {
            _shell.ClosePalette();
        }
    }

    /// <summary>Ce qu'on a cliqué, ou, pour un morceau de texte (un <c>Run</c>), le bloc qui le contient : seul un élément visuel a des ancêtres visuels.</summary>
    private static DependencyObject? VisualOf(DependencyObject source)
    {
        var element = source;
        while (element is ContentElement)
        {
            element = LogicalTreeHelper.GetParent(element);
        }
        return element;
    }

    /// <summary>L'icône de l'application, dans l'image de son fichier .ico la plus proche de la taille à l'écran : nette à toutes les échelles.</summary>
    internal void ShowIcon()
    {
        if (BrandMark.FrameFor(AppIcon.Width * VisualTreeHelper.GetDpi(this).DpiScaleX) is { } frame)
        {
            AppIcon.Source = frame;
        }
    }

    private void OnPaletteClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && ItemsControl.ContainerFromElement(PaletteResults, e.OriginalSource as DependencyObject) is ListBoxItem)
        {
            _shell.RunSelected();
        }
    }

    /// <summary>La réponse à la capture rapide part vers la coquille.</summary>
    private void OnCaptureClosed(object sender, DialogClosedEventArgs e) => _ = _shell.AnswerCaptureCommand.ExecuteAsync(e.Choice == DialogChoice.Primary);

    private void OnUpdateClosed(object sender, DialogClosedEventArgs e) => _ = _shell.Updates?.AnswerAsync(e.Choice == DialogChoice.Primary);

    /// <summary>« Revenir » (le bouton plein, Entrée, Échap) ou « Fermer » (le bouton écarté) : la fermeture en décide.</summary>
    private void OnClosingAnswered(object sender, DialogClosedEventArgs e) => _shell.Leaving?.Answer(e.Choice);

    private void OnOccupiedClosed(object sender, DialogClosedEventArgs e) => _shell.Computers?.Answer(e.Choice);

    private void OnArrivalClosed(object sender, RoutedEventArgs e) => _shell.Computers?.CloseArrivalCommand.Execute(null);

    /// <summary>
    /// « Retirer » ou « Réessayer » efface, la fenêtre restant ouverte ; « Annuler » et Échap la ferment (rangée 61). Fermée
    /// pendant un effacement, avec le focus : « Retirer… » est éteint jusqu'à ce que l'effacement rende la main, et le reprend alors.
    /// </summary>
    private void OnLeftoverClosed(object sender, DialogClosedEventArgs e)
    {
        _retireRegainsFocus = e.Choice != DialogChoice.Primary && _shell.Leftovers is { IsWorking: true } && LeftoverDialog.IsKeyboardFocusWithin;
        _shell.Leftovers?.Answer(e.Choice);
    }

    private void OnLeftoverRemovedClosed(object sender, RoutedEventArgs e) => _shell.Leftovers?.CloseRemovedCommand.Execute(null);

    private void OnLeftoverChangedClosed(object sender, RoutedEventArgs e) => _shell.Leftovers?.CloseChangedCommand.Execute(null);

    private void OnNoticeClosed(object sender, RoutedEventArgs e) => _shell.CloseNoticeCommand.Execute(null);

    /// <summary>La note se tape dès que la fenêtre de capture paraît.</summary>
    private void OnCaptureBoxShown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () => CaptureBox.Focus());
        }
    }
}
