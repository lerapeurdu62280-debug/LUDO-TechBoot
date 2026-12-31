"""Met les outils « Installation de systèmes » sur une clé LUDO TechBoot déjà préparée.

  python outils/outils-installation.py --cle E:

Rien à aller chercher à la main : WinDeploy Studio est compilé depuis studio/, WinNTSetup, Amorce,
Rufus et l'image ChromeOS Flex sont téléchargés depuis leurs sources publiques et vérifiés par SHA-256.
Il faut Windows 10/11, Python 3 et le SDK .NET 10.
"""
import base64, hashlib, json, re, shutil, subprocess, sys, urllib.request, zipfile
from pathlib import Path

ICI = Path(__file__).resolve().parent
CACHE = ICI / "cache" / "installation"
CATEGORIE = "Installation de systèmes"
AGENT = {"User-Agent": "outils-installation/1.0"}

# WinNTSetup (JFX) : archive 5.4.2 x64 telle que PhoenixPE la distribue dans son script public.
NTSETUP = ("https://raw.githubusercontent.com/PhoenixPE/PhoenixPE/24c2efe23e125ecf1bca55880a76faf562c5878f/"
           "Projects/PhoenixPE/Applications/System%20Tools/WinNTSetup.script")
NTSETUP_TAILLE = 1489269
NTSETUP_SHA = "c01bf6172312732621cd638d09d2a188f82f998019738712356f510584a4a1ae"

CHROMEOS = "chromeos_16868.39.0_reven_recovery_stable-channel_RevenMPKeys-v11.bin.zip"
CHROMEOS_URL = "https://dl.google.com/dl/edgedl/chromeos/recovery/" + CHROMEOS
CHROMEOS_SHA = "fe176395e4f0cae4143a74bcda4e856b7ecb40da446d6031bc8cc411f497e7c9"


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


def rufus(cle):
    if any((cle / "Outils-portables" / "Rufus").glob("rufus-*.exe")):
        return
    nom, url, empreinte = publication_github("pbatard/rufus", r"rufus-[\d.]+p\.exe")
    cible = cle / "Outils-portables" / "Rufus" / nom
    cible.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(telecharger(url, CACHE / nom, empreinte), cible)


def ini(chemin, lignes):
    chemin.write_text("\r\n".join(lignes) + "\r\n", encoding="utf-16", newline="")


def fabriquer(cle, lanceur, nom, guide, description, source, ajout, lancer):
    dossier = cle / "Outils-portables" / "Personnels" / nom
    shutil.rmtree(dossier, ignore_errors=True)
    distrib = dossier / "Distribution"
    if source:
        shutil.copytree(source, distrib)
    else:
        distrib.mkdir(parents=True)
    if ajout:
        shutil.copy2(ajout, distrib)
    shutil.copy2(ICI / "guides" / f"{guide}.html", distrib / "guide.html")
    shutil.copytree(ICI / "guides" / "medias", distrib / "medias")
    for police in (ICI.parent / "menu").glob("police*.ttf"):
        shutil.copy2(police, distrib / "medias")
    # Dans le Live, Firefox repart de zéro à chaque démarrage : un profil préparé évite son écran d'accueil.
    prefs = {"browser.aboutwelcome.enabled": "false", "browser.preonboarding.enabled": "false",
             "termsofuse.bypassNotification": "true", "datareporting.policy.dataSubmissionEnabled": "false",
             "datareporting.policy.dataSubmissionPolicyBypassNotification": "true",
             "browser.shell.checkDefaultBrowser": "false", "browser.startup.homepage_override.mstone": '"ignore"',
             "browser.toolbars.bookmarks.visibility": '"never"'}
    (distrib / "user.js").write_text("".join(f'user_pref("{k}", {v});\n' for k, v in prefs.items()), encoding="ascii")
    cmd = ["@echo off",
           'set "G=%~dp0guide.html"',
           'set "F=%ProgramFiles%\\Firefox\\firefox.exe"',
           'if not "%SystemDrive%"=="X:" (start "" "%G%" & goto outil)',
           'mkdir "%TEMP%\\guide-firefox" 2>nul',
           'copy /y "%~dp0user.js" "%TEMP%\\guide-firefox\\" >nul',
           'start "" "%F%" -profile "%TEMP%\\guide-firefox" "%G%"',
           ':outil',
           *lancer]
    (distrib / "ouvrir.cmd").write_text("\n".join(cmd) + "\n", encoding="ascii", newline="\r\n")
    # launch.ini ne sert ici qu'à donner au menu l'icône du vrai programme.
    programmes = sorted(distrib.glob("*.exe"), key=lambda p: p.name != "WinDeployStudio.exe")
    icone = str(programmes[0].relative_to(dossier)) if programmes else "LudoOuvrir.exe"
    ini(dossier / "launch.ini", ["[Tool]", "Executable=" + icone, "Mode=gui"])
    ini(dossier / "ludo-tool.ini", ["[Tool]", "Exe=LudoOuvrir.exe", "Category=atelier",
                                    "CategoryLabel=" + CATEGORIE, "Description=" + description])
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
        ("Installer Windows", "windows", "Installer Windows sur un disque avec WinDeploy Studio, guide ouvert à côté.",
         moteur, studio(), ['start "" "%~dp0WinDeployStudio.exe"']),
        ("WinNTSetup", "windows", "Le moteur d'installation Windows seul, avec le même guide.",
         moteur, None, ['start "" "%~dp0WinNTSetup_x64.exe"']),
        ("Amorce", "android-tv", "Préparer une clé Android TV (logo, applications, Wi-Fi) avec Amorce, guide ouvert à côté.",
         amorce(), None, [
             # Dans le Live, « Téléchargements » est en mémoire, trop petit pour une ISO : on le déplace sur la clé.
             'if "%SystemDrive%"=="X:" reg add "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\User Shell Folders"'
             ' /v "{374DE290-123F-4565-9164-39C4925E467B}" /t REG_SZ /d "%~d0\\LUDO-Travail" /f >nul',
             'start "" "%~dp0Amorce.exe"']),
        ("Installer ChromeOS et Linux", "chromeos-linux",
         "Écrire ChromeOS Flex sur une 2e clé avec Rufus ; installer Linux. Guide inclus.", None, None,
         [r'for %%r in ("%~dp0..\..\..\Rufus\rufus-*.exe") do start "" "%%r" -i "%~d0\ISO\11-Windows\ChromeOS-Flex' + "\\" + CHROMEOS + '"']),
    ]:
        fabriquer(cle, lanceur, *outil)

    rufus(cle)
    image = cle / "ISO" / "11-Windows" / "ChromeOS-Flex" / CHROMEOS
    telecharger(CHROMEOS_URL, image, CHROMEOS_SHA)
    print("terminé")


if __name__ == "__main__":
    main()
