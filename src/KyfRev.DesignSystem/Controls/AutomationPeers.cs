using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace KyfRev.DesignSystem.Controls;

/// <summary>
/// Ce que les composants présentent à UI Automation (lecteurs d'écran, outils d'accessibilité).
/// Sans ces pairs, un contrôle composé n'apparaîtrait pas : son texte, placé dans son modèle,
/// resterait hors de la vue « contrôle ».
/// </summary>
internal static class AutomationPeers
{
    /// <summary>Dialogue : un volet marqué « dialogue », nommé par son titre, décrit par ce qu'il dit.</summary>
    internal sealed class DialogPeer(Dialog owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;

        protected override string GetClassNameCore() => nameof(Dialog);

        protected override string GetNameCore() => NameOr(AutomationProperties.GetName(owner), owner.Title);

        /// <summary>
        /// Ce que dit le dialogue, lu après son titre : l'aide donnée, sinon son contenu quand il n'est qu'un texte (une phrase, un
        /// <see cref="TextBlock"/>) ; un formulaire, lui, se lit champ par champ.
        /// </summary>
        protected override string GetHelpTextCore() => NameOr(AutomationProperties.GetHelpText(owner), owner.Content switch
        {
            string text => text,
            TextBlock block => block.Text,
            _ => string.Empty,
        });
    }

    /// <summary>Notification : un groupe nommé par son titre (ou son message), décrit par son message.</summary>
    internal sealed class NotificationPeer(Notification owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

        protected override string GetClassNameCore() => nameof(Notification);

        protected override string GetNameCore() => NameOr(AutomationProperties.GetName(owner), owner.Title.Length > 0 ? owner.Title : owner.Message);

        protected override string GetHelpTextCore() => NameOr(AutomationProperties.GetHelpText(owner), owner.Message);
    }

    /// <summary>Texte annoncé : présent dans la vue « contrôle », même placé dans le modèle d'un champ.</summary>
    internal sealed class LiveTextPeer(LiveText owner) : TextBlockAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(LiveText);

        protected override bool IsControlElementCore() => true;
    }

    /// <summary>Pastille : un texte, son libellé.</summary>
    internal sealed class PillPeer(Pill owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetClassNameCore() => nameof(Pill);

        protected override string GetNameCore() => NameOr(AutomationProperties.GetName(owner), owner.Text);
    }

    /// <summary>État vide : un groupe nommé par son titre, décrit par son explication ; l'action reste dedans.</summary>
    internal sealed class EmptyStatePeer(EmptyState owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

        protected override string GetClassNameCore() => nameof(EmptyState);

        protected override string GetNameCore() => NameOr(AutomationProperties.GetName(owner), owner.Title);

        protected override string GetHelpTextCore() => NameOr(AutomationProperties.GetHelpText(owner), owner.Description);
    }

    /// <summary>Squelette : un texte, « Chargement… ».</summary>
    internal sealed class SkeletonPeer(Skeleton owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetClassNameCore() => nameof(Skeleton);

        protected override string GetNameCore() => NameOr(AutomationProperties.GetName(owner), DesignText.Loading);
    }

    /// <summary>Le nom donné par <c>AutomationProperties</c> s'il y en a un, sinon celui du composant.</summary>
    private static string NameOr(string given, string fallback) => string.IsNullOrEmpty(given) ? fallback : given;
}
