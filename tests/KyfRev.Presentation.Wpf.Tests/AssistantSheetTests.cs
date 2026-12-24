using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Presentation.Wpf.Pages;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Tests;

/// <summary>Un moteur d'essai : il garde les demandes et répond quand l'essai le dit. Rien ne part.</summary>
internal sealed class FakeAssistantEngine : IAssistantEngine
{
    public List<AssistantRequest> Asked { get; } = [];

    public TaskCompletionSource<AssistantAnswer> Next { get; set; } = new();

    public CancellationToken Token { get; private set; }

    public bool IsInstalled() => true;

    public Task<AssistantAnswer> AskAsync(AssistantRequest request, CancellationToken cancellation)
    {
        Asked.Add(request);
        Token = cancellation;
        return Next.Task;
    }

    public void Answers(AssistantAnswer answer)
    {
        var next = Next;
        Next = new();
        next.SetResult(answer);
    }
}

/// <summary>Les gestes d'essai du volet.</summary>
internal static class AssistantSheetGestures
{
    /// <summary>Ouvre le volet et choisit « Des propositions » : ce que le bouton faisait seul avant la rangée 48A.</summary>
    public static void Open(this AssistantSheetViewModel model)
    {
        model.IsOpen = true;
        model.ProposeCommand.Execute(null);
    }
}

/// <summary>Le volet de l'assistant en Écrire (rangée 47A) et ses états (47E), sur un texte en mémoire et un faux moteur.</summary>
[TestClass]
public sealed class AssistantSheetTests
{
    internal const string Sheet = "# Routage\n\nLe routage inter-VLAN c'est quand on fait passer le trafic.\n\nOn utilise l'encapsulation 802.1Q et des SVI.\n";

    internal const string Answer =
        """{"propositions":[{"famille":"reformulation","extrait":"c'est quand on fait passer le trafic","propose":"fait passer le trafic","raison":"Plus court."},{"famille":"masquer","extrait":"l'encapsulation 802.1Q","propose":"l'encapsulation ==802.1Q==","raison":"Un terme à savoir retrouver."},{"famille":"definir","extrait":"SVI","propose":"interface virtuelle d'un switch de niveau 3","raison":"Jamais expliqué."},{"famille":"manque","extrait":"des SVI.","propose":"Limite : tout le trafic passe par un seul lien.","raison":"Une limite que la fiche ne dit pas."}]}""";

    private const string Root = @"C:\Coffre";

    private static readonly string[] FilterLabels = ["Tout · 4", "Reformuler · 1", "À masquer · 1", "À définir · 1", "Manques · 1"];

    /// <summary>Un volet sur un texte en mémoire : ce qui s'écrit y est gardé, Annuler rend le texte d'avant.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly Stack<string> _before = new();

        public Scene(bool allowed = true, bool silent = true, string root = Root, Action? settings = null, IReadOnlyList<string>? anchors = null, AssistantSplitSource? split = null)
        {
            Store.Stored = new MachinePreferences
            {
                AssistantEnabled = allowed,
                AssistantVaults = NamedValues.None.With(Root, silent ? AssistantAccess.Silent : AssistantAccess.Allowed),
            };
            Machine = new MachineSettings(Store);
            var target = new AssistantSheetTarget(() => root.Length == 0 ? null : root, () => "Routage", () => Task.FromResult<string?>(Text), Replace, () => Text = _before.Pop())
            {
                Anchors = () => anchors ?? [],
                Split = split is null ? null : new AssistantSplitTarget(() => Task.FromResult(SplitSource), (groups, folder) =>
                {
                    Applied.Add((groups, folder));
                    return Task.FromResult(ApplyError);
                }),
                OpenAddress = Addresses.Add,
            };
            SplitSource = split;
            Model = new AssistantSheetViewModel(Machine, Engine, target, settings);
        }

        public MemoryMachinePreferences Store { get; } = new();

        public MachineSettings Machine { get; }

        public FakeAssistantEngine Engine { get; } = new();

        public AssistantSplitSource? SplitSource { get; set; }

        public List<(IReadOnlyList<SheetSplitGroup> Groups, string? Folder)> Applied { get; } = [];

        public string? ApplyError { get; set; }

        public List<string> Addresses { get; } = [];

        public string? Text { get; set; } = Sheet;

        public AssistantSheetViewModel Model { get; }

        public AssistantCard Card(AssistantProposalKind kind) => Model.Cards.Single(card => card.Kind == kind);

        public void Dispose() => Model.Dispose();

        private Task<bool> Replace(string excerpt, string text)
        {
            if (Text is not { } current || current.IndexOf(excerpt, StringComparison.Ordinal) is not (>= 0 and var start))
            {
                return Task.FromResult(false);
            }
            _before.Push(current);
            Text = string.Concat(current.AsSpan(0, start), text, current.AsSpan(start + excerpt.Length));
            return Task.FromResult(true);
        }
    }

    [TestMethod]
    public void The_button_shows_only_where_the_assistant_is_on_and_allowed()
    {
        using var off = new Scene(allowed: false);
        using var elsewhere = new Scene(root: @"C:\Autre");
        using var none = new Scene(root: string.Empty);
        using var on = new Scene();

        Assert.IsFalse(off.Model.IsAvailable || elsewhere.Model.IsAvailable || none.Model.IsAvailable);
        Assert.IsTrue(on.Model.IsAvailable);

        off.Model.Open();
        Assert.AreEqual(AssistantPhase.Idle, off.Model.Phase);
        Assert.IsEmpty(off.Engine.Asked, "éteint, rien ne part");

        on.Model.Open();
        Assert.IsTrue(on.Model.IsAsking);
        on.Machine.Update(p => p with { AssistantEnabled = false });
        Assert.IsFalse(on.Model.IsAvailable || on.Model.IsOpen, "éteint pendant la demande : le volet se referme");
        Assert.IsTrue(on.Engine.Token.IsCancellationRequested);
        on.Engine.Answers(AssistantAnswer.Of(Answer));
        Assert.AreEqual(AssistantPhase.Idle, on.Model.Phase);
        Assert.IsEmpty(on.Model.Cards, "la réponse d'une demande quittée ne sert plus");
    }

    [TestMethod]
    public void The_first_time_in_a_vault_what_leaves_is_shown_before_anything_is_sent()
    {
        using var scene = new Scene(silent: false);
        scene.Machine.Update(p => p with { AssistantTexts = AssistantContexts.With(p.AssistantTexts, AssistantContextKind.AboutMe, "Je débute en réseau.") });
        var model = scene.Model;

        model.Open();

        Assert.IsTrue(model.IsConfirming);
        Assert.IsEmpty(scene.Engine.Asked, "rien ne part avant « Envoyer »");
        Assert.AreEqual((AssistantText.ConfirmSheet("Routage"), "19 mots", true, "4 mots"), (model.ConfirmSheet, model.ConfirmSheetWords, model.ConfirmHasAbout, model.ConfirmAboutWords));
        StringAssert.Contains(model.ConfirmExact, Sheet, StringComparison.Ordinal);
        StringAssert.Contains(model.ConfirmExact, "Je débute en réseau.", StringComparison.Ordinal);
        Assert.IsFalse(model.Silence, "la case est décochée au départ");
        model.AskCommand.Execute(null);
        Assert.IsTrue(model.IsConfirming);

        model.AnswerConfirmCommand.Execute(false);
        Assert.AreEqual((AssistantPhase.Idle, false), (model.Phase, model.IsOpen));
        Assert.IsEmpty(scene.Engine.Asked);
        model.AnswerConfirmCommand.Execute(true);
        Assert.IsEmpty(scene.Engine.Asked, "sans fenêtre ouverte, « Envoyer » ne fait rien");

        model.Open();
        model.AnswerConfirmCommand.Execute(true);
        Assert.IsTrue(model.IsAsking);
        Assert.AreEqual(AssistantProposals.Request(scene.Machine.Current.AssistantTexts, "Routage", Sheet), scene.Engine.Asked.Single());
        Assert.IsTrue(AssistantAccess.AsksBeforeSending(scene.Machine.Current, Root), "sans la case, la fenêtre reviendra");
        scene.Engine.Answers(AssistantAnswer.Of(Answer));

        model.AskCommand.Execute(null);
        Assert.IsTrue(model.IsConfirming);
        model.Silence = true;
        model.AnswerConfirmCommand.Execute(true);
        Assert.IsFalse(AssistantAccess.AsksBeforeSending(scene.Store.Stored, Root));
        Assert.IsTrue(AssistantAccess.IsAllowed(scene.Store.Stored, Root));
        scene.Engine.Answers(AssistantAnswer.Of(Answer));
        model.AskCommand.Execute(null);
        Assert.IsTrue(model.IsAsking, "la case cochée, la demande part aussitôt");
    }

    [TestMethod]
    public void The_cards_come_by_family_and_nothing_is_written_before_accept()
    {
        using var scene = new Scene();
        var model = scene.Model;
        model.Open();
        Assert.IsTrue(model.StopCommand.CanExecute(null));

        scene.Engine.Answers(AssistantAnswer.Of(Answer));

        Assert.IsTrue(model.IsProposing);
        Assert.IsFalse(model.StopCommand.CanExecute(null));
        Assert.AreEqual(Sheet, scene.Text, "rien n'est écrit sans « Accepter »");
        Assert.AreEqual((AssistantText.Header(4), 4, true, false), (model.Header, model.Cards.Count, model.HasFilters, model.HasSteps));
        CollectionAssert.AreEqual(FilterLabels, model.Filters.Select(filter => filter.Label).ToArray());
        var rewrite = scene.Card(AssistantProposalKind.Rewrite);
        Assert.AreEqual((AssistantText.Accept, true, false, false, true, "Plus court."), (rewrite.AcceptLabel, rewrite.StrikesExcerpt, rewrite.IsDefinition, rewrite.IsGap, rewrite.HasReason, rewrite.Reason));
        Assert.AreEqual((AssistantText.Mask, AssistantText.Define, AssistantText.Add), (scene.Card(AssistantProposalKind.Mask).AcceptLabel, scene.Card(AssistantProposalKind.Define).AcceptLabel, scene.Card(AssistantProposalKind.Gap).AcceptLabel));
        Assert.AreEqual(AssistantText.KindOf(AssistantProposalKind.Rewrite), rewrite.KindLabel);
        Assert.AreEqual("c'est quand on fait passer le trafic", rewrite.Excerpt);

        model.ChooseCommand.Execute(model.Filters[2]);
        Assert.AreSame(scene.Card(AssistantProposalKind.Mask), model.Cards.Single());
        Assert.IsTrue(model.Filters[2].IsChosen && !model.Filters[0].IsChosen && model.Filters[2].HasCards);
        Assert.AreEqual(AssistantProposalKind.Mask, model.Filters[2].Kind);
        model.ChooseCommand.Execute(null);
        model.AcceptCommand.Execute(model.Cards[0]);
        Assert.AreEqual(Sheet.Replace("802.1Q", "**802.1Q**", StringComparison.Ordinal), scene.Text);
        Assert.IsTrue(model.Filters[0].IsChosen, "une famille vidée rend « Tout »");
        Assert.AreEqual((4, AssistantText.Header(3), true), (model.Cards.Count, model.Header, model.CanUndoLast));
        var masked = model.Cards.Single(card => card.IsAccepted);
        Assert.AreEqual(AssistantText.AcceptedOf(AssistantProposalKind.Mask), masked.AcceptedLabel);
        model.AcceptCommand.Execute(masked);
        Assert.AreEqual(Sheet.Replace("802.1Q", "**802.1Q**", StringComparison.Ordinal), scene.Text, "une carte acceptée ne s'écrit pas deux fois");

        model.UndoLastCommand.Execute(null);
        Assert.AreEqual(Sheet, scene.Text);
        Assert.IsTrue(masked.IsPending && !model.CanUndoLast);
        model.UndoLastCommand.Execute(null);
        Assert.AreEqual(Sheet, scene.Text);
    }

    [TestMethod]
    public void Each_family_writes_its_own_way_and_a_retouched_text_is_the_one_written()
    {
        using var scene = new Scene();
        var model = scene.Model;
        model.Open();
        scene.Engine.Answers(AssistantAnswer.Of(Answer));
        var rewrite = scene.Card(AssistantProposalKind.Rewrite);

        model.EditCommand.Execute(rewrite);
        Assert.IsTrue(rewrite.IsEditing);
        rewrite.Text = "achemine le trafic\r\n";
        model.AcceptCommand.Execute(rewrite);
        Assert.IsFalse(rewrite.IsEditing);
        StringAssert.Contains(scene.Text, "Le routage inter-VLAN achemine le trafic.", StringComparison.Ordinal);

        model.AcceptCommand.Execute(scene.Card(AssistantProposalKind.Gap));
        StringAssert.Contains(scene.Text, "des SVI.\n\nLimite : tout le trafic passe par un seul lien.", StringComparison.Ordinal);
        Assert.DoesNotContain(rewrite, model.Cards, "seule la dernière carte acceptée reste, pour « Annuler »");

        model.AcceptCommand.Execute(scene.Card(AssistantProposalKind.Define));
        StringAssert.EndsWith(scene.Text, "## Lexique\n\n- **SVI** : interface virtuelle d'un switch de niveau 3\n", StringComparison.Ordinal);

        var mask = scene.Card(AssistantProposalKind.Mask);
        model.EditCommand.Execute(mask);
        model.EditCommand.Execute(mask);
        Assert.IsFalse(mask.IsEditing, "« Modifier » referme aussi");
        mask.Text = " ";
        model.AcceptCommand.Execute(mask);
        Assert.IsTrue(mask.IsGone, "un texte vidé ne s'écrit pas");
        model.EditCommand.Execute(mask);
        Assert.IsFalse(mask.IsEditing);
        model.EditCommand.Execute(null);
        model.AcceptCommand.Execute(null);
        model.RefuseCommand.Execute(null);
    }

    [TestMethod]
    public void A_sheet_that_changed_since_the_request_refuses_the_card_and_refusing_empties_the_pane()
    {
        using var scene = new Scene();
        var model = scene.Model;
        model.Open();
        scene.Engine.Answers(AssistantAnswer.Of(Answer));

        scene.Text = "# Routage\n\nTout a été récrit, avec des SVI.\n";
        var rewrite = scene.Card(AssistantProposalKind.Rewrite);
        model.AcceptCommand.Execute(rewrite);
        Assert.IsTrue(rewrite.IsGone && !rewrite.IsPending);
        Assert.AreEqual(AssistantText.Header(3), model.Header);

        scene.Text = null;
        var define = scene.Card(AssistantProposalKind.Define);
        model.AcceptCommand.Execute(define);
        Assert.IsTrue(define.IsGone, "sans le texte de l'éditeur, rien ne s'écrit");

        model.RefuseCommand.Execute(scene.Card(AssistantProposalKind.Mask));
        Assert.HasCount(3, model.Cards);
        model.RefuseAllCommand.Execute(null);
        Assert.IsTrue(model.IsEmpty);
        Assert.AreEqual((AssistantText.AllAnswered, string.Empty), (model.EmptyTitle, model.EmptyHelp));

        scene.Text = Sheet;
        model.AskCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of(Answer));
        var gap = scene.Card(AssistantProposalKind.Gap);
        model.AcceptCommand.Execute(gap);
        model.RefuseCommand.Execute(gap);
        Assert.IsFalse(model.CanUndoLast, "la carte acceptée, écartée, ne se défait plus d'ici");
        model.RefuseAllCommand.Execute(null);
        Assert.IsTrue(model.IsEmpty);
    }

    [TestMethod]
    public void Leaving_writing_keeps_what_was_found_and_asking_again_replaces_it()
    {
        using var scene = new Scene();
        var model = scene.Model;
        Assert.IsFalse(model.CanAskAgain);
        model.Open();
        Assert.IsFalse(model.CanAskAgain, "pendant la lecture, « Arrêter » suffit");
        scene.Engine.Answers(AssistantAnswer.Of(Answer));
        Assert.IsTrue(model.CanAskAgain);
        model.AcceptCommand.Execute(scene.Card(AssistantProposalKind.Mask));

        model.Leave();

        Assert.AreEqual((false, AssistantPhase.Proposing, 3, false), (model.IsOpen, model.Phase, model.Cards.Count, model.CanUndoLast));
        model.Open();
        Assert.HasCount(1, scene.Engine.Asked, "rouvert, le volet montre ce qu'il avait trouvé : rien ne repart");
        Assert.AreEqual(AssistantText.Header(3), model.Header);

        model.AskCommand.Execute(null);
        Assert.IsTrue(model.IsAsking);
        Assert.IsEmpty(model.Cards);
        Assert.HasCount(2, scene.Engine.Asked);
        model.Leave();
        Assert.AreEqual(AssistantPhase.Idle, model.Phase, "une demande quittée en route est abandonnée");
        scene.Engine.Answers(AssistantAnswer.Of(Answer));
        Assert.IsEmpty(model.Cards);
    }

    [TestMethod]
    public void In_a_drawer_one_card_shows_at_a_time()
    {
        using var scene = new Scene();
        var model = scene.Model;
        model.IsNarrow = true;
        model.Open();
        scene.Engine.Answers(AssistantAnswer.Of(Answer));

        Assert.AreEqual((1, true, AssistantText.HeaderAt(1, 4)), (model.Cards.Count, model.HasSteps, model.Header));
        Assert.AreEqual(AssistantProposalKind.Rewrite, model.Cards[0].Kind);
        Assert.IsFalse(model.HasFilters || model.HasFoot, "en tiroir, la place va à la carte");
        model.StepCommand.Execute("1");
        Assert.AreEqual((AssistantProposalKind.Mask, AssistantText.HeaderAt(2, 4)), (model.Cards[0].Kind, model.Header));
        model.StepCommand.Execute("-1");
        model.StepCommand.Execute("-1");
        Assert.AreEqual(AssistantText.HeaderAt(1, 4), model.Header, "la première carte ne recule pas");
        for (var step = 0; step < 6; step++)
        {
            model.StepCommand.Execute("1");
        }
        Assert.AreEqual((AssistantProposalKind.Gap, AssistantText.HeaderAt(4, 4)), (model.Cards[0].Kind, model.Header));

        model.IsNarrow = false;
        Assert.AreEqual((4, false, AssistantText.Header(4)), (model.Cards.Count, model.HasSteps, model.Header));
        Assert.IsTrue(model.HasFilters && model.HasFoot);
        model.ChooseCommand.Execute(model.Filters[1]);
        model.IsNarrow = true;
        Assert.IsTrue(model.Filters[0].IsChosen, "le tiroir montre toutes les cartes");
        Assert.AreEqual(AssistantText.HeaderAt(1, 4), model.Header);
    }

    [TestMethod]
    public void Nothing_to_propose_and_each_failure_are_said_plainly()
    {
        var opened = 0;
        using var scene = new Scene(settings: () => opened++);
        var model = scene.Model;

        model.Open();
        scene.Engine.Answers(AssistantAnswer.Of("{\"propositions\":[]}"));
        Assert.IsTrue(model.IsEmpty);
        Assert.AreEqual((AssistantText.Nothing, AssistantText.NothingHelp), (model.EmptyTitle, model.EmptyHelp));

        model.AskCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of("du texte"));
        Assert.AreEqual((true, AssistantText.FailureTitle(AssistantFailure.Unreadable), false), (model.IsFailed, model.FailureTitle, model.OffersSettings));

        model.AskCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Failed(AssistantFailure.LimitReached));
        Assert.AreEqual((AssistantText.FailureTitle(AssistantFailure.LimitReached), AssistantText.FailureHelp(AssistantFailure.LimitReached), false), (model.FailureTitle, model.FailureHelp, model.OffersSettings));

        model.AskCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Failed(AssistantFailure.NotSignedIn));
        Assert.IsTrue(model.OffersSettings);
        model.OpenSettingsCommand.Execute(null);
        Assert.AreEqual(1, opened);

        model.AskCommand.Execute(null);
        model.StopCommand.Execute(null);
        Assert.IsTrue(scene.Engine.Token.IsCancellationRequested);
        scene.Engine.Answers(AssistantAnswer.Failed(AssistantFailure.Stopped));
        Assert.AreEqual((AssistantPhase.Idle, false), (model.Phase, model.IsOpen), "arrêtée, la demande referme le volet sans rien dire de plus");

        scene.Text = new string('a', AssistantProposals.MaximumSheetLength + 1);
        model.Open();
        Assert.AreEqual((true, AssistantText.TooLong), (model.IsFailed, model.FailureTitle));
        scene.Text = null;
        model.AskCommand.Execute(null);
        Assert.AreEqual(AssistantText.NotRead, model.FailureTitle);
        Assert.HasCount(5, scene.Engine.Asked);

        model.CloseCommand.Execute(null);
        Assert.IsFalse(model.IsOpen);
        using var without = new Scene();
        without.Model.Open();
        without.Engine.Answers(AssistantAnswer.Failed(AssistantFailure.NotFound));
        Assert.IsFalse(without.Model.OffersSettings, "sans chemin vers les Paramètres, pas de bouton");
        without.Model.OpenSettingsCommand.Execute(null);
    }

    [TestMethod]
    public void Opening_the_pane_offers_its_choices_and_sends_nothing()
    {
        using var scene = new Scene();
        var model = scene.Model;

        model.IsOpen = true;

        Assert.IsTrue(model.IsChoosing);
        Assert.AreEqual(AssistantText.Button, model.Header);
        Assert.IsFalse(model.CanChooseAgain || model.CanAskAgain);
        Assert.IsEmpty(scene.Engine.Asked, "rien ne part avant le choix");
        model.ChooseAgainCommand.Execute(null);
        Assert.IsTrue(model.IsChoosing);

        model.ProposeCommand.Execute(null);
        Assert.IsTrue(model.IsAsking && !model.WantsRewrite);
        model.ProposeCommand.Execute(null);
        model.RewriteCommand.Execute(null);
        model.ChooseAgainCommand.Execute(null);
        Assert.IsTrue(model.IsAsking, "pendant la lecture, seul « Arrêter » répond");
        Assert.HasCount(1, scene.Engine.Asked);
        scene.Engine.Answers(AssistantAnswer.Of(Answer));
        Assert.IsTrue(model.IsProposing && model.CanChooseAgain && model.HasFilters);

        model.ChooseAgainCommand.Execute(null);
        Assert.IsTrue(model.IsChoosing);
        Assert.IsFalse(model.HasFilters || model.HasSteps || model.HasFoot, "les choix ne gardent ni filtres ni pied");
        Assert.AreEqual(AssistantText.Button, model.Header);
        model.ProposeCommand.Execute(null);
        Assert.AreEqual((AssistantPhase.Proposing, 4, true), (model.Phase, model.Cards.Count, model.HasFilters));
        Assert.HasCount(1, scene.Engine.Asked, "les propositions déjà trouvées reviennent sans nouvelle demande");

        model.ChooseAgainCommand.Execute(null);
        model.Leave();
        Assert.AreEqual((AssistantPhase.Idle, false), (model.Phase, model.IsOpen));
        model.Open();
        Assert.IsTrue(model.IsProposing);
        Assert.HasCount(1, scene.Engine.Asked);
    }

    private const string RewriteAnswer =
        """{"fiche":"# Routage\n\nLe routage inter-VLAN fait passer le trafic.\n\nOn utilise l'encapsulation ==802.1Q== et des SVI."}""";

    [TestMethod]
    public void A_rewritten_sheet_compares_block_by_block_and_only_the_taken_blocks_are_written()
    {
        using var scene = new Scene(anchors: ["c'est quand"]);
        var model = scene.Model;
        model.IsOpen = true;

        model.RewriteCommand.Execute(null);

        Assert.IsTrue(model.IsAsking && model.WantsRewrite);
        Assert.AreEqual(AssistantRewrite.Request(scene.Machine.Current.AssistantTexts, "Routage", Sheet), scene.Engine.Asked.Single());
        scene.Engine.Answers(AssistantAnswer.Of(RewriteAnswer));
        Assert.IsTrue(model.IsComparing);
        Assert.AreEqual(Sheet, scene.Text, "rien n'est écrit sans « Valider la bascule »");
        Assert.HasCount(3, model.RewriteRows);
        var (title, first, second) = (model.RewriteRows[0], model.RewriteRows[1], model.RewriteRows[2]);
        Assert.AreEqual((true, false, AssistantText.RewriteSame(1), false), (title.IsNote, title.IsChanged, title.Note, title.IsTaken));
        Assert.AreEqual((true, false, true, 1, AssistantText.RewriteAttached(1)), (first.IsChanged, first.IsTaken, first.HasAttached, first.Attached, first.AttachedNote));
        Assert.IsTrue(first.IsKept && first.ShowsBefore && !first.ShowsAfter, "un bloc qui porte un passage est gardé au départ");
        Assert.AreEqual(("Le routage inter-VLAN c'est quand on fait passer le trafic.", "Le routage inter-VLAN fait passer le trafic."), (first.Before, first.After));
        Assert.AreEqual((true, false, true, "On utilise l'encapsulation **802.1Q** et des SVI."), (second.IsTaken, second.HasAttached, second.ShowsAfter, second.After));
        Assert.AreEqual(("2 blocs changés sur 3 · 1 pris", "Valider la bascule · 1", true), (model.RewriteSummary, model.ValidateLabel, model.CanValidateRewrite));

        model.AskCommand.Execute(null);
        model.ProposeCommand.Execute(null);
        model.RewriteCommand.Execute(null);
        Assert.IsTrue(model.IsComparing);
        Assert.HasCount(1, scene.Engine.Asked, "pendant la comparaison, rien d'autre ne part");

        model.TakeAllCommand.Execute(null);
        Assert.IsTrue(first.IsTaken && first.ShowsAfter);
        Assert.AreEqual("Valider la bascule · 2", model.ValidateLabel);
        first.ShowsBefore = true;
        Assert.IsFalse(first.ShowsAfter);
        Assert.IsTrue(first.IsTaken, "regarder « Avant » ne change pas le choix");
        model.KeepAllCommand.Execute(null);
        Assert.AreEqual(("2 blocs changés sur 3 · 0 pris", AssistantText.RewriteValidate(0), false), (model.RewriteSummary, model.ValidateLabel, model.CanValidateRewrite));
        model.ValidateRewriteCommand.Execute(null);
        Assert.IsTrue(model.IsComparing);
        Assert.AreEqual(Sheet, scene.Text);

        second.IsTaken = true;
        model.ValidateRewriteCommand.Execute(null);

        Assert.AreEqual(Sheet.Replace("802.1Q", "**802.1Q**", StringComparison.Ordinal), scene.Text, "seul le bloc pris est écrit");
        Assert.IsTrue(model.IsRewritten && model.CanChooseAgain);
        Assert.AreEqual((AssistantText.Rewritten(1), 0), (model.RewrittenTitle, model.RewriteRows.Count));
        model.UndoRewriteCommand.Execute(null);
        Assert.AreEqual(Sheet, scene.Text, "un seul geste défait toute la bascule");
        Assert.IsTrue(model.IsChoosing);
        model.UndoRewriteCommand.Execute(null);
        Assert.AreEqual(Sheet, scene.Text);
    }

    [TestMethod]
    public void A_rewrite_that_changes_nothing_or_cannot_be_used_says_so()
    {
        using var scene = new Scene();
        var model = scene.Model;
        model.IsOpen = true;
        model.Open();
        scene.Engine.Answers(AssistantAnswer.Of(Answer));
        model.ChooseAgainCommand.Execute(null);

        model.RewriteCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of("{\"fiche\":\"# Routage\\n\\nLe routage inter-VLAN c'est quand on fait passer le trafic.\\n\\nOn utilise l'encapsulation 802.1Q et des SVI.\"}"));
        Assert.IsTrue(model.IsEmpty);
        Assert.AreEqual((AssistantText.RewriteNothing, AssistantText.RewriteNothingHelp), (model.EmptyTitle, model.EmptyHelp));

        model.AskCommand.Execute(null);
        Assert.IsTrue(model.WantsRewrite, "« Redemander » refait la même demande");
        scene.Engine.Answers(AssistantAnswer.Of("du texte"));
        Assert.AreEqual((true, AssistantText.FailureTitle(AssistantFailure.Unreadable)), (model.IsFailed, model.FailureTitle));

        model.ChooseAgainCommand.Execute(null);
        model.RewriteCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of("{\"fiche\":\"# Routage\\n\\nOn utilise l'encapsulation 802.1Q et des SVI.\\n\\nAjout.\"}"));
        Assert.IsTrue(model.IsComparing);
        Assert.AreEqual(AssistantText.RewriteNothingAfter, model.RewriteRows.Single(row => row.IsChanged && row.Part.Length > 0).After);
        Assert.AreEqual(AssistantText.RewriteNothingBefore, model.RewriteRows.Single(row => row.IsChanged && row.Part.Length == 0).Before);
        model.CancelRewriteCommand.Execute(null);
        Assert.IsTrue(model.IsChoosing);
        Assert.IsEmpty(model.RewriteRows);
        model.CancelRewriteCommand.Execute(null);
        Assert.AreEqual(Sheet, scene.Text, "« Annuler » ne touche à rien");
        model.ProposeCommand.Execute(null);
        Assert.HasCount(4, model.Cards, "les propositions d'avant sont encore là");

        model.ChooseAgainCommand.Execute(null);
        model.RewriteCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of(RewriteAnswer));
        scene.Text = Sheet + "\nUne ligne de plus.\n";
        model.ValidateRewriteCommand.Execute(null);
        Assert.AreEqual((true, AssistantText.RewriteChanged, AssistantText.RewriteChangedHelp), (model.IsFailed, model.FailureTitle, model.FailureHelp));
        Assert.AreEqual(Sheet + "\nUne ligne de plus.\n", scene.Text, "une fiche qui a bougé n'est pas récrite");

        scene.Text = Sheet;
        model.AskCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of(RewriteAnswer));
        Assert.IsTrue(model.IsComparing);
        model.Leave();
        Assert.AreEqual((AssistantPhase.Idle, 0, false), (model.Phase, model.RewriteRows.Count, model.IsOpen));

        model.IsOpen = true;
        model.RewriteCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of(RewriteAnswer));
        model.ValidateRewriteCommand.Execute(null);
        Assert.IsTrue(model.IsRewritten);
        Assert.IsEmpty(model.Cards, "les propositions visaient l'ancien texte");
        model.Leave();
        Assert.AreEqual(AssistantPhase.Idle, model.Phase);
        model.UndoRewriteCommand.Execute(null);
        StringAssert.Contains(scene.Text, "**802.1Q**", StringComparison.Ordinal, "une fois la fiche quittée, le volet ne défait plus");
    }

    [TestMethod]
    public void The_first_sending_of_a_rewrite_shows_what_leaves_too()
    {
        using var scene = new Scene(silent: false);
        var model = scene.Model;
        model.IsOpen = true;

        model.RewriteCommand.Execute(null);

        Assert.IsTrue(model.IsConfirming);
        StringAssert.Contains(model.ConfirmExact, AssistantContexts.DefaultOf(AssistantContextKind.Rewrite), StringComparison.Ordinal);
        model.AnswerConfirmCommand.Execute(true);
        Assert.AreEqual(AssistantRewrite.Request(scene.Machine.Current.AssistantTexts, "Routage", Sheet), scene.Engine.Asked.Single());
    }

    private static readonly AssistantSplitSource Source = new(
        [new(0, string.Empty, 12, false), new(1, "Router-on-a-stick", 40, false), new(2, "Switch de niveau 3", 30, true), new(3, "Pannes", 25, false), new(4, "Commandes", 20, false)],
        "Network",
        ["Network", "Network/6 - Dépannage"]);

    private const string SplitAnswer =
        """{"fiches":[{"titre":"Dépanner","parties":[3,4],"dossier":"Network/6 - Dépannage"},{"titre":"VRRP","parties":[1],"dossier":"Network/7 - HA"}],"dossier":"Network/3 - Routage"}""";

    [TestMethod]
    public void Splitting_shows_a_card_per_sheet_and_nothing_moves_before_the_button()
    {
        using var without = new Scene();
        without.Model.IsOpen = true;
        Assert.IsFalse(without.Model.CanSplit);
        without.Model.SplitCommand.Execute(null);
        Assert.IsTrue(without.Model.IsChoosing, "sans coffre pour découper, le choix n'existe pas");

        using var scene = new Scene(split: Source);
        var model = scene.Model;
        model.IsOpen = true;
        Assert.IsTrue(model.CanSplit);

        model.SplitCommand.Execute(null);

        Assert.IsTrue(model.IsAsking && model.WantsSplit && !model.WantsRewrite);
        Assert.AreEqual(AssistantSplit.Request(scene.Machine.Current.AssistantTexts, "Routage", Sheet, Source.Parts, "Network", Source.Folders), scene.Engine.Asked.Single());
        scene.Engine.Answers(AssistantAnswer.Of(SplitAnswer));
        Assert.IsTrue(model.IsSplitting);
        Assert.IsFalse(model.CanChooseAgain || model.CanAskAgain);
        Assert.AreEqual((AssistantText.ChoiceSplit, AssistantText.SplitIntro(3), "Découper · 2 fiches", AssistantText.RewriteCancel, true), (model.Header, model.SplitIntro, model.SplitLabel, model.SplitCancelLabel, model.CanApplySplit));
        Assert.HasCount(3, model.SplitCards);
        var (original, repair, vrrp) = (model.SplitCards[0], model.SplitCards[1], model.SplitCards[2]);
        Assert.AreEqual((true, false, "Routage", "Garde : Switch de niveau 3.", AssistantText.SplitStays, false), (original.IsOriginal, original.IsNewSheet, original.Title, original.PartsNote, original.Note, original.IsChosen));
        Assert.AreEqual(("Network/3 - Routage", true, "Network / 3 - Routage · nouveau"), (original.Folder.Value, original.IsNewFolder, original.Folder.Label));
        Assert.AreEqual(("Dépanner", "Prend : « Pannes », « Commandes ».", AssistantText.SplitKeepsStep, true, false), (repair.Title, repair.PartsNote, repair.Note, repair.IsChosen, repair.IsNewFolder));
        string[] listed = ["(racine)", "Network", "Network / 6 - Dépannage"];
        CollectionAssert.AreEqual(listed, repair.Folders.Select(folder => folder.Label).ToArray());
        Assert.IsTrue(vrrp.IsNewFolder && vrrp.Folders.Contains(vrrp.Folder), "un dossier à créer est dans sa liste, marqué « nouveau »");
        Assert.IsEmpty(scene.Applied);

        model.SplitCommand.Execute(null);
        model.ChooseAgainCommand.Execute(null);
        Assert.IsTrue(model.IsSplitting);
        vrrp.IsChosen = false;
        Assert.AreEqual("Découper · 1 fiche", model.SplitLabel);
        repair.IsChosen = false;
        Assert.AreEqual((AssistantText.SplitMove, true), (model.SplitLabel, model.CanApplySplit), "plus de fiche à créer : il reste à ranger celle-ci");
        original.Folder = original.Folders.Single(folder => folder.Value == "Network");
        Assert.AreEqual((AssistantText.SplitApply(0), false), (model.SplitLabel, model.CanApplySplit));
        model.ApplySplitCommand.Execute(null);
        Assert.IsTrue(model.IsSplitting);
        Assert.IsEmpty(scene.Applied);

        repair.IsChosen = true;
        repair.Title = " Dépannage ";
        model.ApplySplitCommand.Execute(null);

        var (groups, folder) = scene.Applied.Single();
        Assert.IsNull(folder, "la fiche qui reste ne change pas de dossier");
        Assert.AreEqual(("Dépannage", "Network/6 - Dépannage", "3,4"), (groups.Single().Title, groups.Single().Folder, string.Join(',', groups.Single().Parts)));
        Assert.AreEqual((AssistantPhase.Idle, false, 0), (model.Phase, model.IsOpen, model.SplitCards.Count));
    }

    [TestMethod]
    public void One_subject_only_offers_a_folder_and_each_dead_end_is_said()
    {
        using var scene = new Scene(split: Source);
        var model = scene.Model;
        model.IsOpen = true;

        model.SplitCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of("{\"fiches\":[],\"dossier\":\"Network/6 - Dépannage\"}"));
        Assert.IsTrue(model.IsSplitting);
        Assert.AreEqual((1, AssistantText.SplitOneSubject, AssistantText.SplitLeave, AssistantText.SplitMove, string.Empty), (model.SplitCards.Count, model.SplitIntro, model.SplitCancelLabel, model.SplitLabel, model.SplitCards[0].PartsNote));
        model.ApplySplitCommand.Execute(null);
        Assert.AreEqual((0, "Network/6 - Dépannage"), (scene.Applied.Single().Groups.Count, scene.Applied.Single().Folder));

        model.IsOpen = true;
        model.SplitCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of("{\"fiches\":[],\"dossier\":\"Network\"}"));
        Assert.IsTrue(model.IsEmpty);
        Assert.AreEqual((AssistantText.SplitNothing, AssistantText.SplitNothingHelp), (model.EmptyTitle, model.EmptyHelp));

        model.AskCommand.Execute(null);
        Assert.IsTrue(model.WantsSplit, "« Redemander » refait la même demande");
        scene.Engine.Answers(AssistantAnswer.Of("du texte"));
        Assert.AreEqual((true, AssistantText.FailureTitle(AssistantFailure.Unreadable)), (model.IsFailed, model.FailureTitle));

        model.AskCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of(SplitAnswer));
        model.CancelSplitCommand.Execute(null);
        Assert.IsTrue(model.IsChoosing);
        Assert.IsEmpty(model.SplitCards);
        model.CancelSplitCommand.Execute(null);

        model.SplitCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of(SplitAnswer));
        model.Leave();
        Assert.AreEqual((AssistantPhase.Idle, 0), (model.Phase, model.SplitCards.Count));

        model.IsOpen = true;
        model.SplitCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of(SplitAnswer));
        scene.ApplyError = "Découpage refusé.";
        model.ApplySplitCommand.Execute(null);
        Assert.AreEqual((true, AssistantText.SplitFailed, "Découpage refusé."), (model.IsFailed, model.FailureTitle, model.FailureHelp));

        var asked = scene.Engine.Asked.Count;
        scene.SplitSource = null;
        model.AskCommand.Execute(null);
        Assert.AreEqual((true, AssistantText.NotRead, asked), (model.IsFailed, model.FailureTitle, scene.Engine.Asked.Count));

        model.ChooseAgainCommand.Execute(null);
        model.ProposeCommand.Execute(null);
        Assert.IsFalse(model.WantsSplit);
    }

    [TestMethod]
    public void The_first_sending_of_a_split_says_that_the_folder_names_leave_too()
    {
        using var scene = new Scene(silent: false, split: Source);
        var model = scene.Model;
        model.IsOpen = true;

        model.ProposeCommand.Execute(null);
        Assert.IsTrue(model.IsConfirming);
        Assert.IsFalse(model.ConfirmHasFolders);
        model.AnswerConfirmCommand.Execute(false);

        model.IsOpen = true;
        model.SplitCommand.Execute(null);
        Assert.IsTrue(model.IsConfirming);
        Assert.AreEqual((true, "2 noms"), (model.ConfirmHasFolders, model.ConfirmFolders));
        StringAssert.Contains(model.ConfirmExact, "- Network/6 - Dépannage", StringComparison.Ordinal);
    }

    /// <summary>L'adresse écrite en toutes lettres : rien de la fiche, de la réponse ni du poste ne doit pouvoir s'y glisser.</summary>
    internal const string ReportAddress = "https://github.com/KyllianFF/kyfRev/issues/new?template=1-anomalie.yml&title=Assistant%20%3A%20";

    [TestMethod]
    public void What_the_assistant_wrote_can_be_reported_wherever_the_pane_shows_it()
    {
        using var scene = new Scene(split: Source);
        var model = scene.Model;
        var told = new List<string?>();
        model.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        (bool Foot, bool Icon) Shown() => (model.HasFoot, model.HasReportIcon);
        void ShowsIt(string where)
        {
            Assert.AreEqual((true, false), Shown(), where + " : le pied, en volet");
            told.Clear();
            model.IsNarrow = true;
            Assert.AreEqual((false, true), Shown(), where + " : l'icône de l'en-tête, en tiroir");
            CollectionAssert.IsSubsetOf(new[] { nameof(model.HasFoot), nameof(model.HasReportIcon) }, told);
            model.IsNarrow = false;
        }

        model.IsOpen = true;
        Assert.AreEqual((false, false), Shown(), "les choix ne sont pas de l'assistant");
        model.ProposeCommand.Execute(null);
        Assert.AreEqual((false, false), Shown(), "rien n'est encore écrit");
        told.Clear();
        scene.Engine.Answers(AssistantAnswer.Of(Answer));
        CollectionAssert.IsSubsetOf(new[] { nameof(model.HasFoot), nameof(model.HasReportIcon) }, told);
        ShowsIt("propositions");

        model.ChooseAgainCommand.Execute(null);
        model.SplitCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of(SplitAnswer));
        Assert.IsTrue(model.IsSplitting && !model.IsProposing);
        ShowsIt("découper et ranger");

        model.CancelSplitCommand.Execute(null);
        model.RewriteCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Of(RewriteAnswer));
        Assert.AreEqual((true, false, false), (model.IsComparing, model.HasFoot, model.HasReportIcon), "la comparaison a sa propre vue");
        model.ValidateRewriteCommand.Execute(null);
        Assert.IsTrue(model.IsRewritten && !model.IsProposing);
        ShowsIt("fiche récrite");

        Assert.IsEmpty(scene.Addresses, "rien ne s'ouvre sans un clic");
        var text = scene.Text;
        model.ReportCommand.Execute(null);
        Assert.AreEqual(ReportAddress, scene.Addresses.Single());
        Assert.AreEqual((text, true), (scene.Text, model.IsRewritten), "signaler ne change ni la fiche ni le volet");

        model.ChooseAgainCommand.Execute(null);
        model.ProposeCommand.Execute(null);
        scene.Engine.Answers(AssistantAnswer.Failed(AssistantFailure.Offline));
        Assert.AreEqual((true, false, false), (model.IsFailed, model.HasFoot, model.HasReportIcon), "une panne n'est pas un texte de l'assistant");
    }

    [STATestMethod]
    public void Reporting_goes_through_the_links_of_the_sheet_and_a_refusal_is_said_like_theirs()
    {
        using var ui = new UiThread();
        using var vault = new ReadingVault(Sheet, passage: false);
        var test = new TestShell();
        var machine = new MachineSettings(new MemoryMachinePreferences { Stored = new MachinePreferences { AssistantEnabled = true, AssistantVaults = NamedValues.None.With(vault.Root, AssistantAccess.Silent) } });
        var navigation = new ReviewNavigation(vault.App.Sheets, vault.App.Annotations, vault.App.Reviews, vault.App.Reminders, vault.App.Vaults, new MemorySessions(), TimeProvider.System, vault.Links, vault.App.Editing, FakeEnvironment.Markdown(), machine: machine, assistant: new FakeAssistantEngine());
        navigation.Attach(test.Shell);
        test.Shell.ShowWorkspace();
        navigation.OpenSheet(vault.SheetId);
        var page = (SheetPageViewModel)test.Shell.Current.Page;
        UiThread.Until(() => !page.IsLoading);
        using var assistant = page.Assistant!;

        assistant.ReportCommand.Execute(null);

        Assert.AreEqual(ReportAddress, vault.Links.Opened.Single());
        Assert.IsFalse(page.HasProblem);

        vault.Links.Works = false;
        assistant.ReportCommand.Execute(null);
        Assert.AreEqual(ReadingText.CannotOpenAddress, page.Problem);
    }

    [TestMethod]
    public void The_words_of_the_split_follow_the_counts()
    {
        Assert.AreEqual(("Découper et ranger", "Découper · 1 fiche", "Découper · 3 fiches"), (AssistantText.SplitApply(0), AssistantText.SplitApply(1), AssistantText.SplitApply(3)));
        Assert.AreEqual(("Garde le début de la fiche.", "Garde : A, B.", "Prend : « A ».", "1 nom"), (AssistantText.SplitKeeps([]), AssistantText.SplitKeeps(["A", "B"]), AssistantText.SplitTakes(["A"]), AssistantText.NameCount(1)));
        Assert.AreEqual(
            ("2 fiches créées, fiche rangée dans « (racine) ».", "1 fiche créée.", "Fiche rangée dans « Network ».", string.Empty),
            (AssistantText.SplitDone(2, string.Empty), AssistantText.SplitDone(1, null), AssistantText.SplitDone(0, "Network"), AssistantText.SplitDone(0, null)));
        Assert.AreEqual(("(racine)", "A / B · nouveau"), (AssistantText.FolderLabel(string.Empty, false), AssistantText.FolderLabel("A/B", true)));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantText.SplitKeeps(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantText.SplitTakes(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => AssistantText.FolderLabel(null!, false));
    }

    private const string First = "Le routage inter-VLAN c'est quand on fait passer le trafic.";

    private const string Second = "On utilise l'encapsulation 802.1Q et des SVI.";

    private static AssistantAnswer Says(string text) => AssistantAnswer.Of(System.Text.Json.JsonSerializer.Serialize(new { texte = text }));

    [TestMethod]
    public void An_answer_on_a_passage_waits_under_the_text_and_is_written_only_on_demand()
    {
        using var scene = new Scene();
        var model = scene.Model;
        var passage = AssistantSelection.Of("c'est quand on fait passer le trafic", First)!;

        _ = model.AskOnPassageAsync(AssistantSelectionAction.Rephrase, passage);

        Assert.IsTrue(model.IsAskingPassage && model.IsOnPassage && model.StopPassageCommand.CanExecute(null));
        Assert.AreEqual((false, AssistantPhase.Idle, false), (model.IsOpen, model.Phase, model.IsConfirming), "le volet n'a rien à voir avec la carte");
        Assert.AreEqual(AssistantSelection.Request(scene.Machine.Current.AssistantTexts, AssistantSelectionAction.Rephrase, passage), scene.Engine.Asked.Single());
        _ = model.AskOnPassageAsync(AssistantSelectionAction.Simplify, passage);
        Assert.HasCount(1, scene.Engine.Asked, "une demande à la fois");
        model.ReplacePassageCommand.Execute(null);
        model.AnotherVersionCommand.Execute(null);
        model.SendFreeCommand.Execute(null);
        Assert.HasCount(1, scene.Engine.Asked);

        scene.Engine.Answers(Says("fait passer le trafic"));
        Assert.IsTrue(model.IsPassageAnswered && model.CanInsertBelow && !model.StopPassageCommand.CanExecute(null));
        Assert.AreEqual(("Reformuler", AssistantText.Replace, "fait passer le trafic"), (model.PassageTitle, model.PassageAcceptLabel, model.PassageAnswer));
        Assert.AreEqual(Sheet, scene.Text, "rien n'est écrit sans « Remplacer »");

        model.AnotherVersionCommand.Execute(null);
        Assert.IsTrue(model.IsAskingPassage);
        scene.Engine.Answers(Says("achemine le trafic"));
        model.ReplacePassageCommand.Execute(null);
        Assert.AreEqual((AssistantPassagePhase.None, false), (model.PassagePhase, model.IsOnPassage));
        Assert.AreEqual(Sheet.Replace("c'est quand on fait passer le trafic", "achemine le trafic", StringComparison.Ordinal), scene.Text);

        var whole = AssistantSelection.Of(null, Second)!;
        _ = model.AskOnPassageAsync(AssistantSelectionAction.Expand, whole);
        scene.Engine.Answers(Says("Une SVI est une interface virtuelle."));
        model.IsNarrow = true;
        Assert.IsFalse(model.CanInsertBelow, "en fenêtre étroite : Remplacer, Autre version, Annuler");
        model.InsertBelowCommand.Execute(null);
        Assert.IsTrue(model.IsPassageAnswered);
        model.IsNarrow = false;
        model.InsertBelowCommand.Execute(null);
        StringAssert.Contains(scene.Text, Second + "\n\nUne SVI est une interface virtuelle.", StringComparison.Ordinal);
        Assert.IsFalse(model.IsOnPassage);

        _ = model.AskOnPassageAsync(AssistantSelectionAction.Correct, whole);
        scene.Engine.Answers(Says("On utilise l'encapsulation 802.1Q."));
        scene.Text = "# Autre chose\n";
        model.ReplacePassageCommand.Execute(null);
        Assert.AreEqual((true, AssistantText.Gone), (model.IsPassageFailed, model.PassageProblem));
        model.InsertBelowCommand.Execute(null);
        model.AnotherVersionCommand.Execute(null);
        Assert.IsTrue(model.IsAskingPassage);
        model.StopPassageCommand.Execute(null);
        Assert.IsTrue(scene.Engine.Token.IsCancellationRequested);
        scene.Engine.Answers(AssistantAnswer.Failed(AssistantFailure.Stopped));
        Assert.AreEqual(AssistantPassagePhase.None, model.PassagePhase);

        _ = model.AskOnPassageAsync(AssistantSelectionAction.Mask, whole);
        model.CancelPassageCommand.Execute(null);
        var closed = scene.Engine.Next;
        scene.Engine.Next = new();
        _ = model.AskOnPassageAsync(AssistantSelectionAction.Simplify, whole);
        closed.SetResult(Says("Une réponse à la demande fermée."));
        Assert.IsTrue(model.IsAskingPassage);
        scene.Engine.Answers(Says("Plus simple."));
        Assert.AreEqual(("Simplifier", "Plus simple."), (model.PassageTitle, model.PassageAnswer), "la réponse d'une demande fermée ne sert plus");
        model.CancelPassageCommand.Execute(null);
        Assert.IsFalse(model.IsOnPassage);
        model.InsertBelowCommand.Execute(null);
        model.AnotherVersionCommand.Execute(null);
        Assert.IsFalse(model.IsOnPassage);
        Assert.ThrowsExactlyAsync<ArgumentNullException>(() => model.AskOnPassageAsync(AssistantSelectionAction.Mask, null!)).GetAwaiter().GetResult();
    }

    [TestMethod]
    public void A_defined_word_goes_to_the_lexicon_and_a_free_request_is_written_first()
    {
        using var scene = new Scene();
        var model = scene.Model;
        var word = AssistantSelection.Of("SVI", Second)!;

        _ = model.AskOnPassageAsync(AssistantSelectionAction.Define, word);
        scene.Engine.Answers(Says("Interface virtuelle d'un switch de niveau 3."));
        Assert.AreEqual((AssistantText.AcceptOf(AssistantProposalKind.Define), false, "Définir ce mot"), (model.PassageAcceptLabel, model.CanInsertBelow, model.PassageTitle));
        model.ReplacePassageCommand.Execute(null);
        Assert.AreEqual(AssistantProposals.Apply(Sheet, new AssistantProposal(AssistantProposalKind.Define, "SVI", "Interface virtuelle d'un switch de niveau 3.", string.Empty)), scene.Text);
        Assert.IsFalse(model.IsOnPassage);

        _ = model.AskOnPassageAsync(AssistantSelectionAction.Define, word);
        scene.Engine.Answers(Says("Une définition."));
        scene.Text = null;
        model.ReplacePassageCommand.Execute(null);
        Assert.AreEqual((true, AssistantText.Gone), (model.IsPassageFailed, model.PassageProblem), "le texte ne se lit plus : rien n'est écrit");
        model.CancelPassageCommand.Execute(null);
        scene.Text = Sheet;

        var asked = scene.Engine.Asked.Count;
        var passage = AssistantSelection.Of(null, First)!;
        _ = model.AskOnPassageAsync(AssistantSelectionAction.Free, passage);
        Assert.IsTrue(model.IsWritingPassage && model.IsOnPassage && !model.SendFreeCommand.CanExecute(null));
        Assert.HasCount(asked, scene.Engine.Asked, "la demande libre s'écrit d'abord");
        model.PassageFree = "En une phrase";
        Assert.IsTrue(model.SendFreeCommand.CanExecute(null));
        model.SendFreeCommand.Execute(null);
        Assert.AreEqual(AssistantSelection.Request(scene.Machine.Current.AssistantTexts, AssistantSelectionAction.Free, passage, "En une phrase"), scene.Engine.Asked[^1]);

        scene.Engine.Answers(AssistantAnswer.Failed(AssistantFailure.Offline));
        Assert.AreEqual((true, AssistantText.FailureTitle(AssistantFailure.Offline), AssistantText.FailureHelp(AssistantFailure.Offline)), (model.IsPassageFailed, model.PassageProblem, model.PassageProblemHelp));
        model.AnotherVersionCommand.Execute(null);
        StringAssert.Contains(scene.Engine.Asked[^1].Content, "<demande>\nEn une phrase\n</demande>", StringComparison.Ordinal);
        scene.Engine.Answers(AssistantAnswer.Of("du texte"));
        Assert.AreEqual(AssistantText.FailureTitle(AssistantFailure.Unreadable), model.PassageProblem);
        model.CancelPassageCommand.Execute(null);
        Assert.AreEqual(string.Empty, model.PassageFree);

        asked = scene.Engine.Asked.Count;
        _ = model.AskOnPassageAsync(AssistantSelectionAction.Rephrase, new AssistantPassage("x", new string('x', AssistantSelection.MaximumLength + 1)));
        Assert.AreEqual((true, AssistantText.PassageTooLong), (model.IsPassageFailed, model.PassageProblem));
        model.AnotherVersionCommand.Execute(null);
        Assert.HasCount(asked, scene.Engine.Asked);
    }

    [TestMethod]
    public void The_first_sending_of_a_passage_shows_what_leaves_and_leaving_writing_closes_the_card()
    {
        using var scene = new Scene(silent: false);
        var model = scene.Model;
        var passage = AssistantSelection.Of("c'est quand on fait passer le trafic", First)!;

        _ = model.AskOnPassageAsync(AssistantSelectionAction.Rephrase, passage);
        Assert.AreEqual((true, false, AssistantPassagePhase.Confirming), (model.IsConfirming, model.IsOnPassage, model.PassagePhase));
        Assert.AreEqual((AssistantText.ConfirmPassage("Routage"), AssistantText.WordCount(10), false), (model.ConfirmSheet, model.ConfirmSheetWords, model.ConfirmHasFolders));
        StringAssert.Contains(model.ConfirmExact, "<passage>\nc'est quand on fait passer le trafic\n</passage>", StringComparison.Ordinal);
        Assert.IsFalse(model.ConfirmExact.Contains("802.1Q", StringComparison.Ordinal), "le reste de la fiche ne part pas");
        _ = model.AskOnPassageAsync(AssistantSelectionAction.Simplify, passage);
        model.IsOpen = true;
        model.ProposeCommand.Execute(null);
        Assert.IsEmpty(scene.Engine.Asked);
        model.AnswerConfirmCommand.Execute(false);
        Assert.AreEqual((false, AssistantPassagePhase.None, 0), (model.IsConfirming, model.PassagePhase, scene.Engine.Asked.Count));

        model.IsNarrow = true;
        model.IsOpen = true;
        _ = model.AskOnPassageAsync(AssistantSelectionAction.Rephrase, passage);
        Assert.IsFalse(model.IsOpen, "le tiroir et la carte ne tiennent pas ensemble");
        model.Silence = true;
        model.AnswerConfirmCommand.Execute(true);
        Assert.IsTrue(model.IsAskingPassage);
        Assert.AreEqual(AssistantAccess.Silent, scene.Store.Stored.AssistantVaults.Of(Root));

        model.Leave();
        Assert.AreEqual(AssistantPassagePhase.None, model.PassagePhase);
        Assert.IsTrue(scene.Engine.Token.IsCancellationRequested);
        scene.Engine.Answers(Says("trop tard"));
        Assert.IsFalse(model.IsOnPassage);

        _ = model.AskOnPassageAsync(AssistantSelectionAction.Rephrase, passage);
        scene.Engine.Answers(Says("une réponse"));
        scene.Machine.Update(p => p with { AssistantEnabled = false });
        Assert.IsFalse(model.IsOnPassage, "l'assistant coupé : la carte s'en va");
        var asked = scene.Engine.Asked.Count;
        _ = model.AskOnPassageAsync(AssistantSelectionAction.Rephrase, passage);
        Assert.HasCount(asked, scene.Engine.Asked);
    }

    [TestMethod]
    public void The_words_of_a_passage_name_each_action()
    {
        string[] actions = ["Reformuler", "Simplifier", "Développer", "Corriger l'orthographe", "Masquer l'essentiel", "Définir ce mot", "Demander autre chose…"];
        CollectionAssert.AreEqual(actions, AssistantSelection.All.Select(AssistantText.ActionOf).ToArray());
        Assert.AreEqual("Un passage de la fiche « Mitose », et son paragraphe", AssistantText.ConfirmPassage("Mitose"));
    }

    [TestMethod]
    public void The_words_of_the_comparison_follow_the_counts()
    {
        Assert.AreEqual(("1 bloc changé sur 1 · 1 pris", "3 blocs changés sur 9 · 2 pris"), (AssistantText.RewriteSummary(1, 1, 1), AssistantText.RewriteSummary(3, 9, 2)));
        Assert.AreEqual(("Valider la bascule", "Valider la bascule · 2"), (AssistantText.RewriteValidate(0), AssistantText.RewriteValidate(2)));
        Assert.AreEqual(("Fiche récrite : 1 bloc", "Fiche récrite : 3 blocs"), (AssistantText.Rewritten(1), AssistantText.Rewritten(3)));
        Assert.AreEqual(("1 bloc inchangé", "2 blocs inchangés"), (AssistantText.RewriteSame(1), AssistantText.RewriteSame(2)));
        StringAssert.StartsWith(AssistantText.RewriteKept(1), "1 bloc jamais récrit (", StringComparison.Ordinal);
        StringAssert.StartsWith(AssistantText.RewriteKept(2), "2 blocs jamais récrits (", StringComparison.Ordinal);
        StringAssert.StartsWith(AssistantText.RewriteAttached(2), "2 passages tiennent", StringComparison.Ordinal);
        var kept = new AssistantRewriteRow(new AssistantRewritePart(AssistantRewriteKind.Kept, 0, 5, "| a |", "| a |", 2), 0);
        Assert.AreEqual((true, AssistantText.RewriteKept(2), false), (kept.IsNote, kept.Note, kept.IsTaken));
        Assert.ThrowsExactly<ArgumentNullException>(() => new AssistantRewriteRow(null!, 0));
    }

    [TestMethod]
    public void The_words_of_the_pane_follow_the_counts_and_the_marks()
    {
        Assert.AreEqual((AssistantText.Button, "Assistant · 1 proposition", "Assistant · 3 propositions"), (AssistantText.Header(0), AssistantText.Header(1), AssistantText.Header(3)));
        Assert.AreEqual(("1 mot", "0 mots"), (AssistantText.WordCount(1), AssistantText.WordCount(0)));
        Assert.HasCount(4, Enum.GetValues<AssistantProposalKind>().Select(AssistantText.KindOf).Distinct().ToArray());
        Assert.HasCount(4, Enum.GetValues<AssistantProposalKind>().Select(AssistantText.AcceptedOf).Distinct().ToArray());
        Assert.HasCount(4, Enum.GetValues<AssistantProposalKind>().Select(AssistantText.FilterNameOf).Distinct().ToArray());
        (string, bool)[] marked = [("l'encapsulation ", false), ("802.1Q", true), (" et ", false), ("SVI", true)];
        CollectionAssert.AreEqual(marked, AssistantPane.Pieces("l'encapsulation **802.1Q** et **SVI**").ToArray());
        (string, bool)[] plain = [("a ==b== c", false)];
        CollectionAssert.AreEqual(plain, AssistantPane.Pieces("a ==b== c").ToArray(), "seul le gras masque");
        (string, bool)[] odd = [("x", true), ("**** y", false)];
        CollectionAssert.AreEqual(odd, AssistantPane.Pieces("**x****** y").ToArray());
        Assert.IsEmpty(AssistantPane.Pieces(string.Empty));
        Assert.ThrowsExactly<ArgumentNullException>(() => new AssistantCard(null!));
        using var scene = new Scene();
        var target = new AssistantSheetTarget(() => Root, () => "t", () => Task.FromResult<string?>(null), (_, _) => Task.FromResult(false), () => { });
        Assert.ThrowsExactly<ArgumentNullException>(() => new AssistantSheetViewModel(null!, scene.Engine, target));
        Assert.ThrowsExactly<ArgumentNullException>(() => new AssistantSheetViewModel(scene.Machine, null!, target));
        Assert.ThrowsExactly<ArgumentNullException>(() => new AssistantSheetViewModel(scene.Machine, scene.Engine, null!));
    }
}
