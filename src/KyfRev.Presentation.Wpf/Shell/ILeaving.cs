namespace KyfRev.Presentation.Wpf.Shell;

/// <summary>
/// Une page qui a quelque chose à finir avant que le coffre se verrouille : ce qui s'écrit s'enregistre, une séance se
/// garde pour être reprise. Rien ne doit se perdre.
/// </summary>
public interface ILeaving
{
    /// <summary>
    /// Finit ce qui est en cours ; faux si ce qui s'écrit n'a pas pu être enregistré (le coffre reste alors ouvert). Se redemande
    /// autant de fois qu'il le faut : ce qui a échoué est retenté, et rien ne s'écrit deux fois.
    /// </summary>
    Task<bool> LeaveAsync();

    /// <summary>Un brouillon reste en cours, que <see cref="LeaveAsync"/> n'a pas pu enregistrer : un verrouillage n'abandonne qu'une saisie inachevée, une conversion attend.</summary>
    bool HasUnsavedDraft => false;

    /// <summary>
    /// Ce qui reste à enregistrer après <see cref="LeaveAsync"/>, et pourquoi ; vide quand tout l'est. Faux, <see cref="LeaveAsync"/>
    /// y laisse au moins un élément. Vrai, elle peut en laisser aussi : un brouillon (<see cref="HasUnsavedDraft"/>), qui ne garde
    /// pas le coffre ouvert s'il est inachevé. La fermeture de kyfRev se fie à cette liste, qu'elle montre ; le verrouillage aussi, et
    /// à la réponse.
    /// </summary>
    IReadOnlyList<Unsaved> Unsaved => [];

    /// <summary>Ramène le clavier à cet élément de <see cref="Unsaved"/>, une fois la page affichée.</summary>
    void ReturnTo(Unsaved item)
    {
    }

    /// <summary>
    /// kyfRev se ferme sans cet élément de <see cref="Unsaved"/>, comme on l'a choisi : ce qui peut encore se garder se garde. Une
    /// fiche modifiée hors de kyfRev met ainsi le texte d'ici dans son historique, et le texte qu'elle gardait à part ne reviendra pas. Rien si c'est fait, ou s'il n'y a rien à garder ;
    /// sinon ce qui l'en empêche, et kyfRev reste ouvert.
    /// </summary>
    Task<Unsaved?> LetGoAsync(Unsaved item) => Task.FromResult<Unsaved?>(null);
}
