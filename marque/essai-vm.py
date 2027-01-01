"""Démarre un Live dans QEMU sans aucune fenêtre, avec une clé LUDOBOOT simulée, et capture l'écran.

  python essai-vm.py demarrer 11        (UEFI ; ajouter "bios" pour l'ancien démarrage)
  python essai-vm.py demarrer 11 installer     Live + disque virtuel vide (voir essai-ventoy.py)
  python essai-vm.py demarrer 11 client        Live + faux disque client et disque de sauvegarde
  python essai-vm.py demarrer cle              démarre sur le disque virtuel Ventoy
  python essai-vm.py capture ecran.png
  python essai-vm.py touche ret
  python essai-vm.py clic 960 540       (pixels de la dernière capture)
  python essai-vm.py taper "cpu"
  python essai-vm.py arreter
"""
import bz2, json, os, shutil, socket, struct, subprocess, sys, time
from pathlib import Path

PE = Path(__file__).resolve().parent.parent
VM = PE / "essai-vm"
N = os.environ.get("ESSAI_N", "")   # second essai en parallèle : clé, disques et port séparés
CLE = VM / f"cle{N}"
PORT = 45454 + int(os.environ.get("ESSAI_N") or 0)
APP = Path(os.environ.get("LUDO_TECHBOOT_APP", r"D:\Logiciels_SOSINFOLUDO\LUDO TechBoot"))
TELECHARGEMENTS = Path.home() / "Downloads"
INCLUS = ["7Zip", "ExplorerPP", "NotepadPP", "CrystalDiskInfo", "WinDirStat", "TestDisk", "Rufus"]
# La clé simulée (FAT, 500 Mo au plus) ne porte qu'un échantillon des outils.
ECHANTILLON = ["Everything", "CPUZ", "CrystalDiskMark", "ProcessExplorer", "Autoruns", "Disk2vhd",
               "BlueScreenView", "USBDeview", "Rclone", "PuTTY", "SumatraPDF", "DoubleCommander",
               "AccessEnum", "LessMSI",
               "Installer Windows", "WinNTSetup", "Linux et ChromeOS", "LUDO Mobiles"]


def qmp(*commandes):
    for essai in range(60):
        try:
            s = socket.create_connection(("127.0.0.1", PORT), timeout=30)
            break
        except ConnectionRefusedError:
            time.sleep(1)
    else:
        raise RuntimeError("QEMU ne répond pas")
    with s:
        f = s.makefile("rw", encoding="utf-8")
        f.readline()
        for c in [{"execute": "qmp_capabilities"}, *commandes]:
            f.write(json.dumps(c) + "\n")
            f.flush()
            while True:
                r = json.loads(f.readline())
                if "error" in r:
                    raise RuntimeError(r["error"])
                if "return" in r:
                    break


def preparer():
    if not (VM / "qemu-system-x86_64.exe").exists():
        VM.mkdir(exist_ok=True)
        subprocess.run([r"C:\Program Files\7-Zip\7z.exe", "x", "-y", "-bso0",
                        TELECHARGEMENTS / "qemu-w64-setup-20261218.exe", f"-o{VM}",
                        "*.dll", "qemu-system-x86_64.exe", "share\\*"], check=True)
    shutil.rmtree(CLE, ignore_errors=True)
    outils = CLE / "Outils-portables"
    ia = PE / "ia" / "contenu" / "IA"
    if (ia / "LudoIA.exe").exists():  # sans le modèle : la clé simulée est limitée à 500 Mo
        shutil.copytree(ia / "marque", CLE / "IA" / "marque")
        shutil.copy(ia / "LudoIA.exe", CLE / "IA")
    for nom in INCLUS:
        shutil.copytree(APP / "Kit" / "Outils-portables" / nom, outils / nom)
    for nom in ECHANTILLON:
        source = APP / "Portables-Atelier" / "Outils-portables" / "Personnels" / nom
        shutil.copytree(source, outils / "Personnels" / nom)
    if (VM / "pilotes").is_dir():  # échantillon de paquets SDIO (petits : la clé simulée est limitée à 500 Mo)
        shutil.copytree(VM / "pilotes", CLE / "Pilotes" / "SDIO")


def demarrer(version, bios, installer):
    cle = version == "cle"
    if not (cle or installer):
        preparer()
    support = f"if=none,id=cle,format=raw,readonly=on,file.driver=vvfat,file.dir=cle{N},file.label=LUDOBOOT"
    # SDIO écrit ses index et journaux sur la clé : vvfat en écriture plante, on en fait une vraie image disque.
    if not (cle or installer) and (VM / "pilotes").is_dir():
        source = json.dumps({"driver": "vvfat", "dir": f"cle{N}", "label": "LUDOBOOT"})
        subprocess.run([str(VM / "qemu-img.exe"), "convert", "-O", "raw", "json:" + source, f"cle{N}.img"], cwd=VM, check=True)
        support = f"if=none,id=cle,format=raw,file=cle{N}.img"
    if cle or installer:
        support = f"if=none,id=cle,format=raw,file=disque.img"
    args = [VM / "qemu-system-x86_64.exe", "-L", "share", "-machine", "pc" if bios else "q35",
            "-accel", "whpx", "-accel", "tcg", "-cpu", os.environ.get("ESSAI_CPU", "max"), "-smp", "4", "-m", "8192" if IA else "4096",
            "-display", "none", "-nic", "none", "-qmp", f"tcp:127.0.0.1:{PORT},server,nowait",
            "-device", "qemu-xhci", "-device", "usb-tablet",
            "-drive", support, "-device", "usb-storage,drive=cle" + (",bootindex=1" if cle else "")]
    if not cle:
        args += ["-cdrom", PE / "ISO" / f"LUDO-Live-{version}.iso", "-boot", "order=d"]
    if installer:
        args += ["-drive", "if=none,id=charge,media=cdrom,readonly=on,file=charge.iso", "-device", "ide-cd,drive=charge"]
    if "client" in sys.argv[3:]:   # faux PC client et disque de sauvegarde ; client.iso fournit go.cmd
        for bus, (nom, taille) in enumerate((("client", 6), ("sortie", 2))):
            if not (VM / f"{nom}{N}.img").exists():   # gardé d'un essai à l'autre : go.cmd reformate de toute façon
                with open(VM / f"{nom}{N}.img", "wb") as f:
                    f.truncate(taille * 1024 ** 3)
            args += ["-drive", f"if=none,id={nom},format=raw,file={nom}{N}.img", "-device", f"ide-hd,drive={nom},bus=ide.{bus}"]
        args += ["-drive", "if=none,id=outils,media=cdrom,readonly=on,file=client.iso", "-device", "ide-cd,drive=outils,bus=ide.3"]
    if "virtio" in sys.argv[3:]:   # disque sans pilote dans Windows : il n'apparaît que si SDIO installe viostor
        if not (VM / f"virtio{N}.img").exists():
            with open(VM / f"virtio{N}.img", "wb") as f:
                f.truncate(1024 ** 3)
        args += ["-drive", f"if=none,id=virtio,format=raw,file=virtio{N}.img", "-device", "virtio-blk-pci,drive=virtio"]
    if IA:
        args += ["-drive", f"if=none,id=ia,media=cdrom,readonly=on,file={PE / 'ia' / 'ia.iso'}", "-device", "ide-cd,drive=ia"]
    if not bios:
        code = VM / "share" / "edk2-x86_64-code.fd"
        (VM / f"uefi-vars{N}.fd").write_bytes(bz2.decompress((TELECHARGEMENTS / "edk2-i386-vars.fd.bz2").read_bytes()))
        args += ["-drive", f"if=pflash,format=raw,unit=0,readonly=on,file={code}",
                 "-drive", f"if=pflash,format=raw,unit=1,file=uefi-vars{N}.fd"]
    journal = open(VM / f"qemu{N}.log", "wb")
    p = subprocess.Popen([str(a) for a in args], cwd=VM, stdout=journal, stderr=journal,
                         creationflags=subprocess.CREATE_NO_WINDOW)
    # "Appuyez sur une touche pour démarrer du CD" : répondre pendant les premières secondes.
    # Pas sur la clé : Entrée choisirait la première entrée du menu Ventoy.
    for _ in range(0 if cle else 20):
        time.sleep(1)
        if p.poll() is not None:
            sys.exit((VM / "qemu.log").read_text(errors="replace"))
        qmp({"execute": "human-monitor-command", "arguments": {"command-line": "sendkey ret"}})
    print("QEMU lancé, PID", p.pid)


def capture(chemin):
    qmp({"execute": "screendump", "arguments": {"filename": str(Path(chemin).resolve()), "format": "png"}})
    time.sleep(0.5)


def touche(nom):
    qmp({"execute": "human-monitor-command", "arguments": {"command-line": f"sendkey {nom}"}})


def clic(x, y):
    png = VM / f"clic{N}.png"
    capture(png)
    largeur, hauteur = struct.unpack(">II", png.read_bytes()[16:24])
    png.unlink()
    pos = [{"type": "abs", "data": {"axis": a, "value": int(v * 32767 / t)}}
           for a, v, t in (("x", x, largeur), ("y", y, hauteur))]
    qmp({"execute": "input-send-event", "arguments": {"events": pos}})
    time.sleep(0.3)
    for bas in (True, False):
        qmp({"execute": "input-send-event",
             "arguments": {"events": [{"type": "btn", "data": {"button": "left", "down": bas}}]}})
        time.sleep(0.1)


IA = "ia" in sys.argv[3:]  # disque IA en plus, 8 Go de RAM
action = sys.argv[1]
if action == "demarrer":
    demarrer(sys.argv[2], "bios" in sys.argv[3:], "installer" in sys.argv[3:])
elif action == "capture":
    capture(sys.argv[2])
elif action == "touche":
    touche(sys.argv[2])
elif action == "clic":
    clic(int(sys.argv[2]), int(sys.argv[3]))
elif action == "taper":
    for c in sys.argv[2]:
        # Les Live sont en AZERTY : sendkey désigne des positions de touches QWERTY.
        touche({" ": "spc", "a": "q", "q": "a", "z": "w", "w": "z", "m": "semicolon", ":": "dot", "/": "shift-dot"}.get(c, c))
        time.sleep(0.15)
elif action == "arreter":
    qmp({"execute": "quit"})
