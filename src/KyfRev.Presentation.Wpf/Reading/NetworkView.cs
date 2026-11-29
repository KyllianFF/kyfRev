using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using KyfRev.Presentation.Wpf.Editing;
using KyfRev.Presentation.Wpf.Schemas;

namespace KyfRev.Presentation.Wpf.Reading;

/// <summary>
/// Un bloc <c>```reseau</c> d'une fiche : le dessin du schéma qu'il cite, et un double clic ouvre son éditeur. Sans le module, le bloc reste
/// intact dans la fiche et la vue le dit : le schéma n'est pas perdu.
/// </summary>
internal sealed partial class NetworkView : Border
{
    /// <summary>Le contenu du bloc.</summary>
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source), typeof(string), typeof(NetworkView), new PropertyMetadata(null, (sender, _) =>
        {
            var view = (NetworkView)sender;
            view._shownPage = null;
            view.Redraw();
        }));

    /// <summary>Les pages montrées en boutons, au plus ; les autres passent sous « … ».</summary>
    private const int ShownPages = 3;

    private readonly Image _image = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
    private readonly TextBlock _notice = new() { TextWrapping = TextWrapping.Wrap };
    private readonly StackPanel _pageButtons = new() { Orientation = Orientation.Horizontal };
    private readonly Border _pages;
    private readonly Grid _picture = new();
    private IReadOnlyList<SchemaPage> _schemaPages = [];
    private string? _shownPage;
    private int _request;

    public NetworkView()
    {
        _notice.SetResourceReference(TextBlock.ForegroundProperty, "Kyf.Brush.TextSecondary");
        // Un schéma à plusieurs pages (30A) : un sélecteur discret, en haut à droite, juste au-dessus du dessin : posé
        // dessus, il en cachait le coin (un équipement tout à droite y disparaissait).
        _pages = new Border
        {
            Child = _pageButtons,
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(2),
            Margin = new Thickness(0, 0, 0, 6),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Visibility = Visibility.Collapsed,
        };
        _pages.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Surface");
        _pages.SetResourceReference(Border.BorderBrushProperty, "Kyf.Brush.Divider");
        AutomationProperties.SetName(_pages, SchemaText.PagesName);
        // En révision (34A) : au-dessus, d'où vient le schéma et ce qui est caché ; sur le dessin, les champs ; dessous, leur liste.
        _picture.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _picture.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _picture.RowDefinitions.Add(new RowDefinition());
        _picture.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(_pages, 1);
        _stage.Children.Add(_image);
        _stage.Children.Add(_overlay);
        Grid.SetRow(_stage, 2);
        _picture.Children.Add(_stage);
        _picture.Children.Add(_pages);
        _stage.SizeChanged += (_, _) => PlaceSpots();
        // Les touches valent sur tout le schéma : Ctrl+Entrée dévoile tout, où que soit la main.
        PreviewKeyDown += OnReviewKey;
        Child = _notice;
        Loaded += (_, _) => Redraw();
        // À l'étroit, la liste des champs monte en tiroir en bas de la page (34E) : la vue suit la largeur de la page tant
        // qu'elle est à l'écran, et rend la place du tiroir en partant.
        Loaded += (_, _) => FollowDrawer(true);
        Unloaded += (_, _) => FollowDrawer(false);
        // Un aperçu qu'on ne touche pas (l'impression) n'a pas de sélecteur : il montre la page choisie.
        IsHitTestVisibleChanged += (_, _) => ShowPages();
        // Au clavier, comme les onglets de l'éditeur : les flèches, Début et Fin passent d'une page à l'autre.
        _pages.PreviewKeyDown += (_, e) => e.Handled = StepPage(e.Key);
    }

    /// <summary>
    /// Une touche du sélecteur : flèche à droite ou à gauche, la page voisine (après la dernière, la première) ; Début, Fin :
    /// la première, la dernière. La page montrée garde la main. Rend vrai si la touche a servi.
    /// </summary>
    internal bool StepPage(Key key)
    {
        if (_schemaPages.Count < 2)
        {
            return false;
        }
        var rank = Math.Max(0, _schemaPages.ToList().FindIndex(page => page.Id == _shownPage));
        int? wanted = key switch
        {
            Key.Right => (rank + 1) % _schemaPages.Count,
            Key.Left => (rank + _schemaPages.Count - 1) % _schemaPages.Count,
            Key.Home => 0,
            Key.End => _schemaPages.Count - 1,
            _ => null,
        };
        if (wanted is not { } next)
        {
            return false;
        }
        ChoosePage(_schemaPages[next].Id);
        _ = FocusShownPageAsync();
        return true;
    }

    /// <summary>Le dessin refait, le bouton de la page montrée prend la main.</summary>
    private async Task FocusShownPageAsync()
    {
        await Drawing.ConfigureAwait(true);
        _pageButtons.Children.OfType<ToggleButton>().FirstOrDefault(button => button.IsChecked == true)?.Focus();
    }

    /// <summary>Les pages du schéma, s'il en a plusieurs.</summary>
    internal IReadOnlyList<SchemaPage> Pages => _schemaPages;

    /// <summary>La page dessinée ; rien pour un schéma d'une page.</summary>
    internal string? ShownPage => _shownPage;

    /// <summary>Le sélecteur des pages est montré.</summary>
    internal bool ShowsPageChoice => ShowsPicture && _pages.Visibility == Visibility.Visible;

    /// <summary>Montre une autre page du schéma ; elle reste choisie pour ce schéma (et s'imprime) le temps de la session.</summary>
    internal void ChoosePage(string page)
    {
        if (page == _shownPage || _schemaPages.All(known => known.Id != page))
        {
            return;
        }
        if (NetworkBlock.ReferenceOf(Source) is { } id && TryFindResource(NetworkBlock.ResourceKey) is INetworkSchemas schemas)
        {
            schemas.ChoosePage(id, page);
        }
        _shownPage = page;
        Redraw();
    }

    /// <inheritdoc cref="SourceProperty"/>
    public string? Source
    {
        get => (string?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>Le dessin est affiché.</summary>
    internal bool ShowsPicture => Child == _picture;

    /// <summary>Ce qui s'affiche à la place du dessin.</summary>
    internal string Notice => _notice.Text;

    /// <summary>Le dessin s'obtient une fois tout en place, et se refait à chaque retour sur la vue : le schéma a pu changer.</summary>
    internal Task Drawing { get; private set; } = Task.CompletedTask;

    /// <summary>Un double clic ouvre l'éditeur du schéma cité.</summary>
    internal void OpenEditor()
    {
        if (NetworkBlock.ReferenceOf(Source) is { } id && TryFindResource(NetworkBlock.ResourceKey) is INetworkSchemas { IsActive: true } schemas)
        {
            schemas.Open(id);
        }
    }

    /// <inheritdoc/>
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        ArgumentNullException.ThrowIfNull(e);
        if (e.ClickCount == 2)
        {
            OpenEditor();
            e.Handled = true;
        }
    }

    private void Redraw()
    {
        if (IsLoaded)
        {
            Drawing = DrawAsync();
        }
    }

    private void Show(string notice)
    {
        _notice.Text = notice;
        AutomationProperties.SetName(this, notice);
        Child = _notice;
        TakeFields([]);
    }

    private async Task DrawAsync()
    {
        var request = ++_request;
        if (TryFindResource(NetworkBlock.ResourceKey) is not INetworkSchemas { IsActive: true } schemas)
        {
            Show(SchemaText.ModuleOff);
            return;
        }
        if (string.IsNullOrWhiteSpace(Source))
        {
            Show(SchemaText.EmptyBlock);
            return;
        }
        // En révision, la fiche demande de le refaire de mémoire (34C) : un bandeau à sa place, tant qu'on ne demande pas à le voir.
        if (AsksFromMemory)
        {
            ShowMemoryBand();
            return;
        }
        var text = await NetworkBlock.TextOfAsync(schemas, Source).ConfigureAwait(true);
        if (request != _request)
        {
            return;
        }
        if (text is null || TryFindResource(MermaidEngine.ResourceKey) is not IMermaidEngine engine)
        {
            Show(SchemaText.Unavailable);
            return;
        }
        _schemaPages = NetworkPages.Of(text);
        var reference = NetworkBlock.ReferenceOf(Source);
        var wanted = _shownPage ?? (reference is null ? null : schemas.ChosenPage(reference));
        _shownPage = _schemaPages.Count == 0 ? null : _schemaPages.FirstOrDefault(page => page.Id == wanted)?.Id ?? _schemaPages[0].Id;
        _title = TitleOf(text);
        // En révision, ce que la fiche cache (34A) se dessine en barres, sauf ce qui est déjà dévoilé.
        var kinds = HiddenKinds;
        var drawn = NetworkFields.Masked(NetworkPages.Showing(text, _shownPage), kinds, _revealed);
        var picture = await engine.DrawNetworkAsync(drawn, kinds.Count > 0 ? MaskColors() : SchemaIsland.ThemeOf(this)).ConfigureAwait(true);
        if (request != _request)
        {
            return;
        }
        if (picture is null)
        {
            Show(SchemaText.Unavailable);
            return;
        }
        using var stream = new MemoryStream(picture.Png.ToArray());
        _image.Source = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        _image.MaxWidth = picture.Width;
        var editable = NetworkBlock.ReferenceOf(Source) is not null;
        Cursor = editable ? Cursors.Hand : null;
        ToolTip = editable ? SchemaText.EditHint : SchemaText.InlineHint;
        AutomationProperties.SetName(this, SchemaText.PictureName);
        Child = _picture;
        ShowPages();
        TakeFields(kinds.Count > 0 ? NetworkFields.Read(picture.Image) : []);
    }

    /// <summary>
    /// Le sélecteur des pages : trois au plus en boutons (la page montrée toujours parmi eux), les autres sous « … ». Il ne se
    /// montre que pour un schéma à plusieurs pages, sur un aperçu qu'on peut toucher.
    /// </summary>
    private void ShowPages()
    {
        _pageButtons.Children.Clear();
        if (_schemaPages.Count < 2 || !IsHitTestVisible || !ShowsPicture)
        {
            _pages.Visibility = Visibility.Collapsed;
            return;
        }
        var shown = _schemaPages.Take(ShownPages).ToList();
        if (_schemaPages.FirstOrDefault(page => page.Id == _shownPage) is { } current && !shown.Contains(current))
        {
            shown[^1] = current;
        }
        foreach (var page in shown)
        {
            _pageButtons.Children.Add(PageButton(page));
        }
        if (_schemaPages.Count > shown.Count)
        {
            _pageButtons.Children.Add(OthersButton());
        }
        _pages.Visibility = Visibility.Visible;
    }

    private ToggleButton PageButton(SchemaPage page)
    {
        var button = new ToggleButton { Content = page.Name, IsChecked = page.Id == _shownPage, ToolTip = SchemaText.PageNamed(page.Name) };
        Discreet(button);
        AutomationProperties.SetName(button, SchemaText.PageNamed(page.Name));
        button.Click += (_, _) =>
        {
            button.IsChecked = true;
            ChoosePage(page.Id);
        };
        return button;
    }

    private Button OthersButton()
    {
        var button = new Button { Content = "…", ToolTip = SchemaText.OtherPages };
        Discreet(button);
        AutomationProperties.SetName(button, SchemaText.OtherPages);
        button.Click += (_, _) =>
        {
            var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Bottom };
            foreach (var page in _schemaPages)
            {
                var item = new MenuItem { Header = page.Name, IsCheckable = true, IsChecked = page.Id == _shownPage };
                item.Click += (_, _) => ChoosePage(page.Id);
                menu.Items.Add(item);
            }
            button.ContextMenu = menu;
            menu.IsOpen = true;
        };
        return button;
    }

    /// <summary>Petit, comme un onglet : le sélecteur ne doit pas prendre le pas sur le dessin.</summary>
    private static void Discreet(ButtonBase button)
    {
        button.SetResourceReference(StyleProperty, button is ToggleButton ? "Kyf.Button.Tab" : "Kyf.Button.Subtle");
        button.SetResourceReference(Control.FontSizeProperty, "Kyf.FontSize.Caption");
        button.MinHeight = 26;
        button.MinWidth = 0;
        button.Padding = new Thickness(8, 0, 8, 0);
    }
}
