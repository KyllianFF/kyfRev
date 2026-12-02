using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Text;
using KyfRev.Application.UseCases;
using KyfRev.Domain.Reviews;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Les textes de « Aujourd'hui sur le téléphone » (rangée 35D) : le réglage, l'avertissement du coffre chiffré, la question.</summary>
public static class TodayFileText
{
    /// <summary>Le titre du réglage.</summary>
    public const string SettingTitle = "Aujourd'hui, aussi en fichier";

    /// <summary>D'autres mots qui mènent au réglage, dans la recherche des paramètres.</summary>
    public const string Words = "téléphone mobile markdown synchronisation cases cochées Aujourd'hui.md";

    /// <summary>Où il est retenu.</summary>
    public const string OnThisComputer = "Retenu sur cet ordinateur. Coupé au départ.";

    /// <summary>Ce que fait le réglage.</summary>
    public const string Help = "kyfRev écrit Aujourd'hui.md à la racine du coffre : ce qui est à réviser, une case par élément, les définitions repliées. Votre synchronisation (Proton Drive, OneDrive…) le porte au téléphone ; n'importe quelle application Markdown l'ouvre.";

    /// <summary>L'interrupteur.</summary>
    public const string Write = "Le réécrire à l'ouverture de kyfRev et chaque matin à 7 h";

    /// <summary>Ce qu'il faut pour que l'écriture de 7 h ait lieu.</summary>
    public const string WriteHelp = "Il faut que kyfRev tourne, même réduit ; sinon, le fichier est réécrit à l'ouverture suivante.";

    /// <summary>La case des cases cochées.</summary>
    public const string ReadChecks = "Lire les cases cochées à l'ouverture suivante";

    /// <summary>Ce qu'elle fait.</summary>
    public const string ReadChecksHelp = "kyfRev propose de les enregistrer ; rien n'est compté sans votre accord. Une case barrée, [-], dit « J'avais oublié ».";

    /// <summary>« Fichier : Coffre\Aujourd'hui.md · réécrit par kyfRev ; seules les cases cochées sont relues. ».</summary>
    public static string FileOf(string? vault) =>
        $"Fichier : {(string.IsNullOrWhiteSpace(vault) ? "Coffre" : vault)}\\{TodayFile.FileName} · réécrit par kyfRev ; seules les cases cochées sont relues.";

    /// <summary>Le titre de l'avertissement d'un coffre chiffré.</summary>
    public const string EncryptedTitle = "Votre coffre est chiffré.";

    /// <summary>Ce qu'il dit : l'option est refusée.</summary>
    public const string EncryptedText = "Aujourd'hui.md serait écrit en clair : les titres de ces fiches et passages se liraient sans votre mot de passe, sur chaque appareil synchronisé. kyfRev ne l'écrit pas pour ce coffre.";

    /// <summary>« 4 révisions faites ailleurs le 28/11 : les enregistrer ? ».</summary>
    public static string QuestionOf(int count, IReadOnlyCollection<DateOnly> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        var when = days.Count <= 1
            ? $"le {Short(days.FirstOrDefault())}"
            : $"du {Short(days.Min())} au {Short(days.Max())}";
        return count == 1
            ? $"1 révision faite ailleurs {when} : l'enregistrer ?"
            : string.Create(CultureInfo.InvariantCulture, $"{count} révisions faites ailleurs {when} : les enregistrer ?");
    }

    /// <summary>« Validées au 28/11. Décochez ce que vous n'avez fait que survoler. Le fichier est ensuite réécrit pour aujourd'hui. ».</summary>
    public static string HelpOf(IReadOnlyCollection<DateOnly> days)
    {
        ArgumentNullException.ThrowIfNull(days);
        var when = days.Count <= 1 ? $"au {Short(days.FirstOrDefault())}" : "au jour de leur fichier";
        return $"Validées {when}. Décochez ce que vous n'avez fait que survoler. Le fichier est ensuite réécrit pour aujourd'hui.";
    }

    /// <summary>Une case de la question : sa ligne, et « J'avais oublié » quand la case était barrée.</summary>
    public static string LineOf(TodayCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);
        // Le gras du Markdown (le terme d'une définition) ne se lit pas ici : seulement ses mots.
        var label = check.Label.Replace("**", string.Empty, StringComparison.Ordinal);
        return check.Recall == ReviewRecall.Forgotten ? $"{label} · J'avais oublié" : label;
    }

    /// <summary>« Plus tard ».</summary>
    public const string Later = "Plus tard";

    /// <summary>« Enregistrer les 4 », « Enregistrer la révision », « Ne rien enregistrer ».</summary>
    public static string RecordOf(int count) => count switch
    {
        0 => "Ne rien enregistrer",
        1 => "Enregistrer la révision",
        _ => string.Create(CultureInfo.InvariantCulture, $"Enregistrer les {count}"),
    };

    /// <summary>« 4 révisions enregistrées. », « Rien n'est enregistré. ».</summary>
    public static string DoneOf(int count) => count switch
    {
        0 => "Rien n'est enregistré.",
        1 => "1 révision enregistrée.",
        _ => string.Create(CultureInfo.InvariantCulture, $"{count} révisions enregistrées."),
    };

    private static string Short(DateOnly day) => day.ToString("dd/MM", CultureInfo.InvariantCulture);
}

/// <summary>
/// Le réglage « Aujourd'hui, aussi en fichier » (rangée 35D), dans Paramètres › Révisions : l'écrire ou non, relire ses cases ou
/// non. Retenu sur cet ordinateur dès qu'il change. Un coffre chiffré le refuse : l'interrupteur s'éteint et l'avertissement dit
/// pourquoi.
/// </summary>
public sealed partial class TodayFileSettingsViewModel : ObservableObject
{
    private readonly MachineSettings _machine;
    private readonly Func<bool> _encrypted;
    private readonly Func<string?> _vault;

    /// <summary>Le réglage, sur les préférences de cet ordinateur ; ce qui dit si le coffre ouvert est chiffré, et son dossier.</summary>
    public TodayFileSettingsViewModel(MachineSettings machine, Func<bool> encrypted, Func<string?> vault)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(encrypted);
        ArgumentNullException.ThrowIfNull(vault);
        _machine = machine;
        _encrypted = encrypted;
        _vault = vault;
        IsOn = machine.Current.TodayFile;
        ReadsChecks = machine.Current.TodayFileReadsChecks;
        Refresh();
        machine.Changed += (_, _) =>
        {
            IsOn = _machine.Current.TodayFile;
            ReadsChecks = _machine.Current.TodayFileReadsChecks;
        };
    }

    /// <summary>Le fichier est écrit (sur un coffre en clair).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWritten))]
    public partial bool IsOn { get; set; }

    /// <summary>Ses cases cochées sont relues à l'ouverture suivante.</summary>
    [ObservableProperty]
    public partial bool ReadsChecks { get; set; }

    /// <summary>Le coffre ouvert est chiffré : le fichier lui est refusé.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanChoose), nameof(IsWritten))]
    public partial bool IsEncrypted { get; private set; }

    /// <summary>L'interrupteur se règle : le coffre n'est pas chiffré.</summary>
    public bool CanChoose => !IsEncrypted;

    /// <summary>Le fichier s'écrit vraiment pour ce coffre.</summary>
    public bool IsWritten => IsOn && !IsEncrypted;

    /// <summary>« Fichier : Coffre\Aujourd'hui.md · … ».</summary>
    [ObservableProperty]
    public partial string FileLine { get; private set; } = string.Empty;

    /// <summary>Relit le coffre ouvert : chiffré ou non, et son nom.</summary>
    public void Refresh()
    {
        IsEncrypted = _encrypted();
        var root = _vault();
        FileLine = TodayFileText.FileOf(root is null ? null : System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(root)));
    }

    partial void OnIsOnChanged(bool value) => _machine.Update(preferences => preferences with { TodayFile = value });

    partial void OnReadsChecksChanged(bool value) => _machine.Update(preferences => preferences with { TodayFileReadsChecks = value });
}

/// <summary>Une case de la question « révisions faites ailleurs » : cochée, elle s'enregistre.</summary>
public sealed partial class TodayCheckRow : ObservableObject
{
    internal TodayCheckRow(TodayCheck check, Action changed)
    {
        Check = check;
        Text = TodayFileText.LineOf(check);
        _changed = changed;
    }

    private readonly Action _changed;

    /// <summary>La case relue.</summary>
    public TodayCheck Check { get; }

    /// <summary>Ce qu'elle dit.</summary>
    public string Text { get; }

    /// <summary>Elle s'enregistre.</summary>
    [ObservableProperty]
    public partial bool IsChosen { get; set; } = true;

    partial void OnIsChosenChanged(bool value) => _changed();
}

/// <summary>
/// La question de l'ouverture suivante (rangée 35D), sur Aujourd'hui : les révisions cochées ailleurs dans
/// <c>Aujourd'hui.md</c>, à enregistrer ou non. Rien n'est enregistré sans réponse ; « Plus tard » la repose à la prochaine
/// ouverture. Une fois répondu, le fichier est réécrit pour aujourd'hui.
/// </summary>
public sealed partial class TodayFilePromptViewModel : ObservableObject
{
    private readonly TodayFileUseCases _today;
    private readonly MachineSettings _machine;
    private bool _later;

    /// <summary>La question, sur ces cas d'usage et les préférences de cet ordinateur.</summary>
    public TodayFilePromptViewModel(TodayFileUseCases today, MachineSettings machine)
    {
        ArgumentNullException.ThrowIfNull(today);
        ArgumentNullException.ThrowIfNull(machine);
        _today = today;
        _machine = machine;
    }

    /// <summary>Les cases relues.</summary>
    public ObservableCollection<TodayCheckRow> Rows { get; } = [];

    /// <summary>La question se pose.</summary>
    [ObservableProperty]
    public partial bool IsShown { get; private set; }

    /// <summary>« 4 révisions faites ailleurs le 28/11 : les enregistrer ? ».</summary>
    [ObservableProperty]
    public partial string Question { get; private set; } = string.Empty;

    /// <summary>« Validées au 28/11. … ».</summary>
    [ObservableProperty]
    public partial string Help { get; private set; } = string.Empty;

    /// <summary>« Enregistrer les 4 ».</summary>
    [ObservableProperty]
    public partial string RecordLabel { get; private set; } = string.Empty;

    /// <summary>Ce qui vient d'être enregistré ; rien avant.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string? Message { get; private set; }

    /// <summary>Un message se montre.</summary>
    public bool HasMessage => Message is not null;

    /// <summary>Des révisions viennent d'être enregistrées : Aujourd'hui se relit.</summary>
    public event EventHandler? Recorded;

    /// <summary>
    /// Relit les cases cochées ailleurs, si le fichier est demandé et ses cases relues, et que « Plus tard » n'a pas été choisi
    /// depuis l'ouverture ; la question se pose s'il y en a.
    /// </summary>
    public async Task LookAsync()
    {
        var current = _machine.Current;
        if (!current.TodayFile || !current.TodayFileReadsChecks || _later)
        {
            Hide();
            return;
        }
        var pending = await Task.Run(() => _today.Pending(current.TodayFileAnswered)).ConfigureAwait(true);
        if (!pending.Succeeded || pending.Value.IsEmpty)
        {
            Hide();
            return;
        }
        Rows.Clear();
        foreach (var check in pending.Value)
        {
            Rows.Add(new TodayCheckRow(check, Count));
        }
        var days = pending.Value.Select(check => check.Day).Distinct().ToList();
        Question = TodayFileText.QuestionOf(Rows.Count, days);
        Help = TodayFileText.HelpOf(days);
        Count();
        Message = null;
        IsShown = true;
    }

    /// <summary>« Plus tard » : la question se reposera à la prochaine ouverture de kyfRev ; rien n'est enregistré.</summary>
    [RelayCommand]
    private void Later()
    {
        _later = true;
        Hide();
    }

    /// <summary>Enregistre les révisions cochées, au jour de leur fichier ; le fichier est ensuite réécrit pour aujourd'hui.</summary>
    [RelayCommand]
    private async Task RecordAsync()
    {
        if (Rows.Count == 0)
        {
            return;
        }
        var chosen = Rows.Where(row => row.IsChosen).Select(row => row.Check).ToList();
        var answered = Rows.Max(row => row.Check.Day);
        var outcome = await Task.Run(() => _today.Record(chosen)).ConfigureAwait(true);
        var recorded = outcome.Succeeded ? outcome.Value : 0;
        _machine.Update(preferences => preferences with { TodayFileAnswered = preferences.TodayFileAnswered is { } before && before > answered ? before : answered });
        var current = _machine.Current;
        await Task.Run(() => _today.Write(current.TodayFileAnswered, current.TodayFileReadsChecks)).ConfigureAwait(true);
        Hide();
        Message = TodayFileText.DoneOf(recorded);
        Recorded?.Invoke(this, EventArgs.Empty);
    }

    private void Count() => RecordLabel = TodayFileText.RecordOf(Rows.Count(row => row.IsChosen));

    private void Hide()
    {
        IsShown = false;
        Rows.Clear();
    }
}
