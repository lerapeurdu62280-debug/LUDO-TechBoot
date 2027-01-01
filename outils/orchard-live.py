"""Fabrique le Live Linux « Téléphones et tablettes » : Lubuntu de la clé + un fichier de persistance Ventoy.

  python orchard-live.py --cle H:             fabrique puis pose sur la clé (il faut WSL et Internet)
  python orchard-live.py --cle H: --refaire   refabrique, et ÉCRASE la persistance de la clé (ses fichiers sont perdus)
  python orchard-live.py --cle H: --maj       ajoute les nouveautés à la persistance de la clé, fichiers gardés

Dedans : Orchard, Legacy iOS Kit, palera1n, iloader, libimobiledevice, adb, fastboot, scrcpy, heimdall, mtkclient, edl,
Magisk et le menu ludo-mobiles.sh.
Ce sont des programmes Linux : le Live Windows ne peut pas les faire tourner.
"""
import filecmp, hashlib, json, re, shutil, subprocess, sys, tarfile, time, urllib.request
from pathlib import Path

ICI = Path(__file__).resolve().parent
CACHE = ICI / "cache" / "orchard-linux"
ARCHIVE = "Orchard-linux-x86_64.tar.gz"
DEPOT = "https://github.com/OrchardLinux/tools/releases/latest/download/"
DAT = CACHE / "orchard.dat"
TAILLE = "8G"  # une installation garde environ 1,6 Go de téléchargements
UTILISATEUR = "lubuntu"  # le compte du Live Lubuntu
LUBUNTU = "https://cdimage.ubuntu.com/lubuntu/releases/26.04.1/release/"

# Règles USB d'Orchard (celles que pose « orchard setup usb »), déjà en place : rien à accepter au premier lancement.
ID = 'ENV{ID_MM_DEVICE_IGNORE}="1", ENV{MTP_NO_PROBE}="1"'
ACCES = f'MODE="0660", GROUP="plugdev", TAG+="uaccess", {ID}'


def regles():
    # Orchard compare le fichier au sien, commentaires compris : à l'identique, sinon il redemande l'accès.
    lignes = ["# Orchard: the device's USB stages and m1n1, with their serial consoles, for the logged-in user."]
    lignes += [f'SUBSYSTEM=="usb", ATTR{{idVendor}}=="05ac", ATTR{{idProduct}}=="{p}", {ACCES}' for p in ("1227", "1281")]
    for p in ("4141", "4142", "4144", "4145", "4146"):
        lignes.append(f'SUBSYSTEM=="usb", ATTR{{idVendor}}=="05ac", ATTR{{idProduct}}=="{p}", {ACCES}')
        if p != "4141":
            lignes.append(f'SUBSYSTEM=="tty", ATTRS{{idVendor}}=="05ac", ATTRS{{idProduct}}=="{p}", {ACCES}')
    for bus, attr in (("usb", "ATTR"), ("tty", "ATTRS")):
        lignes.append(f'SUBSYSTEM=="{bus}", {attr}{{idVendor}}=="1209", {attr}{{idProduct}}=="316d", {ACCES}')
    lignes.append(f'SUBSYSTEM=="usb", ATTR{{idVendor}}=="05ac", ATTR{{idProduct}}=="129[0-9a-f]|12[ab][0-9a-f]", {ACCES}')
    for bus, attr in (("usb", "ATTR"), ("tty", "ATTRS")):
        lignes.append(f'SUBSYSTEM=="{bus}", {attr}{{idVendor}}=="05ac", {attr}{{idProduct}}=="1014", {attr}{{serial}}=="*BOARD:*", {ACCES}')
    debut = 'ACTION=="add", SUBSYSTEM=="usb", ENV{DEVTYPE}=="usb_device", ATTR{idVendor}=="05ac", '
    lignes.append("# Lets orchard reset the port of a device in DFU that doesn't come back after checkm8.")
    lignes.append(debut + 'ATTR{idProduct}=="1227", RUN+="/bin/sh -c \'chgrp ' + UTILISATEUR +
                  ' /sys%p/port/disable && chmod g+w /sys%p/port/disable\'"')
    lignes.append("# Enumerates the device's next stages (pwned DFU, Pongo, m1n1) with the old scheme on its port.")
    lignes.append(debut + 'ATTR{idProduct}=="1227|1281", RUN+="/bin/sh -c \'q=/sys%p/port/quirks; [ -w $$q ] && '
                  'printf %%x $$(( 0x$$(cat $$q) | 1 )) > $$q\'"')
    return "\n".join(lignes) + "\n"


def raccourci(nom, commande, extra="", icone="orchard"):
    return f"[Desktop Entry]\nType=Application\nName={nom}\nExec={commande}\nIcon={icone}\nTerminal=false\n{extra}"


# Paquets ajoutés à Lubuntu : les dépendances de Legacy iOS Kit (lues dans son restore.sh), puis iPhone et Android.
PAQUETS = ("aria2 ca-certificates curl git libssl3 libzstd1 openssh-client patch python3 sshfs unzip usbmuxd usbutils "
           "xxd zenity zip zlib1g libimobiledevice-utils ifuse ideviceinstaller adb fastboot scrcpy heimdall-flash "
           "python3-venv libusb-1.0-0")

# Morceaux de shell exécutés dans WSL. Les paquets sont installés dans le vrai système du Live (superposition),
# puis seul l'écart va dans la persistance.
MONTER = r"""set -eu
umask 022
W=/root/orchard-live
R=$W/root
nettoyer() { for m in "$R/dev" "$R/proc" "$R/sys" "$R/run" "$R" "$W/l1" "$W/l2" "$W/l3" "$W/iso" "$W/persist"; do
    if mountpoint -q "$m"; then umount -R "$m" || umount -l "$m"; fi; done; }
nettoyer; rm -rf "$W"
trap nettoyer EXIT
mkdir -p "$W/iso" "$W/l1" "$W/l2" "$W/l3" "$R" "$W/persist"
export DEBIAN_FRONTEND=noninteractive
APT="-o Dir::Etc::sourcelist=/run/ludo.list -o Dir::Etc::sourceparts=-"

# $1 = ISO Lubuntu, $2 = couche modifiable, $3 = dossier de travail d'overlay
monter() {
    mount -o loop,ro "$1" "$W/iso"
    mount -o loop,ro "$W/iso/casper/minimal.squashfs" "$W/l1"
    mount -o loop,ro "$W/iso/casper/minimal.standard.squashfs" "$W/l2"
    mount -o loop,ro "$W/iso/casper/minimal.standard.live.squashfs" "$W/l3"
    mount -t overlay overlay -o "lowerdir=$W/l3:$W/l2:$W/l1,upperdir=$2,workdir=$3,metacopy=off,redirect_dir=off" "$R"
    mount -t proc proc "$R/proc"
    mount --rbind /sys "$R/sys"; mount --make-rslave "$R/sys"
    mount --rbind /dev "$R/dev"; mount --make-rslave "$R/dev"
    mount -t tmpfs tmpfs "$R/run"
    # Réseau dans le chroot, sans rien écrire dans l'image.
    if [ -L "$R/etc/resolv.conf" ]; then mkdir -p "$R/run/systemd/resolve"; cp /etc/resolv.conf "$R/run/systemd/resolve/stub-resolv.conf"
    else mount --bind /etc/resolv.conf "$R/etc/resolv.conf"; fi
    printf '#!/bin/sh\nexit 101\n' > "$R/usr/sbin/policy-rc.d"; chmod 755 "$R/usr/sbin/policy-rc.d"
    # Le Live ne déclare que son CD comme source : dépôts officiels Ubuntu, le temps de l'installation seulement.
    ( . "$R/etc/os-release"
      for s in "$VERSION_CODENAME" "$VERSION_CODENAME-updates" "$VERSION_CODENAME-security"; do
          echo "deb [signed-by=/usr/share/keyrings/ubuntu-archive-keyring.gpg] http://archive.ubuntu.com/ubuntu $s main restricted universe multiverse"
      done > "$R/run/ludo.list" )
    chroot "$R" apt-get $APT -q update
}

# $1 = iloader.deb, $2 = Magisk.apk, $3 = ludo-mobiles.sh, $IPA = EverPwnage.ipa
ajouter() {
    cp "$1" "$R/run/iloader.deb"
    chroot "$R" apt-get $APT -q -y --no-install-recommends install /run/iloader.deb
    install -D -m 644 "$2" "$R/opt/magisk/Magisk.apk"
    install -D -m 644 "$IPA" "$R/etc/skel/EverPwnage.ipa"
    # etc/skel n'atteint que les comptes créés après coup : le copier aussi dans ceux qui existent déjà.
    for h in "$R"/home/*/; do
        [ -d "$h" ] || continue
        p=$(stat -c '%u:%g' "$h")
        install -m 644 "$IPA" "$h/EverPwnage.ipa"
        chown "$p" "$h/EverPwnage.ipa"
    done
    for o in mtkclient edl; do
        [ -d "$R/opt/$o" ] || chroot "$R" git clone -q --depth 1 "https://github.com/bkerler/$o" "/opt/$o"
        chroot "$R" python3 -m venv "/opt/$o/venv"
        grep -vE '^(pyside6|shiboken6|flake8)' "$R/opt/$o/requirements.txt" > "$R/run/$o.txt"
        chroot "$R" "/opt/$o/venv/bin/pip" install -q --no-cache-dir -r "/run/$o.txt"
        c=$o; if [ $o = mtkclient ]; then c=mtk; fi
        printf '#!/bin/sh\nexec /opt/%s/venv/bin/python /opt/%s/%s.py "$@"\n' $o $o $c > "$R/usr/local/bin/$c"
        chmod 755 "$R/usr/local/bin/$c"
        chroot "$R" "$c" --help >/dev/null
    done
    install -m 755 "$3" "$R/usr/local/bin/ludo-mobiles"
    chroot "$R" /usr/local/bin/ludo-mobiles --essai
    for c in iloader mtk edl; do chroot "$R" sh -c "command -v $c" >/dev/null || { echo "absent : $c"; exit 1; }; done
}

fermer() { chroot "$R" apt-get clean; rm -rf "$R"/var/lib/apt/lists/* "$R/usr/sbin/policy-rc.d"; }
"""

# $1 = Orchard, $2 = dossier des fichiers, $3 = image à créer, $4 = taille, $5 = ISO Lubuntu, $6 = palera1n,
# $7 = paquets, $8 = iloader.deb, $9 = Magisk.apk, $IPA = EverPwnage.ipa (variable d'environnement : $1..$9 sont déjà pris)
FABRIQUER = MONTER + r"""mkdir -p "$W/work" "$W/tar" "$W/img/upper"
U=$W/img/upper
monter "$5" "$U" "$W/work"
chroot "$R" apt-get $APT -q -y --no-install-recommends install $7
if chroot "$R" apt-cache $APT show idevicerestore >/dev/null 2>&1; then chroot "$R" apt-get $APT -q -y --no-install-recommends install idevicerestore; fi

# Legacy iOS Kit : dans le dossier personnel (il y écrit), dépendances déjà là (saved/firstrun). Le dépôt et non le zip
# publié : ce dernier n'a pas de numéro de version et redemande une mise à jour à chaque lancement.
chroot "$R" git clone -q --filter=blob:none https://github.com/LukeZGD/Legacy-iOS-Kit /etc/skel/Legacy-iOS-Kit
mkdir -p "$R/etc/skel/Legacy-iOS-Kit/saved"
( . "$R/etc/os-release"; echo "$PRETTY_NAME" > "$R/etc/skel/Legacy-iOS-Kit/saved/firstrun" )
install -m 755 "$6" "$R/usr/local/bin/palera1n"

# Orchard.
tar -xzf "$1" -C "$W/tar"
install -m 755 "$W/tar/orchard" "$R/usr/local/bin/orchard"
mkdir -p "$R/usr/local/share/applications" "$R/etc/skel/Desktop" "$R/etc/xdg/autostart" "$R/etc/udev/rules.d" "$R/etc/systemd/system"
cp -r "$W/tar/icons" "$R/usr/local/share/"
install -m 644 "$W/tar/applications/orchard.desktop" "$R/usr/local/share/applications/"
install -m 644 "$2/60-orchard-installer.rules" "$R/etc/udev/rules.d/"
# Ces deux services gênent l'USB d'un appareil en DFU.
ln -sf /dev/null "$R/etc/systemd/system/ModemManager.service"
ln -sf /dev/null "$R/etc/systemd/system/fwupd.service"

# Le menu maison : sur le bureau et ouvert au démarrage.
install -m 644 "$2/mobiles.desktop" "$R/usr/local/share/applications/ludo-mobiles.desktop"
install -m 755 "$2/mobiles.desktop" "$R/etc/skel/Desktop/ludo-mobiles.desktop"
install -m 644 "$2/mobiles.desktop" "$R/etc/xdg/autostart/ludo-mobiles.desktop"
install -m 644 "$2/clavier.desktop" "$R/etc/xdg/autostart/clavier-fr.desktop"
# Un double-clic sur l'icône du bureau lance, sans demander « Ouvrir ou Exécuter ».
for f in "$R"/etc/xdg/xdg-Lubuntu/pcmanfm-qt/lxqt/settings.conf "$R"/etc/skel/.config/pcmanfm-qt/lxqt/settings.conf; do
    [ -f "$f" ] || continue
    sed -i '/^QuickExec=/d' "$f"
    if grep -q '^\[Behavior\]' "$f"; then sed -i '/^\[Behavior\]/a QuickExec=true' "$f"; else printf '\n[Behavior]\nQuickExec=true\n' >> "$f"; fi
    echo "QuickExec : ${f#$R}"
done
ajouter "$8" "$9" "$2/ludo-mobiles.sh"
fermer
for p in orchard palera1n adb fastboot scrcpy heimdall idevicebackup2 ideviceinfo zenity qterminal ludo-mobiles; do
    chroot "$R" sh -c "command -v $p" >/dev/null || { echo "absent : $p"; exit 1; }
done
nettoyer
chown 0:0 "$W/img" "$U"
rm -f "$3"
mkfs.ext4 -q -F -L casper-rw -d "$W/img" "$3" "$4"
e2fsck -fn "$3" >/dev/null
du -sh "$U"
rm -rf "$W"
echo ok
"""

# Ajoute les nouveautés à une persistance existante : ses fichiers restent.
# $1 = image, $2 = ISO Lubuntu, $3 = iloader.deb, $4 = Magisk.apk, $5 = ludo-mobiles.sh, $6 = paquets, $IPA = EverPwnage.ipa
METTRE_A_JOUR = MONTER + r"""mount -o loop "$1" "$W/persist"
mkdir -p "$W/persist/work-maj"
monter "$2" "$W/persist/upper" "$W/persist/work-maj"
chroot "$R" apt-get $APT -q -y --no-install-recommends install $6
ajouter "$3" "$4" "$5"
fermer
for m in "$R/dev" "$R/proc" "$R/sys" "$R/run" "$R"; do if mountpoint -q "$m"; then umount -R "$m" || umount -l "$m"; fi; done
rm -rf "$W/persist/work-maj"
nettoyer
e2fsck -fn "$1" >/dev/null
rm -rf "$W"
echo ok
"""


def telechargements():
    """(iloader.deb, Magisk.apk, EverPwnage.ipa) : dernières versions publiées, empreintes contrôlées."""
    url, sha = version_github("nab138/iloader", r"iloader-linux-amd64\.deb")
    iloader = telecharger(url, "iloader.deb", sha)
    url, sha = version_github("topjohnwu/Magisk", r"Magisk-v[0-9.]+\.apk")
    magisk = telecharger(url, "Magisk.apk", sha)
    url, sha = version_github("LukeZGD/EverPwnage", r"EverPwnage-v[0-9.]+\.ipa")
    return iloader, magisk, telecharger(url, "EverPwnage.ipa", sha)


def copie_iso(iso):
    # Copie locale de l'ISO : WSL la lit bien plus vite que sur la clé.
    copie = CACHE / iso.name
    if not copie.exists() or copie.stat().st_size != iso.stat().st_size:
        shutil.copyfile(iso, copie)
    return copie


def wsl(script, nom, *arguments, variables=None):
    (CACHE / nom).write_text(script, encoding="utf-8", newline="\n")
    env = dict(**(variables or {}))
    subprocess.run(["wsl.exe", "-u", "root", "--exec", "env", *(f"{c}={v}" for c, v in env.items()),
                    "bash", wsl_chemin(CACHE / nom), *arguments], check=True)


def mettre_a_jour(cle):
    cible = Path(cle + "/") / "persistence" / "orchard.dat"
    assert cible.exists(), "pas de persistance sur la clé : lancer sans --maj"
    copie, neuve = CACHE / "orchard.dat.cle", cible.with_name("orchard.dat.new")
    menu = CACHE / "ludo-mobiles.sh"
    menu.write_text((ICI / "ludo-mobiles.sh").read_text(encoding="utf-8"), encoding="utf-8", newline="\n")
    iso = copie_iso(trouver_iso(cle))
    iloader, magisk, ipa = telechargements()
    try:
        print("copie de la persistance de la clé", flush=True)
        shutil.copyfile(cible, copie)
        wsl(METTRE_A_JOUR, "mettre-a-jour.sh", *map(wsl_chemin, (copie, iso, iloader, magisk, menu)), PAQUETS,
            variables={"IPA": wsl_chemin(ipa)})
        print("recopie sur la clé", flush=True)
        shutil.copyfile(copie, neuve)
        assert filecmp.cmp(copie, neuve, shallow=False), "la copie sur la clé diffère"
        neuve.replace(cible)
        print("clé mise à jour")
    finally:
        # Cette copie contient les fichiers de l'utilisateur : elle ne reste pas sur le PC.
        copie.unlink(missing_ok=True)
        neuve.unlink(missing_ok=True)


def wsl_chemin(p):
    return f"/mnt/{p.drive[0].lower()}{p.as_posix()[2:]}"


def empreinte(fichier):
    h = hashlib.sha256()
    with fichier.open("rb") as f:
        while bloc := f.read(4 << 20):
            h.update(bloc)
    return h.hexdigest()


def telecharger(url, nom, attendue):
    """Télécharge url dans le cache (sauf s'il y est déjà) et contrôle l'empreinte publiée."""
    fichier = CACHE / nom
    if not fichier.exists() or empreinte(fichier) != attendue:
        urllib.request.urlretrieve(url, fichier)
    assert empreinte(fichier) == attendue, f"empreinte incorrecte : {nom}"
    return fichier


def version_github(depot, nom_du_fichier):
    """(adresse, sha256) du fichier de la dernière version publiée."""
    with urllib.request.urlopen(f"https://api.github.com/repos/{depot}/releases/latest", timeout=60) as r:
        fiche = json.load(r)
    a = next(a for a in fiche["assets"] if re.fullmatch(nom_du_fichier, a["name"]))
    return a["browser_download_url"], a["digest"].removeprefix("sha256:")


def orchard():
    empreintes = urllib.request.urlopen(DEPOT + "SHA256SUMS", timeout=60).read().decode()
    attendue = next(l.split()[0] for l in empreintes.splitlines() if l.split()[-1].lstrip("*") == ARCHIVE)
    fichier = telecharger(DEPOT + ARCHIVE, ARCHIVE, attendue)
    with tarfile.open(fichier) as t:
        assert "./orchard" in t.getnames() or "orchard" in t.getnames(), "archive Orchard inattendue"
    return fichier


def fabriquer(iso):
    textes = CACHE / "fichiers"
    textes.mkdir(parents=True, exist_ok=True)
    menu = raccourci("Téléphones et tablettes", "ludo-mobiles", icone="phone")
    for nom, texte in (("mobiles.desktop", menu),
                       ("clavier.desktop", raccourci("Clavier français", "setxkbmap fr", "NoDisplay=true\n")),
                       ("ludo-mobiles.sh", (ICI / "ludo-mobiles.sh").read_text(encoding="utf-8")),
                       ("60-orchard-installer.rules", regles())):
        (textes / nom).write_text(texte, encoding="utf-8", newline="\n")
    copie = copie_iso(iso)
    url, sha = version_github("palera1n/palera1n", "palera1n-linux-x86_64")
    palera1n = telecharger(url, "palera1n", sha)
    iloader, magisk, ipa = telechargements()
    wsl(FABRIQUER, "fabriquer.sh", *map(wsl_chemin, (orchard(), textes, DAT)), TAILLE,
        wsl_chemin(copie), wsl_chemin(palera1n), PAQUETS, wsl_chemin(iloader), wsl_chemin(magisk),
        variables={"IPA": wsl_chemin(ipa)})


def trouver_iso(cle):
    nom = next((p for d in ("ISO/10-Linux", "Images") for p in sorted((Path(cle + "/") / d).glob("lubuntu-*.iso"))), None)
    if nom:
        return nom
    sommes = urllib.request.urlopen(LUBUNTU + "SHA256SUMS", timeout=60).read().decode()
    attendue, fichier = next(l.split() for l in sommes.splitlines() if l.endswith("desktop-amd64.iso"))
    fichier = fichier.lstrip("*")
    nom = Path(cle + "/") / "ISO" / "10-Linux" / fichier
    nom.parent.mkdir(parents=True, exist_ok=True)
    print("téléchargement de", fichier, flush=True)
    shutil.copyfile(telecharger(LUBUNTU + fichier, fichier, attendue), nom)
    return nom


def poser(cle):
    racine = Path(cle + "/")
    nom = trouver_iso(cle)
    iso = racine / "ISO" / "10-Linux" / nom.name
    if nom != iso:  # Ventoy ne voit que /ISO ; Amorce retrouve aussi les images rangées là.
        iso.parent.mkdir(parents=True, exist_ok=True)
        nom.replace(iso)
    cible = racine / "persistence" / "orchard.dat"
    cible.parent.mkdir(exist_ok=True)
    if cible.exists() and "--refaire" not in sys.argv:
        print("persistance déjà sur la clé, gardée (--refaire pour l'écraser avec ses téléchargements)")
    else:
        shutil.copyfile(DAT, cible)
    fiche = racine / "ventoy" / "ventoy.json"
    shutil.copy2(fiche, fiche.with_name(f"ventoy.json.ludo-{time.strftime('%Y%m%d%H%M%S')}.bak"))
    config = json.loads(fiche.read_text(encoding="utf-8-sig"))
    autres = [e for e in config.get("persistence", []) if e.get("backend") != "/persistence/orchard.dat"]
    config["persistence"] = autres + [{"image": "/ISO/10-Linux/" + iso.name, "backend": "/persistence/orchard.dat", "autosel": 1}]
    fiche.write_text(json.dumps(config, indent=2, ensure_ascii=False), encoding="utf-8")
    print("posé sur la clé :", iso.name, "+", cible)


if __name__ == "__main__":
    assert regles().count("\n") == 21, "règles USB incomplètes"
    assert "--cle" in sys.argv, "usage : python orchard-live.py --cle H: [--refaire | --maj]"
    CLE = sys.argv[sys.argv.index("--cle") + 1]
    CACHE.mkdir(parents=True, exist_ok=True)
    if "--maj" in sys.argv:
        sys.exit(mettre_a_jour(CLE))
    if "--refaire" in sys.argv or not DAT.exists():
        fabriquer(trouver_iso(CLE))
    poser(CLE)
