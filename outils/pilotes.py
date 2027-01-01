"""Télécharge les paquets de pilotes utiles au Live (SDIO, source officielle) et vérifie leurs empreintes.

  python pilotes.py            télécharge ce qui manque dans outils\\pilotes\\SDIO
  python pilotes.py --cle H:   puis copie sur la clé (H:\\Pilotes\\SDIO)

Téléchargement par le torrent officiel (aria2c) : il vérifie les empreintes et reprend où il s'était arrêté.
Les pilotes vidéo ne sont pas pris (l'affichage de base de Windows suffit dans le Live).
"""
import os, re, shutil, subprocess, sys, urllib.request
from pathlib import Path

ICI = Path(__file__).resolve().parent
CIBLE = ICI / "pilotes" / "SDIO"
SITE = "https://www.glenn.delahoy.com/downloads/sdio/"
# Deux vagues : le réseau et les disques arrivent d'abord (le torrent est lent), le reste ensuite.
VAGUES = (("LAN_Intel", "LAN_Others", "LAN_Realtek-NT", "WLAN-WiFi", "MassStorage"),
          ("SCSIAdapter", "HDC", "USB", "zUSB3", "xUSB", "Chipset", "HID", "Touchpad_", "CardReader"))
# aria2c du PC, sinon celui de l'atelier LUDO TechBoot.
APP = Path(os.environ.get("LUDO_TECHBOOT_APP", r"D:\Logiciels_SOSINFOLUDO\LUDO TechBoot"))
ARIA2 = shutil.which("aria2c") or next((APP / r"Portables-Atelier\Outils-portables\Personnels\Aria2").rglob("aria2c.exe"), None)
AGENT = {"User-Agent": "Mozilla/5.0"}


def lire(b, i):
    """Décode le format « bencode » d'un torrent."""
    c = b[i:i + 1]
    if c == b"i":
        j = b.index(b"e", i)
        return int(b[i + 1:j]), j + 1
    if c in (b"l", b"d"):
        i += 1
        r = [] if c == b"l" else {}
        while b[i:i + 1] != b"e":
            v, i = lire(b, i)
            if c == b"d":
                r[v], i = lire(b, i)
            else:
                r.append(v)
        return r, i + 1
    j = b.index(b":", i)
    n = int(b[i:j])
    return b[j + 1:j + 1 + n], j + 1 + n


def voulu(chemin, paquets):
    nom = chemin.rsplit("/", 1)[-1]
    if re.fullmatch(r"SDIO_x64_R\d+\.exe", nom):
        return True
    m = re.match(r"_?DP_(.+)", nom)
    if not m or not chemin.startswith(("drivers/", "indexes/")):
        return False
    famille = m.group(1)
    return "XP" not in famille and any(
        famille.startswith(p) if p.endswith("_") else re.match(re.escape(p) + r"(_|-NT|\.)", famille) for p in paquets)


# Lancé par le menu du Live (et lui seul) : installe en mémoire ce qui manque, sans rien écrire sur le PC.
# %1 : dossier d'extraction (sur la clé, le disque en mémoire du Live est trop petit).
SCRIPT = """logging on
logdir logs
drpdir drivers
indexdir indexes\\SDI
extractdir %1
enableinstall on
init
select missing
install
end
"""


def main():
    if not ARIA2:
        sys.exit("aria2c introuvable : installe-le (winget install aria2.aria2) puis relance")
    CIBLE.mkdir(parents=True, exist_ok=True)
    torrent = CIBLE.parent / "SDIO_Update.torrent"
    brut = urllib.request.urlopen(urllib.request.Request(SITE + "SDIO_Update.torrent", headers=AGENT), timeout=60).read()
    torrent.write_bytes(brut)
    info = lire(brut, 0)[0][b"info"]
    noms = [b"/".join(f[b"path"]).decode() for f in info[b"files"]]
    recu = CIBLE.parent / info[b"name"].decode()
    for paquets in VAGUES:
        choix = [(i, n) for i, n in enumerate(noms, 1) if voulu(n, paquets)]
        assert len(choix) > 5, f"seulement {len(choix)} fichiers trouvés : les noms des paquets ont changé"
        # Un fichier n'est rangé dans CIBLE qu'une fois vérifié : ce qui y est déjà n'est pas repris.
        reste = [(i, n) for i, n in choix if not (CIBLE / n).exists()]
        if reste:
            # aria2 vérifie chaque morceau avec les empreintes du torrent ; rien n'est partagé une fois fini.
            subprocess.run([str(ARIA2), f"--torrent-file={torrent}", f"--dir={CIBLE.parent}",
                            "--select-file=" + ",".join(str(i) for i, _ in reste), "--seed-time=0", "--check-integrity=true",
                            "--file-allocation=none", "--max-upload-limit=50K", "--summary-interval=60",
                            "--console-log-level=warn", "--bt-stop-timeout=900"], check=True)
        for _, nom in reste:
            source, dest = recu / nom, CIBLE / nom
            if source.exists():
                dest.parent.mkdir(parents=True, exist_ok=True)
                source.replace(dest)
            assert dest.exists(), f"manquant : {nom}"
        (CIBLE / "ludo.txt").write_text(SCRIPT, encoding="ascii", newline="\r\n")
        print(f"{len(choix)} fichiers vérifiés dans {CIBLE}", flush=True)
        if "--cle" in sys.argv:
            shutil.copytree(CIBLE, Path(sys.argv[sys.argv.index("--cle") + 1] + "/") / "Pilotes" / "SDIO", dirs_exist_ok=True)
            print("copié sur la clé", flush=True)
    shutil.rmtree(recu, ignore_errors=True)  # restes des fichiers non choisis

main()
