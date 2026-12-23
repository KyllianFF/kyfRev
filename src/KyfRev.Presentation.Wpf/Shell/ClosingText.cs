using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>Le message de la fermeture : son titre, sa phrase, et ses deux boutons.</summary>
/// <param name="Title">Le titre, qui dit ce qui ne va pas.</param>
/// <param name="Text">Pourquoi, et ce que fera kyfRev.</param>
/// <param name="Return">Le bouton plein, qui garde kyfRev ouvert et ramène à l'élément.</param>
/// <param name="Close">Le bouton écarté, qui ferme quand même, ou, pendant un départ, continue vers la destination.</param>
public readonly record struct ClosingMessage(string Title, string Text, string Return, string Close);

/// <summary>Un départ de la page affichée vers une autre vue : ses textes disent où l'on va, et ne parlent pas de fermer.</summary>
/// <param name="Destination">Le nom de la vue où l'on va (« Carnet », le titre d'une fiche) ; rien quand il n'est pas connu.</param>
public readonly record struct Departure(string? Destination);

/// <summary>
/// Textes de la fermeture quand quelque chose n'est pas enregistré (rangée 60), lus dans les ressources
/// (<c>Resources/ClosingText.resx</c>). « la fiche » y devient « le schéma », « la définition » ou « le fichier » selon le cas ;
/// un commentaire garde les phrases de sa fiche. Le nom est isolé dans la phrase (<c>U+2068</c>, <c>U+2069</c>) : écrit de droite à
/// gauche, il n'emporte pas la suite avec lui. Sans nom, la phrase se passe de lui ; le nom cité est toujours celui de l'élément
/// où « Revenir » ramène.
/// </summary>
public static partial class ClosingText
{
    /// <summary>Au-delà, un nom se coupe dans un titre : le titre reste sur une ligne ou deux, même dans une fenêtre étroite.</summary>
    internal const int TitleLongest = 50;

    /// <summary>Au-delà, le nom de la destination d'un départ se coupe dans la phrase.</summary>
    internal const int DestinationLongest = 120;

    /// <summary>Le début de l'isolement d'un nom (<c>U+2068</c>, FIRST STRONG ISOLATE).</summary>
    private const char IsolateStart = (char)0x2068;

    /// <summary>Sa fin (<c>U+2069</c>, POP DIRECTIONAL ISOLATE).</summary>
    private const char IsolateEnd = (char)0x2069;

    private static readonly ResourceManager Resources = new("KyfRev.Presentation.Wpf.Resources.ClosingText", typeof(ClosingText).Assembly);

    /// <summary>« Enregistrement avant de fermer… » : la pastille de l'attente.</summary>
    public static string Waiting => Text(nameof(Waiting));

    /// <summary>« Enregistrement avant de quitter la fiche… » : la pastille de l'attente, pendant un départ.</summary>
    public static string WaitingView => Text(nameof(WaitingView));

    /// <summary>« Enregistrement avant de verrouiller… » : la pastille de l'attente, pendant un verrouillage.</summary>
    public static string WaitingLock => Text(nameof(WaitingLock));

    /// <summary>« kyfRev est resté ouvert : un texte n'est pas enregistré. La mise à jour s'installera quand vous le fermerez. ».</summary>
    public static string UpdateKept => Text(nameof(UpdateKept));

    /// <summary>
    /// « Un texte n'est pas enregistré. » : la raison que montre l'écran de Windows quand kyfRev retient l'arrêt de la session,
    /// sans titre de fiche.
    /// </summary>
    public static string SessionBlocked => Text(nameof(SessionBlocked));

    /// <summary>
    /// La raison que montre l'écran de Windows quand une conversion du coffre retient l'arrêt de la session : « Le coffre est en
    /// cours de chiffrement. », « Le coffre est en cours de déchiffrement. » ou « Les clés du coffre sont en cours de
    /// renouvellement. ».
    /// </summary>
    public static string SessionConverting(Pages.ConversionDirection direction) => Text(direction switch
    {
        Pages.ConversionDirection.Encrypt => "SessionEncrypting",
        Pages.ConversionDirection.Renew => "SessionRenewing",
        _ => "SessionDecrypting",
    });

    /// <summary>Le nom tel qu'il se pose dans une phrase : isolé de ce qui l'entoure.</summary>
    internal static string Isolated(string name) => IsolateStart + name + IsolateEnd;

    /// <summary>
    /// Le nom tel qu'il se pose dans un titre : coupé vers <see cref="TitleLongest"/> signes, à la fin d'un mot, avec « … », puis
    /// isolé. Dans les phrases, il garde sa longueur (120 signes au plus).
    /// </summary>
    internal static string TitleName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return Cut(name, TitleLongest);
    }

    /// <summary>
    /// Le nom coupé vers <paramref name="longest"/> signes, à la fin d'un mot, avec « … », puis isolé ; tel quel s'il tient.
    /// </summary>
    private static string Cut(string name, int longest)
    {
        if (name.Length <= longest)
        {
            return Isolated(name);
        }
        var end = 0;
        var lastSpace = -1;
        while (end + StringInfo.GetNextTextElementLength(name, end) is var next && next <= longest)
        {
            if (name[end] == ' ')
            {
                lastSpace = end;
            }
            end = next;
        }
        // Une fin de mot assez loin ; sinon un mot démesuré, coupé entre deux signes.
        var cut = lastSpace > longest / 2 ? lastSpace : end;
        return Isolated(name[..cut].TrimEnd(' ', ',', ';', ':', '.', '-', '—') + "…");
    }

    /// <summary>
    /// Le message pour un seul élément ; pendant un départ (<paramref name="departure"/>), la variante qui ne parle pas de fermer :
    /// elle dit où l'on va, et son bouton écarté continue.
    /// </summary>
    internal static ClosingMessage Of(Unsaved item, Departure? departure = null)
    {
        ArgumentNullException.ThrowIfNull(item);
        var end = EndOf(departure, item.Kind);
        var (title, text) = (TitleOf(item), SentenceOf(item, end));
        return item.Cause switch
        {
            UnsavedCause.Conflict when item.Kind == UnsavedKind.Sheet => new(title, text, Text("ChooseVersion"), Say("Close", end)),
            UnsavedCause.Conflict when HasConflictText(item.Kind) => new(title, text, ReturnOf(item.Kind), Say("CloseWithoutMine", end)),
            UnsavedCause.Silent when HasSilentText(item.Kind) => new(title, text, ReturnOf(item.Kind), Say("CloseAnyway", end)),
            UnsavedCause.Incomplete when HasIncompleteText(item.Kind) => new(title, text, ReturnOf(item.Kind), Say("CloseWithoutKeeping", end)),
            _ => new(title, text, ReturnOf(item.Kind), Say("CloseUnsaved", end)),
        };
    }

    /// <summary>
    /// Le message pour plusieurs éléments qui attendent tous. Tenus ou derrière une autre opération : « … attendent encore » ; disque
    /// plein ou dossier introuvable en premier : la phrase de sa cause, avec le compte des autres ; sinon, celle du premier seul. Le
    /// nom cité est celui du premier, où ramène « Revenir » ; sans nom, la phrase s'en passe.
    /// </summary>
    internal static ClosingMessage OfSeveral(IReadOnlyList<Unsaved> items, Departure? departure = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count < 2)
        {
            throw new ArgumentException("Plusieurs éléments sont attendus.", nameof(items));
        }
        var first = items[0];
        var end = EndOf(departure, first.Kind);
        var others = items.Count - 1;
        var named = first.Name.Length > 0;
        string text;
        if (items.All(item => item.Cause is UnsavedCause.Held or UnsavedCause.Busy))
        {
            text = !named ? Say("SeveralNameless", end)
                : others == 1 ? Say("SeveralOne", end, Isolated(first.Name))
                : Say("Several", end, Isolated(first.Name), others);
        }
        else if (first.Cause is UnsavedCause.DiskFull or UnsavedCause.Unreachable)
        {
            var key = (first.Cause == UnsavedCause.DiskFull ? "DiskFull" : "Unreachable") + (first.Kind == UnsavedKind.OutsideFile ? "File" : "Vault");
            text = !named ? Say(key + "SeveralNameless", end)
                : others == 1 ? Say(key + "SeveralOne", end, Isolated(first.Name))
                : Say(key + "Several", end, Isolated(first.Name), others);
        }
        else
        {
            return Of(first, departure);
        }
        return new(Format("TitleSeveral", items.Count), text, ReturnOf(first.Kind), Say("CloseUnsaved", end));
    }

    private static string TitleOf(Unsaved item) => item.Cause switch
    {
        UnsavedCause.Conflict when item.Kind == UnsavedKind.Definition =>
            item.Name.Length > 0 ? Format("TitleConflictDefinitionNamed", TitleName(item.Name)) : Text("TitleConflictDefinition"),
        UnsavedCause.Conflict when HasConflictText(item.Kind) || item.Kind == UnsavedKind.Sheet =>
            item.Name.Length > 0 ? Format("TitleConflict", TitleName(item.Name)) : Text("TitleConflict" + Noun(item.Kind)),
        UnsavedCause.Silent when HasSilentText(item.Kind) => Text("TitleSilent"),
        UnsavedCause.Incomplete when HasIncompleteText(item.Kind) => Text(item.Kind == UnsavedKind.Quote ? "TitleIncompleteQuote" : "TitleIncomplete"),
        UnsavedCause.Busy => Text("TitleBusy"),
        _ => Text(item.Kind == UnsavedKind.Comment ? "TitleComment" : "TitleText"),
    };

    private static string SentenceOf(Unsaved item, string? end)
    {
        var named = item.Name.Length > 0;
        var noun = Noun(item.Kind);
        var place = item.Kind == UnsavedKind.OutsideFile ? "File" : "Vault";
        return item.Cause switch
        {
            UnsavedCause.Held => named ? Say("Held" + noun, end, Isolated(item.Name)) : Say("Held" + noun + "Nameless", end),
            UnsavedCause.DiskFull => named ? Say("DiskFull" + place, end, Isolated(item.Name)) : Say("DiskFull" + place + "Nameless", end),
            UnsavedCause.Unreachable => named ? Say("Unreachable" + place, end, Isolated(item.Name)) : Say("Unreachable" + place + "Nameless", end),
            UnsavedCause.Busy => Say("Busy", end),
            UnsavedCause.Conflict when HasConflictText(item.Kind) || item.Kind == UnsavedKind.Sheet => Say("Conflict" + noun, end),
            UnsavedCause.Silent when HasSilentText(item.Kind) => named ? Say("Silent", end, Isolated(item.Name)) : Say("Silent" + noun + "Nameless", end),
            UnsavedCause.Incomplete when HasIncompleteText(item.Kind) => Text(item.Kind == UnsavedKind.Quote ? "IncompleteQuote" : "Incomplete"),
            _ => RefusedOf(item, named, noun),
        };
    }

    /// <summary>
    /// « « … » n'a pas pu être enregistrée. », suivi de la phrase de kyfRev quand elle est connue, où un nom cité entre guillemets est
    /// isolé lui aussi. Un schéma s'en tient à la première : sa raison décrit le fichier reçu de l'éditeur, que personne n'a écrit à la
    /// main.
    /// </summary>
    private static string RefusedOf(Unsaved item, bool named, string noun)
    {
        var first = !named ? Text("Refused" + noun + "Nameless")
            : Format(item.Kind is UnsavedKind.Schema or UnsavedKind.OutsideFile ? "RefusedMasculine" : "RefusedFeminine", Isolated(item.Name));
        return item.Reason is { Length: > 0 } reason && item.Kind != UnsavedKind.Schema
            ? $"{first} {Quoted().Replace(reason, quoted => $"« {Isolated(quoted.Groups["nom"].Value)} »")}"
            : first;
    }

    /// <summary>Le nom de ce qui se perdrait, dans les clés des textes : un commentaire parle de sa fiche.</summary>
    private static string Noun(UnsavedKind kind) => kind switch
    {
        UnsavedKind.Schema => "Schema",
        UnsavedKind.OutsideFile => "File",
        UnsavedKind.Definition => "Definition",
        UnsavedKind.Quote => "Quote",
        _ => "Sheet",
    };

    private static string ReturnOf(UnsavedKind kind) => Text(kind switch
    {
        UnsavedKind.Schema => "ReturnSchema",
        UnsavedKind.OutsideFile => "ReturnFile",
        UnsavedKind.Definition => "ReturnDefinition",
        UnsavedKind.Comment => "ReturnComment",
        UnsavedKind.Quote => "ReturnQuote",
        _ => "ReturnSheet",
    });

    /// <summary>Un conflit se dit pour une fiche, un schéma, un fichier ou une définition ; un commentaire n'en a pas.</summary>
    private static bool HasConflictText(UnsavedKind kind) => kind is UnsavedKind.Schema or UnsavedKind.OutsideFile or UnsavedKind.Definition;

    /// <summary>Une définition ou une citation peut n'être pas finie ; un commentaire vide ne se garde pas.</summary>
    private static bool HasIncompleteText(UnsavedKind kind) => kind is UnsavedKind.Definition or UnsavedKind.Quote;

    /// <summary>Seul un éditeur peut se taire : celui d'une fiche, d'un fichier ou d'un schéma.</summary>
    private static bool HasSilentText(UnsavedKind kind) => kind is UnsavedKind.Sheet or UnsavedKind.OutsideFile or UnsavedKind.Schema;

    /// <summary>
    /// La fin d'une phrase de départ : « ouvrira « Carnet » », la destination isolée et coupée vers
    /// <see cref="DestinationLongest"/> signes ; sans destination connue, « quittera la fiche » (« le fichier » pour un fichier pris
    /// d'ailleurs). Rien : c'est la fermeture.
    /// </summary>
    private static string? EndOf(Departure? departure, UnsavedKind kind) => departure is not { } leaving ? null
        : leaving.Destination is { Length: > 0 } destination ? Format("Opens", Cut(destination, DestinationLongest))
        : Text(kind == UnsavedKind.OutsideFile ? "LeavesFile" : "LeavesSheet");

    /// <summary>
    /// Un texte ; pendant un départ, sa variante « …View » quand il en a une : elle ne parle pas de fermer, et prend la fin
    /// <paramref name="end"/> après les autres valeurs. Sinon, le texte commun, comme à la fermeture.
    /// </summary>
    private static string Say(string name, string? end, params object[] values)
    {
        if (end is not null && Resources.GetString(name + "View", CultureInfo.CurrentUICulture) is { } view)
        {
            return string.Format(CultureInfo.CurrentCulture, view, [.. values, end]);
        }
        return values.Length == 0 ? Text(name) : Format(name, values);
    }

    private static string Format(string name, params object[] values) => string.Format(CultureInfo.CurrentCulture, Text(name), values);

    private static string Text(string name) =>
        Resources.GetString(name, CultureInfo.CurrentUICulture) ?? throw new MissingManifestResourceException($"Texte « {name} » absent des ressources.");

    /// <summary>Un nom entre guillemets français, dans la phrase d'un refus.</summary>
    [GeneratedRegex(@"«\s(?<nom>[^«»]+?)\s»", RegexOptions.CultureInvariant)]
    private static partial Regex Quoted();
}
