using System.Globalization;
using System.Resources;
using System.Text.RegularExpressions;

namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>Le message de la fermeture : son titre, sa phrase, et ses deux boutons.</summary>
/// <param name="Title">Le titre, qui dit ce qui ne va pas.</param>
/// <param name="Text">Pourquoi, et ce que fera kyfRev.</param>
/// <param name="Return">Le bouton plein, qui garde kyfRev ouvert et ramène à l'élément.</param>
/// <param name="Close">Le bouton écarté, qui ferme quand même.</param>
public readonly record struct ClosingMessage(string Title, string Text, string Return, string Close);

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

    /// <summary>Le début de l'isolement d'un nom (<c>U+2068</c>, FIRST STRONG ISOLATE).</summary>
    private const char IsolateStart = (char)0x2068;

    /// <summary>Sa fin (<c>U+2069</c>, POP DIRECTIONAL ISOLATE).</summary>
    private const char IsolateEnd = (char)0x2069;

    private static readonly ResourceManager Resources = new("KyfRev.Presentation.Wpf.Resources.ClosingText", typeof(ClosingText).Assembly);

    /// <summary>« Enregistrement avant de fermer… » : la pastille de l'attente.</summary>
    public static string Waiting => Text(nameof(Waiting));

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
        if (name.Length <= TitleLongest)
        {
            return Isolated(name);
        }
        var end = 0;
        var lastSpace = -1;
        while (end + StringInfo.GetNextTextElementLength(name, end) is var next && next <= TitleLongest)
        {
            if (name[end] == ' ')
            {
                lastSpace = end;
            }
            end = next;
        }
        // Une fin de mot assez loin ; sinon un mot démesuré, coupé entre deux signes.
        var cut = lastSpace > TitleLongest / 2 ? lastSpace : end;
        return Isolated(name[..cut].TrimEnd(' ', ',', ';', ':', '.', '-', '—') + "…");
    }

    /// <summary>Le message pour un seul élément.</summary>
    internal static ClosingMessage Of(Unsaved item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var (title, text) = (TitleOf(item), SentenceOf(item));
        return item.Cause switch
        {
            UnsavedCause.Conflict when item.Kind == UnsavedKind.Sheet => new(title, text, Text("ChooseVersion"), Text("Close")),
            UnsavedCause.Conflict when HasConflictText(item.Kind) => new(title, text, ReturnOf(item.Kind), Text("CloseWithoutMine")),
            UnsavedCause.Silent when HasSilentText(item.Kind) => new(title, text, ReturnOf(item.Kind), Text("CloseAnyway")),
            UnsavedCause.Incomplete when item.Kind == UnsavedKind.Definition => new(title, text, ReturnOf(item.Kind), Text("CloseWithoutKeeping")),
            _ => new(title, text, ReturnOf(item.Kind), Text("CloseUnsaved")),
        };
    }

    /// <summary>
    /// Le message pour plusieurs éléments qui attendent tous. Tenus ou derrière une autre opération : « … attendent encore » ; disque
    /// plein ou dossier introuvable en premier : la phrase de sa cause, avec le compte des autres ; sinon, celle du premier seul. Le
    /// nom cité est celui du premier, où ramène « Revenir » ; sans nom, la phrase s'en passe.
    /// </summary>
    internal static ClosingMessage OfSeveral(IReadOnlyList<Unsaved> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count < 2)
        {
            throw new ArgumentException("Plusieurs éléments sont attendus.", nameof(items));
        }
        var first = items[0];
        var others = items.Count - 1;
        var named = first.Name.Length > 0;
        string text;
        if (items.All(item => item.Cause is UnsavedCause.Held or UnsavedCause.Busy))
        {
            text = !named ? Text("SeveralNameless")
                : others == 1 ? Format("SeveralOne", Isolated(first.Name))
                : Format("Several", Isolated(first.Name), others);
        }
        else if (first.Cause is UnsavedCause.DiskFull or UnsavedCause.Unreachable)
        {
            var key = (first.Cause == UnsavedCause.DiskFull ? "DiskFull" : "Unreachable") + (first.Kind == UnsavedKind.OutsideFile ? "File" : "Vault");
            text = !named ? Text(key + "SeveralNameless")
                : others == 1 ? Format(key + "SeveralOne", Isolated(first.Name))
                : Format(key + "Several", Isolated(first.Name), others);
        }
        else
        {
            return Of(first);
        }
        return new(Format("TitleSeveral", items.Count), text, ReturnOf(first.Kind), Text("CloseUnsaved"));
    }

    private static string TitleOf(Unsaved item) => item.Cause switch
    {
        UnsavedCause.Conflict when item.Kind == UnsavedKind.Definition =>
            item.Name.Length > 0 ? Format("TitleConflictDefinitionNamed", TitleName(item.Name)) : Text("TitleConflictDefinition"),
        UnsavedCause.Conflict when HasConflictText(item.Kind) || item.Kind == UnsavedKind.Sheet =>
            item.Name.Length > 0 ? Format("TitleConflict", TitleName(item.Name)) : Text("TitleConflict" + Noun(item.Kind)),
        UnsavedCause.Silent when HasSilentText(item.Kind) => Text("TitleSilent"),
        UnsavedCause.Incomplete when item.Kind == UnsavedKind.Definition => Text("TitleIncomplete"),
        UnsavedCause.Busy => Text("TitleBusy"),
        _ => Text(item.Kind == UnsavedKind.Comment ? "TitleComment" : "TitleText"),
    };

    private static string SentenceOf(Unsaved item)
    {
        var named = item.Name.Length > 0;
        var noun = Noun(item.Kind);
        var place = item.Kind == UnsavedKind.OutsideFile ? "File" : "Vault";
        return item.Cause switch
        {
            UnsavedCause.Held => named ? Format("Held" + noun, Isolated(item.Name)) : Text("Held" + noun + "Nameless"),
            UnsavedCause.DiskFull => named ? Format("DiskFull" + place, Isolated(item.Name)) : Text("DiskFull" + place + "Nameless"),
            UnsavedCause.Unreachable => named ? Format("Unreachable" + place, Isolated(item.Name)) : Text("Unreachable" + place + "Nameless"),
            UnsavedCause.Busy => Text("Busy"),
            UnsavedCause.Conflict when HasConflictText(item.Kind) || item.Kind == UnsavedKind.Sheet => Text("Conflict" + noun),
            UnsavedCause.Silent when HasSilentText(item.Kind) => named ? Format("Silent", Isolated(item.Name)) : Text("Silent" + noun + "Nameless"),
            UnsavedCause.Incomplete when item.Kind == UnsavedKind.Definition => Text("Incomplete"),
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
        _ => "Sheet",
    };

    private static string ReturnOf(UnsavedKind kind) => Text(kind switch
    {
        UnsavedKind.Schema => "ReturnSchema",
        UnsavedKind.OutsideFile => "ReturnFile",
        UnsavedKind.Definition => "ReturnDefinition",
        UnsavedKind.Comment => "ReturnComment",
        _ => "ReturnSheet",
    });

    /// <summary>Un conflit se dit pour une fiche, un schéma, un fichier ou une définition ; un commentaire n'en a pas.</summary>
    private static bool HasConflictText(UnsavedKind kind) => kind is UnsavedKind.Schema or UnsavedKind.OutsideFile or UnsavedKind.Definition;

    /// <summary>Seul un éditeur peut se taire : celui d'une fiche, d'un fichier ou d'un schéma.</summary>
    private static bool HasSilentText(UnsavedKind kind) => kind is UnsavedKind.Sheet or UnsavedKind.OutsideFile or UnsavedKind.Schema;

    private static string Format(string name, params object[] values) => string.Format(CultureInfo.CurrentCulture, Text(name), values);

    private static string Text(string name) =>
        Resources.GetString(name, CultureInfo.CurrentUICulture) ?? throw new MissingManifestResourceException($"Texte « {name} » absent des ressources.");

    /// <summary>Un nom entre guillemets français, dans la phrase d'un refus.</summary>
    [GeneratedRegex(@"«\s(?<nom>[^«»]+?)\s»", RegexOptions.CultureInvariant)]
    private static partial Regex Quoted();
}
