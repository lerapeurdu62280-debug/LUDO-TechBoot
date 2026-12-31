"""Ajoute le menu Démarrer S.O.S INFO LUDO à un Live construit, sans relancer PEBakery ni ouvrir de fenêtre.

  python accroche-live.py 11 10

À relancer après chaque reconstruction PEBakery (supprimer alors l'ancien .avant.iso) ou modification de menu\\ .
"""
import json, shutil, subprocess, sys
from pathlib import Path

PE = Path(__file__).resolve().parent.parent
import os
WIMLIB = os.environ.get("LUDO_TECHBOOT_WIMLIB", r"D:\Logiciels_SOSINFOLUDO\LUDO TechBoot\Kit\Outils-portables\Wimlib\wimlib-imagex.exe")
SEPT_ZIP = r"C:\Program Files\7-Zip\7z.exe"
OSCDIMG = PE / r"Win11\Projects\PhoenixPE\Tools\x64\oscdimg.exe"
SORTIE = PE / "menu" / "sortie"
MENU = r"X:\Windows\System32\LudoMarque\LudoMenu.exe"
ACCROCHE = ("Run('" + MENU + " /demarrage')").encode()
REPERE = rb"PhoenixPE Startup..."
SHELL = "\\Program Files\\WinXShell\\"
RESEAU = r"\Program Files\PENetwork\PENetwork.ini"


def lancer(*args):
    subprocess.run([str(a) for a in args], check=True, stdout=subprocess.DEVNULL)


def brancher_shell(dossier):
    """Bouton Démarrer : notre logo à la place de celui de Windows, et notre menu au clic."""
    fiche = dossier / "WinXShell.jcfg"
    cfg = json.loads(fiche.read_text(encoding="utf-8-sig"))
    for section in ("JS_STARTMENU", "::STARTMENU"):
        cfg.setdefault(section, {}).update(start_icon="files", start_command="StartButton:onClick")
    fiche.write_text(json.dumps(cfg, indent=2), encoding="utf-8-sig")

    script = dossier / "WinXShell.lua"
    texte = script.read_bytes()
    debut = texte.index(b"function StartButton:onClick()")
    fin = texte.index(b"Shell.onHotKey['WIN+S']", debut)
    appel = MENU.replace("\\", "\\\\")
    corps = f"function StartButton:onClick()\n  App:Run('{appel}', '/basculer')\nend\n\n".encode()
    script.write_bytes(texte[:debut] + corps + texte[fin:])


for v in sys.argv[1:]:
    iso = PE / "ISO" / f"LUDO-Live-{v}.iso"
    avant = iso.with_suffix(".avant.iso")
    if not avant.exists():
        iso.rename(avant)
    travail = PE / "injecte" / f"Win{v}"
    shutil.rmtree(travail, ignore_errors=True)
    # On repart toujours de l'image sortie de PEBakery : relancer ce script donne le même résultat.
    lancer(SEPT_ZIP, "x", "-y", "-bso0", f"-o{travail}", avant)
    wim = next((travail / "sources").glob("[Bb]oot.wim"))
    pris = travail.parent / f"pris{v}"
    for chemin in (r"\Windows\System32\PhoenixPE.au3", SHELL + "WinXShell.jcfg", SHELL + "WinXShell.lua", RESEAU):
        lancer(WIMLIB, "extract", wim, "1", chemin, f"--dest-dir={pris}", "--no-acls")

    au3 = pris / "PhoenixPE.au3"
    lignes = [l for l in au3.read_bytes().split(b"\n") if b"LudoOutils.au3" not in l and b"LudoMenu.exe" not in l]
    i = next(n for n, l in enumerate(lignes) if l.lstrip().startswith(b"WriteLog(") and REPERE in l)
    fin = b"\r" if lignes[i].endswith(b"\r") else b""
    lignes.insert(i, ACCROCHE + fin)
    au3.write_bytes(b"\n".join(lignes))
    # PE Network initialise le réseau depuis la zone de notification, sans surgir devant le menu.
    ini = pris / "PENetwork.ini"
    reglages = ini.read_bytes().decode("utf-16")
    assert "StartToTray=" in reglages, "réglage StartToTray introuvable"
    ini.write_bytes(reglages.replace("StartToTray=No", "StartToTray=Yes").replace("ShowMain=Yes", "ShowMain=No").encode("utf-16"))
    brancher_shell(pris)

    marque = "\\Windows\\System32\\LudoMarque\\"
    ajouts = [(au3, r"\Windows\System32\PhoenixPE.au3"), (pris / "WinXShell.jcfg", SHELL + "WinXShell.jcfg"),
              (pris / "WinXShell.lua", SHELL + "WinXShell.lua"), (SORTIE / "LudoMenu.exe", marque + "LudoMenu.exe"),
              (ini, RESEAU), (SORTIE / "logo.png", marque + "logo.png"), (SORTIE / "polices", marque + "polices")]
    # WinXShell cherche Resources\<thème>\Start_*.ico.
    for nom in ("Start_Normal.ico", "Start_Pushed.ico"):
        for theme in ("Resources\\dark\\", "Resources\\"):
            ajouts.append((SORTIE / "demarrer.ico", SHELL + theme + nom))
    commandes = "".join(f'add "{s}" "{c}"\n' for s, c in ajouts)
    subprocess.run([WIMLIB, "update", str(wim), "1"], input=commandes, text=True, encoding="utf-8", check=True, stdout=subprocess.DEVNULL)
    shutil.rmtree(pris)

    nom = avant.read_bytes()[32768 + 40:32768 + 72].decode("ascii").strip()
    neuf = travail.parent / iso.name
    lancer(OSCDIMG, "-h", "-m", "-o", "-u1", "-udfver102", f"-l{nom}",
           f"-bootdata:2#p0,e,b{travail}\\boot\\etfsboot.com#pEF,e,b{travail}\\EFI\\microsoft\\boot\\efisys.bin",
           travail, neuf)
    neuf.replace(iso)
    shutil.rmtree(travail)
    print(f"{iso.name} : menu intégré, volume {nom}, {iso.stat().st_size / 1e6:.0f} Mo")
