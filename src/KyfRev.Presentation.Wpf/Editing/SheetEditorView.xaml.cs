using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Shell;
using Microsoft.Win32;

namespace KyfRev.Presentation.Wpf.Editing;

/// <summary>
/// Le corps de l'écriture : le texte qui se modifie à sa place ou, sur demande, le code et son rendu. Quitter la
/// vue, ou fermer la fenêtre, enregistre ce qui ne l'est pas encore.
/// </summary>
internal sealed partial class SheetEditorView : UserControl
{
    private SheetEditorViewModel? _page;
    private Window? _window;
    private ShellViewModel? _shell;
    private bool _pageCovered;

    public SheetEditorView()
    {
        InitializeComponent();
        EditorRibbon.FillExerciseTypes(DrawerExerciseTypes, "DrawerExerciseType");
        // Dans le tiroir, les segments se partagent la largeur : peu de marge, pour que « Sous-réseaux » tienne à 470 px.
        foreach (var choice in DrawerExerciseTypes.Children.OfType<RadioButton>())
        {
            choice.Padding = new Thickness(2, 0, 2, 0);
            choice.Margin = new Thickness(0, 0, 1, 0);
        }
        ExerciseDrawer.IsVisibleChanged += OnExerciseDrawerShown;
        SetResourceReference(PaperProperty, Reading.SheetPaper.ResourceKey);
        Source.KeyFilter = (key, modifiers) => _page?.TakeKey(key, modifiers) == true;
        Source.ImagePasted += content => _ = _page?.InsertImageAsync("image.png", content);
        Source.ImageFilesDropped += (paths, position) => _ = _page?.InsertImageFilesAsync(paths, position);
        Source.TextArea.LostKeyboardFocus += (_, _) => _ = _page?.SaveAsync();
        Source.ClipboardBusy += (_, _) => _page?.Report(EditingText.ClipboardBusy);
        SizeChanged += (_, e) =>
        {
            if (_page is { } page)
            {
                page.EditorWidth = e.NewSize.Width;
            }
        };
        DataContextChanged += OnDataContextChanged;
        Loaded += (_, _) =>
        {
            _window = Window.GetWindow(this);
            _window?.Closing += OnWindowClosing;
            _shell = _window?.DataContext as ShellViewModel;
            _shell?.PropertyChanged += OnShellChanged;
            if (_page is { IsVisualShown: true } page && Visual is null)
            {
                page.Attach(Source, () => CreateVisual(page));
                TellTextShownWithoutEngine(page);
            }
            UpdateCover();
            UpdateZoom();
        };
        Unloaded += (_, _) =>
        {
            _window?.Closing -= OnWindowClosing;
            _window = null;
            _shell?.PropertyChanged -= OnShellChanged;
            _shell = null;
            _ = LeaveAsync();
        };
    }

    /// <summary>Demande les images à insérer ; à défaut, le dialogue de Windows.</summary>
    internal Func<IReadOnlyList<string>>? PickImages { get; set; }

    /// <summary>Un dialogue ou un volet de la page recouvre le texte.</summary>
    internal bool PageCovered
    {
        get => _pageCovered;
        set
        {
            _pageCovered = value;
            UpdateCover();
        }
    }

    /// <summary>Un clic sur le texte recouvert par un volet.</summary>
    internal Action? CoveredTextClicked { get; set; }

    /// <summary>Le texte mis en forme, s'il a été ouvert.</summary>
    internal VisualEditor? Visual => VisualHost.Content as VisualEditor;

    /// <summary>Demande des images et les insère.</summary>
    internal void ChooseImages()
    {
        var paths = (PickImages ?? AskImages)();
        if (paths.Count > 0)
        {
            _ = _page?.InsertImageFilesAsync(paths);
        }
    }

    private static List<string> AskImages()
    {
        var dialog = new OpenFileDialog { Title = EditingText.ChooseImages, Filter = EditingText.ImageFilter, Multiselect = true };
        return dialog.ShowDialog() == true ? [.. dialog.FileNames] : [];
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        var saving = Task.CompletedTask;
        if (_page is { } previous)
        {
            previous.PropertyChanged -= OnPageChanged;
            previous.ImageDialogAsked -= OnImageDialogAsked;
            // Sa dernière frappe s'enregistre ; il quitte le champ du code avant que la fiche suivante ne l'occupe.
            saving = previous.SaveAsync();
            previous.Release();
        }
        _page = e.NewValue as SheetEditorViewModel;
        // L'éditeur de la fiche d'avant s'en va, une fois sa dernière frappe enregistrée ; une réserve préparée d'avance
        // attend la sienne.
        if (!_spareWaits && Visual is { } leaving)
        {
            VisualHost.Content = null;
            _ = DisposeAfterAsync(saving, leaving);
        }
        if (_page is { } page)
        {
            page.EditorWidth = ActualWidth > 0 ? ActualWidth : double.PositiveInfinity;
            page.PropertyChanged += OnPageChanged;
            page.ImageDialogAsked += OnImageDialogAsked;
            Source.Spelling = page.Spelling;
            page.Attach(Source, () => CreateVisual(page));
            TellTextShownWithoutEngine(page);
            _ = page.RefreshPreviewAsync();
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () => page.Surface?.Focus());
        }
    }

    /// <summary>Le moteur d'une fiche quittée se ferme une fois son dernier texte demandé et enregistré.</summary>
    private static async Task DisposeAfterAsync(Task saving, VisualEditor leaving)
    {
        try
        {
            await saving.ConfigureAwait(true);
        }
        finally
        {
            leaving.Dispose();
        }
    }

    /// <summary>La vue quitte la fenêtre : la dernière frappe s'enregistre, puis le moteur se ferme.</summary>
    private async Task LeaveAsync()
    {
        if (_page is { } page)
        {
            await page.SaveAsync().ConfigureAwait(true);
        }
        if (!IsLoaded)
        {
            _spareWaits = false;
            _spareLife.Stop();
            Visual?.Dispose();
            VisualHost.Content = null;
        }
    }

    /// <summary>
    /// « Masquer des zones… » sur une image, en écriture : la page ouvre la fenêtre avec l'image lue dans le coffre, et le
    /// titre qu'elle rend s'écrit dans le texte mis en forme, qui s'enregistre comme toute autre frappe.
    /// </summary>
    internal Action<System.Windows.Media.ImageSource?, ImageMasksQuestion, Action<string?>>? MaskImage { get; set; }

    /// <summary>Ctrl+molette dans le texte mis en forme : la page change le zoom de la fiche d'un cran.</summary>
    internal Action<int>? ZoomAsked { get; set; }

    /// <summary>
    /// La largeur que le texte mis en forme d'une feuille sans fin ne dépasse pas : la vue prend toute la place, sa barre de
    /// défilement au bord de la fenêtre, et le texte reste une colonne centrée. Infinie par défaut.
    /// </summary>
    public static readonly DependencyProperty TextMaxWidthProperty = DependencyProperty.Register(
        nameof(TextMaxWidth), typeof(double), typeof(SheetEditorView), new PropertyMetadata(double.PositiveInfinity, (view, _) => ((SheetEditorView)view).UpdateZoom()));

    /// <inheritdoc cref="TextMaxWidthProperty"/>
    public double TextMaxWidth
    {
        get => (double)GetValue(TextMaxWidthProperty);
        set => SetValue(TextMaxWidthProperty, value);
    }

    /// <summary>
    /// La largeur que peut prendre, sur une feuille sans fin et sans papier, ce qui est plus large que la colonne de texte :
    /// un tableau, une image seule sur sa ligne, un dessin. Il déborde de chaque côté, centré sur le texte, comme en lecture.
    /// Infinie par défaut : rien ne déborde.
    /// </summary>
    public static readonly DependencyProperty WideMaxWidthProperty = DependencyProperty.Register(
        nameof(WideMaxWidth), typeof(double), typeof(SheetEditorView), new PropertyMetadata(double.PositiveInfinity, (view, _) => ((SheetEditorView)view).UpdateZoom()));

    /// <inheritdoc cref="WideMaxWidthProperty"/>
    public double WideMaxWidth
    {
        get => (double)GetValue(WideMaxWidthProperty);
        set => SetValue(WideMaxWidthProperty, value);
    }

    /// <summary>Le zoom de la fiche (1 : taille normale) : le texte mis en forme et le code Markdown le suivent, en plus de la taille de l'interface.</summary>
    public static readonly DependencyProperty SheetZoomProperty = DependencyProperty.Register(
        nameof(SheetZoom), typeof(double), typeof(SheetEditorView), new PropertyMetadata(1d, (view, _) => ((SheetEditorView)view).UpdateZoom()));

    /// <summary>Le zoom de la fiche.</summary>
    public double SheetZoom
    {
        get => (double)GetValue(SheetZoomProperty);
        set => SetValue(SheetZoomProperty, value);
    }

    /// <summary>La mise en page de la fiche : le texte mis en forme prend sa feuille, et dit combien de pages il fait.</summary>
    public static readonly DependencyProperty PageSetupProperty = DependencyProperty.Register(
        nameof(PageSetup), typeof(Pages.PageSetupViewModel), typeof(SheetEditorView), new PropertyMetadata(null, (view, e) => ((SheetEditorView)view).OnPageSetupChanged(e.OldValue as Pages.PageSetupViewModel, e.NewValue as Pages.PageSetupViewModel)));

    /// <inheritdoc cref="PageSetupProperty"/>
    public Pages.PageSetupViewModel? PageSetup
    {
        get => (Pages.PageSetupViewModel?)GetValue(PageSetupProperty);
        set => SetValue(PageSetupProperty, value);
    }

    /// <summary>Le nombre de pages du texte mis en forme ; zéro sans feuille, ou tant qu'il n'est pas connu.</summary>
    internal int VisualPages { get; private set; }

    /// <summary>La page où l'on est dans le texte mis en forme (rangée 36B) ; zéro sans feuille.</summary>
    internal int VisualCurrentPage { get; private set; }

    /// <summary>Le nombre de pages du texte mis en forme, ou la page où l'on est, a changé.</summary>
    internal event EventHandler? VisualPagesChanged;

    /// <summary>« Aller à la page » dans le texte mis en forme.</summary>
    internal void GoToVisualPage(int page) => Visual?.GoToPage(page);

    /// <summary>
    /// Le texte à écrire est à l'écran : le moteur s'est montré avec lui, ou l'écriture se fait en Markdown, sans moteur.
    /// La fiche lue, gardée à l'écran jusque-là, peut lui laisser la place.
    /// </summary>
    internal event EventHandler? TextShown;

    /// <summary>Le texte de l'éditeur est chargé, pas encore à l'écran.</summary>
    internal event EventHandler? TextReady;

    // La page retient l'éditeur : celui qui arrive le sera aussi.
    private bool _holdsText;

    /// <summary>Retient l'éditeur caché, le temps que ce qui tient sa place finisse son mouvement.</summary>
    internal void HoldText()
    {
        _holdsText = true;
        Visual?.HoldBack();
    }

    /// <summary>Laisse l'éditeur se montrer dès que son texte est là.</summary>
    internal void ReleaseText()
    {
        _holdsText = false;
        Visual?.Release();
    }

    // La page mettra l'éditeur à la place de la lecture : celui qui arrive l'attendra aussi.
    private bool _awaitsAnchor;

    /// <summary>L'éditeur attendra, son texte chargé, d'être mis à la place de la lecture (<see cref="GoToAnchor"/>).</summary>
    internal void AwaitAnchor()
    {
        _awaitsAnchor = true;
        Visual?.AwaitAnchor();
    }

    /// <summary>Met le bloc de l'ancre à son haut, en pixels de la page ; sans ancre, l'éditeur se montre sans l'attendre.</summary>
    internal void GoToAnchor(Reading.SheetAnchor? anchor)
    {
        _awaitsAnchor = false;
        Visual?.GoToAnchor(anchor);
    }

    /// <summary>La page a mis le bloc de l'ancre à sa place : le haut où il est arrivé, en pixels de la page ; rien sans bloc.</summary>
    internal event EventHandler<double?>? Anchored;

    /// <summary>L'ancre du texte mis en forme, en pixels de sa page ; rien en Markdown, ou sans réponse.</summary>
    internal Task<Reading.SheetAnchor?> AnchorAsync() =>
        _page is { IsVisualShown: true } && Visual is { } visual ? visual.AnchorAsync() : Task.FromResult<Reading.SheetAnchor?>(null);

    /// <summary>En Markdown, rien n'est à attendre : le champ est là tout de suite.</summary>
    private void TellTextShownWithoutEngine(SheetEditorViewModel page)
    {
        if (!page.IsVisualShown)
        {
            TextShown?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnPageSetupChanged(Pages.PageSetupViewModel? old, Pages.PageSetupViewModel? setup)
    {
        old?.PropertyChanged -= OnPageSetupPropertyChanged;
        setup?.PropertyChanged += OnPageSetupPropertyChanged;
        UpdatePage();
    }

    private void OnPageSetupPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Pages.PageSetupViewModel.Layout))
        {
            UpdatePage();
        }
    }

    /// <summary>Ce que les préférences disent du papier : trouvé dans les ressources, suivi à chaque changement.</summary>
    public static readonly DependencyProperty PaperProperty = DependencyProperty.Register(
        nameof(Paper), typeof(Reading.SheetPaper), typeof(SheetEditorView), new PropertyMetadata(null, (view, _) => ((SheetEditorView)view).UpdatePage()));

    /// <inheritdoc cref="PaperProperty"/>
    public Reading.SheetPaper? Paper
    {
        get => (Reading.SheetPaper?)GetValue(PaperProperty);
        set => SetValue(PaperProperty, value);
    }

    private void UpdatePage()
    {
        var layout = PageSetup?.Layout ?? KyfRev.Application.Model.PageLayout.Default;
        Visual?.SetPage(layout);
        Visual?.SetPaper(Paper?.StyleOf(layout.Format) is { } style ? KyfRev.Application.Model.PaperStyles.Name(style) : null);
        PageSetup?.NotifyPaper();
    }

    /// <summary>L'onglet Image demande la fenêtre des masques ou celle du rognage, sur l'image choisie.</summary>
    private void OnImageDialogAsked(object? sender, ImageMasksQuestion question)
    {
        if (Visual is { } visual && ReferenceEquals(sender, _page) && _page is { } page)
        {
            _ = AskImageMasksAsync(visual, page, question);
        }
    }

    private async Task AskImageMasksAsync(VisualEditor visual, SheetEditorViewModel page, ImageMasksQuestion question)
    {
        if (MaskImage is not { } ask)
        {
            return;
        }
        var picture = await Task.Run(() => Framed(PictureOf(page.ReadResource(question.Path)), question)).ConfigureAwait(true);
        // Le texte mis en forme a pu être quitté pendant la lecture de l'image : la fenêtre ne s'ouvre pas sur un éditeur parti.
        if (!ReferenceEquals(Visual, visual) || !ReferenceEquals(_page, page))
        {
            return;
        }
        ask(picture, question, title =>
        {
            if (ReferenceEquals(Visual, visual))
            {
                visual.SetImageTitle(question.Position, title);
            }
        });
    }

    /// <summary>
    /// L'image telle que la fenêtre doit la montrer : entière pour la rogner ; pour y poser des masques, réduite à son
    /// cadre, puisque les masques se comptent sur ce qui se voit.
    /// </summary>
    private static System.Windows.Media.ImageSource? Framed(System.Windows.Media.Imaging.BitmapImage? picture, ImageMasksQuestion question)
    {
        if (picture is null || question.Crop || KyfRev.Rendering.ImageLooks.FromTitle(question.Title)?.Crop is not { } crop)
        {
            return picture;
        }
        var area = new Int32Rect(
            (int)Math.Round(crop.X * picture.PixelWidth), (int)Math.Round(crop.Y * picture.PixelHeight),
            Math.Max((int)Math.Round(crop.Width * picture.PixelWidth), 1), Math.Max((int)Math.Round(crop.Height * picture.PixelHeight), 1));
        area.Width = Math.Min(area.Width, picture.PixelWidth - area.X);
        area.Height = Math.Min(area.Height, picture.PixelHeight - area.Y);
        if (area.Width < 1 || area.Height < 1)
        {
            return picture;
        }
        var framed = new System.Windows.Media.Imaging.CroppedBitmap(picture, area);
        framed.Freeze();
        return framed;
    }

    /// <summary>L'image lue, prête à être montrée ; rien si ce n'en est pas une que WPF sait lire (un SVG, un fichier abîmé).</summary>
    private static System.Windows.Media.Imaging.BitmapImage? PictureOf(KyfRev.Application.Outcome<byte[]> content)
    {
        if (!content.Succeeded)
        {
            return null;
        }
        try
        {
            var bitmap = new System.Windows.Media.Imaging.BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            bitmap.StreamSource = new System.IO.MemoryStream(content.Value);
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch (Exception problem) when (problem is NotSupportedException or System.IO.FileFormatException or ArgumentException or InvalidOperationException or System.IO.IOException or OverflowException)
        {
            return null;
        }
    }

    /// <summary>Le temps qu'une réserve attend d'être prise avant de rendre sa mémoire.</summary>
    internal static readonly TimeSpan SpareLife = TimeSpan.FromSeconds(20);

    private readonly DispatcherTimer _spareLife = new() { Interval = SpareLife };

    // L'éditeur que la vue porte est une réserve : préparé d'avance, il n'a pas encore de fiche.
    private bool _spareWaits;

    /// <summary>L'éditeur préparé d'avance, s'il y en a un.</summary>
    internal VisualEditor? Spare => _spareWaits ? Visual : null;

    private static VisualEditor NewVisual(SheetEditorViewModel page) => new(page.Folder, page.ReadResource, page.Spelling, page.Environment.WebDataFolder);

    /// <summary>
    /// Prépare l'éditeur d'avance, quand tout indique que l'écriture va commencer (le pointeur ou le clavier arrive sur
    /// « Écrire ») : son moteur s'ouvre et sa page se charge, cachés, pendant ce temps. À l'entrée en écriture, il n'y a
    /// plus à l'attendre. Non pris, il rend sa mémoire au bout de <see cref="SpareLife"/>.
    /// </summary>
    internal void WarmUp()
    {
        if (_spareWaits || _page is not null || !IsLoaded || TryFindResource(EditorEnvironment.WebDataFolderKey) is not string folder)
        {
            return;
        }
        VisualHost.Content = new VisualEditor(folder);
        _spareWaits = true;
        _spareLife.Tick -= OnSpareExpired;
        _spareLife.Tick += OnSpareExpired;
        _spareLife.Start();
    }

    private void OnSpareExpired(object? sender, EventArgs e) => DropSpare();

    /// <summary>Le tiroir de l'exercice paraît (38C) : le focus va au type en cours, pour le régler au clavier.</summary>
    private void OnExerciseDrawerShown(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            Dispatcher.BeginInvoke(FocusDrawerType, DispatcherPriority.Loaded);
        }
    }

    private void FocusDrawerType()
    {
        var choices = DrawerExerciseTypes.Children.OfType<RadioButton>().ToList();
        (choices.Find(choice => choice.IsChecked == true) ?? choices[0]).Focus();
    }

    /// <summary>Échap, dans le tiroir : il se referme, comme « Fait ».</summary>
    private void OnExerciseDrawerKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _page is { } page)
        {
            page.CloseExerciseDrawerCommand.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>Renonce à la réserve : son moteur se ferme.</summary>
    internal void DropSpare()
    {
        _spareLife.Stop();
        if (Spare is { } spare)
        {
            _spareWaits = false;
            VisualHost.Content = null;
            spare.Dispose();
        }
    }

    /// <summary>Prend la réserve pour cette fiche, si elle est en état de servir ; sinon rien, et elle est rendue.</summary>
    private VisualEditor? TakeSpare(SheetEditorViewModel page)
    {
        if (Spare is not { HasFailed: false } spare || spare.DataFolder != page.Environment.WebDataFolder)
        {
            DropSpare();
            return null;
        }
        _spareWaits = false;
        _spareLife.Stop();
        spare.Adopt(page.Folder, page.ReadResource, page.Spelling);
        return spare;
    }

    private VisualEditor CreateVisual(SheetEditorViewModel page)
    {
        var visual = TakeSpare(page) is { } spare ? spare : NewVisual(page);
        visual.ImageDropped += (name, content, position) => _ = page.InsertImageAsync(name, content, position);
        visual.ImageMasksAsked += (_, question) => _ = AskImageMasksAsync(visual, page, question);
        visual.ZoomAsked += (_, step) => ZoomAsked?.Invoke(step);
        visual.PagesChanged += (_, pages) =>
        {
            VisualPages = pages;
            VisualCurrentPage = visual.CurrentPage;
            VisualPagesChanged?.Invoke(this, EventArgs.Empty);
        };
        visual.SetPage(PageSetup?.Layout ?? KyfRev.Application.Model.PageLayout.Default);
        visual.SetPaper(Paper?.StyleOf((PageSetup?.Layout ?? KyfRev.Application.Model.PageLayout.Default).Format) is { } style ? KyfRev.Application.Model.PaperStyles.Name(style) : null);
        visual.Failed += (_, reason) =>
        {
            page.Environment.Report?.Invoke($"le texte mis en forme ne s'ouvre pas : {reason}");
            _ = page.VisualFailedAsync(visual.MissesEngine);
        };
        visual.Restarted += (_, reason) => page.Environment.Report?.Invoke($"moteur web du texte mis en forme : {reason}, relancé");
        visual.SnapshotClicked += (_, _) => CoveredTextClicked?.Invoke();
        visual.TextShown += (_, _) =>
        {
            _awaitsAnchor = false;
            TextShown?.Invoke(this, EventArgs.Empty);
        };
        visual.TextReady += (_, _) => TextReady?.Invoke(this, EventArgs.Empty);
        visual.Anchored += (_, top) => Anchored?.Invoke(this, top);
        if (_holdsText)
        {
            visual.HoldBack();
        }
        if (_awaitsAnchor)
        {
            visual.AwaitAnchor();
        }
        VisualHost.Content = visual;
        UpdateZoom();
        return visual;
    }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ShellViewModel.IsPaletteOpen) or nameof(ShellViewModel.IsHelpOpen))
        {
            UpdateCover();
        }
        else if (e.PropertyName == nameof(ShellViewModel.Zoom))
        {
            UpdateZoom();
        }
    }

    private void UpdateCover() =>
        _ = Visual?.SetCoveredAsync(_pageCovered || _shell is { IsPaletteOpen: true } or { IsHelpOpen: true } || _page is { IsLinkOpen: true } or { IsFormulaOpen: true } or { IsGalleryOpen: true } or { IsDiagramEditorOpen: true } or { IsNetworkChoiceOpen: true } or { IsHistoryOpen: true } or { IsComparingConflict: true });

    private void UpdateZoom()
    {
        // Le moteur web n'hérite pas de la taille de l'interface : il reçoit les deux zooms, multipliés.
        Visual?.SetZoom((_shell?.Zoom ?? 1) * SheetZoom);
        Visual?.TextWidth = TextMaxWidth;
        Visual?.WideWidth = WideMaxWidth;
        // Le code Markdown, lui, est déjà à la taille de l'interface : seul le zoom de la fiche s'y ajoute.
        Source.LayoutTransform = SheetZoom == 1 ? System.Windows.Media.Transform.Identity : new System.Windows.Media.ScaleTransform(SheetZoom, SheetZoom);
    }

    /// <summary>La liste des fiches s'ouvre sous « [[ ».</summary>
    private void OnPageChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SheetEditorViewModel.IsLinkOpen) or nameof(SheetEditorViewModel.IsFormulaOpen) or nameof(SheetEditorViewModel.IsGalleryOpen) or nameof(SheetEditorViewModel.IsDiagramEditorOpen) or nameof(SheetEditorViewModel.IsNetworkChoiceOpen) or nameof(SheetEditorViewModel.IsHistoryOpen) or nameof(SheetEditorViewModel.IsComparingConflict))
        {
            UpdateCover();
        }
        if (e.PropertyName is nameof(SheetEditorViewModel.HasProposals) or nameof(SheetEditorViewModel.Proposals) && _page is { HasProposals: true } page)
        {
            ProposalsPopup.PlacementTarget = page.IsMarkdownShown ? Source : VisualHost;
            var point = page.InputPoint;
            ProposalsPopup.HorizontalOffset = point.X;
            ProposalsPopup.VerticalOffset = point.Y + 4;
            ProposalsList.ScrollIntoView(page.ActiveProposal);
        }
    }

    private void OnProposalClicked(object sender, MouseButtonEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is VaultSheet sheet)
        {
            e.Handled = true;
            _page?.ChooseProposalCommand.Execute(sheet);
        }
    }

    /// <summary>La fenêtre attend la fin de l'enregistrement : la dernière frappe n'est pas perdue.</summary>
    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_page is not { } page)
        {
            return;
        }
        var saved = page.SaveAsync();
        if (!saved.IsCompleted)
        {
            var frame = new DispatcherFrame();
            saved.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
            Dispatcher.PushFrame(frame);
        }
    }
}
