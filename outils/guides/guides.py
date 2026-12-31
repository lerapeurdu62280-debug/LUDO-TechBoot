"""Écrit les 3 guides d'installation (HTML hors ligne) à partir du texte ci-dessous.  python guides.py"""
from pathlib import Path

ICI = Path(__file__).resolve().parent

# Une étape : (titre, [paragraphes], commandes ou "", ("attention"|"repere", texte) ou None)
GUIDES = {
    "windows": dict(
        titre="Installer Windows", sous="WinDeploy Studio et WinNTSetup, sur le disque d'un PC, sans passer par l'installateur Microsoft.",
        image="windows.jpg", faits=[("Efface", "les partitions que tu prépares"), ("Il faut", "une ISO, un WIM ou un ESD Windows"), ("Démarrage", "clé LUDO, Windows 11 Live")],
        etapes=[
            ("Sauver les données du client", [
                "Avant de toucher au disque, copie les fichiers du client sur un autre support : menu S.O.S INFO LUDO, Assistant IA, bouton « 1 Sauvegarder ».",
                "Note l'édition déjà installée (Famille ou Professionnel) : la licence numérique du PC ne s'active que sur la même."], "",
             ("attention", "L'étape 2 efface tout le disque choisi. Sans sauvegarde vérifiée, ne continue pas.")),
            ("Préparer le disque", [
                "Ouvre « Invite de commandes » en bas du menu, puis tape les lignes une par une.",
                "Après « list disk », repère le disque du PC à sa taille. Remplace N par son numéro. La clé LUDO et les disques externes apparaissent aussi dans la liste."],
             "diskpart\nlist disk\nselect disk N\nclean\nconvert gpt\ncreate partition efi size=200\nformat quick fs=fat32\nassign letter=S\ncreate partition primary\nformat quick fs=ntfs\nassign letter=W\nexit",
             ("attention", "« clean » efface le disque sélectionné sans demander de confirmation. Relis le numéro avant de valider.")),
            ("Ouvrir Studio et choisir Windows", [
                "Menu S.O.S INFO LUDO, Installation de systèmes, « Installer Windows ». Le guide et Studio s'ouvrent ensemble.",
                "Bouton « Changer » : choisis l'ISO sur la clé (dossier ISO\\11-Windows), ou un fichier install.wim / install.esd.",
                "Bouton « Éditions » : prends celle qui correspond à la licence du PC."], "", None),
            ("Choisir les deux partitions", [
                "Dans « Disque de destination », vérifie que c'est le disque préparé.",
                "Partition de démarrage : S: (FAT32, 200 Mo).",
                "Partition Windows : W: (NTFS)."], "",
             ("repere", "Studio refuse une partition Windows qui n'est pas vide. C'est voulu.")),
            ("Lancer l'installation", [
                "« Vérifier et continuer », relis le récapitulatif, puis tape INSTALLER W: en majuscules.",
                "« Installer maintenant ». La fenêtre de WinNTSetup s'ouvre et avance seule : ne ferme rien, ne débranche rien."], "",
             ("repere", "Si WinNTSetup affiche une erreur, lis-la puis ferme sa fenêtre : Studio reprend la main et donne le bilan.")),
            ("Redémarrer", [
                "Ferme Studio, menu, « Redémarrer », puis retire la clé quand l'écran s'éteint.",
                "Windows termine sa préparation au premier démarrage : langue, compte, réseau."], "",
             ("repere", "Studio est récent : s'il coince, ouvre « WinNTSetup » dans le menu. Mêmes choix, à la main : source install.wim, partition de démarrage S:, partition Windows W:, puis « Installation ».")),
        ]),
    "android-tv": dict(
        titre="Installer Android TV", sous="LineageOS TV sur un PC ou un mini-PC, avec l'installateur fourni dans l'image.",
        image="android-tv.jpg", faits=[("Efface", "la partition choisie, voire le disque"), ("Il faut", "un PC 64 bits Intel ou AMD"), ("Démarrage", "clé LUDO, sans passer par Windows")],
        etapes=[
            ("Vérifier le PC et sauver les données", [
                "Android TV sur PC est une version communautaire (LineageOS), pas un produit Google : ni Netflix en haute définition, ni garantie que le Wi-Fi ou le son marchent sur tous les PC.",
                "Copie d'abord les données du client. Dans le BIOS, désactive Secure Boot."], "",
             ("attention", "L'installation peut effacer le disque entier. Préviens le client avant.")),
            ("Essayer sans installer", [
                "Démarre sur la clé, rubrique « Installation de systèmes », « Android TV ».",
                "Choisis d'abord l'essai sans installation : tu vérifies image, son, Wi-Fi et télécommande."], "",
             ("repere", "Si l'écran reste noir en essai, il le restera une fois installé : n'installe pas.")),
            ("Installer sur le disque", [
                "Redémarre sur la clé, même image, puis l'entrée « Install ».",
                "Choisis la partition qui recevra Android, formate-la en ext4, et accepte l'installation du chargeur de démarrage EFI."], "",
             ("attention", "Relis le nom et la taille du disque avant de formater : la clé LUDO est aussi dans la liste.")),
            ("Premier démarrage", [
                "Retire la clé et redémarre. Le premier démarrage est long (plusieurs minutes).",
                "Suis l'assistant Android TV : langue, réseau, compte."], "", None),
            ("Clé personnalisée avec Amorce (facultatif)", [
                "Menu S.O.S INFO LUDO, Installation de systèmes, « Amorce ». Choisis Android TV.",
                "« Utiliser une ISO de mon PC » : prends l'image lineage du dossier ISO\\11-Windows de la clé LUDO.",
                "Règle applications, Wi-Fi et logo, puis écris sur une deuxième clé. Le PC du client démarre ensuite dessus."], "",
             ("attention", "La clé choisie dans Amorce est effacée. Ne prends jamais la clé LUDO.")),
        ]),
    "chromeos-linux": dict(
        titre="Installer ChromeOS Flex ou Linux", sous="ChromeOS Flex par une deuxième clé, Linux Mint directement depuis la clé LUDO.",
        image="chromeos-linux.jpg", faits=[("Efface", "le disque du PC, et la 2e clé"), ("Il faut", "une clé vide de 8 Go (ChromeOS)"), ("PC", "64 bits, 4 Go de RAM, 16 Go de disque")],
        etapes=[
            ("Choisir et sauver les données", [
                "ChromeOS Flex : PC ancien, usage navigateur, compte Google. Linux Mint : un bureau complet, proche de Windows.",
                "Copie les données du client avant tout : les deux installations peuvent effacer le disque."], "",
             ("attention", "La clé utilisée pour ChromeOS Flex est entièrement effacée. Ne prends jamais la clé LUDO.")),
            ("ChromeOS Flex : écrire la 2e clé", [
                "Branche une clé vide d'au moins 8 Go. Menu S.O.S INFO LUDO, « Installer ChromeOS et Linux » : Rufus s'ouvre avec l'image déjà choisie.",
                "Dans « Périphérique », prends la clé vide, puis « DÉMARRER » et confirme."], "",
             ("repere", "Si Rufus n'affiche pas l'image : bouton « SÉLECTION », dossier ISO\\11-Windows\\ChromeOS-Flex de la clé LUDO, tous les fichiers.")),
            ("ChromeOS Flex : installer", [
                "Éteins, retire la clé LUDO, démarre le PC sur la 2e clé.",
                "Essaie d'abord sans installer, vérifie Wi-Fi et son, puis choisis « Installer ChromeOS Flex »."], "",
             ("attention", "L'installation de ChromeOS Flex efface tout le disque du PC. Il n'y a pas de double démarrage.")),
            ("Linux Mint : démarrer", [
                "Démarre sur la clé LUDO, rubrique « Installation de systèmes », « Linux Mint ».",
                "Le bureau s'ouvre sans rien écrire sur le disque. Vérifie Wi-Fi, son, affichage."], "", None),
            ("Linux Mint : installer", [
                "Icône « Install Linux Mint » sur le bureau. Langue française, clavier français, coche les codecs multimédias.",
                "Type d'installation : « à côté de Windows » pour le garder, « effacer le disque » pour repartir de zéro.",
                "Crée le compte, attends la fin, redémarre et retire la clé."], "",
             ("repere", "Pour garder Windows, désactive d'abord BitLocker et le démarrage rapide depuis Windows.")),
        ]),
}

CSS = """
@font-face{font-family:Manrope;font-weight:400;src:url(police1.ttf)}
@font-face{font-family:Manrope;font-weight:600;src:url(police2.ttf)}
@font-face{font-family:Unbounded;font-weight:600;src:url(police3.ttf)}
@font-face{font-family:Unbounded;font-weight:800;src:url(police4.ttf)}
:root{--nuit:#0a0e17;--texte:#eef2f8;--doux:#a9b8d0;--cyan:#35c4f0;--ambre:#f5a842;--verre:rgba(23,34,56,.58);--trait:rgba(255,255,255,.12)}
*{box-sizing:border-box;margin:0}
html{scroll-behavior:smooth}
body{background:var(--nuit) center/cover fixed;color:var(--texte);font:400 17px/1.6 Manrope,sans-serif;overflow-x:hidden}
body::before{content:"";position:fixed;inset:0;z-index:-1;background:linear-gradient(180deg,rgba(10,14,23,.72),rgba(10,14,23,.94) 55%);backdrop-filter:blur(14px)}
header{position:relative;min-height:380px;display:flex;align-items:flex-end;padding:40px clamp(20px,4vw,56px);background-position:center;background-size:cover}
header div{max-width:590px;animation:monte .7s cubic-bezier(.16,1,.3,1) both}
h1{font:800 clamp(30px,3.6vw,46px)/1.15 Unbounded,sans-serif;text-wrap:balance;margin-bottom:14px}
header p{color:var(--doux);font-size:19px;text-wrap:pretty}
.faits{display:flex;flex-wrap:wrap;gap:10px 34px;padding:18px clamp(20px,4vw,56px);border-block:1px solid var(--trait);background:var(--verre)}
.faits b{color:var(--ambre);font-weight:600;margin-right:8px}
main{display:grid;grid-template-columns:270px minmax(0,800px);gap:40px;padding:36px clamp(20px,4vw,56px) 40vh;justify-content:center}
nav{position:sticky;top:20px;align-self:start}
nav a{display:flex;gap:12px;padding:9px 12px;border-radius:10px;color:var(--doux);text-decoration:none;font-size:15px;line-height:1.4}
nav a:hover,nav a:focus-visible{background:rgba(53,196,240,.12);color:var(--texte);outline:none}
nav a i{font-style:normal;color:var(--cyan);min-width:14px}
nav a.fait{color:#6fdc9c}
nav a.fait i{color:#6fdc9c}
#compte{display:block;padding:14px 12px;font-size:14px;color:var(--doux)}
section{position:relative;background:linear-gradient(180deg,rgba(255,255,255,.07),rgba(255,255,255,.02)),var(--verre);border:1px solid var(--trait);border-radius:22px;padding:28px 30px;margin-bottom:22px;box-shadow:0 22px 50px rgba(0,0,0,.38),inset 0 1px 0 rgba(255,255,255,.1);scroll-margin-top:20px;transition:border-color .3s,opacity .3s}
section.fait{border-color:rgba(111,220,156,.55);opacity:.62}
h2{display:flex;align-items:center;gap:16px;font:600 20px/1.35 Unbounded,sans-serif;margin-bottom:14px}
h2 span{flex:none;display:grid;place-items:center;width:42px;height:42px;border-radius:50%;border:1px solid rgba(53,196,240,.6);box-shadow:0 0 22px rgba(53,196,240,.35);color:var(--cyan);font-size:17px}
section p{margin-bottom:10px;text-wrap:pretty}
pre{background:rgba(3,7,14,.82);border:1px solid var(--trait);border-radius:14px;padding:16px 20px;margin:14px 0;font:400 16px/1.75 Consolas,monospace;color:#bfeaff;white-space:pre-wrap}
aside{border-radius:14px;padding:14px 18px;margin:14px 0 4px;border:1px solid}
aside.attention{border-color:rgba(245,168,66,.6);background:rgba(245,168,66,.12)}
aside.repere{border-color:rgba(53,196,240,.35);background:rgba(53,196,240,.08)}
aside b{display:block;font-weight:600}
aside.attention b{color:var(--ambre)}
aside.repere b{color:var(--cyan)}
label{display:inline-flex;align-items:center;gap:10px;margin-top:14px;cursor:pointer;color:var(--doux);font-weight:600}
input{width:22px;height:22px;accent-color:#6fdc9c;cursor:pointer}
footer{padding:0 56px 30px;color:#7f8ea8;font-size:13px;text-align:center}
@keyframes monte{from{opacity:0;transform:translateY(18px)}}
@media(max-width:860px){main{grid-template-columns:1fr}nav{position:static}}
@media(prefers-reduced-motion:reduce){*{animation:none!important;transition:none!important;scroll-behavior:auto}}
"""

SCRIPT = """
const cases=[...document.querySelectorAll('input')];
function etat(){let n=0;cases.forEach((c,i)=>{n+=c.checked;document.getElementById('e'+i).classList.toggle('fait',c.checked);document.querySelectorAll('nav a')[i].classList.toggle('fait',c.checked)});document.getElementById('compte').textContent=n+' étape'+(n>1?'s':'')+' sur '+cases.length+' faite'+(n>1?'s':'')}
cases.forEach(c=>c.addEventListener('change',etat));etat();
"""


def page(g):
    nav, corps = [], []
    for i, (titre, textes, commandes, note) in enumerate(g["etapes"]):
        nav.append(f'<a href="#e{i}"><i>{i + 1}</i>{titre}</a>')
        bloc = "".join(f"<p>{t}</p>" for t in textes)
        if commandes:
            bloc += f"<pre>{commandes}</pre>"
        if note:
            bloc += f'<aside class="{note[0]}"><b>{"Attention" if note[0] == "attention" else "À savoir"}</b>{note[1]}</aside>'
        corps.append(f'<section id="e{i}"><h2><span>{i + 1}</span>{titre}</h2>{bloc}<label><input type="checkbox" autocomplete="off">Étape faite</label></section>')
    faits = "".join(f"<span><b>{a}</b>{b}</span>" for a, b in g["faits"])
    return f"""<!DOCTYPE html>
<html lang="fr"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>{g['titre']} · S.O.S INFO LUDO</title>
<link rel="stylesheet" href="medias/guide.css"><style>body{{background-image:url("medias/{g['image']}")}}header{{background-image:linear-gradient(90deg,rgba(10,14,23,.94) 16%,rgba(10,14,23,.5) 44%,rgba(10,14,23,0) 72%),linear-gradient(0deg,rgba(10,14,23,.85),rgba(10,14,23,0) 40%),url("medias/{g['image']}")}}</style></head><body>
<header><div><h1>{g['titre']}</h1><p>{g['sous']}</p></div></header>
<div class="faits">{faits}</div>
<main><nav aria-label="Étapes">{''.join(nav)}<span id="compte"></span></nav><div>{''.join(corps)}</div></main>
<footer>S.O.S INFO LUDO · LUDO TechBoot</footer>
<script>{SCRIPT}</script></body></html>
"""


if __name__ == "__main__":
    (ICI / "medias").mkdir(exist_ok=True)
    (ICI / "medias" / "guide.css").write_text(CSS, encoding="utf-8")
    for nom, g in GUIDES.items():
        html = page(g)
        assert html.count('type="checkbox"') == len(g["etapes"]) and "—" not in html
        (ICI / f"{nom}.html").write_text(html, encoding="utf-8")
        print("écrit", nom + ".html")
