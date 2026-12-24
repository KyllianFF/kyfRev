using System.Collections.Immutable;
using KyfRev.Domain.Calendar;

namespace KyfRev.Domain.Reviews;

/// <summary>
/// Le cycle en cours : un passage complet de J0 à la dernière étape.
/// </summary>
/// <param name="Number">Numéro du cycle, à partir de 1.</param>
/// <param name="Sequence">
/// Copie de la séquence au démarrage du cycle : modifier la séquence dans les réglages ne
/// touche pas un cycle en cours.
/// </param>
/// <param name="StartedOn">Jour du J0 de ce cycle.</param>
/// <param name="Step">Index de l'étape attendue, c'est-à-dire la prochaine à valider.</param>
/// <param name="DueDate">Échéance de l'étape attendue.</param>
/// <param name="LastReview">Jour de la dernière révision validée.</param>
/// <param name="SuspendedOn">
/// Jour où l'élément a été suspendu ; rien s'il ne l'est pas. Suspendu, il garde son étape et son échéance, mais ne se
/// présente plus à réviser tant qu'il n'est pas repris.
/// </param>
/// <param name="IsNote">
/// L'élément est une simple note, tenue hors des révisions : il est suspendu, sans attendre d'être repris. Il n'apparaît
/// pas parmi les éléments suspendus ; « Mettre en révision » l'en sort.
/// </param>
public sealed record Cycle(
    int Number,
    ReviewSequence Sequence,
    DateOnly StartedOn,
    int Step,
    DateOnly DueDate,
    DateOnly LastReview,
    DateOnly? SuspendedOn = null,
    bool IsNote = false)
{
    /// <summary>« J7 » si l'étape attendue est J7.</summary>
    public string StepLabel => Sequence.Label(Step);

    /// <summary>Jours de retard au jour donné (0 si l'échéance n'est pas dépassée).</summary>
    public int DaysLate(DateOnly day) => Math.Max(CivilCalendar.DaysBetween(DueDate, day), 0);

    /// <summary>
    /// Étapes suivantes qui tomberont jusqu'au <paramref name="until"/> inclus si chaque
    /// révision est faite le jour de son échéance (une échéance dépassée : le jour même), comme
    /// le prévoit la règle D7. L'étape attendue n'en fait pas partie, et rien ne vient après la
    /// dernière (le cycle se termine), sauf la veille des examens. Sert à prévoir la charge (D27).
    /// </summary>
    /// <param name="day">Aujourd'hui.</param>
    /// <param name="until">Le dernier jour à prévoir.</param>
    /// <param name="exams">Les examens qui couvrent l'élément : aucune étape ne dépasse la veille du suivant.</param>
    /// <param name="comesBack">Son cycle terminé, l'élément revient la veille des examens : une fiche, pas un passage.</param>
    public ImmutableArray<ProjectedStep> ProjectedSteps(DateOnly day, DateOnly until, IReadOnlyList<ExamDate>? exams = null, bool comesBack = false)
    {
        exams ??= [];
        var date = DueDate > day ? DueDate : day;
        var projected = ImmutableArray.CreateBuilder<ProjectedStep>();
        for (var step = Step + 1; step <= Sequence.LastStep; step++)
        {
            if (!CivilCalendar.TryAddDays(date, Sequence.IntervalBefore(step), out var next))
            {
                return projected.ToImmutable();
            }
            date = Tracking.Capped(next, date, LimitAfter(date, exams));
            if (date > until)
            {
                return projected.ToImmutable();
            }
            projected.Add(new ProjectedStep(date, step));
        }
        if (comesBack)
        {
            projected.AddRange(ExamEve.After(date, exams)
                .TakeWhile(eve => eve.Day <= until)
                .Select(eve => new ProjectedStep(eve.Day, Sequence.LastStep + 1, IsExamEve: true)));
        }
        return projected.ToImmutable();
    }

    /// <summary>« J7 », ou « Veille » : le nom d'une étape projetée.</summary>
    public string LabelOf(ProjectedStep projected) => projected.IsExamEve ? ExamEve.Label : Sequence.Label(projected.Step);

    /// <summary>La veille du premier examen après ce jour : la limite de l'étape qui suit une révision faite ce jour-là.</summary>
    private static DateOnly? LimitAfter(DateOnly reviewed, IReadOnlyList<ExamDate> exams) =>
        exams.Where(exam => exam.Day > reviewed).Select(exam => (DateOnly?)exam.Day.AddDays(-1)).Min();
}

/// <summary>Étape projetée : la date à laquelle elle tombera et son index dans la séquence.</summary>
/// <param name="Date">Le jour.</param>
/// <param name="Step">Son index ; celui d'une veille d'examen vient après la dernière étape, et n'a pas de nom dans la séquence.</param>
/// <param name="IsExamEve">C'est la veille d'un examen, le cycle terminé (voir <see cref="Cycle.LabelOf"/>).</param>
public readonly record struct ProjectedStep(DateOnly Date, int Step, bool IsExamEve = false);

/// <summary>Nombre de cycles commencés, terminés et interrompus d'un élément.</summary>
public readonly record struct CycleCounters(int Started, int Completed, int Interrupted);
