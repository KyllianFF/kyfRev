using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Une ligne du tableau « Sûr ou hésitant, avant de voir ».</summary>
/// <param name="Row">Son rang, à partir de 0.</param>
/// <param name="Label">« Sûr » ou « Hésitant ».</param>
/// <param name="Found">« 91 % », ou « — ».</param>
/// <param name="Forgotten">« 9 % », ou « — ».</param>
/// <param name="Reviews">« 118 ».</param>
/// <param name="IsEnough">Assez de révisions pour un chiffre.</param>
public sealed record CalibrationLine(int Row, string Label, string Found, string Forgotten, string Reviews, bool IsEnough)
{
    /// <summary>Pas de chiffre : trop peu de révisions.</summary>
    public bool IsTooFew => !IsEnough;
}

/// <summary>Un élément oublié alors qu'on était sûr : son nom, ce qu'il est, et quand.</summary>
/// <param name="Title">Le titre d'une fiche, le texte d'un passage, le terme d'une définition.</param>
/// <param name="When">« J7, le 21 nov. ».</param>
public sealed record SurprisedLine(string Title, string When)
{
    /// <summary>Ce que lit le lecteur d'écran.</summary>
    public string Spoken => $"{Title}, {When}";
}

/// <summary>
/// La carte « Sûr ou hésitant, avant de voir » (rangée 32D), à côté de « Ce qui reste à chaque étape » : sur la même période,
/// la part retrouvée quand on s'est dit sûr, et quand on s'est dit hésitant, avec le même seuil de 20 révisions ; puis les
/// éléments oubliés alors qu'on était sûr. Elle ne se montre qu'une fois la question posée au moins une fois.
/// </summary>
public sealed partial class CalibrationViewModel : ObservableObject
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private ReviewHistory? _history;

    /// <summary>La période, en semaines : celle de « Ce qui reste à chaque étape ».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Intro), nameof(TableName))]
    public partial int Weeks { get; set; } = Retention.DefaultWeeks;

    /// <summary>« Sur 12 semaines, les révisions où vous l'avez dit. ».</summary>
    public string Intro => ConfidenceText.IntroOf(Weeks);

    /// <summary>Ce que dit le lecteur d'écran du tableau.</summary>
    public string TableName => ConfidenceText.TableNameOf(Weeks);

    /// <summary>Les deux lignes, sûr puis hésitant.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CalibrationLine> Lines { get; private set; } = [];

    /// <summary>« Quand vous êtes sûr, vous retrouvez 9 fois sur 10. Hésitant, 6 fois sur 10. ».</summary>
    [ObservableProperty]
    public partial string Headline { get; private set; } = string.Empty;

    /// <summary>La question a été posée au moins une fois sur la période : la carte se montre.</summary>
    [ObservableProperty]
    public partial bool HasAny { get; private set; }

    /// <summary>Les éléments oubliés alors qu'on était sûr, du plus récent au plus ancien.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSurprised), nameof(SurprisedText))]
    public partial IReadOnlyList<SurprisedLine> Surprised { get; private set; } = [];

    /// <summary>Au moins un élément oublié alors qu'on était sûr.</summary>
    public bool HasSurprised => Surprised.Count > 0;

    /// <summary>« 11 éléments ».</summary>
    public string SurprisedText => ConfidenceText.ItemsOf(Surprised.Count);

    /// <summary>La liste des éléments oubliés alors qu'on était sûr est ouverte.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SeeLabel))]
    public partial bool IsShowingSurprised { get; private set; }

    /// <summary>« Voir », ou « Masquer » la liste ouverte.</summary>
    public string SeeLabel => IsShowingSurprised ? ConfidenceText.Hide : ConfidenceText.See;

    /// <summary>Montre l'historique <paramref name="history"/>.</summary>
    public void Show(ReviewHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        _history = history;
        Update();
    }

    /// <summary>Oublie l'historique : la carte se cache, la liste se referme.</summary>
    public void Forget()
    {
        _history = null;
        Weeks = Retention.DefaultWeeks;
        Lines = [];
        Headline = string.Empty;
        HasAny = false;
        Surprised = [];
        IsShowingSurprised = false;
    }

    partial void OnWeeksChanged(int value) => Update();

    /// <summary>« Voir » : la liste s'ouvre ; « Masquer » : elle se referme.</summary>
    [RelayCommand]
    private void ToggleSurprised() => IsShowingSurprised = !IsShowingSurprised && HasSurprised;

    private void Update()
    {
        if (_history is not { } history)
        {
            return;
        }
        var table = Calibration.Of(history, Weeks);
        HasAny = table.HasAny;
        Lines = [LineOf(0, ConfidenceText.Sure, table.Sure), LineOf(1, ConfidenceText.Hesitant, table.Hesitant)];
        Headline = ConfidenceText.HeadlineOf(table.Sure.IsEnough ? table.Sure.FoundShare : null, table.Hesitant.IsEnough ? table.Hesitant.FoundShare : null);
        Surprised = [.. table.SureButForgotten.Select(entry => new SurprisedLine(entry.Item.Title, ConfidenceText.WhenOf(entry.Last.Step, entry.Last.Day)))];
        IsShowingSurprised = IsShowingSurprised && HasSurprised;
    }

    private static CalibrationLine LineOf(int row, string label, CalibrationRow counts)
    {
        var reviews = counts.Total.ToString(French);
        if (!counts.IsEnough)
        {
            return new CalibrationLine(row, label, StatisticsText.None, StatisticsText.None, reviews, false);
        }
        var forgotten = RetentionViewModel.PercentOf(counts.Forgotten, counts.Total);
        return new CalibrationLine(row, label, StatisticsText.PercentOf(100 - forgotten), StatisticsText.PercentOf(forgotten), reviews, true);
    }
}
