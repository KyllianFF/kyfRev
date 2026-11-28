using KyfRev.Application.Model;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>Les mots du rappel du jour (rangée 32E) : le nombre, jamais un titre de fiche ni un dossier.</summary>
public static class DailyReminderText
{
    /// <summary>« Rappel du jour ».</summary>
    public const string Title = "Rappel du jour";

    /// <summary>Ce que fait le rappel.</summary>
    public const string Help = "Une notification de Windows, une fois par jour au plus, s'il y a quelque chose à réviser : le nombre, jamais un titre de fiche. Coupé au départ.";

    /// <summary>Ce qu'il faut pour qu'il vienne : « … Ordinateur éteint à 8 h 30 : … ».</summary>
    public static string RunningOf(TimeOnly time) =>
        $"Il faut que kyfRev tourne, même réduit. Ordinateur éteint à {time.Hour} h {time.Minute:00} : le rappel vient au lancement suivant, le même jour.";

    /// <summary>Le nom du champ de l'heure.</summary>
    public const string TimeName = "Heure du rappel du jour";

    /// <summary>L'heure tapée ne se lit pas.</summary>
    public const string TimeError = "Une heure comme 08:30.";

    /// <summary>« 6 révisions aujourd'hui · 2 en retard ».</summary>
    public static string CountOf(int total, int late)
    {
        var reviews = total > 1 ? $"{total} révisions aujourd'hui" : "1 révision aujourd'hui";
        return late > 0 ? $"{reviews} · {late} en retard" : reviews;
    }

    /// <summary>La ligne sous le nombre.</summary>
    public const string OpenToday = "Un clic ouvre Aujourd'hui.";

    /// <summary>Le coffre chiffré est verrouillé : kyfRev ne lit pas le nombre.</summary>
    public const string LockedTitle = "Des révisions vous attendent aujourd'hui";

    /// <summary>La ligne sous le titre, coffre verrouillé.</summary>
    public const string LockedText = "Le coffre est verrouillé : ouvrez kyfRev pour les voir.";
}

/// <summary>Ce que kyfRev sait de la journée au moment du rappel.</summary>
public enum DayNewsKind
{
    /// <summary>Aucun coffre ouvert, ou il ne se lit pas : rien n'est dit, le rappel attend.</summary>
    Unknown,

    /// <summary>Le coffre chiffré est verrouillé : le nombre ne se lit pas.</summary>
    Locked,

    /// <summary>Le nombre est connu.</summary>
    Counted,
}

/// <summary>Ce que kyfRev sait de la journée.</summary>
/// <param name="Kind">Connu, verrouillé, ou inconnu.</param>
/// <param name="Due">Révisions dues aujourd'hui, retards compris.</param>
/// <param name="Late">Dont en retard.</param>
public sealed record DayNews(DayNewsKind Kind, int Due = 0, int Late = 0)
{
    /// <summary>Rien n'est connu.</summary>
    public static DayNews Unknown { get; } = new(DayNewsKind.Unknown);

    /// <summary>Le coffre est verrouillé.</summary>
    public static DayNews Locked { get; } = new(DayNewsKind.Locked);
}

/// <summary>Une bulle de Windows : son titre et sa ligne.</summary>
/// <param name="Title">« 6 révisions aujourd'hui · 2 en retard ».</param>
/// <param name="Text">« Un clic ouvre Aujourd'hui. ».</param>
public sealed record ReminderBubble(string Title, string Text);

/// <summary>
/// Le rappel du jour (rangée 32E) : à l'heure choisie, une fois par jour au plus, la bulle de l'icône de kyfRev dit combien de
/// révisions attendent ; rien s'il n'y a rien à réviser. Seulement quand kyfRev tourne : passé l'heure, il vient au lancement
/// suivant, le même jour. Coffre verrouillé, il dit seulement que des révisions attendent. Windows garde la main : « Ne pas
/// déranger » le retient, et ses paramètres de notifications le coupent.
/// </summary>
public sealed class DailyReminder
{
    private readonly MachineSettings _machine;
    private readonly TimeProvider _time;
    private readonly Func<DayNews> _read;
    private bool _checking;

    /// <summary>Le rappel, sur les préférences de cet ordinateur, l'horloge, et ce qui lit la journée (hors du fil de l'interface).</summary>
    public DailyReminder(MachineSettings machine, TimeProvider time, Func<DayNews> read)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(read);
        _machine = machine;
        _time = time;
        _read = read;
    }

    /// <summary>
    /// La bulle à montrer maintenant, s'il y en a une : l'heure est passée, rien n'a été dit aujourd'hui, et il y a quelque
    /// chose à réviser. Le jour est retenu dès que la journée est connue, même sans rien à dire ; inconnue, elle sera relue.
    /// </summary>
    public async Task<ReminderBubble?> CheckAsync()
    {
        var preferences = _machine.Current;
        var now = _time.GetLocalNow();
        var today = DateOnly.FromDateTime(now.DateTime);
        if (_checking || !preferences.DailyReminder || TimeOnly.FromDateTime(now.DateTime) < preferences.DailyReminderTime || preferences.DailyReminderDay == today)
        {
            return null;
        }
        _checking = true;
        try
        {
            var news = await Task.Run(_read).ConfigureAwait(true);
            if (news.Kind == DayNewsKind.Unknown)
            {
                return null;
            }
            _machine.Update(current => current with { DailyReminderDay = today });
            return news.Kind == DayNewsKind.Locked
                ? new ReminderBubble(DailyReminderText.LockedTitle, DailyReminderText.LockedText)
                : news.Due > 0 ? new ReminderBubble(DailyReminderText.CountOf(news.Due, news.Late), DailyReminderText.OpenToday) : null;
        }
        finally
        {
            _checking = false;
        }
    }

    /// <summary>Ce que dit un tableau de bord : les révisions dues aujourd'hui, retards compris.</summary>
    public static DayNews NewsOf(Dashboard dashboard)
    {
        ArgumentNullException.ThrowIfNull(dashboard);
        return new DayNews(DayNewsKind.Counted, dashboard.Overdue.Length + dashboard.Today.Length, dashboard.Overdue.Length);
    }
}
