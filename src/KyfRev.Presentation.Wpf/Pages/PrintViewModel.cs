using System.Globalization;
using System.Text;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Printing;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les textes de la fenêtre « Imprimer ».</summary>
public static class PrintText
{
    /// <summary>Le titre de la fenêtre, et le nom de son bouton.</summary>
    public const string Print = "Imprimer";

    /// <summary>Le titre de la fenêtre, avec celui de la fiche.</summary>
    public const string Title = "Imprimer « {0} »";

    /// <summary>Le choix de l'imprimante.</summary>
    public const string Printer = "Imprimante";

    /// <summary>Aucune imprimante n'est installée.</summary>
    public const string NoPrinter = "Aucune imprimante n'est installée sur cet ordinateur. « Microsoft Print to PDF », fournie avec Windows, suffit pour faire un PDF.";

    /// <summary>La liste des imprimantes se lit.</summary>
    public const string LookingForPrinters = "Recherche des imprimantes…";

    /// <summary>L'imprimante choisie n'est plus là.</summary>
    public const string PrinterGone = "Cette imprimante n'est plus installée : choisissez-en une autre.";

    /// <summary>Le nombre d'exemplaires.</summary>
    public const string Copies = "Copies";

    /// <summary>Un exemplaire de moins.</summary>
    public const string FewerCopies = "Une copie de moins";

    /// <summary>Un exemplaire de plus.</summary>
    public const string MoreCopies = "Une copie de plus";

    /// <summary>Quelles feuilles imprimer.</summary>
    public const string Sheets = "Feuilles";

    /// <summary>Toutes les feuilles.</summary>
    public const string AllSheets = "Toutes";

    /// <summary>Certaines feuilles, par leurs numéros.</summary>
    public const string SomeSheets = "Certaines";

    /// <summary>Le champ des numéros.</summary>
    public const string SheetNumbers = "Numéros des feuilles à imprimer";

    /// <summary>Comment écrire les numéros : {0} est le nombre de feuilles.</summary>
    public const string SheetNumbersHelp = "Des numéros et des plages, séparés par des virgules : 1-2, 4. La fiche fait {0} feuille(s).";

    /// <summary>
    /// Comment écrire les numéros quand chaque feuille est une page d'un schéma : {0} est le nombre de feuilles. Le champ
    /// propose déjà celle de la page montrée.
    /// </summary>
    public const string PictureNumbersHelp = "Une feuille par page, dans l'ordre des onglets, {0} en tout : le numéro proposé est celui de la page montrée. Des plages aussi : 1-2, 4.";

    /// <summary>La saisie ne se lit pas : {0} est le nombre de feuilles.</summary>
    public const string SheetNumbersWrong = "Écrivez des numéros de 1 à {0}, séparés par des virgules, ou des plages comme 1-2.";

    /// <summary>Le groupe du recto verso.</summary>
    public const string Sides = "Recto verso";

    /// <summary>Une seule face.</summary>
    public const string OneSided = "Recto seul";

    /// <summary>Deux faces, retournées sur le bord long.</summary>
    public const string LongEdge = "Bord long";

    /// <summary>Deux faces, retournées sur le bord court.</summary>
    public const string ShortEdge = "Bord court";

    /// <summary>Ce que veut dire « Bord long ».</summary>
    public const string LongEdgeHelp = "Recto verso, bord long : les pages se tournent comme celles d'un livre";

    /// <summary>Ce que veut dire « Bord court ».</summary>
    public const string ShortEdgeHelp = "Recto verso, bord court : les pages se tournent comme celles d'un bloc-notes";

    /// <summary>Le groupe de l'orientation.</summary>
    public const string Orientation = "Orientation";

    /// <summary>La feuille en hauteur.</summary>
    public const string Portrait = "Portrait";

    /// <summary>La feuille en largeur.</summary>
    public const string Landscape = "Paysage";

    /// <summary>Le choix du papier dans l'imprimante.</summary>
    public const string PaperFormat = "Format du papier";

    /// <summary>Un format, avec ses dimensions.</summary>
    public const string PaperA4 = "A4 (21 × 29,7 cm)";

    /// <inheritdoc cref="PaperA4"/>
    public const string PaperA5 = "A5 (14,8 × 21 cm)";

    /// <inheritdoc cref="PaperA4"/>
    public const string PaperA6 = "A6 (10,5 × 14,8 cm)";

    /// <summary>Le format de la mise en page de la fiche, dans la liste : {0} est son nom.</summary>
    public const string PaperOfSheet = "{0}, celui de la fiche";

    /// <summary>Le groupe des marges.</summary>
    public const string Margins = "Marges";

    /// <summary>Les marges de la fiche : {0} est leur valeur.</summary>
    public const string MarginsOfSheet = "Celles de la fiche ({0} cm)";

    /// <summary>Des marges de 1,27 cm.</summary>
    public const string MarginsNarrow = "Étroites (1,27 cm)";

    /// <summary>Des marges de 2 cm.</summary>
    public const string MarginsNormal = "Normales (2 cm)";

    /// <summary>Des marges de 3 cm.</summary>
    public const string MarginsWide = "Larges (3 cm)";

    /// <summary>Des marges choisies au clavier.</summary>
    public const string MarginsCustom = "Sur mesure";

    /// <summary>Le champ des marges sur mesure.</summary>
    public const string MarginsCustomField = "Marges, en centimètres";

    /// <summary>Le groupe des couleurs.</summary>
    public const string Colors = "Couleurs";

    /// <summary>En couleur.</summary>
    public const string InColor = "Couleur";

    /// <summary>En noir et blanc.</summary>
    public const string Grayscale = "Noir et blanc";

    /// <summary>Ce que veut dire « Noir et blanc ».</summary>
    public const string GrayscaleHelp = "Noir et blanc : en nuances de gris, même sur une imprimante couleur";

    /// <summary>La case des numéros de page.</summary>
    public const string Numbers = "Numéros de page en bas (1/4)";

    /// <summary>La case des numéros de page, quand le travail a son en-tête (le dossier technique d'un schéma).</summary>
    public const string RunningNumbers = "En-tête et numéros de page (page 1 sur 4)";

    /// <summary>Le numéro d'une page, en bas à droite, quand le travail a son en-tête : {0} sur {1}.</summary>
    public const string PageOf = "page {0} sur {1}";

    /// <summary>La feuille montrée : {0} sur {1}.</summary>
    public const string SheetOf = "{0} sur {1}";

    /// <summary>La feuille précédente.</summary>
    public const string PreviousSheet = "Feuille précédente";

    /// <summary>La feuille suivante.</summary>
    public const string NextSheet = "Feuille suivante";

    /// <summary>L'aperçu.</summary>
    public const string Preview = "Aperçu de la feuille";

    /// <summary>L'aperçu se prépare.</summary>
    public const string Preparing = "Préparation de l'aperçu…";

    /// <summary>La feuille montrée n'est pas parmi celles à imprimer.</summary>
    public const string NotPrinted = "Cette feuille ne sera pas imprimée";

    /// <summary>Le compte : {0} feuilles de la fiche, {1} feuilles de papier.</summary>
    public const string Summary = "{0} feuille(s) à imprimer · {1} feuille(s) de papier";

    /// <summary>Le travail est parti : {0} est l'imprimante.</summary>
    public const string Sent = "Envoyé à l'imprimante « {0} ».";

    /// <summary>L'entrée des menus du clic droit.</summary>
    public const string PrintAction = "Imprimer…";

    /// <summary>L'entrée du menu « ⋯ » de la fiche ; sa touche s'écrit à côté.</summary>
    public const string PrintSheet = "Imprimer la fiche";

    /// <summary>L'imprimante a refusé : la raison donnée par Windows suit.</summary>
    public static string PrintFailed(string reason) => $"L'impression n'a pas pu partir : {reason}";
}

/// <summary>Un choix de marges.</summary>
public enum PrintMargin
{
    /// <summary>Celles de la mise en page de la fiche.</summary>
    Sheet,

    /// <summary>1,27 cm.</summary>
    Narrow,

    /// <summary>2 cm.</summary>
    Normal,

    /// <summary>3 cm.</summary>
    Wide,

    /// <summary>Une valeur tapée.</summary>
    Custom,
}

/// <summary>Un format de papier, avec son nom.</summary>
/// <param name="Format">Le format.</param>
/// <param name="Label">Ce qui se lit dans la liste.</param>
public sealed record PrintFormatOption(PageFormat Format, string Label)
{
    /// <inheritdoc/>
    public override string ToString() => Label;
}

/// <summary>Un choix de marges, avec son nom.</summary>
/// <param name="Kind">Le choix.</param>
/// <param name="Label">Ce qui se lit dans la liste.</param>
public sealed record PrintMarginOption(PrintMargin Kind, string Label)
{
    /// <inheritdoc/>
    public override string ToString() => Label;
}

/// <summary>
/// L'en-tête et le pied propres à un travail d'impression, à la place du numéro « 1/4 » : le dossier technique d'un schéma
/// (35A). En haut, le titre à gauche et la partie en cours à droite (le dernier titre « ## » commencé) ; en bas, la date à gauche
/// et « page 3 sur 14 » à droite. La première feuille, la page de garde, n'a ni l'un ni l'autre.
/// </summary>
/// <param name="Title">Le titre, en haut à gauche.</param>
/// <param name="Date">La date, en bas à gauche.</param>
/// <param name="Contents">
/// Refait le texte à imprimer avec les numéros de page au sommaire, d'après la page où commence chaque titre « ## » ; rien :
/// pas de sommaire à numéroter.
/// </param>
public sealed record PrintRunning(string Title, string Date, Func<IReadOnlyList<(string Title, int Page)>, SheetReading?>? Contents = null);

/// <summary>Une image à imprimer seule sur sa feuille, sous son titre : une page d'un schéma réseau.</summary>
/// <param name="Title">Le titre, imprimé au-dessus de l'image.</param>
/// <param name="Image">L'image.</param>
public sealed record PrintPicture(string Title, BitmapSource Image);

/// <summary>
/// La fenêtre « Imprimer » d'une fiche (Ctrl+P) : l'imprimante, les copies, les feuilles (toutes ou certaines), le recto
/// verso, la couleur ou le noir et blanc, l'orientation, les marges (par défaut celles de la fiche), les numéros de page, et
/// l'aperçu feuille par feuille. Les pages sont celles de la mise en page de la fiche ; une fiche restée en feuille sans fin
/// s'imprime en A4. La même fenêtre imprime des images, chacune sous son titre sur sa feuille (les pages d'un schéma réseau).
/// </summary>
public sealed partial class PrintViewModel : ObservableObject
{
    /// <summary>Le plus grand nombre de copies.</summary>
    public const int MaximumCopies = 99;

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly CompositeFormat TitleFormat = CompositeFormat.Parse(PrintText.Title);
    private static readonly CompositeFormat SheetOfFormat = CompositeFormat.Parse(PrintText.SheetOf);
    private static readonly CompositeFormat SummaryFormat = CompositeFormat.Parse(PrintText.Summary);
    private static readonly CompositeFormat HelpFormat = CompositeFormat.Parse(PrintText.SheetNumbersHelp);
    private static readonly CompositeFormat PicturesHelpFormat = CompositeFormat.Parse(PrintText.PictureNumbersHelp);
    private static readonly CompositeFormat WrongFormat = CompositeFormat.Parse(PrintText.SheetNumbersWrong);
    private static readonly CompositeFormat OfSheetFormat = CompositeFormat.Parse(PrintText.MarginsOfSheet);
    private static readonly CompositeFormat SentFormat = CompositeFormat.Parse(PrintText.Sent);
    private static readonly CompositeFormat PaperOfSheetFormat = CompositeFormat.Parse(PrintText.PaperOfSheet);

    private readonly IPrintService? _service;
    private double _sheetMargin = PageLayout.NormalMargin;
    private string _sheetTitle = string.Empty;
    private int _request;

    /// <param name="service">Les imprimantes ; sans elles, la fenêtre montre l'aperçu mais n'imprime pas.</param>
    public PrintViewModel(IPrintService? service = null)
    {
        _service = service;
        FormatOptions = Formats(PageFormat.A4, isPaged: false);
        Format = FormatOptions[0];
        MarginOptions = Options(PageLayout.NormalMargin);
        Margin = MarginOptions[0];
    }

    /// <summary>La fenêtre est ouverte.</summary>
    [ObservableProperty]
    public partial bool IsOpen { get; private set; }

    /// <summary>La fiche à imprimer, telle qu'elle est enregistrée.</summary>
    [ObservableProperty]
    public partial SheetReading? Reading { get; private set; }

    /// <summary>
    /// Les images à imprimer, une par feuille, chacune sous son titre (les pages d'un schéma réseau, dans l'ordre de ses
    /// onglets) ; aucune quand on imprime une fiche.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSheet), nameof(Picture), nameof(PictureTitle), nameof(ChoosesSheets), nameof(PagesMessage))]
    public partial IReadOnlyList<PrintPicture> Pictures { get; private set; } = [];

    /// <summary>L'image de la feuille montrée dans l'aperçu ; rien quand on imprime une fiche.</summary>
    public BitmapSource? Picture => CurrentPicture?.Image;

    /// <summary>Le titre imprimé au-dessus de l'image de la feuille montrée.</summary>
    public string PictureTitle => CurrentPicture?.Title ?? string.Empty;

    private PrintPicture? CurrentPicture => Pictures.Count == 0 ? null : Pictures[Math.Clamp(CurrentPage, 1, Pictures.Count) - 1];

    /// <summary>On imprime une fiche, avec ses feuilles et leurs numéros ; pas des images.</summary>
    public bool IsSheet => Pictures.Count == 0;

    /// <summary>Les feuilles se choisissent (toutes ou certaines) : celles d'une fiche, ou plusieurs images.</summary>
    public bool ChoosesSheets => IsSheet || Pictures.Count > 1;

    /// <summary>En couleur ; sinon en noir et blanc, l'aperçu compris. Le choix reste d'une impression à l'autre.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGrayscale))]
    public partial bool IsColor { get; private set; } = true;

    /// <summary>En noir et blanc.</summary>
    public bool IsGrayscale => !IsColor;

    /// <summary>Le titre de la fenêtre.</summary>
    [ObservableProperty]
    public partial string Title { get; private set; } = PrintText.Print;

    /// <summary>Les imprimantes installées.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoPrinter))]
    public partial IReadOnlyList<string> Printers { get; private set; } = [];

    /// <summary>L'imprimante choisie.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanPrint))]
    public partial string? Printer { get; set; }

    /// <summary>La liste des imprimantes se lit.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoPrinter))]
    public partial bool IsLookingForPrinters { get; private set; }

    /// <summary>Le nombre de copies.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Summary))]
    public partial int Copies { get; set; } = 1;

    /// <summary>Toutes les feuilles s'impriment ; sinon, celles de <see cref="PagesText"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SomePages), nameof(PagesToPrint), nameof(PagesMessage), nameof(HasPagesError), nameof(ShowsPagesHelp), nameof(Summary), nameof(CanPrint), nameof(IsCurrentPrinted))]
    public partial bool AllPages { get; private set; } = true;

    /// <summary>Les numéros des feuilles à imprimer : « 1-2, 4 ».</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PagesToPrint), nameof(PagesMessage), nameof(HasPagesError), nameof(ShowsPagesHelp), nameof(Summary), nameof(CanPrint), nameof(IsCurrentPrinted))]
    public partial string PagesText { get; set; } = string.Empty;

    /// <summary>Recto seul ou recto verso.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOneSided), nameof(IsLongEdge), nameof(IsShortEdge), nameof(Summary))]
    public partial PrintSides Sides { get; private set; }

    /// <summary>En paysage.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPortrait), nameof(Layout))]
    public partial bool IsLandscape { get; private set; }

    /// <summary>Les formats de papier : A4, A5 et A6, celui de la fiche étant dit tel.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PrintFormatOption> FormatOptions { get; private set; }

    /// <summary>
    /// Le papier sur lequel on imprime. Par défaut celui de la mise en page de la fiche ; en choisir un autre refait les
    /// pages pour ce papier, sans toucher à la fiche.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Layout))]
    public partial PrintFormatOption Format { get; set; }

    /// <summary>Les choix de marges.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<PrintMarginOption> MarginOptions { get; private set; }

    /// <summary>Le choix de marges en cours.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustomMargin), nameof(Layout))]
    public partial PrintMarginOption Margin { get; set; }

    /// <summary>Les marges sur mesure, en centimètres, telles qu'on les tape.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Layout))]
    public partial string CustomMargin { get; set; } = "2";

    /// <summary>Les numéros de page s'impriment en bas, au format « 1/4 » ; avec l'en-tête du travail, s'il en a un.</summary>
    [ObservableProperty]
    public partial bool ShowsNumbers { get; set; } = true;

    /// <summary>L'en-tête et le pied propres à ce travail ; rien : le numéro « 1/4 », au milieu du bas.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NumbersLabel))]
    public partial PrintRunning? Running { get; private set; }

    /// <summary>Ce que dit la case des numéros.</summary>
    public string NumbersLabel => Running is null ? PrintText.Numbers : PrintText.RunningNumbers;

    /// <summary>Le nombre de feuilles de la fiche, mise en page comme elle sera imprimée ; zéro tant qu'il n'est pas connu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PagesToPrint), nameof(PagesMessage), nameof(HasPagesError), nameof(ShowsPagesHelp), nameof(Summary), nameof(CanPrint), nameof(PageLabel), nameof(IsCurrentPrinted), nameof(HasPages))]
    public partial int TotalPages { get; set; }

    /// <summary>La feuille montrée par l'aperçu, à partir de 1.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageLabel), nameof(IsCurrentPrinted), nameof(Picture), nameof(PictureTitle))]
    public partial int CurrentPage { get; private set; } = 1;

    /// <summary>L'aperçu se prépare : rien ne s'imprime avant qu'il soit prêt.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanPrint))]
    public partial bool IsPreparing { get; set; }

    /// <summary>Ce qui a empêché l'impression ; rien sinon.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    public partial string? Error { get; private set; }

    /// <summary>
    /// Ce que la fenêtre propose d'abord, réglé dans « Feuilles » (rangée 36C) et relu à chaque ouverture ; rien : recto seul,
    /// numéros, marges de la fiche, A4 pour une fiche sans fin.
    /// </summary>
    public Func<PrintDefaults>? Defaults { get; init; }

    /// <summary>La vue fournit les pages, mises en page : les feuilles demandées, avec ou sans numéros.</summary>
    internal Func<IReadOnlyList<int>, bool, DocumentPaginator?>? Paginator { get; set; }

    /// <summary>Le travail est parti : ce qu'il faut en dire.</summary>
    public Action<string>? Printed { get; set; }

    /// <summary>Il y a une erreur à montrer.</summary>
    public bool HasError => !string.IsNullOrEmpty(Error);

    /// <summary>Aucune imprimante n'est installée.</summary>
    public bool HasNoPrinter => !IsLookingForPrinters && Printers.Count == 0;

    /// <summary>Seules certaines feuilles s'impriment.</summary>
    public bool SomePages => !AllPages;

    /// <summary>Recto seul.</summary>
    public bool IsOneSided => Sides == PrintSides.OneSided;

    /// <summary>Recto verso, bord long.</summary>
    public bool IsLongEdge => Sides == PrintSides.LongEdge;

    /// <summary>Recto verso, bord court.</summary>
    public bool IsShortEdge => Sides == PrintSides.ShortEdge;

    /// <summary>En portrait.</summary>
    public bool IsPortrait => !IsLandscape;

    /// <summary>Les marges sont tapées.</summary>
    public bool IsCustomMargin => Margin.Kind == PrintMargin.Custom;

    /// <summary>L'aperçu a des feuilles à montrer.</summary>
    public bool HasPages => TotalPages > 0;

    /// <summary>La feuille telle qu'elle s'imprime : le papier, l'orientation et les marges choisis ici.</summary>
    public PageLayout Layout
    {
        get
        {
            var layout = new PageLayout(Format.Format, IsLandscape, MarginCm);
            return layout with { MarginCm = layout.EffectiveMarginCm };
        }
    }

    /// <summary>Les feuilles à imprimer, dans l'ordre ; aucune si la saisie ne se lit pas.</summary>
    public IReadOnlyList<int> PagesToPrint => AllPages ? [.. Enumerable.Range(1, Math.Max(0, TotalPages))] : PageSelection.Parse(PagesText, TotalPages) ?? [];

    /// <summary>La saisie des numéros ne se lit pas.</summary>
    public bool HasPagesError => SomePages && TotalPages > 0 && PagesToPrint.Count == 0 && !string.IsNullOrWhiteSpace(PagesText);

    /// <summary>La saisie des numéros se lit, ou attend encore : l'aide se montre.</summary>
    public bool ShowsPagesHelp => !HasPagesError;

    /// <summary>Sous le champ des numéros : comment les écrire, ou ce qui ne va pas.</summary>
    public string PagesMessage => string.Format(French, HasPagesError ? WrongFormat : IsSheet ? HelpFormat : PicturesHelpFormat, Math.Max(1, TotalPages));

    /// <summary>« 2 sur 4 ».</summary>
    public string PageLabel => TotalPages > 0 ? string.Format(French, SheetOfFormat, CurrentPage, TotalPages) : string.Empty;

    /// <summary>La feuille montrée fait partie de celles à imprimer.</summary>
    public bool IsCurrentPrinted => PagesToPrint.Contains(CurrentPage) || TotalPages == 0;

    /// <summary>« 3 feuilles à imprimer · 2 feuilles de papier ».</summary>
    public string Summary => string.Format(French, SummaryFormat, PagesToPrint.Count, PageSelection.PaperSheets(PagesToPrint.Count, Sides, Copies));

    /// <summary>Tout est prêt : une imprimante, des feuilles, un aperçu fini.</summary>
    public bool CanPrint => _service is not null && !string.IsNullOrEmpty(Printer) && TotalPages > 0 && PagesToPrint.Count > 0 && !IsPreparing;

    private double MarginCm => Margin.Kind switch
    {
        PrintMargin.Narrow => PageLayout.NarrowMargin,
        PrintMargin.Normal => PageLayout.NormalMargin,
        PrintMargin.Wide => PageLayout.WideMargin,
        PrintMargin.Custom => double.TryParse(CustomMargin.Replace("cm", string.Empty, StringComparison.OrdinalIgnoreCase).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var typed) && typed > 0
            ? typed
            : _sheetMargin,
        _ => _sheetMargin,
    };

    /// <summary>Ouvre la fenêtre sur une fiche : ses réglages repartent de la mise en page de la fiche.</summary>
    /// <param name="reading">La fiche.</param>
    /// <param name="sheet">Sa mise en page ; sans fin, elle s'imprime en portrait sur le papier choisi pour cela (A4 au départ), avec des marges normales.</param>
    /// <param name="running">L'en-tête et le pied propres à ce travail ; rien : le numéro « 1/4 ».</param>
    public void Open(SheetReading reading, PageLayout? sheet, PrintRunning? running = null)
    {
        ArgumentNullException.ThrowIfNull(reading);
        var defaults = Defaults?.Invoke() ?? PrintDefaults.Default;
        var layout = sheet is { IsPaged: true } ? sheet : new PageLayout(defaults.Endless is PageFormat.A4 or PageFormat.A5 or PageFormat.A6 ? defaults.Endless : PageFormat.A4);
        FormatOptions = Formats(layout.Format, sheet is { IsPaged: true });
        Format = FormatOptions.Single(option => option.Format == layout.Format);
        _sheetMargin = layout.EffectiveMarginCm;
        _sheetTitle = reading.Title;
        Error = null;
        Title = string.Format(French, TitleFormat, reading.Title);
        MarginOptions = Options(_sheetMargin);
        Margin = MarginOptions.First(option => option.Kind == defaults.Margins switch
        {
            PrintMarginChoice.Narrow => PrintMargin.Narrow,
            PrintMarginChoice.Normal => PrintMargin.Normal,
            PrintMarginChoice.Wide => PrintMargin.Wide,
            _ => PrintMargin.Sheet,
        });
        CustomMargin = _sheetMargin.ToString("0.##", French);
        IsLandscape = layout.Landscape;
        Copies = 1;
        AllPages = true;
        PagesText = string.Empty;
        ShowsNumbers = defaults.Numbers;
        Sides = defaults.Duplex switch
        {
            PrintDuplex.LongEdge => PrintSides.LongEdge,
            PrintDuplex.ShortEdge => PrintSides.ShortEdge,
            _ => PrintSides.OneSided,
        };
        TotalPages = 0;
        CurrentPage = 1;
        IsPreparing = true;
        OnPropertyChanged(nameof(Layout));
        Pictures = [];
        Running = running;
        Reading = reading;
        IsOpen = true;
        _ = ReadPrintersAsync();
    }

    /// <summary>
    /// Le même texte, refait avec les numéros de page de son sommaire : l'aperçu le remet en page, les réglages ne bougent pas.
    /// </summary>
    /// <returns>Le texte refait est à mettre en page : la fenêtre imprime bien un travail qui a son en-tête.</returns>
    internal bool Renumber(SheetReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);
        if (Running is null || Reading is null)
        {
            return false;
        }
        IsPreparing = true;
        Reading = reading;
        return true;
    }

    /// <summary>
    /// Ouvre la fenêtre sur une image seule (un schéma réseau d'une page) : une feuille A4, en paysage si l'image est plus
    /// large que haute, avec des marges étroites ; son titre en haut, l'image entière dans la place qui reste.
    /// </summary>
    /// <param name="title">Le titre, imprimé au-dessus de l'image et donné au travail d'impression.</param>
    /// <param name="picture">L'image.</param>
    public void OpenPicture(string title, BitmapSource picture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        OpenPictures(title, [new PrintPicture(title, picture)]);
    }

    /// <summary>
    /// Ouvre la fenêtre sur des images, une par feuille, chacune sous son titre (les pages d'un schéma réseau, dans l'ordre
    /// de ses onglets) : des feuilles A4, en paysage si la plupart des images sont plus larges que hautes, avec des marges
    /// étroites. Toutes s'impriment ; « Certaines » propose déjà la feuille <paramref name="shown"/>, où l'aperçu s'ouvre.
    /// </summary>
    /// <param name="title">Le titre donné au travail d'impression.</param>
    /// <param name="pictures">Les images, dans l'ordre des feuilles ; au moins une.</param>
    /// <param name="shown">La feuille montrée d'abord, à partir de 1 (la page que l'on regardait).</param>
    public void OpenPictures(string title, IReadOnlyList<PrintPicture> pictures, int shown = 1)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(pictures);
        ArgumentOutOfRangeException.ThrowIfZero(pictures.Count);
        var first = Math.Clamp(shown, 1, pictures.Count);
        FormatOptions = Formats(PageFormat.A4, isPaged: false);
        Format = FormatOptions[0];
        _sheetMargin = PageLayout.NarrowMargin;
        _sheetTitle = title;
        Error = null;
        Title = string.Format(French, TitleFormat, title);
        MarginOptions = [.. Options(_sheetMargin).Where(option => option.Kind != PrintMargin.Sheet)];
        Margin = MarginOptions[0];
        CustomMargin = _sheetMargin.ToString("0.##", French);
        IsLandscape = 2 * pictures.Count(picture => picture.Image.PixelWidth > picture.Image.PixelHeight) > pictures.Count;
        Copies = 1;
        AllPages = true;
        PagesText = pictures.Count > 1 ? first.ToString(CultureInfo.InvariantCulture) : string.Empty;
        Sides = PrintSides.OneSided;
        Reading = null;
        Running = null;
        Pictures = pictures;
        TotalPages = pictures.Count;
        CurrentPage = first;
        IsPreparing = false;
        OnPropertyChanged(nameof(Layout));
        IsOpen = true;
        _ = ReadPrintersAsync();
    }

    /// <summary>Ferme la fenêtre sans imprimer.</summary>
    public void Close()
    {
        _request++;
        IsOpen = false;
        Reading = null;
        Running = null;
        Pictures = [];
    }

    /// <summary>Envoie le travail à l'imprimante. La fenêtre se ferme s'il est parti ; sinon elle dit pourquoi.</summary>
    /// <returns>Le travail est parti.</returns>
    public bool Print()
    {
        if (!CanPrint || _service is null || Printer is not { } printer)
        {
            return false;
        }
        var pages = Paginator?.Invoke(PagesToPrint, ShowsNumbers);
        if (pages is null)
        {
            Error = PrintText.PrintFailed(PrintText.Preparing);
            return false;
        }
        Error = _service.Print(new PrintJob(printer, _sheetTitle, Layout, Sides, Copies, IsColor), pages);
        if (Error is not null)
        {
            return false;
        }
        // Ce qui est dit l'est avant que la fenêtre se ferme : qui attend sa fermeture sait déjà que le travail est parti.
        Printed?.Invoke(string.Format(French, SentFormat, printer));
        Close();
        return true;
    }

    partial void OnCopiesChanged(int value)
    {
        var bounded = Math.Clamp(value, 1, MaximumCopies);
        if (bounded != value)
        {
            Copies = bounded;
        }
    }

    partial void OnTotalPagesChanged(int value)
    {
        if (CurrentPage > Math.Max(1, value))
        {
            CurrentPage = Math.Max(1, value);
        }
    }

    /// <summary>Une copie de plus (« + ») ou de moins.</summary>
    [RelayCommand]
    private void NudgeCopies(string? direction) => Copies += direction == "+" ? 1 : -1;

    /// <summary>Toutes les feuilles (« all ») ou certaines.</summary>
    [RelayCommand]
    private void SetPages(string? choice) => AllPages = choice == "all";

    /// <summary>Recto seul (« one »), bord long (« long ») ou bord court (« short »).</summary>
    [RelayCommand]
    private void SetSides(string? choice) => Sides = choice switch
    {
        "long" => PrintSides.LongEdge,
        "short" => PrintSides.ShortEdge,
        _ => PrintSides.OneSided,
    };

    /// <summary>Noir et blanc (« gray ») ou couleur.</summary>
    [RelayCommand]
    private void SetColor(string? choice) => IsColor = choice != "gray";

    /// <summary>Paysage (« landscape ») ou portrait.</summary>
    [RelayCommand]
    private void SetOrientation(string? choice) => IsLandscape = choice == "landscape";

    /// <summary>La feuille suivante (« + ») ou précédente de l'aperçu.</summary>
    [RelayCommand]
    private void Turn(string? direction) => CurrentPage = Math.Clamp(CurrentPage + (direction == "+" ? 1 : -1), 1, Math.Max(1, TotalPages));

    /// <summary>Les trois formats ; celui de la mise en page de la fiche, quand elle en a une, le dit dans son nom.</summary>
    private static List<PrintFormatOption> Formats(PageFormat ofSheet, bool isPaged) =>
    [
        .. new (PageFormat Format, string Label)[] { (PageFormat.A4, PrintText.PaperA4), (PageFormat.A5, PrintText.PaperA5), (PageFormat.A6, PrintText.PaperA6) }
            .Select(format => new PrintFormatOption(format.Format, isPaged && format.Format == ofSheet ? string.Format(French, PaperOfSheetFormat, format.Label) : format.Label)),
    ];

    private static List<PrintMarginOption> Options(double sheetMargin) =>
    [
        new(PrintMargin.Sheet, string.Format(French, OfSheetFormat, sheetMargin.ToString("0.##", French))),
        new(PrintMargin.Narrow, PrintText.MarginsNarrow),
        new(PrintMargin.Normal, PrintText.MarginsNormal),
        new(PrintMargin.Wide, PrintText.MarginsWide),
        new(PrintMargin.Custom, PrintText.MarginsCustom),
    ];

    private async Task ReadPrintersAsync()
    {
        if (_service is not { } service)
        {
            Printers = [];
            return;
        }
        var request = ++_request;
        IsLookingForPrinters = true;
        var printers = await Task.Run(service.Printers).ConfigureAwait(true);
        // Une recherche dépassée se tait : la dernière cherche peut-être encore, et c'est elle qui dira qu'elle a fini.
        if (request != _request)
        {
            return;
        }
        IsLookingForPrinters = false;
        Printers = [.. printers.Select(printer => printer.Name)];
        // L'imprimante déjà choisie reste, tant qu'elle existe ; sinon celle de Windows, sinon la première.
        if (Printer is null || !Printers.Contains(Printer))
        {
            Printer = printers.FirstOrDefault(printer => printer.IsDefault)?.Name ?? (Printers.Count > 0 ? Printers[0] : null);
        }
        OnPropertyChanged(nameof(CanPrint));
    }
}
