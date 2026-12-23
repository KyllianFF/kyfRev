using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>
/// « Réglages de cet ordinateur » (rangée 36C) : les exporter dans un fichier .json, ou les remplacer par ceux d'un fichier.
/// Un import se défait par « Annuler », juste après, comme « Rétablir ».
/// </summary>
public sealed partial class AboutSettingsViewModel
{
    private MachinePreferences? _beforeImport;

    /// <summary>Le choix du fichier ; sans lui, ni export ni import.</summary>
    public IFilePicker? Files { get; init; }

    /// <summary>L'export et l'import sont proposés.</summary>
    public bool CanMoveSettings => Files is not null && _machine is not null;

    /// <summary>Ce que l'export ou l'import vient de faire, ou pourquoi il n'a pas pu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMachineNote))]
    public partial string? MachineNote { get; private set; }

    /// <summary>Il y a quelque chose à dire.</summary>
    public bool HasMachineNote => MachineNote is not null;

    /// <summary>Un import vient d'être fait : « Annuler » rend les réglages d'avant.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UndoImportCommand))]
    public partial bool CanUndoImport { get; private set; }

    /// <summary>« Exporter… ».</summary>
    [RelayCommand]
    private void ExportSettings()
    {
        if (_machine is not { } machine || Files?.Save(NewSettingsText.ExportPick, NewSettingsText.JsonFilter, NewSettingsText.ExportName) is not { } path)
        {
            return;
        }
        ForgetImport();
        MachineNote = machine.Export(path) ? NewSettingsText.Exported(path) : NewSettingsText.ExportFailed;
    }

    /// <summary>« Importer… » : les réglages du fichier remplacent ceux de ce poste ; « Annuler » est proposé aussitôt.</summary>
    [RelayCommand]
    private void ImportSettings()
    {
        if (_machine is not { } machine || Files?.Open(NewSettingsText.ImportPick, NewSettingsText.JsonFilter) is not { } path)
        {
            return;
        }
        var before = machine.Import(path);
        _beforeImport = before;
        CanUndoImport = before is not null;
        MachineNote = before is null ? NewSettingsText.ImportFailed : NewSettingsText.Imported;
        CheckAtStartup = machine.Current.CheckUpdatesAtStartup;
    }

    /// <summary>
    /// « Annuler » : les réglages d'avant l'import reviennent. Les dossiers de conversion notés depuis restent notés : ils ne
    /// sont pas des réglages, et une conversion a pu en noter un entre-temps.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanUndoImport))]
    private void UndoImport()
    {
        if (_machine is { } machine && _beforeImport is { } before)
        {
            machine.Update(current => before with { ConversionLeftovers = current.ConversionLeftovers });
            CheckAtStartup = machine.Current.CheckUpdatesAtStartup;
        }
        ForgetImport();
        MachineNote = null;
    }

    private void ForgetImport()
    {
        _beforeImport = null;
        CanUndoImport = false;
    }
}
