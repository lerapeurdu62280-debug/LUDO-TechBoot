"""Télécharge les outils portables et les ISO libres de la clé LUDO TechBoot.

  python maj-outils.py            ajoute ce qui manque
  python maj-outils.py --maj      retélécharge les outils pour les mettre à jour
  python maj-outils.py --sans-iso outils seulement

Les outils vont dans Portables-Atelier : TechBoot les copie ensuite sur chaque clé préparée.
Sysinternals et NirSoft : usage local autorisé, ne pas redistribuer.
"""
import hashlib, json, re, shutil, sys, urllib.error, urllib.request, zipfile
from pathlib import Path

import os
APP = Path(os.environ.get("LUDO_TECHBOOT_APP", r"D:\Logiciels_SOSINFOLUDO\LUDO TechBoot"))
ICI = Path(__file__).resolve().parent
ATELIER = APP / "Portables-Atelier"
PERSO = ATELIER / "Outils-portables" / "Personnels"
CACHE, ISOS = ICI / "cache", ICI / "iso"
AGENT = {"User-Agent": "maj-outils/1.0"}
MAJ = "--maj" in sys.argv

# Outils que le catalogue ne télécharge pas seul (liens officiels relevés le 30/12/2026).
EXTRAS = [
    ("Everything", "Fichiers et archives", "Recherche instantanée de fichiers sur les volumes NTFS.",
     "https://www.voidtools.com/Everything-1.4.1.1032.x64.zip", r"^Everything\.exe$"),
    ("CPUZ", "Diagnostic matériel", "Identifier processeur, carte mère et mémoire.",
     "https://download.cpuid.com/cpu-z/cpu-z_3.02.1-en.zip", r"^cpuz_x64\.exe$"),
    ("CrystalDiskMark", "Disques et stockage", "Mesurer les débits d'un disque.",
     "https://downloads.sourceforge.net/project/crystaldiskmark/9.0.4/CrystalDiskMark9_0_4.zip", r"^DiskMark64\.exe$"),
    ("SDIO", "Pilotes", "Installation de pilotes (paquets à télécharger).",
     "https://www.glenn.delahoy.com/downloads/sdio/SDIO_2.0.10.898.zip", r"^SDIO_x64.*\.exe$"),
]

# (dossier sur la clé, adresse, SHA-256 officiel)
IMAGES = [
    ("14-ChromeOS", "https://dl.google.com/dl/edgedl/chromeos/recovery/chromeos_16868.39.0_reven_recovery_stable-channel_RevenMPKeys-v11.bin.zip",
     "fe176395e4f0cae4143a74bcda4e856b7ecb40da446d6031bc8cc411f497e7c9"),
    ("13-Android-TV", "https://sourceforge.net/projects/lineageos-tv-x86/files/lineage-21.0/x86_64_tv/lineage-21.0-20260331-UNOFFICIAL-x86_64_tv-signed.iso",
     "29c44bb7bb0cb6531a11e3778377c985c4c96b881b2666fba3901e4c21d67bc2"),
    ("10-Linux", "https://mirrors.edge.kernel.org/linuxmint/stable/27/linuxmint-27-cinnamon-64bit.iso",
     "ec7a7bf20016d2fcc571f3ab677a153086d190c2a956fd15d85e822f48aabbec"),
    ("10-Linux", "https://fastly-cdn.system-rescue.org/releases/13.04/systemrescue-13.04-amd64.iso",
     "0bceef177de6a39b7088a2625ab9100b953470d02948a03fe81f5ee9dba68938"),
    ("06-Disques", "https://downloads.sourceforge.net/gparted/gparted-live-1.8.1-6-amd64.iso",
     "d789c38779f0d6f7026c12f44c2c52a04f66e28a1aea7d51f3045ad1bbf28411"),
    ("07-Clonage", "https://downloads.sourceforge.net/project/clonezilla/clonezilla_live_stable/3.3.5-12/clonezilla-live-3.3.5-12-amd64.iso",
     "d8f41acfa1cd7c97e6f1d6a661aaa5cfe951066667f3913a326993d1640a4a1c"),
    ("03-Boot", "https://downloads.sourceforge.net/project/supergrub2/2.06s4/super_grub2_disk_2.06s4/supergrub2-classic-2.06s4-multiarch-CD.iso",
     "d26ee9cda990051fbe4c2b367659df5156a130a7ada29f0b4fb0e65928d8ebab"),
    ("06-Disques", "https://github.com/PartialVolume/shredos.x86_64/releases/download/v2025.11_32_x86-64_0.43.1/shredos-2025.11_32_x86-64_v0.43.1_20261010.iso",
     "d0ffb8d7b346289db93094dbf1d2a64692b7f7cb179cc1ca76b74fdffbac1414"),
]


def sha256(chemin):
    h = hashlib.sha256()
    with open(chemin, "rb") as f:
        for bloc in iter(lambda: f.read(1 << 20), b""):
            h.update(bloc)
    return h.hexdigest()


def telecharger(url, cible, attendu=None):
    if cible.exists() and (not attendu or sha256(cible) == attendu):
        return
    cible.parent.mkdir(parents=True, exist_ok=True)
    part = cible.with_name(cible.name + ".part")
    with urllib.request.urlopen(urllib.request.Request(url, headers=AGENT), timeout=120) as r, open(part, "wb") as f:
        shutil.copyfileobj(r, f, 1 << 20)
    if attendu and sha256(part) != attendu:
        part.unlink()
        raise ValueError("SHA-256 différent de la valeur officielle")
    part.replace(cible)


def publication_github(depot, motif):
    url = f"https://api.github.com/repos/{depot}/releases/latest"
    with urllib.request.urlopen(urllib.request.Request(url, headers=AGENT), timeout=60) as r:
        for a in json.load(r)["assets"]:
            if re.search(motif, a["name"], re.I):
                empreinte = (a.get("digest") or "").removeprefix("sha256:") or None
                return a["browser_download_url"], empreinte
    raise ValueError("aucun fichier de la dernière version ne correspond à " + motif)


def ecrire_ini(chemin, lignes):
    chemin.write_text("\r\n".join(lignes) + "\r\n", encoding="utf-16", newline="")


def installer(ident, categorie, description, url, motif, console=False, empreinte=None):
    dossier = PERSO / ident
    if dossier.exists() and not MAJ:
        return "déjà là"
    nom = url.split("?")[0].rstrip("/").split("/")[-1]
    paquet = CACHE / ident / nom
    if MAJ and paquet.exists():
        paquet.unlink()
    telecharger(url, paquet, empreinte)
    neuf = CACHE / ident / "neuf"
    shutil.rmtree(neuf, ignore_errors=True)
    distrib = neuf / "Distribution"
    distrib.mkdir(parents=True)
    if zipfile.is_zipfile(paquet) and not nom.lower().endswith(".exe"):
        with zipfile.ZipFile(paquet) as z:
            z.extractall(distrib)
    else:
        shutil.copy2(paquet, distrib / nom)
    trouves = sorted((p for p in distrib.rglob("*") if p.is_file() and re.search(motif, p.name, re.I)),
                     # x64 d'abord : ni ARM, ni dossier 32 bits (« x86_64 » est bien du 64 bits).
                     key=lambda p: (len(p.parts), bool(re.search(r"arm|aarch", str(p), re.I)),
                                    bool(re.search(r"x86(?!_64)", str(p), re.I))))
    if not trouves:
        raise ValueError("exécutable introuvable : " + motif)
    ecrire_ini(neuf / "launch.ini", ["[Tool]", "Executable=" + str(trouves[0].relative_to(neuf)),
                                     "Mode=" + ("console" if console else "gui")])
    ecrire_ini(neuf / "ludo-tool.ini", ["[Tool]", "Exe=LudoLauncher.exe", "Category=atelier",
                                        "CategoryLabel=" + categorie, "Description=" + description])
    shutil.copy2(LANCEUR, neuf / "LudoLauncher.exe")
    shutil.rmtree(dossier, ignore_errors=True)
    neuf.rename(dossier)
    return "ajouté"


def approuver():
    """Régénère la liste que TechBoot vérifie avant de copier les outils sur une clé."""
    liste = [{"relative": p.relative_to(ATELIER).as_posix(), "bytes": p.stat().st_size, "sha256": sha256(p).upper()}
             for p in sorted(PERSO.rglob("*")) if p.is_file()]
    fichier = ATELIER / "APPROUVES.json"
    sauvegarde = ICI / "APPROUVES.avant.json"
    if fichier.exists() and not sauvegarde.exists():
        shutil.copy2(fichier, sauvegarde)
    fichier.write_text(json.dumps(liste, ensure_ascii=False, indent=1), encoding="utf-8")
    return len(liste), sum(e["bytes"] for e in liste)


LANCEUR = CACHE / "LudoLauncher.exe"
CACHE.mkdir(exist_ok=True)
if not LANCEUR.exists():
    existant = next(PERSO.glob("*/LudoLauncher.exe"), None)
    if not existant:
        sys.exit("LudoLauncher.exe introuvable : ce script met à jour un atelier déjà installé "
                 f"({PERSO}), il ne le crée pas.")
    shutil.copy2(existant, LANCEUR)

echecs = []
catalogue = json.loads((APP / "Catalogue-Objectif-180.json").read_text(encoding="utf-8-sig"))
travaux = [(e["id"], e["category"], e["description"], e) for e in catalogue if e["mode"] == "automatic"]
travaux += [(i, c, d, {"url": u, "exePattern": m}) for i, c, d, u, m in EXTRAS]
for ident, categorie, description, e in travaux:
    try:
        url, empreinte = e.get("url"), None
        if not url and (MAJ or not (PERSO / ident).exists()):
            url, empreinte = publication_github(e["repo"], e["assetPattern"])
        reste = (e["exePattern"], e.get("launchMode") == "console", empreinte)
        try:
            etat = installer(ident, categorie, description, url or "x", *reste)
        except urllib.error.HTTPError:
            # Certains outils NirSoft n'existent qu'en version 32 bits : adresse de repli du catalogue.
            if not e.get("fallbackUrl"):
                raise
            etat = installer(ident, categorie, description, e["fallbackUrl"], *reste)
        print(f"{etat:8} {ident}", flush=True)
    except Exception as err:
        echecs.append(f"{ident} : {err}")
        print(f"ÉCHEC    {ident} : {err}", flush=True)

nombre, octets = approuver()
print(f"\nOutils : {len(list(PERSO.iterdir()))} dossiers, {nombre} fichiers, {octets / 1e9:.2f} Go")

if "--sans-iso" not in sys.argv:
    for categorie, url, empreinte in IMAGES:
        nom = url.split("/")[-1]
        try:
            telecharger(url, ISOS / categorie / nom, empreinte)
            print(f"ISO vérifiée {categorie}/{nom}", flush=True)
        except Exception as err:
            echecs.append(f"{nom} : {err}")
            print(f"ÉCHEC ISO {nom} : {err}", flush=True)

print(f"\n{len(echecs)} échec(s)")
for ligne in echecs:
    print("  " + ligne)
