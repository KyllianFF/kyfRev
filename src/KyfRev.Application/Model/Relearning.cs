namespace KyfRev.Application.Model;

/// <summary>
/// Réapprendre dans la séance (rangée 32C) : après « J'avais oublié », l'élément revient en fin de séance, sans toucher au
/// calendrier ; seul le premier essai compte. Deux retours au plus par élément, et un plafond pour la séance.
/// </summary>
/// <param name="Enabled">Les oublis reviennent en fin de séance.</param>
/// <param name="Returns">Retours par élément, au plus : « Encore à revoir » le remet tant qu'il n'est pas atteint.</param>
/// <param name="Maximum">Éléments revus à la fin, au plus : au-delà, les plus anciens oublis d'abord.</param>
public sealed record RelearnRules(bool Enabled, int Returns, int Maximum)
{
    /// <summary>Retours par élément, au départ.</summary>
    public const int DefaultReturns = 2;

    /// <summary>Le moins de retours par élément.</summary>
    public const int MinimumReturns = 1;

    /// <summary>Le plus de retours par élément.</summary>
    public const int MaximumReturns = 5;

    /// <summary>Éléments revus à la fin, au départ.</summary>
    public const int DefaultMaximum = 10;

    /// <summary>Le moins d'éléments revus à la fin.</summary>
    public const int MinimumMaximum = 1;

    /// <summary>Le plus d'éléments revus à la fin.</summary>
    public const int MaximumMaximum = 50;

    /// <summary>Rien ne revient.</summary>
    public static RelearnRules Off { get; } = new(false, DefaultReturns, DefaultMaximum);

    /// <summary>Ce qui est conseillé : activé, deux retours, dix éléments.</summary>
    public static RelearnRules Default { get; } = new(true, DefaultReturns, DefaultMaximum);

    /// <summary>Le réglage de ce poste.</summary>
    public static RelearnRules Of(MachinePreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        return new RelearnRules(
            preferences.RelearnInSession,
            Math.Clamp(preferences.RelearnReturns, MinimumReturns, MaximumReturns),
            Math.Clamp(preferences.RelearnMaximum, MinimumMaximum, MaximumMaximum));
    }
}
