# Politique de sécurité

## Signaler une vulnérabilité

Signalez toute vulnérabilité en privé, avec [le formulaire de signalement du dépôt](https://github.com/KyllianFF/kyfRev/security/advisories/new),
sans la décrire dans une issue. Indiquez la version concernée, les étapes pour reproduire et
l'impact estimé.

Ce qui se passe ensuite :

1. Je réponds dans le signalement, qui reste privé entre vous et moi. Je tiens ce projet seul, sur mon temps libre : je ne
   promets pas de délai, mais une faille passe avant le reste.
2. Si elle est confirmée, je prépare le correctif, puis je publie une version et un avis de sécurité.
3. Votre nom ou votre pseudonyme figure dans l'avis, si vous le voulez.

Merci de ne rien rendre public avant la version corrigée. N'essayez que sur vos propres données, avec un coffre inventé.

Un défaut sans conséquence pour la sécurité se signale par [une issue](https://github.com/KyllianFF/kyfRev/issues/new/choose).

## Versions suivies

| Version | Correctifs de sécurité |
|---|---|
| 1.x (préversions, la dernière seulement) | Oui |
| 0.x (ancienne application) | Jusqu'à la sortie de la 1.0.0 |

## Principes appliqués

- **Données au repos** : coffre en fichiers ordinaires ; chiffrement facultatif par coffre
  (AES-256-GCM, clé dérivée du mot de passe maître par Argon2id ou PBKDF2), clé de
  récupération, sauvegardes chiffrées avec le coffre.
- **Contenu des fiches** : jamais exécuté. La lecture est native ; le moteur web caché, réservé
  aux diagrammes et aux extensions, fonctionne sans réseau ni accès aux fichiers.
- **Extensions** : isolées, sans réseau, permissions contrôlées par l'application, catalogue signé.
- **Réseau** : aucune connexion sans action ou réglage explicite ; HTTPS uniquement, sans
  redirection, réponses de taille bornée.
- **Secrets** : aucun secret dans le dépôt (gitleaks en crochet et en intégration continue). Le
  dépôt étant public, l'application n'a besoin d'aucun jeton GitHub.
- **Chaîne d'approvisionnement** : versions figées, délai de 14 jours avant adoption, audit
  NuGet bloquant, actions épinglées par empreinte.

Le modèle de menace détaillé est dans [docs/plan-de-refonte.md](docs/plan-de-refonte.md) (§2.8).
