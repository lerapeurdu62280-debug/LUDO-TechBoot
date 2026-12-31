"""Fabrique la police Manrope (format GRUB PF2), la sélection en verre et le theme.txt du menu de démarrage.

  python -E -P theme_demarrage.py        écrit dans LUDO TechBoot\\ventoy\\ (recopier ensuite sur la clé)
"""
import json, struct
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
from fontTools.ttLib import TTFont

ICI = Path(__file__).resolve().parent
import os
VENTOY = Path(os.environ.get("LUDO_TECHBOOT_VENTOY", r"D:\Logiciels_SOSINFOLUDO\LUDO TechBoot\ventoy"))
THEME = VENTOY / "ludo-v2"
NOM, TAILLE, SOURCE = "Ludo Manrope 28", 28, ICI / "police2.ttf"
PF2 = "LudoManrope28.pf2"


def pf2():
    police = ImageFont.truetype(str(SOURCE), TAILLE)
    presents = TTFont(SOURCE).getBestCmap()
    codes = [c for c in [*range(0x20, 0x7F), *range(0xA0, 0x180), 0x2013, 0x2014, 0x2018, 0x2019,
                         0x201C, 0x201D, 0x2022, 0x2026, 0x20AC] if c in presents]
    glyphes = []
    for c in codes:
        ch = chr(c)
        x0, y0, x1, y1 = police.getbbox(ch, mode="1", anchor="ls")
        l, h = x1 - x0, y1 - y0
        bits = b""
        if l > 0 and h > 0:
            image = Image.new("1", (l, h), 0)
            dessin = ImageDraw.Draw(image)
            dessin.fontmode = "1"
            dessin.text((-x0, -y0), ch, font=police, fill=1, anchor="ls")
            # PF2 : bits contigus, sans alignement de ligne.
            suite = "".join("1" if p else "0" for p in image.get_flattened_data())
            suite += "0" * (-len(suite) % 8)
            bits = bytes(int(suite[i:i + 8], 2) for i in range(0, len(suite), 8))
        else:
            l = h = 0
        glyphes.append((c, l, h, x0, -y1, round(police.getlength(ch, mode="1")), bits))

    monte, descend = police.getmetrics()
    section = lambda nom, corps: nom + struct.pack(">I", len(corps)) + corps
    texte = lambda s: s.encode() + b"\0"
    entete = section(b"FILE", b"PFF2") + section(b"NAME", texte(NOM)) + section(b"FAMI", texte("Ludo Manrope"))
    entete += section(b"WEIG", texte("normal")) + section(b"SLAN", texte("normal"))
    for nom, v in ((b"PTSZ", TAILLE), (b"MAXW", max(g[1] for g in glyphes)), (b"MAXH", max(g[2] for g in glyphes)),
                   (b"ASCE", monte), (b"DESC", descend)):
        entete += section(nom, struct.pack(">H", v))

    position = len(entete) + 8 + 9 * len(glyphes) + 8
    index, donnees = b"", b""
    for c, l, h, x, y, avance, bits in glyphes:
        index += struct.pack(">IBI", c, 0, position + len(donnees))
        donnees += struct.pack(">HHhhh", l, h, x, y, avance) + bits
    (THEME / PF2).write_bytes(entete + section(b"CHIX", index) + b"DATA" + b"\xff\xff\xff\xff" + donnees)
    return len(glyphes)


def selection(bord=7, centre=8, loupe=4):
    """Rectangle arrondi translucide cyan, découpé en neuf morceaux pour GRUB."""
    c = (2 * bord + centre) * loupe
    image = Image.new("RGBA", (c, c), (0, 0, 0, 0))
    ImageDraw.Draw(image).rounded_rectangle((0, 0, c - 1, c - 1), radius=bord * loupe,
                                            fill=(53, 196, 240, 62), outline=(94, 214, 250, 215), width=2 * loupe)
    image = image.resize((c // loupe, c // loupe), Image.LANCZOS)
    bords = (0, bord, bord + centre, 2 * bord + centre)
    for j, v in enumerate(("n", "", "s")):
        for i, h in enumerate(("w", "", "e")):
            image.crop((bords[i], bords[j], bords[i + 1], bords[j + 1])).save(THEME / f"actif_{v + h or 'c'}.png")


THEME_TXT = f'''# LUDO TechBoot - S.O.S INFO LUDO (fabriqué par LudoPE\\menu\\theme_demarrage.py)
desktop-image: "background.png"
desktop-color: "#040c16"
title-text: ""
message-color: "#f7fafc"
message-bg-color: "#061529"
terminal-font: "Unifont Regular 16"
+ boot_menu {{
  left = 4%
  top = 19%
  width = 46%
  height = 71%
  item_font = "{NOM}"
  item_color = "#cfd9e8"
  selected_item_color = "#ffffff"
  item_height = 38
  item_padding = 12
  item_spacing = 15
  item_icon_space = 18
  icon_width = 36
  icon_height = 36
  selected_item_pixmap_style = "actif_*.png"
}}
'''

n = pf2()
selection()
(THEME / "theme.txt").write_text(THEME_TXT, encoding="utf-8", newline="\n")
(THEME / "LudoLarge32.pf2").unlink(missing_ok=True)

fiche = VENTOY / "ventoy.json"
config = json.loads(fiche.read_text(encoding="utf-8-sig"))
config["theme"].update(fonts=[f"/ventoy/ludo-v2/{PF2}"], ventoy_left="4%", ventoy_top="96%", ventoy_color="#5d6f88")
config["control"] = [c for c in config["control"] if "VTOY_MENU_LANGUAGE" not in c] + [{"VTOY_MENU_LANGUAGE": "fr_FR"}]
fiche.write_text(json.dumps(config, indent=2, ensure_ascii=False), encoding="utf-8")

assert (THEME / PF2).read_bytes()[:12] == b"FILE\0\0\0\x04PFF2" and n > 180
print(f"{PF2} : {n} caractères, sélection et theme.txt écrits")
