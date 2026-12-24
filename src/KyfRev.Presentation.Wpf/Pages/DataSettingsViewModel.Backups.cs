using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// Le dossier des sauvegardes, choisi sur cet ordinateur, et leur durée de garde, celle du coffre (rangée 36C). Raccourcir la
/// durée ne retire rien sans accord : la liste de ce qui partirait se montre d'abord.
/// </summary>
public sealed partial class DataSettingsViewModel
{
    private RotationPolicy _keep = RotationPolicy.Default;
    private RotationPolicy? _pending;
    private bool _showingKeep;

    /// <summary>Les préférences de ce poste, où se retient le dossier des sauvegardes ; sans elles, il ne se change pas.</summary>
    public MachineSettings? Machine { get; init; }

    /// <summary>Ouvre un dossier dans l'Explorateur ; rien : « Ouvrir le dossier » n'est pas proposé.</summary>
    public Action<string>? OpenFolderIn { get; init; }

    /// <summary>Le dossier des sauvegardes peut se changer ici.</summary>
    public bool CanChangeFolder => Machine is not null;

    /// <summary>« Ouvrir le dossier » est proposé.</summary>
    public bool CanOpenFolder => OpenFolderIn is not null;

    /// <summary>Le dossier des sauvegardes du coffre ouvert.</summary>
    [ObservableProperty]
    public partial string BackupFolder { get; private set; } = string.Empty;

    /// <summary>Le dossier a été choisi sur ce poste : « Revenir à « Sauvegardes » » le rend.</summary>
    [ObservableProperty]
    public partial bool IsChosenFolder { get; private set; }

    /// <summary>« Une par jour, puis… Aujourd'hui : 31 sauvegardes, 412 Mo. ».</summary>
    [ObservableProperty]
    public partial string KeepHelp { get; private set; } = string.Empty;

    /// <summary>Les jours proposés, dont celui en vigueur.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SettingChoice<int>> DayChoices { get; private set; } = Choices(RotationPolicy.DayChoices, RotationPolicy.Default.Days, NewSettingsText.Days);

    /// <summary>Les semaines proposées, dont celle en vigueur.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SettingChoice<int>> WeekChoices { get; private set; } = Choices(RotationPolicy.WeekChoices, RotationPolicy.Default.Weeks, NewSettingsText.Weeks);

    /// <summary>Les mois proposés, dont celui en vigueur.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SettingChoice<int>> MonthChoices { get; private set; } = Choices(RotationPolicy.MonthChoices, RotationPolicy.Default.Months, NewSettingsText.Months);

    /// <summary>Les sauvegardes quotidiennes gardées.</summary>
    [ObservableProperty]
    public partial SettingChoice<int>? KeepDays { get; set; }

    /// <summary>Les hebdomadaires.</summary>
    [ObservableProperty]
    public partial SettingChoice<int>? KeepWeeks { get; set; }

    /// <summary>Les mensuelles.</summary>
    [ObservableProperty]
    public partial SettingChoice<int>? KeepMonths { get; set; }

    /// <summary>Tout garder : la rotation est coupée, aucune sauvegarde n'est retirée.</summary>
    public bool KeepAll
    {
        get => !Rotation;
        set => Rotation = !value;
    }

    /// <summary>La question avant de raccourcir est ouverte.</summary>
    [ObservableProperty]
    public partial bool IsConfirmingShorter { get; private set; }

    /// <summary>« Avec cette durée, 3 sauvegardes seront retirées de ce dossier : ».</summary>
    [ObservableProperty]
    public partial string ShorterMessage { get; private set; } = string.Empty;

    /// <summary>Les sauvegardes qui partiraient.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Leaving { get; private set; } = [];

    partial void OnRotationChanged(bool value) => OnPropertyChanged(nameof(KeepAll));

    /// <summary>« Changer… » : un autre dossier, hors du coffre, pour les prochaines sauvegardes ; les anciennes restent.</summary>
    [RelayCommand(CanExecute = nameof(CanChangeFolder))]
    private async Task ChangeFolderAsync()
    {
        if (Machine is not { } machine || _vaults.State().Vault is not { } root || _picker.Pick(NewSettingsText.PickBackupFolder) is not { } folder)
        {
            return;
        }
        if (IsInside(folder, root))
        {
            Error = NewSettingsText.FolderInsideVault;
            return;
        }
        if (_vaults.RefusalToBackUpIn(folder) is { } refusal)
        {
            Error = refusal;
            return;
        }
        var previous = BackupFolder;
        Error = null;
        machine.Update(preferences => preferences with { BackupFolders = preferences.BackupFolders.With(root, Path.GetFullPath(folder)) });
        await ReloadAsync().ConfigureAwait(true);
        Message = previous.Length > 0 && !SameFolder(previous, BackupFolder) ? NewSettingsText.FolderChanged(previous) : null;
    }

    /// <summary>« Revenir à « Sauvegardes » » : le dossier à côté du coffre, pour les prochaines sauvegardes.</summary>
    [RelayCommand]
    private async Task UseDefaultFolderAsync()
    {
        if (Machine is not { } machine || _vaults.State().Vault is not { } root)
        {
            return;
        }
        var previous = BackupFolder;
        machine.Update(preferences => preferences with { BackupFolders = preferences.BackupFolders.With(root, null) });
        await ReloadAsync().ConfigureAwait(true);
        Message = !SameFolder(previous, BackupFolder) ? NewSettingsText.FolderChanged(previous) : null;
    }

    /// <summary>« Ouvrir le dossier » : dans l'Explorateur, s'il existe déjà.</summary>
    [RelayCommand]
    private void OpenFolder()
    {
        if (BackupFolder.Length > 0 && Directory.Exists(BackupFolder))
        {
            OpenFolderIn?.Invoke(BackupFolder);
        }
    }

    /// <summary>Raccourcir et retirer : la durée s'enregistre, puis la rotation retire ce que la liste montrait.</summary>
    [RelayCommand]
    private async Task ConfirmShorterAsync()
    {
        if (_pending is not { } policy)
        {
            return;
        }
        IsConfirmingShorter = false;
        _pending = null;
        var saved = _settings.Update(preferences => preferences with { Keep = policy });
        if (!saved.Succeeded)
        {
            Error = saved.Error;
            ShowPolicy(_keep);
            return;
        }
        var rotated = await Task.Run(_backups.Rotate).ConfigureAwait(true);
        await ReloadAsync().ConfigureAwait(true);
        Error = rotated.Error;
        Message = rotated.Succeeded ? NewSettingsText.Shortened(rotated.Value.Count) : null;
    }

    /// <summary>On renonce : la durée reste celle d'avant, rien n'est retiré.</summary>
    [RelayCommand]
    private void CancelShorter()
    {
        IsConfirmingShorter = false;
        _pending = null;
        ShowPolicy(_keep);
    }

    partial void OnKeepDaysChanged(SettingChoice<int>? value) => ChangeKeep();

    partial void OnKeepWeeksChanged(SettingChoice<int>? value) => ChangeKeep();

    partial void OnKeepMonthsChanged(SettingChoice<int>? value) => ChangeKeep();

    /// <summary>Une durée choisie : plus longue, elle s'enregistre ; plus courte, la liste de ce qui partirait se montre d'abord.</summary>
    private void ChangeKeep()
    {
        if (_showingKeep || KeepDays is null || KeepWeeks is null || KeepMonths is null)
        {
            return;
        }
        var policy = new RotationPolicy(KeepDays.Value, KeepWeeks.Value, KeepMonths.Value);
        if (policy == _keep)
        {
            return;
        }
        var leaving = _backups.Leaving(policy);
        if (!leaving.Succeeded)
        {
            Error = leaving.Error;
            ShowPolicy(_keep);
            return;
        }
        if (leaving.Value.Count == 0)
        {
            var saved = _settings.Update(preferences => preferences with { Keep = policy });
            Error = saved.Error;
            if (saved.Succeeded)
            {
                _keep = policy;
                return;
            }
            ShowPolicy(_keep);
            return;
        }
        _pending = policy;
        Leaving = [.. leaving.Value.Select(backup => $"{Moment(backup.Timestamp)} · {SizeOf(backup.Size)}")];
        ShorterMessage = NewSettingsText.ShortenMessage(leaving.Value.Count);
        IsConfirmingShorter = true;
    }

    private void ShowKeep(BackupList list)
    {
        BackupFolder = list.Folder;
        IsChosenFolder = list.IsChosenFolder;
        KeepHelp = NewSettingsText.KeepHelp(list.Backups.Count, SizeOf(list.Backups.Sum(backup => backup.Size)));
        _keep = list.Keep;
        ShowPolicy(list.Keep);
    }

    private void ShowPolicy(RotationPolicy policy)
    {
        _showingKeep = true;
        DayChoices = Choices(RotationPolicy.DayChoices, policy.Days, NewSettingsText.Days);
        WeekChoices = Choices(RotationPolicy.WeekChoices, policy.Weeks, NewSettingsText.Weeks);
        MonthChoices = Choices(RotationPolicy.MonthChoices, policy.Months, NewSettingsText.Months);
        KeepDays = DayChoices.First(choice => choice.Value == policy.Days);
        KeepWeeks = WeekChoices.First(choice => choice.Value == policy.Weeks);
        KeepMonths = MonthChoices.First(choice => choice.Value == policy.Months);
        _showingKeep = false;
    }

    private void ForgetKeep()
    {
        BackupFolder = string.Empty;
        IsChosenFolder = false;
        KeepHelp = string.Empty;
        IsConfirmingShorter = false;
        _pending = null;
        Leaving = [];
        ShowPolicy(RotationPolicy.Default);
    }

    /// <summary>Les valeurs proposées, et celle en vigueur si elle n'en est pas (écrite à la main dans le coffre).</summary>
    private static IReadOnlyList<SettingChoice<int>> Choices(IReadOnlyList<int> offered, int current, Func<int, string> label) =>
        [.. offered.Union([current]).Order().Select(value => new SettingChoice<int>(value, label(value)) { IsExtra = !offered.Contains(value) })];

    private static bool IsInside(string folder, string root)
    {
        var inner = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
        var vault = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar;
        return inner.StartsWith(vault, StringComparison.OrdinalIgnoreCase);
    }

    private static bool SameFolder(string first, string second) =>
        string.Equals(Path.TrimEndingDirectorySeparator(first), Path.TrimEndingDirectorySeparator(second), StringComparison.OrdinalIgnoreCase);
}
