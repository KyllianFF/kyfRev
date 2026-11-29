using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Reading;

/// <remarks>
/// La liste des champs cachés à l'étroit (rangée 34E) : sous 600 px, elle ne s'ouvre plus sous le plan, où elle poussait le
/// texte et sortait de l'écran, mais monte du bas de la page, en tiroir, juste au-dessus de la barre de révision ; le plan
/// reste en vue au-dessus. Ses lignes y défilent, « Tout dévoiler » rejoint son titre, et Échap la referme. La page qui montre
/// la fiche donne la place du tiroir (<see cref="DrawerHost"/>) ; un seul schéma à la fois l'occupe. Au large, la liste reste
/// sous le plan, comme avant.
/// </remarks>
internal sealed partial class NetworkView
{
    /// <summary>La largeur de la page sous laquelle la liste des champs monte en tiroir.</summary>
    internal const double DrawerBelow = 600;

    /// <summary>La plus petite hauteur des lignes du tiroir, quand la page est basse.</summary>
    private const double DrawerRowsMinHeight = 96;

    /// <summary>La part de la hauteur de la page que prennent les lignes du tiroir, au plus : le plan reste en vue au-dessus.</summary>
    private const double DrawerRowsShare = 0.25;

    private readonly Grid _drawer = new() { VerticalAlignment = VerticalAlignment.Bottom };
    private readonly DockPanel _drawerPanel = new() { LastChildFill = true };
    private readonly StackPanel _listBody = new();
    private readonly Decorator _rowsHolder = new();
    private readonly ScrollViewer _rowsScroller = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
    private readonly Button _drawerRevealAll = new() { Content = NetworkText.RevealAll, Visibility = Visibility.Collapsed };
    private readonly TextBlock _keys = new() { Text = NetworkText.FieldsKeys, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private Decorator? _drawerHost;
    private bool _inDrawer;
    private bool _drawerBuilt;

    /// <summary>
    /// La place du tiroir, en bas de la page qui montre la fiche, sur toute sa largeur ; rien : la liste reste toujours sous le
    /// plan (un aperçu, l'impression).
    /// </summary>
    internal Decorator? DrawerHost
    {
        get => _drawerHost;
        set
        {
            if (ReferenceEquals(_drawerHost, value))
            {
                return;
            }
            FollowDrawer(false);
            _drawerHost = value;
            FollowDrawer(IsLoaded);
        }
    }

    /// <summary>La liste est ouverte en tiroir.</summary>
    internal bool ShowsDrawer => _drawerHost is { } host && ReferenceEquals(host.Child, _drawer) && Transitions.GetShown(_drawer) == true;

    /// <summary>Le tiroir de la liste, pour les essais.</summary>
    internal FrameworkElement Drawer => _drawer;

    /// <summary>La vue entre ou sort de l'écran : elle suit la largeur de la page, ou lui rend la place du tiroir.</summary>
    private void FollowDrawer(bool loaded)
    {
        if (_drawerHost is not { } host)
        {
            return;
        }
        host.SizeChanged -= OnDrawerHostResized;
        if (loaded)
        {
            host.SizeChanged += OnDrawerHostResized;
            PlaceList();
        }
        else
        {
            ReleaseDrawer();
        }
    }

    private void OnDrawerHostResized(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged || ShowsDrawer)
        {
            PlaceList();
        }
    }

    /// <summary>Le corps de la liste, son titre, ses lignes et ses boutons : sous le plan, ou dans le tiroir.</summary>
    private void BuildListBody(UIElement top, UIElement foot)
    {
        _keys.SetResourceReference(StyleProperty, "Kyf.Text.Caption");
        _rowsHolder.Child = _rows;
        _listBody.Children.Add(top);
        _listBody.Children.Add(_rowsHolder);
        _listBody.Children.Add(foot);
        _list.Child = _listBody;
        _drawerRevealAll.Click += (_, _) => RevealEvery?.Invoke();
    }

    /// <summary>Le tiroir : une poignée, la liste, sur le fond des volets, posé au-dessus de la page avec son ombre.</summary>
    private void BuildDrawer()
    {
        if (_drawerBuilt)
        {
            return;
        }
        _drawerBuilt = true;
        var grip = new Border { Width = 36, Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) };
        grip.SetResourceReference(Border.BackgroundProperty, DividerBrush);
        DockPanel.SetDock(grip, Dock.Top);
        _drawerPanel.Children.Add(grip);
        // L'ombre sous un bord à part : posée sur le bord qui porte le texte, elle le rendrait flou.
        var shadow = new Border { CornerRadius = new CornerRadius(16, 16, 0, 0) };
        shadow.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Surface");
        shadow.SetResourceReference(EffectProperty, "Kyf.Elevation.Dialog");
        var frame = new Border { CornerRadius = new CornerRadius(16, 16, 0, 0), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 8, 0, 0), Child = _drawerPanel };
        frame.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Surface");
        frame.SetResourceReference(Border.BorderBrushProperty, DividerBrush);
        _drawer.Children.Add(shadow);
        _drawer.Children.Add(frame);
        _drawer.Tag = this;
        AutomationProperties.SetName(_drawer, NetworkText.FieldsTitle);
        Transitions.SetShownFrom(_drawer, Dock.Bottom);
        // Échap referme le tiroir et rend la main au bouton « Liste » ; dans le champ de la réponse, il ne ferme que le champ.
        _drawer.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None && e.OriginalSource is not TextBox)
            {
                e.Handled = true;
                ShowList(false);
                _listButton.Focus();
            }
        };
    }

    /// <summary>
    /// La liste à sa place : fermée, nulle part ; ouverte, sous le plan au large, dans le tiroir à l'étroit, la page étant à
    /// l'écran. Ce qu'elle montre ne change pas d'une place à l'autre.
    /// </summary>
    private void PlaceList()
    {
        if (!_reviewBuilt)
        {
            return;
        }
        var open = HiddenKinds.Count > 0 && ShowsPicture && _listButton.IsChecked == true;
        var narrow = IsLoaded && HiddenKinds.Count > 0 && ShowsPicture && _drawerHost is { ActualWidth: > 0 and < DrawerBelow };
        if (!narrow)
        {
            ReleaseDrawer();
            Dress(drawer: false);
            _list.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            return;
        }
        _list.Visibility = Visibility.Collapsed;
        if (open)
        {
            EnterDrawer(_drawerHost!);
        }
        else if (ReferenceEquals(_drawerHost!.Child, _drawer))
        {
            Transitions.SetShown(_drawer, false);
            _picture.ClearValue(MarginProperty);
        }
    }

    /// <summary>Le tiroir prend la place en bas de la page ; celui d'un autre schéma de la fiche se referme.</summary>
    private void EnterDrawer(Decorator host)
    {
        BuildDrawer();
        Dress(drawer: true);
        _rowsScroller.MaxHeight = Math.Max(DrawerRowsMinHeight, ((host.Parent as FrameworkElement)?.ActualHeight ?? 0) * DrawerRowsShare);
        var opening = !ShowsDrawer;
        if (!ReferenceEquals(host.Child, _drawer))
        {
            if (host.Child is FrameworkElement { Tag: NetworkView other })
            {
                other.ShowList(false);
                other.ReleaseDrawer();
            }
            host.Child = _drawer;
        }
        Transitions.SetShown(_drawer, true);
        if (opening)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, KeepAboveDrawer);
        }
    }

    /// <summary>
    /// Le tiroir ouvert couvre le bas de la page : la fiche défile pour que le plan soit au-dessus de lui, s'il y tient (sinon,
    /// son haut reste en vue).
    /// </summary>
    private void KeepAboveDrawer()
    {
        if (ShowsDrawer && IsLoaded)
        {
            // Sous le plan, la place du tiroir : la fiche peut défiler assez loin pour que le plan passe au-dessus, même à sa fin.
            // Cette place est sous le tiroir : elle ne se voit pas.
            _picture.Margin = new Thickness(0, 0, 0, _drawer.ActualHeight);
            UpdateLayout();
            BringIntoView(new Rect(0, 0, ActualWidth, ActualHeight));
        }
    }

    /// <summary>La place du tiroir est rendue : la vue n'y est plus, ou la page est assez large.</summary>
    private void ReleaseDrawer()
    {
        if (_drawerHost is { } host && ReferenceEquals(host.Child, _drawer))
        {
            host.Child = null;
        }
        if (_drawerBuilt)
        {
            Transitions.SetShown(_drawer, false);
        }
        _picture.ClearValue(MarginProperty);
    }

    /// <summary>
    /// Le corps de la liste passe d'une place à l'autre : dans le tiroir, ses lignes défilent, « Tout dévoiler » est à côté de
    /// son titre, et l'aide du clavier laisse la place aux lignes.
    /// </summary>
    private void Dress(bool drawer)
    {
        if (_inDrawer == drawer)
        {
            return;
        }
        _inDrawer = drawer;
        _rowsHolder.Child = null;
        _rowsScroller.Content = null;
        if (drawer)
        {
            _list.Child = null;
            _rowsScroller.Content = _rows;
            _rowsHolder.Child = _rowsScroller;
            _drawerPanel.Children.Add(_listBody);
        }
        else
        {
            _drawerPanel.Children.Remove(_listBody);
            _rowsHolder.Child = _rows;
            _list.Child = _listBody;
        }
        _drawerRevealAll.Visibility = drawer ? Visibility.Visible : Visibility.Collapsed;
        _keys.Visibility = drawer ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>
    /// Le bouton « Liste » ouvre le tiroir : la main, s'il l'avait encore, va à la ligne du champ choisi, sinon à la première.
    /// Une réponse qu'on a commencé à taper entre-temps garde la sienne.
    /// </summary>
    private void FocusDrawer()
    {
        if (!ShowsDrawer)
        {
            return;
        }
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (!_listButton.IsKeyboardFocused)
            {
                return;
            }
            var rows = Rows;
            (rows.FirstOrDefault(row => (string)row.Tag == _current) ?? (rows.Count > 0 ? rows[0] : null))?.Focus();
        });
    }
}
