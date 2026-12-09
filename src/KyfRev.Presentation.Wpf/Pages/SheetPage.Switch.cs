using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using KyfRev.DesignSystem;
using KyfRev.DesignSystem.Controls;
using KyfRev.Presentation.Wpf.Reading;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// La bascule entre Lire, Réviser et Écrire, sans que la fiche saute. La fiche reste au même endroit grâce à une ancre
/// (<see cref="SheetAnchor"/>), relevée dans la vue qui part et retrouvée dans celle qui arrive. Pendant la bascule, l'image
/// de la fiche telle qu'elle était (<c>ModeCover</c>) est posée par-dessus : ce qui se met en place dessous (une relecture,
/// des trous qui se dessinent, l'éditeur qui s'ouvre) ne se voit pas, puis l'image s'efface en fondu. Animations réduites
/// ou coupées : pas de fondu, mais toujours au même endroit.
/// </summary>
internal sealed partial class SheetPage
{
    /// <summary>Le plus long qu'une image de bascule attend ce qui se met en place dessous avant de s'effacer quand même.</summary>
    internal static readonly TimeSpan CoverPatience = TimeSpan.FromMilliseconds(700);

    /// <summary>
    /// Combien de temps, après une bascule, la lecture garde le texte en place quand la page change encore de mise en page
    /// (une barre qui finit de partir, la fiche relue) ; le moindre geste dans le texte la lui rend.
    /// </summary>
    internal static readonly TimeSpan PinPatience = TimeSpan.FromMilliseconds(1200);

    /// <summary>Le plus long que la lecture garde le texte en place, même pendant une relecture qui dure.</summary>
    private static readonly TimeSpan MostPinned = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Le relais « par la feuille » (rangée 42B) : la lecture et l'éditeur ne coupent pas leurs lignes au même endroit, et
    /// un fondu enchaîné montrait les deux textes l'un sur l'autre. L'image de ce qui part s'efface donc d'abord, sur la
    /// feuille nue, pendant cette part de la durée ; le texte qui arrive ne paraît qu'ensuite, pendant le reste.
    /// </summary>
    internal const double LeavingShare = 90.0 / 220.0;

    /// <summary>Le plus de pixels qu'une image de bascule prend : au-delà, elle est un peu moins fine.</summary>
    private const double MostCoverPixels = 16_000_000;

    /// <summary>
    /// Ce qui a été relevé avant une bascule : l'ancre (son haut compté depuis le haut de la zone du texte), où étaient la
    /// zone du texte (sans les glissements en cours) et le corps de la page (tel qu'à l'écran).
    /// </summary>
    private sealed record Departure(SheetAnchor? Anchor, double RowTop, double BodyTop);

    /// <summary>
    /// Le texte tenu en place : le bloc de l'ancre doit rester à <see cref="PageTop"/> dans la page, et l'image de bascule à
    /// <see cref="CoverTop"/>.
    /// </summary>
    private sealed class Pin(SheetAnchor anchor, double pageTop, double coverTop, SheetPageViewModel page, DateTime until)
    {
        public SheetAnchor Anchor { get; } = anchor;

        public double PageTop { get; } = pageTop;

        public double CoverTop { get; } = coverTop;

        /// <summary>Où était la zone du texte à la dernière mise en page : les volets à côté d'elle glissent d'autant qu'elle bouge.</summary>
        public double RowTop { get; set; } = coverTop;

        public SheetPageViewModel Page { get; } = page;

        public DateTime Started { get; } = DateTime.UtcNow;

        public DateTime Until { get; } = until;

        /// <summary>Le bloc retrouvé, et le document où il l'a été : une relecture en fait un autre.</summary>
        public (FlowDocument Document, Paragraph Block)? Found { get; set; }

        /// <summary>Ce que la lecture n'a pas pu rattraper en défilant (en haut de la fiche), et qui glisse.</summary>
        public double Residual { get; set; }
    }

    /// <summary>La bascule qui commence : relevée, pas encore suivie.</summary>
    private Departure? _departure;

    /// <summary>L'ancre que l'éditeur qui s'ouvre doit retrouver ; rien s'il n'y en a pas.</summary>
    private SheetAnchor? _writingAnchor;

    /// <summary>Le texte tenu en place après une bascule ; rien hors de ce moment.</summary>
    private Pin? _pin;

    private bool _keeping;

    /// <summary>Le numéro de l'image de bascule en cours : une bascule suivante remplace la précédente.</summary>
    private int _coverRun;

    private DispatcherTimer? _coverPatience;

    /// <summary>Le texte de la lecture qui paraît sur la feuille, pendant un relais ; rien hors de ce moment.</summary>
    private FrameworkElement? _arrivingText;

    /// <summary>Le texte de la lecture paraît sur la feuille, après l'image de l'éditeur (pour les essais).</summary>
    internal bool IsTextArriving => _arrivingText is not null;

    /// <summary>L'image de bascule est posée sur la fiche (pour les essais).</summary>
    internal bool IsCovered => ModeCover.Visibility == Visibility.Visible;

    /// <summary>Le texte est tenu en place après une bascule (pour les essais).</summary>
    internal bool IsPinned => _pin is not null;

    /// <summary>Le haut de la zone du texte (la rangée de la lecture et de l'éditeur), dans la fiche.</summary>
    private double TextRowTop => SheetArea.RowDefinitions[1].Offset;

    /// <summary>Où est un élément dans la page, de haut en bas, tel qu'à l'écran.</summary>
    private double TopInPage(UIElement element) => element.TranslatePoint(default, this).Y;

    /// <summary>Le haut de la zone du texte dans la page, selon la mise en page seule : sans les glissements en cours.</summary>
    private double RowTopInPage()
    {
        var top = TextRowTop;
        for (DependencyObject? element = SheetArea; element is Visual visual && !ReferenceEquals(element, this); element = VisualTreeHelper.GetParent(element))
        {
            top += VisualTreeHelper.GetOffset(visual).Y;
        }
        return top;
    }

    /// <summary>De combien un élément est décalé de haut en bas, à cet instant, par un glissement.</summary>
    private static double GlideOf(UIElement element) => element.RenderTransform is TranslateTransform move ? move.Y : 0;

    /// <summary>De combien l'interface est agrandie entre la page et la fenêtre (la taille de l'interface choisie).</summary>
    private double InterfaceScale() =>
        PresentationSource.FromVisual(this)?.RootVisual is Visual root && IsDescendantOf(root)
            ? Math.Max(TransformToAncestor(root).TransformBounds(new Rect(0, 0, 1, 1)).Height, 0.01)
            : 1;

    /// <summary>L'ancre de la lecture, son haut compté depuis le haut de la zone du texte ; rien sans texte à l'écran.</summary>
    internal SheetAnchor? ReadingAnchor() =>
        SheetText.IsVisible && SheetText.AnchorAt() is { } anchor
            ? anchor.At(SheetText.TranslatePoint(new Point(0, anchor.Offset), SheetArea).Y - TextRowTop)
            : null;

    // --- L'image de bascule -------------------------------------------------------------------------------------

    /// <summary>
    /// L'image de la zone du texte telle qu'elle est à l'écran, sur le fond de la page ; avec, si on la donne, l'image du
    /// texte mis en forme à sa place (sa fenêtre à lui n'est pas dans celle de WPF). Rien si la zone n'a pas de taille.
    /// </summary>
    internal BitmapSource? PictureOfTextRow(BitmapSource? engine = null, Rect engineArea = default)
    {
        var row = new Rect(0, TextRowTop, SheetArea.ActualWidth, SheetArea.RowDefinitions[1].ActualHeight);
        if (row.Width < 1 || row.Height < 1)
        {
            return null;
        }
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleY * InterfaceScale();
        scale = Math.Min(scale, Math.Sqrt(MostCoverPixels / (row.Width * row.Height)));
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            context.PushTransform(new ScaleTransform(scale, scale));
            context.PushTransform(new TranslateTransform(-row.X, -row.Y));
            context.DrawRectangle(Body.Background, null, row);
            // Seulement la zone du texte, à sa place exacte : une image de tout ce que la fiche dessine comprenait l'éditeur en
            // attente, posé loin de l'écran, et WPF réduisait alors l'ensemble pour le faire tenir (essai à l'écran : la
            // lecture disparaissait, et un rectangle sombre restait au milieu). La brosse compte depuis le parent de la fiche :
            // sans son décalage, l'image était poussée à droite de la largeur du plan (essai à l'écran).
            var offset = VisualTreeHelper.GetOffset(SheetArea);
            context.DrawRectangle(
                new VisualBrush(SheetArea)
                {
                    Viewbox = new Rect(row.X + offset.X, row.Y + offset.Y, row.Width, row.Height),
                    ViewboxUnits = BrushMappingMode.Absolute,
                    Viewport = row,
                    ViewportUnits = BrushMappingMode.Absolute,
                    Stretch = Stretch.None,
                    AlignmentX = AlignmentX.Left,
                    AlignmentY = AlignmentY.Top,
                },
                null,
                row);
            if (engine is not null && engineArea.Width > 0 && engineArea.Height > 0)
            {
                context.DrawImage(engine, engineArea);
            }
        }
        var picture = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(row.Width * scale)), Math.Max(1, (int)Math.Ceiling(row.Height * scale)), 96, 96, PixelFormats.Pbgra32);
        picture.Render(drawing);
        picture.Freeze();
        return picture;
    }

    /// <summary>Pose l'image sur la zone du texte, exactement là où est ce qu'elle montre ; sans image, retire la précédente.</summary>
    private void Cover(BitmapSource? picture)
    {
        _coverRun++;
        HideCover();
        if (picture is null)
        {
            return;
        }
        ModeCover.Source = picture;
        ModeCover.Width = SheetArea.ActualWidth;
        ModeCover.Height = SheetArea.RowDefinitions[1].ActualHeight;
        ModeCover.Visibility = Visibility.Visible;
    }

    /// <summary>Décale l'image : ce qu'elle montre reste où il était à l'écran, quand la zone du texte a bougé dessous.</summary>
    private void ShiftCover(double y)
    {
        if (IsCovered)
        {
            ModeCover.RenderTransform = Math.Abs(y) < 0.01 ? Transform.Identity : new TranslateTransform(0, y);
        }
    }

    /// <summary>Retire l'image d'un coup ; le texte qui paraissait sur la feuille est là tout de suite, sauf s'il finit de paraître.</summary>
    private void HideCover(bool textStillArrives = false)
    {
        if (!textStillArrives && _arrivingText is { } text)
        {
            text.BeginAnimation(OpacityProperty, null);
            _arrivingText = null;
        }
        _coverPatience?.Stop();
        ModeCover.BeginAnimation(OpacityProperty, null);
        ModeCover.Visibility = Visibility.Collapsed;
        ModeCover.Source = null;
        ModeCover.RenderTransform = Transform.Identity;
        _holesLeaving = false;
        if (_placesAfterHoles)
        {
            _placesAfterHoles = false;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, PlaceEditor);
        }
    }

    /// <summary>
    /// Efface l'image en fondu une fois ce qui est dessous en place : <paramref name="ready"/> vrai et l'application au
    /// repos, ou au bout de <see cref="CoverPatience"/> : aucune image ne reste posée plus longtemps, quoi qu'il arrive
    /// dessous (rangée 42D). D'un coup si les animations des vues sont réduites ou coupées.
    /// </summary>
    /// <param name="ready">Ce qui est dessous est en place ; rien : seule la patience retire l'image (elle attend l'éditeur).</param>
    /// <param name="throughSheet">L'image et ce qui est dessous ne rangent pas le texte pareil : le relais passe par la feuille.</param>
    private void UncoverWhenSettled(Func<bool>? ready, bool throughSheet = false)
    {
        if (!IsCovered)
        {
            return;
        }
        var run = _coverRun;
        _coverPatience?.Stop();
        _coverPatience = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher) { Interval = CoverPatience };
        _coverPatience.Tick += (_, _) => Uncover(run, throughSheet);
        _coverPatience.Start();
        if (ready is null)
        {
            return;
        }
        void Check()
        {
            if (run != _coverRun || !IsCovered)
            {
                return;
            }
            if (ready())
            {
                Uncover(run, throughSheet);
                return;
            }
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, Check);
        }
        Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, Check);
    }

    /// <summary>
    /// L'image de cette bascule s'efface : en fondu enchaîné sur ce qui est dessous quand la mise en page est la même (entre
    /// Lire et Réviser) ; par la feuille sinon (<see cref="LeavingShare"/>), le texte de la lecture ne paraissant qu'une
    /// fois l'image partie.
    /// </summary>
    private void Uncover(int run, bool throughSheet = false)
    {
        _coverPatience?.Stop();
        if (run != _coverRun || !IsCovered)
        {
            return;
        }
        var faded = ++_coverRun;
        var duration = Transitions.DurationOf(ModeCover, DesignKeys.NormalDuration);
        if (duration <= TimeSpan.Zero)
        {
            HideCover();
            return;
        }
        var leaving = duration;
        if (throughSheet && SheetText.IsVisible && SheetText.TextOnly is { } text)
        {
            leaving = TimeSpan.FromMilliseconds(duration.TotalMilliseconds * LeavingShare);
            var arriving = new DoubleAnimationUsingKeyFrames { Duration = duration, FillBehavior = FillBehavior.Stop };
            arriving.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromPercent(0)));
            arriving.KeyFrames.Add(new DiscreteDoubleKeyFrame(0, KeyTime.FromPercent(LeavingShare)));
            arriving.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromPercent(1)));
            arriving.Completed += (_, _) =>
            {
                if (ReferenceEquals(_arrivingText, text) && faded == _coverRun)
                {
                    // Arrivé : il ne garde rien de son trajet, pas même une horloge arrêtée.
                    text.BeginAnimation(OpacityProperty, null);
                    _arrivingText = null;
                }
            };
            _arrivingText = text;
            text.BeginAnimation(OpacityProperty, arriving);
        }
        var fade = new DoubleAnimation(1, 0, leaving) { EasingFunction = CoverEase, FillBehavior = FillBehavior.HoldEnd };
        fade.Completed += (_, _) =>
        {
            if (faded == _coverRun)
            {
                // L'image est partie ; le texte, lui, finit de paraître.
                HideCover(textStillArrives: true);
            }
        };
        ModeCover.BeginAnimation(OpacityProperty, fade);
    }

    /// <summary>Un fondu enchaîné : il part et finit doucement, sans que l'une des deux images domine.</summary>
    private static readonly IEasingFunction CoverEase = FrozenEase();

    private static CubicEase FrozenEase()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
        ease.Freeze();
        return ease;
    }

    /// <summary>
    /// Fait <paramref name="act"/> sur la nouvelle mise en page, avant qu'elle ne s'affiche : une fois tous les changements
    /// du mode annoncés (ils le sont d'affilée), la mise en page faite tout de suite, avant l'image suivante.
    /// </summary>
    private void BeforeNextFrame(Action act) =>
        Dispatcher.BeginInvoke(DispatcherPriority.DataBind, () =>
        {
            UpdateLayout();
            act();
        });

    // --- Le texte tenu en place ---------------------------------------------------------------------------------

    /// <summary>
    /// Tient le bloc de l'ancre à ce haut de la page, et l'image de bascule à ce haut de la zone du texte, jusqu'à
    /// <see cref="PinPatience"/> après la bascule (plus longtemps si la fiche se relit), ou jusqu'au premier geste dans le texte.
    /// </summary>
    private void StartPin(SheetAnchor anchor, double pageTop, double coverTop, SheetPageViewModel page)
    {
        _pin = new Pin(anchor, pageTop, coverTop, page, DateTime.UtcNow + PinPatience);
        LayoutUpdated -= OnLayoutForPin;
        LayoutUpdated += OnLayoutForPin;
        KeepPinned();
    }

    /// <summary>La main revient à l'utilisateur : la lecture ne tient plus rien.</summary>
    private void ReleasePin()
    {
        _pin = null;
        LayoutUpdated -= OnLayoutForPin;
    }

    private void OnLayoutForPin(object? sender, EventArgs e) => KeepPinned();

    /// <summary>
    /// La mise en page a changé (une barre partie, la fiche relue, ses trous dessinés) : la lecture défile pour que le bloc
    /// reste où il était dans la page. Ce qu'elle ne peut pas rattraper (en haut de la fiche) glisse, de la place d'avant à
    /// la nouvelle.
    /// </summary>
    private void KeepPinned()
    {
        if (_keeping || _pin is not { } pin)
        {
            return;
        }
        var now = DateTime.UtcNow;
        if ((now > pin.Until && !pin.Page.IsLoading) || now - pin.Started > MostPinned || !ReferenceEquals(DataContext, pin.Page))
        {
            ReleasePin();
            return;
        }
        if (!SheetText.IsVisible || SheetText.Document is not { } document)
        {
            return;
        }
        _keeping = true;
        try
        {
            if (pin.Found is not { } found || !ReferenceEquals(found.Document, document))
            {
                pin.Found = SheetText.BlockOf(pin.Anchor) is { } block ? (document, block) : null;
            }
            if (pin.Found is not { Block: var paragraph })
            {
                return;
            }
            var local = SheetText.TopOf(paragraph);
            if (double.IsNaN(local))
            {
                return;
            }
            var rowTop = RowTopInPage();
            if (Math.Abs(rowTop - pin.RowTop) >= 0.5)
            {
                // Une barre au-dessus pousse le corps de la page : le texte reste, les volets à côté de lui glissent avec elle.
                var above = 0d;
                foreach (var pane in new FrameworkElement[] { OutlinePane, SidePanes }.Where(pane => pane.IsVisible))
                {
                    var from = pin.RowTop - rowTop + GlideOf(pane);
                    Transitions.FollowOnceShown(pane, from);
                    above = Math.Min(above, from);
                }
                // Poussés vers le bas, ils partent d'au-dessus du corps de la page : sa découpe s'ouvre du même pas, pour
                // qu'ils restent entiers sous la barre qui paraît, au lieu d'être coupés à son bord.
                Transitions.OpenAboveOnceShown(BodyClip, above);
                pin.RowTop = rowTop;
            }
            var wanted = pin.PageTop - rowTop;
            var current = SheetText.TranslatePoint(new Point(0, local), SheetArea).Y - TextRowTop;
            if (Math.Abs(current - (wanted + pin.Residual)) < 0.5)
            {
                return;
            }
            var target = SheetArea.TranslatePoint(new Point(0, TextRowTop + wanted), SheetText).Y;
            var reached = SheetText.Bring(paragraph, target) is { } arrived ? SheetText.TranslatePoint(new Point(0, arrived), SheetArea).Y - TextRowTop : current;
            var residual = reached - wanted;
            if (Math.Abs(residual - pin.Residual) >= 0.5)
            {
                // Le texte repart de là où il est à l'écran (un glissement en cours compris), et rejoint sa nouvelle place.
                Transitions.FollowOnceShown(SheetArea, pin.Residual - residual + GlideOf(SheetArea));
            }
            pin.Residual = residual;
            // L'image reste calée sur le texte : là où était la zone du texte, plus ce que la lecture n'a pas rattrapé. Elle
            // glisse ainsi avec lui, d'un glissement ou de plusieurs à la suite, et le fondu ne montre jamais le texte deux fois.
            ShiftCover(pin.CoverTop - rowTop + residual);
        }
        finally
        {
            _keeping = false;
        }
    }

    // --- Avant la bascule ---------------------------------------------------------------------------------------

    /// <summary>
    /// Le mode va changer, et rien n'a bougé : la lecture relève son ancre, et son image se pose par-dessus elle. Vers Écrire,
    /// elle reste là, inerte, jusqu'à ce que l'éditeur se montre (au plus <see cref="CoverPatience"/>) ; entre Lire et
    /// Réviser, le temps que la révision se mette en place. Une bascule encore en cours se termine d'abord sur place
    /// (rangée 42D) : l'image prise est celle de la lecture seule, jamais celle d'un fondu arrêté au milieu.
    /// </summary>
    private void OnModeChanging(object? sender, EventArgs e)
    {
        if (sender is not SheetPageViewModel { IsReading: true } || !IsLoaded || !SheetText.IsVisible)
        {
            return;
        }
        ReleasePin();
        HideCover();
        HideBarCover();
        UpdateLayout();
        _departure = new Departure(ReadingAnchor(), RowTopInPage(), TopInPage(Body));
        Cover(PictureOfTextRow());
        if (sender is SheetPageViewModel { IsRevising: true })
        {
            CaptureBand(ReadingBars);
        }
    }

    // --- Les barres de la révision qui partent -----------------------------------------------------------------

    /// <summary>La place que prenait ce dont l'image a été prise (les barres de la révision, ou le ruban), marges comprises.</summary>
    private double _barsHeight;

    /// <summary>L'image des barres de la révision, ou du ruban, est posée à leur place (pour les essais).</summary>
    internal bool AreBarsCovered => BarCoverHost.Visibility == Visibility.Visible;

    /// <summary>
    /// La révision va s'arrêter : l'image de ses barres (le texte à trous, « sûr mais oublié ») est prise telle qu'elle est,
    /// et posée à leur place. Les barres cèdent ensuite leur place d'un coup (leur contenu change dès que la révision
    /// s'arrête : il ne se voit pas), et c'est leur image qui part (<see cref="LeaveBars"/>). Le ruban de l'écriture part de
    /// la même façon (rangée 42C) : il disparaissait d'un coup, et laissait une bande vide le temps que la fiche remonte.
    /// </summary>
    private void CaptureBand(FrameworkElement band)
    {
        HideBarCover();
        if (!band.IsVisible || band.ActualHeight < 1 || band.Parent is not System.Windows.Controls.Grid grid)
        {
            return;
        }
        var size = band.RenderSize;
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleY * InterfaceScale();
        // La brosse compte depuis le parent des barres (voir PictureOfTextRow) ; le fond de la page dessous, pour qu'en partant
        // l'image ne laisse pas voir le texte entre ses lettres.
        var offset = VisualTreeHelper.GetOffset(band);
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            context.PushTransform(new ScaleTransform(scale, scale));
            context.DrawRectangle(Body.Background, null, new Rect(size));
            context.DrawRectangle(
                new VisualBrush(band)
                {
                    Viewbox = new Rect(offset.X, offset.Y, size.Width, size.Height),
                    ViewboxUnits = BrushMappingMode.Absolute,
                    Viewport = new Rect(size),
                    ViewportUnits = BrushMappingMode.Absolute,
                    Stretch = Stretch.None,
                    AlignmentX = AlignmentX.Left,
                    AlignmentY = AlignmentY.Top,
                },
                null,
                new Rect(size));
        }
        var picture = new RenderTargetBitmap(Math.Max(1, (int)Math.Ceiling(size.Width * scale)), Math.Max(1, (int)Math.Ceiling(size.Height * scale)), 96, 96, PixelFormats.Pbgra32);
        picture.Render(drawing);
        picture.Freeze();
        var at = band.TranslatePoint(default, grid);
        System.Windows.Controls.Canvas.SetLeft(BarCoverHost, at.X);
        System.Windows.Controls.Canvas.SetTop(BarCoverHost, at.Y - grid.RowDefinitions[1].Offset);
        BarCoverHost.Width = BarCover.Width = size.Width;
        BarCoverHost.Height = BarCover.Height = size.Height;
        BarCover.Source = picture;
        BarCoverHost.Visibility = Visibility.Visible;
        _barsHeight = size.Height + band.Margin.Top + band.Margin.Bottom;
    }

    /// <summary>
    /// Les barres ont cédé leur place, la mise en page est faite : leur image glisse vers le haut en s'effaçant, au même
    /// instant, sur la même durée et la même courbe que la fiche et le plan qui remontent (<see cref="KeepPinned"/>).
    /// </summary>
    /// <param name="soon">Elles partent avec le ruban et la fiche, au plus tôt (un passage par l'écriture).</param>
    private void LeaveBars(bool soon = false)
    {
        if (!AreBarsCovered)
        {
            return;
        }
        var gone = _barsHeight - (ReadingBars.IsVisible ? ReadingBars.ActualHeight : 0);
        if (gone < 0.5 || !Transitions.FadeAwayOnceShown(BarCover, -gone, done: HideBarCover, soon: soon))
        {
            HideBarCover();
        }
    }

    /// <summary>Retire l'image des barres.</summary>
    private void HideBarCover()
    {
        BarCover.BeginAnimation(OpacityProperty, null);
        BarCover.ClearValue(OpacityProperty);
        Transitions.Rest(BarCover);
        BarCover.Source = null;
        BarCoverHost.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Le retour de l'écriture, tout enregistré, l'éditeur encore à l'écran : son ancre et son image, posée sur la fiche à
    /// l'endroit exact de l'éditeur. Il est au-dessus : rien ne change à l'écran. Quand il s'en va, son image reste.
    /// </summary>
    internal async Task CaptureWritingAsync()
    {
        if (!IsLoaded || !IsVisible || DataContext is not SheetPageViewModel { IsWriting: true } page)
        {
            return;
        }
        var visual = page.Editor is { IsVisualShown: true } ? EditorView.Visual : null;
        var asked = EditorView.AnchorAsync();
        var painted = visual is not null ? visual.CaptureAsync() : Task.FromResult<BitmapSource?>(null);
        var anchor = await asked.ConfigureAwait(true);
        var engine = await painted.ConfigureAwait(true);
        if (!ReferenceEquals(DataContext, page) || !page.IsWriting || !IsLoaded)
        {
            return;
        }
        var engineArea = Rect.Empty;
        SheetAnchor? reading = null;
        if (visual is not null && visual.IsDescendantOf(SheetArea))
        {
            engineArea = visual.TransformToAncestor(SheetArea).TransformBounds(new Rect(visual.RenderSize));
            if (anchor is not null)
            {
                // La page compte en pixels de l'écran, la fiche dans la taille de l'interface.
                reading = anchor.At(engineArea.Top - TextRowTop + (anchor.Offset * visual.ZoomFactor / InterfaceScale()));
            }
        }
        _departure = new Departure(reading, RowTopInPage(), TopInPage(Body));
        Cover(PictureOfTextRow(engine, engineArea));
        CaptureBand(RibbonRow);
        // L'image n'est à l'écran qu'au prochain rendu de WPF, alors que la fenêtre de l'éditeur, elle, se cache aussitôt :
        // sans attendre, une image entière de la fiche restait blanche entre les deux (essai à l'écran).
        if (IsCovered)
        {
            await FramesShownAsync(2).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// L'éditeur se montre : la lecture et son image lui laissent la place une fois sa fenêtre posée et dessinée, quelques
    /// images plus tard ; d'ici là, elle est au-dessus d'elles.
    /// </summary>
    private async Task HandOverToEditorAsync(object? shown)
    {
        await FramesShownAsync(3).ConfigureAwait(true);
        if (!ReferenceEquals(EditorView.DataContext, shown) || DataContext is not SheetPageViewModel { IsWriting: true } page)
        {
            return;
        }
        HideCover();
        ShowReadingText(page);
        // La page de l'éditeur, à l'écran, a l'image de la lecture par-dessus son texte : elle s'efface en fondu enchaîné.
        EditorView.Visual?.Unveil();
    }

    /// <summary>Le plus long qu'une étape de bascule attend la fin de la précédente.</summary>
    internal static readonly TimeSpan SettlePatience = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Attend la fin de la bascule en cours : plus d'image posée, la fiche et son corps à leur place, sans glissement. Entre
    /// Réviser et Écrire, la fiche passe par Lire, et l'étape suivante attend celle-ci (au plus <see cref="SettlePatience"/>).
    /// </summary>
    internal async Task SettledAsync()
    {
        var until = DateTime.UtcNow + SettlePatience;
        // Une image rendue d'abord : ce qui vient d'être demandé a commencé.
        await FramesShownAsync(1).ConfigureAwait(true);
        while (DateTime.UtcNow < until && IsLoaded && (IsCovered || Body.RenderTransform is TranslateTransform || SheetArea.RenderTransform is TranslateTransform))
        {
            await FramesShownAsync(1).ConfigureAwait(true);
        }
    }

    /// <summary>Attend que WPF ait rendu ce nombre d'images (au plus 200 ms, si rien ne se rend).</summary>
    private static async Task FramesShownAsync(int count)
    {
        var shown = new TaskCompletionSource();
        var left = count;
        void OnRendering(object? sender, EventArgs e)
        {
            if (--left < 0)
            {
                CompositionTarget.Rendering -= OnRendering;
                shown.TrySetResult();
            }
        }
        CompositionTarget.Rendering += OnRendering;
        await Task.WhenAny(shown.Task, Task.Delay(200)).ConfigureAwait(true);
        CompositionTarget.Rendering -= OnRendering;
    }

    // --- Après la bascule ---------------------------------------------------------------------------------------

    /// <summary>
    /// Entre Lire et Réviser : la barre des trous paraît ou s'en va au-dessus de la fiche et la pousse. Le texte reste au même
    /// endroit de la fenêtre : la lecture défile d'autant, et l'image posée avant reste où elle était. En haut de la fiche,
    /// où la lecture ne peut pas défiler assez, le texte glisse de sa place d'avant à la nouvelle, avec l'image.
    /// </summary>
    /// <returns>Vrai si la bascule est suivie.</returns>
    internal bool FollowRevising(SheetPageViewModel page)
    {
        if (_departure is not { } departure)
        {
            return false;
        }
        _departure = null;
        BeforeNextFrame(() =>
        {
            if (departure.Anchor is { } anchor)
            {
                StartPin(anchor, departure.RowTop + anchor.Offset, departure.RowTop, page);
            }
            LeaveBars();
            UncoverWhenSettled(() => true);
        });
        return true;
    }

    /// <summary>
    /// D'Écrire à Lire ou Réviser : le ruban a cédé sa place, et son image remonte en s'effaçant pendant que le corps de la
    /// page remonte en glissant de là où il était, avec l'image de l'éditeur (rangée 42C). Dessous, la lecture se met à
    /// l'ancre de l'éditeur et l'y garde si la fiche se relit ; une fois en place, elle prend le relais par la feuille
    /// (rangée 42B).
    /// </summary>
    private void ReturnFromWriting(SheetPageViewModel page)
    {
        var departure = _departure;
        _departure = null;
        // L'éditeur parti n'attend plus aucun mouvement : celui d'après ne doit pas rester retenu à cause de lui.
        _moves = 0;
        Transitions.Rest(SheetArea);
        BeforeNextFrame(() =>
        {
            Transitions.FollowOnceShown(Body, departure is null ? _ribbonPush : departure.BodyTop - TopInPage(Body), soon: true);
            LeaveBars(soon: true);
            if (departure?.Anchor is { } anchor)
            {
                var rowTop = RowTopInPage();
                StartPin(anchor, rowTop + anchor.Offset, rowTop, page);
            }
            UncoverWhenSettled(() => !page.IsLoading, throughSheet: true);
        });
    }

    /// <summary>
    /// « Écrire » redemandé pendant que l'écriture se quittait (rangée 42D) : l'éditeur est resté, et ce qui avait été posé
    /// pour son départ (son image, celle du ruban) s'en va.
    /// </summary>
    private void OnWritingKept(object? sender, EventArgs e)
    {
        _departure = null;
        _coverRun++;
        HideCover();
        HideBarCover();
    }

    /// <summary>
    /// De Réviser à Écrire, d'un seul geste (rangée 42A) : pendant que le ruban descend et que la fiche le suit, les barres
    /// de la révision partent et l'image de la fiche à trous s'efface sur la lecture, dont les trous viennent de se remplir
    /// sur la même mise en page. L'éditeur, qui s'ouvre pendant ce temps, prendra le relais de la lecture.
    /// </summary>
    private void LeaveRevisingForWriting()
    {
        _holesLeaving = IsCovered;
        BeforeNextFrame(() =>
        {
            LeaveBars(soon: true);
            if (IsCovered)
            {
                var run = _coverRun;
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Uncover(run));
            }
        });
    }

    /// <summary>L'image de la fiche à trous s'efface sur la lecture, pendant que l'éditeur s'ouvre.</summary>
    private bool _holesLeaving;

    /// <summary>L'éditeur a eu son texte pendant ce temps : il prendra sa place une fois l'image partie.</summary>
    private bool _placesAfterHoles;

    /// <summary>
    /// L'éditeur a son texte, encore caché : il se met à l'ancre de la lecture, qu'on quitte, au même haut. La page compte
    /// en pixels de l'écran, la fiche dans la taille de l'interface.
    /// </summary>
    private void PlaceEditor()
    {
        if (_writingAnchor is not { } anchor || EditorView.Visual is not { } visual || !visual.IsDescendantOf(SheetArea))
        {
            EditorView.GoToAnchor(null);
            return;
        }
        if (_holesLeaving && IsCovered)
        {
            // Les trous finissent de s'effacer sur la lecture : l'éditeur la remplacera elle, pas l'image à trous.
            _placesAfterHoles = true;
            return;
        }
        if (!IsCovered && SheetText.IsVisible)
        {
            // L'image posée au départ s'est effacée (les trous de la révision, ou sa patience) : la lecture qu'elle a
            // laissée à l'écran donne celle que l'éditeur remplacera.
            UpdateLayout();
            Cover(PictureOfTextRow());
        }
        var top = visual.TranslatePoint(default, SheetArea).Y - TextRowTop;
        _ = PlaceEditorAsync(visual, anchor.At((anchor.Offset - top) * InterfaceScale() / Math.Max(visual.ZoomFactor, 0.01)));
    }

    /// <summary>
    /// Pose d'abord sur la page de l'éditeur l'image de la lecture qu'il remplace, là où elle est à l'écran : il se montrera
    /// dessous sans que rien ne change, puis elle s'effacera en fondu enchaîné sur lui (<see cref="HandOverToEditorAsync"/>),
    /// comme entre Lire et Réviser. Sans elle, ce qui diffère d'un mode à l'autre (un exercice, une coupure de page) sautait
    /// d'un coup (essai à l'écran). Puis l'éditeur se met à l'ancre.
    /// </summary>
    private async Task PlaceEditorAsync(Editing.VisualEditor visual, SheetAnchor anchor)
    {
        if (CoverOver(visual) is { } picture)
        {
            await visual.VeilAsync(picture, Transitions.DurationOf(ModeCover, DesignKeys.NormalDuration)).ConfigureAwait(true);
        }
        if (ReferenceEquals(EditorView.Visual, visual))
        {
            EditorView.GoToAnchor(anchor);
        }
    }

    /// <summary>
    /// La part de l'image de bascule qui est sous cet élément, à sa taille ; rien sans image, sans fondu (animations réduites
    /// ou coupées), ou si l'élément déborde de l'image.
    /// </summary>
    internal BitmapSource? CoverOver(FrameworkElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        if (!IsCovered || ModeCover.Source is not BitmapSource cover || ModeCover.Width is not > 0 || !element.IsDescendantOf(SheetArea)
            || Transitions.DurationOf(ModeCover, DesignKeys.NormalDuration) <= TimeSpan.Zero)
        {
            return null;
        }
        var area = element.TransformToAncestor(SheetArea).TransformBounds(new Rect(element.RenderSize));
        var scale = cover.PixelWidth / ModeCover.Width;
        var crop = new Rect(area.X * scale, (area.Y - TextRowTop - GlideOf(ModeCover)) * scale, area.Width * scale, area.Height * scale);
        // Une image étirée à la taille de la vue ne serait pas à sa place : à un pixel près, ou rien.
        var whole = new Rect(-1, -1, cover.PixelWidth + 2, cover.PixelHeight + 2);
        if (crop.Width < 1 || crop.Height < 1 || !whole.Contains(crop))
        {
            return null;
        }
        var x = Math.Clamp((int)Math.Round(crop.X), 0, cover.PixelWidth - 1);
        var y = Math.Clamp((int)Math.Round(crop.Y), 0, cover.PixelHeight - 1);
        var part = new CroppedBitmap(cover, new Int32Rect(x, y, Math.Min((int)Math.Round(crop.Width), cover.PixelWidth - x), Math.Min((int)Math.Round(crop.Height), cover.PixelHeight - y)));
        part.Freeze();
        return part;
    }

    /// <summary>De combien la fiche lue s'est décalée la dernière fois pour s'aligner sur l'éditeur (pour les essais).</summary>
    internal double LastAlignment { get; private set; }

    /// <summary>Le plus grand décalage qu'un alignement se permet : au-delà, les deux vues ne se ressemblent pas assez.</summary>
    internal const double MaximumAlignment = 240;

    /// <summary>
    /// L'éditeur s'est mis à l'ancre, encore caché. En haut de la fiche, il n'a pas pu aller tout à fait au même haut (la
    /// lecture a l'en-tête de la fiche, lui non) : la fiche lue glisse alors jusqu'à lui, son titre passant sous le ruban,
    /// avant qu'il ne se montre. Le relais se fait sans que le texte change de place.
    /// </summary>
    /// <returns>Vrai si la fiche lue glisse.</returns>
    internal bool AlignOnEditor(double? reached)
    {
        if (reached is not { } top || _writingAnchor is not { } anchor || EditorView.Visual is not { } visual || !visual.IsDescendantOf(SheetArea)
            || DataContext is not SheetPageViewModel { IsWriting: true })
        {
            return false;
        }
        var editorTop = visual.TranslatePoint(default, SheetArea).Y - TextRowTop + (top * visual.ZoomFactor / InterfaceScale());
        var shift = editorTop - anchor.Offset;
        if (Math.Abs(shift) > MaximumAlignment)
        {
            return false;
        }
        LastAlignment = shift;
        Hold();
        return Transitions.ShiftTo(SheetArea, shift, done: Settle);
    }

    /// <summary>Oublie la bascule en cours : une autre fiche arrive.</summary>
    private void ForgetSwitch()
    {
        _departure = null;
        _writingAnchor = null;
        _placesAfterHoles = false;
        ReleasePin();
        _coverRun++;
        HideCover();
        HideBarCover();
    }
}
