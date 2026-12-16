# Règles de gouvernance du dépôt, partagées par les crochets git et l'intégration continue.
# Ce fichier est chargé par les autres scripts (`. tools/git/rules.sh`), jamais exécuté seul.

KYFREV_PREFIXES="feature|fix|hotfix|release|chore|refactor|docs|test"
KYFREV_BRANCHE="($KYFREV_PREFIXES)/[a-z0-9][a-z0-9._-]*"
KYFREV_MOTIF_BRANCHE="^$KYFREV_BRANCHE\$"
# « git merge --no-ff » sur un poste, ou le bouton de fusion de GitHub, qui écrit aussi le compte d'où vient la branche.
KYFREV_MOTIF_FUSION="^(Merge branch '$KYFREV_BRANCHE'|Merge pull request #[0-9]+ from [A-Za-z0-9][A-Za-z0-9_-]*/$KYFREV_BRANCHE)\$"

erreur() {
    printf 'kyfRev : %s\n' "$*" >&2
}

# identite_exigee : l'identité que ce poste impose à ses propres commits, « Nom <courriel> » ; vide s'il n'en impose pas.
# Verrou facultatif, propre à un clone : git config --local kyfrev.identite 'Nom <courriel>'
identite_exigee() {
    git config --local --get kyfrev.identite || true
}

# verifier_identite <nom> <courriel> <rôle>
verifier_identite() {
    exigee=$(identite_exigee)
    if [ -n "$exigee" ] && [ "$1 <$2>" != "$exigee" ]; then
        erreur "$3 « $1 <$2> » refusé : la clé kyfrev.identite de ce dépôt n'admet que « $exigee »."
        return 1
    fi
}

# verifier_message : lit un message de commit sur l'entrée standard.
# Sous le verrou, refuse les co-auteurs et toute ligne finale (trailer) portant une adresse web.
verifier_message() {
    message=$(cat)
    if [ -z "$(identite_exigee)" ]; then
        return 0
    fi
    if printf '%s\n' "$message" | grep -qiE '^co-authored-by:'; then
        erreur "message refusé : la mention d'un co-auteur n'est pas admise."
        return 1
    fi
    if printf '%s\n' "$message" | git interpret-trailers --parse | grep -qiE 'https?://'; then
        erreur "message refusé : une ligne finale (trailer) contient une adresse web."
        return 1
    fi
}
