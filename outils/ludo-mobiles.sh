#!/bin/bash
# Menu « Téléphones et tablettes » du Live Lubuntu (posé par orchard-live.py).
TITRE="S.O.S INFO LUDO · Téléphones et tablettes"
GUIDE=https://ios.cfw.guide

# Ouvre un terminal qui exécute $1 (les arguments suivants sont $1, $2… dans la commande) et reste lisible.
terminal() {
    local commande=$1
    shift
    qterminal -e bash -c "$commande; echo; read -rp 'Entrée pour fermer. '" ludo "$@" &
}

dossier() { zenity --file-selection --directory --title="$1" 2>/dev/null; }

# Fenêtre d'étapes : $1 = libellé du bouton d'action, $2 = texte. Vrai si on appuie dessus.
etapes() { zenity --question --title="$TITRE" --width=660 --no-markup --ok-label="$1" --cancel-label="Retour" --text="$2" 2>/dev/null; }
dire() { zenity --info --title="$TITRE" --width=660 --no-markup --text="$1" 2>/dev/null; }

# --- Jailbreak : quelle puce, quelle version, quelle méthode (ios.cfw.guide, consulté le 01/01/2027). ---

famille() {
    case $1 in
    iPhone[1-5],*|iPad[1-3],*|iPod[1-5],*) echo 32 ;;
    iPhone6,*|iPad4,*) echo a7 ;;
    iPhone[789],*|iPhone10,*|iPad[567],*|iPod7,1|iPod9,1) echo a8a11 ;;
    iPhone1[12],*|iPad8,*|iPad11,*|iPad12,*) echo a12a13 ;;
    iPhone1[3-9],*|iPad1[3-9],*) echo a14 ;;
    *) echo inconnu ;;
    esac
}

# $1 = ProductType, $2 = version d'iOS. Rend le code de la méthode.
methode() {
    local f M m p v
    f=$(famille "$1")
    IFS=. read -r M m p <<<"$2"
    [[ $f != inconnu && $M =~ ^[0-9]+$ && ${m:-0} =~ ^[0-9]+$ && ${p:-0} =~ ^[0-9]+$ ]] || { echo guide; return; }
    v=$((10#$M * 10000 + 10#${m:-0} * 100 + 10#${p:-0}))
    if [[ $f == 32 ]]; then
        if   ((v >= 100000)); then echo socket
        elif ((v >= 90305)); then echo carbon-untether
        elif ((v >= 80000)); then echo carbon
        elif ((v >= 70100)); then echo lyncis
        elif ((v >= 70000)); then echo aquila
        else echo kit; fi
    elif ((v < 120000)); then echo guide
    elif ((v < 140000)); then echo amethyst
    elif ((v <= 140801)); then echo taurine
    elif ((v < 150000)); then echo guide
    elif [[ $f == a8a11 ]]; then echo palera1n
    elif [[ $f == a7 ]]; then echo guide
    elif ((v <= 170301)); then echo dopamine
    elif [[ $f == a12a13 ]] && ((v <= 180701 || (v >= 260000 && v <= 260001))); then echo dopamine-verifier
    else echo aucun; fi
}

# Les étapes d'une méthode. $1 = code, $2 = ProductType.
texte() {
    local sauve="AVANT : sauvegarde les données de l'appareil."
    local compte="Il faut Internet et un identifiant Apple (de préférence un compte réservé à l'atelier)."
    case $1 in
    carbon|carbon-untether)
        echo "CARBON : tout se fait sur l'appareil. Pas de câble, pas de PC, pas de mode DFU.

$sauve

1. Connecte l'appareil au Wi-Fi.
2. Ouvre Safari et va sur :  carbon.sep.lol
3. Touche « Run ». S'il redémarre sans que Cydia apparaisse, recommence."
        if [[ $1 == carbon-untether ]]; then
            echo "4. Ouvre Cydia, onglet « Search », cherche « iocaste untether », touche « Install ».
   ATTENTION : jusqu'à 5 minutes. Ne quitte pas Cydia, sinon l'appareil redémarre en boucle
   et il faudra le restaurer (tout est effacé).
5. Redémarre quand c'est demandé. Le jailbreak restera après extinction."
        else echo "4. C'est fini : Cydia est sur l'écran d'accueil."; fi ;;
    kit)
        echo "LEGACY iOS KIT : depuis ce PC.

$sauve

1. Branche l'appareil, ALLUMÉ NORMALEMENT (pas en DFU).
2. « Lancer ». Le menu est en anglais.
3. Flèches jusqu'à « Jailbreak Device », puis Entrée.
4. À chaque question « No / Yes » : descends sur « Yes » puis Entrée. Entrée seule veut dire Non.
5. Suis les messages jusqu'au redémarrage.

S'il réclame « pwnDFU » sur une puce A5 (iPad 2, iPhone 4S) : il faut une carte Raspberry Pi Pico.
Arrête-toi là et redémarre l'appareil normalement." ;;
    aquila) echo "iOS 7.0 : méthode conseillée Aquila (PC Windows ou Mac), ou EverPwnage en sideload.

$sauve
Le guide s'ouvre : $GUIDE/installing-aquila/" ;;
    lyncis) echo "iOS 7.1 : méthode conseillée Lyncis.

$sauve
Le guide s'ouvre : $GUIDE/using-lyncis/" ;;
    socket) echo "iOS 10 sur appareil 32 bits : méthode conseillée socket.

$sauve
La page s'ouvre : https://github.com/staturnzz/socket" ;;
    amethyst) echo "AMETHYST : iOS 12.0 à 13.7.

$sauve

1. $compte
2. « Lancer » ouvre iloader et le guide. Branche l'appareil et suis le guide.
3. Après chaque redémarrage, relance Amethyst sur l'appareil.
4. Selon la puce et la version, l'application est à réinstaller tous les 7 jours." ;;
    taurine) echo "TAURINE : iOS 14.0 à 14.8.1.

$sauve

1. $compte
2. « Lancer » ouvre iloader et le guide.
3. Installe TrollStore avec TrollInstallerX, puis Taurine avec TrollStore.
4. Après chaque redémarrage, relance Taurine sur l'appareil." ;;
    dopamine) echo "DOPAMINE : puces A12 et plus, iOS 15.0 à 17.3.1.

$sauve

1. $compte
2. « Lancer » ouvre iloader et le guide. Vérifie sur le guide ta version exacte.
3. Après chaque redémarrage, relance Dopamine sur l'appareil." ;;
    dopamine-verifier) echo "À VÉRIFIER : le guide ne dit pas la même chose sur toutes ses pages pour cette version.

Ne fais rien avant d'avoir trouvé ta version exacte sur la page Dopamine.
Elle s'ouvre : $GUIDE/installing-dopamine/" ;;
    palera1n)
        echo "PALERA1N : puces A8 à A11, iOS 15 et plus. Depuis ce PC.

$sauve"
        [[ $2 == iPhone10,* ]] && echo "
iPhone 8, 8 Plus, X : DÉSACTIVE le code de verrouillage avant. Sur iOS 16, si un code a déjà été
mis une fois, il faut d'abord effacer l'appareil."
        echo "
1. Câble USB-A de préférence, PC à processeur Intel (avec AMD, ça échoue presque toujours).
2. « Lancer », puis Entrée et suis les consignes pour le mode DFU.
3. Après redémarrage, ouvre l'app « palera1n » sur l'appareil et installe Sileo.
4. Après une extinction, refais la même chose." ;;
    aucun) echo "Aucun jailbreak public pour cette puce sur cette version d'iOS (au 01/01/2027).
Ne paie pas un « outil » qui promet le contraire." ;;
    *) echo "Cas non couvert par les outils de la clé.

Le guide s'ouvre, choisis l'appareil et sa version : $GUIDE/get-started/" ;;
    esac
}

guide() { xdg-open "$1" >/dev/null 2>&1 & }
sideload() { guide "$1"; iloader >/dev/null 2>&1 & }

compte_atelier() {
    etapes "Lancer" "COMPTE APPLE DE L'ATELIER (Plumesign)

Sert à signer les .ipa (EverPwnage et autres) sans redonner le compte du client
à chaque fois. À faire UNE SEULE FOIS : ensuite le compte reste enregistré sur
cette clé.

Le mot de passe tapé ici n'est vu par personne d'autre qu'Apple.

1. « Lancer » ouvre Legacy iOS Kit.
2. Flèches jusqu'à « Sideload IPA », puis Entrée.
3. Flèches jusqu'à « Manage Plumesign Accounts », puis Entrée.
4. « Add Account », entre l'identifiant Apple de l'atelier puis son mot de passe.
5. « Go Back » deux fois pour revenir au menu principal.

Ensuite, dans « Jailbreak », choisis « Install IPA using Plumesign » : ce compte
sera déjà sélectionné." \
    && terminal 'cd "$HOME/Legacy-iOS-Kit" && ./restore.sh'
}

everpwnage() {
    etapes "Lancer" "EVERPWNAGE : jailbreak en .ipa pour puces 32 bits (A4, A5, A6), iOS 7.0 à 9.3.6.
Depuis ce PC, avec Legacy iOS Kit.

AVANT : sauvegarde les données de l'appareil.

1. Branche l'appareil, ALLUMÉ NORMALEMENT (pas en DFU), version d'iOS 6 ou plus.
2. « Lancer » ouvre Legacy iOS Kit.
3. Flèches jusqu'à « Sideload IPA », puis Entrée.
4. « Select IPA », choisis EverPwnage.ipa dans le dossier personnel.
5. « Install IPA using Plumesign » (recommandé) : signe avec le compte Apple de l'atelier
   déjà enregistré (menu « Enregistrer le compte Apple de l'atelier », à faire une fois).
6. Ouvre l'app EverPwnage sur l'appareil et suis ses instructions." \
    && terminal 'cd "$HOME/Legacy-iOS-Kit" && ./restore.sh'
}

jailbreak() {
    local type="" version="" code entete
    if etapes "Détecter l'appareil" "Branche l'iPhone ou l'iPad, allumé et déverrouillé, puis touche « Se fier » sur son écran.

« Retour » pour le choisir à la main."; then
        idevicepair pair >/dev/null 2>&1
        type=$(ideviceinfo -k ProductType 2>/dev/null)
        version=$(ideviceinfo -k ProductVersion 2>/dev/null)
        [[ -n $type && -n $version ]] || dire "Appareil non lu. Déverrouille-le, touche « Se fier », puis recommence. Ou choisis-le à la main."
    fi
    if [[ -z $type || -z $version ]]; then
        type=$(zenity --list --title="$TITRE" --width=720 --height=440 --text="Choisis l'appareil." --ok-label="Suivant" --cancel-label="Retour" --hide-column=1 --print-column=1 \
            --column=type --column="Quel appareil ?" \
            iPad2,2    "iPhone 4 à 5c, iPad 1 à 4, iPad mini 1" \
            iPad4,1    "iPhone 5s, iPad Air 1, iPad mini 2 et 3" \
            iPhone9,1  "iPhone 6, 6s, 7, SE 2016, iPad 5 à 7, Air 2, mini 4, Pro 2015-2017" \
            iPhone10,1 "iPhone 8, 8 Plus, X" \
            iPhone11,2 "iPhone XR, XS, 11, SE 2020, iPad 8 et 9, Air 3, mini 5, Pro 2018-2020" \
            iPhone13,1 "iPhone 12 et plus récent, iPad 10, Air 4 et plus, mini 6, Pro M1 et plus" \
            2>/dev/null) && [[ -n $type ]] || return
        version=$(zenity --entry --title="$TITRE" --width=480 --ok-label="Suivant" --cancel-label="Retour" \
            --text="Version d'iOS (Réglages > Général > Informations), par exemple 9.3.5" 2>/dev/null) || return
    fi
    version=${version// /}
    code=$(methode "$type" "$version")
    entete="$type · iOS $version

$(texte "$code" "$type")"
    case $code in
    carbon|carbon-untether|aucun) dire "$entete" ;;
    kit) etapes "Lancer" "$entete" && terminal 'cd "$HOME/Legacy-iOS-Kit" && ./restore.sh' ;;
    palera1n) etapes "Lancer" "$entete" && terminal 'sudo systemctl stop usbmuxd; sudo usbmuxd -f -p >/tmp/usbmuxd.log 2>&1 & sleep 2; sudo palera1n -l; sudo pkill -x usbmuxd; sudo systemctl start usbmuxd' ;;
    amethyst) etapes "Lancer" "$entete" && sideload "$GUIDE/installing-amethyst/" ;;
    taurine) etapes "Lancer" "$entete" && sideload "$GUIDE/installing-taurine/" ;;
    dopamine) etapes "Lancer" "$entete" && sideload "$GUIDE/installing-dopamine-trollstore/" ;;
    aquila) etapes "Ouvrir le guide" "$entete" && guide "$GUIDE/installing-aquila/" ;;
    lyncis) etapes "Ouvrir le guide" "$entete" && guide "$GUIDE/using-lyncis/" ;;
    socket) etapes "Ouvrir le guide" "$entete" && guide https://github.com/staturnzz/socket ;;
    dopamine-verifier) etapes "Ouvrir le guide" "$entete" && guide "$GUIDE/installing-dopamine/" ;;
    *) etapes "Ouvrir le guide" "$entete" && guide "$GUIDE/get-started/" ;;
    esac
}

# --- Android. ---

ADB_ABSENT='adb get-state >/dev/null 2>&1 || { echo "Aucun Android vu. Active le débogage USB (Options pour les développeurs), branche-le et accepte la demande sur son écran."; exit 1; }'

# $1 = mtk ou edl. Seules des lectures sont proposées ; écrire ou effacer reste à la console.
sans_demarrer() {
    local outil=$1 explication action d
    if [[ $outil == mtk ]]; then
        explication="PUCE MEDIATEK : lire ou sauvegarder un téléphone, même s'il ne démarre plus (mtkclient).

1. Éteins le téléphone et débranche-le.
2. Choisis l'action.
3. Quand le terminal attend, maintiens Volume + et Volume - et branche le câble.

Les puces très récentes peuvent refuser."
    else
        explication="PUCE QUALCOMM : lire ou sauvegarder en mode EDL 9008 (edl).

1. Si le téléphone démarre : « adb reboot edl ». Sinon : points de test de la carte (schéma du modèle).
2. Choisis l'action.

Il faut souvent le fichier « programmer firehose » du modèle : ajoute --loader=FICHIER en console.
Mémoire UFS : ajoute --memory=ufs."
    fi
    dire "$explication"
    action=$(zenity --list --title="$TITRE" --width=560 --height=320 --text="Que faire ?" --ok-label="Suivant" --cancel-label="Retour" --hide-column=1 --print-column=1 \
        --column=id --column="Action" \
        lire    "Lire la liste des partitions (ne modifie rien)" \
        sauve   "Sauvegarder les partitions dans un dossier" \
        console "Console $outil" 2>/dev/null) || return
    case $action in
    lire) terminal "sudo $outil printgpt" ;;
    sauve) d=$(dossier "Où ranger la sauvegarde ?") || return
        if [[ $outil == mtk ]]; then terminal 'cd "$1" && sudo mtk rl . --skip userdata' "$d"
        else terminal 'cd "$1" && sudo edl rl . --genxml' "$d"; fi ;;
    console) terminal "echo 'Commande : sudo $outil --help'; exec bash" ;;
    esac
}

magisk() {
    etapes "Installer l'app Magisk" "ROOTER AVEC MAGISK

ATTENTION : déverrouiller le bootloader EFFACE le téléphone. Sauvegarde d'abord.

1. Active « Débogage USB » et « Déverrouillage OEM », branche, puis « Installer l'app Magisk ».
2. Déverrouille : « adb reboot bootloader », puis « fastboot flashing unlock ».
3. Récupère boot.img (ou init_boot.img) du firmware EXACT du téléphone et copie-le dessus.
4. Dans Magisk : Installer > Sélectionner et patcher un fichier.
5. Récupère le fichier patché (adb pull), puis « fastboot flash boot fichier »
   (« init_boot » si c'était init_boot.img), puis « fastboot reboot ».

Un mauvais fichier empêche le démarrage. Samsung : procédure différente, voir
topjohnwu.github.io/Magisk/install.html" \
    && terminal "$ADB_ABSENT; adb install -r /opt/magisk/Magisk.apk"
}

# Lu par « source » (essais) : on s'arrête aux fonctions.
[[ ${BASH_SOURCE[0]} == "$0" ]] || return 0

# Vérifie le choix des méthodes : ludo-mobiles --essai
if [[ ${1-} == --essai ]]; then
    rate=0
    while read -r type version attendu; do
        obtenu=$(methode "$type" "$version")
        [[ $obtenu == "$attendu" ]] || { echo "ÉCHEC $type $version : $obtenu au lieu de $attendu"; rate=1; }
        [[ -n $(texte "$obtenu" "$type") ]] || { echo "ÉCHEC : pas de texte pour $obtenu"; rate=1; }
    done <<'FIN'
iPad2,2 9.3.5 carbon-untether
iPad3,1 9.3.6 carbon-untether
iPhone4,1 9.3.4 carbon
iPad2,2 8.0 carbon
iPhone5,2 10.3.4 socket
iPhone3,1 7.1.2 lyncis
iPhone3,1 7.0.4 aquila
iPad2,2 6.1.3 kit
iPhone6,1 12.5.8 amethyst
iPhone6,1 11.0 guide
iPhone10,3 13.7 amethyst
iPhone13,2 14.8.1 taurine
iPhone9,1 15.0 palera1n
iPhone10,1 16.7.16 palera1n
iPod9,1 15.8 palera1n
iPhone11,2 16.6.1 dopamine
iPhone15,2 17.3.1 dopamine
iPhone12,1 18.7.1 dopamine-verifier
iPhone11,2 26.0.1 dopamine-verifier
iPhone12,1 18.7.2 aucun
iPhone15,2 17.4 aucun
iPhone18,1 27.0 aucun
Watch1,1 9.0 guide
iPad2,2 abc guide
FIN
    ((rate)) || echo "Tout est bon."
    exit $rate
fi

while choix=$(zenity --list --title="$TITRE" --width=780 --height=660 --text="Double-clique sur une ligne." --ok-label="Ouvrir" --cancel-label="Quitter" --hide-column=1 --print-column=1 \
    --column=id --column="Que veux-tu faire ?" --column="Appareil" \
    jailbreak "Jailbreak, pas à pas (lit l'appareil branché)"  "iPhone, iPad" \
    legacy    "Rétrograder ou restaurer un vieil appareil"    "iPhone, iPad (Legacy iOS Kit)" \
    everpwnage "Jailbreak en .ipa : A4, A5, A6, iOS 7.0-9.3.6"  "iPhone, iPad (EverPwnage)" \
    compte     "Enregistrer le compte Apple de l'atelier (une fois)" "iPhone, iPad (Plumesign)" \
    orchard   "Installer Linux (pas sur tous les modèles)"    "iPhone, iPad (Orchard)" \
    iloader   "Installer une application (sideload)"          "iPhone, iPad (iloader)" \
    ifiche    "Fiche de l'appareil"                           "iPhone, iPad" \
    isauve    "Sauvegarder les données du client"             "iPhone, iPad" \
    aecran    "Voir et piloter l'écran"                       "Android" \
    afiche    "Fiche de l'appareil et batterie"               "Android" \
    aphotos   "Copier photos, vidéos et documents"            "Android" \
    mtk       "Lire ou sauvegarder, même sans démarrer"       "Android MediaTek" \
    edl       "Lire ou sauvegarder en mode EDL 9008"          "Android Qualcomm" \
    magisk    "Rooter avec Magisk"                            "Android" \
    console   "Console adb / fastboot / heimdall"             "Android" \
    2>/dev/null); do
    case $choix in
    jailbreak) jailbreak ;;
    orchard) orchard app & ;;
    legacy) terminal 'cd "$HOME/Legacy-iOS-Kit" && ./restore.sh' ;;
    everpwnage) everpwnage ;;
    compte) compte_atelier ;;
    iloader) iloader >/dev/null 2>&1 & ;;
    ifiche) terminal 'idevicepair pair; ideviceinfo | grep -E "^(DeviceName|ProductType|ProductVersion|SerialNumber|InternationalMobileEquipmentIdentity|ActivationState):"' ;;
    isauve) d=$(dossier "Où ranger la sauvegarde ?") && terminal 'df -h "$1" | tail -1; idevicepair pair && idevicebackup2 backup --full "$1"' "$d" ;;
    aecran) terminal "$ADB_ABSENT; scrcpy" ;;
    afiche) terminal "$ADB_ABSENT"'; for p in ro.product.manufacturer ro.product.model ro.build.version.release ro.build.version.security_patch ro.serialno; do echo "$p : $(adb shell getprop $p)"; done; adb shell dumpsys battery; adb shell df -h /data' ;;
    aphotos) d=$(dossier "Où copier les fichiers ?") && terminal "$ADB_ABSENT"'; for s in DCIM Pictures Movies Download Documents Music; do echo "== $s"; adb pull -a "/sdcard/$s" "$1/" || true; done' "$d" ;;
    mtk) sans_demarrer mtk ;;
    edl) sans_demarrer edl ;;
    magisk) magisk ;;
    console) terminal 'adb devices; fastboot devices; echo "Commandes : adb, fastboot, heimdall"; exec bash' ;;
    esac
done
