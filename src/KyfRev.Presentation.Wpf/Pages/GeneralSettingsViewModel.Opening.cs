using CommunityToolkit.Mvvm.ComponentModel;
using KyfRev.Application.Model;

namespace KyfRev.Presentation.Wpf.Pages;

/// <summary>« Ouvrir une fiche », dans « Lecture » (rangée 36C) : le mode dans lequel s'ouvre une fiche, quatre choix.</summary>
public sealed partial class GeneralSettingsViewModel
{
    /// <summary>Le mode d'ouverture d'une fiche.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OpensRead), nameof(OpensReviseIfDue), nameof(OpensWrite), nameof(OpensLast))]
    public partial SheetOpening SheetOpening { get; set; }

    /// <summary>Lire.</summary>
    public bool OpensRead
    {
        get => SheetOpening == SheetOpening.Read;
        set => Choose(value, SheetOpening.Read);
    }

    /// <summary>Réviser si elle est due, sinon Lire.</summary>
    public bool OpensReviseIfDue
    {
        get => SheetOpening == SheetOpening.ReviseIfDue;
        set => Choose(value, SheetOpening.ReviseIfDue);
    }

    /// <summary>Écrire.</summary>
    public bool OpensWrite
    {
        get => SheetOpening == SheetOpening.Write;
        set => Choose(value, SheetOpening.Write);
    }

    /// <summary>Comme la dernière fois.</summary>
    public bool OpensLast
    {
        get => SheetOpening == SheetOpening.Last;
        set => Choose(value, SheetOpening.Last);
    }

    private void Choose(bool chosen, SheetOpening opening)
    {
        if (chosen)
        {
            SheetOpening = opening;
        }
    }

    // Les modes retenus fiche par fiche ne servent qu'à « comme la dernière fois » : ils s'oublient avec lui.
    partial void OnSheetOpeningChanged(SheetOpening value) =>
        Remember(preferences => preferences with { SheetOpening = value, SheetModes = value == SheetOpening.Last ? preferences.SheetModes : NamedValues.None });
}
