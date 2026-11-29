using System.Windows;
using System.Windows.Controls;
using KyfRev.Application.Model;
using KyfRev.Domain.Exercises;
using KyfRev.Domain.Reviews;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Reading;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>Ce que disent et font les modèles de 32D et 33D, sans fenêtre.</summary>
[TestClass]
public sealed class ConfidenceAndExercisesModelTests
{
    private static readonly DateOnly Day = new(2026, 11, 29);

    [TestMethod]
    public void An_exercise_goes_from_its_example_to_today_s_statement_and_back()
    {
        var block = ExerciseBlock.Parse("type=binaire", "questions: 2");
        var exercise = new ExerciseViewModel(block, "f#0", Day);
        var example = ExerciseDraw.Draw(block, Day, "f#0", ExerciseViewModel.ExampleVariant)!;

        Assert.AreEqual("connu, exemple, sans champs, sans consigne, pour s'entraîner", $"{(exercise.IsKnown && !exercise.IsUnknown ? "connu" : "inconnu")}, {(exercise.ShowsExample ? "exemple" : "énoncé")}, {(exercise.ShowsFields ? "avec" : "sans")} champs, {(exercise.ShowsInstruction ? "avec" : "sans")} consigne, {(exercise.IsPractice ? "pour s'entraîner" : "du jour")}");
        Assert.AreEqual("Exercice · binaire et décimal", exercise.Caption);
        Assert.AreEqual(example.StatementText, exercise.StatementText, "en lecture, l'exemple : jamais l'énoncé du jour");
        Assert.AreEqual(2, exercise.Fields.Count);

        exercise.TryCommand.Execute(null);
        Assert.IsTrue(exercise.ShowsFields);
        exercise.Fields[0].Typed = exercise.Fields[0].Field.Expected;
        exercise.CorrectCommand.Execute(null);
        Assert.IsNull(exercise.FirstCorrection, "« Essayer » ne compte pas");
        Assert.IsTrue(exercise.Fields[0] is { IsCorrected: true, IsRight: true, IsWrong: false, ResultText: ExerciseText.Right });
        Assert.IsTrue(exercise.Fields[1].IsWrong);
        Assert.AreEqual($"{exercise.Fields[1].Label} : faux, attendu {exercise.Fields[1].Field.Expected}", exercise.Fields[1].Spoken);
        exercise.Fields[1].Typed = "1";
        Assert.IsFalse(exercise.Fields[1].IsCorrected, "retapé, le champ attend une nouvelle correction");
        Assert.AreEqual(exercise.Fields[1].Label, exercise.Fields[1].Spoken);

        ExerciseCorrection? reported = null;
        exercise.Corrected = correction => reported = correction;
        exercise.IsRevising = true;
        Assert.AreEqual(ExerciseDraw.Draw(block, Day, "f#0")!.StatementText, exercise.StatementText, "en révision, l'énoncé du jour");
        Assert.IsFalse(exercise.IsPractice);
        exercise.CorrectCommand.Execute(null);
        Assert.AreEqual(0, reported!.Right);
        Assert.AreEqual("Aucune réponse juste sur 2.", exercise.Score);
        exercise.CorrectCommand.Execute(null);
        Assert.AreSame(reported, exercise.FirstCorrection, "la première correction seule compte pour la bande");

        exercise.IsRevising = false;
        Assert.IsTrue(exercise.ShowsExample);
        Assert.IsNull(exercise.FirstCorrection);
        exercise.AnotherCommand.Execute(null);
        Assert.AreEqual(1, exercise.Variant, "depuis l'exemple, la première autre variante");
        exercise.AnotherCommand.Execute(null);
        Assert.AreEqual(2, exercise.Variant);
    }

    [TestMethod]
    public void An_unknown_type_says_which_types_exist()
    {
        var unknown = new ExerciseViewModel(ExerciseBlock.Parse("type=ipv6", string.Empty), "f#1", Day);
        var missing = new ExerciseViewModel(ExerciseBlock.Parse(null, null), "f#2", Day);

        Assert.IsTrue(unknown.IsUnknown);
        Assert.IsFalse(unknown.ShowsExample || unknown.ShowsFields);
        Assert.IsNull(unknown.Exercise);
        Assert.AreEqual(string.Empty, unknown.StatementText);
        Assert.IsEmpty(unknown.Statement);
        Assert.AreEqual("Type d'exercice « ipv6 » inconnu : sous-reseau, vlsm, binaire, hexadecimal.", unknown.UnknownText);
        Assert.AreEqual("Bloc d'exercice sans type : écrivez « type= » suivi de sous-reseau, vlsm, binaire, hexadecimal.", missing.UnknownText);
        unknown.CorrectCommand.Execute(null);
        Assert.IsFalse(unknown.IsCorrected);
        Assert.AreEqual(string.Empty, unknown.Score);
        Assert.IsEmpty(unknown.Steps);
        Assert.AreEqual("Exercice · sous-réseaux IPv4", unknown.Caption);
    }

    [TestMethod]
    public void Exercise_texts_are_written_in_full()
    {
        Assert.AreEqual("découpage VLSM", ExerciseText.KindOf(ExerciseKind.Vlsm));
        Assert.AreEqual("hexadécimal et décimal", ExerciseText.KindOf(ExerciseKind.Hexadecimal));
        Assert.AreEqual("1 réponse sur 4 juste.", ExerciseText.ScoreOf(1, 4));
        Assert.AreEqual("4 réponses sur 4 justes.", ExerciseText.ScoreOf(4, 4));
        Assert.AreEqual("2 réponses sur 4 justes.", ExerciseText.ScoreOf(2, 4));
        Assert.AreEqual("Adresse du réseau : juste", ExerciseText.SpokenOf("Adresse du réseau", true, "x"));
        Assert.AreEqual("1. 2 puissance 6  = 64 Votre note.", new ExerciseStepLine("1.", [new("2"), new("6", ExerciseStyle.Superscript), new(" = 64")], ["Votre note."]).Spoken);
        Assert.AreEqual("f#3", SheetDocumentViewer.ExerciseId("f", 3));
    }

    [TestMethod]
    public void Confidence_texts_are_written_in_full()
    {
        Assert.AreEqual("Quand vous êtes sûr, vous retrouvez 9 fois sur 10.", ConfidenceText.HeadlineOf(0.91, null));
        Assert.AreEqual("Quand vous hésitez, vous retrouvez 6 fois sur 10.", ConfidenceText.HeadlineOf(null, 0.58));
        Assert.AreEqual(ConfidenceText.NotEnough, ConfidenceText.HeadlineOf(null, null));
        Assert.AreEqual("1 élément", ConfidenceText.ItemsOf(1));
        Assert.AreEqual("le 2 oct.", ConfidenceText.WhenOf(null, new DateOnly(2026, 10, 2)));
        Assert.AreEqual("Vous avez dit : sûr.", ConfidenceText.SaidOf(true));
        Assert.AreEqual("Vous avez dit : hésitant.", ConfidenceText.SaidOf(false));
        Assert.AreEqual("Trou 2 sur 5 : avant de voir, vous êtes sûr ou hésitant ?", ConfidenceText.BubbleSpoken(2, 5));
        Assert.AreEqual("Sûr ou hésitant, avant de voir, sur 12 semaines", ConfidenceText.TableNameOf(12));
    }

    [TestMethod]
    public void The_calibration_card_hides_until_something_was_said_and_forgets()
    {
        var card = new CalibrationViewModel();
        card.ToggleSurprisedCommand.Execute(null);
        Assert.IsFalse(card.IsShowingSurprised, "rien à montrer");
        Assert.AreEqual(ConfidenceText.See, card.SeeLabel);
        card.Weeks = 4;
        Assert.IsEmpty(card.Lines, "sans historique, rien ne se calcule");

        var history = new ReviewHistory(Day, ["J1"], [new MeasuredItem(MeasuredKind.Sheet, "a", "a", "A", string.Empty, [], true, true, [new RecallMark(Day, "J1", true) { Confidence = ReviewConfidence.Sure }])]);
        card.Show(history);
        Assert.IsTrue(card.HasAny);
        Assert.IsTrue(card.Lines.All(line => line.IsTooFew));
        Assert.AreEqual("— — 1", $"{card.Lines[0].Found} {card.Lines[0].Forgotten} {card.Lines[0].Reviews}");
        Assert.AreEqual(ConfidenceText.NotEnough, card.Headline);
        card.ToggleSurprisedCommand.Execute(null);
        Assert.IsTrue(card.IsShowingSurprised);
        Assert.AreEqual("A, J1, le 29 nov.", card.Surprised.Single().Spoken);

        card.Forget();
        Assert.IsTrue(card is { HasAny: false, IsShowingSurprised: false, HasSurprised: false, Weeks: Retention.DefaultWeeks, Headline: "" });
        Assert.IsEmpty(card.Lines);
        card.Show(new ReviewHistory(Day, ["J1"], []));
        Assert.IsFalse(card.HasAny, "rien de dit : la carte se cache");
    }

    [TestMethod]
    public void The_setting_follows_the_computer_and_writes_only_what_changes()
    {
        var store = new MemoryMachinePreferences();
        var machine = new MachineSettings(store);
        var settings = new ConfidenceSettingsViewModel(machine);
        Assert.IsFalse(settings.Ask);
        Assert.IsTrue(settings.Signal);

        settings.Ask = true;
        Assert.IsTrue(machine.Current.AskConfidence);
        settings.Signal = false;
        Assert.IsFalse(machine.Current.SignalSureButForgotten);
        machine.Update(preferences => preferences with { RelearnReturns = 3 });
        Assert.IsTrue(settings.Ask, "un autre réglage ne le change pas");
        Assert.ThrowsExactly<ArgumentNullException>(() => new ConfidenceSettingsViewModel(null!));
    }

    [TestMethod]
    public void Holes_keep_what_was_said_only_while_revising()
    {
        var holes = new TextHoles();
        holes.Set([new TextHole("gras:0", 0, 3, null), new TextHole("gras:1", 5, 8, null)]);
        holes.Say("gras:0", ReviewConfidence.Sure);
        Assert.IsNull(holes.Confidence, "hors révision, rien ne se dit");

        holes.IsActive = true;
        holes.AsksConfidence = true;
        Assert.AreEqual(ConfidenceText.SheetCaption, holes.Caption);
        holes.Say("inconnu", ReviewConfidence.Sure);
        Assert.IsNull(holes.Confidence);
        holes.Say("gras:0", ReviewConfidence.Sure);
        Assert.AreEqual(ReviewConfidence.Sure, holes.Confidence);
        holes.SetExercise("f#0", 3, 4);
        Assert.AreEqual("3 sur 4 justes à l'exercice", holes.AnswersSummary);
        holes.Answer(holes.All[1], "abc");
        StringAssert.EndsWith(holes.AnswersSummary, " · 3 sur 4 justes à l'exercice", StringComparison.Ordinal);
        holes.HideAllCommand.Execute(null);
        Assert.IsNull(holes.Confidence, "tout remasqué, rien n'est plus dit");
        holes.IsActive = false;
        Assert.IsNull(holes.AnswersSummary);
        holes.SetExercise("f#0", 1, 4);
        Assert.IsNull(holes.AnswersSummary, "hors révision, l'exercice ne se résume pas");
    }

    [STATestMethod]
    public void The_exercise_view_lays_its_parts_out()
    {
        using var ui = new UiThread();
        var text = new TextBlock();
        ExerciseView.SetParts(text, [new("Hôtes : 2"), new("6", ExerciseStyle.Superscript), new(" = "), new("64", ExerciseStyle.Value)]);
        Assert.HasCount(4, text.Inlines);
        Assert.IsInstanceOfType<System.Windows.Documents.Bold>(text.Inlines.Last());
        Assert.AreEqual(System.Windows.BaselineAlignment.Superscript, text.Inlines.ElementAt(1).BaselineAlignment);
        Assert.HasCount(4, ExerciseView.GetParts(text)!);
        ExerciseView.SetParts(text, null);
        Assert.IsEmpty(text.Inlines);
        var other = new Border();
        ExerciseView.SetParts(other, [new("x")]);
        Assert.ThrowsExactly<ArgumentNullException>(() => ExerciseView.SetParts(null!, null));
        Assert.ThrowsExactly<ArgumentNullException>(() => ExerciseView.GetParts(null!));

        var view = new ExerciseView { DataContext = new ExerciseViewModel(ExerciseBlock.Parse("type=hexadecimal", string.Empty), "f#0", Day) { IsRevising = true }, Width = 400 };
        var window = new Window { ShowActivated = false, Left = -10000, Top = -10000, Width = 600, Height = 900, Content = view };
        window.Resources.MergedDictionaries.Add(new KyfRev.DesignSystem.DesignResources(KyfRev.DesignSystem.Tokens.ThemeKind.Light, reducedMotion: true).Dictionary);
        window.Show();
        try
        {
            TestShell.Flush();
            Assert.IsTrue(view.IsNarrow, "400 px : chaque champ sous son libellé");
            Assert.IsNotNull(view.FirstBox);
        }
        finally
        {
            window.Close();
        }
    }
}
