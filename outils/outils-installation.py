"""Met les outils « Installation de systèmes » et « Téléphones et tablettes » sur une clé LUDO TechBoot déjà préparée.

  python outils/outils-installation.py --cle E:

Rien à aller chercher à la main : WinDeploy Studio et LUDO Mobiles sont compilés depuis studio/ et mobiles/ ;
WinNTSetup, Amorce, Orchard, scrcpy et le pilote USB de Google sont téléchargés depuis leurs sources publiques,
empreintes vérifiées. Il faut Windows 10/11, Python 3.12 ou plus et le SDK .NET 10.
"""
import base64, hashlib, json, os, re, shutil, stat, subprocess, sys, urllib.request, zipfile
from pathlib import Path

ICI = Path(__file__).resolve().parent
CACHE = ICI / "cache" / "installation"
CATEGORIE = "Installation de systèmes"
# Dans le Live, « Téléchargements » est en mémoire, trop petit pour une image : on le déplace sur la clé.
TELECHARGEMENTS = ('if "%SystemDrive%"=="X:" reg add "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\User Shell Folders"'
                   ' /v "{374DE290-123F-4565-9164-39C4925E467B}" /t REG_SZ /d "%~d0\\LUDO-Travail" /f >nul')
AGENT = {"User-Agent": "outils-installation/1.0"}

# WinNTSetup (JFX) : archive 5.4.2 x64 telle que PhoenixPE la distribue dans son script public.
NTSETUP = ("https://raw.githubusercontent.com/PhoenixPE/PhoenixPE/24c2efe23e125ecf1bca55880a76faf562c5878f/"
           "Projects/PhoenixPE/Applications/System%20Tools/WinNTSetup.script")
NTSETUP_TAILLE = 1489269
NTSETUP_SHA = "c01bf6172312732621cd638d09d2a188f82f998019738712356f510584a4a1ae"


def sha256(chemin):
    h = hashlib.sha256()
    with open(chemin, "rb") as f:
        for bloc in iter(lambda: f.read(1 << 20), b""):
            h.update(bloc)
    return h.hexdigest()


def ouvrir(url):
    return urllib.request.urlopen(urllib.request.Request(url, headers=AGENT), timeout=120)


def telecharger(url, cible, attendu=None):
    if cible.exists() and (not attendu or sha256(cible) == attendu):
        return cible
    print("téléchargement", cible.name, flush=True)
    cible.parent.mkdir(parents=True, exist_ok=True)
    part = cible.with_name(cible.name + ".part")
    with ouvrir(url) as r, open(part, "wb") as f:
        shutil.copyfileobj(r, f, 1 << 20)
    if attendu and sha256(part) != attendu:
        part.unlink()
        raise SystemExit(f"{cible.name} : SHA-256 différent de la valeur attendue, fichier refusé")
    part.replace(cible)
    return cible


def publication_github(depot, motif):
    """Dernière version publiée : (nom, adresse, SHA-256 annoncé par GitHub)."""
    with ouvrir(f"https://api.github.com/repos/{depot}/releases/latest") as r:
        for a in json.load(r)["assets"]:
            if re.fullmatch(motif, a["name"]):
                return a["name"], a["browser_download_url"], a["digest"].removeprefix("sha256:")
    raise SystemExit(f"{depot} : aucun fichier ne correspond à {motif}")


def winntsetup():
    script = telecharger(NTSETUP, CACHE / "WinNTSetup.script").read_text(encoding="utf-8-sig", errors="replace")
    section = script.split("[EncodedFile-x64-WinNTSetup_v542.rar]", 1)[1].split("\n[", 1)[0]
    lignes = dict(re.findall(r"^(\d+)=(\S*)", section, re.M))
    # PEBakery stocke l'archive telle quelle en base64, suivie d'un pied qu'on écarte.
    archive = base64.b64decode("".join(lignes[str(i)] for i in range(len(lignes))) + "==")[:NTSETUP_TAILLE]
    if hashlib.sha256(archive).hexdigest() != NTSETUP_SHA:
        raise SystemExit("WinNTSetup : SHA-256 différent de la valeur attendue, archive refusée")
    rar, dossier = CACHE / "WinNTSetup.rar", CACHE / "WinNTSetup"
    rar.write_bytes(archive)
    shutil.rmtree(dossier, ignore_errors=True)
    dossier.mkdir()
    # tar de Windows (libarchive) lit le RAR : pas besoin de 7-Zip.
    subprocess.run([r"C:\Windows\System32\tar.exe", "-xf", str(rar), "-C", str(dossier)], check=True)
    return dossier


def studio():
    sortie = CACHE / "studio"
    subprocess.run(["dotnet", "publish", str(ICI.parent / "studio" / "Studio.csproj"), "-c", "Release", "-r", "win-x64",
                    "--self-contained", "-p:PublishSingleFile=true", "-p:IncludeNativeLibrariesForSelfExtract=true",
                    "-p:EnableCompressionInSingleFile=true", "-o", str(sortie)], check=True)
    return sortie / "WinDeployStudio.exe"


def amorce():
    nom, url, empreinte = publication_github("lerapeurdu62280-debug/Amorce-Download", r"Amorce-Portable-.*\.zip")
    paquet = telecharger(url, CACHE / nom, empreinte)
    dossier = CACHE / "amorce"
    shutil.rmtree(dossier, ignore_errors=True)
    with zipfile.ZipFile(paquet) as z:
        z.extractall(dossier)
    return dossier / "Amorce"


def orchard_windows():
    nom, url, empreinte = publication_github("lerapeurdu62280-debug/OrchardWindows", r"OrchardDesktop-.*\.zip")
    paquet = telecharger(url, CACHE / nom, empreinte)
    dossier = CACHE / "orchard-windows"
    shutil.rmtree(dossier, ignore_errors=True)
    with zipfile.ZipFile(paquet) as z:
        z.extractall(dossier)
    return dossier


def mobiles():
    dossier = ICI.parent / "mobiles"
    subprocess.run([sys.executable, str(dossier / "construire.py")], check=True)
    return dossier / "sortie"


def ini(chemin, lignes):
    chemin.write_text("\r\n".join(lignes) + "\r\n", encoding="utf-16", newline="")


def vider(dossier):
    """Supprime un dossier d'outil, fichiers en lecture seule compris (ignore_errors les laissait en silence)."""
    def reessayer(fonction, chemin, _):
        os.chmod(chemin, stat.S_IWRITE)
        fonction(chemin)
    if dossier.exists():
        shutil.rmtree(dossier, onexc=reessayer)


def fabriquer(cle, lanceur, nom, description, source, ajout, lancer, categorie=CATEGORIE, icone_voisine=None):
    dossier = cle / "Outils-portables" / "Personnels" / nom
    vider(dossier)
    distrib = dossier / "Distribution"
    if source:
        shutil.copytree(source, distrib, ignore=shutil.ignore_patterns("*_mru.txt", "*.ini.txt", "*.part", "*.pdb"))
    else:
        distrib.mkdir(parents=True)
    if ajout:
        shutil.copy2(ajout, distrib)
    (distrib / "ouvrir.cmd").write_text("\n".join(["@echo off", *lancer]) + "\n", encoding="cp850", newline="\r\n")
    # launch.ini ne sert ici qu'à donner au menu l'icône du vrai programme.
    programmes = sorted(distrib.glob("*.exe"), key=lambda p: p.name != "WinDeployStudio.exe")
    icone = str(programmes[0].relative_to(dossier)) if programmes else icone_voisine or "LudoOuvrir.exe"
    ini(dossier / "launch.ini", ["[Tool]", "Executable=" + icone, "Mode=gui"])
    ini(dossier / "ludo-tool.ini", ["[Tool]", "Exe=LudoOuvrir.exe", "Category=atelier",
                                    "CategoryLabel=" + categorie, "Description=" + description])
    shutil.copy2(lanceur, dossier / lanceur.name)
    print("installé :", nom)


def main():
    if len(sys.argv) != 3 or sys.argv[1] != "--cle":
        raise SystemExit(__doc__)
    cle = Path(sys.argv[2] + "/")
    if not cle.is_dir():
        raise SystemExit(f"{cle} introuvable")
    CACHE.mkdir(parents=True, exist_ok=True)

    lanceur = CACHE / "LudoOuvrir.exe"
    subprocess.run([r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe", "/nologo", "/target:winexe",
                    "/utf8output", "/codepage:65001", "/r:System.Windows.Forms.dll", f"/out:{lanceur}",
                    str(ICI / "LudoOuvrir.cs")], check=True)
    moteur = winntsetup()
    for outil in [
        ("Installer Windows", "Installer Windows avec WinDeploy Studio, guide inclus.",
         moteur, studio(), ['start "" "%~dp0WinDeployStudio.exe"']),
        ("WinNTSetup", "Moteur d'installation Windows seul.",
         moteur, None, ['start "" "%~dp0WinNTSetup_x64.exe"']),
        ("Amorce", "Clé bootable : Windows, Android, Linux, rétro.",
         amorce(), None, [TELECHARGEMENTS, 'start "" "%~dp0Amorce.exe"']),
        ("OrchardWindows", "Linux sur ancien iPhone ou iPad (WSL2 ou SSH).",
         orchard_windows(), None, ['start "" "%~dp0OrchardWindows.exe"']),
        ("Linux et ChromeOS", "Mint, Zorin, Ubuntu ou ChromeOS Flex sur clé.",
         None, None, [TELECHARGEMENTS, r'start "" "%~dp0..\..\Amorce\Distribution\Amorce.exe" --linux'],
         CATEGORIE, r"..\Amorce\Distribution\Amorce.exe"),
        ("LUDO Mobiles", "Android branché et sauvegardes iPhone.",
         mobiles(), None, ['start "" "%~dp0LUDOMobiles.exe"'], "Téléphones et tablettes"),
    ]:
        fabriquer(cle, lanceur, *outil)
    # Ancien nom de « Linux et ChromeOS » : il ne doit plus apparaître au menu.
    vider(cle / "Outils-portables" / "Personnels" / "Installer ChromeOS et Linux")

    # VerifActivation : LudoLauncher refuse son .cmd, LudoOuvrir le lance.
    verif = cle / "Outils-portables" / "Personnels" / "VerifActivation"
    if verif.exists():
        lignes = (verif / "ludo-tool.ini").read_text(encoding="utf-16").splitlines()
        ini(verif / "ludo-tool.ini", ["Exe=LudoOuvrir.exe" if l.startswith("Exe=") else l for l in lignes])
        (verif / "launch.ini").unlink(missing_ok=True)
        (verif / "LudoLauncher.exe").unlink(missing_ok=True)
        shutil.copy2(lanceur, verif / lanceur.name)
    print("terminé")


if __name__ == "__main__":
    main()
