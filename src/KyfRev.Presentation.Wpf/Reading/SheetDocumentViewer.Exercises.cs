using System.Globalization;
using KyfRev.Presentation.Wpf.Pages;

namespace KyfRev.Presentation.Wpf.Reading;

/// <remarks>
/// Les blocs <c>exercice</c> (rangée 33D) : chacun garde son énoncé et ses réponses tant que la fiche est ouverte, même quand le
/// texte se refait (une autre taille, un autre thème). La graine est le jour et l'identifiant du bloc : la fiche, et son rang
/// parmi ses exercices. En révision, l'énoncé du jour ; sa première correction se résume dans la bande.
/// </remarks>
internal sealed partial class SheetDocumentViewer
{
    private readonly Dictionary<string, ExerciseViewModel> _exercises = new(StringComparer.Ordinal);

    /// <summary>L'horloge qui dit le jour de l'énoncé.</summary>
    internal TimeProvider Clock { get; set; } = TimeProvider.System;

    /// <summary>Les exercices de la fiche, dans l'ordre.</summary>
    internal IReadOnlyList<ExerciseView> ExerciseViews => _built is { } built ? [.. built.ExerciseViews.Select(entry => entry.View)] : [];

    /// <summary>L'identifiant d'un bloc : la fiche et son rang parmi ses exercices.</summary>
    internal static string ExerciseId(string sheetId, int rank) => string.Create(CultureInfo.InvariantCulture, $"{sheetId}#{rank}");

    /// <summary>Donne à chaque bloc son exercice, gardé d'un affichage à l'autre, en révision ou non.</summary>
    private void ShowExercises()
    {
        if (_built is not { } built || Reading is not { } reading)
        {
            return;
        }
        var revising = Holes is { IsActive: true };
        var day = DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);
        for (var rank = 0; rank < built.ExerciseViews.Count; rank++)
        {
            var (view, block) = built.ExerciseViews[rank];
            var id = ExerciseId(reading.SheetId, rank);
            // Un bloc récrit (un autre type, d'autres réglages) repart d'un énoncé neuf ; le même garde le sien.
            var key = string.Create(CultureInfo.InvariantCulture, $"{id}|{block.Kind}|{string.Join(";", block.Settings.OrderBy(pair => pair.Key, StringComparer.Ordinal).Select(pair => $"{pair.Key}={pair.Value}"))}");
            if (!_exercises.TryGetValue(key, out var exercise) || exercise.Day != day)
            {
                exercise = new ExerciseViewModel(block, id, day);
                exercise.Corrected = correction => Holes?.SetExercise(id, correction.Right, correction.Total);
                _exercises[key] = exercise;
            }
            exercise.IsRevising = revising;
            view.DataContext = exercise;
            if (ShowsWhole)
            {
                view.ShowOnPaper();
            }
        }
    }
}
