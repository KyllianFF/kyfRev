using System.Collections.Immutable;
using System.Globalization;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.Text;

namespace KyfRev.Application.UseCases;

/// <summary>
/// Les notions à ne pas confondre (rangée 33E) : des groupes de fiches, de passages ou de définitions, écrits dans une fiche
/// ordinaire du coffre, « Notions à ne pas confondre », à la racine des fiches. En séance, ils se suivent, puis viennent côte
/// à côte ; la comparaison ne compte pas pour le calendrier. Supprimer un groupe ne touche à aucune fiche.
/// </summary>
public sealed class ConfusableUseCases(VaultHost host, TimeProvider time)
{
    /// <summary>Le plus de propositions pour « Ajouter une fiche, un passage, une définition… ».</summary>
    public const int MostCandidates = 12;

    /// <summary>Les groupes du coffre, dans l'ordre de la fiche ; aucun tant que la fiche n'existe pas.</summary>
    public Outcome<ImmutableArray<ConfusableGroup>> Groups()
    {
        var day = Present.Of(time).Now.Day;
        return host.Use(vault => new Resolver(vault, day).Groups());
    }

    /// <summary>La fiche des groupes, si elle existe déjà ; rien sinon.</summary>
    public Outcome<string?> GroupsSheet() => host.Use(GroupsSheetIn);

    /// <summary>Le premier groupe qui compte cet élément ; rien s'il n'est dans aucun.</summary>
    public Outcome<ConfusableGroup?> GroupOf(ItemKind kind, string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        var day = Present.Of(time).Now.Day;
        return host.Use(vault => new Resolver(vault, day).Groups().FirstOrDefault(group => group.Contains(kind, id)));
    }

    /// <summary>Ce qu'est cet élément de la fiche <paramref name="sheetId"/>, pour le montrer dans un groupe ; rien s'il n'existe pas.</summary>
    public Outcome<ConfusableMember?> Member(ItemKind kind, string id, string sheetId)
    {
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(sheetId);
        var day = Present.Of(time).Now.Day;
        return host.Use(vault => new Resolver(vault, day).Member(kind, id, sheetId));
    }

    /// <summary>
    /// Ce qui peut entrer dans un groupe et dont le nom, le terme ou le texte contient <paramref name="query"/> : les définitions,
    /// puis les fiches, puis les passages ; <see cref="MostCandidates"/> au plus. La fiche des groupes n'en est pas.
    /// </summary>
    public Outcome<ImmutableArray<ConfusableMember>> Candidates(string query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var day = Present.Of(time).Now.Day;
        var wanted = query.Trim();
        return host.Use<ImmutableArray<ConfusableMember>>(vault =>
        {
            if (wanted.Length == 0)
            {
                return [];
            }
            var resolver = new Resolver(vault, day);
            var groupsSheet = GroupsSheetIn(vault);
            var found = new List<ConfusableMember>();
            found.AddRange(resolver.Definitions.Where(definition => Contains(definition.Term, wanted))
                .Select(definition => new ConfusableMember(ConfusableKind.Definition, definition.Id, definition.SheetId, definition.Term, definition.Folder)));
            found.AddRange(resolver.Sheets.Where(sheet => !sheet.Archived && sheet.Id != groupsSheet && Contains(sheet.Title, wanted))
                .Select(sheet => new ConfusableMember(ConfusableKind.Sheet, sheet.Id, sheet.Id, sheet.Title, sheet.Folder)));
            found.AddRange(vault.SearchAnnotations(wanted, cancellationToken).Where(hit => hit.Term is null && hit.SheetId != groupsSheet)
                .Select(hit => new ConfusableMember(ConfusableKind.Passage, hit.Id, hit.SheetId, Quote(hit.Passage), resolver.FolderOf(hit.SheetId))));
            return [.. found.Take(MostCandidates)];
        });
    }

    /// <summary>
    /// Écrit le groupe dans la fiche des groupes, à la place de <paramref name="previousName"/> s'il existait, sinon à la fin ;
    /// la fiche est créée au besoin, en simple note. Il faut un titre et deux membres au moins. Rend la fiche des groupes.
    /// </summary>
    /// <param name="previousName">Le titre du groupe avant qu'on le change ; rien pour un nouveau groupe.</param>
    /// <param name="name">Le titre du groupe.</param>
    /// <param name="members">Ce qui en fait partie, dans l'ordre.</param>
    /// <param name="bringsOthers">Quand l'un est dû, les autres viennent avec lui.</param>
    public Outcome<string> Save(string? previousName, string name, IReadOnlyList<ConfusableMember> members, bool bringsOthers)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(members);
        var now = Present.Of(time).Now;
        return host.Use(vault =>
        {
            var title = name.Trim();
            if (title.Length == 0 || title.Contains('\n', StringComparison.Ordinal))
            {
                throw new RefusedException("Donnez un nom au groupe.");
            }
            var distinct = members.DistinctBy(member => (member.ItemKind, member.Id)).ToList();
            if (distinct.Count < 2)
            {
                throw new RefusedException("Un groupe compte au moins deux notions.");
            }
            var resolver = new Resolver(vault, now.Day);
            var existing = GroupsSheetIn(vault);
            var body = existing is { } id ? vault.OpenSheet(id, now.Day).Body : string.Empty;
            var previous = ConfusableGroups.Read(body).FirstOrDefault(group => group.Name.Equals(previousName ?? title, StringComparison.OrdinalIgnoreCase));
            var lines = distinct.Select(resolver.LineOf).ToList();
            // Les lignes qui ne mènent plus à rien restent : rien ne s'efface sans qu'on l'ait demandé.
            if (previous is not null)
            {
                lines.AddRange(previous.Links.Where(link => resolver.Resolve(link) is null).Select(link => link.Line.Trim()));
            }
            var written = ConfusableGroups.WithGroup(body, previous?.Name, title, lines, bringsOthers);
            if (existing is not { } sheet)
            {
                var created = vault.CreateSheet(null, ConfusableGroups.SheetTitle, written, now);
                vault.MakeNote(created, now);
                return created;
            }
            var opened = vault.OpenSheet(sheet, now.Day);
            return vault.SaveBody(sheet, written, opened.Fingerprint, EditingUseCases.NewSession(), now) is SheetSaved
                ? sheet
                : throw new RefusedException("La fiche des groupes a changé pendant l'écriture : rien n'a été écrit, réessayez.");
        });
    }

    /// <summary>
    /// Les éléments d'une séance, rangés pour que les notions d'un même groupe se suivent (rangée 33E) : au premier d'entre eux,
    /// le groupe vient en entier, dans son ordre ; ceux qui ne sont pas dus viennent sans compter, si le groupe le veut ; puis
    /// l'étape de comparaison. Un groupe qui n'aurait qu'un élément dans la séance n'y change rien.
    /// </summary>
    public Outcome<ImmutableArray<SessionItem>> Arrange(IReadOnlyList<SessionItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var day = Present.Of(time).Now.Day;
        return host.Use(vault => Arrange(items, new Resolver(vault, day).Groups()));
    }

    /// <summary>Range <paramref name="items"/> selon <paramref name="groups"/>, sans rien lire.</summary>
    public static ImmutableArray<SessionItem> Arrange(IReadOnlyList<SessionItem> items, IReadOnlyList<ConfusableGroup> groups)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(groups);
        var due = items.Where(item => !item.Comparison).DistinctBy(item => (item.Kind, item.Id)).ToDictionary(item => (item.Kind, item.Id), item => item);
        var placed = new HashSet<(ItemKind, string)>();
        var used = new HashSet<ConfusableGroup>();
        var arranged = ImmutableArray.CreateBuilder<SessionItem>();
        foreach (var item in items)
        {
            if (item.Comparison || !placed.Add((item.Kind, item.Id)))
            {
                continue;
            }
            var group = groups.FirstOrDefault(candidate => !used.Contains(candidate) && candidate.Members.Length >= 2 && candidate.Contains(item.Kind, item.Id));
            var together = group is null ? [] : Together(group, due, placed, item);
            if (together.Count < 2)
            {
                arranged.Add(item);
                continue;
            }
            used.Add(group!);
            foreach (var member in together)
            {
                placed.Add((member.Kind, member.Id));
            }
            arranged.AddRange(together);
            arranged.Add(SessionItem.ComparisonOf(group!.Name));
        }
        return arranged.ToImmutable();
    }

    /// <summary>
    /// L'étape « Qu'est-ce qui les distingue ? » : chaque notion du groupe avec ce qu'elle dit, l'explication d'une définition,
    /// le passage, ou le début d'une fiche.
    /// </summary>
    public Outcome<ConfusableComparison> Compare(string group)
    {
        ArgumentNullException.ThrowIfNull(group);
        var day = Present.Of(time).Now.Day;
        return host.Use(vault =>
        {
            var resolver = new Resolver(vault, day);
            var found = resolver.Groups().FirstOrDefault(candidate => candidate.Name.Equals(group, StringComparison.OrdinalIgnoreCase))
                ?? throw new RefusedException($"Le groupe « {group} » n'est plus dans la fiche « {ConfusableGroups.SheetTitle} ».");
            var notions = found.Members.Select(member => new ComparedNotion(member.Label, member.Kind, resolver.TextOf(member))).ToImmutableArray();
            var folders = found.Members.Select(member => member.Folder).Distinct(StringComparer.Ordinal).ToList();
            return new ConfusableComparison(found.Name, folders.Count == 1 ? folders[0] : string.Empty, notions);
        });
    }

    /// <summary>Les éléments du groupe qui viennent ensemble, dans l'ordre du groupe.</summary>
    private static List<SessionItem> Together(ConfusableGroup group, Dictionary<(ItemKind, string), SessionItem> due, HashSet<(ItemKind, string)> placed, SessionItem first)
    {
        var together = new List<SessionItem>();
        foreach (var member in group.Members)
        {
            var key = (member.ItemKind, member.Id);
            if (member.Is(first.Kind, first.Id))
            {
                together.Add(first with { Group = group.Name });
            }
            else if (placed.Contains(key))
            {
                continue;
            }
            else if (due.TryGetValue(key, out var item))
            {
                together.Add(item with { Group = group.Name });
            }
            else if (group.BringsOthers)
            {
                together.Add(new SessionItem(member.ItemKind, member.Id, member.SheetId) { Group = group.Name, Companion = true });
            }
        }
        return together;
    }

    private static string? GroupsSheetIn(IVault vault) =>
        vault.SheetList().FirstOrDefault(sheet => sheet.Folder.Length == 0 && sheet.Title == ConfusableGroups.SheetTitle)?.Id;

    private static bool Contains(string text, string query) =>
        CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, query, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

    /// <summary>« « la prophase » », abrégé au-delà de 60 caractères.</summary>
    private static string Quote(string passage)
    {
        var text = ConfusableGroups.Normalize(passage);
        return $"« {(text.Length > 60 ? text[..59].TrimEnd() + "…" : text)} »";
    }

    /// <summary>Ce que le coffre sait, lu une fois : les fiches, les définitions, et les fiches ouvertes pour leurs passages.</summary>
    private sealed class Resolver(IVault vault, DateOnly day)
    {
        private readonly Dictionary<string, OpenedSheet?> _opened = new(StringComparer.Ordinal);

        public IReadOnlyList<VaultSheet> Sheets { get; } = vault.SheetList();

        public IReadOnlyList<VaultDefinition> Definitions { get; } = vault.Definitions(day);

        public ImmutableArray<ConfusableGroup> Groups()
        {
            if (GroupsSheetIn(vault) is not { } id)
            {
                return [];
            }
            return
            [
                .. ConfusableGroups.Read(vault.OpenSheet(id, day).Body).Select(written =>
                {
                    var members = new List<ConfusableMember>();
                    var unresolved = new List<string>();
                    foreach (var link in written.Links)
                    {
                        if (Resolve(link) is { } member)
                        {
                            members.Add(member);
                        }
                        else
                        {
                            unresolved.Add(link.Line.Trim());
                        }
                    }
                    return new ConfusableGroup(written.Name, [.. members.DistinctBy(member => (member.ItemKind, member.Id))], written.BringsOthers) { Unresolved = [.. unresolved] };
                }),
            ];
        }

        public string FolderOf(string sheetId) => Sheets.FirstOrDefault(sheet => sheet.Id == sheetId)?.Folder ?? string.Empty;

        /// <summary>
        /// Le membre que désigne un lien : <c>[[Titre]] « passage »</c>, le passage ou la définition de cette fiche ;
        /// <c>[[Terme]]</c>, la fiche de ce titre s'il y en a une, sinon la définition de ce terme.
        /// </summary>
        public ConfusableMember? Resolve(WrittenLink link)
        {
            var sheets = SheetsNamed(link.Target);
            if (link.Passage is { } passage)
            {
                foreach (var sheet in sheets)
                {
                    if (Open(sheet.Id) is not { } opened)
                    {
                        continue;
                    }
                    var annotation = opened.Annotations.FirstOrDefault(candidate => !candidate.InTrash && ConfusableGroups.Normalize(candidate.Anchor.Exact) == passage)
                        ?? opened.Annotations.FirstOrDefault(candidate => !candidate.InTrash && candidate.Definition?.Term == passage);
                    if (annotation is not null)
                    {
                        return MemberOf(annotation, sheet);
                    }
                }
                return null;
            }
            if (sheets.FirstOrDefault() is { } found)
            {
                return new ConfusableMember(ConfusableKind.Sheet, found.Id, found.Id, found.Title, found.Folder);
            }
            return Definitions.FirstOrDefault(definition => definition.Term.Equals(link.Target, StringComparison.OrdinalIgnoreCase)) is { } termed
                ? new ConfusableMember(ConfusableKind.Definition, termed.Id, termed.SheetId, termed.Term, termed.Folder)
                : null;
        }

        /// <summary>La ligne qui désigne ce membre, et lui seul.</summary>
        public string LineOf(ConfusableMember member)
        {
            var sheet = Sheets.FirstOrDefault(candidate => candidate.Id == member.SheetId);
            var target = sheet is null ? member.Label : TargetOf(sheet);
            switch (member.Kind)
            {
                case ConfusableKind.Sheet:
                    return ConfusableGroups.LineOf(target, null);
                case ConfusableKind.Definition when Definitions.FirstOrDefault(definition => definition.Id == member.Id) is { } definition
                    && Definitions.Count(other => other.Term.Equals(definition.Term, StringComparison.OrdinalIgnoreCase)) == 1
                    && SheetsNamed(definition.Term).Count == 0:
                    return ConfusableGroups.LineOf(definition.Term, null);
                default:
                    var exact = Open(member.SheetId)?.Annotations.FirstOrDefault(annotation => annotation.Id == member.Id)?.Anchor.Exact
                        ?? throw new RefusedException($"« {member.Label} » n'est plus dans sa fiche.");
                    return ConfusableGroups.LineOf(target, exact);
            }
        }

        /// <summary>Ce qu'est cet élément de révision, de la fiche <paramref name="sheetId"/> ; rien s'il n'existe pas.</summary>
        public ConfusableMember? Member(ItemKind kind, string id, string sheetId)
        {
            if (Sheets.FirstOrDefault(sheet => sheet.Id == sheetId) is not { } sheet)
            {
                return null;
            }
            if (kind == ItemKind.Sheet)
            {
                return new ConfusableMember(ConfusableKind.Sheet, sheet.Id, sheet.Id, sheet.Title, sheet.Folder);
            }
            return Open(sheet.Id)?.Annotations.FirstOrDefault(annotation => annotation.Id == id && !annotation.InTrash) is { } annotation ? MemberOf(annotation, sheet) : null;
        }

        /// <summary>Ce que dit le membre : l'explication d'une définition, le passage et son commentaire, ou le début de la fiche.</summary>
        public string TextOf(ConfusableMember member)
        {
            switch (member.Kind)
            {
                case ConfusableKind.Definition:
                    return Definitions.FirstOrDefault(definition => definition.Id == member.Id)?.Explanation ?? string.Empty;
                case ConfusableKind.Passage:
                    var annotation = Open(member.SheetId)?.Annotations.FirstOrDefault(candidate => candidate.Id == member.Id);
                    return annotation is null ? string.Empty
                        : annotation.Comment is { Length: > 0 } comment ? $"{annotation.Anchor.Exact}\n{comment}"
                        : annotation.Anchor.Exact;
                default:
                    return Sheets.FirstOrDefault(sheet => sheet.Id == member.Id) is { } sheet && vault.PreviewOf(sheet.Path, day) is { } preview ? preview.Excerpt : string.Empty;
            }
        }

        private static ConfusableMember MemberOf(AnnotationView annotation, VaultSheet sheet) => annotation.Definition is { } definition
            ? new ConfusableMember(ConfusableKind.Definition, annotation.Id, sheet.Id, definition.Term, sheet.Folder)
            : new ConfusableMember(ConfusableKind.Passage, annotation.Id, sheet.Id, Quote(annotation.Anchor.Exact), sheet.Folder);

        /// <summary>Le titre seul s'il est le seul de ce nom ; sinon « Dossier/Titre ».</summary>
        private string TargetOf(VaultSheet sheet) =>
            sheet.Folder.Length > 0 && Sheets.Count(other => other.Title.Equals(sheet.Title, StringComparison.OrdinalIgnoreCase)) > 1
                ? $"{sheet.Folder}/{sheet.Title}"
                : sheet.Title;

        /// <summary>Les fiches que désigne une cible : par titre, ou par « Dossier/Titre ».</summary>
        private List<VaultSheet> SheetsNamed(string target)
        {
            var slash = target.LastIndexOf('/');
            var (folder, title) = slash > 0 ? (target[..slash], target[(slash + 1)..]) : ((string?)null, target);
            return
            [
                .. Sheets.Where(sheet => sheet.Title.Equals(title.Trim(), StringComparison.OrdinalIgnoreCase)
                    && (folder is null || sheet.Folder.Equals(folder.Trim(), StringComparison.OrdinalIgnoreCase))),
            ];
        }

        private OpenedSheet? Open(string id)
        {
            if (!_opened.TryGetValue(id, out var opened))
            {
                opened = Sheets.Any(sheet => sheet.Id == id && sheet.FilePresent) ? vault.OpenSheet(id, day) : null;
                _opened[id] = opened;
            }
            return opened;
        }
    }
}
