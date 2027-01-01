#!/bin/bash
# Menu « Téléphones et tablettes » du Live Lubuntu (posé par orchard-live.py).
TITRE="S.O.S INFO LUDO · Téléphones et tablettes"

# Ouvre un terminal qui exécute $1 (les arguments suivants sont $1, $2… dans la commande) et reste lisible.
terminal() {
    local commande=$1
    shift
    qterminal -e bash -c "$commande; echo; read -rp 'Entrée pour fermer. '" ludo "$@" &
}

dossier() { zenity --file-selection --directory --title="$1" 2>/dev/null; }

ADB_ABSENT='adb get-state >/dev/null 2>&1 || { echo "Aucun Android vu. Active le débogage USB (Options pour les développeurs), branche-le et accepte la demande sur son écran."; exit 1; }'

while choix=$(zenity --list --title="$TITRE" --width=760 --height=620 --hide-column=1 --print-column=1 \
    --column=id --column="Que veux-tu faire ?" --column="Appareil" \
    orchard  "Installer Linux (Orchard)"                    "iPhone, iPad" \
    legacy   "Rétrograder ou restaurer un vieil appareil"   "iPhone, iPad (Legacy iOS Kit)" \
    jb32     "Jailbreak 32 bits : A4 à A6 (iPad 2, iPhone 5)" "iPhone, iPad (Legacy iOS Kit)" \
    palera1n "Jailbreak A8 à A11, iOS 15 et plus"           "iPhone, iPad (palera1n)" \
    ifiche   "Fiche de l'appareil"                          "iPhone, iPad" \
    isauve   "Sauvegarder les données du client"            "iPhone, iPad" \
    aecran   "Voir et piloter l'écran"                      "Android" \
    afiche   "Fiche de l'appareil et batterie"              "Android" \
    aphotos  "Copier photos, vidéos et documents"           "Android" \
    console  "Console adb / fastboot / heimdall"            "Android" \
    2>/dev/null); do
    case $choix in
    orchard) orchard app & ;;
    legacy) terminal 'cd "$HOME/Legacy-iOS-Kit" && ./restore.sh' ;;
    jb32) terminal 'echo "Dans le menu qui s’ouvre, choisis « Jailbreak Device »."; read -rp "Entrée pour continuer. "; cd "$HOME/Legacy-iOS-Kit" && ./restore.sh' ;;
    ifiche) terminal 'idevicepair pair; ideviceinfo | grep -E "^(DeviceName|ProductType|ProductVersion|SerialNumber|InternationalMobileEquipmentIdentity|ActivationState):"' ;;
    isauve) d=$(dossier "Où ranger la sauvegarde ?") && terminal 'df -h "$1" | tail -1; idevicepair pair && idevicebackup2 backup --full "$1"' "$d" ;;
    aecran) terminal "$ADB_ABSENT; scrcpy" ;;
    afiche) terminal "$ADB_ABSENT"'; for p in ro.product.manufacturer ro.product.model ro.build.version.release ro.build.version.security_patch ro.serialno; do echo "$p : $(adb shell getprop $p)"; done; adb shell dumpsys battery; adb shell df -h /data' ;;
    aphotos) d=$(dossier "Où copier les fichiers ?") && terminal "$ADB_ABSENT"'; for s in DCIM Pictures Movies Download Documents Music; do echo "== $s"; adb pull -a "/sdcard/$s" "$1/" || true; done' "$d" ;;
    console) terminal 'adb devices; fastboot devices; echo "Commandes : adb, fastboot, heimdall"; exec bash' ;;
    esac
done
