namespace KyfRev.Domain.Reviews;

/// <summary>Un examen qui couvre une fiche : le coffre sait lesquels, par le dossier de la fiche.</summary>
/// <param name="Name">Son nom.</param>
/// <param name="Day">Son jour.</param>
public readonly record struct ExamDate(string Name, DateOnly Day);

/// <summary>
/// La veille d'un examen, pour une fiche dont le cycle est terminé : elle y revient une dernière fois. Rien n'est inscrit
/// d'avance ; <see cref="Tracking.EveFor"/> la déduit de l'examen et de l'historique.
/// </summary>
/// <param name="Day">La veille.</param>
/// <param name="ExamName">Le nom de l'examen.</param>
public sealed record ExamEve(DateOnly Day, string ExamName)
{
    /// <summary>L'étape montrée, et inscrite dans l'historique quand elle est validée.</summary>
    public const string Label = "Veille";

    /// <summary>
    /// Les veilles qui suivent le jour <paramref name="seen"/>, si la fiche est revue à chacune : une par examen, une seule
    /// pour deux examens du même jour.
    /// </summary>
    public static IEnumerable<ExamEve> After(DateOnly seen, IReadOnlyList<ExamDate> exams)
    {
        ArgumentNullException.ThrowIfNull(exams);
        return Following();

        IEnumerable<ExamEve> Following()
        {
            while (First(exams, seen, seen) is { } eve)
            {
                yield return eve;
                seen = eve.Day;
            }
        }
    }

    /// <summary>
    /// La veille du premier examen du jour <paramref name="today"/> ou à venir, si elle tombe après la dernière fois que la
    /// fiche a été vue.
    /// </summary>
    internal static ExamEve? First(IReadOnlyList<ExamDate> exams, DateOnly seen, DateOnly today) =>
        exams
            .Where(exam => exam.Day >= today && exam.Day > seen)
            .Select(exam => new ExamEve(exam.Day.AddDays(-1), exam.Name))
            .Where(eve => eve.Day > seen)
            .MinBy(eve => eve.Day);
}
