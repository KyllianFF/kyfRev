using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Reading;

/// <remarks>
/// L'indice quand on hésite (rangée 39 : la 39C, avec les paliers de la 39B). « Hésitant » ne dévoile plus le trou : la bulle
/// reste posée, et s'y ajoutent « Indice : », une part des lettres de chaque mot dans leurs cases (<see cref="HoleHint"/>),
/// « Plus d'indice » avec le palier (« 1 / 3 »), puis un champ, le clavier dedans. Entrée compare comme « L'écrire » ; Échap,
/// ou « Voir » au dernier palier, affiche le trou. C'est dit « hésitant » quoi qu'il arrive. Une zone d'image n'a pas d'indice :
/// « Hésitant » l'affiche, comme avant.
/// </remarks>
internal sealed partial class SheetDocumentViewer
{
    /// <summary>La largeur d'une case de lettre de l'indice.</summary>
    private const double HintCellWidth = 11;

    /// <summary>« Hésitant » sur le trou de la bulle : l'indice et le champ s'y ajoutent ; une zone d'image s'affiche.</summary>
    internal void Hesitate(TextHole hole)
    {
        ArgumentNullException.ThrowIfNull(hole);
        if (hole.IsZone || _ask is not { Child: FrameworkElement bubble } popup || _askContent is not { } content || !ReferenceEquals(AskedHole, hole))
        {
            Say(hole, Domain.Reviews.ReviewConfidence.Hesitant);
            return;
        }
        if (_hint is { } open)
        {
            FocusHint(popup, open.Box);
            return;
        }
        var title = new TextBlock { Text = ConfidenceText.HintTitle, Margin = new Thickness(0, 0, 0, 6) };
        title.SetResourceReference(StyleProperty, "Kyf.Text.Caption");
        var letters = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        AutomationProperties.SetLiveSetting(letters, AutomationLiveSetting.Polite);
        var more = new Button { MinHeight = 32, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 10, 0) };
        more.SetResourceReference(StyleProperty, "Kyf.Button");
        more.Click += (_, _) => MoreHint();
        var count = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        count.SetResourceReference(StyleProperty, "Kyf.Text.Caption");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8), Children = { more, count } };
        var box = new TextBox { MinHeight = 36, Margin = new Thickness(0, 0, 0, 8) };
        AutomationProperties.SetName(box, ConfidenceText.HintField);
        box.PreviewKeyDown += OnHintKey;
        var rule = new Border { Height = 1, Margin = new Thickness(0, 2, 0, 10) };
        rule.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.Divider");
        // La ligne des touches est la dernière de la carte : l'indice se pose juste avant elle, et elle dit les siennes.
        var keys = (TextBlock)content.Children[^1];
        var at = content.Children.Count - 1;
        foreach (var part in new UIElement[] { rule, title, letters, row, box })
        {
            content.Children.Insert(at++, part);
        }
        MarkChosen(content);
        _hint = new HintState(hole, box, letters, more, count, keys);
        ShowHint(_hint);
        // Plus haute, la bulle se repose : sous le trou, ou au-dessus s'il n'y a plus la place.
        bubble.UpdateLayout();
        PlaceAsk();
        FocusHint(popup, box);
    }

    /// <summary>« Plus d'indice » (ou ↓) : le palier suivant ajoute des lettres ; au dernier, « Voir » affiche le trou.</summary>
    internal void MoreHint()
    {
        if (_hint is not { } hint)
        {
            return;
        }
        if (hint.Tier >= HoleHint.Tiers - 1)
        {
            Say(hint.Hole, Domain.Reviews.ReviewConfidence.Hesitant);
            return;
        }
        hint.Tier++;
        ShowHint(hint);
        if (_ask is { Child: FrameworkElement bubble } popup)
        {
            bubble.UpdateLayout();
            PlaceAsk();
            FocusHint(popup, hint.Box);
        }
    }

    /// <summary>Entrée dans le champ de l'indice : la réponse est comparée, notée « hésitant », et le trou s'affiche.</summary>
    internal void SubmitHint()
    {
        if (_hint is not { } hint || Holes is not { } holes)
        {
            return;
        }
        var typed = hint.Box.Text;
        CloseAsk(refocus: true);
        holes.Answer(hint.Hole, typed, withHint: true);
        ShowHole(_built?.Layer.ElementAt(hint.Hole.Start));
    }

    private IReadOnlyList<HintSign> HintOf(HintState hint) => HoleHint.Of(hint.Hole.Expected, hint.Hole.Key, HintDay(), hint.Tier);

    /// <summary>Montre le palier de l'indice : ses lettres dans leurs cases, le bouton et le compte.</summary>
    private void ShowHint(HintState hint)
    {
        var signs = HintOf(hint);
        hint.Letters.Children.Clear();
        StackPanel? word = null;
        foreach (var sign in signs)
        {
            if (!sign.IsLetter && char.IsWhiteSpace(sign.Sign))
            {
                // Entre deux mots : l'indice revient à la ligne là, jamais au milieu d'un mot.
                word = null;
                hint.Letters.Children.Add(new Border { Width = 8 });
                continue;
            }
            if (word is null)
            {
                word = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
                hint.Letters.Children.Add(word);
            }
            word.Children.Add(sign.IsLetter ? LetterCell(sign) : Punctuation(sign.Sign));
        }
        var last = hint.Tier >= HoleHint.Tiers - 1;
        hint.More.Content = last ? ConfidenceText.HintSee : $"+ {ConfidenceText.MoreHint}  ↓";
        AutomationProperties.SetName(hint.More, last ? ConfidenceText.SeeName : ConfidenceText.MoreHintName);
        hint.Count.Text = ConfidenceText.HintCountOf(hint.Tier + 1, HoleHint.Tiers);
        hint.Keys.Text = last ? ConfidenceText.LastHintKeys : ConfidenceText.HintKeys;
        AutomationProperties.SetName(hint.Letters, ConfidenceText.HintSpokenOf(hint.Tier + 1, HoleHint.Tiers, HoleHint.Written(signs)));
    }

    /// <summary>Une case de lettre : la lettre si elle se voit, vide sinon ; toutes soulignées, rien ne tient à la couleur seule.</summary>
    private static Border LetterCell(HintSign sign)
    {
        var cell = new Border { Width = HintCellWidth, Height = 20, Margin = new Thickness(0, 0, 2, 0), BorderThickness = new Thickness(0, 0, 0, 1.5), CornerRadius = new CornerRadius(2, 2, 0, 0) };
        if (sign.Shown)
        {
            var letter = new TextBlock { Text = sign.Sign.ToString(), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, LineHeight = double.NaN };
            letter.SetResourceReference(TextBlock.FontFamilyProperty, "Kyf.Font.Code");
            cell.Child = letter;
            cell.SetResourceReference(Border.BorderBrushProperty, "Kyf.Brush.Text");
        }
        else
        {
            cell.SetResourceReference(Border.BackgroundProperty, "Kyf.Brush.SurfaceAlt");
            cell.SetResourceReference(Border.BorderBrushProperty, "Kyf.Brush.TextSecondary");
        }
        return cell;
    }

    /// <summary>Une apostrophe, un trait d'union, une ponctuation : écrits tels quels, sans case.</summary>
    private static TextBlock Punctuation(char sign)
    {
        var text = new TextBlock { Text = sign.ToString(), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 2, 0), LineHeight = double.NaN };
        text.SetResourceReference(TextBlock.FontFamilyProperty, "Kyf.Font.Code");
        return text;
    }

    /// <summary>« Hésitant » reste marqué dans la bulle : c'est ce qui a été dit.</summary>
    private static void MarkChosen(StackPanel content)
    {
        if (content.Children.OfType<WrapPanel>().FirstOrDefault() is { } answers
            && answers.Children.OfType<Button>().FirstOrDefault(button => Equals(button.Content, ConfidenceText.Hesitant)) is { } chosen)
        {
            chosen.BorderThickness = new Thickness(2);
            chosen.SetResourceReference(Control.BorderBrushProperty, "Kyf.Brush.Focus");
        }
    }

    /// <summary>Entrée compare, ↓ donne plus d'indice, Échap affiche le trou ; le reste s'écrit.</summary>
    private void OnHintKey(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None && e.Key != Key.Down)
        {
            return;
        }
        switch (e.Key)
        {
            case Key.Enter:
                e.Handled = true;
                SubmitHint();
                break;
            case Key.Down:
                e.Handled = true;
                MoreHint();
                break;
            case Key.Escape when _hint is { } hint:
                e.Handled = true;
                Say(hint.Hole, Domain.Reviews.ReviewConfidence.Hesitant);
                break;
        }
    }

    /// <summary>
    /// Le clavier va au champ de l'indice. La bulle est une fenêtre flottante, que Windows ne rend pas toujours active : le
    /// clavier reste alors sur le texte, qui passe la frappe au champ (<see cref="TypeInHint"/>, <see cref="KeyInHint"/>).
    /// </summary>
    private void FocusHint(Popup popup, TextBox box) =>
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (ReferenceEquals(_ask, popup) && _hint?.Box == box && !box.Focus() && !IsKeyboardFocusWithin)
            {
                Focus();
            }
        });

    /// <summary>
    /// La frappe arrivée au texte pendant que l'indice est ouvert (le clavier n'a pas pu aller dans la bulle) : elle va au champ
    /// de l'indice. Rend vrai si elle y est allée.
    /// </summary>
    private bool TypeInHint(string text)
    {
        if (_hint is not { } hint || text is not [var first, ..] || char.IsControl(first))
        {
            return false;
        }
        hint.Box.SelectedText = text;
        hint.Box.CaretIndex = hint.Box.SelectionStart + hint.Box.SelectionLength;
        hint.Box.SelectionLength = 0;
        return true;
    }

    /// <summary>Les touches arrivées au texte pendant que l'indice est ouvert : Entrée, ↓, Échap, et l'effacement.</summary>
    private bool KeyInHint(KeyEventArgs e)
    {
        if (_hint is not { } hint || e.OriginalSource is TextBoxBase)
        {
            return false;
        }
        switch (e.Key)
        {
            case Key.Enter:
                SubmitHint();
                return true;
            case Key.Down:
                MoreHint();
                return true;
            case Key.Escape:
                Say(hint.Hole, Domain.Reviews.ReviewConfidence.Hesitant);
                return true;
            case Key.Back when hint.Box.Text.Length > 0:
                hint.Box.Text = hint.Box.Text[..^1];
                hint.Box.CaretIndex = hint.Box.Text.Length;
                return true;
            default:
                return false;
        }
    }
}
