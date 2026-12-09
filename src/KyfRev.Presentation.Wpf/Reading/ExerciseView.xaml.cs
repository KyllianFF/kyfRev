using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using KyfRev.Domain.Exercises;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Reading;

/// <summary>
/// Un bloc <c>exercice</c> dans le texte d'une fiche (rangée 33D) : un exemple et « Essayer » en lecture, l'énoncé du jour, ses
/// champs et sa correction en révision. Il garde la police et l'interligne de l'interface, et non ceux du texte autour.
/// </summary>
internal sealed partial class ExerciseView : UserControl
{
    /// <summary>En deçà de cette largeur, chaque champ passe sous son libellé.</summary>
    internal const double NarrowBelow = 480;

    /// <summary>À l'étroit : chaque champ passe sous son libellé.</summary>
    public static readonly DependencyProperty IsNarrowProperty = DependencyProperty.Register(nameof(IsNarrow), typeof(bool), typeof(ExerciseView), new PropertyMetadata(false, (view, _) => ((ExerciseView)view).PlaceScore()));

    /// <summary>Les morceaux d'un texte d'exercice, posés en lignes : une valeur en gras, un exposant en haut et plus petit.</summary>
    public static readonly DependencyProperty PartsProperty = DependencyProperty.RegisterAttached(
        "Parts", typeof(IEnumerable<ExercisePart>), typeof(ExerciseView), new PropertyMetadata(null, OnPartsChanged));

    public ExerciseView()
    {
        InitializeComponent();
        // Rien ne vient du texte autour : ni le pas d'un papier réglé, ni sa taille.
        TextBlock.SetLineHeight(this, double.NaN);
        TextBlock.SetLineStackingStrategy(this, LineStackingStrategy.MaxHeight);
        SetResourceReference(TextElement.FontFamilyProperty, "Kyf.Font.Ui");
        SetResourceReference(TextElement.ForegroundProperty, "Kyf.Brush.Text");
        FontSize = KyfRev.DesignSystem.Tokens.Typography.Body.Size;
        FontWeight = FontWeights.Normal;
        FontStyle = FontStyles.Normal;
        SizeChanged += (_, e) => IsNarrow = e.NewSize.Width < NarrowBelow;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    /// <inheritdoc cref="IsNarrowProperty"/>
    public bool IsNarrow
    {
        get => (bool)GetValue(IsNarrowProperty);
        set => SetValue(IsNarrowProperty, value);
    }

    /// <summary>Les morceaux posés dans <paramref name="element"/>.</summary>
    public static IEnumerable<ExercisePart>? GetParts(DependencyObject element) => (IEnumerable<ExercisePart>?)(element ?? throw new ArgumentNullException(nameof(element))).GetValue(PartsProperty);

    /// <summary>Pose des morceaux dans <paramref name="element"/>.</summary>
    public static void SetParts(DependencyObject element, IEnumerable<ExercisePart>? value) => (element ?? throw new ArgumentNullException(nameof(element))).SetValue(PartsProperty, value);

    /// <summary>Sur le papier (l'impression) : l'exemple reste, « Essayer » et sa note n'ont rien à faire.</summary>
    internal void ShowOnPaper() => ExampleRow.Visibility = Visibility.Collapsed;

    /// <summary>Le premier champ, pour y mettre le clavier.</summary>
    internal TextBox? FirstBox => FieldList.ItemContainerGenerator.ContainerFromIndex(0) is ContentPresenter presenter
        && presenter.ContentTemplate?.FindName("Box", presenter) is TextBox box ? box : null;

    /// <summary>
    /// La ligne d'action (rangée 43E) : les boutons, puis le score calé à droite ; à l'étroit, le score passe sous les boutons,
    /// qui prennent toute la largeur pour passer à la ligne au besoin.
    /// </summary>
    private void PlaceScore()
    {
        var narrow = IsNarrow;
        Grid.SetColumnSpan(Actions, narrow ? 2 : 1);
        Grid.SetRow(Score, narrow ? 1 : 0);
        Grid.SetColumn(Score, narrow ? 0 : 1);
        Grid.SetColumnSpan(Score, narrow ? 2 : 1);
        Score.TextAlignment = narrow ? TextAlignment.Left : TextAlignment.Right;
        Score.Margin = narrow ? new Thickness(0, 6, 0, 0) : new Thickness(12, 0, 0, 0);
    }

    /// <summary>Entrée dans un champ corrige, comme « Corriger ».</summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && e.OriginalSource is TextBox && DataContext is ExerciseViewModel exercise)
        {
            e.Handled = true;
            exercise.CorrectCommand.Execute(null);
        }
    }

    private static void OnPartsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBlock text)
        {
            return;
        }
        text.Inlines.Clear();
        foreach (var part in e.NewValue as IEnumerable<ExercisePart> ?? [])
        {
            Inline inline = part.Style switch
            {
                ExerciseStyle.Value => new Bold(new Run(part.Text)),
                ExerciseStyle.Superscript => new Run(part.Text) { BaselineAlignment = BaselineAlignment.Superscript, FontSize = KyfRev.DesignSystem.Tokens.Typography.Body.Size * 0.72 },
                _ => new Run(part.Text),
            };
            text.Inlines.Add(inline);
        }
    }
}
