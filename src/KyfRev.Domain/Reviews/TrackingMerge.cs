using System.Collections.Immutable;
using KyfRev.Domain.Calendar;

namespace KyfRev.Domain.Reviews;

/// <summary>
/// Deux suivis du même élément, écrits sur deux postes qui ne se voyaient pas (une copie de conflit d'un outil de
/// synchronisation) : leur réunion garde chaque événement des deux historiques une seule fois, dans l'ordre où ils ont eu
/// lieu, et l'étape attendue se recalcule depuis l'historique réuni. Rien n'est perdu : quand les deux histoires ne
/// s'accordent pas (un même cycle terminé sur les deux postes), il n'y a pas de réunion, et chaque suivi reste tel quel.
/// </summary>
public static class TrackingMerge
{
    /// <summary>La réunion de <paramref name="here"/> et de <paramref name="other"/>, ou rien si elle n'est pas sûre.</summary>
    /// <param name="here">Le suivi de ce poste.</param>
    /// <param name="other">Celui de la copie.</param>
    /// <param name="sequence">La séquence d'un cycle que ni l'un ni l'autre n'a en cours.</param>
    /// <param name="rules">Les règles des rappels ; rien pour un élément sans rappels.</param>
    public static Tracking? Merge(Tracking here, Tracking other, ReviewSequence sequence, ReminderRules? rules)
    {
        ArgumentNullException.ThrowIfNull(here);
        ArgumentNullException.ThrowIfNull(other);
        ArgumentNullException.ThrowIfNull(sequence);
        var history = Union(here.History, other.History);
        // L'un contient déjà l'autre : son état, calculé sur son poste (lissage et reports compris), fait foi.
        if (history.SequenceEqual(here.History))
        {
            return here;
        }
        if (history.SequenceEqual(other.History))
        {
            return WithFlagsOf(here, other);
        }
        return Replay(history, here, other, sequence, rules);
    }

    /// <summary>
    /// L'état de la copie, avec la suspension que ce poste a donnée au même cycle : une suspension n'est pas inscrite dans
    /// l'historique, et la copie ne pouvait pas la connaître.
    /// </summary>
    private static Tracking WithFlagsOf(Tracking here, Tracking other)
    {
        if (here.Cycle is not { } mine || other.Cycle is not { } theirs || mine.StartedOn != theirs.StartedOn
            || (mine.SuspendedOn, mine.IsNote) == (theirs.SuspendedOn, theirs.IsNote))
        {
            return other;
        }
        var flagged = Tracking.Restore(new ActiveState(theirs with { SuspendedOn = mine.SuspendedOn, IsNote = mine.IsNote }), other.Counters, other.History);
        return flagged.IsSuccess ? flagged.Tracking : other;
    }

    /// <summary>Les événements des deux historiques, chacun une fois, dans l'ordre de leurs instants (ceux d'ici d'abord, à égalité).</summary>
    public static ImmutableArray<TrackingEvent> Union(ImmutableArray<TrackingEvent> here, ImmutableArray<TrackingEvent> other)
    {
        var seen = new HashSet<TrackingEvent>(here);
        var all = here.Select((item, index) => (Event: item, Rank: index)).ToList();
        all.AddRange(other.Where(seen.Add).Select((item, index) => (Event: item, Rank: here.Length + index)));
        return [.. all.OrderBy(item => item.Event.At).ThenBy(item => item.Rank).Select(item => item.Event)];
    }

    private static Tracking? Replay(ImmutableArray<TrackingEvent> history, Tracking here, Tracking other, ReviewSequence fallback, ReminderRules? rules)
    {
        var state = new ReplayState();
        foreach (var item in history)
        {
            var applied = item switch
            {
                ReviewEvent { Origin: not null } start => state.Start(start, SequenceOf(start.Day, here, other, fallback)),
                ReviewEvent review => state.Review(review),
                PostponementEvent postponed => state.Postpone(postponed),
                InterruptionEvent => state.Interrupt(),
                ArchivingEvent archiving => state.Archive(archiving, rules),
                ReactivationEvent => state.Reactivate(),
                ReminderInclusionEvent inclusion => state.Include(inclusion, rules),
                ReminderEvent reminder => state.Remind(reminder, rules),
                _ => true,
            };
            if (!applied)
            {
                return null;
            }
        }
        ItemState final;
        if (state.Cycle is { } cycle)
        {
            final = new ActiveState(Settled(cycle with { Number = state.Started }, here, other));
        }
        else if (state.Archived is { } archive)
        {
            final = new ArchivedState(Drawn(archive, here, other));
        }
        else
        {
            return null;
        }
        var result = Tracking.Restore(final, new CycleCounters(state.Started, state.Completed, state.Interrupted), history);
        return result.IsSuccess ? result.Tracking : null;
    }

    /// <summary>La séquence du cycle commencé ce jour-là : celle qu'il a sur l'un des postes, sinon celle du coffre.</summary>
    private static ReviewSequence SequenceOf(DateOnly day, Tracking here, Tracking other, ReviewSequence fallback) =>
        here.Cycle is { } mine && mine.StartedOn == day ? mine.Sequence
        : other.Cycle is { } theirs && theirs.StartedOn == day ? theirs.Sequence
        : fallback;

    /// <summary>
    /// Le cycle recalculé, avec l'échéance et la suspension qu'il a sur un poste quand il y en est au même point : un
    /// report ou un lissage ne se perd pas, et une suspension n'est pas inscrite dans l'historique.
    /// </summary>
    private static Cycle Settled(Cycle cycle, Tracking here, Tracking other)
    {
        Cycle?[] known = [here.Cycle, other.Cycle];
        if (Array.Find(known, item => item is not null && item.StartedOn == cycle.StartedOn && item.Step == cycle.Step && item.LastReview == cycle.LastReview) is { } same)
        {
            cycle = cycle with { DueDate = same.DueDate };
        }
        return Array.Find(known, item => item is not null && item.StartedOn == cycle.StartedOn) is { } flags
            ? cycle with { SuspendedOn = flags.SuspendedOn, IsNote = flags.IsNote }
            : cycle;
    }

    /// <summary>Un tirage de rappel n'est pas inscrit dans l'historique : il se reprend du poste qui l'a fait, pour le même archivage.</summary>
    private static ArchiveInfo Drawn(ArchiveInfo archive, Tracking here, Tracking other)
    {
        foreach (var known in new[] { here.Archive, other.Archive })
        {
            if (known is { ReminderDrawnOn: { } drawn } && known.ArchivedOn == archive.ArchivedOn && archive.IncludedInReminders && drawn >= archive.EligibleOn)
            {
                return archive with { ReminderDrawnOn = drawn };
            }
        }
        return archive;
    }

    /// <summary>L'état pendant la relecture de l'historique réuni.</summary>
    private sealed class ReplayState
    {
        public int Started { get; private set; }

        public int Completed { get; private set; }

        public int Interrupted { get; private set; }

        public Cycle? Cycle { get; private set; }

        public ArchiveInfo? Archived { get; private set; }

        public bool Start(ReviewEvent start, ReviewSequence sequence)
        {
            if (Cycle is not null || !CivilCalendar.TryAddDays(start.Day, sequence.IntervalBefore(1), out var due))
            {
                return false;
            }
            Started++;
            Cycle = new Cycle(Started, sequence, start.Day, Step: 1, due, LastReview: start.Day);
            Archived = null;
            return true;
        }

        /// <summary>
        /// Une révision compte pour le calendrier si elle valide l'étape attendue, après la dernière : la même étape révisée
        /// sur les deux postes ne compte qu'une fois, et reste inscrite deux fois.
        /// </summary>
        public bool Review(ReviewEvent review)
        {
            if (Cycle is not { } cycle)
            {
                return Archived is not null;
            }
            if (review.StepLabel != cycle.StepLabel || review.Day <= cycle.LastReview)
            {
                return true;
            }
            var sequence = cycle.Sequence;
            if (review.Forgotten)
            {
                var previous = Math.Max(cycle.Step - 1, 1);
                return Move(cycle, previous, review.Day, sequence.IntervalBefore(previous));
            }
            if (cycle.Step >= sequence.LastStep)
            {
                // L'archivage de fin de cycle suit dans l'historique.
                Cycle = cycle with { LastReview = review.Day };
                return true;
            }
            return Move(cycle, cycle.Step + 1, review.Day, sequence.IntervalBefore(cycle.Step + 1));
        }

        public bool Postpone(PostponementEvent postponed)
        {
            if (Cycle is { } cycle && postponed.StepLabel == cycle.StepLabel && postponed.To > cycle.LastReview)
            {
                Cycle = cycle with { DueDate = postponed.To };
            }
            return true;
        }

        public bool Interrupt()
        {
            if (Cycle is null)
            {
                return false;
            }
            Interrupted++;
            Cycle = null;
            return true;
        }

        public bool Archive(ArchivingEvent archiving, ReminderRules? rules)
        {
            if (archiving.Reason == ArchiveReason.EndOfCycle)
            {
                if (Cycle is null)
                {
                    return false;
                }
                Completed++;
            }
            else if (Cycle is not null)
            {
                return false;
            }
            Cycle = null;
            var include = archiving.Reason == ArchiveReason.EndOfCycle || rules is { IncludeManualArchiving: true };
            var eligibleOn = archiving.Day;
            if (rules is not null && !CivilCalendar.TryAddMonths(archiving.Day, rules.MinimumDelayMonths, out eligibleOn))
            {
                return false;
            }
            Archived = new ArchiveInfo(archiving.Day, archiving.Reason, include && rules is not null, RestLevel: 0, eligibleOn, ReminderDrawnOn: null);
            return true;
        }

        public bool Reactivate()
        {
            Archived = null;
            return true;
        }

        public bool Include(ReminderInclusionEvent inclusion, ReminderRules? rules)
        {
            if (Archived is { } archive)
            {
                Archived = archive with { IncludedInReminders = inclusion.Include && rules is not null };
            }
            return true;
        }

        public bool Remind(ReminderEvent reminder, ReminderRules? rules)
        {
            if (Archived is not { } archive || rules is null)
            {
                return false;
            }
            if (reminder.Outcome == ReminderOutcome.ReviewEntirely)
            {
                return true;
            }
            var level = reminder.Outcome == ReminderOutcome.Known ? Math.Min(archive.RestLevel + 1, rules.RestSequenceMonths.Length - 1) : 0;
            if (!CivilCalendar.TryAddMonths(reminder.Day, rules.RestSequenceMonths[level], out var eligibleOn))
            {
                return false;
            }
            Archived = archive with { RestLevel = level, EligibleOn = eligibleOn, ReminderDrawnOn = null };
            return true;
        }

        private bool Move(Cycle cycle, int step, DateOnly day, int interval)
        {
            if (!CivilCalendar.TryAddDays(day, interval, out var due))
            {
                return false;
            }
            Cycle = cycle with { Step = step, LastReview = day, DueDate = due };
            return true;
        }
    }
}
