using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using KyfRev.DesignSystem.Controls;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Vue de la barre de révision.</summary>
internal sealed partial class ReviewBar : UserControl
{
    /// <summary>Le bouton dont le menu a ouvert le champ de date : le focus y revient.</summary>
    private Button? _menuButton;

    /// <summary>Les étapes montrées en dernier pour l'élément de la barre : ce qui change ensuite vient d'une révision.</summary>
    private IReadOnlyList<StepMark>? _steps;

    public ReviewBar()
    {
        InitializeComponent();
        // La bulle de la première révision suit « Valider » tant qu'elle est à l'écran : la bande change avec la largeur.
        ReviewTip.IsVisibleChanged += (_, e) =>
        {
            LayoutUpdated -= OnLayoutForTip;
            if (e.NewValue is true)
            {
                LayoutUpdated += OnLayoutForTip;
                PlaceTip();
            }
        };
        // Le pourcentage du zoom s'ajoute au bout de la bande (rangée 43C) : elle s'élargit d'autant, pour que l'étape et son
        // échéance gardent leur place.
        ZoomChipHolder.IsVisibleChanged += (_, _) => BandContent.MaxWidth = BandWidth + (ZoomChipHolder.IsVisible ? ZoomChipRoom : 0);
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is ReviewBarViewModel previous)
            {
                previous.PropertyChanged -= OnBarChanged;
            }
            // Un autre élément : sa frise est le point de départ, elle ne s'anime pas.
            _steps = (e.NewValue as ReviewBarViewModel)?.Steps;
            if (e.NewValue is ReviewBarViewModel bar)
            {
                bar.PropertyChanged += OnBarChanged;
            }
            _stepsOpen = false;
            _narrow = _narrowBand && e.NewValue is not ReviewBarViewModel { InSession: true };
            ShowNarrow();
            ShowPostpone();
        };
        ShowNarrow();
    }

    private void OnBarChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (sender is not ReviewBarViewModel bar)
        {
            return;
        }
        if (e.PropertyName is nameof(ReviewBarViewModel.ShowsCycle) or nameof(ReviewBarViewModel.ShowsSteps))
        {
            ShowNarrow();
        }
        if (e.PropertyName == nameof(ReviewBarViewModel.ShowsCycleActions))
        {
            ShowPostpone();
        }
        if (e.PropertyName == nameof(ReviewBarViewModel.InSession))
        {
            FollowNarrow();
        }
        if (e.PropertyName == nameof(ReviewBarViewModel.IsAdvancing))
        {
            ShowCountdown(bar.IsAdvancing);
            return;
        }
        if (e.PropertyName == nameof(ReviewBarViewModel.JustValidated) && bar.JustValidated)
        {
            // « Valider » s'efface sous ce qui le remplace : le focus qu'il avait passe à la suite, ou aux autres actions.
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                if (IsVisible && (KeyboardFocus.IsLost() || ValidateButton.IsKeyboardFocused))
                {
                    (NextButton.IsVisible ? (Control)NextButton : MoreButton).Focus();
                }
            });
            return;
        }
        if (e.PropertyName != nameof(ReviewBarViewModel.Steps))
        {
            return;
        }
        var before = _steps;
        var now = bar.Steps;
        _steps = now;
        // Une fois la frise refaite et mise en page.
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => MarkValidated(before, now));
    }

    /// <summary>
    /// La frise vient d'être refaite après une révision : chaque étape qui vient d'être validée se remplit en fondu, sa coche
    /// grandit, et le trait avance vers l'étape suivante.
    /// </summary>
    /// <returns>Combien d'étapes viennent d'être validées à l'écran.</returns>
    internal int MarkValidated(IReadOnlyList<StepMark>? before, IReadOnlyList<StepMark> now)
    {
        if (before is null || before.Count != now.Count || !Steps.IsVisible)
        {
            return 0;
        }
        var marked = 0;
        for (var index = 0; index < now.Count; index++)
        {
            if (!now[index].IsDone || before[index].IsDone || PartOf<Border>(index, "Point") is not { } point)
            {
                continue;
            }
            // Elle était l'étape en cours, au fond léger : elle prend la couleur pleine.
            Transitions.FadeBrush(point, point, Border.BackgroundProperty, TryFindResource("Kyf.Brush.NavigationActiveBackground") as System.Windows.Media.Brush);
            if (PartOf<FrameworkElement>(index, "Check") is { } check)
            {
                Transitions.Grow(check, 0.4, new Point(0.5, 0.5));
            }
            if (PartOf<FrameworkElement>(index + 1, "Link") is { } link)
            {
                Transitions.Stretch(link, 0, Dock.Left);
            }
            marked++;
        }
        return marked;
    }

    /// <summary>Une pièce du dessin d'une étape de la frise, par son nom ; rien si l'étape n'est pas à l'écran.</summary>
    internal T? PartOf<T>(int step, string name)
        where T : FrameworkElement
    {
        if (step < 0 || step >= Steps.Items.Count || Steps.ItemContainerGenerator.ContainerFromIndex(step) is not ContentPresenter presenter)
        {
            return null;
        }
        presenter.ApplyTemplate();
        return presenter.ContentTemplate?.FindName(name, presenter) as T;
    }

    /// <summary>
    /// Le trait du haut de la bande : il avance, le temps que la séance passe seule à l'élément suivant ; il disparaît si l'on
    /// reste. Les essais, qui coupent les transitions, le voient entier.
    /// </summary>
    private void ShowCountdown(bool advancing)
    {
        var scale = new System.Windows.Media.ScaleTransform(advancing && !Transitions.Skip ? 0 : 1, 1);
        Countdown.RenderTransform = scale;
        Countdown.Visibility = advancing ? Visibility.Visible : Visibility.Collapsed;
        if (advancing && !Transitions.Skip)
        {
            scale.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, StudySessionViewModel.AdvanceDelay));
        }
    }

    private void OnContentSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var narrow = e.NewSize.Width < NarrowBand;
        // Le pourcentage du zoom aussi (rangée 43C) : il n'a pas la place sur la ligne.
        ZoomChip.Visibility = narrow ? Visibility.Collapsed : Visibility.Visible;
        _narrowBand = narrow;
        ShowPostpone();
        FollowNarrow();
    }

    /// <summary>
    /// À l'étroit, « Reporter » quitte la bande pour le menu « ⋯ » : les boutons tiennent sur une ligne. La veille d'un examen
    /// ne se reporte pas : il n'est ni ici ni là. En séance, la dernière étape validée, il s'efface en gardant sa place : les
    /// boutons ne remontent pas à côté du texte, et la suite reste sous le clic.
    /// </summary>
    private void ShowPostpone()
    {
        var offered = DataContext is not ReviewBarViewModel { ShowsCycleActions: false };
        PostponeButton.Visibility = _narrowBand ? Visibility.Collapsed
            : offered ? Visibility.Visible
            : DataContext is ReviewBarViewModel { KeepsPostponePlace: true } ? Visibility.Hidden
            : Visibility.Collapsed;
        PostponeInMore.Visibility = offered && _narrowBand ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// La bande étroite ne tient sur une ligne que hors séance. En séance, « Fiche suivante… » prend la place de « Valider » :
    /// plus large que « Valider J1 », il ferait passer les boutons sous le texte au moment de valider, et la bande ne doit
    /// pas bouger à ce moment-là (rangée 27A). Elle y garde ses deux rangées.
    /// </summary>
    private void FollowNarrow()
    {
        var narrow = _narrowBand && DataContext is not ReviewBarViewModel { InSession: true };
        if (narrow != _narrow)
        {
            _narrow = narrow;
            _stepsOpen = false;
            ShowNarrow();
        }
    }

    /// <summary>La largeur que le contenu de la bande ne dépasse pas.</summary>
    internal const double BandWidth = 980;

    /// <summary>La place du pourcentage du zoom au bout de la bande : son bouton et son écart.</summary>
    internal const double ZoomChipRoom = 72;

    /// <summary>La bande a moins de <see cref="NarrowBand"/> points de large.</summary>
    private bool _narrowBand;

    /// <summary>La bande est étroite, hors séance : l'étape, son échéance et les boutons tiennent sur une ligne (rangée 41C).</summary>
    private bool _narrow;

    /// <summary>Dans la bande étroite, la frise des étapes est dépliée au-dessus de la ligne.</summary>
    private bool _stepsOpen;

    /// <summary>Le texte garde au moins cette largeur avant que les boutons passent dessous : celle de « J14 · … ».</summary>
    internal const double NarrowStatusWidth = 96;

    /// <summary>
    /// Dans la bande étroite, la frise laisse sa place à « J1 · 2 j de retard », un bouton qui la déplie au-dessus de la ligne ;
    /// « Valider la révision J1 » se dit « Valider J1 ». Les autres états (note, rappel, archivée) gardent leur texte.
    /// </summary>
    private void ShowNarrow()
    {
        var steps = !_narrow || _stepsOpen;
        StepsHolder.Visibility = steps ? Visibility.Visible : Visibility.Collapsed;
        DockPanel.SetDock(StepsHolder, _narrow ? Dock.Top : Dock.Left);
        StepsHolder.Margin = new Thickness(0, 0, 0, _narrow ? 8 : 0);
        StatusColumn.Margin = new Thickness(_narrow ? 0 : 16, 0, 0, 0);
        StepsToggle.Visibility = _narrow && DataContext is ReviewBarViewModel { ShowsCycle: true, ShowsSteps: true } ? Visibility.Visible : Visibility.Collapsed;
        CycleLines.Visibility = StepsToggle.Visibility == Visibility.Visible ? Visibility.Collapsed : CycleLinesShown;
        AnswersHolder.Visibility = CycleLinesShown;
        ValidateText.Visibility = _narrow ? Visibility.Collapsed : Visibility.Visible;
        ValidateShortText.Visibility = _narrow ? Visibility.Visible : Visibility.Collapsed;
        // Ce qui remplace « Valider » ne doit pas être plus large que lui : la bande ne bouge pas quand on valide (rangée 27A).
        DoneText.Visibility = _narrow ? Visibility.Collapsed : Visibility.Visible;
        DoneShortText.Visibility = _narrow ? Visibility.Visible : Visibility.Collapsed;
        Layout.MainMinWidth = _narrow ? NarrowStatusWidth : WideStatusWidth;
        // Les boutons se resserrent un peu : « J1 · 2 j de retard » tient en entier à 470 points.
        foreach (var button in new Button[] { ForgotButton, ValidateButton })
        {
            if (_narrow)
            {
                button.Padding = new Thickness(NarrowButtonPadding, 0, NarrowButtonPadding, 0);
            }
            else
            {
                button.ClearValue(PaddingProperty);
            }
        }
        System.Windows.Automation.AutomationProperties.SetItemStatus(StepsToggle, _stepsOpen ? ReviewText.Steps : string.Empty);
    }

    /// <summary>Les deux lignes de l'étape se montrent quand la barre suit un cycle.</summary>
    private Visibility CycleLinesShown => DataContext is ReviewBarViewModel { ShowsCycle: true } ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>La marge intérieure des boutons de la bande étroite, de chaque côté.</summary>
    internal const double NarrowButtonPadding = 10;

    /// <summary>La largeur que le texte garde dans la bande large, avant que les boutons passent dessous.</summary>
    internal const double WideStatusWidth = 400;

    /// <summary>« J1 · 2 j de retard » : déplie la frise des étapes, ou la replie.</summary>
    private void OnStepsToggle(object sender, RoutedEventArgs e)
    {
        _stepsOpen = !_stepsOpen;
        ShowNarrow();
    }

    /// <summary>La bulle garde au moins cette marge avec les bords de la bande.</summary>
    internal const double TipMargin = 8;

    /// <summary>La bulle ne s'élargit pas au-delà : deux phrases, sur quelques lignes.</summary>
    internal const double TipWidest = 420;

    private void OnLayoutForTip(object? sender, EventArgs e) => PlaceTip();

    /// <summary>
    /// Pose la bulle au-dessus de « Valider » : son bord droit sur celui du bouton (dans la bande), sa pointe sur son milieu ;
    /// à l'étroit, elle se resserre pour tenir entre les bords.
    /// </summary>
    internal void PlaceTip()
    {
        var layer = TipLayer.ActualWidth;
        if (layer <= 0 || !ValidateSlot.IsVisible)
        {
            return;
        }
        var slotRight = ValidateSlot.TranslatePoint(new Point(ValidateSlot.ActualWidth, 0), TipLayer).X;
        var right = Math.Clamp(layer - slotRight, TipMargin, Math.Max(TipMargin, layer - TipMargin));
        var widest = Math.Clamp(layer - right - TipMargin, 0, TipWidest);
        var center = slotRight - (ValidateSlot.ActualWidth / 2);
        // Les valeurs ne changent qu'au changement : la mise en page suivante ne repart pas pour rien.
        if (Canvas.GetRight(ReviewTip) is var was && !was.Equals(right))
        {
            Canvas.SetRight(ReviewTip, right);
        }
        if (!ReviewTip.MaxWidth.Equals(widest))
        {
            ReviewTip.MaxWidth = widest;
        }
        var offset = layer - right - center;
        if (!ReviewTip.PointerOffset.Equals(offset))
        {
            ReviewTip.PointerOffset = offset;
        }
    }

    /// <summary>En deçà de cette largeur, « Reporter » passe dans « ⋯ ».</summary>
    internal const double NarrowBand = 560;

    /// <summary>« Valider » était à cette place : le second clic d'un double-clic n'y appuie sur rien.</summary>
    private void OnArchivedActionsMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        e.Handled = DataContext is ReviewBarViewModel bar && bar.IgnoresClick(e.ClickCount);

    /// <summary>« Reporter » et « ⋯ » ouvrent leur menu au-dessus du bouton, la barre étant en bas ; le clavier y entre.</summary>
    private void OnMenuButton(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        _menuButton = button;
        ZoomInMore.Visibility = _narrowBand && ZoomChipHolder.Visibility == Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;
        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.Placement = PlacementMode.Top;
        button.ContextMenu.IsOpen = true;
    }

    /// <summary>Le pourcentage de la bande, ou « Zoom et papier… » dans « ⋯ » : le volet du zoom de la fiche s'ouvre au-dessus.</summary>
    private void OnZoomChip(object sender, RoutedEventArgs e)
    {
        DependencyObject? above = this;
        while (above is not null and not SheetPage)
        {
            above = System.Windows.Media.VisualTreeHelper.GetParent(above);
        }
        (above as SheetPage)?.OpenZoomFlyout(ReferenceEquals(sender, ZoomChip) ? ZoomChip : MoreButton);
    }

    /// <summary>Le champ de date prend le focus dès qu'il paraît, et le rend quand il se referme.</summary>
    private void OnDayFormVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if ((bool)e.NewValue)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () => ChosenDay.Focus());
        }
        else
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, GiveFocusBack);
        }
    }

    /// <summary>Un refus laisse le champ ouvert : la date reprend le focus, que son bouton a perdu le temps de l'essai.</summary>
    private void OnErrorVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if ((bool)e.NewValue && DayForm.IsVisible)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
            {
                if (KeyboardFocus.IsLost() || DayForm.IsKeyboardFocusWithin)
                {
                    ChosenDay.Focus();
                }
            });
        }
    }

    /// <summary>Le focus resté dans le champ revient au bouton qui l'a ouvert ; archivée par cette révision, la barre n'a plus que la remise en révision.</summary>
    private void GiveFocusBack()
    {
        if (!IsVisible || !KeyboardFocus.IsLost())
        {
            return;
        }
        var opener = _menuButton ?? MoreButton;
        (opener.IsVisible ? opener : RestartArchived).Focus();
    }
}
