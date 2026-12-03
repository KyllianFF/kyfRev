using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Reading;

/// <remarks>
/// L'indice quand on hésite (rangée 39 : la 39C, avec les paliers de la 39B ; mise en forme de la rangée 43B). « Hésitant »
/// ne dévoile plus le trou : la bulle reste posée et change de titre ; les trois réponses s'en vont, et paraissent une part
/// des lettres de chaque mot dans de petites pilules (<see cref="HoleHint"/>), un champ, le clavier dedans, puis « Plus
/// d'indice » et « Voir » côte à côte. Entrée compare comme « L'écrire » ; Échap ou « Voir » affiche le trou. C'est dit
/// « hésitant » quoi qu'il arrive, et la dernière ligne le rappelle avec le palier. Une zone d'image n'a pas d'indice :
/// « Hésitant » l'affiche, comme avant.
/// </remarks>
internal sealed partial class SheetDocumentViewer
{
    /// <summary>La largeur d'une case de lettre de l'indice.</summary>
    private const double HintCellWidth = 14;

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
        var letters = new WrapPanel { Margin = new Thickness(0, 8, 0, 4) };
        AutomationProperties.SetLiveSetting(letters, AutomationLiveSetting.Polite);
        var box = new TextBox { MinHeight = 36, Margin = new Thickness(0, 0, 0, 8) };
        AutomationProperties.SetName(box, ConfidenceText.HintField);
        box.PreviewKeyDown += OnHintKey;
        var more = AskButton(ConfidenceText.MoreHint, "Kyf.Button", string.Empty, MoreHint, ConfidenceText.MoreHintName);
        more.Tag = ConfidenceText.MoreHintKey;
        var see = AskButton(ConfidenceText.HintSee, "Kyf.Button", string.Empty, () => Say(hole, Domain.Reviews.ReviewConfidence.Hesitant), ConfidenceText.SeeName);
        see.Tag = ConfidenceText.SeeKey;
        var row = EqualRow(0, 8, more, see);
        // La bulle change de titre au lieu de s'allonger : la question et ses trois réponses laissent la place à l'indice. La
        // ligne du bas, la dernière de la carte, dit le palier et ce qui est noté.
        ((TextBlock)content.Children[0]).Text = ConfidenceText.HintTitle;
        content.Children[1].Visibility = Visibility.Collapsed;
        var keys = (TextBlock)content.Children[^1];
        var at = content.Children.Count - 1;
        foreach (var part in new UIElement[] { letters, box, row })
        {
            content.Children.Insert(at++, part);
        }
        _hint = new HintState(hole, box, letters, more, keys);
        ShowHint(_hint);
        // Plus haute, la bulle se repose : sous le trou, ou au-dessus s'il n'y a plus la place.
        bubble.UpdateLayout();
        PlaceAsk();
        FocusHint(popup, box);
    }

    /// <summary>« Plus d'indice » (ou ↓) : le palier suivant ajoute des lettres ; au dernier, ↓ affiche le trou, comme « Voir ».</summary>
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

    /// <summary>Montre le palier de l'indice : ses lettres dans leurs pilules, et le palier sur la dernière ligne.</summary>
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
            word.Children.Add(sign.IsLetter ? LetterCell(sign, hint.Hole.PassageId is not null) : Punctuation(sign.Sign));
        }
        // Au dernier palier il n'y a plus d'indice à donner : il reste « Voir ».
        hint.More.IsEnabled = hint.Tier < HoleHint.Tiers - 1;
        hint.Keys.Text = ConfidenceText.HintStatusOf(hint.Tier + 1, HoleHint.Tiers);
        AutomationProperties.SetName(hint.Letters, ConfidenceText.HintSpokenOf(hint.Tier + 1, HoleHint.Tiers, HoleHint.Written(signs)));
    }

    /// <summary>
    /// Une lettre de l'indice dans sa petite pilule : pleine, de la teinte de son trou, tant qu'elle est cachée ; un simple
    /// contour autour de la lettre une fois montrée. Rien ne tient à la couleur seule : la lettre se lit, ou n'y est pas.
    /// </summary>
    private static Border LetterCell(HintSign sign, bool passage)
    {
        var cell = new Border { Width = HintCellWidth, Height = 22, Margin = new Thickness(0, 0, 3, 0), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6) };
        if (sign.Shown)
        {
            var letter = new TextBlock { Text = sign.Sign.ToString(), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, LineHeight = double.NaN };
            letter.SetResourceReference(TextBlock.FontFamilyProperty, "Kyf.Font.Code");
            cell.Child = letter;
            cell.SetResourceReference(Border.BorderBrushProperty, "Kyf.Brush.Divider");
        }
        else
        {
            cell.SetResourceReference(Border.BackgroundProperty, passage ? "Kyf.Brush.PillPassageBackground" : "Kyf.Brush.PillSheetBackground");
            cell.SetResourceReference(Border.BorderBrushProperty, passage ? "Kyf.Brush.Highlight" : "Kyf.Brush.Selection");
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
