using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KyfRev.Application.Model;
using KyfRev.Application.Ports;
using KyfRev.Application.UseCases;
using KyfRev.Presentation.Wpf.Shell;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>Un texte donné à l'assistant, dans la liste des Paramètres.</summary>
public sealed partial class AssistantContextLine(AssistantContextKind kind) : ObservableObject
{
    /// <summary>Le texte.</summary>
    public AssistantContextKind Kind { get; } = kind;

    /// <summary>Son nom.</summary>
    public string Title { get; } = AssistantText.TitleOf(kind);

    /// <summary>Ce qu'il dit.</summary>
    public string Help { get; } = AssistantText.HelpOf(kind);

    /// <summary>La personne l'a récrit.</summary>
    [ObservableProperty]
    public partial bool IsModified { get; set; }
}

/// <summary>
/// L'onglet « Assistant » des Paramètres (rangée 47D) : l'interrupteur général, ce qui répond et son essai, l'accord pour le
/// coffre ouvert, et les textes donnés à l'assistant, que la personne peut récrire et rétablir. Tout est retenu sur ce poste.
/// </summary>
public sealed partial class AssistantSettingsViewModel : ObservableObject, INavigationAware, IForgetsVault, IDisposable
{
    private readonly MachineSettings _machine;
    private readonly IAssistantEngine _engine;
    private readonly VaultUseCases _vaults;
    private CancellationTokenSource? _trying;
    private AssistantContextLine? _edited;
    private string _root = string.Empty;
    private bool _showing;

    /// <summary>L'onglet, sur les réglages de ce poste.</summary>
    public AssistantSettingsViewModel(MachineSettings machine, IAssistantEngine engine, VaultUseCases vaults)
    {
        ArgumentNullException.ThrowIfNull(machine);
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(vaults);
        _machine = machine;
        _engine = engine;
        _vaults = vaults;
        Contexts = [.. AssistantContexts.All.Select(kind => new AssistantContextLine(kind))];
        Show();
    }

    /// <summary>Les textes donnés à l'assistant, dans l'ordre de l'écran.</summary>
    public IReadOnlyList<AssistantContextLine> Contexts { get; }

    /// <summary>L'assistant est activé sur ce poste.</summary>
    [ObservableProperty]
    public partial bool Enabled { get; set; }

    /// <summary>Claude Code est installé sur ce poste.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EngineState))]
    [NotifyPropertyChangedFor(nameof(IsMissing))]
    [NotifyCanExecuteChangedFor(nameof(TryCommand))]
    public partial bool IsInstalled { get; private set; }

    /// <summary>« Trouvé » ou « Introuvable ».</summary>
    public string EngineState => IsInstalled ? AssistantText.Found : AssistantText.Missing;

    /// <summary>Il manque : l'écran dit comment l'installer.</summary>
    public bool IsMissing => !IsInstalled;

    /// <summary>Un essai est en cours.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TryLabel))]
    [NotifyCanExecuteChangedFor(nameof(TryCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopTryCommand))]
    public partial bool IsTrying { get; private set; }

    /// <summary>« Essayer », ou « Essai en cours… ».</summary>
    public string TryLabel => IsTrying ? AssistantText.Trying : AssistantText.Try;

    /// <summary>Ce que l'essai a donné ; vide avant.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTryResult))]
    [NotifyPropertyChangedFor(nameof(TryFailed))]
    public partial string TryResult { get; private set; } = string.Empty;

    /// <inheritdoc cref="TryResult"/>
    public bool HasTryResult => TryResult.Length > 0;

    /// <summary>L'essai a réussi.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TryFailed))]
    public partial bool TryWorked { get; private set; }

    /// <summary>L'essai a échoué : l'écran dit pourquoi.</summary>
    public bool TryFailed => HasTryResult && !TryWorked;

    /// <summary>Un coffre est ouvert : son accord est proposé.</summary>
    [ObservableProperty]
    public partial bool HasVault { get; private set; }

    /// <summary>« Autoriser l'assistant dans « Cours » ».</summary>
    [ObservableProperty]
    public partial string VaultLabel { get; private set; } = string.Empty;

    /// <summary>Ce que l'accord veut dire, selon que le coffre est chiffré.</summary>
    [ObservableProperty]
    public partial string VaultHelp { get; private set; } = AssistantText.VaultHelp;

    /// <summary>L'assistant est autorisé dans le coffre ouvert.</summary>
    [ObservableProperty]
    public partial bool VaultAllowed { get; set; }

    /// <summary>La fenêtre d'un texte est ouverte.</summary>
    [ObservableProperty]
    public partial bool IsEditing { get; private set; }

    /// <summary>Le nom du texte ouvert.</summary>
    [ObservableProperty]
    public partial string EditTitle { get; private set; } = string.Empty;

    /// <summary>Ce que ce texte fait.</summary>
    [ObservableProperty]
    public partial string EditHelp { get; private set; } = string.Empty;

    /// <summary>Le texte, dans son champ.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditNote))]
    public partial string EditText { get; set; } = string.Empty;

    /// <summary>« Modifié par vous », ou « C'est le texte d'origine ».</summary>
    public string EditNote => _edited is { } line && EditText.ReplaceLineEndings("\n").Trim() != AssistantContexts.DefaultOf(line.Kind)
        ? AssistantText.EditedNote
        : AssistantText.OriginalNote;

    /// <inheritdoc/>
    public void OnNavigatedTo() => Show();

    /// <summary>Oublie le coffre : son accord n'est plus proposé.</summary>
    public void Forget()
    {
        _root = string.Empty;
        HasVault = false;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _trying?.Dispose();
        _trying = null;
    }

    /// <summary>Envoie une phrase d'essai, sans rien du coffre, et dit si Claude Code répond.</summary>
    [RelayCommand(CanExecute = nameof(CanTry))]
    private async Task TryAsync()
    {
        IsTrying = true;
        TryWorked = false;
        TryResult = string.Empty;
        _trying?.Dispose();
        _trying = new CancellationTokenSource();
        try
        {
            var answer = await _engine.AskAsync(new AssistantRequest(AssistantText.TryInstructions, AssistantText.TryContent), _trying.Token).ConfigureAwait(true);
            TryWorked = answer.IsSuccess;
            TryResult = answer.IsSuccess ? AssistantText.TryWorked : AssistantText.FailureOf(answer.Failure);
        }
        finally
        {
            IsTrying = false;
            IsInstalled = _engine.IsInstalled();
        }
    }

    private bool CanTry() => IsInstalled && !IsTrying;

    /// <summary>Arrête l'essai en cours.</summary>
    [RelayCommand(CanExecute = nameof(IsTrying))]
    private void StopTry() => _trying?.Cancel();

    /// <summary>Ouvre un texte dans sa fenêtre.</summary>
    [RelayCommand]
    private void Edit(AssistantContextLine? line)
    {
        if (line is null)
        {
            return;
        }
        _edited = line;
        EditTitle = line.Title;
        EditHelp = AssistantText.EditHelpOf(line.Kind);
        EditText = AssistantContexts.Of(_machine.Current.AssistantTexts, line.Kind);
        IsEditing = true;
    }

    /// <summary>Ferme la fenêtre : enregistre le texte, ou le laisse comme il était.</summary>
    [RelayCommand]
    private void AnswerEdit(bool save)
    {
        if (save && _edited is { } line)
        {
            Keep(line, EditText);
        }
        IsEditing = false;
        _edited = null;
    }

    /// <summary>Depuis la fenêtre : remet le texte d'origine dans le champ, à enregistrer ensuite.</summary>
    [RelayCommand]
    private void RestoreEdited()
    {
        if (_edited is { } line)
        {
            EditText = AssistantContexts.DefaultOf(line.Kind);
        }
    }

    /// <summary>Depuis la liste : rend aussitôt son texte d'origine.</summary>
    [RelayCommand]
    private void Restore(AssistantContextLine? line)
    {
        if (line is not null)
        {
            Keep(line, null);
        }
    }

    private void Keep(AssistantContextLine line, string? text)
    {
        _machine.Update(p => p with { AssistantTexts = AssistantContexts.With(p.AssistantTexts, line.Kind, text) });
        line.IsModified = AssistantContexts.IsCustom(_machine.Current.AssistantTexts, line.Kind);
    }

    partial void OnEnabledChanged(bool value)
    {
        if (!_showing)
        {
            _machine.Update(p => p with { AssistantEnabled = value });
        }
    }

    partial void OnVaultAllowedChanged(bool value)
    {
        if (!_showing && _root.Length > 0)
        {
            _machine.Update(p => p with { AssistantVaults = p.AssistantVaults.With(_root, value ? AssistantAccess.Allowed : null) });
        }
    }

    private void Show()
    {
        _showing = true;
        try
        {
            var preferences = _machine.Current;
            var state = _vaults.State();
            Enabled = preferences.AssistantEnabled;
            IsInstalled = _engine.IsInstalled();
            _root = state.Vault ?? string.Empty;
            HasVault = _root.Length > 0;
            VaultLabel = AssistantText.AllowIn(Path.GetFileName(Path.TrimEndingDirectorySeparator(_root)));
            VaultHelp = state.Encrypted ? AssistantText.EncryptedVaultHelp : AssistantText.VaultHelp;
            VaultAllowed = HasVault && preferences.AssistantVaults.Of(_root) is not null;
            foreach (var line in Contexts)
            {
                line.IsModified = AssistantContexts.IsCustom(preferences.AssistantTexts, line.Kind);
            }
        }
        finally
        {
            _showing = false;
        }
    }
}
