"""Prépare l'essai de la chaîne complète (menu Ventoy de la clé, puis Live) dans QEMU, sans toucher à un vrai disque.

  python essai-ventoy.py              fabrique essai-vm\\charge.iso et un disque virtuel vide
  python essai-vm.py demarrer 11 installer     puis, dans le Live : d:go  (installe Ventoy sur le disque virtuel)
  python essai-vm.py demarrer cle              démarre sur ce disque, comme un PC sur la clé

La clé (H:) est seulement lue : on reprend son dossier ventoy\\, recouvert par le thème du dossier installé
et par essai-vm\\ventoy_grub.cfg s'il existe. « essai-ventoy.py theme » ne recharge que cela, sans vider le disque ; « leger » laisse de côté les Live
(menu seul, copie en une minute au lieu d'une demi-heure).
"""
import json, os, shutil, subprocess, sys, zipfile
from pathlib import Path

PE = Path(__file__).resolve().parent.parent
VM = PE / "essai-vm"
CHARGE = VM / "charge"
import os
APP = Path(os.environ.get("LUDO_TECHBOOT_APP", r"D:\Logiciels_SOSINFOLUDO\LUDO TechBoot"))
OSCDIMG = PE / r"Win11\Projects\PhoenixPE\Tools\x64\oscdimg.exe"
CLE = Path("H:/")

# Refuse de tourner hors de QEMU : ce script efface le disque 0 de la machine qui l'exécute.
GO = r"""@echo off
reg query HKLM\HARDWARE\DESCRIPTION\System\BIOS /v SystemManufacturer | findstr /c:"QEMU" >nul
if errorlevel 1 echo Ce script ne tourne que dans la machine virtuelle.& exit /b 1
xcopy /e /i /q /y "%~dp0ventoy-1.1.19" X:\vt >nul
cd /d X:\vt
Ventoy2Disk.exe VTOYCLI /I /PhyDrive:0 /FS:EXFAT
type cli_done.txt
ping -n 8 127.0.0.1 >nul
set V=
for %%d in (C D E F G H I J K) do vol %%d: 2>nul | findstr /c:"Ventoy" >nul && set V=%%d:
if not defined V echo Partition Ventoy introuvable.& exit /b 1
label %V% LUDOBOOT
ping -n 8 127.0.0.1 >nul
robocopy "%~dp0contenu" %V% /e /njh /ndl /nfl /np
echo FINI %V%
"""

shutil.rmtree(CHARGE, ignore_errors=True)
contenu = CHARGE / "contenu"
THEME_SEUL = "theme" in sys.argv[1:]
shutil.copytree(CLE / "ventoy", contenu / "ventoy", ignore=shutil.ignore_patterns("*.bak", "*.pf2"))
shutil.copytree(APP / "ventoy" / "ludo-v2", contenu / "ventoy" / "ludo-v2", dirs_exist_ok=True)
fiche = contenu / "ventoy" / "ventoy.json"
config = json.loads(fiche.read_text(encoding="utf-8-sig"))
modele = json.loads((APP / "ventoy" / "ventoy.json").read_text(encoding="utf-8-sig"))
config.update(theme=modele["theme"], control=modele["control"])
fiche.write_text(json.dumps(config, indent=2, ensure_ascii=False), encoding="utf-8")
if (VM / "ventoy_grub.cfg").exists():
    shutil.copyfile(VM / "ventoy_grub.cfg", contenu / "ventoy" / "ventoy_grub.cfg")
if not THEME_SEUL:
    with zipfile.ZipFile(APP / "ventoy-1.1.19-windows.zip") as z:
        z.extractall(CHARGE)
    for dossier, fichiers in (("02-Windows-Live", [] if "leger" in sys.argv else sorted((PE / "ISO").glob("LUDO-Live-1?.iso"))),
                              ("03-Boot", sorted((APP / "LivePack").glob("supergrub2*.iso")))):
        (contenu / "ISO" / dossier).mkdir(parents=True)
        for f in fichiers:
            os.link(f, contenu / "ISO" / dossier / f.name)
    shutil.copytree(VM / "cle" / "Outils-portables", contenu / "Outils-portables")
    (CHARGE / "go.cmd").write_text(GO, encoding="ascii", newline="\r\n")

subprocess.run([str(OSCDIMG), "-h", "-m", "-u2", "-udfver102", "-lCHARGE", str(CHARGE), str(VM / "charge.iso")],
               check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
shutil.rmtree(CHARGE)
if not THEME_SEUL:
    with open(VM / "disque.img", "wb") as f:
        f.truncate(4 * 1024 ** 3)
print("charge.iso prêt" + ("" if THEME_SEUL else ", disque.img vide créé"))
