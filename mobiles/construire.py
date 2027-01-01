"""Compile LUDO Mobiles et rassemble tout ce qu'il lui faut dans mobiles\\sortie, puis le vérifie.

  python mobiles/construire.py

Télécharge scrcpy (avec adb) depuis ses versions GitHub et le pilote USB de Google, empreintes vérifiées.
"""
import hashlib, json, re, shutil, subprocess, sys, urllib.request, zipfile
from pathlib import Path

ICI = Path(__file__).resolve().parent
RACINE = ICI.parent
SORTIE = ICI / "sortie"
TIERS = ICI / "tiers"
NET = Path(r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319")
# Empreinte de l'archive dont le SHA-1 est celui qu'annonce le dépôt Android de Google (addon2-3.xml).
PILOTE = ("usb_driver_r13-windows.zip", "360b01d3dfb6c41621a3a64ae570dfac2c9a40cca1b5a1f136ae90d02f5e9e0b")


def telecharger(url, nom, attendue):
    fichier = TIERS / nom
    if not fichier.exists() or hashlib.sha256(fichier.read_bytes()).hexdigest() != attendue:
        print("téléchargement", nom, flush=True)
        urllib.request.urlretrieve(url, fichier)
    assert hashlib.sha256(fichier.read_bytes()).hexdigest() == attendue, f"empreinte incorrecte : {nom}"
    return fichier


def tiers():
    TIERS.mkdir(exist_ok=True)
    with urllib.request.urlopen("https://api.github.com/repos/Genymobile/scrcpy/releases/latest", timeout=60) as r:
        a = next(a for a in json.load(r)["assets"] if re.fullmatch(r"scrcpy-win64-v[\d.]+\.zip", a["name"]))
    archives = [telecharger(a["browser_download_url"], a["name"], a["digest"].removeprefix("sha256:")),
                telecharger("https://dl.google.com/android/repository/" + PILOTE[0], *PILOTE)]
    x = TIERS / "x"
    shutil.rmtree(x, ignore_errors=True)
    for archive in archives:
        with zipfile.ZipFile(archive) as z:
            z.extractall(x)
    return x


x = tiers()
scrcpy = next(x.glob("scrcpy-win64-*"))
shutil.rmtree(SORTIE, ignore_errors=True)
(SORTIE / "polices").mkdir(parents=True)
refs = [NET / "WPF" / n for n in ("PresentationFramework.dll", "PresentationCore.dll", "WindowsBase.dll")]
refs += [NET / n for n in ("System.Xaml.dll", "System.Core.dll", "System.Xml.dll", "System.Windows.Forms.dll")]
subprocess.run([str(NET / "csc.exe"), "/nologo", "/target:winexe", "/platform:x64", "/optimize+", "/utf8output", "/codepage:65001",
                f"/out:{SORTIE / 'LUDOMobiles.exe'}", f"/win32icon:{RACINE / 'Kit' / 'LUDO-TechBoot.ico'}",
                *[f"/r:{r}" for r in refs], str(ICI / "Mobiles.cs")], check=True)
shutil.copy2(ICI / "visuel" / "fond.jpg", SORTIE)
for p in (RACINE / "menu").glob("police*.ttf"):
    shutil.copy2(p, SORTIE / "polices")
shutil.copytree(scrcpy, SORTIE / "scrcpy", ignore=shutil.ignore_patterns("*.bat", "*.vbs", "*.png", "adb.exe", "Adb*.dll"))
shutil.copy2(scrcpy / "disconnected.png", SORTIE / "scrcpy")
shutil.copytree(x / "usb_driver", SORTIE / "pilote")
# adb est en 32 bits et le Live n'a pas la version 32 bits de winusb.dll : on la met à côté de lui, à part
# de scrcpy (64 bits), qui la chargerait à la place de la sienne.
(SORTIE / "adb").mkdir()
for n in ("adb.exe", "AdbWinApi.dll", "AdbWinUsbApi.dll"):
    shutil.copy2(scrcpy / n, SORTIE / "adb")
shutil.copy2(Path(r"C:\Windows\SysWOW64\winusb.dll"), SORTIE / "adb")

code = subprocess.run([str(SORTIE / "LUDOMobiles.exe"), "/essai"]).returncode
sys.exit("essais ratés : voir %TEMP%\\ludo-mobiles-essai.txt" if code else print("compilé, essais réussis"))
