using System.Buffers;
using System.Text.Encodings.Web;
using System.Text.Json;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;

namespace KyfRev.Infrastructure.Windows;

/// <summary>
/// Les préférences de ce poste, gardées dans <c>preferences.json</c>, parmi ses données propres
/// (<see cref="VaultLocations.LocalData"/>), jamais dans le coffre. Un fichier absent ou illisible
/// rend les valeurs par défaut ; une valeur inconnue rend la sienne, sans toucher aux autres.
/// </summary>
public sealed class MachinePreferencesFile : IMachinePreferencesStore
{
    private const int Format = 1;

    /// <summary>Un fichier de réglages à importer ne pèse pas plus : au-delà, ce n'en est pas un.</summary>
    private const int MaximumImport = 4 * 1024 * 1024;

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly Dictionary<string, ThemePreference> Themes = new(StringComparer.Ordinal)
    {
        ["systeme"] = ThemePreference.System,
        ["clair"] = ThemePreference.Light,
        ["sombre"] = ThemePreference.Dark,
        ["ardoise"] = ThemePreference.Slate,
    };

    private static readonly Dictionary<string, ReadingWidth> Widths = new(StringComparer.Ordinal)
    {
        ["limitee"] = ReadingWidth.Comfortable,
        ["pleine"] = ReadingWidth.Full,
    };

    private static readonly Dictionary<string, ReadingColumn> Columns = new(StringComparer.Ordinal)
    {
        ["etroite"] = ReadingColumn.Narrow,
        ["confortable"] = ReadingColumn.Comfortable,
        ["large"] = ReadingColumn.Wide,
    };

    private static readonly Dictionary<string, ReadingTextSize> TextSizes = new(StringComparer.Ordinal)
    {
        ["normale"] = ReadingTextSize.Normal,
        ["grande"] = ReadingTextSize.Large,
        ["tres-grande"] = ReadingTextSize.ExtraLarge,
    };

    private static readonly Dictionary<string, ReadingLineSpacing> LineSpacings = new(StringComparer.Ordinal)
    {
        ["normal"] = ReadingLineSpacing.Normal,
        ["aere"] = ReadingLineSpacing.Airy,
    };

    private static readonly Dictionary<string, ReadingFont> Fonts = new(StringComparer.Ordinal)
    {
        ["sans"] = ReadingFont.Sans,
        ["serif"] = ReadingFont.Serif,
        ["manuscrite"] = ReadingFont.Handwriting,
        ["feutre"] = ReadingFont.Marker,
        ["machine"] = ReadingFont.Typewriter,
    };

    private static readonly Dictionary<string, StartView> StartViews = new(StringComparer.Ordinal)
    {
        ["aujourdhui"] = StartView.Today,
        ["carnet"] = StartView.Sheets,
        ["derniere"] = StartView.Last,
    };

    private static readonly Dictionary<string, SheetOpening> SheetOpenings = new(StringComparer.Ordinal)
    {
        ["lire"] = SheetOpening.Read,
        ["reviser-si-due"] = SheetOpening.ReviseIfDue,
        ["ecrire"] = SheetOpening.Write,
        ["derniere"] = SheetOpening.Last,
    };

    private static readonly Dictionary<string, SpellingLanguages> Languages = new(StringComparer.Ordinal)
    {
        ["fr"] = SpellingLanguages.French,
        ["fr,en"] = SpellingLanguages.FrenchAndEnglish,
        ["en"] = SpellingLanguages.English,
    };

    private static readonly Dictionary<string, PrintDuplex> Duplexes = new(StringComparer.Ordinal)
    {
        ["non"] = PrintDuplex.None,
        ["bord-long"] = PrintDuplex.LongEdge,
        ["bord-court"] = PrintDuplex.ShortEdge,
    };

    private static readonly Dictionary<string, PrintMarginChoice> PrintMargins = new(StringComparer.Ordinal)
    {
        ["fiche"] = PrintMarginChoice.Sheet,
        ["etroites"] = PrintMarginChoice.Narrow,
        ["normales"] = PrintMarginChoice.Normal,
        ["larges"] = PrintMarginChoice.Wide,
    };

    private static readonly Dictionary<string, PageFormat> PrintFormats = new(StringComparer.Ordinal)
    {
        ["a4"] = PageFormat.A4,
        ["a5"] = PageFormat.A5,
        ["a6"] = PageFormat.A6,
    };

    private static readonly Dictionary<string, ConversionKind> ConversionKinds = new(StringComparer.Ordinal)
    {
        ["chiffrement"] = ConversionKind.Encryption,
        ["dechiffrement"] = ConversionKind.Decryption,
        ["renouvellement"] = ConversionKind.Renewal,
    };

    private readonly string _file;

    /// <summary>Les préférences gardées dans le dossier <paramref name="folder"/>.</summary>
    public MachinePreferencesFile(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        _file = Path.Combine(folder, "preferences.json");
    }

    /// <inheritdoc/>
    public MachinePreferences Load()
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllBytes(_file));
            return document.RootElement.ValueKind == JsonValueKind.Object ? Read(document.RootElement) : new MachinePreferences();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new MachinePreferences();
        }
    }

    /// <inheritdoc/>
    public bool Save(MachinePreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        // Forcé sur le disque : la note d'une conversion du coffre (rangée 61) doit survivre à la coupure qu'elle signalera.
        return Write(_file, Bytes(preferences), durable: true);
    }

    /// <inheritdoc/>
    public bool Export(MachinePreferences preferences, string path)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Write(path, Bytes(preferences.Portable()));
    }

    /// <inheritdoc/>
    public MachinePreferences? Import(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        try
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length > MaximumImport)
            {
                return null;
            }
            using var document = JsonDocument.Parse(bytes);
            // Un fichier de réglages porte son format : un autre fichier .json n'est pas pris pour des réglages.
            return document.RootElement.ValueKind == JsonValueKind.Object && document.RootElement.TryGetProperty("format", out var format) && format.ValueKind == JsonValueKind.Number
                ? Read(document.RootElement).Portable()
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static bool Write(string path, ReadOnlySpan<byte> bytes, bool durable = false)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            LocalFile.Replace(path, bytes, durable);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static byte[] Bytes(MachinePreferences preferences)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteNumber("format", Format);
            writer.WriteString("theme", Name(Themes, preferences.Theme));
            writer.WriteNumber("zoom", preferences.Zoom);
            writer.WriteNumber("zoomFiche", preferences.SheetZoom);
            // La mise en page ne s'écrit que si elle a été choisie : un fichier sans elle se lit comme avant.
            if (preferences.Page.IsPaged)
            {
                writer.WriteString("miseEnPage", preferences.Page.Written());
            }
            if (preferences.SheetPages.Items.Count > 0)
            {
                writer.WriteStartObject("misesEnPage");
                foreach (var (sheet, layout) in preferences.SheetPages.Items)
                {
                    writer.WriteString(sheet, layout.Written());
                }
                writer.WriteEndObject();
            }
            if (preferences.Paper != PaperChoices.Default)
            {
                writer.WriteBoolean("papier", preferences.Paper.IsOn);
                writer.WriteStartObject("papiers");
                foreach (var format in PaperStyles.Formats)
                {
                    writer.WriteString(PaperStyles.FormatName(format), PaperStyles.Name(preferences.Paper.Of(format)));
                }
                writer.WriteEndObject();
            }
            if (preferences.MenuOrder.Length > 0)
            {
                writer.WriteString("menu", preferences.MenuOrder);
            }
            if (preferences.HiddenMenu.Length > 0)
            {
                writer.WriteString("menuMasque", preferences.HiddenMenu);
            }
            if (preferences.Shortcuts.Length > 0)
            {
                writer.WriteString("raccourcis", preferences.Shortcuts);
            }
            if (preferences.FirstUse.Length > 0)
            {
                writer.WriteString("premiereUtilisation", preferences.FirstUse);
            }
            writer.WriteString("largeur", Name(Widths, preferences.Width));
            writer.WriteString("colonne", Name(Columns, preferences.Column));
            writer.WriteString("taille", Name(TextSizes, preferences.TextSize));
            writer.WriteString("interligne", Name(LineSpacings, preferences.LineSpacing));
            writer.WriteString("police", Name(Fonts, preferences.Font));
            writer.WriteBoolean("concentration", preferences.FocusMode);
            writer.WriteBoolean("rubanReduit", preferences.RibbonReduced);
            writer.WriteBoolean("aujourdhuiColonneRepliee", preferences.TodaySideFolded);
            writer.WriteBoolean("motsDefinis", preferences.MarkDefinedWords);
            writer.WriteBoolean("captureGlobale", preferences.GlobalCapture);
            writer.WriteBoolean("fermerDansBarre", preferences.CloseToTray);
            writer.WriteBoolean("lancementSession", preferences.StartWithSession);
            writer.WriteBoolean("lancementReduit", preferences.StartInTray);
            writer.WriteBoolean("bulleBarreVue", preferences.TrayTipShown);
            WriteMeasures(writer, preferences);
            writer.WriteBoolean("majAuDemarrage", preferences.CheckUpdatesAtStartup);
            writer.WriteBoolean("animationsReduites", preferences.ReducedMotion);
            writer.WriteNumber("animationsCoupees", (int)preferences.MotionOff);
            writer.WriteBoolean("contrasteEleve", preferences.HighContrast);
            writer.WriteBoolean("ciblesAgrandies", preferences.LargerTargets);
            if (preferences.Voice is { } voice)
            {
                writer.WriteString("voix", voice);
            }
            writer.WriteNumber("vitesse", preferences.Rate);
            WriteChoices(writer, preferences);
            WriteLeftovers(writer, preferences.ConversionLeftovers);
            writer.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }

    private static MachinePreferences Read(JsonElement root)
    {
        var defaults = new MachinePreferences();
        return new MachinePreferences
        {
            Theme = Choice(root, "theme", Themes, defaults.Theme),
            Zoom = Number(root, "zoom", defaults.Zoom),
            SheetZoom = Number(root, "zoomFiche", defaults.SheetZoom),
            Page = PageLayout.Parse(root.TryGetProperty("miseEnPage", out var page) && page.ValueKind == JsonValueKind.String ? page.GetString() : null),
            SheetPages = SheetPages(root),
            Paper = Paper(root),
            MenuOrder = Text(root, "menu"),
            HiddenMenu = Text(root, "menuMasque"),
            Shortcuts = Text(root, "raccourcis"),
            FirstUse = Text(root, "premiereUtilisation"),
            Width = Choice(root, "largeur", Widths, defaults.Width),
            Column = Choice(root, "colonne", Columns, defaults.Column),
            TextSize = Choice(root, "taille", TextSizes, defaults.TextSize),
            LineSpacing = Choice(root, "interligne", LineSpacings, defaults.LineSpacing),
            Font = Choice(root, "police", Fonts, defaults.Font),
            FocusMode = Flag(root, "concentration", defaults.FocusMode),
            RibbonReduced = Flag(root, "rubanReduit", defaults.RibbonReduced),
            TodaySideFolded = Flag(root, "aujourdhuiColonneRepliee", defaults.TodaySideFolded),
            MarkDefinedWords = Flag(root, "motsDefinis", defaults.MarkDefinedWords),
            GlobalCapture = Flag(root, "captureGlobale", defaults.GlobalCapture),
            CloseToTray = Flag(root, "fermerDansBarre", defaults.CloseToTray),
            StartWithSession = Flag(root, "lancementSession", defaults.StartWithSession),
            StartInTray = Flag(root, "lancementReduit", defaults.StartInTray),
            TrayTipShown = Flag(root, "bulleBarreVue", defaults.TrayTipShown),
            DailyReminder = Flag(root, "rappelDuJour", defaults.DailyReminder),
            DailyReminderTime = TimeOnly.TryParseExact(Text(root, "rappelHeure"), "HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var time) ? time : defaults.DailyReminderTime,
            DailyReminderDay = DateOnly.TryParseExact(Text(root, "rappelDonneLe"), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var given) ? given : defaults.DailyReminderDay,
            ResistThreshold = (int)Math.Clamp(Number(root, "resistentApres", defaults.ResistThreshold), Resistance.MinimumThreshold, Resistance.MaximumThreshold),
            ResistOnToday = Flag(root, "resistentSurAujourdhui", defaults.ResistOnToday),
            ResistDismissed = Text(root, "resistentEcartes"),
            RelearnInSession = Flag(root, "revoirEnFinDeSeance", defaults.RelearnInSession),
            TodayFile = Flag(root, "aujourdhuiEnFichier", defaults.TodayFile),
            TodayFileReadsChecks = Flag(root, "aujourdhuiLireCases", defaults.TodayFileReadsChecks),
            TodayFileAnswered = DateOnly.TryParseExact(Text(root, "aujourdhuiRelu"), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var answered) ? answered : defaults.TodayFileAnswered,
            RelearnReturns = (int)Math.Clamp(Number(root, "retoursParElement", defaults.RelearnReturns), RelearnRules.MinimumReturns, RelearnRules.MaximumReturns),
            RelearnMaximum = (int)Math.Clamp(Number(root, "revusEnFinAuPlus", defaults.RelearnMaximum), RelearnRules.MinimumMaximum, RelearnRules.MaximumMaximum),
            CheckUpdatesAtStartup = Flag(root, "majAuDemarrage", defaults.CheckUpdatesAtStartup),
            ReducedMotion = Flag(root, "animationsReduites", defaults.ReducedMotion),
            // Un nombre qui ne dit rien de connu ne coupe rien d'inconnu : seules les familles qui existent sont gardées.
            MotionOff = (MotionFamilies)((int)Number(root, "animationsCoupees", (int)defaults.MotionOff) & (int)MotionFamilies.All),
            HighContrast = Flag(root, "contrasteEleve", defaults.HighContrast),
            LargerTargets = Flag(root, "ciblesAgrandies", defaults.LargerTargets),
            Voice = root.TryGetProperty("voix", out var voice) && voice.ValueKind == JsonValueKind.String ? voice.GetString() : defaults.Voice,
            Rate = Number(root, "vitesse", defaults.Rate),
            FirstView = Choice(root, "vueOuverture", StartViews, defaults.FirstView),
            LastView = Text(root, "derniereVue"),
            SheetOpening = Choice(root, "ouvertureFiche", SheetOpenings, defaults.SheetOpening),
            SheetModes = Names(root, "modesFiches"),
            SpellCheck = Flag(root, "correcteur", defaults.SpellCheck),
            SpellLanguages = Choice(root, "langues", Languages, defaults.SpellLanguages),
            Print = PrintOf(root),
            BackupFolders = Names(root, "dossiersSauvegardes"),
            AssistantEnabled = Flag(root, "assistant", defaults.AssistantEnabled),
            AssistantVaults = Names(root, "assistantCoffres"),
            AssistantTexts = Names(root, "assistantTextes"),
            ConversionLeftovers = Leftovers(root),
        };
    }

    /// <summary>
    /// Les dossiers temporaires de conversion notés (rangée 61) : écrits seulement s'il y en a, pour qu'un poste qui n'en a pas
    /// garde le même fichier qu'avant eux. L'heure de chaque note s'écrit en ISO 8601, telle quelle, avec son décalage ; le
    /// poste qui l'a notée, par son nom, pour qu'une copie portable emportée ailleurs la laisse à ce poste. L'identifiant du
    /// dossier s'écrit seulement s'il a pu être lu.
    /// </summary>
    private static void WriteLeftovers(Utf8JsonWriter writer, ConversionLeftovers leftovers)
    {
        if (leftovers.Items.Count == 0)
        {
            return;
        }
        writer.WriteStartArray("conversionsRestees");
        foreach (var leftover in leftovers.Items)
        {
            writer.WriteStartObject();
            writer.WriteString("dossier", leftover.Folder);
            writer.WriteString("destination", leftover.Destination);
            writer.WriteString("sorte", Name(ConversionKinds, leftover.Kind));
            writer.WriteString("le", leftover.NotedAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
            writer.WriteString("poste", leftover.Machine);
            if (leftover.Identity is { } identity)
            {
                writer.WriteString("identifiant", identity.ToString());
            }
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
    }

    /// <summary>
    /// Les dossiers temporaires de conversion notés, relus entrée par entrée : une entrée incomplète, d'une sorte inconnue,
    /// d'une heure illisible ou d'un chemin qui n'est pas complet est passée, sans toucher aux autres. Ils sont rangés du plus
    /// ancien au plus récent ; un dossier déjà lu (sans tenir compte de la casse) et les plus anciens au-delà du maximum sont
    /// passés. Une entrée sans poste, écrite avant qu'il le soit, est de ce poste. Une entrée sans identifiant n'en a pas ; un
    /// identifiant mal formé, lui, fait passer l'entrée : pris pour une absence, il laisserait effacer un autre dossier.
    /// </summary>
    private static ConversionLeftovers Leftovers(JsonElement root)
    {
        if (!root.TryGetProperty("conversionsRestees", out var entries) || entries.ValueKind != JsonValueKind.Array)
        {
            return ConversionLeftovers.None;
        }
        var read = new List<ConversionLeftover>();
        foreach (var entry in entries.EnumerateArray().Where(entry => entry.ValueKind == JsonValueKind.Object))
        {
            var folder = Text(entry, "dossier");
            var destination = Text(entry, "destination");
            if (Path.IsPathFullyQualified(folder) && Path.IsPathFullyQualified(destination)
                && ConversionKinds.TryGetValue(Text(entry, "sorte"), out var kind)
                && DateTimeOffset.TryParseExact(Text(entry, "le"), "O", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var noted)
                && TryIdentity(entry, out var identity))
            {
                var leftover = new ConversionLeftover(folder, destination, kind, noted) { Identity = identity };
                read.Add(Text(entry, "poste") is { Length: > 0 } machine ? leftover with { Machine = machine } : leftover);
            }
        }
        return ConversionLeftovers.Of(read);
    }

    /// <summary>
    /// L'identifiant du dossier noté dans <paramref name="entry"/>, ou rien si elle n'en a pas ; faux s'il y est, mais ne se
    /// lit pas (un nombre, un texte vide ou d'une autre forme).
    /// </summary>
    private static bool TryIdentity(JsonElement entry, out FolderIdentity? identity)
    {
        identity = null;
        if (!entry.TryGetProperty("identifiant", out _))
        {
            return true;
        }
        if (!FolderIdentity.TryParse(Text(entry, "identifiant"), out var read))
        {
            return false;
        }
        identity = read;
        return true;
    }

    /// <summary>
    /// Le rappel du jour et « Qui résistent » (rangée 32) : écrits seulement quand ils ne sont plus ceux de départ, pour
    /// qu'un fichier qui ne s'en sert pas reste tel qu'il était.
    /// </summary>
    private static void WriteMeasures(Utf8JsonWriter writer, MachinePreferences preferences)
    {
        var defaults = new MachinePreferences();
        if (preferences.DailyReminder)
        {
            writer.WriteBoolean("rappelDuJour", true);
        }
        if (preferences.DailyReminderTime != defaults.DailyReminderTime)
        {
            writer.WriteString("rappelHeure", preferences.DailyReminderTime.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture));
        }
        if (preferences.DailyReminderDay is { } day)
        {
            writer.WriteString("rappelDonneLe", day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        }
        if (preferences.ResistThreshold != defaults.ResistThreshold)
        {
            writer.WriteNumber("resistentApres", preferences.ResistThreshold);
        }
        if (!preferences.ResistOnToday)
        {
            writer.WriteBoolean("resistentSurAujourdhui", false);
        }
        if (preferences.ResistDismissed.Length > 0)
        {
            writer.WriteString("resistentEcartes", preferences.ResistDismissed);
        }
        if (!preferences.RelearnInSession)
        {
            writer.WriteBoolean("revoirEnFinDeSeance", false);
        }
        if (preferences.RelearnReturns != defaults.RelearnReturns)
        {
            writer.WriteNumber("retoursParElement", preferences.RelearnReturns);
        }
        if (preferences.RelearnMaximum != defaults.RelearnMaximum)
        {
            writer.WriteNumber("revusEnFinAuPlus", preferences.RelearnMaximum);
        }
        if (preferences.TodayFile)
        {
            writer.WriteBoolean("aujourdhuiEnFichier", true);
        }
        if (!preferences.TodayFileReadsChecks)
        {
            writer.WriteBoolean("aujourdhuiLireCases", false);
        }
        if (preferences.TodayFileAnswered is { } answered)
        {
            writer.WriteString("aujourdhuiRelu", answered.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    /// <summary>
    /// Les réglages de la rangée 36C : chacun ne s'écrit que s'il diffère de sa valeur de départ, pour qu'un poste qui ne les
    /// touche pas garde le même fichier qu'avant eux.
    /// </summary>
    private static void WriteChoices(Utf8JsonWriter writer, MachinePreferences preferences)
    {
        var defaults = new MachinePreferences();
        if (preferences.FirstView != defaults.FirstView)
        {
            writer.WriteString("vueOuverture", Name(StartViews, preferences.FirstView));
        }
        if (preferences.LastView.Length > 0)
        {
            writer.WriteString("derniereVue", preferences.LastView);
        }
        if (preferences.SheetOpening != defaults.SheetOpening)
        {
            writer.WriteString("ouvertureFiche", Name(SheetOpenings, preferences.SheetOpening));
        }
        WriteNames(writer, "modesFiches", preferences.SheetModes);
        if (preferences.SpellCheck != defaults.SpellCheck)
        {
            writer.WriteBoolean("correcteur", preferences.SpellCheck);
        }
        if (preferences.SpellLanguages != defaults.SpellLanguages)
        {
            writer.WriteString("langues", Name(Languages, preferences.SpellLanguages));
        }
        if (preferences.Print != PrintDefaults.Default)
        {
            writer.WriteStartObject("impression");
            writer.WriteString("rectoVerso", Name(Duplexes, preferences.Print.Duplex));
            writer.WriteBoolean("numeros", preferences.Print.Numbers);
            writer.WriteString("marges", Name(PrintMargins, preferences.Print.Margins));
            writer.WriteString("sansFin", PrintFormats.FirstOrDefault(entry => entry.Value == preferences.Print.Endless, new("a4", PageFormat.A4)).Key);
            writer.WriteEndObject();
        }
        WriteNames(writer, "dossiersSauvegardes", preferences.BackupFolders);
        if (preferences.AssistantEnabled)
        {
            writer.WriteBoolean("assistant", true);
        }
        WriteNames(writer, "assistantCoffres", preferences.AssistantVaults);
        WriteNames(writer, "assistantTextes", preferences.AssistantTexts);
    }

    private static void WriteNames(Utf8JsonWriter writer, string name, NamedValues values)
    {
        if (values.Items.Count == 0)
        {
            return;
        }
        writer.WriteStartObject(name);
        foreach (var (key, value) in values.Items)
        {
            writer.WriteString(key, value);
        }
        writer.WriteEndObject();
    }

    private static NamedValues Names(JsonElement root, string name)
    {
        var values = NamedValues.None;
        if (root.TryGetProperty(name, out var entries) && entries.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in entries.EnumerateObject().Where(entry => entry.Name.Length > 0 && entry.Value.ValueKind == JsonValueKind.String))
            {
                values = values.With(entry.Name, entry.Value.GetString());
            }
        }
        return values;
    }

    private static PrintDefaults PrintOf(JsonElement root)
    {
        var defaults = PrintDefaults.Default;
        if (!root.TryGetProperty("impression", out var print) || print.ValueKind != JsonValueKind.Object)
        {
            return defaults;
        }
        return new PrintDefaults(
            Choice(print, "rectoVerso", Duplexes, defaults.Duplex),
            Flag(print, "numeros", defaults.Numbers),
            Choice(print, "marges", PrintMargins, defaults.Margins),
            Choice(print, "sansFin", PrintFormats, defaults.Endless));
    }

    private static string Name<T>(Dictionary<string, T> names, T value)
        where T : struct, Enum =>
        names.First(entry => entry.Value.Equals(value)).Key;

    private static T Choice<T>(JsonElement root, string name, Dictionary<string, T> names, T fallback)
        where T : struct, Enum =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && names.TryGetValue(value.GetString()!, out var known) ? known : fallback;

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    private static PaperChoices Paper(JsonElement root)
    {
        var choices = PaperChoices.Default with { IsOn = Flag(root, "papier", false) };
        if (root.TryGetProperty("papiers", out var papers) && papers.ValueKind == JsonValueKind.Object)
        {
            foreach (var format in PaperStyles.Formats)
            {
                if (papers.TryGetProperty(PaperStyles.FormatName(format), out var name) && name.ValueKind == JsonValueKind.String)
                {
                    choices = choices.With(format, PaperStyles.Parse(name.GetString()));
                }
            }
        }
        return choices;
    }

    private static SheetPageLayouts SheetPages(JsonElement root)
    {
        var layouts = SheetPageLayouts.None;
        if (root.TryGetProperty("misesEnPage", out var pages) && pages.ValueKind == JsonValueKind.Object)
        {
            foreach (var entry in pages.EnumerateObject().Where(entry => entry.Name.Length > 0 && entry.Value.ValueKind == JsonValueKind.String))
            {
                layouts = layouts.With(entry.Name, PageLayout.Parse(entry.Value.GetString()));
            }
        }
        return layouts;
    }

    private static double Number(JsonElement root, string name, double fallback) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.GetDouble() > 0 ? value.GetDouble() : fallback;

    private static bool Flag(JsonElement root, string name, bool fallback) =>
        root.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : fallback;
}
